using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Paws.Core
{
    public enum NicknameError { None, TooShort, TooLong }

    public sealed class NicknameCheck
    {
        /// <summary>清理后的名字。空名时是默认昵称。</summary>
        public string Name = ""; public int Count; public NicknameError Error; public bool UsedDefault;
        public bool Ok => Error == NicknameError.None;
        public string Message
        {
            get
            {
                if (Error == NicknameError.TooShort) return Lang.F("太短了，至少 {0} 个字。", Nickname.Min);
                if (Error == NicknameError.TooLong) return Lang.F("太长了，最多 {0} 个字，现在有 {1} 个。", Nickname.Max, Count);
                return UsedDefault ? Lang.F("没填的话，就叫你“{0}”。", Nickname.Default) : "";
            }
        }
    }

    /// <summary>昵称规则。按玩家看到的字数算，emoji 和组合字符都算一个。</summary>
    public static class Nickname
    {
        public const int Min = 2, Max = 12;
        public static string Default => Lang.T("打烊常客");
        const int MaxMarks = 4, Joiner = 0x200D;

        public static NicknameCheck Check(string raw)
        {
            string s = Clean(raw); int n = Count(s);
            if (n == 0) return new NicknameCheck { Name = Default, Count = 0, UsedDefault = true };
            return new NicknameCheck { Name = s, Count = n, Error = n < Min ? NicknameError.TooShort : n > Max ? NicknameError.TooLong : NicknameError.None };
        }

        public static int Count(string s) => Split(s).Count;

        /// <summary>去掉控制字符、看不见的字符和落单的半个字符，空格合并成一个。</summary>
        public static string Clean(string raw)
        {
            var cps = new List<int>(); int marks = 0;
            foreach (int cp in CodePoints(raw))
            {
                if (IsBlank(cp)) { if (cps.Count > 0 && cps[cps.Count - 1] != ' ') cps.Add(' '); marks = 0; continue; }
                var cat = Category(cp);
                if (cp != Joiner && (cat == UnicodeCategory.Control || cat == UnicodeCategory.Format || cat == UnicodeCategory.PrivateUse || cat == UnicodeCategory.Surrogate)) continue;
                if (IsMark(cp)) { if (cps.Count == 0 || cps[cps.Count - 1] == ' ' || ++marks > MaxMarks) continue; }
                else marks = 0;
                cps.Add(cp);
            }
            // 连接符只在两个 emoji 之间有意义，别处一律去掉
            var sb = new StringBuilder();
            for (int i = 0; i < cps.Count; i++)
            {
                if (cps[i] == Joiner)
                {
                    int p = i - 1; while (p >= 0 && (IsMark(cps[p]) || IsSkin(cps[p]))) p--;
                    if (p < 0 || !IsSymbol(cps[p]) || i + 1 >= cps.Count || !IsSymbol(cps[i + 1])) continue;
                }
                sb.Append(char.ConvertFromUtf32(cps[i]));
            }
            return sb.ToString().Trim();
        }

        /// <summary>按看到的字符拆开。</summary>
        public static List<string> Split(string s)
        {
            var list = new List<string>(); int prev = -1, flags = 0;
            foreach (int cp in CodePoints(s))
            {
                bool flag = cp >= 0x1F1E6 && cp <= 0x1F1FF;
                bool join = list.Count > 0 && (IsMark(cp) || IsSkin(cp) || cp == Joiner || prev == Joiner || (flag && flags % 2 == 1) || IsHangulTail(cp));
                flags = flag ? flags + 1 : 0;
                if (join) list[list.Count - 1] += char.ConvertFromUtf32(cp); else list.Add(char.ConvertFromUtf32(cp));
                prev = cp;
            }
            return list;
        }

        static IEnumerable<int> CodePoints(string s)
        {
            if (s == null) yield break;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { yield return char.ConvertToUtf32(s[i], s[i + 1]); i++; }
                else if (!char.IsSurrogate(s[i])) yield return s[i];
            }
        }
        static UnicodeCategory Category(int cp) => CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(cp), 0);
        static bool IsMark(int cp)
        {
            if (cp >= 0xFE00 && cp <= 0xFE0F) return true;
            var c = Category(cp); return c == UnicodeCategory.NonSpacingMark || c == UnicodeCategory.SpacingCombiningMark || c == UnicodeCategory.EnclosingMark;
        }
        static bool IsSkin(int cp) => cp >= 0x1F3FB && cp <= 0x1F3FF;
        static bool IsSymbol(int cp) => (cp >= 0x2190 && cp <= 0x2BFF) || (cp >= 0x1F000 && cp <= 0x1FAFF);
        static bool IsHangulTail(int cp) => cp >= 0x1160 && cp <= 0x11FF;
        static bool IsBlank(int cp) => cp == 0x3164 || cp == 0xFFA0 || cp == 0x2800 || Category(cp) == UnicodeCategory.SpaceSeparator;
    }
}
