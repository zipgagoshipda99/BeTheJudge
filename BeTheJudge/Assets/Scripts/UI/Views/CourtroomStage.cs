using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    public enum Speaker
    {
        Clerk,       // narrator: case summary, reminders
        Prosecutor,
        Defense,
        Defendant,
        Courtroom    // reactions from the room
    }

    /// <summary>Optional court-wide art. Leave empty to keep the placeholder shapes.</summary>
    [Serializable]
    public class CourtArt
    {
        public Sprite background;
        public Sprite prosecutor;
        public Sprite defense;
    }

    /// <summary>
    /// The courtroom seen from the judge's bench: prosecutor, defendant and defense lawyer,
    /// plus a dialogue box. Shared by the Trial, Verdict and Result screens.
    /// </summary>
    public class CourtroomStage
    {
        static readonly Color[] DefendantColors =
        {
            new(0.55f, 0.45f, 0.30f), new(0.35f, 0.45f, 0.35f), new(0.45f, 0.38f, 0.50f),
            new(0.60f, 0.40f, 0.25f), new(0.40f, 0.42f, 0.45f), new(0.30f, 0.38f, 0.52f)
        };

        readonly VisualElement root, bg, stamp, tabs, defendantArt, defendantBody;
        readonly VisualElement prosecutor, defendant, defense;
        readonly Label speakerLabel, text, defendantName, stampLabel;
        readonly Button tabClerk, tabPros, tabDef, tabGallery;
        readonly ScrollView scroll;
        readonly VisualElement world, cast;

        const float CloseUpZoom = 1.3f;

        CaseModel currentCase;
        Speaker hearingTab;
        Func<string> sayName = () => "", sayLine = () => "";
        string stampKey;
        bool interactive;

        string fullText = "";
        int shownChars;
        IVisualElementScheduledItem typer;
        IVisualElementScheduledItem shaker;

        public CourtroomStage(VisualElement stageRoot, CourtArt art)
        {
            root = stageRoot;
            bg = root.Q("stage-bg");
            world = root.Q("stage-world");
            cast = root.Q("stage-cast");
            if (art?.background == null) bg.Add(new PerspectiveRoom()); // drawn room until real art exists
            stampLabel = root.Q<Label>("stage-stamp");
            stamp = stampLabel;
            stamp.pickingMode = PickingMode.Ignore;
            tabs = root.Q("dialogue-tabs");
            prosecutor = root.Q("actor-prosecutor");
            defendant = root.Q("actor-defendant");
            defense = root.Q("actor-defense");
            defendantArt = root.Q("actor-defendant-art");
            defendantBody = root.Q("actor-defendant-body");
            defendantName = root.Q<Label>("actor-defendant-name");
            speakerLabel = root.Q<Label>("dialogue-speaker");
            text = root.Q<Label>("dialogue-text");
            scroll = root.Q<ScrollView>("dialogue-scroll");
            tabClerk = root.Q<Button>("talk-clerk");
            tabPros = root.Q<Button>("talk-pros");
            tabDef = root.Q<Button>("talk-def");
            tabGallery = root.Q<Button>("talk-gallery");
            tabGallery.clicked += ShowGallery;

            tabClerk.clicked += () => ShowHearing(Speaker.Clerk);
            tabPros.clicked += () => ShowHearing(Speaker.Prosecutor);
            tabDef.clicked += () => ShowHearing(Speaker.Defense);
            prosecutor.RegisterCallback<ClickEvent>(_ => { if (interactive) ShowHearing(Speaker.Prosecutor); });
            defense.RegisterCallback<ClickEvent>(_ => { if (interactive) ShowHearing(Speaker.Defense); });
            defendant.RegisterCallback<ClickEvent>(_ => { if (interactive) ShowHearing(Speaker.Clerk); });

            // Click the dialogue box to finish the typing animation.
            root.Q("dialogue").RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target is Button) return; // tab clicks start new text; don't skip it
                if (IsCinematic) return;          // during the hearing, HearingView owns clicks
                FinishTyping();
            });

            ApplyArt(bg, art?.background, "stage--art", root);
            ApplyArt(root.Q("actor-prosecutor-art"), art?.prosecutor, "actor__art--sprite");
            ApplyArt(root.Q("actor-defense-art"), art?.defense, "actor__art--sprite");
        }

        public void SetVisible(bool visible) => root.EnableInClassList("hidden", !visible);

        // ---------- Hearing cutscene: full-screen courtroom and a camera that turns to the speaker ----------

        public bool IsCinematic => root.ClassListContains("stage--cinematic");

        public void SetCinematic(bool on)
        {
            root.EnableInClassList("stage--cinematic", on);
            if (!on) Focus(HearingFocus.Wide);
        }

        /// <summary>
        /// Moves and zooms the courtroom so the speaker is in front of the judge.
        /// With scale around the centre, a point x lands at cx + (x - cx) * zoom + t, so t = -(x - cx) * zoom centres it.
        /// </summary>
        public void Focus(HearingFocus focus)
        {
            var target = focus switch
            {
                HearingFocus.Defendant => defendant,
                HearingFocus.Prosecutor => prosecutor,
                HearingFocus.Defense => defense,
                _ => null
            };
            var size = world.layout.size;
            if (target == null || float.IsNaN(size.x) || size.x <= 0)
            {
                world.style.translate = new Translate(0, 0);
                world.style.scale = new Scale(Vector2.one);
                return;
            }
            float x = cast.layout.x + target.layout.center.x;
            float y = cast.layout.y + target.layout.y + 110f;          // head and shoulders
            float cx = size.x / 2f, cy = size.y / 2f;
            float tx = -(x - cx) * CloseUpZoom;
            float ty = size.y * 0.36f - (cy + (y - cy) * CloseUpZoom);
            world.style.translate = new Translate(tx, ty);
            world.style.scale = new Scale(new Vector2(CloseUpZoom, CloseUpZoom));
        }

        public bool IsTyping => shownChars < fullText.Length;

        /// <summary>Loads a case: defendant look and the three hearing texts.</summary>
        public void SetCase(CaseModel c)
        {
            currentCase = c;
            defendantName.text = c.DefendantName.ToUpperInvariant();
            int hash = Math.Abs(c.defendantName.GetHashCode());
            defendantBody.style.backgroundColor = DefendantColors[hash % DefendantColors.Length];
            ApplyArt(defendantArt, c.defendantPortrait, "actor__art--sprite");

            hearingTab = Speaker.Clerk;
            tabGallery.EnableInClassList("hidden", string.IsNullOrEmpty(c.GalleryOpinion));
            HideStamp();
        }

        /// <summary>Trial mode: tabs and character clicks switch who is talking.</summary>
        public void SetInteractive(bool on)
        {
            interactive = on;
            tabs.EnableInClassList("hidden", !on);
        }

        public void ShowHearing(Speaker who) => ShowHearing(who, animate: true);

        public void ShowHearing(Speaker who, bool animate)
        {
            hearingTab = who;
            tabClerk.EnableInClassList("active", who == Speaker.Clerk);
            tabPros.EnableInClassList("active", who == Speaker.Prosecutor);
            tabDef.EnableInClassList("active", who == Speaker.Defense);
            tabGallery.RemoveFromClassList("active");
            switch (who)
            {
                case Speaker.Prosecutor:
                    Say(Speaker.Prosecutor, () => Loc.T("Prosecutor"), () => currentCase?.ProsecutionStatement, animate); break;
                case Speaker.Defense:
                    Say(Speaker.Defense, () => Loc.T("Defense lawyer"), () => currentCase?.DefenseStatement, animate); break;
                default:
                    Say(Speaker.Clerk, () => Loc.T("Court clerk - what happened"), () => currentCase?.Summary, animate); break;
            }
        }

        /// <summary>The public gallery: what people want (opinion, not the truth). Hidden for cases without it.</summary>
        public void ShowGallery()
        {
            tabClerk.RemoveFromClassList("active");
            tabPros.RemoveFromClassList("active");
            tabDef.RemoveFromClassList("active");
            tabGallery.AddToClassList("active");
            Say(Speaker.Courtroom, () => Loc.T("The gallery"), () => currentCase?.GalleryOpinion);
        }

        public Speaker CurrentHearingTab => hearingTab;

        /// <summary>
        /// Puts a line in the dialogue box and highlights who is speaking.
        /// Name and line are functions so they can be re-read in the new language when KR / EN is switched.
        /// </summary>
        public void Say(Speaker who, Func<string> name, Func<string> line, bool animate = true)
        {
            sayName = name ?? (() => "");
            sayLine = line ?? (() => "");
            speakerLabel.text = sayName();
            prosecutor.EnableInClassList("speaking", who == Speaker.Prosecutor);
            defense.EnableInClassList("speaking", who == Speaker.Defense);
            defendant.EnableInClassList("speaking", who == Speaker.Defendant);
            root.EnableInClassList("stage--all-lit", who is Speaker.Clerk or Speaker.Courtroom);

            fullText = sayLine() ?? "";
            scroll.scrollOffset = Vector2.zero;
            typer?.Pause();
            if (!animate || fullText.Length == 0)
            {
                FinishTyping();
                return;
            }
            shownChars = 0;
            text.text = "";
            typer = text.schedule.Execute(() =>
            {
                shownChars = Mathf.Min(fullText.Length, shownChars + 2);
                text.text = fullText.Substring(0, shownChars);
            }).Every(16).Until(() => shownChars >= fullText.Length);
        }

        public void FinishTyping()
        {
            typer?.Pause();
            shownChars = fullText.Length;
            text.text = fullText;
        }

        /// <summary>Gavel moment: big stamp over the defendant and a short screen shake.</summary>
        /// <param name="englishWord">"GUILTY" / "INNOCENT" (translated).</param>
        public void Stamp(string englishWord, bool good)
        {
            stampKey = englishWord;
            stampLabel.text = Loc.T(englishWord);
            stamp.RemoveFromClassList("stamp--in");
            stamp.EnableInClassList("stamp--good", good);
            stamp.RemoveFromClassList("hidden");
            // Next frame, so the transition from big/transparent to normal actually plays.
            stamp.schedule.Execute(() => stamp.AddToClassList("stamp--in")).StartingIn(30);
            stamp.schedule.Execute(Shake).StartingIn(200);
        }

        /// <summary>Re-reads every text in the current language, without replaying animations.</summary>
        public void OnLanguageChanged()
        {
            if (currentCase != null) defendantName.text = currentCase.DefendantName.ToUpperInvariant();
            speakerLabel.text = sayName();
            fullText = sayLine() ?? "";
            FinishTyping();
            if (stampKey != null) stampLabel.text = Loc.T(stampKey);
        }

        public void HideStamp()
        {
            stamp.RemoveFromClassList("stamp--in");
            stamp.AddToClassList("hidden");
        }

        void Shake()
        {
            int ticks = 0;
            shaker?.Pause();
            shaker = root.schedule.Execute(() =>
            {
                ticks++;
                float strength = 10f * (1f - ticks / 10f);
                float x = (ticks % 2 == 0 ? 1 : -1) * strength;
                root.style.translate = new Translate(x, strength * 0.4f);
                if (ticks >= 10) root.style.translate = new Translate(0, 0);
            }).Every(30).Until(() => ticks >= 10);
        }

        static void ApplyArt(VisualElement slot, Sprite sprite, string spriteClass, VisualElement classTarget = null)
        {
            var target = classTarget ?? slot;
            if (sprite != null)
            {
                slot.style.backgroundImage = new StyleBackground(sprite);
                target.AddToClassList(spriteClass);
            }
            else
            {
                slot.style.backgroundImage = StyleKeyword.Null;
                target.RemoveFromClassList(spriteClass);
            }
        }
    }
}
