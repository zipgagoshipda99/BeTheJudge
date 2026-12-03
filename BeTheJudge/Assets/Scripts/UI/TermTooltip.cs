using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// Hover a marked term to see what it means. One shared tooltip label lives on the top of the
    /// visual tree; this manipulator only shows and hides it for its target. (UI Toolkit's own
    /// `tooltip` attribute does not show in runtime panels.)
    /// </summary>
    public class TermTooltip : Manipulator
    {
        /// <summary>Marks the target as hoverable (a thin underline in USS).</summary>
        public const string TermClass = "term";
        const string TipName = "term-tooltip";

        readonly Func<Glossary.Entry> content;
        readonly bool marked;

        /// <param name="content">What to show; an entry with no title shows nothing.</param>
        /// <param name="marked">Underline the target. Off for text that is only sometimes a term.</param>
        public TermTooltip(Func<Glossary.Entry> content, bool marked = true)
        {
            this.content = content;
            this.marked = marked;
        }

        /// <summary>A tooltip for one Glossary term.</summary>
        public static TermTooltip For(string glossaryKey) => new(() => Glossary.Get(glossaryKey));

        protected override void RegisterCallbacksOnTarget()
        {
            target.EnableInClassList(TermClass, marked);
            target.RegisterCallback<PointerEnterEvent>(OnEnter);
            target.RegisterCallback<PointerMoveEvent>(OnMove);
            target.RegisterCallback<PointerLeaveEvent>(OnLeave);
            target.RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.RemoveFromClassList(TermClass);
            target.UnregisterCallback<PointerEnterEvent>(OnEnter);
            target.UnregisterCallback<PointerMoveEvent>(OnMove);
            target.UnregisterCallback<PointerLeaveEvent>(OnLeave);
            target.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        void OnEnter(PointerEnterEvent e) => Show(e.position);
        void OnMove(PointerMoveEvent e) { if (Visible) Place(Tip(), e.position); }
        void OnLeave(PointerLeaveEvent e) => Hide();
        void OnDetach(DetachFromPanelEvent e) => Hide();

        bool Visible => FindTip() is { } t && !t.ClassListContains("hidden");

        /// <summary>Shows the term near the pointer (panel coordinates).</summary>
        public void Show(Vector2 pointer)
        {
            var entry = content();
            if (string.IsNullOrEmpty(entry.Title)) { Hide(); return; }
            var tip = Tip();
            tip.text = string.IsNullOrEmpty(entry.Body) ? $"<b>{entry.Title}</b>" : $"<b>{entry.Title}</b>\n{entry.Body}";
            tip.RemoveFromClassList("hidden");
            tip.BringToFront();
            Place(tip, pointer);
        }

        public void Hide() => FindTip()?.AddToClassList("hidden");

        /// <summary>Opens toward the side of the screen with more room, so it never runs off the edge.</summary>
        static void Place(VisualElement tip, Vector2 pointer)
        {
            var area = tip.parent.layout;
            bool left = !float.IsNaN(area.width) && area.width > 0 && pointer.x > area.width * 0.6f;
            bool up = !float.IsNaN(area.height) && area.height > 0 && pointer.y > area.height * 0.7f;
            tip.style.left = left ? StyleKeyword.Auto : pointer.x + 18;
            tip.style.right = left ? area.width - pointer.x + 18 : StyleKeyword.Auto;
            tip.style.top = up ? StyleKeyword.Auto : pointer.y + 22;
            tip.style.bottom = up ? area.height - pointer.y + 12 : StyleKeyword.Auto;
        }

        /// <summary>The app container from main.uxml (inside main.uss's reach, so the tip is styled), else the topmost ancestor.</summary>
        VisualElement Top()
        {
            VisualElement top = target;
            for (var e = target; e != null; e = e.parent)
            {
                if (e.name == "app") return e;
                top = e;
            }
            return top;
        }

        Label FindTip() => target == null ? null : Top().Q<Label>(TipName);

        Label Tip()
        {
            var tip = FindTip();
            if (tip != null) return tip;
            tip = new Label { name = TipName, pickingMode = PickingMode.Ignore };
            tip.AddToClassList(TipName);
            tip.AddToClassList("hidden");
            Top().Add(tip);
            return tip;
        }
    }
}
