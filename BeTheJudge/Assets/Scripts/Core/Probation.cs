using System.Linq;

namespace BeTheJudge
{
    /// <summary>Day 1 is the new judge's probation: wrong calls cost half, and nobody is fired on the first day.</summary>
    public static class Probation
    {
        public const int Day = 1;

        public static bool Applies(int day) => day == Day;

        /// <summary>Adds a line that gives back half of the case's penalties.</summary>
        public static void Apply(VerdictResult result)
        {
            int penalty = result.breakdown.Where(l => l.Points < 0).Sum(l => l.Points);
            int refund = -penalty / 2;
            if (refund > 0) result.breakdown.Add(new ScoreLine("Probation: half the penalty", refund));
        }

        /// <summary>The lowest reputation the probation day can leave.</summary>
        public const int MinReputation = 1;
    }
}
