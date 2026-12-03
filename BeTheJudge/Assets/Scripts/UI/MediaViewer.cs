using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The court screen: shows a photo, a video (frame by frame) or a body chart, big.
    /// Click the picture to zoom in on that spot; click objects to inspect them.
    /// Small objects (needsZoom) only appear while zoomed in.
    /// It doesn't know what an object click MEANS: the caller passes that in (clue for old cases, fact for new ones).
    /// </summary>
    public class MediaViewer
    {
        const float ZoomScale = 2.5f;

        readonly GameManager game;
        readonly VisualElement overlay, canvas, objectLayer, controls;
        readonly Label title, caption, stamp, counter, note;
        readonly Button prev, next;

        string shownTitle;
        MediaClip clip;
        Func<int, int, bool> isMarked;   // (frame, object) -> highlight as found / picked up
        Action<int, int> onInspect;      // (frame, object) clicked
        int frameIndex;
        bool zoomed;

        public bool IsOpen => !overlay.ClassListContains("hidden");
        public int FrameIndex => frameIndex;
        public bool IsZoomed => zoomed;

        public MediaViewer(VisualElement root, GameManager game)
        {
            this.game = game;
            overlay = root.Q("media-overlay");
            canvas = root.Q("media-canvas");
            objectLayer = root.Q("media-objects");
            controls = root.Q("media-controls");
            title = root.Q<Label>("media-title");
            caption = root.Q<Label>("media-caption");
            stamp = root.Q<Label>("media-stamp");
            counter = root.Q<Label>("media-counter");
            note = root.Q<Label>("media-note");
            prev = root.Q<Button>("media-prev");
            next = root.Q<Button>("media-next");

            root.Q<Button>("media-close").clicked += Close;
            prev.clicked += () => ShowFrame(frameIndex - 1);
            next.clicked += () => ShowFrame(frameIndex + 1);

            // Clicking the picture (not an object) zooms in on that spot, or back out.
            canvas.RegisterCallback<ClickEvent>(evt =>
            {
                var size = canvas.layout.size;
                if (size.x <= 0 || size.y <= 0) return;
                ToggleZoom(new Vector2(evt.localPosition.x / size.x, evt.localPosition.y / size.y));
            });
        }

        /// <summary>Generic open: any clip, with the caller deciding what a click does.</summary>
        public void Open(string clipTitle, MediaClip media, bool bodyChart, Func<int, int, bool> marked, Action<int, int> inspect)
        {
            if (media == null || media.frames.Count == 0) return;
            shownTitle = clipTitle;
            clip = media;
            isMarked = marked;
            onInspect = inspect;
            canvas.EnableInClassList("media-canvas--body", bodyChart);
            overlay.RemoveFromClassList("hidden");
            overlay.BringToFront();
            ShowFrame(0);
        }

        /// <summary>Old case format: photo / video attached to an evidence card; objects are clues.</summary>
        public void OpenEvidence(int evidenceIndex)
        {
            var session = game.CurrentSession;
            if (session == null || !session.CanOpenMedia(evidenceIndex)) return;
            var e = session.Case.evidence[evidenceIndex];
            Open(e.Title, e.media, false,
                (f, o) => session.IsClueFound(new ClueId(evidenceIndex, f, o)),
                (f, o) => game.FindClue(new ClueId(evidenceIndex, f, o)));
        }

        public void Close()
        {
            overlay.AddToClassList("hidden");
            clip = null;
        }

        public void ShowFrame(int index)
        {
            if (clip == null) return;
            frameIndex = Mathf.Clamp(index, 0, clip.frames.Count - 1);
            SetZoom(false, new Vector2(0.5f, 0.5f));
            note.text = "";
            Refresh();
        }

        /// <param name="point">Spot to zoom on, as fractions of the frame (0..1).</param>
        public void ToggleZoom(Vector2 point) => SetZoom(!zoomed, point);

        void SetZoom(bool on, Vector2 point)
        {
            zoomed = on;
            canvas.style.transformOrigin = new TransformOrigin(Length.Percent(point.x * 100f), Length.Percent(point.y * 100f));
            canvas.style.scale = new Scale(on ? new Vector2(ZoomScale, ZoomScale) : Vector2.one);
            canvas.EnableInClassList("media-canvas--zoomed", on);
        }

        /// <summary>The judge clicks an object on the current frame.</summary>
        public void Inspect(int objectIndex)
        {
            var frame = clip?.frames[frameIndex];
            if (frame == null || objectIndex < 0 || objectIndex >= frame.objects.Count) return;
            var obj = frame.objects[objectIndex];
            if (obj.needsZoom && !zoomed) return;

            note.text = $"{obj.Label}: {obj.Note}";
            onInspect?.Invoke(frameIndex, objectIndex);
            Refresh();
        }

        public void Refresh()
        {
            if (clip == null) return;
            var frame = clip.frames[frameIndex];

            title.text = shownTitle;
            stamp.text = frame.label;
            bool hasArt = frame.image != null;
            canvas.style.backgroundImage = hasArt ? new StyleBackground(frame.image) : StyleKeyword.Null;
            canvas.EnableInClassList("media-canvas--art", hasArt);
            caption.text = hasArt ? "" : frame.Caption;

            controls.EnableInClassList("hidden", !clip.IsVideo);
            counter.text = Loc.F("Frame {0} / {1}", frameIndex + 1, clip.frames.Count);
            prev.SetEnabled(frameIndex > 0);
            next.SetEnabled(frameIndex < clip.frames.Count - 1);

            objectLayer.Clear();
            for (int i = 0; i < frame.objects.Count; i++)
            {
                int index = i;
                var obj = frame.objects[i];
                // The name shows only once the judge has looked at it: an unlabelled box doesn't give the answer away.
                bool found = isMarked != null && isMarked(frameIndex, i);
                var box = new Label(found ? obj.Label : "");
                box.AddToClassList("media-obj");
                box.EnableInClassList("media-obj--small", obj.needsZoom);
                box.EnableInClassList("media-obj--found", found);
                box.style.left = Length.Percent(obj.area.x * 100f);
                box.style.top = Length.Percent(obj.area.y * 100f);
                box.style.width = Length.Percent(obj.area.width * 100f);
                box.style.height = Length.Percent(obj.area.height * 100f);
                box.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation(); // don't also zoom
                    Inspect(index);
                });
                objectLayer.Add(box);
            }
        }

        public void OnLanguageChanged()
        {
            if (IsOpen) Refresh();
        }
    }
}
