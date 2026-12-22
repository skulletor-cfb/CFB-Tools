using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace EA_DB_Editor
{
    /// <summary>
    /// A coach who retires and later returns is handed a brand new id by the game. The baked career files
    /// (<c>coachcareer.{id}.{base64url(UPPER NAME)}.txt</c>) are keyed by the id they were first written with,
    /// so to keep one continuous career we look for a baked coach with the same name whose career record
    /// hasn't gone backwards compared to the coach in the save, and reuse that id.
    /// </summary>
    public static class CoachIdReconciler
    {
        public class BakedCoach
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int CareerWin { get; set; }
            public int CareerLoss { get; set; }
        }

        public class Remap
        {
            public string Name { get; set; }
            public int EngineId { get; set; }
            public int BakedId { get; set; }
        }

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
        /// True when a baked coach could be this coach: the name already matches, so the career record
        /// must not have gone backwards (age isn't used, the game's ages don't advance evenly).
        /// </summary>
        public static bool IsSamePerson(Coach coach, BakedCoach baked)
        {
            // a baked coach has been a head coach, so a match must have a record to compare
            if (coach.CareerWin + coach.CareerLoss == 0)
                return false;

            return coach.CareerWin >= baked.CareerWin && coach.CareerLoss >= baked.CareerLoss;
        }

        /// <summary>The best candidate for this coach (closest record, then lowest id), or null.</summary>
        public static BakedCoach FindMatch(Coach coach, IEnumerable<BakedCoach> candidates)
        {
            return candidates
                .Where(c => IsSamePerson(coach, c))
                .OrderBy(c => (coach.CareerWin - c.CareerWin) + (coach.CareerLoss - c.CareerLoss))
                .ThenBy(c => c.Id)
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

            return new BakedCoach
            {
                Id = id,
                Name = name,
                CareerWin = (int?)bio["CareerWin"] ?? 0,
                CareerLoss = (int?)bio["CareerLoss"] ?? 0
            };
        }

        /// <summary>
        /// Gives returning coaches their original id. Returns the coaches re-keyed by the new ids.
        /// </summary>
        public static Dictionary<string, Coach> Reconcile(Dictionary<string, Coach> coaches, string bakedDirectory, List<Remap> remaps = null)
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

                var match = FindMatch(coach, candidates);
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
