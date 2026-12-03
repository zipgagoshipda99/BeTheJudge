using System.Linq;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The "Ask the clerk" button by the dialogue box at the bench. Each press buys the next hint step
    /// (GameManager pays the court time); the clerk then says every hint heard so far on this case.
    /// </summary>
    public class ClerkBell
    {
        readonly GameManager game;
        readonly CourtroomStage stage;
        readonly Button button;

        public ClerkBell(VisualElement root, GameManager game, CourtroomStage stage)
        {
            this.game = game;
            this.stage = stage;
            button = root.Q<Button>("ask-clerk");
            button.clicked += Ask;
            game.StateChanged += _ => Refresh();
        }

        /// <summary>Asks for the next step if it can be paid for; otherwise repeats the advice already given.</summary>
        public void Ask()
        {
            if (game.CurrentSession == null) return;
            if (game.CanAskClerk) game.AskClerk();
            if (game.CurrentSession.HintsUsed == 0) return;
            stage.Say(Speaker.Clerk, () => Loc.T("Law clerk"), AdviceSoFar, animate: false);
            Refresh();
        }

        string AdviceSoFar() =>
            string.Join("\n", Enumerable.Range(1, game.CurrentSession?.HintsUsed ?? 0).Select(game.ClerkHint));

        public void Refresh()
        {
            bool show = game.State == GameState.Bench && game.CurrentCase != null && game.CurrentCase.UsesJudgment;
            button.EnableInClassList("hidden", !show);
            if (!show) return;

            int step = game.NextClerkStep;
            int cost = ClerkAdvisor.CourtTimeCost(step);
            button.text = !game.CanAskClerk ? Loc.T("Advice so far")
                : step == 1 ? Loc.T("Ask the clerk")
                : step == 2 ? Loc.F("Ask where to look ({0} court time)", cost)
                : Loc.F("Ask for the answer ({0} court time, reputation -{1})", cost, ClerkAdvisor.AnswerReputationCost);
            button.SetEnabled(game.CanAskClerk || game.CurrentSession.HintsUsed > 0);
        }
    }
}
