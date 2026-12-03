using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>
    /// The law clerk's advice, in three steps the judge asks for one at a time:
    /// 1) the point in dispute (free), 2) where to look (1 court time), 3) the answer (1 court time + reputation).
    /// Built only from the case's answer data, so every case gets hints without extra writing.
    /// </summary>
    public static class ClerkAdvisor
    {
        public const int MaxSteps = 3;
        public const int AnswerReputationCost = 3;
        /// <summary>The clerk's check before the gavel: once per case, for this much court time.</summary>
        public const int ReviewCost = 1;

        /// <summary>
        /// How many citations back a condition with a fact that doesn't really prove it. Only a count, never which one.
        /// Conditions are matched by concept to the crime actually proven, so a wrong article shows up only
        /// through the condition it can't prove (e.g. robbery's violence), not as "everything is wrong".
        /// </summary>
        public static int WeakCitations(CaseModel c, JudgmentDraft draft, LawBook book)
        {
            var offense = book.Find(draft.OffenseId);
            if (offense == null) return 0;
            int weak = 0;
            foreach (var e in offense.elements)
            {
                var fact = draft.CitedFact(e.id);
                if (fact == null || draft.IsUnproven(e.id)) continue;
                if (!AnswerKey.Proves(c, book, e, fact)) weak++;
            }
            return weak;
        }

        public static int CourtTimeCost(int step) => step >= 2 ? 1 : 0;

        enum Issue { NotProven, Illegal, OverCharged, Defence, Proven }

        static Issue IssueOf(CaseModel c)
        {
            if (c.guiltNeedsIllegalEvidence && !string.IsNullOrEmpty(c.unprovenElementId)) return Issue.Illegal;
            if (!c.truthIsGuilt && !string.IsNullOrEmpty(c.unprovenElementId)) return Issue.NotProven;
            if (c.CorrectStatuteId != c.chargeStatuteId) return Issue.OverCharged;
            if (!string.IsNullOrEmpty(c.defenseStatuteId)) return Issue.Defence;
            return Issue.Proven;
        }


        public static string Hint(CaseModel c, LawBook book, int step)
        {
            var issue = IssueOf(c);
            var facts = AnswerKey.KeyFacts(c);
            string fact = facts.Count > 0 ? facts[0].Text : "";
            var charge = book.Find(c.chargeStatuteId);

            switch (step)
            {
                case 1:
                    return issue switch
                    {
                        Issue.NotProven => Loc.F("Your Honor, the point in dispute seems to be {0}: \"{1}\"",
                            AnswerKey.ElementTag(charge, c.unprovenElementId), ElementText(charge, c.unprovenElementId)),
                        Issue.Illegal => Loc.F("Your Honor, look at how the proof for {0} was collected.",
                            AnswerKey.ElementTag(charge, c.unprovenElementId)),
                        Issue.OverCharged => Loc.F("Your Honor, the charge also needs this: \"{0}\" I'm not sure that part holds up.",
                            AnswerKey.MissingElement(charge, book.Find(c.CorrectStatuteId))?.Text ?? ""),
                        Issue.Defence => Loc.F("Your Honor, the defence claims {0}. Whether that holds up decides this case.",
                            book.Find(c.defenseStatuteId)?.Title ?? ""),
                        _ when c.refutingFactIds.Count > 0 => Loc.T("Your Honor, what's in dispute is the defendant's own explanation. Check it against the evidence."),
                        _ => Loc.T("Your Honor, the facts don't seem to be in dispute. Back each condition with the evidence.")
                    };
                case 2:
                    var docs = facts.Select(f => f.Document).Distinct().Take(2).Select(d => d.Title);
                    return Loc.F("Look closely at: {0}.", string.Join(" · ", docs));
                default:
                    return issue switch
                    {
                        Issue.NotProven => Loc.F("{0}: not proven. Contrary evidence: \"{1}\"", AnswerKey.ElementTag(charge, c.unprovenElementId), fact),
                        Issue.Illegal => Loc.F("{0} is proven only by illegally collected evidence ({1}). Art. 31: it can't be used, so it is not proven. Evidence: \"{2}\"",
                            AnswerKey.ElementTag(charge, c.unprovenElementId), AnswerKey.IllegalDocuments(c), fact),
                        Issue.OverCharged => Loc.F("Only {0} is proven. Correct the charge in the criminal code. Evidence: \"{1}\"",
                            book.Find(c.CorrectStatuteId)?.Title ?? "", fact),
                        Issue.Defence => c.truthIsGuilt
                            ? Loc.F("{0} does not hold up. Evidence: \"{1}\"", book.Find(c.defenseStatuteId)?.Title ?? "", fact)
                            : Loc.F("{0} holds up. Evidence: \"{1}\"", book.Find(c.defenseStatuteId)?.Title ?? "", fact),
                        _ => Loc.F("Every condition is proven. For example: \"{0}\"", fact)
                    };
            }
        }

        static string ElementText(Statute s, string elementId) => s?.elements.Find(e => e.id == elementId)?.Text ?? "";
    }
}
