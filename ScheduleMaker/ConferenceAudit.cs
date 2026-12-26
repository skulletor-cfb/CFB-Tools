using MaddenFranchise.Dynasty;
using NCAA14Utility.Scheduling;

namespace ScheduleMaker
{
    /// <summary>
    /// Ctrl+L, and after Ctrl+Z. Checks the season's conference games against each conference plan, the same plans and hosts
    /// Ctrl+Z applies (<see cref="SeasonInitializer.ConferencePlanTypes"/>, <see cref="SeasonInitializer.PlanHomeTeam"/>):
    /// a plan that doesn't load, a pairing that's missing or scheduled more than once, a game the other team hosts, a
    /// conference game that isn't in the plan, the plan and the save disagreeing on who's in the conference, a team with
    /// a different number of conference games, and a bye week (<see cref="ScheduleBase.ConferenceByeWeek"/>) that isn't
    /// one team playing an FCS team, never an exempt team, with its byes the weeks before and after, while the others play
    /// one another the weeks before and after. Then, for the whole season, any game
    /// after week <see cref="ScheduleBase.LastRegularSeasonWeek"/>. Changes nothing.
    /// </summary>
    internal static class ConferenceAudit
    {
        /// <summary>A line per conference, and every mismatch (each starting with its conference); no mismatches means the schedules match.</summary>
        public sealed record Result(List<string> Summary, List<string> Mismatches);

