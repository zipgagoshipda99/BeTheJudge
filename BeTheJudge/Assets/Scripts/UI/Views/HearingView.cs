using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The opening hearing, played like a cutscene: the desk is gone, the courtroom fills the screen,
    /// and the camera turns to whoever is speaking. Click to advance (a first click finishes the typing).
    /// </summary>
    public class HearingView : ScreenView
    {
        readonly VisualElement stageRoot;
        List<HearingLine> lines = new();
        int index;

        public int LineIndex => index;
        public int LineCount => lines.Count;

        public HearingView(VisualElement root, GameManager game, VisualElement appRoot) : base(root, game)
        {
            stageRoot = appRoot.Q("stage");
            appRoot.Q<Button>("hearing-skip").clicked += Finish;
            stageRoot.RegisterCallback<ClickEvent>(evt =>
            {
                if (Game.State != GameState.Hearing || evt.target is Button) return;
                Advance();
            });
        }

        public override void OnShow()
        {
            var c = Game.CurrentCase;
            if (c == null) return;
            Stage.SetCase(c);
            Stage.SetInteractive(false);
            Stage.SetCinematic(true);
            lines = HearingScript.For(c);
            index = 0;
            ShowLine();
        }

        /// <summary>First click finishes the typing; the next one moves on.</summary>
        public void Advance()
        {
            if (Stage.IsTyping)
            {
                Stage.FinishTyping();
                return;
            }
            index++;
            if (index >= lines.Count) Finish();
            else ShowLine();
        }

        public void Finish()
        {
            if (Game.State == GameState.Hearing) Game.FinishHearing();
        }

        void ShowLine()
        {
            var line = lines[index];
            Stage.Focus(line.Focus);
            var (speaker, name) = line.Speaker switch
            {
                HearingSpeaker.Prosecutor => (Speaker.Prosecutor, "Prosecutor"),
                HearingSpeaker.Defense => (Speaker.Defense, "Defense lawyer"),
                _ => (Speaker.Clerk, "Court clerk")
            };
            Stage.Say(speaker, () => Loc.T(name), () => line.Text);
        }
    }
}
