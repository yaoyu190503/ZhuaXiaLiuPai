using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Core
{
    /// <summary>插口自己：等人、记账、出错作废、离开、名次；外加单机房间里的进出。小游戏用一个故意会使坏的假货。</summary>
    public class PartyHostTests
    {
        sealed class Board : IPartyTable
        {
            public readonly Dictionary<int, int> On = new Dictionary<int, int>(); public int Acts; public bool BadWrite, BadRead, Huge; public float Left { get; set; }
            public int OnTable(int peer) => On.TryGetValue(peer, out int n) ? n : 0;
            public void Write(WireWriter w, int viewer) { if (BadWrite) throw new InvalidOperationException("写坏了"); w.Bool(BadRead).Byte(Acts).Byte(On.Count); foreach (var x in On) w.Short(x.Key).Int(x.Value); if (Huge) w.Bytes(new byte[PartyHost.Largest], 0, PartyHost.Largest); }
            public static Board Read(WireReader r) { if (r.Bool()) throw new IndexOutOfRangeException("读坏了"); var b = new Board { Acts = r.Byte() }; for (int n = r.Byte(); n > 0; n--) { int p = r.Short(); b.On[p] = r.Int(); } return b; }
        }
        /// <summary>act 1 押 n；2 把桌上的都给他；3 凭空多 500；4 抛异常；5 改欠账；6 写不出来；7 读不回来；8 桌面太大；9 结束。</summary>
        sealed class Naughty : IPartyGame
        {
            public readonly Board B = new Board(); public IReadOnlyList<SeatPlayer> People; public IPartyTable Table => B; public int Changes { get; private set; } public bool Over { get; private set; } public event Action<string, string> Said; public readonly List<int> Left = new List<int>(); public float Time;
            SeatPlayer P(int peer) => People.First(p => p.Peer == peer);
            public bool Do(int peer, int act, int n = 0)
            {
                Changes++; B.Acts++; switch (act)
                {
                    case 1: P(peer).Chips -= n; B.On[peer] = B.OnTable(peer) + n; return true; case 2: P(peer).Chips += B.On.Values.Sum(); B.On.Clear(); Said?.Invoke("{0} 走了", P(peer).Name); return true; case 3: P(peer).Chips += 500; return true;
                    case 4: P(peer).Chips -= 5000; throw new Exception("坏了"); case 5: P(peer).Debt = 0; return true; case 6: B.BadWrite = true; return true; case 7: B.BadRead = true; return true; case 8: B.Huge = true; return true; case 9: Over = true; return true;
                }
                Changes--; B.Acts--; return false;
            }
            public void Leave(int peer) { Left.Add(peer); Changes++; } public void Close() { foreach (var x in B.On) P(x.Key).Chips += x.Value; B.On.Clear(); Over = true; Changes++; } public void Tick(float dt) => Time += dt;
        }
        sealed class Rules : PartyRules
        {
            public Naughty Last; public bool NoStart, Chipless;
            public override string Id => "naughty"; public override string Name => "使坏"; public override string Hint => ""; public override int Min => 1; public override int Max => 6; public override bool UsesChips => !Chipless; public override IReadOnlyList<string> Guide => new string[0]; public override IEnumerable<(string Zh, string En, string De)> Words => new (string, string, string)[0];
            public override IPartyGame NewGame(IReadOnlyList<SeatPlayer> people, Func<int, int> below) => NoStart ? throw new Exception("开不了") : Last = new Naughty { People = people }; public override IPartyTable Read(WireReader r) => Board.Read(r); public override (int Act, int N)? Think(IPartyTable table, int me) => ((Board)table).Acts < 3 ? (1, 10) : ((int, int)?)null;
        }
        readonly List<string> logs = new List<string>(); Rules rules; List<SeatPlayer> real;
        [SetUp] public void Up() { logs.Clear(); PartyHost.Log = logs.Add; rules = new Rules(); real = new List<SeatPlayer> { new SeatPlayer { Seat = 0, Peer = 0, Name = "甲", Debt = 2000 }, new SeatPlayer { Seat = 1, Peer = 4, Name = "乙" } }; }
        [TearDown] public void Down() { PartyHost.Log = _ => { }; PartyGames.Samples = false; }
        PartyHost Host(bool bot = false) { var l = real.ToList(); if (bot) l.Add(new SeatPlayer { Seat = 2, Peer = PartyHost.BotPeer, Name = "电脑", Bot = true, Chips = 3 }); return new PartyHost(rules, l, id => real.FirstOrDefault(p => p.Peer == id)); }
        PartyHost Playing(bool bot = false) { var h = Host(bot); h.Arrive(0); h.Arrive(4); Assert.AreEqual(PartyStage.Play, h.Stage); return h; }

        [Test] public void WaitsForEveryone_ButNotForever()
        {
            var h = Host(); h.Arrive(0); h.Arrive(0); h.Tick(1); Assert.AreEqual(PartyStage.Wait, h.Stage); Assert.IsFalse(h.Do(0, 1, 10)); Assert.AreEqual(0, rules.Last.Time); h.Arrive(4); Assert.AreEqual(PartyStage.Play, h.Stage); h.Tick(.5f); Assert.AreEqual(.5f, rules.Last.Time); h = Host(); h.Tick(PartyHost.WaitMost + .1f); Assert.AreEqual(PartyStage.Play, h.Stage); h = Host(); h.Arrive(0); h.Leave(4); Assert.AreEqual(PartyStage.Play, h.Stage, "等的那位走了就不等了");
        }
        [Test] public void ChipsMoveToTheRealPeople_NetIsCounted()
        {
            var h = Playing(); int was = h.Changes; string said = null; h.Said += (zh, n) => said = n; Assert.IsTrue(h.Do(4, 1, 300)); Assert.Greater(h.Changes, was); Assert.AreEqual(9700, real[1].Chips); var s = h.See(0); Assert.AreEqual((9700, 300, 0), (s.Purses[1].Chips, s.Purses[1].OnTable, s.Purses[1].Net)); Assert.AreEqual(300, s.OnTable(4)); Assert.IsFalse(h.Do(0, 77, 0)); h.Do(0, 1, 200); h.Do(0, 2, 0); Assert.AreEqual((10300, 9700), (real[0].Chips, real[1].Chips)); Assert.AreEqual("甲", said);
            h.Do(0, 9, 0); h.Tick(.1f); s = h.See(4); Assert.AreEqual(PartyStage.Done, s.Stage); CollectionAssert.AreEqual(new[] { 300, -300 }, s.Purses.Select(p => p.Net)); Assert.IsFalse(h.Finished); h.Tick(PartyHost.DoneShow); Assert.IsTrue(h.Finished); CollectionAssert.IsEmpty(logs);
        }
        /// <summary>电脑补位的筹码由酒店出：每局都是一万，只看得到自己那份，隔一会儿才动。</summary>
        [Test] public void Computers_ThinkForThemselves() { var h = Playing(true); Assert.AreEqual(Chips.Start, h.See(0).Purses[2].Chips); h.Tick(.3f); Assert.AreEqual(0, rules.Last.B.Acts, "想一会儿"); for (int i = 0; i < 100; i++) h.Tick(.1f); Assert.AreEqual(3, rules.Last.B.Acts); Assert.AreEqual(30, h.See(0).OnTable(PartyHost.BotPeer)); Assert.AreEqual(2, real.Count); }

        /// <summary>小游戏抛异常：这一局作废，筹码退回最后对得上的数，过几秒回大堂。</summary>
        [Test] public void GameThrows_RoundIsVoid()
        {
            var h = Playing(); h.Do(4, 1, 300); Assert.IsFalse(h.Do(0, 4, 0)); Assert.IsTrue(h.Broken); Assert.AreEqual((10000, 10000), (real[0].Chips, real[1].Chips)); var s = h.See(4); Assert.IsTrue(s.Broken && s.Table == null && s.Stage == PartyStage.Done); Assert.AreEqual(1, logs.Count); Assert.IsFalse(h.Do(0, 1, 10)); h.Leave(4); h.Close(); h.Tick(.01f); Assert.IsTrue(h.Finished);
            foreach (int act in new[] { 6, 7, 8 }) { h = Playing(); h.Do(0, 1, 50); h.Do(0, act, 0); s = h.See(0); Assert.IsTrue(s.Broken, "act " + act); Assert.AreEqual(10000, real[0].Chips); } rules.NoStart = true; h = Host(); Assert.IsTrue(h.Broken); Assert.IsTrue(h.See(0).Broken); h.Arrive(0); h.Tick(PartyHost.BrokenShow + .1f); Assert.IsTrue(h.Finished);
        }
        /// <summary>账不对：凭空多出筹码、变成负数、打完桌上还有剩的，这一局都作废，错的数一次也不会记到真人头上。欠账改不动。</summary>
        [Test] public void BadBooks_VoidTheRound()
        {
            foreach (var (peer, act, n, why) in new[] { (0, 3, 0, "对不上"), (4, 1, 20000, "负数"), (0, 9, 0, "桌上还剩") })
            {
                Up(); var h = Playing(); h.Do(0, 1, 100); Assert.AreEqual(9900, real[0].Chips); h.Do(peer, act, n); h.Tick(.1f); Assert.IsTrue(h.Broken, why); Assert.AreEqual((10000, 10000), (real[0].Chips, real[1].Chips), why); Assert.AreEqual(1, logs.Count); StringAssert.Contains(why, logs[0]); Assert.IsTrue(h.See(4).Purses.All(p => p.Net == 0 && p.OnTable == 0));
            }
            Up(); var x = Playing(); x.Do(0, 5, 0); x.Do(0, 5, 0); Assert.AreEqual(2000, real[0].Debt); Assert.AreEqual(1, logs.Count, "同样的只说一次"); Assert.IsFalse(x.Broken);
        }
        [Test] public void Leaving_AndClosing()
        {
            var h = Playing(); h.Do(4, 1, 400); h.Leave(4); real.RemoveAt(1); h.Leave(4); h.Leave(99); CollectionAssert.AreEqual(new[] { 4 }, rules.Last.Left); Assert.IsFalse(h.Do(4, 1, 10)); Assert.IsTrue(h.See(0).Purses[1].Gone); h.Do(0, 2, 0); Assert.AreEqual(10400, real[0].Chips);
            Up(); h = Playing(); h.Do(0, 1, 400); h.Close(); Assert.AreEqual((10000, PartyStage.Done), (real[0].Chips, h.Stage)); h.Tick(.01f); Assert.IsTrue(h.Finished); rules.Chipless = true; h = Playing(); h.Do(0, 9, 0); h.Tick(.1f); Assert.AreEqual(PartyHost.DoneQuick, h.See(0).Left, .01f); h.Close(); h.Tick(.01f); Assert.IsTrue(h.Finished, "打完了再收，马上回大堂");
        }

        /// <summary>抽烟归插口管：按下、松开各说一次，大家都看得到；小游戏完全不知道，不占谁的回合。走了的、不在桌上的、乱发的数都不算。</summary>
        [Test] public void Smoking_IsHeld_AndNeverReachesTheGame()
        {
            const int Q = PartyHost.Smoke; var h = Host(); Assert.IsFalse(h.Do(0, Q, 1), "人还没到齐"); h.Arrive(0); h.Arrive(4); int was = h.Changes, inside = rules.Last.Changes; bool On(int peer) => h.See(0).Purses.First(p => p.Peer == peer).Smoking; Assert.IsTrue(h.Do(4, Q, 1)); Assert.AreEqual(was + 1, h.Changes); Assert.IsTrue(On(4)); Assert.IsFalse(On(0)); Assert.IsFalse(h.Do(4, Q, 1), "已经按着了"); foreach (int n in new[] { -1, 2, int.MaxValue, int.MinValue }) Assert.IsFalse(h.Do(0, Q, n)); Assert.IsFalse(h.Do(99, Q, 1)); Assert.AreEqual(was + 1, h.Changes); Assert.IsTrue(h.Do(4, Q, 0)); Assert.IsFalse(On(4)); Assert.IsFalse(h.Do(4, Q, 0)); Assert.AreEqual(inside, rules.Last.Changes); Assert.AreEqual(0, rules.Last.B.Acts);
            h.Do(4, Q, 1); h.Leave(4); Assert.IsFalse(On(4), "人走了"); Assert.IsFalse(h.Do(4, Q, 1)); h.Do(0, Q, 1); h.Close(); Assert.AreEqual(PartyStage.Done, h.Stage); Assert.IsTrue(On(0)); Assert.IsTrue(h.Do(0, Q, 0), "看名次时松开也算数"); Assert.IsFalse(On(0)); CollectionAssert.IsEmpty(logs);
        }

        // ================= 单机的房间 =================
        /// <summary>开一局样品：名单里带着编号和游戏，画面搭好才开始，打完自己回大堂，输赢留着。</summary>
        [Test] public void LocalRoom_PlaysAndComesBack()
        {
            PartyGames.Samples = true; var svc = new LocalRoomService(); svc.Create("甲", "fox", 4, RoomAccess.Code, _ => { }); for (int i = 0; i < 20; i++) svc.Tick(.1f); TableSession got = null; svc.Started += s => got = s; int moved = 0; svc.PartyMoved += () => moved++; var said = svc.Call("sample", "train", 4, true); Assert.IsTrue(said.Ok, said.Reason); for (int i = 0; i < 80 && got == null; i++) svc.Tick(.1f);
            Assert.AreEqual("sample", got.Game); Assert.AreEqual("train", got.Place); Assert.AreEqual(4, got.Players.Count); Assert.AreEqual(4, got.Players.Select(p => p.Peer).Distinct().Count()); Assert.IsNotNull(svc.Party); Assert.AreEqual(PartyStage.Wait, svc.Party.Stage); svc.Tick(.5f); Assert.AreEqual(PartyStage.Wait, svc.Party.Stage); svc.PartyReady(); Assert.AreEqual(PartyStage.Play, svc.Party.Stage); Assert.AreEqual(RoomPhase.InGame, svc.Room.Phase);
            float t = 0; while (svc.Party != null && t < 300) { svc.Tick(.1f); t += .1f; } Assert.IsNull(svc.Party); Assert.AreEqual(RoomPhase.Lobby, svc.Room.Phase); Assert.Greater(moved, 5); Assert.AreEqual(Chips.Start - 300, svc.Room.Me.Chips, "一直没按，三手各输 100");
            got = null; svc.Call("sample", "train", 2, true); for (int i = 0; i < 80 && got == null; i++) svc.Tick(.1f); svc.PartyReady(); svc.Tick(1); svc.CloseParty(); svc.Tick(.1f); Assert.IsNull(svc.Party); Assert.AreEqual(Chips.Start - 300, svc.Room.Me.Chips); got = null; svc.Call(GameCatalog.Paws, "train", 4, true); for (int i = 0; i < 80 && got == null; i++) svc.Tick(.1f); Assert.AreEqual("", got.Game); CollectionAssert.IsEmpty(logs);
        }
        [Test] public void Catalog_ShowsWhatIsPlugged()
        {
            Assert.AreEqual(GameCatalog.Paws, GameCatalog.Find("sample").Id, "平时没有样品"); int stamp = PartyGames.Stamp, n = GameCatalog.All.Count; PartyGames.Samples = true; Assert.AreEqual(n + 1, GameCatalog.All.Count); var g = GameCatalog.Find("sample"); Assert.IsTrue(g.Ready); Assert.AreEqual((2, 6), (g.Min, g.Max)); Assert.AreNotEqual(stamp, PartyGames.Stamp); PartyGames.Samples = false; Assert.AreEqual(n, GameCatalog.All.Count); Assert.AreEqual(stamp, PartyGames.Stamp);
        }
    }
}
