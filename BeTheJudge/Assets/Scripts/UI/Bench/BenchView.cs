using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// New-format hearing, seen from the judge's seat. No buttons: the judge touches things.
    /// Court above (defendant, court screen, prosecutor). Desk below: criminal code, case file, judgment, gavel.
    /// This view only routes clicks to the right component; each component owns its own overlay.
    /// </summary>
    public class BenchView : ScreenView
    {
        readonly DocumentReader caseFile;
        readonly LawBookView lawBook;
        readonly JudgmentView judgment;
        readonly GavelOverlay gavel;
        readonly TutorialGuide tutorial;
        readonly ClerkBell clerk;
        readonly Label fileCount, judgmentStatus;

        CaseModel shownCase;

        public BenchView(VisualElement root, GameManager game, DocumentReader caseFile, LawBookView lawBook,
            JudgmentView judgment, GavelOverlay gavel, TutorialGuide tutorial, ClerkBell clerk) : base(root, game)
        {
            this.tutorial = tutorial;
            this.clerk = clerk;
            this.caseFile = caseFile;
            this.lawBook = lawBook;
            this.judgment = judgment;
            this.gavel = gavel;
            judgment.OpenSourceRequested += docId => caseFile.OpenDocument(docId);
            lawBook.ChargeCorrected += OnChargeCorrected;
            fileCount = Q<Label>("desk-casefile-count");
            judgmentStatus = Q<Label>("desk-judgment-status");

            Q<VisualElement>("desk-casefile").RegisterCallback<ClickEvent>(_ => caseFile.Open());
            Q<VisualElement>("desk-lawbook").RegisterCallback<ClickEvent>(_ => lawBook.Open());
            Q<VisualElement>("desk-judgment").RegisterCallback<ClickEvent>(_ => judgment.Open());
            Q<VisualElement>("desk-gavel").RegisterCallback<ClickEvent>(_ => StrikeGavel());
        }

        public override void OnShow()
        {
            var c = Game.CurrentCase;
            Stage.SetInteractive(true);
            if (c != shownCase || Game.PreviousState != GameState.Bench)
            {
                shownCase = c;
                Stage.SetCase(c);
                Stage.ShowHearing(Speaker.Clerk, animate: false);
            }
            tutorial.Restart();
            Refresh();
        }

        /// <summary>Correcting the charge is the case's turning point: a red stamp and a murmur in the courtroom.</summary>
        void OnChargeCorrected(Statute found)
        {
            Stage.Stamp("CHARGE CORRECTED", good: true);
            Stage.Say(Speaker.Courtroom, () => Loc.T("In the courtroom"),
                () => Loc.F("A murmur runs through the gallery. The prosecutor looks up from his notes. The charge now reads: {0}.", found.Title));
        }

        /// <summary>The gavel only comes down on a finished judgment; otherwise the clerk says so.</summary>
        public void StrikeGavel()
        {
            var verdict = Game.DraftVerdict;
            if (verdict == DraftVerdict.Incomplete)
            {
                Stage.Say(Speaker.Clerk, () => Loc.T("Court clerk"), () => Loc.T("Your Honor, the judgment isn't finished yet."));
                return;
            }
            var draft = Game.CurrentSession.Draft;
            var just = Game.LawBook.Find(draft.JustificationId);
            gavel.Open(JudgmentView.StatusText(verdict, draft, just), () =>
            {
                tutorial.Complete();
                Game.DeliverJudgment();
            });
        }

        public override void Refresh()
        {
            var session = Game.CurrentSession;
            if (session == null) return;
            fileCount.text = Loc.F("{0} documents", session.Case.documents.Count);
            var draft = session.Draft;
            judgmentStatus.text = JudgmentView.StatusText(Game.DraftVerdict, draft, Game.LawBook?.Find(draft.JustificationId));

            caseFile.Refresh();
            lawBook.Refresh();
            judgment.Refresh();
            tutorial.Refresh();
            clerk.Refresh();
        }
    }
}
