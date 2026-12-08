using System;

namespace BeTheJudge
{
    /// <summary>
    /// The scoring rules: compares a JudgeDecision with the case's hidden truth.
    /// Stateless; all verdict tuning numbers live here (upgrade numbers live in UpgradeEffects).
    /// </summary>
    public static class VerdictJudge
    {
        const int SentenceBonus = 2;
        const int OffByTwoSentence = -5;
        const int LawfulReleaseScore = 4;
        static readonly int[] WrongfulConvictionPenalty = { 20, 27, 35 }; // by sentence: fine / probation / prison

        static int CorrectVerdictScore(int severity) => 3 + (severity - 1);               // 3 / 4 / 5 (penalties stay large: trust is slow to earn, quick to lose)
        static int WrongfulAcquittalPenalty(int severity) => 20 + (severity - 1) * 7;      // 20 / 27 / 34

        /// <param name="illegalEvidenceAdmitted">True if the judge let the court use any illegally collected evidence.</param>
        public static VerdictResult Evaluate(CaseModel c, JudgeDecision d, bool illegalEvidenceAdmitted, SaveData run)
        {
            var r = new VerdictResult { caseModel = c };

            if (!d.guilty)
            {
                if (!c.truthIsGuilt)
                {
                    r.outcome = VerdictOutcome.Correct;
                    Add(r, "Right verdict", CorrectVerdictScore(c.severity));
                }
                else if (c.guiltNeedsIllegalEvidence && !illegalEvidenceAdmitted)
                {
                    r.outcome = VerdictOutcome.LawfulRelease;
                    Add(r, "Followed the law (no legal proof)", LawfulReleaseScore);
                }
                else
                {
                    r.outcome = VerdictOutcome.WrongfulAcquittal;
                    Add(r, "Released a guilty person", -WrongfulAcquittalPenalty(c.severity));
                }
            }
            else if (!c.truthIsGuilt)
            {
                r.outcome = VerdictOutcome.WrongfulConviction;
                var s = d.sentence;
                Add(r, "Punished an innocent person ({0})", -WrongfulConvictionPenalty[(int)s], () => CaseModel.SentenceLabel(s));
            }
            else
            {
                Add(r, "Right verdict", CorrectVerdictScore(c.severity));
                int distance = Math.Abs((int)d.sentence - (int)c.correctSentence);
                bool harsh = d.sentence > c.correctSentence;
                if (distance == 0)
                {
                    r.outcome = VerdictOutcome.Correct;
                    Add(r, "Fair sentence", SentenceBonus);
                }
                else if (distance == 1)
                {
                    r.outcome = VerdictOutcome.Partial;
                    Add(r, harsh ? "Sentence a bit too harsh" : "Sentence a bit too light", UpgradeEffects.OffByOneSentenceScore(run));
                }
                else
                {
                    r.outcome = VerdictOutcome.Partial;
                    Add(r, harsh ? "Sentence far too harsh" : "Sentence far too light", OffByTwoSentence);
                }
            }

            // Procedure: a guilty verdict that leans on illegal evidence will not survive appeal.
            r.reliedOnIllegalEvidence = d.guilty && c.HasIllegalEvidence &&
                                        (illegalEvidenceAdmitted || c.guiltNeedsIllegalEvidence);
            if (r.reliedOnIllegalEvidence)
                Add(r, "Verdict relies on illegally collected evidence", -c.illegalEvidencePenalty);

            int bonus = UpgradeEffects.RightVerdictBonus(run);
            if (r.TruthMatched && bonus > 0)
                Add(r, "Good press (upgrade)", bonus);

            return r;
        }

        static void Add(VerdictResult r, string key, int points, Func<string> arg = null) =>
            r.breakdown.Add(new ScoreLine(key, points, arg));
    }
}
