using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>Guilty / Innocent, then a sentence tier if guilty.</summary>
    public class VerdictView : ScreenView
    {
        readonly Label caseLine, guide, background, preview;
        readonly Button guiltyBtn, innocentBtn, deliver;
        readonly Button[] sentenceBtns = new Button[3];
        readonly VisualElement sentencePanel;
        readonly GavelOverlay gavel;

        CaseModel shownCase;
        bool? guilty;
        SentenceTier? sentence;

        public VerdictView(VisualElement root, GameManager game, GavelOverlay gavel) : base(root, game)
        {
            this.gavel = gavel;
            caseLine = Q<Label>("verdict-case");
            guide = Q<Label>("sentencing-guide");
            background = Q<Label>("verdict-background");
            preview = Q<Label>("verdict-preview");
            guiltyBtn = Q<Button>("verdict-guilty");
            innocentBtn = Q<Button>("verdict-innocent");
            deliver = Q<Button>("verdict-deliver");
            sentencePanel = Q<VisualElement>("sentence-panel");

            for (int i = 0; i < 3; i++)
            {
                var tier = (SentenceTier)i;
                sentenceBtns[i] = Q<Button>($"sentence-{i}");
                sentenceBtns[i].clicked += () => { sentence = tier; Refresh(); };
            }

            guiltyBtn.clicked += () => { guilty = true; Refresh(); };
            innocentBtn.clicked += () => { guilty = false; sentence = null; Refresh(); };
            Q<Button>("verdict-back").clicked += () => Game.BackToTrial();
            deliver.clicked += Deliver;
        }

        public override void OnShow()
        {
            var c = Game.CurrentCase;
            if (c != shownCase || Game.PreviousState != GameState.Trial)
            {
                shownCase = c;
                guilty = null;
                sentence = null;
            }
            Stage.SetInteractive(false);
            Stage.Say(Speaker.Clerk, () => Loc.T("Court clerk"), () => Loc.F(
                "All rise. Your Honor, the court is waiting for your verdict on {0}. Remember: only find them guilty if the evidence really proves it. If you still have serious doubt, they go free.",
                Game.CurrentCase?.DefendantName));
            Refresh();
        }

        public override void Refresh()
        {
            var c = Game.CurrentCase;
            if (c == null) return;

            caseLine.text = Loc.F("{0} - charged with {1}", c.DefendantName, c.Charge);
            guiltyBtn.text = Loc.T("Guilty");
            innocentBtn.text = Loc.T("Innocent");
            for (int i = 0; i < 3; i++)
            {
                var tier = (SentenceTier)i;
                sentenceBtns[i].text = $"{CaseModel.SentenceLabel(tier)}\n<size=18>{CaseModel.SentenceExplained(tier)}</size>";
            }

            // The sentencing guide is always visible (real judges have one too); the upgrade adds the defendant's background.
            guide.text = Loc.F("Sentencing guide: {0}", c.SentencingGuide);
            bool showBackground = UpgradeEffects.ShowsBackground(Game.Run) && !string.IsNullOrEmpty(c.Background);
            background.text = showBackground ? Loc.F("Background: {0}", c.Background) : "";
            SetVisible(background, showBackground);

            guiltyBtn.EnableInClassList("selected", guilty == true);
            innocentBtn.EnableInClassList("selected", guilty == false);
            // Sentence column stays in place (no layout jump) but only works after "Guilty".
            sentencePanel.SetEnabled(guilty == true);
            sentencePanel.EnableInClassList("disabled-panel", guilty != true);
            for (int i = 0; i < 3; i++)
                sentenceBtns[i].EnableInClassList("selected", sentence.HasValue && (int)sentence.Value == i);

            preview.text = guilty switch
            {
                true when sentence.HasValue => Loc.F("Guilty - {0}", CaseModel.SentenceLabel(sentence.Value)),
                true => Loc.T("Guilty - choose a sentence"),
                false => Loc.T("Innocent - Release"),
                _ => ""
            };
            deliver.SetEnabled(guilty == false || (guilty == true && sentence.HasValue));
        }

        void Deliver()
        {
            if (guilty == null || (guilty == true && sentence == null)) return;
            var decision = new JudgeDecision { guilty = guilty.Value, sentence = sentence ?? SentenceTier.Fine };
            // Three strikes of the gavel make it final; "Back" before the first strike keeps the choice.
            gavel.Open(decision.RulingText(), () =>
            {
                guilty = null;
                sentence = null;
                Game.DeliverVerdict(decision);
            });
        }
    }
}
