using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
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
        [TearDown] public void Down() { GameSettings.Apply(new GameSettings()); TableSession.Finished = null; InputSystem.RemoveDevice(kb); InputSystem.RemoveDevice(mouse); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, false); if (t != null) Object.DestroyImmediate(t.gameObject); }

        void Sit(int seats, int me = 0, int seed = 7, bool bots = false) { t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats, me); s.FullRound = true; s.Seed = seed; t.Build(s); t.Cam.Camera.aspect = 16f / 9; d = t.Round; Assert.IsNotNull(d); act = bots; foreach (HandsController h in t.Hands) h.AutoPerform = bots; d.AutoPlay = bots; Move(new Vector2(-50, -50), false); }
        void Frame() { InputSystem.Update(); kb.MakeCurrent(); mouse.MakeCurrent(); t.Sheriff.Read(kb, mouse); t.Sheriff.Advance(Dt); d.Read(kb, mouse); d.Advance(Dt); foreach (HandsController h in t.Hands) { h.ReadInput(); h.Advance(Dt); } t.Sheriff.View.Refresh(Dt); d.Refresh(Dt); t.PileView.Refresh(); }
        void Wait(float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) Frame(); }
        void Tap(Key k) { InputSystem.QueueStateEvent(kb, new KeyboardState(k)); Frame(); InputSystem.QueueStateEvent(kb, new KeyboardState()); Frame(); }
        void Move(Vector2 p, bool down) { InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); Frame(); }
        Vector2 On(Vector3 world) => t.Cam.Camera.WorldToScreenPoint(world);
        void Click(Vector2 p) { Move(p, false); Move(p, true); Move(p, false); }
        /// <summary>英语、德语时自动打一阵子，桌上出现过的字里不许有中文，也不许缩得看不清。</summary>
        [Test] public void EnglishAndGerman_NothingLeftInChinese([Values("en", "de")] string id)
        {
            GameSettings.Apply(new GameSettings { Language = id }); Sit(6, 0, 7, true); G.TakeAnyRole(0); var bad = new HashSet<string>(); var seen = new HashSet<string>();
            for (int i = 0; i < 90; i++) { Wait(.4f); foreach (var x in Object.FindObjectsByType<Text>(FindObjectsSortMode.None)) if (x.isActiveAndEnabled && !string.IsNullOrWhiteSpace(x.text)) { seen.Add(x.text); if (x.text.Any(c => c >= 0x3001 && c <= 0x9FFF || c >= 0xFF01 && c <= 0xFF60)) bad.Add(x.text); if (x is LatinText l && (!l.Fits || l.Drawn < 12 || l.Drawn < l.fontSize * .55f)) bad.Add("太小 " + l.Drawn + "/" + l.fontSize + "：" + l.text); } }
            var tag = (LatinText)t.GetComponentsInChildren<Transform>(true).First(x => x.name == "Mark").GetComponentInChildren<Text>(true); foreach (var p in AnimalCatalog.All) { tag.text = Lang.F("轮到 {0}", p.DisplayName); if (!tag.Fits || tag.Mode != LatinText.Rows.One || tag.Drawn < 15) bad.Add("头顶牌子 " + tag.Drawn + "：" + tag.text); }   // 下面有小三角挡着，只能写一行
            Assert.Greater(seen.Count, 30, "没怎么打起来"); CollectionAssert.IsEmpty(bad);
        }
        bool Seen(string name) => d.GetComponentsInChildren<Transform>(true).First(q => q.name == name).gameObject.activeInHierarchy;
        Transform CardOf(int seat, CardItem c) => t.GetComponentsInChildren<Transform>().First(x => x.name == "Card_" + c.Face.ArtName && x.GetComponent<MeshRenderer>() != null);
        /// <summary>自己牌扇里这张牌现在的明暗。</summary>
        Color Tint(CardItem c) { var b = new MaterialPropertyBlock(); H(d.Me).Fan.Root.GetComponentsInChildren<MeshRenderer>().First(r => Vector3.Distance(r.transform.position, H(d.Me).Fan.PoseOf(c).position) < 1e-4f).GetPropertyBlock(b); return b.isEmpty ? Color.white : b.GetColor("_BaseColor"); }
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
            foreach (int s in G.Seats) if (s != me) G.TakeAnyRole(s); Assert.AreEqual(RoundPhase.Reveal, G.Phase); Wait(1); Assert.IsTrue(Seen("Ribbon")); int boss = G.Sheriff; Assert.AreEqual(boss, t.Sheriff.Game.Sheriff); Assert.AreEqual(boss, t.Sheriff.Badge.Wearer); Assert.AreSame(H(boss).Setup.Rig.Anchor(RigAnchor.Badge), t.GetComponentsInChildren<Transform>().First(x => x.name == "SheriffBadge").parent);
            for (int i = 0; i < seats; i++) Assert.Less(Vector3.Angle(d.Roles.CardAt(i).forward, d.Roles.CardAt(i).position - t.Cam.Camera.transform.position), 2, "都翻到正面朝着我");
            Wait(RoundTiming.RevealSeconds + RoundTiming.DealSeconds - .8f); Assert.AreEqual(RoundPhase.Play, G.Phase); Assert.AreEqual(boss, G.Turn); Assert.IsTrue(d.Roles.Gone); Assert.IsTrue(Seen("Turn")); Wait(1);
            foreach (HandsController h in t.Hands) for (int i = 0; i < 7; i++) { var p = h.Fan.PoseOf(h.Model.Hand[i]); Assert.Less(Vector3.Distance(p.position, h.Fan.Root.position), .22f, "牌都发到手里了"); }
            var glow = t.GetComponentsInChildren<Transform>().First(x => x.name == "TurnGlow"); Assert.AreSame(t.Table.SeatRoot(boss), glow.parent, "警长的桌垫亮着");
        }

        [Test] public void DragCards_RightAndWrong()
        {
            Sit(4); Open(0); Wait(1); var m = H(0).Model; var first = m.Hand.First(c => c.Face.Kind == CardKind.Normal); int slaps = d.Slaps; Drag(first); Assert.AreEqual(1, m.Played.Count); Assert.AreEqual(1, G.Turn, "轮到左手边那位"); Assert.AreEqual(1, t.Sheriff.Others[0]); Assert.AreEqual(first.Face.Number, G.Number); Wait(.6f); Assert.AreEqual(slaps + 1, d.Slaps, "落桌有一声");
            Assert.AreSame(t.Table.PlayPile, CardOf(0, first).parent); Assert.AreSame(t.Table.SeatRoot(1), t.GetComponentsInChildren<Transform>().First(x => x.name == "TurnGlow").parent);
            Drag(m.Hand[0]); Assert.AreEqual(1, m.Played.Count, "没轮到，拖上去也退回来"); Assert.AreEqual(6, m.Hand.Count); Wait(1);
            for (int i = 0; i < 60 && !(d.MyTurn && G.CanPlay(0) && G.Number > 0 && m.Hand.Any(c => !G.Fits(c.Face.Number)) && m.Hand.Any(c => c.Face.Kind == CardKind.Normal && G.Fits(0, c))); i++) Auto(); Assert.IsTrue(d.MyTurn); Wait(1.5f); var bad = m.Hand.First(c => !G.Fits(c.Face.Number) && G.MayPlay(0, c)); var good = m.Hand.First(c => c.Face.Kind == CardKind.Normal && G.Fits(0, c));
            Assert.Less(Tint(bad).r, .6f, "不能出的压暗"); Assert.AreEqual(1, Tint(good).r, .01f); int left = m.Hand.Count; Drag(bad); Assert.AreEqual(left, m.Hand.Count, "数字不挨着，退回手里"); StringAssert.Contains("只能接", m.TopText()); Assert.IsTrue(d.MyTurn); Wait(.6f); Tap(Key.E); Assert.AreEqual(left, m.Hand.Count, "有能出的不能摸"); Assert.IsTrue(Seen("Ask"));
            Drag(good); Assert.AreEqual(left - 1, m.Hand.Count); Assert.AreEqual(1, G.Turn);
        }
        /// <summary>轮到谁就替谁打一张或摸一张。</summary>
        void Auto() { int s = G.Turn; var m = H(s).Model; var c = m.Hand.FirstOrDefault(x => G.Fits(s, x)); if (c != null && m.Hand.Count > 1) m.PlayNow(c, m.Now); else if (c == null) G.Draw(s); Wait(.45f); for (int i = 0; i < 300 && G.Busy != null; i++) Wait(.1f); }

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
        /// <summary>开好一桌，from 号手里有这种牌，已经打出来了。</summary>
        CardItem Trick(CardKind kind, int from, int me, int seats = 4)
        {
            for (int seed = 1; ; seed++) { Sit(seats, me, seed); Open(from); var m = H(from).Model; var c = m.Hand.FirstOrDefault(x => x.Face.Kind == kind); if (c == null) { Object.DestroyImmediate(t.gameObject); continue; } Wait(.5f); Assert.IsTrue(m.PlayNow(c, m.Now)); Wait(TrickTiming.Settle + .2f); return c; }
        }
        Text TextOf(string box) => d.GetComponentsInChildren<Transform>(true).First(q => q.name == box).GetComponentsInChildren<Text>(true).Last(x => x.text != "");
        [Test] public void Extra_CardsFlyOutOneByOne()
        {
            Trick(CardKind.Extra, 1, 0); Assert.IsTrue(Seen("Trick")); Assert.IsFalse(Seen("TrickPeople")); Assert.IsFalse(Seen("Turn")); int mine = H(0).Model.Hand.Count; Wait(TrickTiming.ExtraFirst + TrickTiming.ExtraEach * 2 - .5f); Assert.AreEqual(mine + 1, H(0).Model.Hand.Count); Wait(1.4f); Assert.IsFalse(Seen("Trick")); Assert.AreEqual(2, G.Turn); Assert.IsTrue(Seen("Turn"));
        }
        [Test] public void Draw_ChooseWithTheMouse([Values(0, 2)] int me)
        {
            Trick(CardKind.Draw, me, me); Assert.IsTrue(d.View.Trick.Choosing); Assert.IsTrue(Seen("Trick")); Assert.IsTrue(Seen("TrickPeople")); Assert.IsFalse(Seen("TrickCards")); int who = t.Sheriff.Others[1]; Assert.IsTrue(t.Sheriff.View.OnScreen(who, out var mid, out _)); Vector2 at = t.Cam.Camera.ViewportToScreenPoint(mid);
            Move(at, false); Assert.AreEqual(who, d.View.Trick.Hover); Wait(.4f); Assert.IsTrue(Seen("TrickRing")); Assert.IsTrue(H(me).PointAt.HasValue, "手也伸出去指着"); Assert.AreEqual(-1, G.Trick.Target); Move(at, true); Assert.AreEqual(who, G.Trick.Target); Move(at, false); Assert.IsFalse(Seen("TrickPeople"));
            var c = H(me).Model.Hand[1]; var from = H(me).Fan.PoseOf(c).position; Assert.IsTrue(G.Pick(who, c.Id)); Frame(); Frame(); Assert.Less(Vector3.Distance(from, H(who).Fan.PoseOf(c).position), .03f, "从给牌的人手里起飞"); Assert.IsFalse(H(me).Fan.Root.GetComponentsInChildren<Transform>(true).Any(x => x.name == "Card_" + c.Face.ArtName && x.gameObject.activeInHierarchy && Vector3.Distance(x.position, from) < .02f && !H(me).Model.Hand.Any(y => y.Face.ArtName == c.Face.ArtName)), "自己牌扇里没有了");
            StringAssert.Contains(c.Face.DisplayName, TextOf("Trick").text); Wait(1.4f); Assert.Less(Vector3.Distance(H(who).Fan.PoseOf(c).position, H(who).Fan.Root.position), .22f, "飞进他手里"); Wait(TrickTiming.ShowSeconds - 1.2f); Assert.IsFalse(Seen("Trick")); Assert.AreEqual(G.After(me), G.Turn);
        }
        [Test] public void Draw_PickFromTheRow([Values(false, true)] bool byKey)
        {
            Trick(CardKind.Draw, 1, 0); Assert.IsFalse(d.View.Trick.Choosing); Assert.IsFalse(Seen("TrickPeople"), "不是我出的，不用我选"); Assert.IsTrue(G.Choose(1, 0)); Wait(.3f); Assert.IsTrue(d.View.Trick.Picking); Assert.IsTrue(Seen("TrickCards")); var his = H(1).Model.Hand; var backs = d.GetComponentsInChildren<Transform>().Where(x => x.name.StartsWith("PickCard")).ToList(); Assert.AreEqual(his.Count, backs.Count); int had = H(0).Model.Hand.Count; var c = his[2];
            if (byKey) Tap(Key.Digit3); else { Canvas.ForceUpdateCanvases(); var r = (RectTransform)backs[2]; var p = On(r.TransformPoint(r.rect.center)); Move(p, false); Assert.AreEqual(2, d.View.Trick.Hover); Move(p, true); Move(p, false); }
            Assert.AreEqual(had + 1, H(0).Model.Hand.Count); Assert.AreSame(c, H(0).Model.Hand.Last()); Assert.IsFalse(Seen("TrickCards")); StringAssert.Contains(c.Face.DisplayName, TextOf("Trick").text); Wait(1.4f); Assert.Less(Vector3.Distance(H(0).Fan.PoseOf(c).position, H(0).Fan.Root.position), .22f);
        }
        /// <summary>别人打了贴牌，不用轮到自己：同数字的亮着，拖上去就贴住，从自己的下家接着出。</summary>
        [Test] public void Stick_DragTheSameNumber_OutOfTurn([Values(0, 2)] int me)
        {
            var c = Trick(CardKind.Stick, 1, me); int n = c.Face.Number; var m = H(me).Model; Assert.IsTrue(Seen("Trick")); Assert.IsFalse(Seen("Turn")); Assert.IsTrue(G.Sticking);
            foreach (var x in m.Hand.Where(x => x.Face.Number == n).ToList()) { m.Give(x); H(3).Model.Receive(x); } Wait(.3f); string All() => string.Join("|", d.GetComponentsInChildren<Text>().Select(x => x.text)); StringAssert.Contains("打出了贴牌", All()); Assert.AreEqual(1, Tint(m.Hand[0]).r, .01f, "贴不了就不压暗");
            var give = H(3).Model.Hand.Concat(t.Pile.Cards).First(x => x.Face.Number == n && x.Face.Kind == CardKind.Normal); if (H(3).Model.Hand.Contains(give)) H(3).Model.Give(give); m.Receive(give); Wait(.9f); StringAssert.Contains("你有 " + n + "，快贴", All()); var bad = m.Hand.First(x => x.Face.Number != n); Assert.Less(Tint(bad).r, .6f, "贴不了的压暗"); Assert.AreEqual(1, Tint(give).r, .01f);
            Drag(give); Assert.AreEqual(me, G.Sticker); Assert.AreEqual(G.After(me), G.Turn); Assert.IsFalse(Seen("Trick")); Wait(.4f); Assert.IsTrue(Seen("Turn")); StringAssert.Contains("你贴上了 " + n, All()); Assert.AreEqual("Card_" + give.Face.ArtName, t.Table.PlayPile.GetChild(t.Table.PlayPile.childCount - 1).name);
        }
        /// <summary>只剩一张牌：头顶红牌子，谁都看得到；两张不标；藏牌动作没做完之前不标，免得当场露馅；头不在画面里就贴着画面边、写上是谁。</summary>
        [Test] public void LastCard_RedSign([Values(4, 5, 6)] int seats)
        {
            Sit(seats); Open(1); Wait(.3f); var v = d.View; RectTransform Sign(int s) => d.GetComponentsInChildren<RectTransform>(true).First(x => x.name == "Last" + s); void Keep(int s, int n) { var m = H(s).Model; int to = (s + 1) % seats; while (m.Hand.Count > n) { var c = m.Hand[0]; m.Give(c); H(to).Model.Receive(c); } }
            for (int s = 0; s < seats; s++) Assert.IsFalse(Seen("Last" + s)); for (int s = 0; s < seats; s++)
            {
                Keep(s, 2); Wait(.1f); Assert.IsFalse(Seen("Last" + s), "两张不标"); if (s != t.Sheriff.Game.Sheriff) { var m = H(s).Model; m.BeginTouch(m.Hand[0].Id, m.Now); m.EndTouch(false, m.Now); if (m.Press(HandAction.TouchChin, true, m.Now)) { Wait(.8f); Assert.IsFalse(v.LastOf(s), "牌还没藏好"); m.CancelAll(m.Now); Wait(.3f); } }
                Keep(s, 1); Wait(.6f); Assert.IsTrue(Seen("Last" + s)); var r = Sign(s); Assert.That(r.anchorMin.x, Is.InRange(.04f, .96f)); Assert.That(r.anchorMin.y, Is.InRange(0, .86f)); var say = r.GetComponentInChildren<UnityEngine.UI.Text>().text; StringAssert.Contains("只剩 1 张", say); if (s == 0) StringAssert.StartsWith("你", say); else if (r.sizeDelta.x > 200) StringAssert.StartsWith(t.Sheriff.ShortOf(s), say);
                var body = r.GetComponent<UnityEngine.UI.Graphic>().color; Assert.Greater(body.r, body.g * 1.6f, "是红的");
                Keep((s + 1) % seats, 7);
            }
        }
        /// <summary>平民的私账：压暗、拖不出去；只剩它时摸一张，牌面上多一个红章，就能打了。</summary>
        [Test] public void Ledger_DimThenStamped()
        {
            for (int seed = 1; ; seed++)
            {
                Sit(4, 0, seed); Open(3); var m = H(0).Model; var c = m.Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger); var open = H(3).Model.Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Normal && c != null && RoundGame.Beside(x.Face.Number, c.Face.Number)); if (open == null) { Object.DestroyImmediate(t.gameObject); continue; }
                Assert.IsTrue(H(3).Model.PlayNow(open, H(3).Model.Now)); Wait(1.6f); Assert.IsTrue(d.MyTurn); int n = m.Hand.Count; Drag(c); Assert.AreEqual(n, m.Hand.Count); StringAssert.Contains("只有警长", m.TopText()); foreach (var x in m.Hand.ToList()) if (x != c) { m.Give(x); H(2).Model.Receive(x); } Wait(.4f);
                StringAssert.Contains("盖章", TextOf("Ask").text); Tap(Key.E); Assert.IsTrue(c.Stamped); Wait(1.2f); Assert.IsTrue(CardOf(0, c).Find("Seal").gameObject.activeSelf); return;
            }
        }
        /// <summary>打出的牌立在自己右前方的牌架上：不管坐哪里，最上面那张都正着、够大、没歪到看不清，也不挡别人的手和自己的牌。</summary>
        [Test] public void Stand_ShowsTheNewestCardToMe([Values(4, 5, 6)] int seats, [Values(0, 2)] int me)
        {
            Sit(seats, me); Open(1); Wait(.3f); var cam = t.Cam.Camera; Vector2 V(Vector3 w) => cam.WorldToViewportPoint(w); int seen = 0;
            for (int i = 0; i < 8; i++)
            {
                int played = G.Table.Count; Auto(); if (G.Table.Count == played) continue; seen++; Wait(.3f); var top = t.Table.PlayPile.GetChild(t.Table.PlayPile.childCount - 1); Assert.AreEqual("Card_" + G.Table.Last().Face.ArtName, top.name); Vector3 X = new Vector3(SeatMetrics.CardWidth / 2, 0, 0), Y = new Vector3(0, SeatMetrics.CardHeight / 2, 0);
                var mid = V(top.position); var right = V(top.TransformPoint(X)); var up = V(top.TransformPoint(Y)); Assert.Greater(right.x - mid.x, .045f, "够大，字是正着的"); Assert.Greater(up.y - mid.y, .09f); Assert.Less(Mathf.Abs(up.x - mid.x), .03f, "没歪"); Assert.Less(Vector3.Angle(top.forward, top.position - cam.transform.position), 32, "基本朝着我");
                foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 }) { var p = V(top.TransformPoint(X * sx + Y * sy)); Assert.That(p.x, Is.InRange(.02f, .98f)); Assert.That(p.y, Is.InRange(.02f, .98f)); }
                var box = Rect.MinMaxRect(mid.x - (right.x - mid.x), mid.y - (up.y - mid.y), right.x, up.y); foreach (int s in G.Seats) if (s != me) Assert.IsFalse(box.Contains(V(H(s).Fan.Root.position)), "挡住座位 " + s + " 的手了"); foreach (var c in H(me).Model.Hand) Assert.IsFalse(box.Contains(V(H(me).Fan.PoseOf(c).position)), "和自己的牌叠在一起了");
            }
            Assert.Greater(seen, 3);
        }
        [Test] public void OthersCards_StayHidden_UntilPlayed()
        {
            Sit(4); Open(2); Wait(.5f); var c = H(2).Model.Hand[2]; Assert.IsFalse(H(2).Fan.Root.GetComponentsInChildren<Transform>().Any(x => x.name.StartsWith("Card_")), "没打出来的连名字都不带牌面"); Assert.IsTrue(H(2).Model.PlayNow(c, H(2).Model.Now)); Wait(.6f);
            var shown = t.Table.PlayPile.GetChild(t.Table.PlayPile.childCount - 1); Assert.AreEqual("Card_" + c.Face.ArtName, shown.name); Assert.AreSame(CardArt.Front(c.Face), shown.GetComponent<MeshRenderer>().sharedMaterials[0].GetTexture("_BaseMap")); Assert.Less(Vector3.Angle(shown.forward, -t.Table.PlayPile.up), 1, "正面朝外");
        }

        [Test] public void Menu_And_Whistle_StopTheClock()
        {
            Sit(4); Open(0); Wait(.5f); float left = G.Left; d.InputBlocked = true; t.Sheriff.InputBlocked = true; Wait(2); Assert.AreEqual(left, G.Left); d.InputBlocked = false; t.Sheriff.InputBlocked = false; Wait(.2f); Assert.Less(G.Left, left); Assert.IsTrue(Seen("Turn"));
            left = G.Left; Tap(Key.F); Assert.AreEqual(SheriffPhase.Shout, t.Sheriff.Game.Phase, "开打以后警长能吹哨"); Assert.IsFalse(Seen("Turn"), "抓人时收起来"); Wait(3); Assert.AreEqual(left, G.Left, .002f);
        }

        /// <summary>全桌都是陪练在打，本人用规则代出，从头打到有人赢，再到结算。</summary>
        [Test] public void WholeGame_ToTheResult([Values(4, 6)] int seats)
        {
            Sit(seats, 0, 11, true); int guard = 0; var backs = new HashSet<string>(); while (G.Phase != RoundPhase.Over && guard++ < 60 * 60 * 12) { if (G.Phase == RoundPhase.Roles && G.SlotOf(0) < 0) G.TakeAnyRole(0); if (d.MyTurn && G.Clock > .8f && !d.Paused) { var m = H(0).Model; var c = m.Hand.FirstOrDefault(x => G.Fits(0, x)); if (c != null) m.PlayNow(c, m.Now); else G.Draw(0); } if (d.View.Trick.Choosing) G.Choose(0, 1); if (d.View.Trick.Picking) G.Pick(0, G.Hands(G.Trick.From).Hand[0].Id); Frame(); }
            Assert.AreEqual(RoundPhase.Over, G.Phase); int all = t.Pile.Count + t.Hands.Sum(h => ((HandsController)h).Model.Total); Assert.AreEqual(90, all); Wait(.6f); Assert.IsTrue(Seen("Ribbon")); Assert.AreEqual(G.Table.Count, t.Table.PlayPile.childCount, "打出的牌都在桌上"); Assert.IsNull(result); foreach (Transform c in t.Table.PlayPile) Assert.Less(c.localPosition.y * t.Table.PlayPile.localScale.y, .045f, "弃牌堆不会太厚");
            Assert.IsTrue(Seen("Party"), "写着自由活动还有几秒"); act = false; d.AutoPlay = false; foreach (HandsController h in t.Hands) h.AutoPerform = false; Wait(1.4f); Tap(Key.Space); Assert.IsNull(result, "不能一按就走");
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W)); Wait(.8f); Assert.IsTrue(H(0).Model.IsSmoking, "自由活动时照样能抽烟"); InputSystem.QueueStateEvent(kb, new KeyboardState()); Wait(1.6f); Assert.IsNull(result, "还没到 5 秒"); Wait(.8f); Assert.IsNotNull(result, "5 秒到，自动去结算"); Assert.AreEqual(G.Winner == 0, result.Won); Assert.IsNotEmpty(result.Winner);
        }
    }
}
