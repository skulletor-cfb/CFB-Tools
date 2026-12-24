using EA_DB_Editor;
using MaddenFranchise;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CFB27Tester
{
    // without a continuation, the dynasty's seasons are years 0, 1, 2...
    [TestClass]
    [DoNotParallelize]
    public sealed class CFB27BowlChampionTableTest
    {
        private const string Archive = @"D:\OneDrive\ncaa\EndOfSeasonArchive\";

        private static Dictionary<string, BowlChampion> threeSeasons;
        private static CFB27DataEngine preseason;

        [ClassInitialize]
        public static void Init(TestContext testContext)
        {
            threeSeasons = new Dictionary<string, BowlChampion>();
            foreach (var year in new[] { 587, 588, 589 })
            {
                Load("EndOfY" + year + @"\DYNASTY-Q5").ReadBowlChampions(threeSeasons);
            }

            preseason = Load(@"EndOfY590\DYNASTY-Y590");
        }

        [TestMethod]
        public void EverySeasonKeepsAllItsBowls()
        {
            CollectionAssert.AreEquivalent(new[] { 43, 43, 43 }, threeSeasons.Values.GroupBy(bc => bc.Year).Select(g => g.Count()).ToArray());
        }

        [TestMethod]
        public void PreseasonLeavesACompleteTableAlone()
        {
            var table = Copy();
            preseason.ReadBowlChampions(table);
            Assert.AreEqual(threeSeasons.Count, table.Count);
        }

        [TestMethod]
        public void MissingSeasonStopsTheRun()
        {
            var table = Copy().Where(kvp => kvp.Value.Year != 1).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => preseason.ReadBowlChampions(table));
            StringAssert.Contains(error.Message, "year(s) 1.");
        }

        [TestMethod]
        public void DifferentChampionStopsTheRun()
        {
            var table = Copy();
            var key = BowlChampion.CreateKey(0, BowlChampion.NationalChampionshipGameId);
            table[key] = new BowlChampion { Year = 0, BowlId = BowlChampion.NationalChampionshipGameId, TeamId = table[key].TeamId + 1 };
            Assert.ThrowsExactly<InvalidOperationException>(() => preseason.ReadBowlChampions(table));
        }

        private static Dictionary<string, BowlChampion> Copy() => new Dictionary<string, BowlChampion>(threeSeasons);

        private static CFB27DataEngine Load(string save) => new CFB27DataEngine(FranchiseFile.Load(Archive + save));
    }
}
