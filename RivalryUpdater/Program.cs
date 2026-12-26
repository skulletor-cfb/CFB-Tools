using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using CFB27.Data.Model;
using MaddenFranchise;

// RivalryUpdater <save> [--baked <folder>] [--in-place]
//
// Sets each rivalry's series record, streak and last score in a CFB 27 save from the last 150 meetings:
//   - the dynasty's, from 2013 on, as listed on the site's recent meetings page (baked\teamh2h.filter.<team id>.txt,
//     written by DataBaker)
//   - when the dynasty has fewer than 150, real-life games through the 2012 season (real-games.csv) fill in the rest;
//     it's fine if that doesn't reach 150
// A rivalry the dynasty has only played since the first CFB 27 season (which the game has counted itself), or has never
// played, is left as it was. Ties count for neither team and end a streak.
// Writes <save>-RIVALRY; --in-place replaces the save instead, keeping the original in _rivalry_backups next to it.
//
// real-games.csv is from winsipedia.com, newest first, for the rivalries that were short of 150 dynasty meetings when it
// was made (a rivalry without rows just counts the dynasty's). Vacated wins are left out, as the game leaves them out.

const int MeetingsCounted = 150;
const int FirstDynastySeason = 2013;
const int FirstCfbSeason = 2587;

var baked = @"D:\NCAA_2014\Archive\baked";
string? savePath = null;
bool inPlace = false;
bool badArguments = false;

for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--in-place")
    {
        inPlace = true;
    }
    else if (args[i] == "--baked" && i + 1 < args.Length)
    {
        baked = args[++i];
    }
    else if (savePath == null && !args[i].StartsWith("--"))
    {
        savePath = Path.GetFullPath(args[i]);
    }
    else
    {
        badArguments = true;
    }
}

if (badArguments || savePath == null)
{
    Console.Error.WriteLine("usage: RivalryUpdater <save> [--baked <folder>] [--in-place]");
    return 1;
}

if (!File.Exists(savePath) || !Directory.Exists(baked))
{
    Console.Error.WriteLine($"Not found: {(File.Exists(savePath) ? baked : savePath)}");
    return 1;
}

var save = FranchiseFile.Load(savePath);
var teams = save.GetPrimaryTable("Team", "DisplayName")!;
var rivalries = save.GetPrimaryTable("Rivalry")!;
var histories = new Dictionary<int, Dictionary<string, List<Meeting>>?>();
var realGames = ReadRealGames();

var updated = 0;
var neverMet = new List<string>();
var onlyInCfb = new List<string>();
var noHistory = new List<string>();
var rivalPairs = new HashSet<(int, int)>();

foreach (var rivalry in rivalries.Records.Where(r => !r.IsEmpty))
{
    var name = rivalry["Name"] as string;
    if (string.IsNullOrEmpty(name))
    {
        name = rivalry["AssetName"] as string ?? $"row {rivalry.Index}";
    }

    if (TeamRow(rivalry, "Team1") is not { } row1 || TeamRow(rivalry, "Team2") is not { } row2 ||
        !CFBTeam.TeamRowToOldTeamIdMap.TryGetValue(row1, out var id1) ||
        !CFBTeam.TeamRowToOldTeamIdMap.TryGetValue(row2, out var id2) ||
        History(id1) is not { } history || History(id2) == null)
    {
        noHistory.Add(name);
        continue;
    }

    rivalPairs.Add((Math.Min(row1, row2), Math.Max(row1, row2)));

    // the site's history before 2013 is a few real-life bowl games, which real-games.csv has along with the rest
    var meetings = history.TryGetValue(id2.ToString(), out var all) ? all.Where(m => m.Year >= FirstDynastySeason).ToList() : [];
    if (meetings.Count == 0)
    {
        neverMet.Add(name);
        continue;
    }

    if (meetings.All(m => m.Year >= FirstCfbSeason))
    {
        onlyInCfb.Add(name);
        continue;
    }

    if (meetings.Count < MeetingsCounted && realGames.TryGetValue(rivalry["AssetName"] as string ?? "", out var games))
    {
        meetings.AddRange(games);
    }

    meetings = meetings.Take(MeetingsCounted).ToList();

    var wins1 = meetings.Count(m => m.Result > 0);
    var wins2 = meetings.Count(m => m.Result < 0);
    var last = meetings[0];
    var streak = last.Result == 0 ? 0 : meetings.TakeWhile(m => m.Result == last.Result).Count();
    var streakTeam = last.Result < 0 ? 1 : 0;

    rivalry["Team1Wins"] = wins1;
    rivalry["Team2Wins"] = wins2;
    rivalry["StreakTeam"] = streakTeam;
    rivalry["StreakLength"] = Math.Min(streak, 127); // the field's limit
    rivalry["Team1LastScore"] = last.Team1Score;
    rivalry["Team2LastScore"] = last.Team2Score;
    updated++;

    var team1 = teams.Records[row1]["DisplayName"];
    var team2 = teams.Records[row2]["DisplayName"];
    Console.WriteLine($"{name}: {team1} {wins1}-{wins2} {team2}, last {last.Year} {last.Team1Score}-{last.Team2Score}" +
                      (streak > 0 ? $", {(streakTeam == 0 ? team1 : team2)} has won {streak}" : ""));
}

