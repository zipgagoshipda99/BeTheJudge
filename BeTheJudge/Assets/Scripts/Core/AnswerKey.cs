using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>
    /// Reads a case's hidden answer data in the terms the player works with (conditions and facts).
    /// Shared by the clerk's hints, the clerk's check and the review memo, so they always agree.
    /// </summary>
    public static class AnswerKey
    {
        /// <summary>
        /// The element of the crime actually proven that asks the same question as this element (by concept),
        /// e.g. robbery's "took it" maps to theft's "took it". Falls back to the element itself.
        /// </summary>
        public static string TargetElementId(CaseModel c, LawBook book, StatuteElement e)
        {
            if (string.IsNullOrEmpty(e.concept)) return e.id;
            var proven = book.Find(c.CorrectStatuteId);
            return proven?.elements.Find(x => x.concept == e.concept)?.id ?? e.id;
        }

        /// <summary>A fact that really proves this element, or null if nothing does.</summary>
        public static Fact? ProofFor(CaseModel c, LawBook book, StatuteElement e)
        {
            string target = TargetElementId(c, book, e);
            var proof = c.proofs.Find(p => p.elementId == target);
            return proof != null && proof.factIds.Count > 0 ? c.FindFact(proof.factIds[0]) : null;
        }

        public static bool Proves(CaseModel c, LawBook book, StatuteElement e, string factId) =>
            factId != null && c.ProvesElement(TargetElementId(c, book, e), factId);

        /// <summary>The facts that decide the case: those that contradict a claim, else those that prove the charge.</summary>
        public static List<Fact> KeyFacts(CaseModel c)
        {
            var ids = c.refutingFactIds.Count > 0 ? c.refutingFactIds : c.proofs.SelectMany(p => p.factIds).ToList();
            return ids.Select(c.FindFact).Where(f => f.HasValue).Select(f => f.Value).ToList();
        }

        /// <summary>The element the charge has and the proven (lesser) crime lacks, e.g. robbery's violence.</summary>
        public static StatuteElement MissingElement(Statute charge, Statute proven) =>
            charge?.elements.FirstOrDefault(e => proven == null || !proven.elements.Exists(x => x.concept == e.concept));

        /// <summary>The judgment uses a fact from an illegally collected document as proof (Art. 31).</summary>
        /// <summary>Every fact that could prove this condition came from an illegally collected document (Art. 31).</summary>
        public static bool RestsOnIllegalEvidence(CaseModel c, string elementId)
        {
            var proof = c.proofs.Find(p => p.elementId == elementId);
            if (proof == null || proof.factIds.Count == 0) return false;
            return proof.factIds.All(id => c.FindFact(id) is { } f && f.Document.collectedIllegally);
        }

        /// <summary>The condition the judge pinpointed as unproven, if it is one that really fails:
        /// the case's missing condition, or (when guilt needs illegal evidence) any condition only illegal evidence proves.</summary>
        public static string PinpointedElement(CaseModel c, JudgmentDraft draft)
        {
            if (!string.IsNullOrEmpty(c.unprovenElementId) && draft.IsUnproven(c.unprovenElementId)) return c.unprovenElementId;
            if (!c.guiltNeedsIllegalEvidence) return null;
            return draft.UnprovenElements.FirstOrDefault(id => RestsOnIllegalEvidence(c, id));
        }

        public static bool UsesIllegalEvidence(CaseModel c, JudgmentDraft draft) =>
            draft.ProofFacts.Any(id => c.FindFact(id) is { } f && f.Document.collectedIllegally);

        /// <summary>The documents collected illegally in this case, by title.</summary>
        public static string IllegalDocuments(CaseModel c) =>
            string.Join(" \u00b7 ", c.documents.Where(d => d.collectedIllegally).Select(d => d.Title));

        public static string ElementTag(Statute s, string elementId)
        {
            int i = s?.elements.FindIndex(e => e.id == elementId) ?? -1;
            return i >= 0 ? Loc.F("Element {0}", i + 1) : "";
        }
    }
}
