using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace EA_DB_Editor
{
    /// <summary>
    /// A coach who retires and later returns is handed a brand new id by the game. The baked career files
    /// (<c>coachcareer.{id}.{base64url(UPPER NAME)}.txt</c>) are keyed by the id they were first written with,
    /// so to keep one continuous career we look for a baked coach with the same name and the same career record
    /// going into the season being generated, and reuse that id. The baked files may hold later seasons (when an
    /// old season is generated again), so the record is taken as it stood then.
    /// </summary>
    public static class CoachIdReconciler
    {
        /// <summary>The most one season can add to a record: 12 games, a conference title game and four playoff rounds.</summary>
        public const int MaxGamesInSeason = 17;

        public class BakedSeason
        {
            public int Year { get; set; }
            public string Job { get; set; }
            /// <summary>The team's record that season.</summary>
            public int Wins { get; set; }
            public int Losses { get; set; }
        }

        public class BakedCoach
        {
            public int Id { get; set; }
            public string Name { get; set; }
            /// <summary>Career record after the last season on file.</summary>
            public int CareerWin { get; set; }
            public int CareerLoss { get; set; }
            public List<BakedSeason> Seasons { get; set; }

            /// <summary>The career record as it stood before <paramref name="season"/>; only head coach seasons count.</summary>
            public (int Wins, int Losses) RecordEntering(int season)
            {
                var later = Seasons.Where(s => s.Year >= season && s.Job == "HC").ToList();
                return (CareerWin - later.Sum(s => s.Wins), CareerLoss - later.Sum(s => s.Losses));
            }
        }

        public class Remap
        {
            public string Name { get; set; }
            public int EngineId { get; set; }
            public int BakedId { get; set; }
        }

        /// <summary>The "(11-3)" after the team name on a career table row.</summary>
        private static readonly Regex TeamRecordPattern = new Regex(@"\((\d+)-(\d+)\)", RegexOptions.RightToLeft);

        public static string BakedDirectory
        {
            get { return ConfigurationManager.AppSettings["BakedDirectory"] ?? Path.Combine(".", "archive", "baked"); }
        }

        public static string NameKey(string name)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(name.ToUpperInvariant()))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>
        /// How many games the coach's record is past the baked coach's record going into the season: 0 in preseason,
        /// that season's games later on. Null when this can't be the same coach.
        /// </summary>
        public static int? GamesSince(Coach coach, BakedCoach baked, int season, int firstCreditedSeason)
        {
            // the id can't be reused if it didn't exist yet
            var earlier = baked.Seasons.Where(s => s.Year < season).OrderByDescending(s => s.Year).ToList();
            if (earlier.Count == 0 || coach.CareerWin + coach.CareerLoss == 0)
                return null;

            var entering = baked.RecordEntering(season);
            var (wins, losses) = (entering.Wins, entering.Losses);
            var best = Gap(coach, wins, losses);

            // CFB 27 saves also credit coordinators with their team's results, for the seasons played in that game,
            // so the record may include any number of the latest of those coordinator seasons
            foreach (var coordinator in earlier.Where(s => s.Job != "HC" && s.Year >= firstCreditedSeason))
            {
                wins += coordinator.Wins;
                losses += coordinator.Losses;

                var gap = Gap(coach, wins, losses);
                if (gap.HasValue && (!best.HasValue || gap < best))
                    best = gap;
            }

            return best;
        }

        private static int? Gap(Coach coach, int wins, int losses)
        {
            var moreWins = coach.CareerWin - wins;
            var moreLosses = coach.CareerLoss - losses;
            var games = moreWins + moreLosses;

            // without a record there is nothing to compare
            return wins + losses > 0 && moreWins >= 0 && moreLosses >= 0 && games <= MaxGamesInSeason ? games : default(int?);
        }

        /// <summary>The closest candidate for this coach (then his current id, then the lowest), or null.</summary>
        public static BakedCoach FindMatch(Coach coach, int season, int firstCreditedSeason, IEnumerable<BakedCoach> candidates)
        {
            return candidates
                .Select(c => new { Coach = c, Games = GamesSince(coach, c, season, firstCreditedSeason) })
                .Where(c => c.Games.HasValue)
                .OrderBy(c => c.Games.Value)
                .ThenByDescending(c => c.Coach.Id == coach.Id)
                .ThenBy(c => c.Coach.Id)
                .Select(c => c.Coach)
                .FirstOrDefault();
        }

        public static List<BakedCoach> LoadCandidates(string directory, string name)
        {
            var result = new List<BakedCoach>();
            if (!Directory.Exists(directory))
                return result;

            var suffix = "." + NameKey(name) + ".txt";
            foreach (var file in Directory.EnumerateFiles(directory, "coachcareer.*" + suffix))
            {
                var parts = Path.GetFileName(file).Split('.');
                int id;
                // coachcareer.<id>.<name>.txt
                if (parts.Length != 4 || !int.TryParse(parts[1], out id))
                    continue;

                try
                {
                    var baked = Read(file, id, name);
                    if (baked != null)
                        result.Add(baked);
                }
                catch
                {
                    // a bad baked file shouldn't stop the site from being generated
                }
            }

            return result;
        }

        private static BakedCoach Read(string file, int id, string name)
        {
            var text = File.ReadAllText(file).Trim();
            if (!text.StartsWith("{"))
            {
                using (var gz = new GZipStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress))
                using (var reader = new StreamReader(gz, Encoding.UTF8))
                {
                    text = reader.ReadToEnd();
                }
            }

            var set = JObject.Parse(text);
            var bio = set["CoachBio"];
            if (bio == null)
                return null;

            var seasons = new List<BakedSeason>();
            foreach (var row in set["CoachCareer"]?["Rows"] as JArray ?? new JArray())
            {
                var cells = row["Cells"] as JArray;
                var record = cells != null && cells.Count > 3 ? TeamRecordPattern.Match((string)cells[3] ?? string.Empty) : Match.Empty;

                seasons.Add(new BakedSeason
                {
                    Year = (int?)row["Year"] ?? 0,
                    Job = cells != null && cells.Count > 2 ? (string)cells[2] : null,
                    Wins = record.Success ? int.Parse(record.Groups[1].Value) : 0,
                    Losses = record.Success ? int.Parse(record.Groups[2].Value) : 0,
                });
            }

            return new BakedCoach
            {
                Seasons = seasons,
                Id = id,
                Name = name,
                CareerWin = (int?)bio["CareerWin"] ?? 0,
                CareerLoss = (int?)bio["CareerLoss"] ?? 0
            };
        }

        /// <summary>
        /// Gives returning coaches their original id. Returns the coaches re-keyed by the new ids.
        /// <paramref name="season"/> is the year being generated, as on the career tables, and
        /// <paramref name="firstCreditedSeason"/> the first one played in the game the save is from.
        /// </summary>
        public static Dictionary<string, Coach> Reconcile(Dictionary<string, Coach> coaches, string bakedDirectory, int season, int firstCreditedSeason, List<Remap> remaps = null)
        {
            if (coaches == null || !Directory.Exists(bakedDirectory))
                return coaches;

            var claimed = new HashSet<string>(coaches.Values.Select(c => ClaimKey(c.Id, c.Name)));
            var cache = new Dictionary<string, List<BakedCoach>>();

            foreach (var coach in coaches.Values.Where(c => !string.IsNullOrWhiteSpace(c.FirstName)).ToList())
            {
                List<BakedCoach> candidates;
                if (!cache.TryGetValue(coach.Name, out candidates))
                {
                    candidates = LoadCandidates(bakedDirectory, coach.Name);
                    cache[coach.Name] = candidates;
                }

                var match = FindMatch(coach, season, firstCreditedSeason, candidates);
                if (match == null || match.Id == coach.Id)
                    continue;

                // another coach in the save already is that person, don't create a duplicate
                if (claimed.Contains(ClaimKey(match.Id, coach.Name)))
                    continue;

                claimed.Remove(ClaimKey(coach.Id, coach.Name));
                claimed.Add(ClaimKey(match.Id, coach.Name));
                remaps?.Add(new Remap { Name = coach.Name, EngineId = coach.Id, BakedId = match.Id });
                coach.Id = match.Id;
            }

            return coaches.Values.ToDictionary(c => c.Key);
        }

        private static string ClaimKey(int id, string name)
        {
            return id + "|" + name.ToUpperInvariant();
        }
    }
}
