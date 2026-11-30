using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// First-case tutorial at the bench. The law clerk speaks in the dialogue box and the object to use next glows.
    /// Steps follow what the judge has actually done (TutorialProgress), so there is no "Next" button to click through.
    /// </summary>
    public class TutorialGuide
    {
        const long PulseMs = 550;

        readonly GameManager game;
        readonly CourtroomStage stage;
        readonly Button skip;
        readonly Dictionary<TutorialStep, VisualElement> targets;
        TutorialStep? shownStep;
        IVisualElementScheduledItem pulse;
        bool bright;

        public bool IsActive => game.State == GameState.Bench && game.ShowTutorial;
        public TutorialStep? ShownStep => shownStep;

        public TutorialGuide(VisualElement appRoot, GameManager game, CourtroomStage stage)
        {
            this.game = game;
            this.stage = stage;
            skip = appRoot.Q<Button>("tutorial-skip");
            skip.clicked += Complete;
            targets = new Dictionary<TutorialStep, VisualElement>
            {
                [TutorialStep.OpenCaseFile] = appRoot.Q("desk-casefile"),
                [TutorialStep.FillJudgment] = appRoot.Q("desk-judgment"),
                [TutorialStep.StrikeGavel] = appRoot.Q("desk-gavel"),
            };
        }

        /// <summary>Call when a case starts at the bench, so the current step is announced again.</summary>
        public void Restart() => shownStep = null;

        public void Refresh()
        {
            if (!IsActive)
            {
                Clear();
                return;
            }
            skip.RemoveFromClassList("hidden");
            var step = TutorialProgress.StepFor(game);
            foreach (var kv in targets) kv.Value.EnableInClassList("tutorial-glow", kv.Key == step);
            StartPulse();

            if (step == shownStep) return;
            shownStep = step;
            stage.Say(Speaker.Clerk, () => Loc.T("Law clerk"), () => Loc.T(Message(step)));
        }

        /// <summary>The tutorial won't show again (judgment delivered, or skipped).</summary>
        public void Complete()
        {
            if (!game.ShowTutorial) return;
            TutorialProgress.MarkDone();
            Clear();
        }

        void Clear()
        {
            skip.AddToClassList("hidden");
            foreach (var t in targets.Values)
            {
                t.RemoveFromClassList("tutorial-glow");
                t.RemoveFromClassList("tutorial-glow--bright");
            }
            pulse?.Pause();
            pulse = null;
            shownStep = null;
        }

        void StartPulse()
        {
            if (pulse != null || skip.panel == null) return; // no animation off screen (tests)
            pulse = skip.schedule.Execute(() =>
            {
                bright = !bright;
                foreach (var t in targets.Values) t.EnableInClassList("tutorial-glow--bright", bright && t.ClassListContains("tutorial-glow"));
            }).Every(PulseMs);
        }

        public static string Message(TutorialStep step) => step switch
        {
            TutorialStep.OpenCaseFile => "Your Honor, start with the case file. Click the lines that matter to pick them up.",
            TutorialStep.FillJudgment => "In the judgment, back each element with a fact. If an element can't be proven, mark it 'Not proven'.",
            TutorialStep.StrikeGavel => "The judgment is ready. Strike the gavel three times to deliver it.",
            _ => ""
        };
    }
}
