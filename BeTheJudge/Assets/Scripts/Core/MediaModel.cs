using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeTheJudge
{
    /// <summary>
    /// A photo (1 frame) or a video (several frames) attached to an evidence item.
    /// The player looks through it in the media viewer and has to find the clues themselves.
    /// </summary>
    [Serializable]
    public class MediaClip
    {
        public List<MediaFrame> frames = new();

        public bool IsVideo => frames.Count > 1;
    }

    /// <summary>One still image of a photo or video.</summary>
    [Serializable]
    public class MediaFrame
    {
        [Tooltip("Shown on the frame, e.g. the camera clock \"21:14:05\".")]
        public string label;

        [Tooltip("Optional art. If empty, the caption and placeholder boxes are drawn.")]
        public Sprite image;

        [Tooltip("Placeholder description of the scene, used until real art exists.")]
        [TextArea(1, 3)] public string caption;
        [TextArea(1, 3)] public string captionKr;

        public List<MediaObject> objects = new();

        public string Caption => Loc.Pick(caption, captionKr);
    }

    /// <summary>A clickable spot on a frame. Clues are what the judge is looking for; the rest are decoys.</summary>
    [Serializable]
    public class MediaObject
    {
        [Tooltip("Fact id used by the judgment answer key (new case format). Optional.")]
        public string id;
        public string label;
        public string labelKr;

        [Tooltip("Position and size as fractions of the frame (0..1).")]
        public Rect area = new(0.4f, 0.4f, 0.2f, 0.2f);

        [Tooltip("Too small to see unless the judge zooms in.")]
        public bool needsZoom;

        public bool isClue;

        [Tooltip("What the judge notices when clicking it.")]
        [TextArea(1, 3)] public string note;
        [TextArea(1, 3)] public string noteKr;

        public string Label => Loc.Pick(label, labelKr);
        public string Note => Loc.Pick(note, noteKr);
    }

    /// <summary>Identifies one clue: evidence index, frame index, object index.</summary>
    public readonly struct ClueId : IEquatable<ClueId>
    {
        public readonly int Evidence, Frame, Object;

        public ClueId(int evidence, int frame, int obj)
        {
            Evidence = evidence;
            Frame = frame;
            Object = obj;
        }

        public bool Equals(ClueId o) => Evidence == o.Evidence && Frame == o.Frame && Object == o.Object;
        public override bool Equals(object obj) => obj is ClueId o && Equals(o);
        public override int GetHashCode() => (Evidence * 397 ^ Frame) * 397 ^ Object;
    }
}
