using CFB27.Data.Model;

namespace CFB27Tester
{
    [TestClass]
    public sealed class CFB27XboxBowlTest
    {
        private const int XboxBowlRow = 44;

        [DataTestMethod]
        [DataRow(2587, 987052)]
        [DataRow(2588, 987052)]
        [DataRow(2589, 15)]
        [DataRow(2615, 15)] // a later continuation starts its season count again, but not the calendar
        public void XboxBowlOnlyInTheFirstTwoSeasons(int year, int bowlId)
        {
            Assert.AreEqual(bowlId, CFBBowl.LookupBowlId(year, XboxBowlRow, null));
        }
    }
}
