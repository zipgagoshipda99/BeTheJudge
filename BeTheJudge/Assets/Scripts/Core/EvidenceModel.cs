using System;
using UnityEngine;

namespace BeTheJudge
{
    /// <summary>Which side brought this evidence to court.</summary>
    public enum Side
    {
        Prosecution,
        Defense
    }

    /// <summary>What the evidence physically is. Used for the placeholder card until real art is assigned.</summary>
    public enum EvidenceKind
    {
        Photo,
        Video,
        Document,
        Receipt,
        Object,
        Statement,
        Record,
        Phone
    }

    /// <summary>
    /// A piece of evidence submitted by one side. Pure data, edited inside a CaseModel asset.
    /// There is deliberately no "this is reliable" flag shown to the player: the examined text has to be read and judged.
    /// </summary>
    [Serializable]
    public class EvidenceModel
    {
        public string title;
        public Side submittedBy;
        public EvidenceKind kind;

        [Tooltip("Optional art. If empty, a placeholder card is drawn.")]
        public Sprite image;

        [Tooltip("Photo or video the judge can look through after examining it. Leave empty for paper evidence.")]
        public MediaClip media = new();

        [Tooltip("What everyone can see before the judge looks closer.")]
        [TextArea(2, 5)] public string summary;

        [Tooltip("Revealed when the judge spends court time to examine it.")]
        [TextArea(2, 5)] public string examinedDetail;

        [Header("Illegally collected evidence")]
        [Tooltip("If true, the judge must decide whether the court may use it.")]
        public bool collectedIllegally;

        [TextArea(1, 3)] public string illegalNote;

        [Header("Korean (empty fields fall back to English)")]
        public EvidenceKorean korean = new();

        public bool HasMedia => media != null && media.frames.Count > 0;

        public string Title => Loc.Pick(title, korean.title);
        public string Summary => Loc.Pick(summary, korean.summary);
        public string ExaminedDetail => Loc.Pick(examinedDetail, korean.examinedDetail);
        public string IllegalNote => Loc.Pick(illegalNote, korean.illegalNote);

        public static string KindLabel(EvidenceKind k) => Loc.T(k.ToString().ToUpperInvariant());

        public static string SideLabel(Side s) => Loc.T(s == Side.Prosecution ? "Prosecution" : "Defense");

        public static string SubmittedBy(Side s) =>
            Loc.T(s == Side.Prosecution ? "Submitted by the Prosecution" : "Submitted by the Defense");
    }

    /// <summary>Korean versions of an evidence item's text fields.</summary>
    [Serializable]
    public class EvidenceKorean
    {
        public string title;
        [TextArea(2, 5)] public string summary;
        [TextArea(2, 5)] public string examinedDetail;
        [TextArea(1, 3)] public string illegalNote;
    }
}
