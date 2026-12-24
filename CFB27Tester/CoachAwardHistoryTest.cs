using EA_DB_Editor;
using System.Collections.Generic;
using System.Linq;

namespace CFB27Tester
{
    [TestClass]
    public sealed class CoachAwardHistoryTest
    {
        [TestMethod]
        public void SigningDayOnlyUpdatesTheRecruitingClasses()
        {
            var endOfSeason = new List<CoachAwardCount>
            {
                Count(1, allAmericans: 3, heisman: 1, coachOfYear: 1, top25: 1),
                Count(2, top25: 1),
                Count(3, allAmericans: 2),
            };
            // players have left, the Heisman went with them to another coach, and the classes are final
            var signingDay = new List<CoachAwardCount> { Count(1, allAmericans: 1), Count(4, heisman: 1, top25: 1) };

            var result = CoachAwardHistory.AtSigningDay(endOfSeason, signingDay).ToDictionary(c => c.CoachId);

            CollectionAssert.AreEquivalent(new[] { 1, 3, 4 }, result.Keys.ToArray());
            AssertCounts(result[1], 3, 1, 1, 0);
            AssertCounts(result[3], 2, 0, 0, 0);
            AssertCounts(result[4], 0, 0, 0, 1);
        }

        private static CoachAwardCount Count(int id, int allAmericans = 0, int heisman = 0, int coachOfYear = 0, int top25 = 0)
        {
            return new CoachAwardCount { CoachId = id, AllAmericans = allAmericans, HeismanWinners = heisman, CoachOfYearAwards = coachOfYear, Top25Classes = top25 };
        }

        private static void AssertCounts(CoachAwardCount count, int allAmericans, int heisman, int coachOfYear, int top25)
        {
            Assert.AreEqual((allAmericans, heisman, coachOfYear, top25), (count.AllAmericans, count.HeismanWinners, count.CoachOfYearAwards, count.Top25Classes));
        }
    }
}
