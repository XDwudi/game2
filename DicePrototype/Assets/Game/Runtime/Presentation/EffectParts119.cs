using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiceCraft.Presentation
{
    /// <summary>One number of an effect: the word that says what it is and the number ("加成", "+4").</summary>
    public sealed class EffectValue119
    {
        public string kind, number;
        /// <summary>The text leaves the word out because it is the one before ("三种 ×4").</summary>
        public bool inherited;
        public string Text => string.IsNullOrEmpty(kind) ? number : kind + " " + number;
    }

    /// <summary>One statement of an effect: when it applies and the numbers it gives. Without a number it is a plain sentence;
    /// a growth clause says what the card gains each time ("每次生效再" "+0.3").</summary>
    public sealed class EffectClause119
    {
        public string when = "";
        public List<EffectValue119> values = new List<EffectValue119>();
        public bool growth;
        public bool Note => values.Count == 0;
        /// <summary>The clause as one line of text.</summary>
        public string Line => Note ? when : when + (when.Length == 0 ? "" : when.EndsWith("再", StringComparison.Ordinal) ? " " : "，") + string.Join("，", values.Select(v => v.inherited ? v.number : v.Text));
    }

    /// <summary>
    /// V1.1.9 (docs/specs/v119/DEV_PLAN.md C): takes the printed effect of a card apart, so that a sheet can show the number large with
    /// its own picture and the condition beside it, instead of one sentence that says both. The configured texts stay as they
    /// are; nothing is left out (Flat of the parts is Flat of the text, EffectParts119Tests).
    /// </summary>
    public static class EffectParts119
    {
        private static readonly string[] Kinds =
        {
            "牌型倍率", "得分倍率", "得分随机", "得分", "加成", "基础分", "这颗计分", "每颗计分", "各计分", "计分", "每颗再计", "各再计", "再计", "投掷次数", "提交次数",
            "提交栏", "利息最多再", "金币", "卖价", "掷出的概率", "价格", "道具栏", "卡牌栏位", "利息上限", "目标", "点数", "权重"
        };
        private static readonly Regex Number = new Regex("^(?<when>.*?)(?<kind>" + string.Join("|", Kinds.OrderByDescending(k => k.Length)).Replace("点数", "(?<!连续)点数") + @")?(?<more>再)?\s?" + // "每多 1 个连续点数再 +2" counts dice
            @"(?<number>[+−×]\d[\d.]*%?(?:~×?\d[\d.]*)?(?: ?(?:格|次|级|金币))?|\d+ 次)$", RegexOptions.CultureInvariant);

        public static List<EffectClause119> Of(string effect)
        {
            var all = new List<EffectClause119>();
            if (string.IsNullOrWhiteSpace(effect)) return all;
            string last = null; int part = 0;
            foreach (string sentence in effect.TrimEnd('。').Split('；'))
            {
                var waiting = new List<string>(); EffectClause119 open = null;
                foreach (string phrase in Phrases(sentence))
                {
                    var m = Number.Match(phrase);
                    string kind = m.Success ? m.Groups["kind"].Value : "", number = m.Groups["number"].Value;
                    // A bare count ("提交 3 次") is a number only after its word; a number without a word needs one before it.
                    bool value = m.Success && (kind.Length > 0 ? number[0] < '0' || number[0] > '9' || kind.EndsWith("再计", StringComparison.Ordinal) : last != null && (number[0] < '0' || number[0] > '9')
                        && (m.Groups["when"].Value.EndsWith("再", StringComparison.Ordinal) || m.Groups["more"].Success || part == 0));
                    if (!value) { waiting.Add(phrase); continue; }
                    // "每颗计分再 +20": the word stays with the number's name; without a name it ends the condition ("每次生效再 +0.3").
                    string more = m.Groups["more"].Success ? "再" : "", when = m.Groups["when"].Value.Trim() + (kind.Length == 0 ? more : "");
                    if (open == null || when.Length > 0 || waiting.Count > 0)
                    {
                        if (when.Length > 0) waiting.Add(when);
                        all.Add(open = new EffectClause119 { when = string.Join("，", waiting) }); waiting.Clear();
                        open.growth = kind == "得分倍率" || kind.Length == 0 && part > 0;
                    }
                    // "得分 ×1.5，每多 1 个连续点数再 +2": what grows is the multiplier.
                    string named = kind.Length > 0 ? kind + more : last == "得分" && number[0] == '+' ? "得分倍率" : last;
                    open.values.Add(new EffectValue119 { kind = named, number = number, inherited = kind.Length == 0 });
                    if (kind.Length > 0) last = kind;
                }
                if (waiting.Count > 0) all.Add(new EffectClause119 { when = string.Join("，", waiting) });
                part++;
            }
            return all;
        }

        /// <summary>The phrases of one sentence: at every comma, and at the colon after a heading ("4 点以上：…"), but not at one
        /// that introduces a list ("改点：1→2，4、5→3，6→4").</summary>
        private static IEnumerable<string> Phrases(string sentence)
        {
            int colon = sentence.IndexOf('：');
            if (colon >= 0 && sentence.IndexOf('→', colon) > colon) { yield return sentence; yield break; }
            foreach (string phrase in sentence.Split('，', '：')) yield return phrase.Trim();
        }

        /// <summary>The characters of a text without spaces and punctuation, to compare a text with what is shown of it.</summary>
        public static string Flat(string text) => new string((text ?? "").Where(c => !char.IsWhiteSpace(c) && "，。；：、".IndexOf(c) < 0).ToArray());
        public static string Flat(IEnumerable<EffectClause119> parts) => Flat(string.Concat(parts.Select(p => p.Line)));

        /// <summary>
        /// What a diamond changes, as short as it can be said: its numbers alone when its conditions are the one-star card's
        /// ("加成 +16，每次生效再 +1.2"), else the whole sentence.
        /// </summary>
        public static string Change(string from, string to)
        {
            var a = Of(from); var b = Of(to);
            if (a.Count != b.Count || !b.Any(p => p.values.Count > 0)) return to;
            var said = new List<string>();
            for (int i = 0; i < b.Count; i++)
            {
                if (a[i].when != b[i].when || !a[i].values.Select(v => v.kind).SequenceEqual(b[i].values.Select(v => v.kind))) return to;
                if (a[i].values.Select(v => v.number).SequenceEqual(b[i].values.Select(v => v.number))) continue;
                said.Add((b[i].growth || b.Count(p => p.values.Count > 0 && !p.growth) > 1 ? b[i].when + (b[i].when.EndsWith("再", StringComparison.Ordinal) ? " " : "，") : "") + string.Join("，", b[i].values.Select(v => v.inherited ? v.number : v.Text)));
            }
            return said.Count == 0 ? to : string.Join("；", said.Select(s => s.TrimStart('，')));
        }
    }

    /// <summary>The picture of a word, a rule row or a state (Resources/Info119/Icons).</summary>
    public static class InfoIcon119
    {
        private static bool Has(string text, params string[] words) => words.Any(w => text.IndexOf(w, StringComparison.Ordinal) >= 0);
        private static bool Starts(string text, params string[] words) => words.Any(w => text.StartsWith(w, StringComparison.Ordinal));

        /// <summary>A value that lies on certain dice ("每颗 +6", "首颗 +3", "中间 +5", "末颗 +10"): the face of a card says which.</summary>
        public static bool OnDice(string text) => Starts(text ?? "", "每颗", "首颗", "中间", "末颗");

        /// <summary>The picture of a value by the word before its number ("加成 +4", "再计 2 次", "染红").</summary>
        public static string Value(string text)
        {
            if (string.IsNullOrEmpty(text)) return "star";
            if (Has(text, "失效", "摧毁")) return "ban";
            if (Has(text, "再计")) return "again";
            if (Has(text, "计分") || OnDice(text)) return "face";
            if (Starts(text, "基础分")) return "base";
            if (Starts(text, "加成", "每剩")) return "add";
            if (Starts(text, "得分")) return "star";
            if (Has(text, "牌型", "散点")) return "hand";
            if (Has(text, "利息", "金币", "回收")) return "coin";
            if (Has(text, "卖价", "价格")) return "tag";
            if (Has(text, "投掷")) return "roll";
            if (Has(text, "提交栏", "栏位", "道具栏")) return "slot";
            if (Has(text, "提交")) return "submit";
            if (Has(text, "撤回")) return "undo";
            if (Has(text, "概率", "权重")) return "weight";
            if (Has(text, "目标")) return "flag";
            if (Has(text, "染", "红组", "同色", "当前")) return "drop";
            if (Has(text, "镀金")) return "gold";
            if (Has(text, "复制", "→")) return "copy";
            if (Has(text, "顺子")) return "order";
            if (Has(text, "附魔")) return "enchant";
            if (Has(text, "改造")) return "tool";
            if (Has(text, "道具")) return "bag";
            if (Has(text, "卡")) return "card";
            if (Has(text, "骰子", "临时骰")) return "dice";
            if (Has(text, "减益")) return "shield";
            if (Has(text, "点", "奇数")) return "face";
            return "star";
        }

        /// <summary>The picture of a rule in a row of its own, by what the rule is about.</summary>
        public static string Row(string text)
        {
            text = text ?? "";
            if (Starts(text, "附魔") || Has(text, "附魔")) return "enchant";
            if (Starts(text, "留池骰")) return "pool";
            if (Starts(text, "黄金面")) return "gold";
            if (Has(text, "钻石")) return "diamond";
            if (Has(text, "合成")) return "merge";
            if (Has(text, "成长", "涨的", "以后再", "加成再")) return "grow";
            if (Starts(text, "如 ", "例：", "例如") || Has(text, "就是 ×", "约 ×", "就是 +", "各约")) return "info";
            if (text.Length > 0 && text[0] >= '0' && text[0] <= '9' && Has(text, "×", "→")) return "info";
            // What counts too, what does not, how much of it at most, what stays as it is; only a refusal has the sign of a prohibition.
            bool counts = Has(text, "也算", "都算", "也能", "也有效"), not = Has(text, "不算");
            if (counts && not) return "info";
            if (counts && !Has(text, "只算", "只能", "最多")) return "check";
            if (not) return "ban";
            if (Has(text, "最高", "最多", "最低", "最少", "至少", "上限", "封顶", "只算", "只能", "只给", "只多")) return "cap";
            if (Has(text, "不变", "照常", "照样", "仍有效", "仍能", "不受", "保留", "留着", "不会")) return Starts(text, "不会生效") ? "ban" : "shield";
            if (Has(text, "不能", "不给", "没有效果", "没有加成", "不计")) return "ban";
            if (Has(text, "权重", "概率", "更容易")) return "weight";
            if (Has(text, "免费", "金币", "利息", "便宜", "打折")) return "coin";
            if (Has(text, "卖")) return "tag";
            if (Has(text, "连续", "依次", "左边", "右边", "顺序")) return "order";
            if (Has(text, "本关", "每关", "过关", "跨关", "过了", "首领", "高压")) return "flag";
            if (Has(text, "投掷", "掷")) return "roll";
            if (Has(text, "锁定")) return "lock";
            if (Has(text, "提交", "每手")) return "submit";
            if (Has(text, "道具")) return "bag";
            if (Has(text, "商店", "本店", "每店", "家店")) return "shop";
            if (Has(text, "卡牌", "这张卡", "张卡", "栏位")) return "card";
            if (Has(text, "点数", "骰面", "面")) return "face";
            if (Has(text, "骰")) return "dice";
            return "info";
        }

        /// <summary>The picture of a state line: can it be used, does it act in this hand, what does it bring.</summary>
        public static string State(string text)
        {
            text = text ?? "";
            if (Starts(text, "预计生效", "现在能用", "可以用", "免费", "已领取", "已购买", "已解除")) return "check";
            if (Starts(text, "选好骰子后", "本手会抽取")) return "random";
            if (Starts(text, "卖")) return "tag";
            if (Starts(text, "本关生效", "本关只算最高一手")) return "boss";
            if (Starts(text, "−")) return "coin"; // a toll, whether it can be paid is in the sentence
            if (Starts(text, "本手不计分，关卡结算时")) return "clock"; // a card that acts later
            return "ban";
        }
        public static bool Good(string text) => State(text) == "check";
    }

    /// <summary>
    /// The example dice of the sheets: which dice a condition means, shown instead of explained. A die is its colour and its
    /// number ("r4", "b2") with marks: * it counts or it is changed, g its face is gold, x it is sealed, l it is locked; ">"
    /// stands between before and after, "|" before the dice that stay in the pool, "_" is an empty place of the tray.
    /// </summary>
    public static class Examples119
    {
        private static readonly Dictionary<string, string> Table = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["C02"] = "b2 b5 b3", ["C03"] = "b4 b2 b5 > r4* b2 b5", ["C06"] = "r1* b2* b5* b5", ["C07"] = "r5 b2 > r5 r5*", ["C07#2"] = "r5 b2 b3 > r5 r5* r5*",
            ["C08"] = "b2 r3 _ _", ["C10"] = "r1* b4 b1*", ["C11"] = "r2* b2* b3* b3*", ["C12"] = "b1 r3 b5 > b2* r4* b6*", ["C13"] = "r1* b4 b5*",
            ["C14"] = "r1 b3 b5", ["C15"] = "r2 b4 r5 > r2 r4* r5", ["C15#2"] = "r2 b4 b5 > r2 r4* b5", ["C17"] = "r1* b3* b5", ["C18"] = "r3 b5 r2 b6",
            ["C19"] = "b1* r4 b5", ["C20"] = "b2 r4 b6*", ["C24"] = "r1* r4 r4 b2", ["C25"] = "r2* r5* r6* b3", ["C26"] = "b4 > r4*", ["C27"] = "r2* b2* b5",
            ["C28"] = "r2* b2* b5* b5*", ["C29"] = "b2 r3 b4 b5", ["C29#2"] = "b2 r3", ["C30"] = "r4* b4* b4* b2", ["C31"] = "r4* b4* b4* b4*", ["C32"] = "r5 b5 b5",
            ["C33"] = "b6* r2 b4", ["C34"] = "b4* r5* b6*", ["C35"] = "b1* r2* b3*", ["C36"] = "b2 r3 b5 > b3* r4* b6*", ["C36#2"] = "b2 r3 > b5* r6*",
            ["C37"] = "b2 r4 b5 > b1* r3* b4*", ["C37#2"] = "b4 r6 > b1* r3*", ["C38"] = "r2 r4 r5 > b2* r4 b5*", ["C38#2"] = "r2 r4 r5 > b2* b4* b5*",
            ["C39"] = "b2* r4 b6*", ["C40"] = "b2* r4* b6* b1", ["C48"] = "b2 r3 _* _*", ["C49"] = "b5* r5* b2", ["C57"] = "r3* r3* r3* b5",
            ["C64"] = "b4* r2 b5", ["C65"] = "b4 r2 b5*", ["C66"] = "r1* b2* b5", ["C67"] = "b2* r5 b6*", ["C69"] = "r4* r4* r4* b2",
            ["C70"] = "b4 r4 | b2* r5*", ["C71"] = "b4 r4 | b6* r6*", ["C72"] = "b4 r4 | b2* r5*", ["C73"] = "r4* r4* | r4* b2", ["C74"] = "b4 | b2* r5*",
            ["C80"] = "b1* r6* b2* r5*", ["C81"] = "b1 r2 b4 b6", ["C82"] = "r4* b4* b4* b2* b2*", ["C83"] = "b1 r2 b3 b4 b5", ["C84"] = "r3* b3* b5",
            ["C85"] = "r3* b3* b3* b5", ["C86"] = "r2* b2* b5* b5*", ["C87"] = "r4 b4 b4 b4* b4*", ["C88"] = "b1 r3 b4 b6", ["C89"] = "b3g* r5 b2g*", ["C91"] = "b2 r6* b1",
            ["C104"] = "r2 b5 r3", ["C105"] = "r2 r5* b3* b4", ["C106"] = "b2* r5 b2*", ["C107"] = "b3 r4* b2", ["C108"] = "b6* r2 b4", ["C109"] = "b2 r5* b3",
            ["C117"] = "b2 r4 b5 > b2g* r4 b5g*", ["C117#2"] = "b2 r4 b5 > b2g* r4g* b5g*", ["C122"] = "b2 r4 > b5* r5*", ["C123"] = "b1 r4 b6 > b2* r3* b4*",
            ["C126"] = "b4 | b2 r3 > b4* r5*", ["C126#2"] = "b4 | b2 r3 > b6* r6*", ["C127"] = "r6 b2 b3 > r6 b2 r6*", ["C127#2"] = "r6 b2 b3 > r6 r6* r6*",
            ["C142"] = "b1* r2* b3* b4* b5*", ["C143"] = "r3* b3* b5", ["C144"] = "b2 r4 b6", ["C147"] = "b4* r4 | b2* r5*", ["C149"] = "r6",
            ["C154"] = "b4l > b4*", ["C155"] = "r4* b4* b4* b4* r1 b1", ["C159"] = "b1 r2 b3 b4 b5",
            ["I01"] = "b2 r5 b3 > r2* r5 r3*", ["I10"] = "r2 b5 r3 > b2* b5 b3*", ["I11"] = "b4 > b4g*", ["I13"] = "b4l > b4*",
            ["B05"] = "b6x r4 b2", ["B13"] = "b1x r4 b5x", ["B16"] = "b4x r6x b2", ["B17"] = "r4x b2 r5x", ["B37"] = "b6x r4 b2", ["B38"] = "b2x r4 b5x b3",
            ["B40"] = "b1 r5 b3 > b6* r2* b4*",
        };
        /// <summary>The dice of a content id at a star, or null.</summary>
        public static string Of(string id, int star = 1)
            => id != null && (star == 2 && Table.TryGetValue(id + "#2", out var dice) || Table.TryGetValue(id, out dice)) ? dice : null;
        public static IEnumerable<string> Ids => Table.Keys;

        public struct Token
        {
            public char what; // d die, > arrow, | pool, _ empty place
            public bool red, counts, gold, seal, locked; public int value;
        }
        public static Token[] Read(string dice) => (dice ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(One).ToArray();
        private static Token One(string word)
        {
            if (word == ">" || word == "|") return new Token { what = word[0] };
            if (word[0] == '_') return new Token { what = '_', counts = word.IndexOf('*') > 0 };
            if (word.Length < 2 || word[0] != 'r' && word[0] != 'b' || word[1] < '1' || word[1] > '8' || word.Skip(2).Any(c => "*gxl".IndexOf(c) < 0)) throw new FormatException("Example dice: " + word);
            return new Token { what = 'd', red = word[0] == 'r', value = word[1] - '0', counts = word.IndexOf('*') > 0, gold = word.IndexOf('g') > 0, seal = word.IndexOf('x') > 0, locked = word.IndexOf('l') > 0 };
        }
    }
}
