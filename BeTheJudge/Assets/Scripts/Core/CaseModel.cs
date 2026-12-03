using System.Collections.Generic;
using UnityEngine;

namespace BeTheJudge
{
    /// <summary>Sentence options for a guilty verdict, from lightest to heaviest.</summary>
    public enum SentenceTier
    {
        Fine = 0,       // pay money
        Probation = 1,  // stay free, but supervised
        Prison = 2      // locked up
    }

    /// <summary>
    /// One hand-written court case (pure data + text in the current language).
    /// The "Hidden truth" fields are never shown before the Day Summary.
    /// </summary>
    [CreateAssetMenu(fileName = "DayX_CaseY", menuName = "BeTheJudge/Case")]
    public class CaseModel : ScriptableObject
    {
        [Header("Schedule")]
        public int day = 1;
        public int order = 1;

        [Header("Docket")]
        public string title;
        public string defendantName;
        [Tooltip("Optional art for the defendant. If empty, a placeholder silhouette is drawn.")]
        public Sprite defendantPortrait;
        public string charge;
        [Tooltip("Plain-English explanation of the charge, shown under it.")]
        [TextArea(1, 3)] public string chargeExplained;
        [Range(1, 3)] public int severity = 1;

        [Header("Hearing")]
        [TextArea(3, 8)] public string summary;
        [TextArea(3, 8)] public string prosecutionStatement;
        [TextArea(3, 8)] public string defenseStatement;
        public List<EvidenceModel> evidence = new();

        [Header("Case file (new format: documents + judgment draft)")]
        [Tooltip("If not empty, the case is judged at the bench by writing a judgment.")]
        public List<CaseDocument> documents = new();
        [Tooltip("Statute id the prosecution charges (from the LawBook).")]
        public string chargeStatuteId;
        [Tooltip("Justification the defense claims, e.g. self-defence. Optional.")]
        public string defenseStatuteId;
        [Tooltip("Hidden: the crime actually proven. Empty = the charge. Set it to a lesser crime when the prosecution over-charged.")]
        public string correctStatuteId;

        public string CorrectStatuteId => string.IsNullOrEmpty(correctStatuteId) ? chargeStatuteId : correctStatuteId;

        [Header("Sentencing")]
        [Tooltip("Always shown on the verdict screen.")]
        [TextArea(1, 3)] public string sentencingGuide;
        [Tooltip("Per-article guides, shown only while that article is applied (so the charge's guide can't hint at the lesser crime).")]
        public List<ArticleGuide> articleGuides = new();
        [Tooltip("Facts that show each sentencing factor (first offense, weapon...). The judge backs factors with them.")]
        public List<FactorProof> factorProofs = new();
        [Tooltip("Record, family, remorse. Shown with the Sentencing discretion upgrade.")]
        [TextArea(1, 3)] public string background;

        [Header("Hidden truth")]
        public bool truthIsGuilt;
        public SentenceTier correctSentence;
        [Tooltip("Guilt can only be proven with the illegally collected evidence.")]
        public bool guiltNeedsIllegalEvidence;
        [Tooltip("Reputation lost when a guilty verdict leans on illegal evidence.")]
        public int illegalEvidencePenalty = 15;
        [TextArea(2, 6)] public string truthReveal;
        [Tooltip("Facts that genuinely prove each element of the charged statute.")]
        public List<ElementProof> proofs = new();
        [Tooltip("For an innocent defendant: the element that cannot be proven.")]
        public string unprovenElementId;
        [Tooltip("Facts that contradict the point in dispute: the unproven element, the over-charged part, or a false defence. The clerk's hints quote them.")]
        public List<string> refutingFactIds = new();

        [Header("Gallery (public opinion before the verdict; never the truth)")]
        [TextArea(1, 3)] public string galleryOpinion;

        [Header("Follow-up, two days later (a letter, a notice, a police report on the desk)")]
        [TextArea(1, 3)] public string followUpRight;
        [TextArea(1, 3)] public string followUpWrong;

        [Header("Courtroom reaction (right after the verdict; must not give away the truth)")]
        [TextArea(1, 3)] public string reactionConvicted;
        [TextArea(1, 3)] public string reactionReleased;

        [Header("Press conference question (depends on the ruling, not the truth)")]
        [TextArea(1, 3)] public string pressQuestionConvicted;
        [TextArea(1, 3)] public string pressQuestionReleased;

        [Header("Morning paper (next day, after the truth is out)")]
        public string headlineCorrect;
        public string headlineWrong;
        public string headlineLawfulRelease;

        [Header("Korean (empty fields fall back to English)")]
        public CaseKorean korean = new();

        public bool HasIllegalEvidence => evidence.Exists(e => e.collectedIllegally) || documents.Exists(d => d.collectedIllegally);

        /// <summary>New format: judged at the bench with documents, the law book and a written judgment.</summary>
        public bool UsesJudgment => documents.Count > 0;

        public CaseDocument FindDocument(string id) => documents.Find(d => d.id == id);

        /// <summary>Every citable fact in the case file: all document lines and all photo / chart spots.</summary>
        public IEnumerable<Fact> AllFacts()
        {
            foreach (var doc in documents)
            {
                var d = doc;
                for (int i = 0; i < d.lines.Count; i++)
                {
                    var line = d.lines[i];
                    yield return new Fact(d.LineId(i), d, () => line.Text);
                }
                for (int f = 0; f < d.media.frames.Count; f++)
                    for (int o = 0; o < d.media.frames[f].objects.Count; o++)
                    {
                        var obj = d.media.frames[f].objects[o];
                        yield return new Fact(d.ObjectId(f, o), d, () => $"{obj.Label}: {obj.Note}");
                    }
            }
        }

