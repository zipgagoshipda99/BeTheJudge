using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// Hearing. The stage shows who is talking (statements live in the dialogue box);
    /// the desk shows evidence cards (built here), the EvidenceSheet and the gavel button.
    /// </summary>
    public class TrialView : ScreenView
    {
        readonly Label title, caseNum, charge, chargeExplained, readyHint;
        readonly VisualElement evidenceList;
        readonly Button ready;
        readonly EvidenceSheet sheet;
        readonly MediaViewer media;

        CaseModel shownCase;
        int selected;

        public TrialView(VisualElement root, GameManager game, MediaViewer media) : base(root, game)
        {
            this.media = media;
            title = Q<Label>("trial-title");
            caseNum = Q<Label>("trial-casenum");
            charge = Q<Label>("trial-charge");
            chargeExplained = Q<Label>("trial-charge-explained");
            readyHint = Q<Label>("trial-ready-hint");
            evidenceList = Q<VisualElement>("evidence-list");
            ready = Q<Button>("trial-ready");

            sheet = new EvidenceSheet(root);
            sheet.RuledIllegal += admit => Game.RuleIllegalEvidence(selected, admit);
            sheet.ExamineClicked += ExamineSelected;
            sheet.OpenMediaClicked += () => media.OpenEvidence(selected);
            ready.clicked += () => Game.GoToVerdict();
        }

        /// <summary>Spends court time; photo / video evidence opens straight into the viewer.</summary>
        void ExamineSelected()
        {
            Game.Examine(selected);
            if (Game.CurrentSession != null && Game.CurrentSession.CanOpenMedia(selected)) media.OpenEvidence(selected);
        }

        public override void OnShow()
        {
            var c = Game.CurrentCase;
            Stage.SetInteractive(true);

            // Coming back from the verdict screen keeps the selection and dialogue; anything else is a fresh hearing.
            if (Game.PreviousState != GameState.Verdict || c != shownCase)
            {
                shownCase = c;
                selected = 0;
                Stage.SetCase(c);
                Stage.ShowHearing(Speaker.Clerk);
            }
            else
            {
                Stage.ShowHearing(Stage.CurrentHearingTab, animate: false);
            }
            Refresh();
        }

        public override void Refresh()
        {
            var session = Game.CurrentSession;
            if (session == null) return;
            var c = session.Case;

            title.text = c.Title;
            caseNum.text = Loc.F("Case {0} of {1}", Game.Day.CaseIndex + 1, Game.Day.Cases.Count);
            charge.text = Loc.F("{0} is charged with: {1}", c.DefendantName, c.Charge);
            chargeExplained.text = c.ChargeExplained;

            BuildEvidenceCards(session);
            sheet.Show(session, selected, Game.Day.CourtTimeLeft);

            bool canJudge = session.AllIllegalEvidenceRuled;
            ready.SetEnabled(canJudge);
            readyHint.text = canJudge ? "" : Loc.T("First decide if the court can use the illegally collected evidence.");
        }

        void BuildEvidenceCards(CaseSession session)
        {
            evidenceList.Clear();
            var c = session.Case;
            for (int i = 0; i < c.evidence.Count; i++)
            {
                int index = i;
                var e = c.evidence[i];

                var card = new VisualElement();
                card.AddToClassList("evidence-card");
                card.AddToClassList(e.submittedBy == Side.Prosecution ? "evidence-card--pros" : "evidence-card--def");
                card.EnableInClassList("selected", i == selected);
                card.EnableInClassList("excluded", e.collectedIllegally && session.IllegalRuling(i) == false);
                card.tooltip = EvidenceModel.SubmittedBy(e.submittedBy);

                var art = new VisualElement();
                art.AddToClassList("ev-art");
                var artLabel = new Label();
                artLabel.AddToClassList("ev-art__label");
                art.Add(artLabel);
                EvidenceSheet.ApplyArt(art, artLabel, e);
                card.Add(art);

                AddLabel(card, e.Title, "evidence-card__title");

                string mark = EvidenceModel.SideLabel(e.submittedBy);
                if (e.collectedIllegally)
                    mark = Loc.T(session.IllegalRuling(i) switch { true => "Allowed", false => "Thrown out", _ => "ILLEGAL? decide" });
                if (session.IsExamined(i)) mark += " | " + Loc.T("Examined");
                AddLabel(card, mark, "evidence-card__mark");

                card.RegisterCallback<ClickEvent>(_ =>
                {
                    selected = index;
                    Refresh();
                    sheet.ScrollToTop();
                });
                evidenceList.Add(card);
            }
        }
    }
}
