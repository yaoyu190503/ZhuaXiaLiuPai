using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Paws.App;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using Object = UnityEngine.Object;

namespace Paws.Tests.App
{
    /// <summary>整张牌桌摆出来打牌：抽身份、发牌、拖牌、摸牌、输赢，用虚拟键鼠操作。</summary>
    public class RoundTableTests
    {
        const string EditModeKeys = "RUN_PLAYER_UPDATES_IN_EDIT_MODE"; const float Dt = 1f / 60;
        Keyboard kb; Mouse mouse; TableScene t; RoundDirector d; TableResult result; bool act;
        RoundGame G => d.Game; HandsController H(int seat) => (HandsController)t.Hands[seat];

        [SetUp] public void Up() { PawsBootstrap.Register(); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, true); kb = InputSystem.AddDevice<Keyboard>("TestKeys"); mouse = InputSystem.AddDevice<Mouse>("TestMouse"); result = null; TableSession.Finished = r => result = r; act = false; }
        [TearDown] public void Down() { TableSession.Finished = null; InputSystem.RemoveDevice(kb); InputSystem.RemoveDevice(mouse); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, false); if (t != null) Object.DestroyImmediate(t.gameObject); }

        void Sit(int seats, int me = 0, int seed = 7, bool bots = false) { t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats, me); s.FullRound = true; s.Seed = seed; t.Build(s); t.Cam.Camera.aspect = 16f / 9; d = t.Round; Assert.IsNotNull(d); act = bots; foreach (HandsController h in t.Hands) h.AutoPerform = bots; d.AutoPlay = bots; Move(new Vector2(-50, -50), false); }
        void Frame() { InputSystem.Update(); kb.MakeCurrent(); mouse.MakeCurrent(); t.Sheriff.Read(kb, mouse); t.Sheriff.Advance(Dt); d.Read(kb, mouse); d.Advance(Dt); foreach (HandsController h in t.Hands) { h.ReadInput(); h.Advance(Dt); } t.Sheriff.View.Refresh(Dt); d.Refresh(Dt); t.PileView.Refresh(); }
        void Wait(float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) Frame(); }
        void Tap(Key k) { InputSystem.QueueStateEvent(kb, new KeyboardState(k)); Frame(); InputSystem.QueueStateEvent(kb, new KeyboardState()); Frame(); }
        void Move(Vector2 p, bool down) { InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); Frame(); }
        Vector2 On(Vector3 world) => t.Cam.Camera.WorldToScreenPoint(world);
        void Click(Vector2 p) { Move(p, false); Move(p, true); Move(p, false); }
        bool Seen(string name) => d.GetComponentsInChildren<Transform>(true).First(q => q.name == name).gameObject.activeInHierarchy;
        Transform CardOf(int seat, CardItem c) => t.GetComponentsInChildren<Transform>().First(x => x.name == "Card_" + c.Face.ArtName && x.GetComponent<MeshRenderer>() != null);
        /// <summary>抽好身份发好牌，让 sheriff 号座位当警长。</summary>
        void Open(int sheriff) { int slot = Enumerable.Range(0, G.RoleCount).First(G.IsSheriffCard); Assert.IsTrue(G.TakeRole(sheriff, slot)); foreach (int s in G.Seats) if (s != sheriff) G.TakeAnyRole(s); Wait(RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .2f); Assert.AreEqual(RoundPhase.Play, G.Phase); }
        /// <summary>用鼠标把一张牌从牌扇拖到桌上。</summary>
        void Drag(CardItem c)
        {
            var cam = t.Cam.Camera; Vector2 grab = Vector2.zero; bool found = false; var card = H(d.Me).Fan.PoseOf(c);
            for (float y = .45f; y > -.45f && !found; y -= .05f) for (float x = -.45f; x < .46f && !found; x += .05f) { var p = On(card.position + card.rotation * new Vector3(x * SeatMetrics.CardWidth, y * SeatMetrics.CardHeight, 0)); if (H(d.Me).Fan.Hit(cam.ViewportPointToRay(cam.ScreenToViewportPoint(p))) == c) { grab = p; found = true; } }
            Assert.IsTrue(found, "牌扇里点得到这张牌"); Move(grab, false); Move(grab, true); var to = (Vector2)cam.ViewportToScreenPoint(new Vector3(.5f, .55f)); for (int i = 1; i <= 8; i++) Move(Vector2.Lerp(grab, to, i / 8f), true); Move(to, false); Move(new Vector2(-50, -50), false);
        }

        [Test] public void DefaultTable_IsStillPractice() { t = new GameObject("Table").AddComponent<TableScene>(); t.Build(TableSession.Default(4)); Assert.IsNull(t.Round); Assert.IsTrue(t.Sheriff.Game.CanBlow(0)); }

        [Test] public void ClickRole_Reveal_Deal_ThenSheriffStarts([Values(4, 5, 6)] int seats, [Values(0, 2)] int me)
        {
            Sit(seats, me); Wait(1); Assert.IsTrue(Seen("Roles")); foreach (HandsController h in t.Hands) foreach (var c in h.Model.Hand) Assert.IsFalse(h.Fan.Root.GetComponentsInChildren<MeshRenderer>().Any(), "抽身份时还没发牌"); Tap(Key.Space); Assert.AreEqual(SheriffPhase.Watching, t.Sheriff.Game.Phase, "抽身份时不能吹哨"); Assert.IsFalse(t.GetComponentsInChildren<Transform>().Any(x => x.name == "SheriffBadge"), "还没有警长");
            for (int i = 0; i < seats; i++) { var v = t.Cam.Camera.WorldToViewportPoint(d.Roles.CardAt(i).position); Assert.That(v.x, Is.InRange(.05f, .95f)); Assert.That(v.y, Is.InRange(.35f, .85f)); }
            Click(On(d.Roles.CardAt(seats - 1).position)); Assert.AreEqual(seats - 1, G.SlotOf(me), "点哪张抽哪张"); Click(On(d.Roles.CardAt(0).position)); Assert.AreEqual(-1, G.TakenBy(0), "只能抽一张");
            foreach (int s in G.Seats) if (s != me) G.TakeAnyRole(s); Assert.AreEqual(RoundPhase.Reveal, G.Phase); Wait(1); Assert.IsTrue(Seen("Ribbon")); int boss = G.Sheriff; Assert.AreEqual(boss, t.Sheriff.Game.Sheriff); Assert.AreSame(t.Table.SeatRoot(boss), t.GetComponentsInChildren<Transform>().First(x => x.name == "SheriffBadge").parent);
            for (int i = 0; i < seats; i++) Assert.Less(Vector3.Angle(d.Roles.CardAt(i).forward, d.Roles.CardAt(i).position - t.Cam.Camera.transform.position), 2, "都翻到正面朝着我");
            Wait(RoundTiming.RevealSeconds + RoundTiming.DealSeconds - .8f); Assert.AreEqual(RoundPhase.Play, G.Phase); Assert.AreEqual(boss, G.Turn); Assert.IsTrue(d.Roles.Gone); Assert.IsTrue(Seen("Turn")); Wait(1);
            foreach (HandsController h in t.Hands) for (int i = 0; i < 7; i++) { var p = h.Fan.PoseOf(h.Model.Hand[i]); Assert.Less(Vector3.Distance(p.position, h.Fan.Root.position), .22f, "牌都发到手里了"); }
            var glow = t.GetComponentsInChildren<Transform>().First(x => x.name == "TurnGlow"); Assert.AreSame(t.Table.SeatRoot(boss), glow.parent, "警长的桌垫亮着");
        }

        [Test] public void DragCards_RightAndWrong()
        {
            Sit(4); Open(0); Wait(1); var m = H(0).Model; var first = m.Hand.First(c => c.Face.Number == m.Hand[3].Face.Number); int slaps = d.Slaps; Drag(first); Assert.AreEqual(1, m.Played.Count); Assert.AreEqual(1, G.Turn, "轮到左手边那位"); Assert.AreEqual(1, t.Sheriff.Others[0]); Assert.AreEqual(first.Face.Number, G.Number); Wait(.6f); Assert.AreEqual(slaps + 1, d.Slaps, "落桌有一声");
            Assert.AreSame(t.Table.PlayPile, CardOf(0, first).parent); Assert.AreSame(t.Table.SeatRoot(1), t.GetComponentsInChildren<Transform>().First(x => x.name == "TurnGlow").parent);
            Drag(m.Hand[0]); Assert.AreEqual(1, m.Played.Count, "没轮到，拖上去也退回来"); Assert.AreEqual(6, m.Hand.Count); Wait(1);
            for (int i = 0; i < 60 && !(d.MyTurn && G.CanPlay(0) && G.Number > 0 && m.Hand.Any(c => !G.Fits(c.Face.Number))); i++) Auto(); Assert.IsTrue(d.MyTurn); Wait(1.5f); var bad = m.Hand.First(c => !G.Fits(c.Face.Number)); var good = m.Hand.First(c => G.Fits(c.Face.Number));
            Color Tint(CardItem c) { var b = new MaterialPropertyBlock(); H(0).Fan.Root.GetComponentsInChildren<MeshRenderer>().First(r => Vector3.Distance(r.transform.position, H(0).Fan.PoseOf(c).position) < 1e-4f).GetPropertyBlock(b); return b.isEmpty ? Color.white : b.GetColor("_BaseColor"); }
            Assert.Less(Tint(bad).r, .6f, "不能出的压暗"); Assert.AreEqual(1, Tint(good).r, .01f); int left = m.Hand.Count; Drag(bad); Assert.AreEqual(left, m.Hand.Count, "数字不挨着，退回手里"); StringAssert.Contains("只能接", m.TopText()); Assert.IsTrue(d.MyTurn); Wait(.6f); Tap(Key.E); Assert.AreEqual(left, m.Hand.Count, "有能出的不能摸"); Assert.IsTrue(Seen("Ask"));
            Drag(good); Assert.AreEqual(left - 1, m.Hand.Count); Assert.AreEqual(1, G.Turn);
        }
        /// <summary>轮到谁就替谁打一张或摸一张。</summary>
        void Auto() { int s = G.Turn; var m = H(s).Model; var c = m.Hand.FirstOrDefault(x => G.Fits(x.Face.Number)); if (c != null && m.Hand.Count > 1) m.PlayNow(c, m.Now); else if (c == null) G.Draw(s); Wait(.45f); for (int i = 0; i < 200 && G.Bell.On; i++) Wait(.1f); }

        [Test] public void NoMatch_ClickThePile([Values(0, 2)] int me)
        {
            for (int seed = 1; seed < 30; seed++)
            {
                Sit(4, me, seed); Open(1); for (int i = 0; i < 24 && !(d.MyTurn && !G.CanPlay(me)); i++) Auto(); if (!d.MyTurn || G.CanPlay(me)) { Object.DestroyImmediate(t.gameObject); continue; }
                Wait(.3f); Assert.IsTrue(Seen("Ask")); Assert.IsTrue(Seen("PileRing")); int had = H(me).Model.Hand.Count, left = t.Pile.Count; Click(On(d.PileAt)); Assert.AreEqual(had + 1, H(me).Model.Hand.Count, "点牌堆摸一张"); Assert.AreEqual(left - 1, t.Pile.Count); Assert.AreEqual(G.After(me), G.Turn); Wait(1.2f); var card = H(me).Model.Hand.Last(); Assert.Less(Vector3.Distance(H(me).Fan.PoseOf(card).position, H(me).Fan.Root.position), .22f, "飞进手里"); return;
            }
            Assert.Fail("没碰到要摸牌的情况");
        }

        /// <summary>响铃牌打出来：画面提醒，铃响后按空格，手拍下去；按早了不算。</summary>
        [Test] public void Bell_PressSpace([Values(0, 2)] int me)
        {
            for (int seed = 1; ; seed++)
            {
                Sit(4, me, seed); Open(1); var m = H(1).Model; var bell = m.Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Bell); if (bell == null) { Object.DestroyImmediate(t.gameObject); continue; }
                Wait(.5f); int slaps = d.Slaps; Assert.IsTrue(m.PlayNow(bell, m.Now)); Wait(.4f); Assert.IsTrue(Seen("BellReady")); Assert.IsFalse(Seen("Turn")); Assert.AreEqual(0, d.Rings); Tap(Key.Space); Assert.AreEqual(-1, G.Bell.TimeOf(me), "铃没响，不算"); Wait(BellTiming.WaitMax - .4f); Assert.AreEqual(1, d.Rings); Assert.IsTrue(Seen("BellSlap")); Assert.IsFalse(Seen("BellReady"));
                Wait(.2f); Tap(Key.Space); Assert.Greater(G.Bell.TimeOf(me), 100); foreach (int s in G.Seats) if (s != me && s != 3) G.SlapFor(s, 400 + s); Wait(.1f); var palm = H(me).Setup.Rig; int had = H(3).Model.Hand.Count; G.SlapFor(3, 1500); Wait(.1f); Assert.IsTrue(Seen("BellBoard")); Assert.IsFalse(Seen("BellSlap")); Assert.AreEqual(3, G.Bell.Loser); Assert.AreEqual(had + 1, H(3).Model.Hand.Count);
                Wait(BellTiming.ResultSeconds); Assert.IsFalse(Seen("BellBoard")); Assert.AreEqual(2, G.Turn); return;
            }
        }
        /// <summary>右上角的小画面：打出去的牌正着、占满大半，看得清是哪张。</summary>
        [Test] public void TopView_ShowsTheNewestCard([Values(0, 1, 2, 3)] int me)
        {
            Sit(4, me); Open(2); Wait(.3f); Assert.IsFalse(Seen("TopView"), "桌上还没牌，不用看"); for (int i = 0; i < 6; i++) { int played = G.Table.Count; Auto(); if (G.Table.Count == played) continue; Assert.IsTrue(Seen("TopView")); Assert.AreSame(G.Table.Last(), d.Top.Card); var card = t.Table.PlayPile.GetChild(t.Table.PlayPile.childCount - 1); var c = d.Top.Lens; var mid = c.WorldToViewportPoint(card.position); Assert.That(mid.x, Is.InRange(.35f, .65f)); Assert.That(mid.y, Is.InRange(.35f, .65f)); var up = c.WorldToViewportPoint(card.position + card.up * SeatMetrics.CardHeight / 2) - mid; Assert.Greater(up.y, .3f, "牌是正着的"); Assert.Less(Mathf.Abs(up.x), .03f); Assert.Greater(Vector3.Angle(c.transform.forward, Vector3.up), 179, "从正上方往下看"); }
            Assert.IsTrue(t.Sheriff.Game.Blow(2)); Wait(.1f); Assert.IsFalse(Seen("TopView"), "抓人时收起来，别挡住人"); t.Sheriff.Game.Step(2); t.Sheriff.Game.Accuse(1); Wait(SheriffTiming.VerdictSeconds + .2f); Assert.IsTrue(Seen("TopView"), "判完再出来");
        }
        /// <summary>牌还在半空警长就吹哨：小画面收着的那几秒不算拍过，再出来还会把落好的牌拍清楚，拍够就停。</summary>
        [Test] public void TopView_FinishesFilmingAfterTheWhistle()
        {
            Sit(4); Open(2); Wait(.3f); for (int i = 0; i < 8 && G.Table.Count < 2; i++) Auto(); Wait(2.5f); Assert.IsFalse(d.Top.Filming, "拍够就停，不多费电脑"); int n = G.Table.Count; for (int i = 0; i < 40 && G.Table.Count == n; i++) { int s = G.Turn; var c = H(s).Model.Hand.FirstOrDefault(x => G.Fits(x.Face.Number) && x.Face.Kind != CardKind.Bell); if (c != null) H(s).Model.PlayNow(c, H(s).Model.Now); else G.Draw(s); Wait(.05f); } Assert.Greater(G.Table.Count, n);
            Assert.IsTrue(d.Top.Filming); Assert.IsTrue(t.Sheriff.Game.Blow(2)); Wait(.1f); Assert.IsFalse(d.Top.Filming); Wait(2.4f); t.Sheriff.Game.Accuse(1); Wait(SheriffTiming.VerdictSeconds + .2f); Assert.IsTrue(Seen("TopView")); Assert.IsTrue(d.Top.Filming, "接着拍"); Wait(2.2f); Assert.IsFalse(d.Top.Filming);
        }

        [Test] public void OthersCards_StayHidden_UntilPlayed()
        {
            Sit(4); Open(2); Wait(.5f); var c = H(2).Model.Hand[2]; Assert.IsFalse(H(2).Fan.Root.GetComponentsInChildren<Transform>().Any(x => x.name.StartsWith("Card_")), "没打出来的连名字都不带牌面"); Assert.IsTrue(H(2).Model.PlayNow(c, H(2).Model.Now)); Wait(.6f);
            var shown = t.Table.PlayPile.GetChild(t.Table.PlayPile.childCount - 1); Assert.AreEqual("Card_" + c.Face.ArtName, shown.name); Assert.AreSame(CardArt.Front(c.Face), shown.GetComponent<MeshRenderer>().sharedMaterials[0].GetTexture("_BaseMap")); Assert.Less(Vector3.Angle(shown.forward, Vector3.down), 1, "正面朝上");
        }

        [Test] public void Menu_And_Whistle_StopTheClock()
        {
            Sit(4); Open(0); Wait(.5f); float left = G.Left; d.InputBlocked = true; t.Sheriff.InputBlocked = true; Wait(2); Assert.AreEqual(left, G.Left); d.InputBlocked = false; t.Sheriff.InputBlocked = false; Wait(.2f); Assert.Less(G.Left, left); Assert.IsTrue(Seen("Turn"));
            left = G.Left; Tap(Key.F); Assert.AreEqual(SheriffPhase.Shout, t.Sheriff.Game.Phase, "开打以后警长能吹哨"); Assert.IsFalse(Seen("Turn"), "抓人时收起来"); Wait(3); Assert.AreEqual(left, G.Left, .002f);
        }

        /// <summary>全桌都是陪练在打，本人用规则代出，从头打到有人赢，再到结算。</summary>
        [Test] public void WholeGame_ToTheResult([Values(4, 6)] int seats)
        {
            Sit(seats, 0, 11, true); int guard = 0; var backs = new HashSet<string>(); while (G.Phase != RoundPhase.Over && guard++ < 60 * 60 * 12) { if (G.Phase == RoundPhase.Roles && G.SlotOf(0) < 0) G.TakeAnyRole(0); if (d.MyTurn && G.Clock > .8f && !d.Paused) { var m = H(0).Model; var c = m.Hand.FirstOrDefault(x => G.Fits(x.Face.Number)); if (c != null) m.PlayNow(c, m.Now); else G.Draw(0); } Frame(); }
            Assert.AreEqual(RoundPhase.Over, G.Phase); int all = t.Pile.Count + t.Hands.Sum(h => ((HandsController)h).Model.Total); Assert.AreEqual(80, all); Wait(.6f); Assert.IsTrue(Seen("Ribbon")); Assert.AreEqual(G.Table.Count, t.Table.PlayPile.childCount, "打出的牌都在桌上"); Assert.IsNull(result); foreach (Transform c in t.Table.PlayPile) Assert.Less(c.position.y, SeatMetrics.TableTop + .045f, "弃牌堆不会太高");
            Wait(1); Tap(Key.Space); Assert.IsNotNull(result, "按一下就去结算"); Assert.AreEqual(G.Winner == 0, result.Won); Assert.IsNotEmpty(result.Winner);
        }
    }
}
