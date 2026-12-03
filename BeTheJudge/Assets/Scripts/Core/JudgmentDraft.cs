using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    public enum DraftVerdict
    {
        Incomplete,          // something is missing; the gavel won't come down
        Guilty,              // every element of the offense is backed by a fact, and a sentence is chosen
        NotGuiltyNoProof,    // at least one element is marked "not proven"
        NotGuiltyJustified   // a justification (e.g. self-defence) is applied and all its elements are backed
    }

    /// <summary>
    /// The judgment the player writes: which article applies, which fact backs each element,
    /// which elements are not proven, an optional justification, and the sentence.
    /// Pure data + completeness rules; whether it is RIGHT is JudgmentChecker's job.
    /// </summary>
    public class JudgmentDraft
    {
        public string OffenseId { get; private set; }
        /// <summary>The article the prosecution charged. The offense can only be this or a lesser crime it includes.</summary>
        public string ChargeId => charge?.id;
        public bool IsReduced => charge != null && OffenseId != charge.id;

        /// <summary>The article line shown on the judgment, case summary and press: "Charged: X -> Found: Y" once corrected.</summary>
        public string ArticleLine => offense == null ? ""
            : IsReduced ? Loc.F("Charged: {0}  \u2192  Found: {1}", charge.NumberAndTitle, offense.NumberAndTitle)
            : offense.NumberAndTitle;
        public string JustificationId { get; private set; }
        /// <summary>The defence the defendant raised (e.g. self-defence). It stays on the paper until the judge rules on it.</summary>
        public string RaisedDefenceId { get; private set; }
        public SentenceTier? Sentence { get; private set; }

        readonly Dictionary<string, string> cited = new();   // elementId -> factId (offense or justification)
        readonly HashSet<string> unproven = new();            // offense elementIds marked "not proven"
        readonly Dictionary<SentencingFactor, string> factors = new(); // sentencing factor -> fact backing it
        Statute charge;
        Statute offense;

        /// <summary>Starts the judgment from the indictment: the charged article is applied, and the defence's claim if any.</summary>
        public void Begin(Statute chargedArticle, Statute raisedDefence = null)
        {
            cited.Clear();
            unproven.Clear();
            factors.Clear();
            charge = chargedArticle;
            offense = chargedArticle;
            OffenseId = chargedArticle?.id;
            Sentence = null;
            RaisedDefenceId = raisedDefence != null && raisedDefence.kind == StatuteKind.Justification ? raisedDefence.id : null;
            JustificationId = RaisedDefenceId;
        }

        /// <summary>The court may only find the charged crime or a lighter crime it contains (never heavier, never unrelated).</summary>
        public bool CanReduceTo(Statute s) =>
            charge != null && s != null && s.kind == StatuteKind.Offense &&
            (s.id == charge.id || charge.lesserIncludedIds.Contains(s.id));

        /// <summary>
        /// Corrects the offense. Citations and "not proven" marks move to the element with the same concept;
        /// marks on elements the new article doesn't have are dropped.
        /// </summary>
        public bool ReduceTo(Statute s)
        {
            if (!CanReduceTo(s)) return false;
            if (s.id == OffenseId) return true;
            foreach (var oldEl in offense.elements)
            {
                var newEl = string.IsNullOrEmpty(oldEl.concept) ? null : s.elements.Find(e => e.concept == oldEl.concept);
                if (newEl != null && cited.TryGetValue(oldEl.id, out var fact)) cited[newEl.id] = fact;
                if (newEl != null && unproven.Contains(oldEl.id)) unproven.Add(newEl.id);
                cited.Remove(oldEl.id);
                unproven.Remove(oldEl.id);
            }
            offense = s;
            OffenseId = s.id;
            if (Sentence.HasValue && !s.Allows(Sentence.Value)) Sentence = null;
            return true;
        }

        public void ApplyStatute(Statute s)
        {
            // Offenses change only through Begin / ReduceTo; this applies a defence (e.g. self-defence).
            if (s == null || s.kind != StatuteKind.Justification || JustificationId == s.id || RaisedDefenceId != null) return;
            if (JustificationId != null) ClearElementsOf(JustificationId);
            JustificationId = s.id;
        }

        public void RemoveJustification()
        {
            if (RaisedDefenceId != null) return;   // the judge must rule on a raised defence, not hide it
            if (JustificationId != null) ClearElementsOf(JustificationId);
            JustificationId = null;
        }

        void ClearElementsOf(string statuteId)
        {
            foreach (var key in cited.Keys.Where(k => k.StartsWith(statuteId + ".")).ToList()) cited.Remove(key);
            unproven.RemoveWhere(k => k.StartsWith(statuteId + "."));
        }

        public void Cite(string elementId, string factId) => cited[elementId] = factId;
        public void Uncite(string elementId) => cited.Remove(elementId);
        public string CitedFact(string elementId) => cited.TryGetValue(elementId, out var f) ? f : null;
        public IEnumerable<string> CitingElements(string factId) => cited.Where(kv => kv.Value == factId).Select(kv => kv.Key);
        /// <summary>Facts cited as proof (not those cited as contrary evidence under "not proven").</summary>
        public IEnumerable<string> ProofFacts => cited.Where(kv => !unproven.Contains(kv.Key)).Select(kv => kv.Value);

        /// <summary>Answers "proven" with the fact that backs it (clears a "not proven" answer).</summary>
        public void AnswerProven(string elementId, string factId)
        {
            unproven.Remove(elementId);
            cited[elementId] = factId;
        }

        /// <summary>Answers "not proven". A supporting fact cited earlier is dropped; a contradicting one may be cited after.</summary>
        public void AnswerUnproven(string elementId)
        {
            cited.Remove(elementId);
            unproven.Add(elementId);
        }

        public void SetUnproven(string elementId, bool value)
        {
            if (value) unproven.Add(elementId);
            else unproven.Remove(elementId);
        }

        public bool IsUnproven(string elementId) => unproven.Contains(elementId);
        public IEnumerable<string> UnprovenElements => unproven;

        /// <summary>Chooses the sentence; a tier the applied article doesn't allow is ignored.</summary>
        public void SetSentence(SentenceTier? tier)
        {
            if (tier.HasValue && offense != null && !offense.Allows(tier.Value)) return;
            Sentence = tier;
        }

        // ---- Sentencing factors ----
        public void CiteFactor(SentencingFactor f, string factId) => factors[f] = factId;
        public void UnciteFactor(SentencingFactor f) => factors.Remove(f);
        public string FactorFact(SentencingFactor f) => factors.TryGetValue(f, out var id) ? id : null;
        public IEnumerable<SentencingFactor> BackedFactors => factors.Keys;

        /// <summary>The sentence the backed factors point to for the applied article.</summary>
        public SentenceTier RecommendedSentence => SentencingFactors.Recommend(offense, factors.Keys);

        /// <summary>The defence was answered "not proven" on at least one condition.</summary>
        public bool DefenceRejected(LawBook book) =>
            book.Find(JustificationId) is { } j && j.elements.Exists(e => unproven.Contains(e.id));

        public DraftVerdict Evaluate(LawBook book)
        {
            var offense = book.Find(OffenseId);
            if (offense == null) return DraftVerdict.Incomplete;

            var justification = book.Find(JustificationId);
            if (justification != null && justification.elements.All(e => cited.ContainsKey(e.id) && !unproven.Contains(e.id)))
                return DraftVerdict.NotGuiltyJustified;

            if (offense.elements.Any(e => unproven.Contains(e.id)))
                return DraftVerdict.NotGuiltyNoProof;

            // A defence on the paper must be ruled on: shown (acquittal above) or rejected on some condition.
            if (justification != null && !DefenceRejected(book))
                return DraftVerdict.Incomplete;

            if (offense.elements.All(e => cited.ContainsKey(e.id)) && Sentence.HasValue)
                return DraftVerdict.Guilty;

            return DraftVerdict.Incomplete;
        }

        /// <summary>Converts the draft into the verdict the scoring rules understand.</summary>
        public DraftRuling ToDecision(LawBook book) => new(Evaluate(book), Sentence ?? SentenceTier.Fine);
    }

    /// <summary>The bare ruling taken from a finished draft.</summary>
    public readonly struct DraftRuling
    {
        public readonly DraftVerdict Verdict;
        public readonly SentenceTier Sentence;

        public DraftRuling(DraftVerdict verdict, SentenceTier sentence)
        {
            Verdict = verdict;
            Sentence = sentence;
        }

        public bool Guilty => Verdict == DraftVerdict.Guilty;
        public JudgeDecision AsJudgeDecision => new() { guilty = Guilty, sentence = Sentence };
    }
}
