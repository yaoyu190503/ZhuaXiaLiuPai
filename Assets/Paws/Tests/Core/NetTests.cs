using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using NUnit.Framework;
using Paws.Core;

namespace Paws.Tests.Core
{
    /// <summary>假网线：在一个程序里接上房主和几位客人，延迟和抖动随便调，时间由测试推着走。</summary>
    public sealed class Cable
    {
        public sealed class End : ITableWire
        {
            public Cable Net; public int Seat = -1; public readonly HashSet<int> Seated = new HashSet<int>(); public bool IsHost => Seat < 0; public int Ping => 0; public IReadOnlyCollection<int> Here => Seated; public bool Ended => false;
            public event Action<int, TableMsg, WireReader> Got; public event Action<int> Arrived, Left; public event Action<byte[], int> Voice; readonly Queue<(double, int, TableMsg, byte[])> inbox = new Queue<(double, int, TableMsg, byte[])>(); double last;
            public long Bytes;
            public void Send(int seat, TableMsg kind, WireWriter body) { var b = body.ToArray(); Bytes += b.Length + 3; if (IsHost) Net.Guests[seat].Drop(-1, kind, b); else Net.Host.Drop(Seat, kind, b); }
            void Drop(int from, TableMsg kind, byte[] b) { last = Math.Max(last, Net.Now + Net.Lag + Net.Jitter * Net.Rng.NextDouble()); inbox.Enqueue((last, from, kind, b)); }
            public void Ready() => Net.Host.Come(Seat); void Come(int seat) { Seated.Add(seat); Arrived?.Invoke(seat); }
            public void Go(int seat) { Seated.Remove(seat); Left?.Invoke(seat); }
            public void Poll() { while (inbox.Count > 0 && inbox.Peek().Item1 <= Net.Now) { var m = inbox.Dequeue(); if (IsHost && !Seated.Contains(m.Item2)) continue; Got?.Invoke(m.Item2, m.Item3, new WireReader(m.Item4)); } }
            public void SendVoice(byte[] packet, int length) => Voice?.Invoke(packet, length); public void Flush() { }
        }
        public double Now, Lag, Jitter; public readonly Random Rng = new Random(3); public readonly End Host; public readonly Dictionary<int, End> Guests = new Dictionary<int, End>();
        public Cable(params int[] guests) { Host = new End { Net = this }; foreach (int s in guests) Guests[s] = new End { Net = this, Seat = s }; }
        public void Poll() { Host.Poll(); foreach (var g in Guests.Values) g.Poll(); }
    }

    /// <summary>一台电脑上的一桌，只有规则没有画面。</summary>
    public sealed class Desk
    {
        public readonly SortedDictionary<int, HandsModel> Hands = new SortedDictionary<int, HandsModel>(); public readonly DrawPile Pile; public readonly RoundGame Round; public readonly SheriffGame Sheriff; public TableHost Host; public TableGuest Guest; public readonly int Me; public readonly List<string> Heard = new List<string>();
        /// <summary>被别人抽走的自己的牌，自己当然还认得。</summary>
        public readonly HashSet<int> Gave = new HashSet<int>();
        readonly Dictionary<int, HandsPerformer> acting = new Dictionary<int, HandsPerformer>(); readonly Dictionary<int, RoundBot> bots = new Dictionary<int, RoundBot>(); readonly HandsPerformer myself; readonly RoundBot mind; readonly SheriffBot eyes;
        public Desk(TableDeal deal, int me, ITableWire wire, IEnumerable<int> people, bool human, bool openSheriff = true)
        {
            Me = me; foreach (var h in deal.Hands) Hands[h.Key] = new HandsModel(h.Value); Pile = new DrawPile(deal.Pile); Round = new RoundGame(Hands, Pile, 11, !wire.IsHost); Sheriff = new SheriffGame(Hands, 0, Pile, !wire.IsHost) { Closed = true }; Round.SheriffNow = () => Sheriff.Sheriff; Round.Trick.Changed += p => { if (p == TrickPhase.Show && Round.Trick.From == Me) Gave.Add(Round.Trick.Card); };
            Round.Changed += p => { Heard.Add(p.ToString()); if (p == RoundPhase.Reveal) Sheriff.Appoint(Round.Sheriff); if (p == RoundPhase.Play) Sheriff.Closed = !openSheriff; if (p == RoundPhase.Over) Sheriff.Closed = true; };
            if (wire.IsHost) { Host = new TableHost(wire, Hands, people, Round, Sheriff); foreach (int s in Hands.Keys) if (s != me && !people.Contains(s)) Bot(s); Host.Vacated += Bot; } else Guest = new TableGuest(wire, Hands, me, Round, Sheriff, deal.Book);
            if (human) { myself = new HandsPerformer(Hands[me], 100 + me); mind = new RoundBot(Round, me, myself, 200 + me); myself.CarryOdds = .5; } eyes = new SheriffBot(Sheriff, 5);
        }
        void Bot(int s) { acting[s] = new HandsPerformer(Hands[s], s * 7); bots[s] = new RoundBot(Round, s, acting[s], s * 13); }
        public void Frame(float dt)
        {
            bool still = Sheriff.Phase != SheriffPhase.Watching, wait = Host != null ? Host.Waiting : Round.Held; int law = Sheriff.Sheriff; if (acting.ContainsKey(law) || (law == Me && myself != null)) eyes.Tick(dt); Sheriff.Step(dt); if (!still && !wait) { foreach (var b in bots) b.Value.Tick(dt, b.Key == law); mind?.Tick(dt, law == Me); Round.Step(dt); }
            foreach (var h in Hands) { double now = Host != null ? Host.Clock(h.Key, dt) : h.Value.Now + dt; var p = h.Key == Me ? myself : acting.TryGetValue(h.Key, out var a) ? a : null; if (p != null) p.Tick(now); else h.Value.Step(now); }
            Host?.Tick(dt); Guest?.Tick(dt);
        }
    }

