using System.Linq;

namespace BeTheJudge
{
    /// <summary>
    /// Scores a written judgment against the case's hidden answer key.
    /// The verdict itself is scored by VerdictJudge (same numbers as before); this class adds
    /// points for the REASONING: right article, real proof for each element, pinpointing what can't be proven.
    /// </summary>
    public static class JudgmentChecker
    {
        const int HeavierThanProven = -20;
        const int LighterThanProven = -8;
        const int CorrectedCharge = 2;
        const int WeakProofPerElement = -3;
        const int PinpointedMissingProof = 2;
        const int CitedContradiction = 1;
        const int RefutedDefence = 1;
        const int BackedFactor = 1;
        const int UnsupportedFactor = -2;

        public static VerdictResult Evaluate(CaseModel c, JudgmentDraft draft, LawBook book, SaveData run, int hintsUsed = 0)
        {
            var decision = draft.ToDecision(book);
            var result = VerdictJudge.Evaluate(c, decision.AsJudgeDecision, AnswerKey.UsesIllegalEvidence(c, draft), run);
            var offense = book.Find(draft.OffenseId);

            if (decision.Verdict == DraftVerdict.Guilty && offense != null && c.truthIsGuilt)
            {
                var correct = book.Find(c.CorrectStatuteId);
                if (correct != null && offense.id != correct.id)
                {
                    // Convicted under the wrong article: the charged crime when only a lesser one was proven, or the reverse.
                    // VerdictJudge already credited a "right verdict" (and sentence/press bonuses); a wrong charge earns none of them.
                    result.outcome = VerdictOutcome.WrongCharge;
                    result.breakdown.RemoveAll(l => l.Points > 0);
                    bool heavier = offense.lesserIncludedIds.Contains(correct.id);
                    result.breakdown.Add(heavier
                        ? new ScoreLine("Convicted of a heavier crime than proven", HeavierThanProven)
                        : new ScoreLine("Convicted of a lighter crime than proven", LighterThanProven));
                }
                else
                {
                    if (correct != null && correct.id != c.chargeStatuteId)
                        result.breakdown.Add(new ScoreLine("Corrected the charge", CorrectedCharge));
                    foreach (var e in offense.elements.Where(e => !c.ProvesElement(e.id, draft.CitedFact(e.id))))
                    {
                        var element = e;
                        result.breakdown.Add(new ScoreLine("Weak proof for: {0}", WeakProofPerElement, () => element.Text));
                    }
                }
            }

            // Pinpointing the unproven condition: for an innocent defendant, or when the only proof is illegal (Art. 31).
            if (decision.Verdict == DraftVerdict.NotGuiltyNoProof && (!c.truthIsGuilt || c.guiltNeedsIllegalEvidence))
            {
                string pinpointed = AnswerKey.PinpointedElement(c, draft);
                if (pinpointed != null)
                {
                    result.breakdown.Add(new ScoreLine("Pinpointed what could not be proven", PinpointedMissingProof));
                    if (c.refutingFactIds.Contains(draft.CitedFact(pinpointed)))
                        result.breakdown.Add(new ScoreLine("Cited the evidence that contradicts the charge", CitedContradiction));
                }
            }

            // Sentencing factors: credit for each one backed by a real fact, a penalty for an invented one.
            if (decision.Verdict == DraftVerdict.Guilty && c.truthIsGuilt)
                foreach (var f in draft.BackedFactors)
                {
                    var factor = f;
                    result.breakdown.Add(c.ProvesFactor(f, draft.FactorFact(f))
                        ? new ScoreLine("Backed a sentencing factor: {0}", BackedFactor, () => SentencingFactors.Label(factor))
                        : new ScoreLine("Unsupported sentencing factor: {0}", UnsupportedFactor, () => SentencingFactors.Label(factor)));
                }

            // Rejected a false defence by citing the fact that disproves one of its conditions.
            var defence = book.Find(draft.JustificationId);
            if (decision.Verdict == DraftVerdict.Guilty && c.truthIsGuilt && defence != null &&
                defence.elements.Any(e => draft.IsUnproven(e.id) && c.refutingFactIds.Contains(draft.CitedFact(e.id))))
                result.breakdown.Add(new ScoreLine("Cited the evidence against the defence", RefutedDefence));

            if (hintsUsed >= ClerkAdvisor.MaxSteps)
                result.breakdown.Add(new ScoreLine("Asked the clerk for the answer", -ClerkAdvisor.AnswerReputationCost));

            return result;
        }
    }
}
