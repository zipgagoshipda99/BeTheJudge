using System;
using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>Circumstances that move a sentence. The judge backs each with a fact from the case file.</summary>
    public enum SentencingFactor
    {
        FirstOffense,   // mitigating
        Recovered,      // mitigating: the loss was returned or recovered
        Remorse,        // mitigating
        Weapon,         // aggravating
        SeriousInjury,  // aggravating
        RepeatOffender  // aggravating
    }

    /// <summary>Which facts show a sentencing factor in this case (hidden answer data).</summary>
    [Serializable]
    public class FactorProof
    {
        public SentencingFactor factor;
        public List<string> factIds = new();
    }

    /// <summary>
    /// The sentencing rule the player can see and use: start from the article's usual sentence,
    /// one step lighter per mitigating factor, one step heavier per aggravating one, within the article's range.
    /// </summary>
    public static class SentencingFactors
    {
        public static IEnumerable<SentencingFactor> All => (SentencingFactor[])Enum.GetValues(typeof(SentencingFactor));

        public static bool IsMitigating(SentencingFactor f) => f <= SentencingFactor.Remorse;

        public static string Label(SentencingFactor f) => Loc.T(f switch
        {
            SentencingFactor.FirstOffense => "First offense",
            SentencingFactor.Recovered => "Loss recovered",
            SentencingFactor.Remorse => "Remorse",
            SentencingFactor.Weapon => "Weapon used",
            SentencingFactor.SeriousInjury => "Serious injury",
            _ => "Repeat offender"
        });

        public static SentenceTier Recommend(Statute s, IEnumerable<SentencingFactor> backed)
        {
            if (s == null) return SentenceTier.Fine;
            int step = (int)s.baseSentence + backed.Distinct().Sum(f => IsMitigating(f) ? -1 : 1);
            step = Math.Clamp(step, (int)s.minSentence, (int)SentenceTier.Prison);
            return (SentenceTier)step;
        }
    }
}