    public class NetTests
    {
        // ================= 房间码 =================
        [Test] public void Code_CarriesTheAddress()
        {
            var r = new Random(1); string[] kinds = { "192.168.{1}.{2}", "10.{0}.{1}.{2}", "172.{3}.{1}.{2}", "100.{4}.{1}.{2}", "26.{0}.{1}.{2}", "25.{0}.{1}.{2}", "169.254.{1}.{2}", "127.0.0.1" }; var seen = new HashSet<string>();
            for (int i = 0; i < 4000; i++)
            {
                var ip = IPAddress.Parse(string.Format(kinds[i % kinds.Length], r.Next(256), r.Next(256), r.Next(256), 16 + r.Next(16), 64 + r.Next(64))); int port = RoomDoor.BasePort + r.Next(RoomDoor.Ports); string code = RoomDoor.Encode(ip, port);
                Assert.AreEqual(RoomError.None, RoomCode.Check(code)); Assert.IsTrue(RoomDoor.Decode(code, out var back, out int to), code); Assert.AreEqual(ip, back); Assert.AreEqual(port, to); seen.Add(ip + ":" + port + "=" + code);
            }
            Assert.AreEqual(seen.Count, seen.Select(x => x.Split('=')[1]).Distinct().Count(), "不同地址不会撞码"); Assert.IsNull(RoomDoor.Encode(IPAddress.Parse("8.8.8.8"), RoomDoor.BasePort));
        }
        [Test] public void Code_NeighboursLookDifferent()
        {
            for (int i = 1; i < 200; i++) { string a = RoomDoor.Encode(IPAddress.Parse("192.168.1." + i), RoomDoor.BasePort), b = RoomDoor.Encode(IPAddress.Parse("192.168.1." + (i + 1)), RoomDoor.BasePort); Assert.GreaterOrEqual(Enumerable.Range(0, 6).Count(k => a[k] != b[k]), 2, a + " " + b); }
        }
        [Test] public void Code_MostTyposAreCaught()
        {
            string good = RoomDoor.Encode(IPAddress.Parse("192.168.178.189"), RoomDoor.BasePort); int all = 0, elsewhere = 0; for (int i = 0; i < 6; i++) foreach (char c in RoomCode.Alphabet) { if (c == good[i]) continue; all++; var s = good.ToCharArray(); s[i] = c; if (RoomDoor.Decode(new string(s), out var ip, out _) && ip.ToString().StartsWith("192.168.178.")) elsewhere++; } Assert.LessOrEqual(elsewhere, 1, all + " 种抄错里");
        }
        [TestCase("26.12.34.56", "26.12.34.56", 47620)] [TestCase(" 192.168.1.5:47623 ", "192.168.1.5", 47623)] [TestCase("192。168。1。5：47621", "192.168.1.5", 47621)]
        public void Address_Typed(string raw, string ip, int port) { Assert.IsTrue(RoomDoor.Parse(raw, out var at, out int to)); Assert.AreEqual(ip, at.ToString()); Assert.AreEqual(port, to); }
        [TestCase("K7M2QX")] [TestCase("1.2.3")] [TestCase("1.2.3.999")] [TestCase("1.2.3.4:99999")] [TestCase("")] [TestCase("1.2.3.4:x")] public void Address_Wrong(string raw) => Assert.IsFalse(RoomDoor.Parse(raw, out _, out _));
        [TestCase("WLAN Intel Wi-Fi 6", "192.168.178.189", true, 1)] [TestCase("以太网 Realtek PCIe", "10.0.0.8", true, 1)] [TestCase("以太网 2 VirtualBox Host-Only Ethernet Adapter", "192.168.56.1", false, 0)] [TestCase("Radmin VPN Famatech Radmin VPN Ethernet Adapter", "26.1.2.3", true, 2)] [TestCase("ZeroTier One", "10.147.17.5", false, 2)] [TestCase("Tailscale Tunnel", "100.101.1.2", false, 2)]
        [TestCase("本地连接* 10 Microsoft Wi-Fi Direct", "192.168.137.1", false, 1)] [TestCase("OpenVPN Data Channel Offload", "10.8.0.2", true, 0)] [TestCase("WLAN", "169.254.3.4", false, 0)] [TestCase("Loopback", "127.0.0.1", false, 0)]
        public void Doors_AreTheRightOnes(string card, string ip, bool gate, int want) => Assert.AreEqual(want, RoomDoor.Judge(card, IPAddress.Parse(ip), gate));

