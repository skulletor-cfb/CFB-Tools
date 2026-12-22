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

        [TestInitialize]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "coachidreconciler-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            // Justin Sellers retired after 2587 at age 62 with a 187-82 record
            WriteBaked(774, "Justin Sellers", age: 62, win: 187, loss: 82, years: new[] { 2587, 2586, 2585 });
            // a different coach whose name starts the same and shares the new id
            WriteBaked(537, "Justin Smith", age: 78, win: 83, loss: 74, years: new[] { 2587, 2586 });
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
            var coaches = Coaches(NewCoach(537, "Justin Sellers", age: 64, win: 187, loss: 82));
            var remaps = new List<CoachIdReconciler.Remap>();

            var result = CoachIdReconciler.Reconcile(coaches, directory, remaps);

            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(774, result.Values.Single().Id);
            Assert.AreEqual(1, remaps.Count);
            Assert.AreEqual(537, remaps[0].EngineId);
            Assert.AreEqual(774, remaps[0].BakedId);
        }

        [TestMethod]
        public void RecordMayHaveGrownSinceRetirement()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", age: 64, win: 200, loss: 85));
            Assert.AreEqual(774, CoachIdReconciler.Reconcile(coaches, directory).Values.Single().Id);
        }

        [TestMethod]
        public void SameNameButSmallerCareerKeepsHisId()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", age: 35, win: 12, loss: 10));
            Assert.AreEqual(537, CoachIdReconciler.Reconcile(coaches, directory).Values.Single().Id);
        }

        [TestMethod]
        public void SmallerRecordIsADifferentCoach()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", age: 64, win: 100, loss: 40));
            Assert.AreEqual(537, CoachIdReconciler.Reconcile(coaches, directory).Values.Single().Id);
        }

        [TestMethod]
        public void AssistantWithoutARecordIsNeverMatched()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", age: 64, win: 0, loss: 0));
            Assert.AreEqual(537, CoachIdReconciler.Reconcile(coaches, directory).Values.Single().Id);
        }

        [TestMethod]
        public void CoachAlreadyUsingTheOriginalIdIsUntouched()
        {
            var coaches = Coaches(NewCoach(774, "Justin Sellers", age: 62, win: 187, loss: 82));
            var remaps = new List<CoachIdReconciler.Remap>();
            Assert.AreEqual(774, CoachIdReconciler.Reconcile(coaches, directory, remaps).Values.Single().Id);
            Assert.AreEqual(0, remaps.Count);
        }

        [TestMethod]
        public void OriginalIdAlreadyInUseIsNotDuplicated()
        {
            var coaches = Coaches(
                NewCoach(774, "Justin Sellers", age: 64, win: 190, loss: 82),
                NewCoach(537, "Justin Sellers", age: 64, win: 187, loss: 82));
            var result = CoachIdReconciler.Reconcile(coaches, directory);
            Assert.AreEqual(2, result.Count);
            CollectionAssert.AreEquivalent(new[] { 537, 774 }, result.Values.Select(c => c.Id).ToArray());
        }

        [TestMethod]
        public void MissingBakedDirectoryIsIgnored()
        {
            var coaches = Coaches(NewCoach(537, "Justin Sellers", age: 64, win: 187, loss: 82));
            Assert.AreEqual(537, CoachIdReconciler.Reconcile(coaches, Path.Combine(directory, "nope")).Values.Single().Id);
        }

        private static Dictionary<string, Coach> Coaches(params Coach[] coaches)
        {
            return coaches.ToDictionary(c => c.Key);
        }

        private static Coach NewCoach(int id, string name, int age, int win, int loss)
        {
            return new Coach { Id = id, Name = name, Age = age, CareerWin = win, CareerLoss = loss };
        }

        private void WriteBaked(int id, string name, int age, int win, int loss, int[] years)
        {
            var json = "{\"CoachBio\":{\"Age\":" + age + ",\"CareerWin\":" + win + ",\"CareerLoss\":" + loss + ",\"Id\":" + id + ",\"Name\":\"" + name + "\"}," +
                "\"CoachCareer\":{\"Rows\":[" + string.Join(",", years.Select(y => "{\"Cells\":[],\"Year\":" + y + "}")) + "]}}";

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
