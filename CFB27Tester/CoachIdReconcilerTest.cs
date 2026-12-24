using EA_DB_Editor;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace CFB27Tester
{
    [TestClass]
    public sealed class CoachIdReconcilerTest
    {
        private string directory;

        private const int FirstSeason = 2587;

        [TestInitialize]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "coachidreconciler-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            // Justin Sellers retired after 2587 with a 187-82 record, returned and went 9-4 in 2589
            WriteBaked(774, "Justin Sellers", win: 196, loss: 86, seasons: new[] { "2589 HC 9 4", "2587 HC 14 2", "2586 HC 11 3" });
            // two different coaches with the same name
            WriteBaked(778, "Eric Jones", win: 106, loss: 84, seasons: new[] { "2589 HC 7 6", "2588 HC 8 5", "2587 OC 10 3" });
            WriteBaked(959, "Eric Jones", win: 32, loss: 42, seasons: new[] { "2586 HC 4 8" });
            // a coordinator of the same name from before the first CFB 27 season
            WriteBaked(580, "Eric Jones", win: 0, loss: 0, seasons: new[] { "2582 DC 7 6", "2581 DC 10 4", "2580 DC 11 3" });
            // only ever a coordinator, so no head coach record
            WriteBaked(1112, "Brandon Hamby", win: 0, loss: 0, seasons: new[] { "2588 OC 4 8", "2587 OC 2 10", "2586 OC 5 8" });
        }

        [TestCleanup]
        public void Cleanup()
        {
            Directory.Delete(directory, true);
        }

        [TestMethod]
        public void NameKeyMatchesDataBaker()
        {
            Assert.AreEqual("SlVTVElOIFNFTExFUlM", CoachIdReconciler.NameKey("Justin Sellers"));
        }

        [TestMethod]
        public void ReturningCoachGetsOriginalId()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", 187, 82));
            var remaps = new List<CoachIdReconciler.Remap>();

            var result = CoachIdReconciler.Reconcile(coaches, directory, 2589, FirstSeason, remaps);

            Assert.AreEqual(774, result.Values.Single().Id);
            Assert.AreEqual(537, remaps.Single().EngineId);
            Assert.AreEqual(774, remaps.Single().BakedId);
        }

        [TestMethod]
        public void EndOfSeasonRecordMayIncludeThatSeason()
        {
            // the same result whether or not the 2589 season has been baked
            Assert.AreEqual(774, Reconciled(NewCoach(537, "Justin Sellers", 196, 86), 2589));
            Assert.AreEqual(774, Reconciled(NewCoach(537, "Justin Sellers", 205, 90), 2590));
        }

        [TestMethod]
        public void RegeneratingAnOldSeasonUsesTheRecordItHadThen()
        {
            // 99-78 entering 2589, even though the file now says 106-84; the other Eric Jones (32-42) is someone else
            Assert.AreEqual(778, Reconciled(NewCoach(227, "Eric Jones", 99, 78), 2589));
            Assert.AreEqual(959, Reconciled(NewCoach(227, "Eric Jones", 32, 42), 2589));
        }

        [TestMethod]
        public void CoordinatorIsMatchedOnTheSeasonsTheSaveCreditsHim()
        {
            // 2587 and 2588 only
            Assert.AreEqual(1112, Reconciled(NewCoach(448, "Brandon Hamby", 6, 18), 2589));
            Assert.AreEqual(448, Reconciled(NewCoach(448, "Brandon Hamby", 90, 60), 2589));
        }

        [TestMethod]
        public void OldCoordinatorSeasonsAreNotCredited()
        {
            // 28-13 adds up from the old coordinator's last three seasons, but the save never credited those
            Assert.AreEqual(227, Reconciled(NewCoach(227, "Eric Jones", 28, 13), 2589));
        }

        [TestMethod]
        public void ACareerFarPastTheBakedOneIsADifferentCoach()
        {
            Assert.AreEqual(537, Reconciled(NewCoach(537, "Justin Sellers", 260, 120), 2590));
        }

        [TestMethod]
        public void SmallerRecordIsADifferentCoach()
        {
            Assert.AreEqual(537, Reconciled(NewCoach(537, "Justin Sellers", 12, 10), 2589));
        }

        [TestMethod]
        public void AnIdThatDidNotExistYetIsNotUsed()
        {
            Assert.AreEqual(537, Reconciled(NewCoach(537, "Justin Sellers", 187, 82), 2586));
        }

        [TestMethod]
        public void AssistantWithoutARecordIsNeverMatched()
        {
            Assert.AreEqual(537, Reconciled(NewCoach(537, "Justin Sellers", 0, 0), 2589));
        }

        [TestMethod]
        public void OriginalIdAlreadyInUseIsNotDuplicated()
        {
            var coaches = Coaches(NewCoach(774, "Justin Sellers", 190, 82), NewCoach(537, "Justin Sellers", 187, 82));
            var result = CoachIdReconciler.Reconcile(coaches, directory, 2589, FirstSeason);
            CollectionAssert.AreEquivalent(new[] { 537, 774 }, result.Values.Select(c => c.Id).ToArray());
        }

        [TestMethod]
        public void MissingBakedDirectoryIsIgnored()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", 187, 82));
            Assert.AreEqual(537, CoachIdReconciler.Reconcile(coaches, Path.Combine(directory, "nope"), 2589, FirstSeason).Values.Single().Id);
        }

        private int Reconciled(Coach coach, int season)
        {
            return CoachIdReconciler.Reconcile(Coaches(coach), directory, season, FirstSeason).Values.Single().Id;
        }

        private static Dictionary<string, Coach> Coaches(params Coach[] coaches)
        {
            return coaches.ToDictionary(c => c.Key);
        }

        private static Coach NewCoach(int id, string name, int win, int loss)
        {
            return new Coach { Id = id, Name = name, CareerWin = win, CareerLoss = loss };
        }

        // seasons are "year job wins losses"
        private void WriteBaked(int id, string name, int win, int loss, string[] seasons)
        {
            var rows = seasons.Select(s => s.Split(' ')).Select(p =>
                "{\"Cells\":[\"" + p[0] + "\",\"50\",\"" + p[1] + "\",\"<a href=team.html?id=1>#2 Miami (OH) (" + p[2] + "-" + p[3] + ")</a>\"],\"Year\":" + p[0] + "}");
            var json = "{\"CoachBio\":{\"CareerWin\":" + win + ",\"CareerLoss\":" + loss + ",\"Id\":" + id + ",\"Name\":\"" + name + "\"}," +
                "\"CoachCareer\":{\"Rows\":[" + string.Join(",", rows) + "]}}";

            byte[] zipped;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionMode.Compress))
                {
                    var bytes = Encoding.UTF8.GetBytes(json);
                    gz.Write(bytes, 0, bytes.Length);
                }
                zipped = ms.ToArray();
            }

            File.WriteAllText(Path.Combine(directory, string.Format("coachcareer.{0}.{1}.txt", id, CoachIdReconciler.NameKey(name))), Convert.ToBase64String(zipped));
        }
    }
}
