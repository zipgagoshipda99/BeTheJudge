using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeTheJudge
{
    public enum DocumentKind
    {
        Indictment,   // the prosecution's charge
        Statement,    // what a person said
        Report,       // police / expert report
        Record,       // logs, receipts, seizure lists
        Media,        // photo or video, shown on the court screen
        InjuryChart   // medical body chart, shown on the court screen
    }

    /// <summary>One line of a document. Every line can be picked up as a fact and cited in the judgment.</summary>
    [Serializable]
    public class DocLine
    {
        [Tooltip("Leave empty for lines that are never part of the answer key; an id is generated.")]
        public string id;
        [TextArea(1, 3)] public string text;
        [TextArea(1, 3)] public string textKr;

        public string Text => Loc.Pick(text, textKr);
    }

    /// <summary>A paper in the case file (or a photo / video / body chart shown on the court screen).</summary>
    [Serializable]
    public class CaseDocument
    {
        public string id;
        public DocumentKind kind;
        public Side submittedBy;
        public string title;
        public string titleKr;
        public string header;
        public string headerKr;
        public List<DocLine> lines = new();
        public MediaClip media = new();
        [Tooltip("Collected in breach of the law (Art. 31): its facts can't be used to prove guilt. Not labelled on the paper: illegalNote states how it was obtained, as a plain fact.")]
        public bool collectedIllegally;
        [TextArea(1, 3)] public string illegalNote;
        [TextArea(1, 3)] public string illegalNoteKr;

        public string IllegalNote => Loc.Pick(illegalNote, illegalNoteKr);

        public string Title => Loc.Pick(title, titleKr);
        public string Header => Loc.Pick(header, headerKr);
        public bool OnCourtScreen => kind is DocumentKind.Media or DocumentKind.InjuryChart;

        public string LineId(int index) => string.IsNullOrEmpty(lines[index].id) ? $"{id}.{index}" : lines[index].id;
        public string ObjectId(int frame, int obj)
        {
            var o = media.frames[frame].objects[obj];
            return string.IsNullOrEmpty(o.id) ? $"{id}.f{frame}.o{obj}" : o.id;
        }
    }

    /// <summary>A fact the judge can cite: one document line or one spot on a photo / chart.</summary>
    public readonly struct Fact
    {
        public readonly string Id;
        public readonly CaseDocument Document;
        readonly Func<string> text;

        public Fact(string id, CaseDocument doc, Func<string> text)
        {
            Id = id;
            Document = doc;
            this.text = text;
        }

        public string Text => text();
        public string Source => Document.Title;
    }

    /// <summary>Hidden answer key: which facts genuinely prove one element of the charged statute.</summary>
    [Serializable]
    public class ElementProof
    {
        public string elementId;
        public List<string> factIds = new();
    }
}
