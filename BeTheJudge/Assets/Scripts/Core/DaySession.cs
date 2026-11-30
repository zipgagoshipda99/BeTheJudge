using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>Everything that happened to one case today: the ruling, its hidden result and the press answer.</summary>
    public class CaseRecord
    {
        public CaseModel Case;
        public JudgeDecision Decision;
        public VerdictResult Result;
        public List<int> Examined;
        public List<int> Unexamined;
        public List<(int index, bool admitted)> IllegalRulings;
        public JudgmentDraft Draft;   // new format only
        public PressStance? Stance;
        public ScoreLine? PressScore;

        public int TotalDelta => Result.ReputationDelta + (PressScore?.Points ?? 0);
    }

    /// <summary>
    /// One court day: today's cases in order, the court-time budget, the open case,
    /// and the records that the press conference and Day Summary use.
    /// </summary>
    public class DaySession
    {
        public int Day { get; }
        public IReadOnlyList<CaseModel> Cases { get; }
        public int CaseIndex { get; private set; } = -1;
        public int CourtTimeMax { get; }
        public int CourtTimeLeft { get; private set; }
        public int ReputationAtStart { get; }
        public CaseSession Current { get; private set; }
        public CaseModel CurrentCase => Current?.Case;
        public List<CaseRecord> Records { get; } = new();
        public int PressIndex { get; private set; }

        public DaySession(int day, IReadOnlyList<CaseModel> cases, int courtTime, int reputationAtStart)
        {
            Day = day;
            Cases = cases;
            CourtTimeMax = courtTime;
            CourtTimeLeft = courtTime;
            ReputationAtStart = reputationAtStart;
        }

        public bool HasNextCase => CaseIndex < Cases.Count - 1;

        public void StartNextCase()
        {
            if (!HasNextCase) return;
            CaseIndex++;
            Current = new CaseSession(Cases[CaseIndex]);
        }

        public bool TryExamine(int evidenceIndex)
        {
            if (Current == null || !Current.CanExamine(evidenceIndex, CourtTimeLeft)) return false;
            Current.MarkExamined(evidenceIndex);
            CourtTimeLeft--;
            return true;
        }

        /// <summary>First look at a photo / video / body chart on the court screen costs 1 court time.</summary>
        public bool TryReviewDocument(string documentId)
        {
            if (Current == null) return false;
            var doc = Current.Case.FindDocument(documentId);
            if (doc == null || !doc.OnCourtScreen) return false;
            if (Current.IsReviewed(documentId)) return true;
            if (CourtTimeLeft <= 0) return false;
            Current.MarkReviewed(documentId);
            CourtTimeLeft--;
            return true;
        }

        public CaseRecord Record(JudgeDecision decision, VerdictResult result)
        {
            var rec = new CaseRecord
            {
                Case = Current.Case,
                Decision = decision,
                Result = result,
                Examined = Current.ExaminedIndices.ToList(),
                Unexamined = Current.UnexaminedIndices.ToList(),
                IllegalRulings = Current.IllegalIndices.Select(i => (i, Current.IllegalRuling(i) == true)).ToList(),
                Draft = Current.Case.UsesJudgment ? Current.Draft : null
            };
            Records.Add(rec);
            return rec;
        }

        public CaseRecord LastRecord => Records.Count > 0 ? Records[^1] : null;

        // ---- Press conference: one question per case judged today ----
        public CaseRecord CurrentPressRecord => PressIndex < Records.Count ? Records[PressIndex] : null;
        public bool PressFinished => PressIndex >= Records.Count;

        public void AnswerPress(PressStance stance)
        {
            var rec = CurrentPressRecord;
            if (rec == null) return;
            rec.Stance = stance;
            rec.PressScore = PressRules.Score(stance, rec.Result);
            PressIndex++;
        }

        public int TotalDelta => Records.Sum(r => r.TotalDelta);
    }
}
