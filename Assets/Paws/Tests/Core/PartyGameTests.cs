using System;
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
    /// <summary>
    /// 每个接进来的小游戏都自动过一遍：筹码对得上、谁走了都打得完、没人按也打得完、怪数不崩、读写一致、三种语言齐全。
    /// 写小游戏的人不用改这里，也不用再写一遍；自己的测试只查自己的规矩。
    /// 有一样它查不出来：别人扣着的牌有没有发出去。那个要在自己的测试里查，照 SampleTests 写。
    /// </summary>
    public class PartyGameTests
    {
        const float Step = .1f, Longest = 3600; const int Rounds = 24;
        readonly List<string> logs = new List<string>();
        [SetUp] public void Up() { logs.Clear(); PartyHost.Log = logs.Add; }
        [TearDown] public void Down() { PartyHost.Log = _ => { }; GameSettings.Apply(new GameSettings()); }
        static IEnumerable<string> Ids() => PartyGames.Every.Select(g => g.Id).DefaultIfEmpty("");
        static PartyRules Of(string id) => PartyGames.Every.First(g => g.Id == id);
        /// <summary>n 个人，编号故意不连着；purse 决定每人带多少。</summary>
        static List<SeatPlayer> People(int n, Func<int, int> purse = null) => Enumerable.Range(0, n).Select(i => new SeatPlayer { Seat = i, Peer = i * 7, Name = "P" + i, Chips = purse?.Invoke(i) ?? Chips.Start, Debt = i % 3 == 2 ? 2000 : 0 }).ToList();
        static PartyHost Host(PartyRules g, List<SeatPlayer> real, int seed, bool minds = true) { var r = new System.Random(seed); return new PartyHost(g, real, id => real.FirstOrDefault(p => p.Peer == id), r.Next, _ => minds); }
        static byte[] Seen(PartyHost h, int viewer) { var w = new WireWriter(); h.Write(w, viewer); return w.ToArray(); }
        /// <summary>一直跑到结束。each 每一步叫一次。返回跑了多少秒。</summary>
        float Run(PartyHost h, Action<float> each = null) { float t = 0; while (h.Stage != PartyStage.Done && t < Longest) { h.Tick(Step); t += Step; each?.Invoke(t); } return t; }
        void Clean(string when) { CollectionAssert.IsEmpty(logs, when); }

        [Test] public void Games_AllLoad() { Assert.Greater(PartyGames.Every.Count, 0); CollectionAssert.IsEmpty(PartyGames.Problems); }

        /// <summary>电脑自己打：每种人数打很多局，都能正常打完，筹码一个不多一个不少，欠账没人动，桌面发得出去也读得回来。</summary>
        [Test] public void ComputersPlay_ChipsAddUp([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); for (int k = 0; k < Rounds; k++)
            {
                int n = g.Min + k % (g.Max - g.Min + 1); var r = new System.Random(k * 31 + 5); var real = People(n, i => k % 3 == 0 ? Chips.Start : new[] { 0, 1, 30, 100, 450, 2000, 10000, 90000 }[r.Next(8)]); int all = real.Sum(p => p.Chips); var debts = real.Select(p => p.Debt).ToArray(); var h = Host(g, real, k); int was = -1; string at = id + " 第 " + k + " 局，" + n + " 个人";
                float t = Run(h, _ =>
                {
                    if (h.Changes == was) return; was = h.Changes; Assert.IsTrue(real.All(p => p.Chips >= 0), at); var s = h.See(real[k % n].Peer); Assert.IsNull(s.Unread, at); Assert.AreEqual(n, s.Purses.Count); if (!g.WithHouse) Assert.AreEqual(all, real.Sum(p => p.Chips) + (h.Stage == PartyStage.Done && !h.Broken ? 0 : real.Sum(p => h.Game.Table.OnTable(p.Peer))), at);
                    foreach (var p in real) { var b = Seen(h, p.Peer); Assert.LessOrEqual(b.Length, PartyHost.Largest); if (h.Stage == PartyStage.Done) continue; var w = new WireWriter(); h.Game.Table.Write(w, p.Peer); var one = w.ToArray(); var back = g.Read(new WireReader(one)); w.Clear(); back.Write(w, p.Peer); Assert.IsTrue(w.Same(one), at + "：读回来再写一遍，应该和原来一模一样"); Assert.AreEqual(h.Game.Table.OnTable(p.Peer), back.OnTable(p.Peer), at); }
                });
                Assert.Less(t, Longest, at + " 打不完"); Assert.IsFalse(h.Broken, at); Clean(at); CollectionAssert.AreEqual(debts, real.Select(p => p.Debt), at); if (!g.UsesChips) Assert.IsTrue(h.See(0).Purses.All(p => p.Net == 0 && p.OnTable == 0), at + "：说好了不用筹码");
            }
        }
        /// <summary>大家都不在：没人按任何键，靠倒计时也要打得完。</summary>
        [Test] public void NobodyTouchesAnything_StillEnds([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); foreach (int n in new[] { g.Min, g.Max }) { var real = People(n); var h = Host(g, real, n, false); foreach (var p in real) h.Arrive(p.Peer); Assert.AreEqual(PartyStage.Play, h.Stage); Assert.Less(Run(h), Longest, id + " 没人按就打不完"); Assert.IsFalse(h.Broken); Clean(id); if (!g.WithHouse) Assert.AreEqual(n * Chips.Start, real.Sum(p => p.Chips)); }
        }
        /// <summary>什么时候走人都行：走到只剩一个，剩下的照样打完，筹码还是对得上。</summary>
        [Test] public void PeopleLeaveAnyTime_OthersFinish([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); for (int k = 0; k < Rounds; k++)
            {
                int n = g.Min + k % (g.Max - g.Min + 1); var r = new System.Random(k * 17 + 3); var real = People(n); int all = real.Sum(p => p.Chips), left = 0; var h = Host(g, real, k + 100); int stay = r.Next(n); var when = real.Where(p => p.Seat != stay).ToDictionary(p => p.Peer, p => (float)(r.NextDouble() * r.NextDouble() * 90)); string at = id + " 第 " + k + " 局，" + n + " 个人";
                float t = Run(h, now => { foreach (var p in real.Where(p => when.TryGetValue(p.Peer, out float x) && now >= x).ToList()) { h.Leave(p.Peer); left += p.Chips; real.Remove(p); when.Remove(p.Peer); Assert.IsFalse(h.Do(p.Peer, 1, 0), at); } });
                Assert.Less(t, Longest, at + " 有人走了就打不完"); Assert.IsFalse(h.Broken, at); Clean(at); if (g.WithHouse) continue; int kept = h.See(real[0].Peer).Purses.Sum(p => p.Chips + p.OnTable); Assert.AreEqual(all, kept, at);
            }
        }
        /// <summary>打到一半房主收桌：押的退回去，桌上清空。</summary>
        [Test] public void ClosedHalfway_BetsComeBack([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); for (int k = 0; k < Rounds; k++) { int n = g.Min + k % (g.Max - g.Min + 1); var real = People(n); var h = Host(g, real, k + 7); float stop = 1 + k * 2.7f; Run(h, t => { if (t >= stop && h.Stage == PartyStage.Play) h.Close(); }); Assert.IsFalse(h.Broken, id); Clean(id); var s = h.See(0); Assert.AreEqual(PartyStage.Done, s.Stage); Assert.IsTrue(s.Purses.All(p => p.OnTable == 0), id); if (!g.WithHouse) Assert.AreEqual(n * Chips.Start, real.Sum(p => p.Chips), id); for (int i = 0; i < 20; i++) h.Tick(1); Assert.IsTrue(h.Finished); }
        }
        /// <summary>别人的电脑可能发来任何数：不合规矩的要拒绝，而且什么都没变；没坐在桌上的人什么都做不了；怎么乱按都不崩。</summary>
        [Test] public void StrangeRequests_ChangeNothing([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); var odd = new[] { int.MinValue, -1000, -1, 0, 1, 2, 3, 5, 10, 51, 52, 100, 255, 500, 10000, int.MaxValue }; for (int k = 0; k < 8; k++)
            {
                int n = g.Min + k % (g.Max - g.Min + 1); var r = new System.Random(k); var real = People(n); var h = Host(g, real, k + 50); string All() => string.Join("/", real.Select(p => p.Chips + ":" + BitConverter.ToString(Seen(h, p.Peer)))) + h.Game.Changes; Run(h, t =>
                {
                    if (h.Stage != PartyStage.Play) return; for (int i = 0; i < 3; i++) { int who = r.Next(12) == 0 ? 999 : real[r.Next(n)].Peer, act = r.Next(3) == 0 ? odd[r.Next(odd.Length)] : r.Next(-1, 12), x = odd[r.Next(odd.Length)]; string was = All(); bool ok = h.Do(who, act, x); if (h.Broken) Assert.Fail(id + " 出错了：" + string.Join("\n", logs)); if (who == 999) Assert.IsFalse(ok, id + "：不在桌上的人"); if (!ok) Assert.AreEqual(was, All(), id + "：说不行，桌面却变了。act " + act + " n " + x); if (h.Stage != PartyStage.Play) return; }
                }); Assert.IsFalse(h.Broken, id + string.Join("\n", logs)); Clean(id); if (!g.WithHouse) Assert.AreEqual(n * Chips.Start, real.Sum(p => p.Chips), id);
            }
        }
        /// <summary>收到的数据少了一截或者乱了：只能抛 WireException，不能是别的错，也不能死循环。</summary>
        [Test] public void BrokenData_IsRefused([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); var real = People(g.Max); var h = Host(g, real, 3); var r = new System.Random(9); int was = -1; Run(h, _ =>
            {
                if (h.Changes == was || h.Stage == PartyStage.Done) return; was = h.Changes; var w = new WireWriter(); h.Game.Table.Write(w, 0); var all = w.ToArray(); for (int cut = 0; cut < all.Length; cut += 1 + all.Length / 40) Assert.Throws<WireException>(() => g.Read(new WireReader(all, 0, cut)), id + "：少了一截也没发现");
                for (int i = 0; i < 20; i++) { var bad = (byte[])all.Clone(); for (int j = 0; j < 3; j++) bad[r.Next(bad.Length)] = (byte)r.Next(256); try { g.Read(new WireReader(bad)); } catch (WireException) { } }
            });
        }

        // ================= 名字、介绍和三种语言 =================
        [Test] public void Words_AreCompleteAndWellFormed([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); var words = g.Words.ToDictionary(w => w.Zh); var common = new HashSet<string>(Lang.Known); CollectionAssert.IsEmpty(words.Keys.Where(common.Contains), id + "：公共的表里已经有这几句，自己的删掉就行");
            foreach (string s in new[] { g.Name, g.Hint }) Assert.IsTrue(words.ContainsKey(s) || common.Contains(s), id + "：没有翻译 " + s); GameSettings.Apply(new GameSettings()); Assert.That(g.Guide.Count, Is.InRange(3, 5), id + "：介绍写三到五句"); foreach (string s in g.Guide) Assert.LessOrEqual(s.Length, 34, s); Assert.LessOrEqual(g.Name.Length, 7, "名字太长"); Assert.LessOrEqual(g.Hint.Length, 12, "一句话介绍太长");
            foreach (var w in g.Words) foreach (string s in new[] { w.En, w.De }) LangTests.Good(w.Zh, s); foreach (string l in new[] { Lang.English, Lang.German }) { GameSettings.Apply(new GameSettings { Language = l }); foreach (string s in g.Guide.Concat(new[] { Lang.T(g.Name), Lang.T(g.Hint) })) Assert.IsFalse(LangTests.Han(s), s); foreach (string s in g.Guide) Assert.LessOrEqual(s.Length, 72, s); Assert.LessOrEqual(Lang.T(g.Name).Length, 22); Assert.LessOrEqual(Lang.T(g.Hint).Length, 34); }
        }
        /// <summary>代码里给玩家看的每一句都套了 Lang.T、Lang.F 或者标了 /*zh*/，翻译表里都有，也没有用不到的。</summary>
        [Test] public void Code_HasNoBareChinese([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); string dir = FolderOf(g); var files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).Where(p => !Regex.IsMatch(p.Replace('\\', '/'), "/Editor/|/Tests/")).ToList(); var used = new HashSet<string>(); var bare = new List<string>(); var own = new HashSet<string>(g.Words.Select(w => w.Zh)); var common = new HashSet<string>(Lang.Known);
            foreach (var l in files.SelectMany(LangTests.Literals)) if (LangTests.Marked(l.Before)) used.Add(l.Text); else if (LangTests.Han(l.Text) && !own.Contains(l.Text) && !l.Before.EndsWith("/*raw*/") && !Regex.IsMatch(l.Line, @"Debug\.Log|Exception\(")) bare.Add(l.At + " " + l.Text);
            CollectionAssert.IsEmpty(bare, id + "：这几处没有套 Lang"); CollectionAssert.IsEmpty(used.Where(s => !own.Contains(s) && !common.Contains(s)), id + "：Words 里没有这几句"); CollectionAssert.IsEmpty(own.Where(s => !used.Contains(s)), id + "：Words 里这几句没人用");
        }
        /// <summary>规则那一半不碰 Unity，也不自己找随机数和时间；画面那一半不去改筹码。</summary>
        [Test] public void Code_StaysInItsLane([ValueSource(nameof(Ids))] string id)
        {
            var g = Of(id); string dir = FolderOf(g), rules = g.GetType().Assembly.GetName().Name; Assert.AreEqual("Paws.Games.", rules.Substring(0, 11)); CollectionAssert.IsEmpty(g.GetType().Assembly.GetReferencedAssemblies().Select(a => a.Name).Where(n => n.StartsWith("Unity") || n.StartsWith("Paws.") && n != "Paws.Core"), id + "：规则只能用 Paws.Core");
            foreach (string f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).Where(p => !Regex.IsMatch(p.Replace('\\', '/'), "/Editor/|/Tests/"))) { string s = Regex.Replace(File.ReadAllText(f), @"//[^\n]*", ""); Assert.IsFalse(Regex.IsMatch(s, @"DateTime\.|Thread\b|System\.Net|System\.IO|File\.|Process\."), f + "：小游戏里用不到这些"); if (Path.GetDirectoryName(Asmdef(dir, rules)) == Path.GetDirectoryName(f)) Assert.IsFalse(Regex.IsMatch(s, @"\bRandom\b"), f + "：随机数用 below"); }
        }
        static string Asmdef(string dir, string name) => Directory.GetFiles(dir, name + ".asmdef", SearchOption.AllDirectories).Single();
        static string FolderOf(PartyRules g) { string games = Path.Combine(Application.dataPath, "Paws", "Games"), n = g.GetType().Assembly.GetName().Name; var d = Directory.GetDirectories(games).Where(x => Directory.GetFiles(x, n + ".asmdef", SearchOption.AllDirectories).Length > 0).ToList(); Assert.AreEqual(1, d.Count, "找不到 " + n); return d[0]; }
    }
}
