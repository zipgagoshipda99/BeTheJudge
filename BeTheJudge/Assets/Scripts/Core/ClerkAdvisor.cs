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

        public static int CourtTimeCost(int step) => step >= 2 ? 1 : 0;

        enum Issue { NotProven, OverCharged, Defence, Proven }

        static Issue IssueOf(CaseModel c)
        {
            if (!c.truthIsGuilt && !string.IsNullOrEmpty(c.unprovenElementId)) return Issue.NotProven;
            if (c.CorrectStatuteId != c.chargeStatuteId) return Issue.OverCharged;
            if (!string.IsNullOrEmpty(c.defenseStatuteId)) return Issue.Defence;
            return Issue.Proven;
        }

        /// <summary>The facts that decide the case: those that contradict a claim, else those that prove the charge.</summary>
        static List<Fact> KeyFacts(CaseModel c)
        {
            var ids = c.refutingFactIds.Count > 0 ? c.refutingFactIds : c.proofs.SelectMany(p => p.factIds).ToList();
            return ids.Select(c.FindFact).Where(f => f.HasValue).Select(f => f.Value).ToList();
        }

        public static string Hint(CaseModel c, LawBook book, int step)
        {
            var issue = IssueOf(c);
            var facts = KeyFacts(c);
            string fact = facts.Count > 0 ? facts[0].Text : "";
            var charge = book.Find(c.chargeStatuteId);

            switch (step)
            {
                case 1:
                    return issue switch
                    {
                        Issue.NotProven => Loc.F("Your Honor, the point in dispute seems to be {0}: \"{1}\"",
                            ElementTag(charge, c.unprovenElementId), ElementText(charge, c.unprovenElementId)),
                        Issue.OverCharged => Loc.F("Your Honor, the charge also needs this: \"{0}\" I'm not sure that part holds up.",
                            MissingElement(charge, book.Find(c.CorrectStatuteId))?.Text ?? ""),
                        Issue.Defence => Loc.F("Your Honor, the defence claims {0}. Whether that holds up decides this case.",
                            book.Find(c.defenseStatuteId)?.Title ?? ""),
                        _ => Loc.T("Your Honor, the facts don't seem to be in dispute. Back each condition with the evidence.")
                    };
                case 2:
                    var docs = facts.Select(f => f.Document).Distinct().Take(2).Select(d => d.Title);
                    return Loc.F("Look closely at: {0}.", string.Join(" · ", docs));
                default:
                    return issue switch
                    {
                        Issue.NotProven => Loc.F("{0}: not proven. Contrary evidence: \"{1}\"", ElementTag(charge, c.unprovenElementId), fact),
                        Issue.OverCharged => Loc.F("Only {0} is proven. Correct the charge in the criminal code. Evidence: \"{1}\"",
                            book.Find(c.CorrectStatuteId)?.Title ?? "", fact),
                        Issue.Defence => c.truthIsGuilt
                            ? Loc.F("{0} does not hold up. Evidence: \"{1}\"", book.Find(c.defenseStatuteId)?.Title ?? "", fact)
                            : Loc.F("{0} holds up. Evidence: \"{1}\"", book.Find(c.defenseStatuteId)?.Title ?? "", fact),
                        _ => Loc.F("Every condition is proven. For example: \"{0}\"", fact)
                    };
            }
        }

        static string ElementTag(Statute s, string elementId)
        {
            int i = s?.elements.FindIndex(e => e.id == elementId) ?? -1;
            return i >= 0 ? Loc.F("Element {0}", i + 1) : "";
        }

        static string ElementText(Statute s, string elementId) => s?.elements.Find(e => e.id == elementId)?.Text ?? "";

        /// <summary>The element the charge has and the proven (lesser) crime lacks, e.g. robbery's violence.</summary>
        static StatuteElement MissingElement(Statute charge, Statute proven) =>
            charge?.elements.FirstOrDefault(e => proven == null || !proven.elements.Exists(x => x.concept == e.concept));
    }
}
