using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BeTheJudge
{
    public enum GameState
    {
        Docket,       // day start: morning paper + today's cases
        Trial,        // old format: listen, examine evidence cards
        Hearing,      // new format: opening hearing (cutscene) before the bench
        Bench,        // new format: documents, law book, written judgment
        Verdict,      // guilty / innocent + sentence
        CaseSummary,  // case closed (truth still hidden)
        Press,        // end-of-day press conference
        DaySummary,   // the truth comes out, reputation changes
        Upgrade,
        End
    }

    public enum EndReason
    {
        Fired,
        Completed
    }

    /// <summary>
    /// The game's state machine. It only decides "what happens next" and delegates the details:
    /// DaySession (today's cases and court time), CaseSession (the open case), VerdictJudge (scoring),
    /// PressRules (press answers), Chronicle (history and headlines), SaveData (progress), UpgradeEffects.
    /// It knows nothing about UI; views listen to StateChanged / StatsChanged.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField] List<CaseModel> cases = new();
        [SerializeField] int lastDay = 3;
        [SerializeField] LawBook lawBook;

        public event Action<GameState> StateChanged;
        public event Action StatsChanged;

        public SaveData Run { get; private set; }
        public CaseLibrary Library { get; private set; }
        public Chronicle Chronicle { get; private set; }
        public DaySession Day { get; private set; }

        public GameState State { get; private set; }
        public GameState PreviousState { get; private set; }
        public EndReason EndReason { get; private set; }
        public List<UpgradeType> UpgradeChoices { get; } = new();
        public int LastDay => lastDay;
        public LawBook LawBook => lawBook;

        public CaseModel CurrentCase => Day?.CurrentCase;
        public CaseSession CurrentSession => Day?.Current;
        public CaseRecord LastRecord => Day?.LastRecord;
        public bool IsFired => Run.reputation <= 0;
        public bool IsLastDay => Run.day >= lastDay;

        void Start() => StartRun(cases);

        /// <summary>Test hook: start a run with the given cases without a scene.</summary>
        internal void InitForTests(IEnumerable<CaseModel> testCases, LawBook book, int days = 3)
        {
            lastDay = days;
            lawBook = book;
            StartRun(testCases);
        }

        void StartRun(IEnumerable<CaseModel> all)
        {
            Library = new CaseLibrary(all);
            Run = SaveData.Load();
            if (Run.day > lastDay || Run.reputation <= 0) Run = new SaveData();
            Chronicle = new Chronicle(Run.verdictLog, Library);
            BeginDay();
        }

        // ---------- Day flow ----------

        public void NewGame()
        {
            SaveData.Clear();
            Run = new SaveData();
            Chronicle = new Chronicle(Run.verdictLog, Library);
            BeginDay();
        }

        void BeginDay()
        {
            Day = new DaySession(Run.day, Library.ForDay(Run.day),
                SaveData.BaseCourtTime + UpgradeEffects.CourtTimeBonus(Run), Run.reputation);
            Run.Save();
            SetState(GameState.Docket);
        }

        public void OpenNextCase()
        {
            if (!Day.HasNextCase) return;
            Day.StartNextCase();
            // New format: the judgment starts from the indictment, with the charged article already applied.
            if (CurrentCase.UsesJudgment)
                CurrentSession.Draft.Begin(lawBook.Find(CurrentCase.chargeStatuteId), lawBook.Find(CurrentCase.defenseStatuteId));
            SetState(CurrentCase.UsesJudgment ? GameState.Hearing : GameState.Trial);
        }

        // ---------- Trial ----------

        public void Examine(int evidenceIndex)
        {
            if (Day.TryExamine(evidenceIndex)) StatsChanged?.Invoke();
        }

        /// <summary>The judge clicked a spot in a photo / video. Returns true if it was a new clue.</summary>
        public bool FindClue(ClueId id)
        {
            if (CurrentSession == null || !CurrentSession.FindClue(id)) return false;
            StatsChanged?.Invoke();
            return true;
        }

        public void RuleIllegalEvidence(int evidenceIndex, bool admit)
        {
            CurrentSession?.RuleIllegalEvidence(evidenceIndex, admit);
            StatsChanged?.Invoke();
        }

        public void GoToVerdict()
        {
            if (CurrentSession == null || !CurrentSession.AllIllegalEvidenceRuled) return;
            SetState(GameState.Verdict);
        }

        public void BackToTrial() => SetState(GameState.Trial);

        // ---------- Hearing -> Bench (new format) ----------

        /// <summary>The opening hearing is over (or skipped): the judge turns to the desk.</summary>
        public void FinishHearing()
        {
            if (State == GameState.Hearing) SetState(GameState.Bench);
        }

        /// <summary>True for the first new-format case the player has never been taught.</summary>
        public bool ShowTutorial => CurrentCase != null && CurrentCase.UsesJudgment && !TutorialProgress.IsDone;

        /// <summary>Puts a photo / video / body chart on the court screen (free).</summary>
        public bool ReviewDocument(string documentId)
        {
            bool wasReviewed = CurrentSession != null && CurrentSession.IsReviewed(documentId);
            bool ok = Day.TryReviewDocument(documentId);
            if (ok && !wasReviewed) StatsChanged?.Invoke();
            return ok;
        }

        public void ToggleFact(string factId)
        {
            if (CurrentSession != null && CurrentSession.ToggleFact(factId)) StatsChanged?.Invoke();
        }

        /// <summary>All judgment edits go through here so every view refreshes.</summary>
        public void EditDraft(Action<JudgmentDraft> edit)
        {
            if (CurrentSession == null) return;
            edit(CurrentSession.Draft);
            StatsChanged?.Invoke();
        }

        public DraftVerdict DraftVerdict => CurrentSession?.Draft.Evaluate(lawBook) ?? DraftVerdict.Incomplete;

        // ---------- The law clerk's advice (paid with court time) ----------

        /// <summary>The clerk's next hint step for the open case (1-3); above MaxSteps when all were used.</summary>
        public int NextClerkStep => (CurrentSession?.HintsUsed ?? ClerkAdvisor.MaxSteps) + 1;

        public bool CanAskClerk => CurrentSession != null && CurrentCase.UsesJudgment && NextClerkStep <= ClerkAdvisor.MaxSteps
                                   && Day.CourtTimeLeft >= ClerkAdvisor.CourtTimeCost(NextClerkStep);

        /// <summary>Takes the next hint step, paying its court time. The answer step's reputation cost is scored with the judgment.</summary>
        public bool AskClerk()
        {
            if (!CanAskClerk) return false;
            Day.TrySpendCourtTime(ClerkAdvisor.CourtTimeCost(NextClerkStep));
            CurrentSession.UseHint();
            StatsChanged?.Invoke();
            return true;
        }

        public bool CanAskReview => CurrentSession != null && CurrentCase.UsesJudgment && !CurrentSession.ReviewResult.HasValue
                                    && Day.CourtTimeLeft >= ClerkAdvisor.ReviewCost;

        /// <summary>The clerk checks the citations before the gavel and says how many look weak (not which). Once per case.</summary>
        public int? AskReview()
        {
            if (!CanAskReview) return null;
            Day.TrySpendCourtTime(ClerkAdvisor.ReviewCost);
            CurrentSession.RecordReview(ClerkAdvisor.WeakCitations(CurrentCase, CurrentSession.Draft, lawBook));
            StatsChanged?.Invoke();
            return CurrentSession.ReviewResult;
        }

        /// <summary>The appeal court's memo on a finished case (missed condition, the right fact, why).</summary>
        public System.Collections.Generic.List<string> MemoFor(CaseRecord rec) =>
            ReviewMemo.Write(rec.Case, rec.Draft, lawBook, rec.Result.outcome);

        /// <summary>On the probation day the memo is shown right after each case, not only in the Day Summary.</summary>
        public bool ShowMemoAfterEachCase => Probation.Applies(Run.day);

        /// <summary>The text of a hint step for the open case, in the current language.</summary>
        public string ClerkHint(int step) => CurrentCase == null ? "" : ClerkAdvisor.Hint(CurrentCase, lawBook, step);

        /// <summary>The gavel came down on a finished judgment. Scored now, revealed at the Day Summary.</summary>
        public void DeliverJudgment()
        {
            if (CurrentSession == null || DraftVerdict == DraftVerdict.Incomplete) return;
            var draft = CurrentSession.Draft;
            var result = JudgmentChecker.Evaluate(CurrentCase, draft, lawBook, Run, CurrentSession.HintsUsed);
            if (Probation.Applies(Run.day)) Probation.Apply(result);
            var record = Day.Record(draft.ToDecision(lawBook).AsJudgeDecision, result);
            Chronicle.Record(Run.day, record);
            SetState(GameState.CaseSummary);
        }

        // ---------- Verdict -> Case summary ----------

        /// <summary>Scores the ruling but keeps the result hidden: reputation changes only at the Day Summary.</summary>
        public void DeliverVerdict(JudgeDecision decision)
        {
            if (CurrentSession == null) return;
            var result = VerdictJudge.Evaluate(CurrentCase, decision, CurrentSession.AnyIllegalAdmitted, Run);
            if (Probation.Applies(Run.day)) Probation.Apply(result);
            var record = Day.Record(decision, result);
            Chronicle.Record(Run.day, record);
            SetState(GameState.CaseSummary);
        }

        public void ContinueAfterCaseSummary()
        {
            if (Day.HasNextCase) OpenNextCase();
            else SetState(GameState.Press);
        }

        // ---------- Press conference -> Day summary ----------

        public void AnswerPress(PressStance stance)
        {
            if (State != GameState.Press) return;
            Day.AnswerPress(stance);
            if (Day.PressFinished)
            {
                Run.AddReputation(Day.TotalDelta);
                if (Probation.Applies(Run.day) && Run.reputation < Probation.MinReputation)
                    Run.AddReputation(Probation.MinReputation - Run.reputation);   // nobody is fired on the first day
                SetState(GameState.DaySummary);
            }
            else
            {
                StatsChanged?.Invoke(); // next question
            }
        }

        public void ContinueAfterDaySummary()
        {
            if (IsFired) EndGame(EndReason.Fired);
            else if (IsLastDay) EndGame(EndReason.Completed);
            else
            {
                UpgradeChoices.Clear();
                UpgradeChoices.AddRange(UpgradeEffects.All.OrderBy(_ => UnityEngine.Random.value));
                SetState(GameState.Upgrade);
            }
        }

        // ---------- Upgrade / next day / end ----------

        public void ChooseUpgrade(UpgradeType t)
        {
            Run.AddLevel(t);
            Run.day++;
            Run.morningBonus = UpgradeEffects.MorningBonus(Run);
            Run.AddReputation(Run.morningBonus);
            BeginDay();
        }

        void EndGame(EndReason reason)
        {
            EndReason = reason;
            SaveData.Clear();
            SetState(GameState.End);
        }

        void SetState(GameState s)
        {
            PreviousState = State;
            State = s;
            StateChanged?.Invoke(s);
            StatsChanged?.Invoke();
        }
    }
}