var outputPath = savePath + "-RIVALRY";
if (inPlace)
{
    var backups = Path.Combine(Path.GetDirectoryName(savePath)!, "_rivalry_backups");
    Directory.CreateDirectory(backups);
    var backup = Path.Combine(backups, $"{Path.GetFileName(savePath)}.{DateTime.Now:yyyyMMdd-HHmmss}");
    File.Copy(savePath, backup);
    Console.WriteLine($"{Environment.NewLine}Original kept as {backup}");
    outputPath = savePath;
}

save.Save(outputPath);

Console.WriteLine();
Console.WriteLine($"{updated} rivalries updated.");
if (onlyInCfb.Count > 0)
{
    Console.WriteLine($"{onlyInCfb.Count} left as they were (only played since {FirstCfbSeason}): {string.Join(", ", onlyInCfb)}");
}
if (neverMet.Count > 0)
{
    Console.WriteLine($"{neverMet.Count} left as they were (the teams have never met): {string.Join(", ", neverMet)}");
}
if (noHistory.Count > 0)
{
    Console.WriteLine($"{noHistory.Count} left as they were (no history for a team): {string.Join(", ", noHistory)}");
}

// the baked history only has the seasons DataBaker has been run on
var unbaked = PlayedRivalryGames();
if (unbaked > 0)
{
    Console.WriteLine($"WARNING: this save has {unbaked} finished rivalry games this season. They are only counted if " +
                      "that season has been baked.");
}

Console.WriteLine($"Saved {outputPath}");
return 0;

int? TeamRow(FranchiseFileRecord record, string field) =>
    record.GetReferenceDataByKey(field) is { } reference && reference.TableId == teams.Header.TableId
        ? reference.RowNumber
        : null;

// a team's meetings with each opponent, newest first
Dictionary<string, List<Meeting>>? History(int teamId)
{
    if (histories.TryGetValue(teamId, out var cached))
    {
        return cached;
    }

    var path = Path.Combine(baked, $"teamh2h.filter.{teamId}.txt");
    if (!File.Exists(path))
    {
        return histories[teamId] = null;
    }

    using var unzipped = new GZipStream(new MemoryStream(Convert.FromBase64String(File.ReadAllText(path))), CompressionMode.Decompress);
    using var json = JsonDocument.Parse(unzipped);

    return histories[teamId] = json.RootElement.EnumerateObject().ToDictionary(
        opponent => opponent.Name,
        // the first two rows are each team's biggest win
        opponent => opponent.Value.GetProperty("Rows").EnumerateArray().Skip(2)
            .Select(ParseMeeting)
            .OrderByDescending(m => m.Year).ThenByDescending(m => m.Week)
            .ToList());
}

// cells: team, logo, score (team's first), logo, opponent, site or bowl, year
static Meeting ParseMeeting(JsonElement row)
{
    var cells = row.GetProperty("Cells");
    var score = Text(cells[2]).Split('-');
    // old playoff results have no box score, so no week; being postseason games they come after that season's others
    var week = Regex.Match(cells[2].GetString()!, @"boxscore\.html\?id=(\d+)-");
    return new Meeting(int.Parse(Text(cells[6])), week.Success ? int.Parse(week.Groups[1].Value) : int.MaxValue,
        int.Parse(score[0]), int.Parse(score[1]));
}

// each rivalry's real-life games, in the file's order (newest first)
static Dictionary<string, List<Meeting>> ReadRealGames()
{
    using var stream = typeof(Meeting).Assembly.GetManifestResourceStream("RivalryUpdater.real-games.csv")!;
    using var reader = new StreamReader(stream);
    reader.ReadLine(); // header

    var games = new Dictionary<string, List<Meeting>>();
    while (reader.ReadLine() is { } line)
    {
        var cells = line.Split(',');
        if (!games.TryGetValue(cells[0], out var list))
        {
            games[cells[0]] = list = [];
        }

        list.Add(new Meeting(int.Parse(cells[1][..4]), 0, int.Parse(cells[2]), int.Parse(cells[3])));
    }

    return games;
}

static string Text(JsonElement cell) => Regex.Replace(cell.GetString()!, "<[^>]+>", "").Trim();

int PlayedRivalryGames()
{
    var seasonInfo = save.GetPrimaryTable("SeasonInfo")!;
    var season = Convert.ToInt32(seasonInfo.Records.First(r => !r.IsEmpty)["CurrentYear"]);
    var games = save.GetPrimaryTable("SeasonGame")!;

    return games.Records.Count(g =>
        !g.IsEmpty && Convert.ToInt32(g["SeasonYear"]) == season &&
        g["GameStatus"] is string status && status is not ("Unplayed" or "Unscheduled") &&
        TeamRow(g, "HomeTeam") is { } home && TeamRow(g, "AwayTeam") is { } away &&
        rivalPairs.Contains((Math.Min(home, away), Math.Max(home, away))));
}

record Meeting(int Year, int Week, int Team1Score, int Team2Score)
{
    public int Result => Math.Sign(Team1Score - Team2Score);
}