        // ================= 发牌 =================
        [Test] public void Deal_IsAWholeDeck_AndGuestsSeeOnlyTheirs()
        {
            var d = TableDeal.Shuffle(5); var all = d.Hands.Values.SelectMany(x => x).Concat(d.Pile).ToList(); Assert.AreEqual(90, all.Count); Assert.AreEqual(90, all.Select(c => c.Id).Distinct().Count()); CollectionAssert.AreEquivalent(CardCatalog.BuildDeck().Select(c => c.Face.ArtName), all.Select(c => c.Face.ArtName));
            var deck = CardCatalog.BuildDeck().ToDictionary(c => c.Id, c => c.Face.ArtName); Assert.Less(all.Count(c => deck[c.Id] == c.Face.ArtName), 25, "编号猜不出牌面");
            var w = new WireWriter(); d.Write(w, 2); var g = TableDeal.Read(new WireReader(w.ToArray()), 2); Assert.AreEqual(d.Pile.Count, g.Pile.Count); foreach (var h in g.Hands) { CollectionAssert.AreEqual(d.Hands[h.Key].Select(c => c.Id), h.Value.Select(c => c.Id)); if (h.Key == 2) CollectionAssert.AreEqual(d.Hands[2].Select(c => c.Face.ArtName), h.Value.Select(c => c.Face.ArtName)); else Assert.IsTrue(h.Value.All(c => !c.Known)); } Assert.IsTrue(g.Pile.All(c => !c.Known));
            Assert.Less(w.Count, 120, "别人的牌面一个字节都没发");
        }

