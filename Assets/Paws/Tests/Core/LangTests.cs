using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Tests.Core
{
    /// <summary>三种语言：一句都不能漏翻、空位对得上、字体里有这些字母，牌面上的红标签也换得过来。</summary>
    public class LangTests
    {
        [TearDown] public void Down() => GameSettings.Apply(new GameSettings());
        static void Speak(string id) => GameSettings.Apply(new GameSettings { Language = id });
        internal static bool Han(string s) => s.Any(c => c >= 0x4E00 && c <= 0x9FFF || c >= 0x3001 && c <= 0x303F || c >= 0xFF01 && c <= 0xFF60);

        /// <summary>源码里的每个字符串，注释不算：在哪个文件第几行、前面紧挨着什么、内容。</summary>
        internal static IEnumerable<(string At, string Before, string Line, string Text)> Literals(string path)
        {
            string s = File.ReadAllText(path).Replace("\r\n", "\n"); int i = 0;
            while (i < s.Length)
            {
                if (string.CompareOrdinal(s, i, "//", 0, 2) == 0) { i = s.IndexOf('\n', i); if (i < 0) yield break; continue; }
                if (string.CompareOrdinal(s, i, "/*", 0, 2) == 0) { i = s.IndexOf("*/", i) + 2; continue; }
                if (s[i] == '\'') { int e = i + 1; while (s[e] != '\'') e += s[e] == '\\' ? 2 : 1; i = e + 1; continue; }
                if (s[i] != '"') { i++; continue; }
                bool raw = i > 0 && s[i - 1] == '@'; int j = i + 1; while (s[j] != '"') j += s[j] == '\\' && !raw ? 2 : 1;
                string head = s.Substring(0, i); yield return (Path.GetFileName(path) + ":" + (head.Count(c => c == '\n') + 1), head.Substring(Mathf.Max(0, i - 16)), head.Substring(head.LastIndexOf('\n') + 1), raw ? s.Substring(i + 1, j - i - 1) : Regex.Unescape(s.Substring(i + 1, j - i - 1))); i = j + 1;
            }
        }
        /// <summary>给玩家看的代码。自查、开发面板、编辑器里的不算。</summary>
        static IEnumerable<string> Files() => new[] { "Core", "Shared", "World", "Characters", "Hands", "Flow", "Party", "App" }.SelectMany(d => Directory.GetFiles(Path.Combine(Application.dataPath, "Paws", d), "*.cs", SearchOption.AllDirectories)).Where(p => !Regex.IsMatch(p.Replace('\\', '/'), "/Editor/|/Core/Lang/|SelfTest|SelfCheck|SmokeRunner|DevPanel"));
        internal static bool Marked(string before) => Regex.IsMatch(before, @"(Lang\.[TF]\(|/\*zh\*/)$");
        static HashSet<string> Used()
        {
            var all = new HashSet<string>(Files().SelectMany(Literals).Where(l => Marked(l.Before)).Select(l => l.Text)); foreach (var a in AnimalCatalog.All) { all.Add(a.ZhName); all.Add(a.Marks); }
            Speak(Lang.Chinese); foreach (var list in LookLists()) foreach (var x in list) all.Add(x.Name); return all;
        }
        static IEnumerable<IReadOnlyList<LookItem>> LookLists() => typeof(LookCatalog).GetFields().Where(f => f.FieldType == typeof(IReadOnlyList<LookItem>)).Select(f => (IReadOnlyList<LookItem>)f.GetValue(null));

        [Test] public void EverySentence_IsTranslated_NothingLeftOver()
        {
            var used = Used(); var known = new HashSet<string>(Lang.Known); Assert.Greater(used.Count, 600);
            CollectionAssert.IsEmpty(used.Except(known), "Words.cs 里没有这几句"); CollectionAssert.IsEmpty(known.Except(used), "这几句已经没人用了，从 Words.cs 里删掉");
        }
        [Test] public void EveryTranslation_IsWellFormed()
        {
            foreach (string id in new[] { Lang.English, Lang.German }) foreach (string zh in Lang.Known)
            {
                Speak(id); Good(zh, Lang.T(zh));
            }
        }
        /// <summary>这一句外文写得对不对：空位一样多、没有中文、没有这个字体里不好看的弯引号和省略号，每个字母字体里都有。小游戏自带的句子也用它查。</summary>
        internal static void Good(string zh, string s)
        {
            string Holes(string x) => string.Join(",", Regex.Matches(x, @"\{\d+\}").Cast<Match>().Select(m => m.Value).OrderBy(y => y)); Assert.IsNotEmpty(s, zh); Assert.AreEqual(Holes(zh), Holes(s), zh); Assert.IsFalse(Han(s), s); Assert.IsFalse(Regex.IsMatch(s, "[„“”‘’…–—]"), "这个字体里弯引号和省略号太宽：" + s); Assert.IsFalse(s != s.Trim() && zh == zh.Trim() && !zh.StartsWith("，") && !zh.StartsWith("（"), "多了空格：" + s);
            foreach (char c in s) if (c > ' ') foreach (var f in new[] { PawsFont.Regular, PawsFont.Bold }) Assert.IsTrue(f.HasCharacter(c), f.name + " 里没有 " + c);
        }
        /// <summary>新写的句子忘了套 Lang.T，这里会指出是哪个文件哪一行。</summary>
        [Test] public void NoBareChinese_InPlayerFacingCode()
        {
            var bare = Files().SelectMany(Literals).Where(l => Han(l.Text) && !Marked(l.Before) && !l.Before.EndsWith("/*raw*/") && !l.Text.StartsWith("Btn_") && !Regex.IsMatch(l.Line, @"Debug\.Log|Exception\(|Log\(|Tell\(|string\[\] Friends") && !Regex.IsMatch(l.At, "PartyGames|AnimalCatalog|LookContracts|RoomDoor")).Select(l => l.At + " " + l.Text).ToList(); CollectionAssert.IsEmpty(bare);
        }
        [Test] public void Chinese_ShowsTheOriginal_NoteAfterBarIsHidden() { Assert.AreEqual("打烊", Lang.T("打烊|窗上的牌子")); Assert.AreEqual("响铃3", new CardFace(CardKind.Bell, 3).DisplayName); Speak("en"); Assert.AreEqual("Bell 3", new CardFace(CardKind.Bell, 3).DisplayName); Speak("de"); Assert.AreEqual("Klingel 3", new CardFace(CardKind.Bell, 3).DisplayName); Speak("??"); Assert.AreEqual(Lang.Chinese, Lang.Now, "不认识的语言当中文"); }

        /// <summary>联机时收到的是中文原句，各自翻成自己的语言；不认识的、空位不够的都不显示。</summary>
        [Test] public void Heard_TranslatesKnownSentencesOnly()
        {
            Speak("en"); Assert.AreEqual("Kiki came in", Lang.Heard("{0} 进来了", new[] { "Kiki" })); Speak("de"); Assert.AreEqual("Kiki ist da", Lang.Heard("{0} 进来了", new[] { "Kiki" })); Speak("zh"); Assert.AreEqual("Kiki 进来了", Lang.Heard("{0} 进来了", new[] { "Kiki" }));
            foreach (string id in new[] { "zh", "en" }) { Speak(id); Assert.IsNull(Lang.Heard("随便写的一句", new string[0])); Assert.IsNull(Lang.Heard("{0} 进来了", new string[0])); Assert.IsNull(Lang.Heard(null, null)); }
        }

        /// <summary>每张牌在英语、德语里都换上了自己的红标签：和中文版不同，彼此也不同；其余的地方不变。</summary>
        [Test] public void CardFaces_WearTheRightWord()
        {
            var names = CardCatalog.AllFaces().Select(f => f.ArtName).Concat(new[] { CardCatalog.SheriffArtName, CardCatalog.CitizenArtName }).ToList(); Assert.AreEqual(52, names.Distinct().Count());
            foreach (string n in names) foreach (string id in new[] { "en", "de" }) { var plain = Resources.Load<Texture2D>("Paws/Cards/" + n); var tag = Resources.Load<Texture2D>("Paws/Cards/" + id + "/" + n); Assert.IsNotNull(tag, id + " " + n); Assert.AreEqual(plain.format, tag.format, n); Assert.AreEqual(CardArt.TagWide, tag.width, n); Assert.AreEqual(CardArt.TagTall, tag.height, n); Assert.AreEqual(2048, plain.height); Assert.AreEqual(1024, plain.width); }
            foreach (var f in new[] { new CardFace(CardKind.Bell, 4), new CardFace(CardKind.Normal, 3) })
            {
                var pic = new Dictionary<string, Color32[]>(); foreach (string id in new[] { "zh", "en", "de" }) { Speak(id); var t = CardArt.Front(f); Assert.AreEqual(id == "zh", t == Resources.Load<Texture2D>("Paws/Cards/" + f.ArtName), id + " 要用自己的图"); Assert.AreSame(t, CardArt.Front(f), "同一张只做一次"); pic[id] = Read(t); }
                int Off(string a, string b, bool tag) { int n = 0; for (int y = 0; y < 512; y++) for (int x = 0; x < 256; x++) { bool label = x >= 16 && x < 56 && y >= 20 && y < 108; if (label != tag) continue; var p = pic[a][y * 256 + x]; var q = pic[b][y * 256 + x]; if (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) > 90) n++; } return n; }
                Assert.Greater(Off("zh", "en", true), 200, "英语标签"); Assert.Greater(Off("zh", "de", true), 200, "德语标签"); if (f.Kind == CardKind.Bell) Assert.Greater(Off("en", "de", true), 150); Assert.Less(Off("zh", "en", false), 60, "标签以外的画不该变"); Assert.Less(Off("zh", "de", false), 60);
            }
        }
        static Color32[] Read(Texture2D t) { var rt = RenderTexture.GetTemporary(256, 512, 0, RenderTextureFormat.ARGB32); Graphics.Blit(t, rt); var was = RenderTexture.active; RenderTexture.active = rt; var o = new Texture2D(256, 512, TextureFormat.RGBA32, false); o.ReadPixels(new Rect(0, 0, 256, 512), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); var p = o.GetPixels32(); Object.DestroyImmediate(o); return p; }
    }
}
