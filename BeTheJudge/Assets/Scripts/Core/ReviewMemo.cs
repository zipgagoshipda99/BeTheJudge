using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>
    /// The appeal court's short memo on one judgment: what was missed, the fact that should have been cited,
    /// and why. Shown in the Day Summary (and right after each case on Day 1, the probation day).
    /// Built from the answer data, so every case gets a memo without extra writing.
    /// </summary>
    public static class ReviewMemo
    {
        public static List<string> Write(CaseModel c, JudgmentDraft draft, LawBook book, VerdictOutcome outcome)
        {
            var lines = new List<string>();
            if (draft == null) return lines;
            var offense = book.Find(draft.OffenseId);
            var charge = book.Find(c.chargeStatuteId);
            var proven = book.Find(c.CorrectStatuteId);
            var defence = book.Find(draft.JustificationId);
            var keyFact = AnswerKey.KeyFacts(c).FirstOrDefault();
            string Quote(Fact? f) => f.HasValue ? $"\"{f.Value.Text}\"" : "";

            switch (outcome)
            {
                case VerdictOutcome.WrongCharge:
                    if (offense != null && offense.lesserIncludedIds.Contains(c.CorrectStatuteId))
                        lines.Add(Loc.F("Only {0} was proven. Nothing proves: \"{1}\" Contrary evidence: {2}",
                            proven?.Title ?? "", AnswerKey.MissingElement(charge, proven)?.Text ?? "", Quote(keyFact)));
                    else
                        lines.Add(Loc.F("The heavier crime, {0}, was proven. There was no reason to correct the charge.", proven?.Title ?? ""));
                    break;

                case VerdictOutcome.WrongfulConviction:
                {
                    string tag = AnswerKey.ElementTag(charge, c.unprovenElementId);
                    string text = charge?.elements.Find(e => e.id == c.unprovenElementId)?.Text ?? "";
                    lines.Add(Loc.F("{0} \"{1}\" was never proven. Contrary evidence: {2}", tag, text, Quote(keyFact)));
                    break;
                }

                case VerdictOutcome.WrongfulAcquittal:
                    if (draft.Evaluate(book) == DraftVerdict.NotGuiltyJustified && defence != null)
                        lines.Add(Loc.F("{0} did not hold up. Evidence: {1}", defence.Title, Quote(keyFact)));
                    else if (offense != null)
                        foreach (var e in offense.elements.Where(e => draft.IsUnproven(e.id)))
                            lines.Add(Loc.F("{0} \"{1}\" was proven. Proof: {2}",
                                AnswerKey.ElementTag(offense, e.id), e.Text, Quote(AnswerKey.ProofFor(c, book, e))));
                    break;

                case VerdictOutcome.Partial:
                    lines.Add(Loc.F("Right verdict, but the usual sentence here is: {0}.", CaseModel.SentenceLabel(c.correctSentence)));
                    break;
            }

            // A right verdict can still rest on weak citations.
            if (outcome is VerdictOutcome.Correct or VerdictOutcome.Partial && c.truthIsGuilt && offense != null)
                foreach (var e in offense.elements.Where(e => draft.CitedFact(e.id) != null && !AnswerKey.Proves(c, book, e, draft.CitedFact(e.id))))
                    lines.Add(Loc.F("{0} \"{1}\": your citation doesn't prove it. Proof: {2}",
                        AnswerKey.ElementTag(offense, e.id), e.Text, Quote(AnswerKey.ProofFor(c, book, e))));

            if (lines.Count == 0) lines.Add(Loc.T("No problems found in your reasoning."));
            return lines;
        }
    }
}