        // ================= 双手：存一份再恢复 =================
        [Test] public void Hands_ReplayingFromAnOlderCopy_EndsUpTheSame()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var d = TableDeal.Shuffle(2); var w = new WireWriter(); d.Write(w, 0); var g = TableDeal.Read(new WireReader(w.ToArray()), 0); var real = new HandsModel(d.Hands[0]); var mine = new HandsModel(g.Hands[0]); var log = new List<HandOp>(); mine.Did = log.Add;
                var act = new HandsPerformer(mine, seed) { CarryOdds = .7, Refills = false }; var rng = new Random(seed); double t = 0; while (t < 12) { t += .005 + rng.NextDouble() * .05; act.Tick(t); }
                int cut = rng.Next(log.Count); for (int i = 0; i < cut; i++) { var o = new WireWriter(); log[i].Write(o); real.Do(HandOp.Read(new WireReader(o.ToArray()))); } string before = Look(mine); real.Write(w.Clear(), true); mine.Catch(new WireReader(w.ToArray()), g.Book, log.Skip(cut)); Assert.AreEqual(before, Look(mine), "第 " + seed + " 次");
                for (int i = cut; i < log.Count; i++) real.Do(log[i]); real.Step(t); Assert.AreEqual(Look(mine), Look(real));
            }
        }
        static string Look(HandsModel m) { string Ids(IEnumerable<CardItem> c) => string.Join(",", c.Select(x => x.Id)); return Ids(m.Hand) + "|" + Ids(m.Hidden) + "|" + Ids(m.Played) + "|" + m.Selected?.Id + " " + m.Falling?.Id + m.FallFrom + m.Frozen + m.Dragging + "|" + m.Paw.Action + m.Paw.Carry + m.Paw.Card?.Id + m.Paw.Playing + m.Progress.ToString("0.000") + "|" + m.Stats().Smokes + "," + m.Stats().EmptyActs; }

        // ================= 整桌 =================
        static Desk[] Table(Cable net, int seats, bool humans = true, bool sheriff = true, int pile = 0)
        {
            var deal = TableDeal.Shuffle(seats); if (pile > 0) deal.Pile.RemoveRange(pile, deal.Pile.Count - pile); var people = net.Guests.Keys.ToList(); var list = new List<Desk> { new Desk(deal, 0, net.Host, people, humans, sheriff) }; foreach (int s in people) { var w = new WireWriter(); deal.Write(w, s); list.Add(new Desk(TableDeal.Read(new WireReader(w.ToArray()), s), s, net.Guests[s], people, humans, sheriff)); } return list.ToArray();
        }
        static void Run(Cable net, Desk[] all, float seconds, Action each = null) { const float dt = 1 / 60f; for (float t = 0; t < seconds; t += dt) { net.Now += dt; net.Poll(); foreach (var d in all) d.Frame(dt); each?.Invoke(); if (all[0].Round.Phase == RoundPhase.Over && all.All(d => d.Round.Phase == RoundPhase.Over)) break; } }
        static string Ids(IEnumerable<CardItem> c) => string.Join(",", c.Select(x => x.Id));
        static void Same(Desk[] all, int deckSize = 90)
        {
            var h = all[0]; foreach (var g in all.Skip(1))
            {
                Assert.AreEqual((h.Round.Phase, h.Round.Turn, h.Round.Number, h.Round.Winner, h.Round.Turns, h.Round.Sheriff), (g.Round.Phase, g.Round.Turn, g.Round.Number, g.Round.Winner, g.Round.Turns, g.Round.Sheriff)); Assert.AreEqual(h.Sheriff.Sheriff, g.Sheriff.Sheriff, "警徽"); Assert.AreEqual(h.Pile.Count, g.Pile.Count, "牌堆"); Assert.AreEqual(Ids(h.Round.Table), Ids(g.Round.Table), "弃牌"); CollectionAssert.AreEqual(h.Round.Table.Select(c => c.Face.ArtName), g.Round.Table.Select(c => c.Face.ArtName));
                foreach (int s in h.Hands.Keys) { Assert.AreEqual(Ids(h.Hands[s].Hand), Ids(g.Hands[s].Hand), "座位 " + s + " 的手牌，客人 " + g.Me); Assert.AreEqual(Ids(h.Hands[s].Hidden), Ids(g.Hands[s].Hidden)); Assert.AreEqual(Ids(h.Hands[s].Played), Ids(g.Hands[s].Played)); }
                CollectionAssert.AreEqual(h.Hands[g.Me].Hand.Select(c => c.Face.ArtName), g.Hands[g.Me].Hand.Select(c => c.Face.ArtName), "自己的牌面"); Assert.IsTrue(g.Hands.Where(x => x.Key != g.Me).All(x => x.Value.Hand.Concat(x.Value.Hidden).All(c => !c.Known || g.Gave.Contains(c.Id))), "别人手里的牌看不出是什么"); CollectionAssert.AreEqual(h.Hands[g.Me].Hand.Select(c => c.Stamped), g.Hands[g.Me].Hand.Select(c => c.Stamped), "盖过的章");
            }
            var deck = h.Hands.Values.SelectMany(x => x.Hand.Concat(x.Hidden)).Concat(h.Round.Table).Concat(h.Pile.Cards).ToList(); Assert.AreEqual(deckSize, deck.Count, "一张不多一张不少"); Assert.AreEqual(deckSize, deck.Select(c => c.Id).Distinct().Count()); if (deckSize == 90) CollectionAssert.AreEquivalent(CardCatalog.BuildDeck().Select(c => c.Face.ArtName), deck.Select(c => c.Face.ArtName));
        }

        [TestCase(4, 0, 0)] [TestCase(4, .03, .01)] [TestCase(5, .08, .03)] [TestCase(6, .15, .08)]
        public void WholeRound_EveryoneAgrees(int seats, double lag, double jitter)
        {
            var net = seats == 4 ? new Cable(1) : seats == 5 ? new Cable(1, 3) : new Cable(1, 2, 3, 5); net.Lag = lag; net.Jitter = jitter; var all = Table(net, seats); Run(net, all, 2400); Assert.AreEqual(RoundPhase.Over, all[0].Round.Phase, "打得完"); Run(net, all, .1f); net.Now += 2; net.Poll(); Same(all);
            foreach (var d in all) CollectionAssert.AreEqual(new[] { "Reveal", "Deal", "Play", "Over" }, d.Heard);
        }
        [Test] public void Reshuffle_MixesTheNumbersToo()
        {
            int shuffles = 0; for (int k = 0; k < 40 && shuffles < 6; k++) { var net = new Cable(1, 2) { Lag = .06, Jitter = .04 }; var all = Table(net, 4, pile: 10); all[0].Round.Reshuffled += () => shuffles++; Run(net, all, 2400); Assert.AreEqual(RoundPhase.Over, all[0].Round.Phase); net.Now += 2; net.Poll(); Same(all, 38); } Assert.GreaterOrEqual(shuffles, 6, "真的重洗过");   // 洗牌是真随机，一局洗几次说不准，所以打到够数为止
        }
        [Test] public void Waits_UntilFriendsAreSeated()
        {
            var net = new Cable(1); var deal = TableDeal.Shuffle(4); var host = new Desk(deal, 0, net.Host, new[] { 1 }, true); Run(net, new[] { host }, 6); Assert.IsTrue(host.Host.Waiting); Assert.AreEqual(0, host.Round.Clock); Assert.IsFalse(host.Round.TakenBy(0) >= 0 || host.Round.TakenBy(1) >= 0, "没人先抽");
            var w = new WireWriter(); deal.Write(w, 1); var guest = new Desk(TableDeal.Read(new WireReader(w.ToArray()), 1), 1, net.Guests[1], new[] { 1 }, true); Run(net, new[] { host, guest }, 1); Assert.IsFalse(host.Host.Waiting); Run(net, new[] { host, guest }, 30); Assert.AreEqual(RoundPhase.Play, guest.Round.Phase); net.Now += 2; net.Poll(); Same(new[] { host, guest });   // 房主最后一帧做的事，要下一次收信才到
        }
        [Test] public void Waits_ButNotForever() { var net = new Cable(1); var host = new Desk(TableDeal.Shuffle(4), 0, net.Host, new[] { 1 }, true); Run(net, new[] { host }, 120); Assert.IsFalse(host.Host.Waiting); Assert.GreaterOrEqual(host.Round.Phase, RoundPhase.Play, "开打了，手气好的话两分钟里已经打完"); Assert.Greater(host.Round.Turns, 3, "没来的那位由时间到了代打，不会卡住"); }
        [Test] public void FriendLeaves_ComputerTakesOver()
        {
            var net = new Cable(1, 2) { Lag = .04 }; var all = Table(net, 4); Run(net, all, 30); net.Host.Go(2); int left = -1; var rest = all.Take(2).ToArray(); Run(net, rest, 2400, () => left = rest[0].Hands[2].Hand.Count); Assert.AreEqual(RoundPhase.Over, rest[0].Round.Phase); net.Now += 2; net.Poll(); Same(rest);
        }
        [Test] public void FriendFreezes_TableGoesOn()
        {
            var net = new Cable(1) { Lag = .04 }; var all = Table(net, 4); Run(net, all, 25); int turns = all[0].Round.Turns; Run(net, all.Take(1).ToArray(), 60); Assert.Greater(all[0].Round.Turns, turns + 3, "他卡住了，别人照打"); Run(net, all, 3); Run(net, all, 2400); net.Now += 2; net.Poll(); Same(all);   // 他回来了，接着打完
        }
        [Test] public void HidingTwoSeconds_WorksWhateverTheNetworkDoes()
        {
            for (int k = 0; k < 6; k++)
            {
                var net = new Cable(1) { Lag = .1, Jitter = .25 }; var all = Table(net, 4, false, false); Run(net, all, 25); Assert.AreEqual(RoundPhase.Play, all[0].Round.Phase); all[0].Sheriff.Appoint(0); Run(net, all, .6f); Assert.AreEqual(0, all[1].Sheriff.Sheriff, "警长不能藏牌，先把警徽给房主"); var m = all[1].Hands[1]; bool full = k % 2 == 0; var card = m.Hand[2];
                m.BeginTouch(card.Id, m.Now); m.EndTouch(false, m.Now); Assert.IsTrue(m.Press(HandAction.TouchChin, true, m.Now)); double from = m.Now; while (m.Now - from < (full ? 1.5 : 1.44)) Run(net, all, 1 / 61f); m.Release(HandAction.TouchChin, true, m.Now); Assert.AreEqual(full, m.Falling == card, "脱手了就算数"); Run(net, all, .55f); Assert.AreEqual(full, m.Hidden.Count == 1); Run(net, all, 2); Assert.AreEqual(full, all[0].Hands[1].Hidden.Count == 1, "房主那边也一样"); Same(all);
            }
        }
        [Test] public void Whistle_CatchesWhatTheGuestSaw()
        {
            var net = new Cable(1) { Lag = .08 }; var all = Table(net, 4, false, false); Run(net, all, 25); var host = all[0]; host.Sheriff.Closed = all[1].Sheriff.Closed = false; host.Sheriff.Appoint(1); Run(net, all, .5f); Assert.AreEqual(1, all[1].Sheriff.Sheriff); var m = host.Hands[0];
            m.BeginTouch(m.Hand[0].Id, m.Now); m.EndTouch(false, m.Now); Assert.IsTrue(m.Press(HandAction.Smoke, true, m.Now)); Run(net, all, 1.95f); Assert.IsTrue(all[1].Hands[0].IsCatchable, "客人看到的还在藏"); Assert.IsTrue(all[1].Sheriff.Blow(1)); Assert.AreEqual(SheriffPhase.Watching, all[1].Sheriff.Phase, "等房主说了算");
            Run(net, all, .3f); Assert.AreEqual(SheriffPhase.Shout, all[1].Sheriff.Phase); Assert.IsTrue(all[1].Hands[1].Frozen); Run(net, all, 1.4f); Assert.AreEqual(SheriffPhase.Pointing, all[1].Sheriff.Phase); all[1].Sheriff.AimAt(0); Assert.AreEqual(0, all[1].Sheriff.Aim); Run(net, all, .3f); Assert.AreEqual(0, host.Sheriff.Aim); all[1].Sheriff.Accuse(0); Run(net, all, .3f); Assert.AreEqual(SheriffVerdict.Right, host.Sheriff.Verdict); Assert.AreEqual(SheriffVerdict.Right, all[1].Sheriff.Verdict); Run(net, all, 3); foreach (var d in all) { Assert.AreEqual(SheriffPhase.Passing, d.Sheriff.Phase, "两边都在看他别警徽"); Assert.AreEqual(1, d.Sheriff.Sheriff); } Assert.AreEqual(host.Sheriff.Clock, all[1].Sheriff.Clock, .25f, "动作差不多同时"); Run(net, all, 2.2f); foreach (var d in all) { Assert.AreEqual(0, d.Sheriff.Sheriff, "警徽换人"); Assert.AreEqual(SheriffPhase.Watching, d.Sheriff.Phase); } Same(all);
        }
        /// <summary>客人先拍，可他的消息因为延迟更晚才到房主那里：还是算他快。</summary>
        [Test] public void Bell_IsFair_WhateverTheLag([Values(0f, .12f, .28f)] float lag)
        {
            Cable net; Desk[] all; CardItem bell; int from; do { net = new Cable(1, 2) { Lag = lag }; all = Table(net, 4, false, false); Run(net, all, 25); from = all[0].Round.Turn; bell = all[0].Hands[from].Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Bell && all[0].Round.Fits(c.Face.Number)); } while (bell == null || all[0].Round.Bell.On || !all[0].Hands[from].PlayNow(bell, all[0].Hands[from].Now));
            int turn = all[0].Round.Turns; var host = all[0].Round.Bell; Run(net, all, lag + .2f); foreach (var d in all) Assert.AreEqual(BellPhase.Ready, d.Round.Bell.Phase, "大家都知道要抢铃了"); int[] at = { 300, 200, 250 }; bool[] done = new bool[3]; int before = all[0].Hands[0].Hand.Count;
            Run(net, all, 6, () => { for (int i = 0; i < 3; i++) { var b = all[i].Round.Bell; if (!done[i] && b.Phase == BellPhase.Slap && b.Clock * 1000 >= at[i]) { done[i] = true; Assert.Greater(all[i].Round.Slap(i), 0); } } if (host.Phase == BellPhase.Slap && host.TimeOf(3) < 0) all[0].Round.SlapFor(3, 210); });
            Assert.IsFalse(host.On); Assert.AreEqual(1, host.Count); foreach (var d in all) { var b = d.Round.Bell; Assert.IsTrue(b.TimeOf(1) < b.TimeOf(2) && b.TimeOf(2) < b.TimeOf(0), "按快的排前面"); Assert.AreEqual(0, b.Loser, "房主最慢，罚他"); Assert.IsTrue(b.Fined); Assert.That(b.TimeOf(1), Is.InRange(200, 240)); }
            Assert.AreEqual(before + 1, all[0].Hands[0].Hand.Count); Assert.AreEqual(turn + 1, all[1].Round.Turns); Same(all);
        }
        /// <summary>有位客人半天没消息：别人不会一直等着，他算没拍。</summary>
        [Test] public void Bell_DoesNotWaitForever()
        {
            Cable net; Desk[] all; CardItem bell; int from; do { net = new Cable(1) { Lag = .05 }; all = Table(net, 4, false, false); Run(net, all, 25); from = all[0].Round.Turn; bell = all[0].Hands[from].Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Bell && all[0].Round.Fits(c.Face.Number)); } while (bell == null || all[0].Round.Bell.On || !all[0].Hands[from].PlayNow(bell, all[0].Hands[from].Now));
            var b = all[0].Round.Bell; Run(net, all, 5, () => { if (b.Phase == BellPhase.Slap) foreach (int s in new[] { 0, 2, 3 }) all[0].Round.SlapFor(s, 400 + s); }); Assert.AreEqual(1, b.Loser); Assert.AreEqual(1, all[1].Round.Bell.Loser); Run(net, all, 3); Assert.IsFalse(all[1].Round.Bell.On); Same(all);
        }
        /// <summary>1 号客人打出抽牌，选 2 号客人来抽：两位客人各在各的电脑上点，三边看到的一样，旁边的房主那台也没多知道什么。</summary>
        [Test] public void Draw_BetweenTwoGuests([Values(0f, .12f, .28f)] float lag)
        {
            Cable net; Desk[] all; CardItem draw = null; do
            {
                net = new Cable(1, 2, 3) { Lag = lag }; all = Table(net, 4, false, false); Run(net, all, 15); var x = all;
                // 前面几位随便打，一轮到 1 号就停下来看他有没有接得上的抽牌
                for (int i = 0; i < 400 && !(x[1].Round.Turn == 1 && x[1].Round.Busy == null); i++) { int s = x[0].Round.Turn; if (s >= 0 && s != 1 && x[s].Round.Turn == s && x[s].Round.Busy == null) { var h = x[s].Hands[s]; var c = h.Hand.FirstOrDefault(y => y.Face.Kind == CardKind.Normal && x[s].Round.Fits(s, y)); if (c != null) h.PlayNow(c, h.Now); else x[s].Round.Draw(s); } Run(net, all, .1f); }
                draw = x[1].Round.Turn == 1 ? x[1].Hands[1].Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Draw && x[1].Round.Fits(1, c)) : null;
            }
            while (draw == null || !all[1].Hands[1].PlayNow(draw, all[1].Hands[1].Now));
            Run(net, all, lag * 2 + .6f); foreach (var d in all) { Assert.AreEqual(TrickPhase.Choose, d.Round.Trick.Phase); Assert.AreEqual(1, d.Round.Trick.From); Assert.IsTrue(d.Hands[d.Me].Frozen); } Assert.IsFalse(all[2].Round.Choose(2, 1), "只有出牌的人能选"); Assert.IsTrue(all[1].Round.Choose(1, 2)); Run(net, all, lag * 2 + .1f); foreach (var d in all) { Assert.AreEqual(TrickPhase.Pick, d.Round.Trick.Phase); Assert.AreEqual(2, d.Round.Trick.Target); }
            var mine = all[1].Hands[1].Hand; int had = mine.Count, his = all[2].Hands[2].Hand.Count; var c3 = mine[2]; string face = c3.Face.ArtName; Assert.IsFalse(all[2].Hands[1].Hand[2].Known, "抽以前只看得到牌背"); Assert.IsTrue(all[2].Round.Pick(2, all[2].Hands[1].Hand[2].Id)); Run(net, all, lag * 2 + .1f);
            foreach (var d in all) { Assert.AreEqual(TrickPhase.Show, d.Round.Trick.Phase); Assert.AreEqual(c3.Id, d.Round.Trick.Card); Assert.AreEqual(had - 1, d.Hands[1].Hand.Count); Assert.AreEqual(his + 1, d.Hands[2].Hand.Count); } Assert.AreEqual(face, all[2].Hands[2].Hand.Last().Face.ArtName, "抽到的人看得到是哪张"); Assert.IsFalse(all[3].Hands[2].Hand.Last().Known, "旁边的人看不到"); Run(net, all, TrickTiming.ShowSeconds + 1); foreach (var d in all) { Assert.IsFalse(d.Round.Trick.On); Assert.IsFalse(d.Hands[d.Me].Frozen); } Same(all);
        }
        /// <summary>两位客人几乎同时贴：只有先到房主那里的算数，另一位的牌自己回到手里，三边看到的一样。</summary>
        [Test] public void Stick_TwoGuestsAtOnce([Values(0f, .12f, .28f)] float lag)
        {
            Cable net; Desk[] all; CardItem stick = null; int from = 0, n = 0, a = 0, b = 0, tries = 0; CardItem Same(int s) => all[s].Hands[s].Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Normal && c.Face.Number == n);
            while (true)
            {
                Assert.Less(++tries, 400, "一直没碰上合适的牌"); net = new Cable(1, 2, 3) { Lag = lag }; all = Table(net, 4, false, false); Run(net, all, 21); from = all[0].Round.Turn; if (from < 0 || all[0].Round.Busy != null) continue; var others = new[] { 1, 2, 3 }.Where(s => s != from).ToList(); a = others[0]; b = others[1];
                stick = all[from].Hands[from].Hand.FirstOrDefault(c => { n = c.Face.Number; return c.Face.Kind == CardKind.Stick && all[from].Round.Fits(from, c) && Same(a) != null && Same(b) != null; }); if (stick != null && all[from].Hands[from].PlayNow(stick, all[from].Hands[from].Now)) break;
            }
            n = stick.Face.Number; Run(net, all, lag * 2 + .15f); foreach (var d in all) { Assert.IsTrue(d.Round.Sticking, "大家都知道能贴了"); Assert.AreEqual(n, d.Round.Number); } int[] had = all.Select(d => d.Hands[d.Me].Hand.Count).ToArray(); var late = Same(a); var quick = Same(b); int turns = all[0].Round.Turns;
            Assert.IsTrue(all[b].Hands[b].PlayNow(quick, all[b].Hands[b].Now)); Run(net, all, .03f); bool both = all[a].Round.Sticking; if (both) Assert.IsTrue(all[a].Hands[a].PlayNow(late, all[a].Hands[a].Now), "还没听说别人贴了，自己这边先贴上"); if (lag > 0) Assert.IsTrue(both); Run(net, all, lag * 2 + .3f);
            foreach (var d in all) { Assert.AreEqual(b, d.Round.Sticker); Assert.AreEqual(turns + 1, d.Round.Turns); Assert.AreEqual((b + 1) % 4, d.Round.Turn, "从贴上的人下家接着"); Assert.AreEqual(quick.Id, d.Round.Table.Last().Id); Assert.IsFalse(d.Round.Trick.On); }
            Assert.AreEqual(had[a], all[a].Hands[a].Hand.Count, "晚一步的牌回到手里"); Assert.IsTrue(all[a].Hands[a].Hand.Any(c => c.Id == late.Id)); Assert.AreEqual(had[b] - 1, all[b].Hands[b].Hand.Count); NetTests.Same(all);
        }
        /// <summary>盖章的私账：客人自己那边也知道盖好了，能打出去。</summary>
        [Test] public void Stamp_ReachesTheGuest()
        {
            Cable net; Desk[] all; CardItem c; do { net = new Cable(1) { Lag = .06 }; all = Table(net, 4, false, false); Run(net, all, 25); c = all[0].Hands[1].Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger); } while (c == null); all[0].Sheriff.Appoint(3); Run(net, all, .3f); Assert.IsFalse(all[1].Round.MayPlay(1, c), "警徽给别人了，客人自己也知道不能打");
            var h = all[0].Hands[1]; foreach (var x in h.Hand.ToList()) if (x != c) { h.Give(x); all[0].Hands[3].Receive(x); } Run(net, all, .3f); Assert.AreEqual(1, all[1].Hands[1].Hand.Count); Run(net, all, 90, () => { if (all[1].Round.Turn == 1 && all[1].Round.NeedsStamp(1)) all[1].Round.Draw(1); }); var seen = all[1].Hands[1].Hand.Concat(all[1].Round.Table).FirstOrDefault(x => x.Id == c.Id); Assert.IsTrue(c.Stamped); Assert.IsNotNull(seen); Assert.IsTrue(seen.Stamped);
        }
        [Test] public void Guest_CannotActForOthers()
        {
            var net = new Cable(1); var all = Table(net, 4, false, false); Run(net, all, 25); var h = all[0]; h.Sheriff.Closed = false; h.Sheriff.Appoint(0); var w = new WireWriter(); net.Guests[1].Send(0, TableMsg.Ask, w.Clear().Byte((int)SheriffGame.Wish.Blow).Int(0)); Run(net, all, .2f); Assert.AreEqual(SheriffPhase.Watching, h.Sheriff.Phase);
            int before = h.Hands[1].Hand.Count, turns = h.Round.Turns; if (h.Round.Turn != 1) { net.Guests[1].Send(0, TableMsg.Ask, w.Clear().Byte((int)RoundGame.Wish.Draw).Int(0)); Run(net, all, .2f); Assert.AreEqual(before, h.Hands[1].Hand.Count); }
            new HandOp(HandOpKind.Press, h.Hands[1].Now + 500, HandAction.Smoke).Write(w.Clear().Byte(1).Int(99)); net.Guests[1].Send(0, TableMsg.Hands, w); Assert.Throws<WireException>(() => Run(net, all, .1f), "跳时间不行");
        }
        [Test] public void Traffic_IsSmall() { var net = new Cable(1, 2, 3) { Lag = .03 }; var all = Table(net, 6); Run(net, all, 40); double per = net.Host.Bytes / 40.0 / 3; Assert.Less(per, 12000, "每位客人每秒收多少字节"); Assert.Less(net.Guests[1].Bytes / 40.0, 3000); }
    }
}
