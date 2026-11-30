using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The paper sheet on the judge's desk that shows one piece of evidence:
    /// summary, the illegal-evidence ruling and the "examine" button. Used by TrialView.
    /// </summary>
    public class EvidenceSheet
    {
        readonly ScrollView root;
        readonly VisualElement art, illegalBox, examinedBox, clueList;
        readonly Label artLabel, title, side, summary, illegalNote, ruling, detail;
        readonly Button allow, exclude, examine, openMedia;

        public event Action<bool> RuledIllegal;   // true = allow
        public event Action ExamineClicked;
        public event Action OpenMediaClicked;

        public EvidenceSheet(VisualElement desk)
        {
            root = desk.Q<ScrollView>("evidence-detail");
            art = desk.Q("ev-art");
            artLabel = desk.Q<Label>("ev-art-label");
            title = desk.Q<Label>("ev-title");
            side = desk.Q<Label>("ev-side");
            summary = desk.Q<Label>("ev-summary");
            illegalBox = desk.Q("ev-illegal");
            illegalNote = desk.Q<Label>("ev-illegal-note");
            ruling = desk.Q<Label>("ev-ruling");
            examinedBox = desk.Q("ev-examined");
            detail = desk.Q<Label>("ev-detail");
            allow = desk.Q<Button>("ev-allow");
            exclude = desk.Q<Button>("ev-exclude");
            examine = desk.Q<Button>("ev-examine");
            openMedia = desk.Q<Button>("ev-open-media");
            clueList = desk.Q("ev-clues");

            allow.clicked += () => RuledIllegal?.Invoke(true);
            exclude.clicked += () => RuledIllegal?.Invoke(false);
            examine.clicked += () => ExamineClicked?.Invoke();
            openMedia.clicked += () => OpenMediaClicked?.Invoke();
        }

        public void ScrollToTop() => root.scrollOffset = Vector2.zero;

        public void Show(CaseSession session, int index, int courtTimeLeft)
        {
            bool valid = index >= 0 && index < session.Case.evidence.Count;
            root.EnableInClassList("hidden", !valid);
            if (!valid) return;

            var e = session.Case.evidence[index];
            ApplyArt(art, artLabel, e);
            title.text = e.Title;
            side.text = EvidenceModel.SubmittedBy(e.submittedBy);
            side.EnableInClassList("tag--pros", e.submittedBy == Side.Prosecution);
            side.EnableInClassList("tag--def", e.submittedBy == Side.Defense);
            summary.text = e.Summary;

            bool? rule = session.IllegalRuling(index);
            illegalBox.EnableInClassList("hidden", !e.collectedIllegally);
            if (e.collectedIllegally)
            {
                illegalNote.text = e.IllegalNote;
                allow.EnableInClassList("btn--primary", rule == true);
                exclude.EnableInClassList("btn--primary", rule == false);
                ruling.text = Loc.T(rule switch
                {
                    true => "You allowed it. The court can use it.",
                    false => "You threw it out. The court must ignore it.",
                    _ => "Not decided yet."
                });
            }

            bool examined = session.IsExamined(index);
            examine.EnableInClassList("hidden", examined);
            examine.SetEnabled(session.CanExamine(index, courtTimeLeft));
            examine.text = Loc.T(session.IsBlockedByRuling(index) ? "Allow it first to examine it"
                : courtTimeLeft <= 0 ? "No court time left today"
                : "Examine closely (1 court time)");

            examinedBox.EnableInClassList("hidden", !examined);
            if (!examined) return;

            // Paper evidence: the detail is simply revealed. Photo / video: the judge must find clues in the viewer.
            openMedia.EnableInClassList("hidden", !e.HasMedia);
            detail.EnableInClassList("hidden", e.HasMedia);
            clueList.Clear();
            if (e.HasMedia)
            {
                openMedia.text = Loc.T(e.media.IsVideo ? "Watch the footage" : "Look at the photo");
                foreach (var clue in session.FoundCluesFor(index))
                    clueList.Add(MakeClueLabel(clue));
            }
            else
            {
                detail.text = e.ExaminedDetail;
            }
        }

        static Label MakeClueLabel(MediaObject clue)
        {
            var l = new Label("- " + clue.Note);
            l.AddToClassList("clue-item");
            return l;
        }

        /// <summary>Uses the evidence Sprite if assigned, otherwise a colored placeholder with the kind written on it.</summary>
        public static void ApplyArt(VisualElement artSlot, Label label, EvidenceModel e)
        {
            foreach (EvidenceKind k in Enum.GetValues(typeof(EvidenceKind)))
                artSlot.RemoveFromClassList("kind--" + k.ToString().ToLowerInvariant());

            label.text = EvidenceModel.KindLabel(e.kind);
            if (e.image != null)
            {
                artSlot.style.backgroundImage = new StyleBackground(e.image);
                artSlot.AddToClassList("ev-art--sprite");
            }
            else
            {
                artSlot.style.backgroundImage = StyleKeyword.Null;
                artSlot.RemoveFromClassList("ev-art--sprite");
                artSlot.AddToClassList("kind--" + e.kind.ToString().ToLowerInvariant());
            }
        }
    }
}