        public static Result Check(PreseasonSchedule schedule, int year)
        {
            var summary = new List<string>();
            var mismatches = new List<string>();
            var games = schedule.Games.Where(g => g.IsEnabled).ToList();
            string Name(int team) => schedule.TeamName(team) ?? $"team row {team}";

            foreach (var type in SeasonInitializer.ConferencePlanTypes())
            {
                var name = type.Name.Replace("Schedule", string.Empty);
                ScheduleBase plan;
                try
                {
                    plan = (ScheduleBase)Activator.CreateInstance(type, year)!;
                    plan.Init();
                }
                catch (Exception ex)
                {
                    // Ctrl+Z skips a plan that doesn't load, leaving the conference's games as the game made them
                    var reason = (ex.InnerException ?? ex).Message;
                    summary.Add($"{name}: the plan doesn't load ({reason})");
                    mismatches.Add($"{name}: the plan doesn't load ({reason}), so Ctrl+Z can't apply it");
                    continue;
                }

                var teams = plan.ConferenceSchedule.Keys.ToHashSet();
                var pairs = plan.ConferenceSchedule.SelectMany(kvp => kvp.Value.Select(opponent => Pair(kvp.Key, opponent))).ToHashSet();
                var conferenceGames = games.Where(g => teams.Contains(g.HomeTeamRow) && teams.Contains(g.AwayTeamRow)).ToList();
                var found = new List<string>();

                foreach (var pair in pairs.OrderBy(p => Name(p.Item1)))
                {
                    int home = SeasonInitializer.PlanHomeTeam(plan, pair.Item1, pair.Item2);
                    int away = home == pair.Item1 ? pair.Item2 : pair.Item1;
                    var scheduled = conferenceGames.Where(g => Pair(g.HomeTeamRow, g.AwayTeamRow) == pair).ToList();
                    if (scheduled.Count == 0)
                    {
                        found.Add($"missing: {Name(away)} at {Name(home)}");
                    }
                    else if (scheduled.Count > 1)
                    {
                        found.Add($"scheduled {scheduled.Count} times: {string.Join("; ", scheduled.Select(g => $"week {g.Week} {Name(g.AwayTeamRow)} at {Name(g.HomeTeamRow)}"))}");
                    }

                    foreach (var game in scheduled.Where(g => g.HomeTeamRow != home))
                    {
                        found.Add($"wrong host: week {game.Week} {Name(game.AwayTeamRow)} at {Name(game.HomeTeamRow)}; the plan has {Name(away)} at {Name(home)}" +
                            (game.StadiumId != 0 ? " (a neutral-site game)" : string.Empty));
                    }
                }

                foreach (var game in conferenceGames.Where(g => !pairs.Contains(Pair(g.HomeTeamRow, g.AwayTeamRow))))
                {
                    found.Add($"not in the plan: week {game.Week} {Name(game.AwayTeamRow)} at {Name(game.HomeTeamRow)}");
                }

                // the save's conference: the one most of the plan's teams are in
                var conference = teams.Where(t => ScheduleHelpers.TeamAndConferences.ContainsKey(t))
                    .GroupBy(t => ScheduleHelpers.TeamAndConferences[t])
                    .OrderByDescending(g => g.Count())
                    .Select(g => (int?)g.Key)
                    .FirstOrDefault();
                var members = ScheduleHelpers.TeamAndConferences.Where(kvp => kvp.Value == conference).Select(kvp => kvp.Key).ToHashSet();
                found.AddRange(members.Except(teams).OrderBy(Name).Select(t => $"in the save's conference but not the plan: {Name(t)}"));
                found.AddRange(teams.Except(members).OrderBy(Name).Select(t => $"in the plan but not the save's conference: {Name(t)}"));

                foreach (var team in teams.OrderBy(Name))
                {
                    int planned = pairs.Count(p => p.Item1 == team || p.Item2 == team);
                    int played = conferenceGames.Count(g => g.HomeTeamRow == team || g.AwayTeamRow == team);
                    if (planned != played)
                    {
                        found.Add($"{Name(team)}: {played} conference games, the plan has {planned}");
                    }
                }

                // the bye week: one team plays, against an FCS team, and has the weeks before and after off; everyone else is off
                if (plan.ConferenceByeWeek is int byeWeek)
                {
                    bool Plays(int team, int week) => games.Any(g => g.Week == week && (g.HomeTeamRow == team || g.AwayTeamRow == team));
                    var playing = teams.Where(t => Plays(t, byeWeek)).OrderBy(Name).ToList();
                    found.AddRange(conferenceGames.Where(g => g.Week == byeWeek)
                        .Select(g => $"conference game in the bye week ({byeWeek}): {Name(g.AwayTeamRow)} at {Name(g.HomeTeamRow)}"));
                    if (playing.Count != 1)
                    {
                        found.Add($"{playing.Count} teams play in the bye week ({byeWeek}), the plan has 1" +
                            (playing.Count > 1 ? $": {string.Join(", ", playing.Select(Name))}" : string.Empty));
                    }

                    foreach (var team in playing)
                    {
                        if (plan.ByeWeekGameExempt.Contains(team))
                        {
                            found.Add($"{Name(team)} plays in the bye week ({byeWeek}), but never should");
                        }

                        foreach (var game in games.Where(g => g.Week == byeWeek && (g.HomeTeamRow == team || g.AwayTeamRow == team) && !IsFcsGame(g)))
                        {
                            found.Add($"the bye week's game isn't against an FCS team: {Name(game.AwayTeamRow)} at {Name(game.HomeTeamRow)}");
                        }

                        foreach (var next in new[] { byeWeek - 1, byeWeek + 1 }.Where(w => playing.Count == 1 && Plays(team, w)))
                        {
                            found.Add($"{Name(team)} plays in the bye week ({byeWeek}) and week {next}; its byes belong the weeks before and after");
                        }
                    }

                    // the teams off in the bye week play one another the weeks before and after
                    var around = new[] { byeWeek - 1, byeWeek + 1 }.Where(w => w >= 0 && w <= ScheduleBase.LastRegularSeasonWeek).ToList();
                    foreach (var team in teams.Except(playing.Count == 1 ? playing : new List<int>()).OrderBy(Name))
                    {
                        foreach (var week in around.Where(w => !conferenceGames.Any(g => g.Week == w && (g.HomeTeamRow == team || g.AwayTeamRow == team))))
                        {
                            found.Add($"{Name(team)} has no conference game in week {week}; the teams off in the bye week ({byeWeek}) play one another the weeks before and after");
                        }
                    }
                }

                summary.Add(found.Count == 0
                    ? $"{name}: matches ({pairs.Count} games)"
                    : $"{name}: {found.Count} mismatches ({pairs.Count} plan games, {conferenceGames.Count} in the season)");
                mismatches.AddRange(found.Select(line => $"{name}: {line}"));
            }

            // every game in the regular season's weeks (the game can run its own schedule a week longer)
            var late = games.Where(g => g.Week > ScheduleBase.LastRegularSeasonWeek).OrderBy(g => g.Week).ToList();
            summary.Add(late.Count == 0
                ? $"Weeks: matches (every game in weeks 0-{ScheduleBase.LastRegularSeasonWeek})"
                : $"Weeks: {late.Count} games after week {ScheduleBase.LastRegularSeasonWeek}");
            mismatches.AddRange(late.Select(g => $"Weeks: after week {ScheduleBase.LastRegularSeasonWeek}: week {g.Week} {Name(g.AwayTeamRow)} at {Name(g.HomeTeamRow)}"));

            return new Result(summary, mismatches);
        }

        /// <summary>The check as text: the conference lines, then every mismatch.</summary>
        public static string Format(Result result, int year) =>
            $"{year} conference schedules\n\n" + string.Join("\n", result.Summary) +
            (result.Mismatches.Count > 0 ? "\n\n" + string.Join("\n", result.Mismatches) : string.Empty);

        private static (int, int) Pair(int a, int b) => a < b ? (a, b) : (b, a);

        // the game's generic FCS opponents
        private static bool IsFcsGame(ScheduledGame game) =>
            new[] { ScheduleBase.FCSEast, ScheduleBase.FCSMidwest, ScheduleBase.FCSNorthwest, ScheduleBase.FCSSoutheast, ScheduleBase.FCSWest }
                .Any(t => game.HomeTeamRow == t || game.AwayTeamRow == t);
    }
}
