using System.Text;

namespace Paws.Core
{
    /// <summary>房间码：6 位大写字母和数字，不用容易看错的 I、O、0、1。</summary>
    public static class RoomCode
    {
        public const int Length = 6;
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        /// <summary>转大写，全角转半角，去掉空格和横线。粘贴“paws-22”也认。</summary>
        public static string Normalize(string raw)
        {
            var sb = new StringBuilder();
            foreach (char c0 in raw ?? "")
            {
                char c = c0 >= '！' && c0 <= '～' ? (char)(c0 - 0xFEE0) : c0;
                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '-' || c == '—' || c == '\u200B') continue;
                sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        public static RoomError Check(string normalized)
        {
            if (string.IsNullOrEmpty(normalized)) return RoomError.CodeEmpty;
            foreach (char c in normalized) if (Alphabet.IndexOf(c) < 0) return RoomError.CodeBadFormat;
            return normalized.Length < Length ? RoomError.CodeTooShort : normalized.Length > Length ? RoomError.CodeTooLong : RoomError.None;
        }

        public static string New(System.Random r)
        {
            var sb = new StringBuilder(); for (int i = 0; i < Length; i++) sb.Append(Alphabet[r.Next(Alphabet.Length)]); return sb.ToString();
        }

        public static string Pretty(string code) => code != null && code.Length == Length ? code.Substring(0, 3) + " " + code.Substring(3) : code;
    }
}