        public Fact? FindFact(string id)
        {
            foreach (var f in AllFacts())
                if (f.Id == id) return f;
            return null;
        }

        public bool ProvesFactor(SentencingFactor f, string factId) =>
            factorProofs.Exists(p => p.factor == f && p.factIds.Contains(factId));

        public bool ProvesElement(string elementId, string factId) =>
            proofs.Exists(p => p.elementId == elementId && p.factIds.Contains(factId));

        // ---- Text in the current language ----
        public string Title => Loc.Pick(title, korean.title);
        public string DefendantName => Loc.Pick(defendantName, korean.defendantName);
        public string Charge => Loc.Pick(charge, korean.charge);
        public string GalleryOpinion => Loc.Pick(galleryOpinion, korean.galleryOpinion);
        public string FollowUp(bool rulingWasWrong) =>
            rulingWasWrong ? Loc.Pick(followUpWrong, korean.followUpWrong) : Loc.Pick(followUpRight, korean.followUpRight);
        public string ChargeExplained => Loc.Pick(chargeExplained, korean.chargeExplained);
        public string Summary => Loc.Pick(summary, korean.summary);
        public string ProsecutionStatement => Loc.Pick(prosecutionStatement, korean.prosecutionStatement);
        public string DefenseStatement => Loc.Pick(defenseStatement, korean.defenseStatement);
        public string SentencingGuide => Loc.Pick(sentencingGuide, korean.sentencingGuide);
        /// <summary>The guide for the article applied in the judgment; falls back to the case's general guide.</summary>
        public string SentencingGuideFor(string statuteId)
        {
            var g = articleGuides.Find(x => x.statuteId == statuteId);
            return g != null ? Loc.Pick(g.text, g.textKr) : SentencingGuide;
        }
        public string Background => Loc.Pick(background, korean.background);
        public string TruthReveal => Loc.Pick(truthReveal, korean.truthReveal);

        public string Reaction(bool convicted) => convicted
            ? Loc.Pick(reactionConvicted, korean.reactionConvicted)
            : Loc.Pick(reactionReleased, korean.reactionReleased);

        public string PressQuestion(bool convicted) => convicted
            ? Loc.Pick(pressQuestionConvicted, korean.pressQuestionConvicted)
            : Loc.Pick(pressQuestionReleased, korean.pressQuestionReleased);

        public string Headline(VerdictOutcome o) => o switch
        {
            VerdictOutcome.LawfulRelease => Loc.Pick(headlineLawfulRelease, korean.headlineLawfulRelease),
            VerdictOutcome.WrongfulConviction or VerdictOutcome.WrongfulAcquittal or VerdictOutcome.WrongCharge
                => Loc.Pick(headlineWrong, korean.headlineWrong),
            _ => Loc.Pick(headlineCorrect, korean.headlineCorrect)
        };

        public static string SentenceLabel(SentenceTier t) => Loc.T(t switch
        {
            SentenceTier.Fine => "Fine",
            SentenceTier.Probation => "Probation",
            SentenceTier.Prison => "Prison",
            _ => ""
        });

        public static string SentenceExplained(SentenceTier t) => Loc.T(t switch
        {
            SentenceTier.Fine => "Pays money. Goes home today.",
            SentenceTier.Probation => "Stays free, but checked on. Breaks the rules = prison.",
            SentenceTier.Prison => "Locked up. The heaviest choice.",
            _ => ""
        });
    }

    /// <summary>A sentencing guide line for one article of the law book.</summary>
    [System.Serializable]
    public class ArticleGuide
    {
        public string statuteId;
        [TextArea(1, 3)] public string text;
        [TextArea(1, 3)] public string textKr;
    }

    /// <summary>Korean versions of a case's text fields.</summary>
    [System.Serializable]
    public class CaseKorean
    {
        public string title;
        public string defendantName;
        public string charge;
        [TextArea(1, 3)] public string chargeExplained;
        [TextArea(3, 8)] public string summary;
        [TextArea(3, 8)] public string prosecutionStatement;
        [TextArea(3, 8)] public string defenseStatement;
        [TextArea(1, 3)] public string sentencingGuide;
        [TextArea(1, 3)] public string background;
        [TextArea(2, 6)] public string truthReveal;
        [Tooltip("Facts that genuinely prove each element of the charged statute.")]
        public List<ElementProof> proofs = new();
        [Tooltip("For an innocent defendant: the element that cannot be proven.")]
        public string unprovenElementId;
        [Tooltip("Facts that show the unproven element is false.")]
        public List<string> refutingFactIds = new();
        [TextArea(1, 3)] public string reactionConvicted;
        [TextArea(1, 3)] public string reactionReleased;
        [TextArea(1, 3)] public string pressQuestionConvicted;
        [TextArea(1, 3)] public string pressQuestionReleased;
        public string headlineCorrect;
        public string headlineWrong;
        public string headlineLawfulRelease;
        [TextArea(1, 3)] public string galleryOpinion;
        [TextArea(1, 3)] public string followUpRight;
        [TextArea(1, 3)] public string followUpWrong;
    }
}
