using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>
    /// The judge's work on one case while it is open: which evidence was examined
    /// and how each piece of illegally collected evidence was ruled on.
    /// </summary>
    public class CaseSession
    {
        readonly HashSet<int> examined = new();
        readonly Dictionary<int, bool> illegalRulings = new(); // evidence index -> admitted?
        readonly List<ClueId> foundClues = new();               // in the order the judge found them

        readonly HashSet<string> collectedFacts = new();   // new format: facts picked up from documents
        readonly HashSet<string> reviewedDocuments = new(); // court-screen documents already put on the screen

        public CaseModel Case { get; }

        /// <summary>New format: the judgment the judge is writing for this case.</summary>
        public JudgmentDraft Draft { get; } = new();

        public CaseSession(CaseModel c) => Case = c;

        /// <summary>How many of the clerk's hint steps the judge has asked for on this case (0-3).</summary>
        public int HintsUsed { get; private set; }
        public void UseHint() => HintsUsed++;

        /// <summary>The clerk's check before the gavel: null until asked (once per case), then the weak-citation count.</summary>
        public int? ReviewResult { get; private set; }
        public void RecordReview(int weakCount) => ReviewResult = weakCount;

        // ---- New format: documents and facts ----

        public bool IsReviewed(string documentId) => reviewedDocuments.Contains(documentId);
        public void MarkReviewed(string documentId) => reviewedDocuments.Add(documentId);

        /// <summary>Court-screen documents (photo, video, body chart) must be reviewed before their facts can be picked up.</summary>
        public bool CanCollect(Fact fact) => !fact.Document.OnCourtScreen || IsReviewed(fact.Document.id);

        public bool IsCollected(string factId) => collectedFacts.Contains(factId);

        /// <summary>Picks up or puts back a fact. Putting it back also removes it from the judgment.</summary>
        public bool ToggleFact(string factId)
        {
            var fact = Case.FindFact(factId);
            if (fact == null || !CanCollect(fact.Value)) return false;
            if (collectedFacts.Remove(factId))
            {
                foreach (var e in Draft.CitingElements(factId).ToList()) Draft.Uncite(e);
                return true;
            }
            collectedFacts.Add(factId);
            return true;
        }

        public IEnumerable<Fact> CollectedFacts => Case.AllFacts().Where(f => collectedFacts.Contains(f.Id));

        public bool IsExamined(int i) => examined.Contains(i);

        /// <summary>null = not ruled yet, true = court may use it, false = thrown out.</summary>
        public bool? IllegalRuling(int i) => illegalRulings.TryGetValue(i, out bool v) ? v : null;

        bool Valid(int i) => i >= 0 && i < Case.evidence.Count;

        /// <summary>Illegal evidence must be allowed before it can be examined.</summary>
        public bool IsBlockedByRuling(int i) => Valid(i) && Case.evidence[i].collectedIllegally && IllegalRuling(i) != true;

        public bool CanExamine(int i) => Valid(i) && !examined.Contains(i) && !IsBlockedByRuling(i);

        public void MarkExamined(int i) => examined.Add(i);

        public void RuleIllegalEvidence(int i, bool admit)
        {
            if (Valid(i) && Case.evidence[i].collectedIllegally) illegalRulings[i] = admit;
        }

        // ---- Photo / video clues ----

        /// <summary>The media viewer opens only after the judge has examined the item.</summary>
        public bool CanOpenMedia(int i) => Valid(i) && Case.evidence[i].HasMedia && IsExamined(i);

        public bool IsClueFound(ClueId id) => foundClues.Contains(id);

        /// <summary>Records a clue. Returns false if it isn't a clue, is already found, or the media isn't open to the judge.</summary>
        public bool FindClue(ClueId id)
        {
            if (!CanOpenMedia(id.Evidence) || foundClues.Contains(id)) return false;
            var frames = Case.evidence[id.Evidence].media.frames;
            if (id.Frame < 0 || id.Frame >= frames.Count) return false;
            var objects = frames[id.Frame].objects;
            if (id.Object < 0 || id.Object >= objects.Count || !objects[id.Object].isClue) return false;
            foundClues.Add(id);
            return true;
        }

        public IEnumerable<MediaObject> FoundCluesFor(int evidenceIndex) =>
            foundClues.Where(c => c.Evidence == evidenceIndex)
                      .Select(c => Case.evidence[c.Evidence].media.frames[c.Frame].objects[c.Object]);

        public int ClueCount(int evidenceIndex) => !Valid(evidenceIndex) || !Case.evidence[evidenceIndex].HasMedia ? 0
            : Case.evidence[evidenceIndex].media.frames.Sum(f => f.objects.Count(o => o.isClue));

        public bool AllIllegalEvidenceRuled =>
            Enumerable.Range(0, Case.evidence.Count).All(i => !Case.evidence[i].collectedIllegally || IllegalRuling(i) != null);

        public bool AnyIllegalAdmitted => illegalRulings.Values.Any(v => v);

        public IEnumerable<int> ExaminedIndices => Enumerable.Range(0, Case.evidence.Count).Where(IsExamined);
        public IEnumerable<int> UnexaminedIndices => Enumerable.Range(0, Case.evidence.Count).Where(i => !IsExamined(i));
        public IEnumerable<int> IllegalIndices => Enumerable.Range(0, Case.evidence.Count).Where(i => Case.evidence[i].collectedIllegally);
    }
}
