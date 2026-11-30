using System;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The verdict moment: a close-up gavel that must be struck three times.
    /// Before the first strike the judge can still go back; after it the verdict is final.
    /// </summary>
    public class GavelOverlay
    {
        public const int StrikesNeeded = 3;
        const long StrikeMs = 90;       // matches .gavel transition-duration in main.uss
        const long FinishDelayMs = 450;

        readonly VisualElement overlay, gavel;
        readonly Label ruling;
        readonly Button cancel;
        readonly VisualElement[] dots = new VisualElement[StrikesNeeded];

        Action onDone;
        int strikes;
        bool finished;

        public bool IsOpen => !overlay.ClassListContains("hidden");
        public int Strikes => strikes;

        public GavelOverlay(VisualElement root)
        {
            overlay = root.Q("gavel-overlay");
            gavel = root.Q("gavel");
            ruling = root.Q<Label>("gavel-ruling");
            cancel = root.Q<Button>("gavel-cancel");
            for (int i = 0; i < StrikesNeeded; i++) dots[i] = root.Q($"gavel-dot-{i}");

            cancel.clicked += Close;
            overlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == cancel) return;
                Strike();
            });
        }

        /// <param name="rulingText">"Guilty - Prison" etc., shown above the gavel.</param>
        /// <param name="done">Called after the third strike.</param>
        public void Open(string rulingText, Action done)
        {
            onDone = done;
            strikes = 0;
            finished = false;
            ruling.text = rulingText;
            foreach (var d in dots) d.RemoveFromClassList("gavel-dot--on");
            cancel.RemoveFromClassList("hidden");
            gavel.RemoveFromClassList("gavel--down");
            overlay.RemoveFromClassList("hidden");
            overlay.BringToFront();
        }

        public void Close()
        {
            if (strikes > 0) return; // too late: the gavel has come down
            overlay.AddToClassList("hidden");
            onDone = null;
        }

        public void Strike()
        {
            if (!IsOpen || finished) return;
            dots[strikes].AddToClassList("gavel-dot--on");
            strikes++;
            cancel.AddToClassList("hidden");

            gavel.AddToClassList("gavel--down");
            overlay.AddToClassList("gavel-overlay--shake");
            After(StrikeMs, () =>
            {
                gavel.RemoveFromClassList("gavel--down");
                overlay.RemoveFromClassList("gavel-overlay--shake");
            });

            if (strikes < StrikesNeeded) return;
            finished = true;
            After(FinishDelayMs, () =>
            {
                overlay.AddToClassList("hidden");
                var done = onDone;
                onDone = null;
                done?.Invoke();
            });
        }

        /// <summary>Runs later on the UI scheduler; immediately if the UI isn't on screen (tests).</summary>
        void After(long ms, Action a)
        {
            if (overlay.panel == null) a();
            else overlay.schedule.Execute(a).StartingIn(ms);
        }
    }
}
