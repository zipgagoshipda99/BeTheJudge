using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge.UI
{
    /// <summary>
    /// Shared wording that ties facts and judgment elements together, so the case file and the judgment
    /// show the same "Element 2" / "Ellen Park's statement" labels (the link the judge sees both ways).
    /// </summary>
    public static class CitationLabels
    {
        /// <summary>"Element 2" for the applied offense, "Self-defence 1" for a defence.</summary>
        public static string ElementTag(LawBook book, JudgmentDraft draft, string elementId)
        {
            var offense = book.Find(draft.OffenseId);
            int i = offense?.elements.FindIndex(e => e.id == elementId) ?? -1;
            if (i >= 0) return Loc.F("Element {0}", i + 1);
            var just = book.Find(draft.JustificationId);
            int j = just?.elements.FindIndex(e => e.id == elementId) ?? -1;
            return j >= 0 ? $"{just.Title} {j + 1}" : "";
        }

        /// <summary>All the places a fact is cited, e.g. "Element 2, Element 3".</summary>
        public static string CitedIn(LawBook book, JudgmentDraft draft, string factId)
        {
            var tags = draft.CitingElements(factId).Select(e => ElementTag(book, draft, e)).Where(t => t.Length > 0).ToList();
            return tags.Count == 0 ? "" : string.Join(", ", tags);
        }

        /// <summary>"Ellen Park's statement · Prosecution" in a muted, smaller line under the fact.</summary>
        public static string SourceLine(Fact f) =>
            $"<size=85%><color=#6A3E14>— {f.Source} · {EvidenceModel.SideLabel(f.Document.submittedBy)}</color></size>";

        public static IEnumerable<IGrouping<CaseDocument, Fact>> ByDocument(IEnumerable<Fact> facts) =>
            facts.GroupBy(f => f.Document);
    }
}
