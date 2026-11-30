using System;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// Fade-to-black between screens. While fading it blocks clicks, so a double click can't skip a screen.
    /// If the state changes again during a fade, only the NEWEST screen is shown (an older pending swap is dropped).
    /// </summary>
    public class ScreenFader
    {
        const long FadeMs = 180; // matches .fader transition-duration in main.uss

        readonly VisualElement overlay;
        Action pending;
        bool busy;

        public ScreenFader(VisualElement overlay)
        {
            this.overlay = overlay;
            overlay.pickingMode = PickingMode.Ignore;
        }

        /// <summary>Fades out, runs <paramref name="swap"/> while the screen is black, then fades back in.</summary>
        public void Run(Action swap)
        {
            pending = swap;            // newest wins
            if (busy) return;

            if (overlay.panel == null) // not on screen (tests): no animation
            {
                Flush();
                return;
            }

            busy = true;
            overlay.BringToFront();    // above any overlay opened since
            overlay.pickingMode = PickingMode.Position; // swallow clicks
            overlay.AddToClassList("fader--on");
            overlay.schedule.Execute(() =>
            {
                Flush();
                overlay.RemoveFromClassList("fader--on");
                overlay.schedule.Execute(() =>
                {
                    overlay.pickingMode = PickingMode.Ignore;
                    busy = false;
                    if (pending != null) Run(pending); // the state changed again while fading back in
                }).StartingIn(FadeMs);
            }).StartingIn(FadeMs);
        }

        void Flush()
        {
            var a = pending;
            pending = null;
            a?.Invoke();
        }
    }
}
