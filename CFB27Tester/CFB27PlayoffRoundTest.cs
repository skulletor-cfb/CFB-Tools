using EA_DB_Editor;
using MaddenFranchise;
using System.Linq;

namespace CFB27Tester
{
    [TestClass]
    [DoNotParallelize]
    public sealed class CFB27PlayoffRoundTest
    {
        // Bowls is built once per process, so it's cleared around each save
        private static void ResetBowls()
        {
            typeof(Bowl).GetProperty(nameof(Bowl.Bowls)).SetValue(null, null);
        }

        [TestCleanup]
        public void Cleanup()
        {
            ResetBowls();
        }

        [DataTestMethod]
        [DataRow(587)]
        [DataRow(588)]
        [DataRow(589)]
        public void RoundsFollowTheWeekTheyArePlayed(int year)
        {
            var save = string.Format(@"D:\OneDrive\ncaa\EndOfSeasonArchive\EndOfY{0}\DYNASTY-Q5", year);
            ResetBowls();
            Bowl.Create(new CFB27DataEngine(FranchiseFile.Load(save)), true);

            var games = Bowl.Bowls.Values.Select(b => new { Bowl = b, Game = new Game { Week = b.Week, GameNumber = b.Game } }).ToArray();
            var quarterfinals = games.Where(g => Bowl.IsQuarterfinal(g.Game)).ToArray();
            var semifinals = games.Where(g => Bowl.IsSemiFinal(g.Game)).ToArray();

            Assert.AreEqual(4, quarterfinals.Length);
            Assert.AreEqual(2, semifinals.Length);
            Assert.IsTrue(quarterfinals.All(g => g.Bowl.Week == 18));
            Assert.IsTrue(semifinals.All(g => g.Bowl.Week == 19));

            // the six of them are the New Year's Six, each used once
            CollectionAssert.AreEquivalent(
                new[] { Bowl.RoseBowl, Bowl.SugarBowl, Bowl.OrangeBowl, Bowl.CottonBowl, Bowl.PeachBowl, Bowl.FiestaBowl },
                quarterfinals.Concat(semifinals).Select(g => g.Bowl.Id).ToArray());
        }
    }
}
