using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Paws.App;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using Paws.Tests.Core;
using Object = UnityEngine.Object;

namespace Paws.Tests.App
{
    /// <summary>两张真牌桌：一张是房主的电脑，一张是客人的，中间接假网线。看客人那边演得对不对。</summary>
    public class NetTableTests
    {
        const float Dt = 1f / 30; Cable net; TableScene a, b; TableResult result; int finished;

        [SetUp] public void Up() { PawsBootstrap.Register(); finished = 0; TableSession.Finished = r => { result = r; finished++; }; }
        [TearDown] public void Down() { HandsPerformer.Peace = false; TableSession.Finished = null; foreach (var t in new[] { a, b }) if (t != null) Object.DestroyImmediate(t.gameObject); }

        void Sit(int seats, int guest, double lag = .05)
        {
            net = new Cable(guest) { Lag = lag, Jitter = lag / 2 }; var deal = TableDeal.Shuffle(seats); var s = TableSession.Default(seats, 0); s.FullRound = true; s.Seed = 77; s.Deal = deal; s.Wire = net.Host; foreach (var p in s.Players) p.Bot = p.Seat != 0 && p.Seat != guest;
            var w = new WireWriter(); deal.Write(w, guest); var c = TableSession.Default(seats, guest); c.FullRound = true; c.Seed = 5; c.Deal = TableDeal.Read(new WireReader(w.ToArray()), guest); c.Wire = net.Guests[guest]; foreach (var p in c.Players) p.Bot = p.Seat != 0 && p.Seat != guest;
            a = new GameObject("HostTable").AddComponent<TableScene>(); a.Build(s); b = new GameObject("GuestTable").AddComponent<TableScene>(); b.transform.position = new Vector3(30, 0, 0); b.Build(c); foreach (var t in new[] { a, b }) t.Cam.Camera.aspect = 16f / 9;
        }
        static HandsController H(TableScene t, int seat) => t.Hands.OfType<HandsController>().First(h => h.Setup.Seat == seat);
        void Frame() { net.Now += Dt; net.Poll(); foreach (var t in new[] { a, b }) { if (t == null) continue; t.Sheriff.Advance(Dt); t.Round.Advance(Dt); t.Punches.Advance(Dt); foreach (HandsController h in t.Hands) h.Advance(Dt); t.Sheriff.View.Refresh(Dt); t.Round.Refresh(Dt); t.PileView.Refresh(); t.Net.Step(Dt); } }
        void Wait(float s, System.Action each = null) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) { Frame(); each?.Invoke(); } }
        /// <summary>抽身份、发牌，开始打。两位真人都马上抽。</summary>
        void Open() { Wait(.5f); Assert.IsTrue(b.Round.Game.TakeRole(b.Round.Me, 1)); a.Round.Game.TakeRole(0, 0); for (int i = 0; i < 600 && b.Round.Game.Phase != RoundPhase.Play; i++) Frame(); Assert.AreEqual(RoundPhase.Play, b.Round.Game.Phase); }
        void PlayMyTurn(TableScene t) { var g = t.Round.Game; int me = t.Round.Me; if (g.Phase != RoundPhase.Play || g.Turn != me || t.Round.Paused) return; var m = g.Hands(me); if (m.Frozen || m.Touch != null || m.Flight != null) return; if (g.CanPlay(me)) { var c = m.Hand.First(x => g.Fits(me, x)); if (m.BeginTouch(c.Id, m.Now)) { m.BeginDrag(m.Now); m.EndTouch(true, m.Now); } } else g.Draw(me); }

        [Test] public void Guest_SeesTheSameRound_AndNoFaces()
        {
            Sit(4, 2); Assert.IsNotNull(b.Net.Guest); Open(); Assert.AreEqual(a.Round.Game.Sheriff, b.Round.Game.Sheriff); Assert.IsTrue(b.GetComponentsInChildren<HandsController>().Where(h => h.Setup.Seat != 2).All(h => h.Performer == null && !h.Fan.Undealt)); Wait(1);
            foreach (HandsController h in b.Hands) if (h.Setup.Seat != 2) foreach (var r in h.Fan.Root.GetComponentsInChildren<MeshRenderer>()) Assert.AreEqual(r.sharedMaterials[0], r.sharedMaterials[1], "别人的牌两面都是牌背");
            int most = 0; Wait(150, () => { PlayMyTurn(a); PlayMyTurn(b); most = Mathf.Max(most, b.Table.PlayPile.childCount); }); Assert.Greater(b.Round.Game.Turns, 12); Assert.Greater(b.Round.Slaps, 5, "听得到落桌声"); Wait(1); Assert.AreEqual(b.Round.Game.Table.Count, b.Table.PlayPile.childCount, "桌上的牌一张不差"); foreach (var c in b.Round.Game.Table) Assert.IsTrue(b.GetComponentsInChildren<Transform>().Any(t => t.name == "Card_" + c.Face.ArtName));
        }
        [Test] public void Guest_HeadAndDraggedCard_AreShownToTheHost()
        {
            Sit(4, 1); Open(); var look = ((Paws.World.SeatCameraView)b.Cam); var life = H(a, 1).Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(); void Eyes() => life.Advance(Dt); look.LookNow(.9f, 0); Wait(1, Eyes); Assert.AreEqual(look.Gaze.x, life.Toward.x, .1f, "朝着他鼠标指的地方"); var there = H(a, 1).Setup.Rig.Head; float turn = Mathf.DeltaAngle(0, there.localEulerAngles.y); look.LookNow(-.9f, 0); Wait(1, Eyes); float back = Mathf.DeltaAngle(0, there.localEulerAngles.y); Assert.Greater(turn - back, 80, "他转头，房主看得到");
            var bot = H(a, 2).Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(); var copy = H(b, 2).Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(); int same = 0, all = 0; float low = 99, high = -99; for (int k = 0; k < 8 && (k == 0 || high - low < 20); k++) Wait(8, () => { bot.Advance(Dt); copy.Advance(Dt); all++; if ((bot.Toward - copy.Toward).magnitude < 3) same++; low = Mathf.Min(low, copy.Toward.x); high = Mathf.Max(high, copy.Toward.x); }); Assert.IsTrue(copy.Told.HasValue); Assert.Greater(same / (float)all, .8f, "电脑在看谁，两边看到的一样"); Assert.Greater(high - low, 20, "一直在换人看");
            // 拖到一半，轮到自己超时、有人吹哨或打出响铃，牌都会被收回手里：两边要一起收。碰上了就等一下再拖一次
            look.LookNow(0, 0); var m = H(b, 1).Model; var hm = H(a, 1); var root = H(b, 1).Setup.Rig.Root; for (int k = 0; k < 30 && !m.Dragging; k++) { if (k > 0) Wait(1); if (!m.BeginTouch(m.Hand[k % m.Hand.Count].Id, m.Now)) continue; m.BeginDrag(m.Now); H(b, 1).DragTarget = new Pose(root.TransformPoint(new Vector3(.1f, 1.15f, .45f)), root.rotation); Wait(1); Assert.AreEqual(m.Dragging, hm.Model.Dragging, "客人拖着牌，房主就看得到；收回去了，房主也看到收回去"); } Assert.IsTrue(m.Dragging); var at = hm.Setup.Rig.Root.InverseTransformPoint(hm.Fan.PoseOf(hm.Model.Touch).position); Assert.Less((at - new Vector3(.1f, 1.15f, .45f)).magnitude, .03f, "牌举在同一个地方：" + at); m.EndTouch(false, m.Now); Wait(1); Assert.IsFalse(hm.Model.Dragging); Assert.AreEqual(m.Hand.Count, hm.Model.Hand.Count);
        }
        [Test] public void Guest_WrongGuess_IsPutRight()
        {
            Sit(4, 1, .12); Open(); var g = b.Round.Game; for (int i = 0; i < 4000 && !(g.Turn == 1 && H(b, 1).Model.Hand.Any(x => g.Fits(1, x) && x.Face.Kind != CardKind.Ledger) && !b.Round.Paused); i++) { PlayMyTurn(a); Frame(); } Assert.AreEqual(1, g.Turn); var m = H(b, 1).Model; int had = m.Hand.Count; var c = m.Hand.First(x => g.Fits(1, x) && x.Face.Kind != CardKind.Ledger); a.Sheriff.Game.Appoint(0);
            a.Sheriff.Game.Blow(0); m.BeginTouch(c.Id, m.Now); m.BeginDrag(m.Now); m.EndTouch(true, m.Now); Frame(); Assert.AreEqual(had - 1, m.Hand.Count, "自己这边先打出去"); Wait(1); Assert.AreEqual(had, m.Hand.Count, "房主那边先吹了哨，牌回到手里"); Assert.IsTrue(m.Frozen); Assert.IsTrue(b.GetComponentsInChildren<Transform>().First(t => t.name == "Card_" + c.Face.ArtName).IsChildOf(H(b, 1).Fan.Root)); Wait(9); Assert.IsFalse(m.Frozen);
        }
        /// <summary>客人的窗口卡住（拖窗口、切出去、电脑忙），攒下的消息一帧里全到：有的牌摸到和打出是一起来的。</summary>
        [Test, Repeat(6)] public void Guest_WindowFreezes_ThenCatchesUp()
        {
            Sit(4, 1); Open(); for (int k = 0; k < 4; k++) { var away = b; b = null; for (int i = 0; i < 25 / Dt && a.Round.Game.Phase == RoundPhase.Play; i++) { net.Now += Dt; net.Host.Poll(); PlayMyTurn(a); a.Sheriff.Advance(Dt); a.Round.Advance(Dt); foreach (HandsController h in a.Hands) h.Advance(Dt); a.Round.Refresh(Dt); a.PileView.Refresh(); a.Net.Step(Dt); } b = away; Wait(2); bool Same() => a.Round.Game.Turn == b.Round.Game.Turn && b.Round.Game.Seats.All(s => H(a, s).Model.Hand.Count == H(b, s).Model.Hand.Count); for (int i = 0; i < 15 && !Same(); i++) Frame(); Assert.AreEqual(a.Round.Game.Turn, b.Round.Game.Turn, "网线上还有零点几秒，正好在换人时会差一下，等半秒还对不上才算错"); Assert.AreEqual(b.Round.Game.Table.Count, b.Table.PlayPile.childCount, "桌上的牌"); foreach (int s in b.Round.Game.Seats) Assert.AreEqual(H(a, s).Model.Hand.Count, H(b, s).Model.Hand.Count); }
        }
        [Test] public void DrawnAndPlayed_InTheSameFrame()
        {
            Sit(4, 1); Open(); foreach (var t in new[] { a, b }) foreach (int s in new[] { 0, 1, 2 }) { var m = H(t, s).Model; m.Rule = null; var c = m.Draw(new DrawPile(new[] { new CardItem(900 + s, CardCatalog.BuildDeck()[s].Face) })); Assert.IsTrue(m.PlayNow(c, m.Now)); H(t, s).Advance(Dt); Assert.IsTrue(t.Table.PlayPile.childCount > 0); }
        }
        [Test] public void Punch_IsSeenOnBothComputers([Values(.04, .15)] double lag)
        {
            Sit(4, 1, lag); Open(); float Blue(TableScene t, int seat) { var f = t.Rigs[seat].Head.GetComponentInChildren<IBruise>(true); return Mathf.Max(f.Left(-1), f.Left(1)); }
            void Hit(TableScene from, int me, int to) { for (int i = 0; i < 120 && !H(from, me).Model.Punch(to, H(from, me).Model.Now); i++) Frame(); Assert.IsTrue(H(from, me).Model.Paw.Punching); }
            foreach (var x in new[] { a, b }) foreach (HandsController h in x.Hands) if (h.Performer != null) h.AutoPerform = false; Wait(1.5f); int ha = a.Punches.Hits, hb = b.Punches.Hits; Hit(b, 1, 0); Wait(.9f); Assert.AreEqual(ha + 1, a.Punches.Hits); Assert.AreEqual(hb + 1, b.Punches.Hits, "对账重做也只算一拳"); Assert.Greater(Blue(a, 0), 1.5f); Assert.Greater(Blue(b, 0), 1.5f);
            Hit(a, 0, 1); Wait(.9f); Assert.AreEqual(ha + 2, a.Punches.Hits); Assert.AreEqual(hb + 2, b.Punches.Hits); Assert.Greater(Blue(b, 1), 1.5f); Wait(3.2f); foreach (var x in new[] { a, b }) for (int s = 0; s < 4; s++) Assert.AreEqual(0, Blue(x, s)); Assert.AreEqual(H(a, 1).Model.Hand.Count, H(b, 1).Model.Hand.Count);
        }
        /// <summary>打完以后的 5 秒，两台电脑上都能互相揍，牌还是一样，到时间一起去结算。</summary>
        [Test] public void Party_BothCanPunch_ThenBothLeave([Values(.04, .12)] double lag)
        {
            Sit(4, 1, lag); Open(); HandsPerformer.Peace = true; var g = a.Round.Game; CardItem Mine() => H(a, 0).Model.Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Normal && g.Fits(0, c));
            for (int i = 0; i < 12000 && !(g.Turn == 0 && g.CanPlay(0) && !a.Round.Paused && g.Clock > .8f && Mine() != null && !H(a, 0).Model.Frozen); i++) { if (g.Turn == 0 && g.Clock > 1) PlayMyTurn(a); PlayMyTurn(b); Frame(); }
            Assert.AreEqual(0, g.Turn); var last = Mine(); foreach (int id in H(a, 0).Model.Hand.Where(c => c != last).Select(c => c.Id).ToList()) foreach (var x in new[] { a, b }) { var c = H(x, 0).Model.Hand.First(q => q.Id == id); Assert.IsTrue(H(x, 0).Model.Give(c)); H(x, 2).Model.Receive(c); }
            Assert.IsTrue(H(a, 0).Model.PlayNow(last, H(a, 0).Model.Now)); Wait(.5f); Assert.AreEqual(RoundPhase.Over, a.Round.Game.Phase); Assert.AreEqual(RoundPhase.Over, b.Round.Game.Phase); Assert.AreEqual(0, b.Round.Game.Winner); Assert.IsFalse(H(b, 1).Model.CanHide);
            int ha = a.Punches.Hits, hb = b.Punches.Hits; Assert.IsTrue(H(b, 1).Model.Punch(0, H(b, 1).Model.Now), "客人能揍赢家"); Wait(.9f); Assert.AreEqual(ha + 1, a.Punches.Hits); Assert.AreEqual(hb + 1, b.Punches.Hits); Assert.IsTrue(H(a, 0).Model.Punch(1, H(a, 0).Model.Now), "赢家能揍回来"); Wait(.9f); Assert.AreEqual(ha + 2, a.Punches.Hits); Assert.AreEqual(hb + 2, b.Punches.Hits);
            foreach (int s in g.Seats) Assert.AreEqual(H(a, s).Model.Hand.Count, H(b, s).Model.Hand.Count); Assert.AreEqual(0, finished); Wait(3.4f); Assert.AreEqual(2, finished, "两边都去结算了");
        }
        /// <summary>两位真人都开着菜单不动，靠限时往下走。两轮一般要 36 到 56 秒，碰上响铃和贴牌更久。</summary>
        [Test] public void MenuOpen_DoesNotStopTheTable() { Sit(4, 1); Open(); b.Round.InputBlocked = b.Sheriff.InputBlocked = a.Round.InputBlocked = a.Sheriff.InputBlocked = true; int turns = b.Round.Game.Turns; for (int s = 0; s < 100 && b.Round.Game.Turns <= turns + 1; s++) Wait(1); Assert.Greater(b.Round.Game.Turns, turns + 1); }
        [Test] public void FriendLeaves_BotPlays() { Sit(4, 1); Open(); Object.DestroyImmediate(b.gameObject); b = null; net.Host.Go(1); Assert.IsNotNull(H(a, 1).Performer); int turns = a.Round.Game.Turns; Wait(60, () => PlayMyTurn(a)); Assert.Greater(a.Round.Game.Turns, turns + 6); }
        [Test] public void HostEnds_GuestGoesToTheResult() { Sit(4, 1); Open(); net.Host.Send(1, 0, new WireWriter()); Wait(.5f); Assert.AreEqual(1, finished); Assert.AreEqual("", result.Winner); }
        [Test] public void Online_NoPracticeKeys() { Sit(4, 1); Open(); foreach (var t in new[] { a, b }) { var h = H(t, t.Round.Me); int n = h.Model.Generation; h.ResetHands(); Assert.AreEqual(n, h.Model.Generation); Assert.AreNotEqual(null, t.Voice); Assert.IsTrue(h.Setup.Online); } }
    }
}
