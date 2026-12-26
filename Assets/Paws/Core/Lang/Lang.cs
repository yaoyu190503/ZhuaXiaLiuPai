using System;
using System.Collections.Generic;

namespace Paws.Core
{
    /// <summary>
    /// 中文、英语、德语。代码里照样写中文原句：T("进店")、F("轮到 {0}", 名字)，翻译在 Words.cs 的表里。
    /// 句子不要拆开拼：德语和英语的词序、动词会跟着人变，每种情况写成完整的一句。
    /// 同一个中文在两处要翻成不同的词时，用竖线加个说明，例如 T("关|开关")，竖线后面不显示。
    /// </summary>
    public static class Lang
    {
        public const string Chinese = "zh", English = "en", German = "de";
        /// <summary>能选的语言，和它自己的叫法。</summary>
        public static readonly (string Id, string Name)[] All = { (Chinese, "中文"), (English, "English"), (German, "Deutsch") };
        /// <summary>现在用哪一种。跟着 GameSettings.Language 走，不要在别处改。</summary>
        public static string Now { get; private set; } = Chinese;
        /// <summary>英语、德语：字母文字，靠空格换行，竖排印章要横过来写。</summary>
        public static bool Latin => Now != Chinese;

        /// <summary>表里有的全部中文原句，检查用。</summary>
        public static IEnumerable<string> Known => Words.Table.Keys;
        public static bool Has(string id) { foreach (var l in All) if (l.Id == id) return true; return false; }
        internal static void Use(string id) => Now = Has(id) ? id : Chinese;

        // 小游戏自带的句子。公共的表里已经有的以公共的为准
        static readonly Dictionary<string, (string En, string De)> more = new Dictionary<string, (string, string)>();
        public static void Add(IEnumerable<(string Zh, string En, string De)> words) { foreach (var x in words) if (!string.IsNullOrEmpty(x.Zh) && !Words.Table.ContainsKey(x.Zh)) more[x.Zh] = (x.En, x.De); }
        static bool Find(string zh, out (string En, string De) w) => Words.Table.TryGetValue(zh, out w) || more.TryGetValue(zh, out w);

        public static string T(string zh)
        {
            if (string.IsNullOrEmpty(zh)) return zh; if (Latin && Find(zh, out var w)) return Now == German ? w.De : w.En;
            int cut = zh.IndexOf('|'); return cut < 0 ? zh : zh.Substring(0, cut);
        }
        /// <summary>带空位的句子，{0}、{1} 依次填。</summary>
        public static string F(string zh, params object[] with) => string.Format(T(zh), with);

        /// <summary>
        /// 联机时别人发来的一句：只发中文原句和要填的名字，各自的电脑翻成自己的语言。
        /// 表里没有的、空位对不上的都不认，返回 null。
        /// </summary>
        public static string Heard(string zh, string[] with)
        {
            if (zh == null || !Find(zh, out _)) return null; try { return F(zh, with); } catch (FormatException) { return null; }
        }
    }
}
