using System.Collections.Generic;

namespace BeTheJudge
{
    /// <summary>
    /// The real legal terms behind the plain labels on screen, with a one-line meaning.
    /// Shown only when the player hovers a marked term (TermTooltip), never as a caption.
    /// </summary>
    public static class Glossary
    {
        public readonly struct Entry
        {
            public readonly string Title, Body;
            public Entry(string title, string body) { Title = title; Body = body; }
        }

        readonly struct Term
        {
            public readonly string TitleEn, BodyEn, TitleKr, BodyKr;
            public Term(string titleEn, string bodyEn, string titleKr, string bodyKr)
            {
                TitleEn = titleEn; BodyEn = bodyEn; TitleKr = titleKr; BodyKr = bodyKr;
            }
        }

        static readonly Dictionary<string, Term> terms = new()
        {
            ["burden"] = new("Burden of proof",
                "The prosecution must prove every element. The defendant never has to prove innocence.",
                "증명 책임",
                "죄의 조건은 모두 검사가 증명해야 한다. 피고인이 무죄를 증명할 필요는 없다."),
            ["element"] = new("Element of the crime",
                "A condition the crime needs. If even one is not proven, it is not this crime.",
                "구성요건",
                "이 죄가 되려면 갖춰져야 하는 조건. 하나라도 증명되지 않으면 이 죄가 아니다."),
            ["article"] = new("Application of law",
                "The part of a judgment that names the article the court applies.",
                "법령의 적용",
                "판결문에서 어떤 법 조문을 적용했는지 적는 부분."),
            ["lesser"] = new("Lesser included offense",
                "If only a lighter crime contained in the charge is proven, the court convicts of that crime.",
                "축소사실 인정",
                "기소된 죄보다 가벼운 죄만 증명되면, 그 죄로 처벌한다."),
            ["defences"] = new("Justifications",
                "Circumstances that mean no punishment even when every element is proven, such as self-defence.",
                "위법성 조각 사유",
                "죄의 조건이 다 갖춰져도 처벌하지 않는 사정. 정당방위가 대표적이다."),
            ["sentence"] = new("Operative part (the order)",
                "The conclusion of the judgment. The punishment is written here.",
                "주문",
                "판결의 결론 부분. 형량이 여기 적힌다."),
            ["guide"] = new("Sentencing factors",
                "Start from the article's usual sentence: each circumstance in the defendant's favour makes it one step lighter, each against makes it one step heavier.",
                "양형 사정",
                "조문의 보통 형에서 시작해, 피고인에게 유리한 사정마다 한 단계 가볍게, 불리한 사정마다 한 단계 무겁게 정한다."),
            ["charge"] = new("Facts charged",
                "The crime the prosecutor wrote in the indictment. If it is not proven, the defendant is not guilty.",
                "공소사실",
                "검사가 공소장에 적은 범죄 사실. 증명되지 않으면 무죄다."),
        };

        public static IEnumerable<string> Keys => terms.Keys;

        public static Entry Get(string key) =>
            terms.TryGetValue(key, out var t)
                ? new Entry(Loc.Pick(t.TitleEn, t.TitleKr), Loc.Pick(t.BodyEn, t.BodyKr))
                : default;
    }
}
