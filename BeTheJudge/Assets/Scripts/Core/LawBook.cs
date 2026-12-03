using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeTheJudge
{
    public enum StatuteKind
    {
        Offense,        // a crime: all elements must be proven to convict
        Justification,  // e.g. self-defence: if all elements are proven, the act is not punished
        Procedure       // rules of the court (read-only, e.g. "no proof, no guilt")
    }

    /// <summary>One requirement of a statute (a "구성요건"). Each must be backed by evidence.</summary>
    [Serializable]
    public class StatuteElement
    {
        public string id;
        [Tooltip("What this requirement is about (owned, took, intent, force...). Elements of different articles " +
                 "with the same concept are the same question, so a citation carries over when the charge is corrected.")]
        public string concept;
        [TextArea(1, 3)] public string text;
        [TextArea(1, 3)] public string textKr;

        public string Text => Loc.Pick(text, textKr);
    }

    /// <summary>One article of the fictional criminal code.</summary>
    [Serializable]
    public class Statute
    {
        public string id;
        public string number;          // "Art. 12"
        public StatuteKind kind;
        public string title;
        public string titleKr;
        [TextArea(2, 5)] public string body;
        [TextArea(2, 5)] public string bodyKr;
        [TextArea(1, 3)] public string penalty;
        [TextArea(1, 3)] public string penaltyKr;
        public List<StatuteElement> elements = new();
        [Tooltip("Lighter crimes contained in this one (e.g. Robbery contains Theft). The judge may correct the charge down to these.")]
        public List<string> lesserIncludedIds = new();
        [Tooltip("The lightest sentence this article allows (e.g. Robbery: prison only). Lighter tiers can't be chosen.")]
        public SentenceTier minSentence = SentenceTier.Fine;
        [Tooltip("The usual sentence before sentencing factors (first offense, weapon...) move it.")]
        public SentenceTier baseSentence = SentenceTier.Probation;
        [Tooltip("The day this article enters the judge's criminal code (one new idea per day). 1 = from the start.")]
        public int unlockDay = 1;

        public string Title => Loc.Pick(title, titleKr);
        public string Body => Loc.Pick(body, bodyKr);
        public string Penalty => Loc.Pick(penalty, penaltyKr);
        public string NumberAndTitle => $"{number}  {Title}";
        public bool CanApply => kind != StatuteKind.Procedure;
        public bool Allows(SentenceTier tier) => tier >= minSentence;
        public bool InForce(int day) => day >= unlockDay;
    }

    /// <summary>The fictional country's criminal code: the book on the judge's desk.</summary>
    [CreateAssetMenu(fileName = "LawBook", menuName = "BeTheJudge/Law Book")]
    public class LawBook : ScriptableObject
    {
        public string codeName;
        public string codeNameKr;
        public List<Statute> statutes = new();

        public string CodeName => Loc.Pick(codeName, codeNameKr);

        public Statute Find(string id) => string.IsNullOrEmpty(id) ? null : statutes.Find(s => s.id == id);

        /// <summary>Articles that enter the code on this day (the morning court notice).</summary>
        public List<Statute> NewOn(int day) => statutes.FindAll(s => s.unlockDay == day);
    }
}
