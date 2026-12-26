using System;
using System.Collections.Generic;
using System.Linq;

namespace NCAA14Utility.Scheduling
{
    public class MACSchedule : ScheduleBase
    {
        public MACSchedule(int year) : base(year, 13, ScheduleHelpers.MAC, nameof(ScheduleHelpers.MAC))
        {
        }

        protected override Func<Dictionary<int, int[]>>[] Creators => new Func<Dictionary<int, int[]>>[] {
            CreateX, CreateY,
            CreateZ, CreateP,
            CreateQ, CreateX,
            CreateY, CreateZ,
            CreateP, CreateQ,
        };

        protected override int InitialYear => 2589;

        // EADBEditor's MACLocks; which pair of rivalries ends the season goes by the year
        protected override Func<int, int, int?>[] LockChecks => Array.Empty<Func<int, int, int?>>();

        // the last Saturday in October off; UMass, which ends its season against UConn, is never the team playing that week
        public override int? ConferenceByeWeek => LastWeekOfOctober;

        public override IReadOnlyCollection<int> ByeWeekGameExempt => new[] { UMass };

        public static Dictionary<int, int[]> CreateP()
        {
            return new List<KeyValuePair<int, int[]>>
            {
    Akron.Create(MiamiOH, Buffalo, UMass, WMU),
    KentSt.Create(Akron, BallSt, UMass, EMU),
    BGSU.Create(KentSt, BallSt, Ohio, WMU),
    Toledo.Create(KentSt, BGSU, Buffalo, CMU),
    NIU.Create(KentSt, Toledo, MiamiOH, WMU),
    BallSt.Create(Akron, NIU, UMass, EMU),
    MiamiOH.Create(BGSU, Toledo, BallSt, EMU),
    Ohio.Create(Akron, NIU, MiamiOH, CMU),
    Buffalo.Create(BGSU, BallSt, Ohio, CMU),
    UMass.Create(Toledo, NIU, Ohio, Buffalo),
    EMU.Create(Akron, BGSU, NIU, CMU),
    CMU.Create(KentSt, MiamiOH, UMass, WMU),
    WMU.Create(Toledo, Ohio, Buffalo, EMU),
            }.Create();
        }

        public static Dictionary<int, int[]> CreateQ()
        {
            return new List<KeyValuePair<int, int[]>>
            {
    Akron.Create(Toledo, NIU, UMass, CMU),
    KentSt.Create(Akron, NIU, MiamiOH, WMU),
    BGSU.Create(Akron, KentSt, Buffalo, UMass),
    Toledo.Create(BGSU, BallSt, Ohio, EMU),
    NIU.Create(BGSU, Toledo, Buffalo, CMU),
    BallSt.Create(BGSU, NIU, Ohio, CMU),
    MiamiOH.Create(Akron, Toledo, BallSt, WMU),
    Ohio.Create(KentSt, MiamiOH, UMass, EMU),
    Buffalo.Create(KentSt, MiamiOH, Ohio, EMU),
    UMass.Create(BallSt, MiamiOH, Buffalo, WMU),
    EMU.Create(KentSt, NIU, UMass, CMU),
    CMU.Create(BGSU, Toledo, Buffalo, WMU),
    WMU.Create(Akron, BallSt, Ohio, EMU),
            }.Create();
        }
        public static Dictionary<int, int[]> CreateX()
        {
            return new List<KeyValuePair<int, int[]>>
            {
    Akron.Create(BallSt, Ohio, UMass, EMU),
    KentSt.Create(Akron, Toledo, Buffalo, CMU),
    BGSU.Create(KentSt, NIU, MiamiOH, EMU),
    Toledo.Create(Akron, BGSU, UMass, WMU),
    NIU.Create(Toledo, Ohio, UMass, CMU),
    BallSt.Create(Toledo, NIU, Buffalo, WMU),
    MiamiOH.Create(KentSt, NIU, BallSt, WMU),
    Ohio.Create(BGSU, BallSt, MiamiOH, CMU),
    Buffalo.Create(Akron, NIU, MiamiOH, Ohio),
    UMass.Create(KentSt, BGSU, Buffalo, EMU),
    EMU.Create(Toledo, BallSt, Ohio, CMU),
    CMU.Create(Akron, MiamiOH, UMass, WMU),
    WMU.Create(KentSt, BGSU, Buffalo, EMU),
            }.Create();
        }

        public static Dictionary<int, int[]> CreateY()
        {
            return new List<KeyValuePair<int, int[]>>
            {
    Akron.Create(BGSU, Buffalo, UMass, WMU),
    KentSt.Create(Akron, Ohio, UMass, EMU),
    BGSU.Create(KentSt, BallSt, Ohio, CMU),
    Toledo.Create(KentSt, BGSU, MiamiOH, Buffalo),
    NIU.Create(Akron, Toledo, MiamiOH, EMU),
    BallSt.Create(Akron, KentSt, NIU, EMU),
    MiamiOH.Create(Akron, BallSt, UMass, CMU),
    Ohio.Create(Toledo, NIU, MiamiOH, WMU),
    Buffalo.Create(BGSU, BallSt, Ohio, WMU),
    UMass.Create(Toledo, NIU, Buffalo, CMU),
    EMU.Create(BGSU, MiamiOH, Buffalo, CMU),
    CMU.Create(KentSt, BallSt, Ohio, WMU),
    WMU.Create(Toledo, NIU, UMass, EMU),
            }.Create();
        }

        public static Dictionary<int, int[]> CreateZ()
        {
            return new List<KeyValuePair<int, int[]>>
            {
    Akron.Create(Toledo, NIU, UMass, CMU),
    KentSt.Create(Akron, NIU, BallSt, MiamiOH),
    BGSU.Create(Akron, KentSt, UMass, WMU),
    Toledo.Create(BGSU, BallSt, Ohio, CMU),
    NIU.Create(BGSU, Toledo, Buffalo, WMU),
    BallSt.Create(NIU, Ohio, UMass, CMU),
    MiamiOH.Create(BGSU, BallSt, Buffalo, EMU),
    Ohio.Create(Akron, KentSt, MiamiOH, EMU),
    Buffalo.Create(KentSt, Toledo, Ohio, EMU),
    UMass.Create(MiamiOH, Ohio, Buffalo, WMU),
    EMU.Create(Akron, Toledo, UMass, CMU),
    CMU.Create(BGSU, NIU, Buffalo, WMU),
    WMU.Create(KentSt, BallSt, MiamiOH, EMU),
            }.Create();
        }
    }
}