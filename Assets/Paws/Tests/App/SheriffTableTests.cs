using System;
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
    /// <summary>整张牌桌摆出来，用虚拟键鼠按 F、指人，看画面和手有没有跟上。</summary>
    public class SheriffTableTests
    {
        const string EditModeKeys = "RUN_PLAYER_UPDATES_IN_EDIT_MODE"; const float Dt = 1f / 60;
        Keyboard kb; Mouse mouse; TableScene t; SheriffDirector d; Vector2 at;

        [SetUp] public void Up() { PawsBootstrap.Register(); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, true); kb = InputSystem.AddDevice<Keyboard>("TestKeys"); mouse = InputSystem.AddDevice<Mouse>("TestMouse"); at = new Vector2(-50, -50); }
        [TearDown] public void Down() { InputSystem.RemoveDevice(kb); InputSystem.RemoveDevice(mouse); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, false); if (t != null) Object.DestroyImmediate(t.gameObject); }

        void Sit(int seats, int sheriff = -1, int me = 0) { t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats, me); s.SheriffSeat = sheriff; t.Build(s); t.Cam.Camera.aspect = 16f / 9; d = t.Sheriff; Assert.IsNotNull(d); foreach (HandsController h in t.Hands) h.AutoPerform = false; Frame(); }
        HandsController H(int seat) => (HandsController)t.Hands[seat];
        void Frame() { InputSystem.Update(); kb.MakeCurrent(); mouse.MakeCurrent(); d.Read(kb, mouse); d.Advance(Dt); foreach (HandsController h in t.Hands) { h.ReadInput(); h.Advance(Dt); } d.View.Refresh(Dt); }
        void Wait(float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) Frame(); }
        void Tap(Key k) { InputSystem.QueueStateEvent(kb, new KeyboardState(k)); Frame(); InputSystem.QueueStateEvent(kb, new KeyboardState()); Frame(); }
        void Point(Vector2 p, bool down) { at = p; InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); Frame(); }
        void Hide(int seat) { var m = H(seat).Model; m.BeginTouch(m.Hand[3].Id, m.Now); m.EndTouch(false, m.Now); Assert.IsTrue(m.Press(HandAction.TouchChin, true, m.Now)); }
        bool Seen(string name) { var x = d.GetComponentsInChildren<Transform>(true).First(q => q.name == name); return x.gameObject.activeInHierarchy; }
        bool Panel => H(d.Others[0] == 0 ? 1 : 0).GetComponentsInChildren<Canvas>().Length > 0;

        [Test] public void SpaceThenClick_CatchesTheHider([Values(4, 5, 6)] int seats)
        {
            Sit(seats); int who = d.Others.First(s => d.View.OnScreen(s, out var m, out _) && m.x > .1f && m.x < .9f); Hide(who); Wait(1.2f); Assert.IsTrue(Seen("Tag")); Assert.IsTrue(Panel);
            Tap(Key.F); Assert.AreEqual(SheriffPhase.Shout, d.Game.Phase); Assert.IsTrue(Seen("Splash")); Wait(.5f); Assert.IsFalse(Panel, "叫停时不显示按键面板"); foreach (HandsController h in t.Hands) Assert.AreEqual(HandAction.None, h.Model.Paw.Action);
            Wait(.8f); Assert.AreEqual(SheriffPhase.Pointing, d.Game.Phase); Assert.IsTrue(Seen("Point")); Assert.IsFalse(Seen("Splash")); Assert.IsFalse(Seen("Ring"));
            d.View.OnScreen(who, out var mid, out var size); var cam = t.Cam.Camera; Point(cam.ViewportToScreenPoint(mid), false); Assert.AreEqual(who, d.Game.Aim); Assert.IsTrue(Seen("Ring")); Point(cam.ViewportToScreenPoint(mid - new Vector2(0, size.y * .5f)), false); Assert.AreEqual(who, d.Game.Aim);
            Wait(.5f); Pointed(who); Point(at, true); Point(at, false); Assert.AreEqual(SheriffVerdict.Right, d.Game.Verdict); Assert.IsTrue(Seen("Verdict")); Assert.AreEqual(1, d.CaughtRight);
            Wait(SheriffTiming.VerdictSeconds + .1f); Assert.AreEqual(SheriffPhase.Passing, d.Game.Phase); Assert.IsFalse(Seen("Ring")); Assert.IsFalse(Panel); Assert.AreEqual(0, d.Game.Sheriff, "别上去以前还是老警长"); Wait(SheriffTiming.PassSeconds); Assert.AreEqual(SheriffPhase.Watching, d.Game.Phase); Assert.IsTrue(Panel); var p = H(0).Setup.Rig.Arm(HandSide.Right).Fingers[0]; Assert.AreEqual(Vector3.one, p.localScale, "食指缩回来");
            Assert.AreEqual(who, d.Game.Sheriff, "警徽交给被抓的人"); Wears(who); Tap(Key.F); Assert.AreEqual(SheriffPhase.Watching, d.Game.Phase, "交出去就不能再吹哨");
        }

        /// <summary>警长的食指真的朝着那个人，手臂不穿过自己的头。</summary>
        void Pointed(int who)
        {
            var c = H(d.Game.Sheriff); if (c.Setup.IsLocal) c.ShowPublic(true); var rig = c.Setup.Rig; var goal = d.RootOf(who).TransformPoint(new Vector3(0, 1.10f, .06f)); var arm = rig.Arm(HandSide.Right);
            Assert.Less(Vector3.Angle(arm.Palm.forward, goal - arm.Palm.position), 4f, "手指的方向"); Assert.Greater(Vector3.Distance(arm.Palm.position, rig.Head.position), .28f); if (!c.Setup.IsLocal) return;
            c.ShowPublic(false); var v = t.Cam.Camera.WorldToViewportPoint(arm.Palm.position); Assert.That(v.x, Is.InRange(.02f, .98f), "自己看得到指人的手"); Assert.That(v.y, Is.InRange(0f, 1f)); Assert.Less(Vector3.Angle(arm.Palm.forward, goal - arm.Palm.position), 4f, "自己眼里也指得准");
        }
        [Test] public void EveryPair_IsPointedAt([Values(4, 5, 6)] int seats)
        {
            Sit(seats); for (int s = 0; s < seats; s++) for (int w = 0; w < seats; w++)
                {
                    if (s == w) continue; while (d.Game.Phase != SheriffPhase.Watching || d.Game.Cooldown > 0) d.Game.Step(.5f); d.Appoint(s); d.Game.Blow(s); d.Game.Step(2); for (int i = 0; i < 45; i++) { d.Game.AimAt(w); foreach (HandsController h in t.Hands) { h.PointAt = h.Setup.Seat == s ? d.RootOf(w).TransformPoint(new Vector3(0, 1.10f, .06f)) : (Vector3?)null; h.Advance(Dt); } } Pointed(w); d.Game.Accuse(w);
                }
        }

        [Test] public void NumberKeys_GoFromLeftToRight([Values(4, 5, 6)] int seats, [Values(0, 2)] int me)
        {
            Sit(seats, -1, me); Assert.AreEqual(seats - 1, d.Others.Count); var root = d.RootOf(me); float last = -180; foreach (int s in d.Others) { var p = root.InverseTransformPoint(d.RootOf(s).position); float a = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; Assert.Greater(a, last); last = a; }
            Tap(Key.F); Wait(SheriffTiming.ShoutSeconds + .1f); Tap((Key)((int)Key.Digit1 + seats - 2)); Assert.AreEqual(d.Others.Last(), d.Game.Target); Assert.AreEqual(SheriffVerdict.Wrong, d.Game.Verdict); Assert.AreEqual(1, d.CaughtWrong);
        }

        [Test] public void Wrong_FliesACardFromThePile([Values(4, 5, 6)] int seats, [Values(false, true)] bool mine)
        {
            Sit(seats, mine ? -1 : 2); int s = d.Game.Sheriff, left = 90 - seats * 7; string All() => string.Join("|", d.GetComponentsInChildren<UnityEngine.UI.Text>().Select(x => x.text)); Assert.AreEqual(left, t.Pile.Count); float high = t.PileView.Top.position.y;
            d.Game.Blow(s); Wait(SheriffTiming.ShoutSeconds + .05f); d.Game.Accuse(mine ? d.Others[0] : 0); t.PileView.Refresh(); Frame(); Assert.AreEqual(8, H(s).Model.Hand.Count); Assert.AreEqual(left - 1, t.Pile.Count); Assert.Less(t.PileView.Top.position.y, high); StringAssert.Contains(mine ? "罚你摸 1 张牌" : "警长罚摸 1 张牌", All());
            var card = H(s).Model.Hand[7]; Assert.Less(Vector3.Distance(H(s).Fan.PoseOf(card).position, t.PileView.Top.position), .002f, "先停在牌堆上"); Wait(1.75f); Assert.AreEqual(SheriffPhase.Verdict, d.Game.Phase, "判完之前就到手"); Assert.Less(Vector3.Distance(H(s).Fan.PoseOf(card).position, H(s).Fan.PoseOf(H(s).Model.Hand[6]).position), .04f);
            Assert.AreEqual(mine, H(s).Fan.Root.GetComponentsInChildren<Transform>().Any(x => x.name == "Card_" + card.Face.ArtName), "别人的牌连名字都不带牌面"); H(s).ResetHands(); Wait(.1f); Assert.AreEqual(7, H(s).Model.Hand.Count); Assert.AreEqual(left, t.Pile.Count); Assert.AreEqual(7, H(s).Fan.Root.Cast<Transform>().Count(x => x.gameObject.activeSelf), "还回去的牌不留在手上");
        }
        [Test] public void DrawPile_StandsClear([Values(4, 5, 6)] int seats)
        {
            Sit(seats); var mine = t.PileView.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }); Assert.That(mine.min.y, Is.InRange(.7215f, .7245f), "落在圆垫上"); Assert.Less(mine.size.y, .040f);
            for (int i = 0; i < seats; i++) foreach (var r in t.Table.SeatRoot(i).GetComponentsInChildren<Renderer>().Where(r => r.transform.IsChildOf(t.Table.SeatRoot(i).Find("NamePlate")) || r.name.StartsWith("Star") || r.name == "Rim")) Assert.IsFalse(r.bounds.Intersects(mine), "挡住了铭牌：" + r.name);
        }

        [Test] public void Menu_StopsTheClock_AndKeysDoNothing()
        {
            Sit(4); Tap(Key.F); Wait(SheriffTiming.ShoutSeconds + .1f); float left = d.Game.Left; d.InputBlocked = true; Wait(3); Tap(Key.Digit1); Assert.AreEqual(SheriffPhase.Pointing, d.Game.Phase); Assert.AreEqual(left, d.Game.Left); Assert.IsFalse(Seen("Point")); d.InputBlocked = false; Frame(); Assert.IsTrue(Seen("Point")); Tap(Key.Digit1); Assert.AreEqual(SheriffPhase.Verdict, d.Game.Phase);
        }
        [Test] public void KeyThatClosedTheMenu_DoesNotBlow() { Sit(4); d.InputBlocked = true; Frame(); d.InputBlocked = false; Tap(Key.F); Assert.AreEqual(SheriffPhase.Watching, d.Game.Phase); Tap(Key.F); Assert.AreEqual(SheriffPhase.Shout, d.Game.Phase); }

        [Test] public void OrdinaryPlayer_CannotBlow_ButSeesItAll()
        {
            Sit(4, 2); Tap(Key.F); Assert.AreEqual(SheriffPhase.Watching, d.Game.Phase); Hide(0); Wait(1.2f); d.Game.Blow(2); Frame(); Assert.IsTrue(Seen("Splash")); Assert.IsTrue(H(0).Model.Frozen); Wait(1.3f); Tap(Key.Digit1); Assert.AreEqual(SheriffPhase.Pointing, d.Game.Phase, "不是警长，按数字键没用");
            for (int i = 0; i < 300 && d.Game.Phase == SheriffPhase.Pointing; i++) Frame(); Assert.AreEqual(SheriffPhase.Verdict, d.Game.Phase, "陪练警长自己会指"); Assert.AreEqual(0, d.CaughtRight + d.CaughtWrong);
        }
        [Test] public void PointedAtMe_SaysSo()
        {
            Sit(4, 2); d.Game.Blow(2); d.Game.Step(2); string Tip() => d.GetComponentsInChildren<UnityEngine.UI.Text>().First(x => x.text.Contains("橘猫")).text;
            d.View.Refresh(Dt); StringAssert.Contains("正在指人", Tip()); d.Game.AimAt(0); d.View.Refresh(Dt); StringAssert.Contains("正指着你", Tip()); d.Game.AimAt(1); d.View.Refresh(Dt); StringAssert.Contains("正在指人", Tip());
        }
        /// <summary>警徽在他胸口，光环在他头顶。</summary>
        void Wears(int seat)
        {
            var rig = H(seat).Setup.Rig; Assert.AreSame(rig.Anchor(RigAnchor.Badge), d.Badge.Star.parent); Assert.AreSame(rig.Anchor(RigAnchor.Halo), d.Badge.Halo.parent); Assert.Less(d.Badge.Star.localPosition.magnitude, 1e-4f); Assert.AreEqual(1, t.GetComponentsInChildren<Transform>().Count(x => x.name == "SheriffBadge")); Assert.AreEqual(1, t.GetComponentsInChildren<Transform>().Count(x => x.name == "SheriffHalo"));
            var at = rig.Root.InverseTransformPoint(d.Badge.Star.position); Assert.That(at.y, Is.InRange(.88f, 1.0f), "在胸口"); Assert.Greater(at.z, .06f, "在身体前面"); var up = rig.Head.InverseTransformPoint(d.Badge.Halo.position); Assert.Greater(up.y, .12f, "在头顶上面"); Assert.Less(new Vector2(up.x, up.z).magnitude, .05f);
        }
        [Test] public void Badge_OnTheSheriffsChest_AndHalo() { Sit(5); Wears(0); Wait(1); Tap(Key.F2); Assert.AreEqual(1, d.Game.Sheriff); Wears(1); Wait(1); Wears(1); Assert.Less(Vector3.Distance(d.Badge.Halo.localScale, Vector3.one), .02f, "弹完就停在原来大小"); Tap(Key.F2); Assert.AreEqual(0, d.Game.Sheriff, "再按一下要回来"); Wears(0); }
        /// <summary>戴着警徽的动物先被拆掉（换桌、退出时会有几帧这样），不能报错；再换一位警长，警徽重新出现。</summary>
        [Test] public void Badge_SurvivesTheAnimalGoingAway()
        {
            Sit(4); Wears(0); Wait(.5f); Object.DestroyImmediate(H(0).Setup.Rig.Root.gameObject); for (int i = 0; i < 5; i++) d.MoveBadge(Dt); d.Badge.Show(false); d.Badge.Show(true); d.Badge.PlaceAt(0); d.MoveBadge(Dt); Assert.IsTrue(d.Badge.Star == null); d.Badge.PlaceAt(2); d.MoveBadge(Dt); Assert.AreSame(H(2).Setup.Rig.Anchor(RigAnchor.Badge), d.Badge.Star.parent); Assert.AreSame(H(2).Setup.Rig.Anchor(RigAnchor.Halo), d.Badge.Halo.parent);
        }
        /// <summary>交接：手摸到自己胸口，警徽跟着手走，指尖碰到对方胸口，别好了手再收回来。一路上警徽不跳。</summary>
        [Test] public void Badge_IsHandedOver([Values(0, 1, 2)] int from, [Values(0, 2, 3)] int to)
        {
            if (from == to) return; Sit(4, from); Hide(to); Wait(1.2f); d.Game.Blow(from); Wait(SheriffTiming.ShoutSeconds + .1f); d.Game.Accuse(to); Assert.AreEqual(SheriffVerdict.Right, d.Game.Verdict); Wait(SheriffTiming.VerdictSeconds - .1f); Wears(from); while (d.Game.Phase != SheriffPhase.Passing) Frame();
            var hand = H(from); Vector3 Tip() => hand.Fingertips; float worst = 0, near = 9, reach = 9; var was = d.Badge.Star.position; int frames = 0; bool worn = false;
            while (d.Game.Phase == SheriffPhase.Passing)
            {
                Frame(); float c = d.Game.Clock; if (d.Game.Phase != SheriffPhase.Passing) break; frames++; var now = d.Badge.Star.position; worst = Mathf.Max(worst, Vector3.Distance(now, was)); was = now; foreach (HandsController h in t.Hands) Assert.IsTrue(h.Model.Frozen);
                if (c < HandsTuning.BadgeLift) near = Mathf.Min(near, Vector3.Distance(Tip(), d.Badge.Chest(from).position)); if (c > HandsTuning.BadgeLift && c < HandsTuning.BadgeReach) Assert.Less(Vector3.Distance(now, Tip()), to == 0 ? .075f : .012f, "拿在手里");
                if (to != 0) reach = Mathf.Min(reach, Vector3.Distance(Tip(), d.Badge.Chest(to).position)); else reach = Mathf.Min(reach, Vector3.Distance(Tip(), t.Cam.Camera.transform.TransformPoint(HandsTuning.BadgeShown))); if (c > HandsTuning.BadgePin + .05f) { worn = true; Wears(to); }
            }
            Assert.IsTrue(worn); Assert.Greater(frames, 120); Assert.Less(near, .05f, "手摸到自己的警徽"); Assert.Less(reach, .05f, "指尖碰到对方胸口"); Assert.Less(worst, .14f, "一帧里没有跳过去"); Assert.AreEqual(to, d.Game.Sheriff); Wears(to); Assert.IsNull(hand.Handing); Wait(.3f); Assert.AreEqual(Vector3.one, hand.Setup.Rig.Arm(HandSide.Right).Elbow.localScale, "手缩回原来的长度"); foreach (HandsController h in t.Hands) Assert.IsFalse(h.Model.Frozen);
        }
        /// <summary>别人看哪边，他的头和眼睛就真的朝着哪边：鼠标指着谁，就对着谁的脸。菜单打开时停在原处。</summary>
        [Test] public void Heads_FaceWhatPeopleLookAt([Values(4, 5, 6)] int seats)
        {
            Sit(seats); var view = (Paws.World.SeatCameraView)t.Cam; var other = H(1); other.Setup.Remote = true; var head = other.Setup.Rig.Head; var life = other.Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(); var seat = t.Table.SeatRoot(1); float widest = 0;
            for (int to = 0; to < seats; to++)
            {
                if (to == 1) continue; var goal = t.Table.SeatRoot(to).TransformPoint(SeatMetrics.HeadCenter); var me = t.Table.SeatRoot(0); var same = me.TransformPoint(seat.InverseTransformPoint(goal));   // 让 1 号位的人去看 to：先换算成坐在 0 号位的人该看哪里
                float x = 0, y = 0; for (int k = 0; k < 300; k++) { var v = t.Cam.Camera.WorldToViewportPoint(same); if (v.z < 0) v = new Vector3(same.x > 0 ? 1 : 0, .5f, 1); x += (Mathf.Clamp(v.x * 2 - 1, -1, 1) - x) * .15f; y += (Mathf.Clamp(v.y * 2 - 1, -1, 1) - y) * .15f; view.LookNow(x, y); }   // 鼠标一直追着那张脸，直到停住
                var want = Quaternion.LookRotation(same - t.Cam.Camera.transform.position).eulerAngles; float yaw = Mathf.DeltaAngle(0, (Quaternion.Inverse(me.rotation) * Quaternion.Euler(want)).eulerAngles.y); Assert.AreEqual(yaw, view.Gaze.x, 3f, "鼠标指着他的脸，就是在看他");
                other.Seen = new SeatPose { Person = true, Eyes = true, Yaw = view.Gaze.x, Pitch = view.Gaze.y }; for (int i = 0; i < 90; i++) { life.Advance(Dt); other.Advance(Dt); }
                float turned = Mathf.DeltaAngle(0, (Quaternion.Inverse(seat.rotation) * head.rotation).eulerAngles.y); Assert.AreEqual(yaw * .74f, turned, 6f, $"头朝着 {to} 号位"); widest = Mathf.Max(widest, Mathf.Abs(turned)); Assert.AreEqual(yaw, turned + life.Gaze.x, 9f, "加上眼珠，正好对着他");
            }
            Assert.Greater(widest, 28f, "看旁边的人时，头转得一眼看得出来"); view.InputBlocked = true; var was = view.Gaze; view.Step(mouse, .1f); Assert.AreEqual(was, view.Gaze);
        }
        /// <summary>陪练警长盯着谁，头就转向谁；看出有人藏牌以后一直盯着他，直到吹哨。</summary>
        [Test] public void BotSheriff_StaresAtSomeone()
        {
            Sit(4, 2); var life = H(2).Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(); var stared = new System.Collections.Generic.HashSet<Transform>(); for (int i = 0; i < 1200; i++) { Frame(); if (life.Focus != null) stared.Add(life.Focus); }
            Assert.AreEqual(3, stared.Count, "三个人轮着看"); Assert.IsFalse(stared.Contains(H(2).Setup.Rig.Head)); for (int s = 0; s < 4; s++) if (s != 2) { var e = H(s).Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(true); if (e != null) Assert.IsNull(e.Focus, "只有警长在盯人"); }
        }
        [Test] public void Caught_MakesMeTheSheriff()
        {
            Sit(4, 2); Hide(0); Wait(1.2f); d.Game.Blow(2); d.Game.Step(2); d.Game.Accuse(0); d.View.Refresh(Dt); Assert.IsTrue(d.GetComponentsInChildren<UnityEngine.UI.Text>().Any(x => x.text.Contains("收回你手里，警徽归你"))); Wait(SheriffTiming.VerdictSeconds + .1f);
            Assert.AreEqual(SheriffPhase.Passing, d.Game.Phase); Assert.IsTrue(d.GetComponentsInChildren<UnityEngine.UI.Text>().Any(x => x.text == "你当警长了")); Wait(SheriffTiming.PassSeconds); Assert.AreEqual(0, d.Game.Sheriff); Assert.AreEqual(7, H(0).Model.Hand.Count); Tap(Key.F); Assert.AreEqual(SheriffPhase.Shout, d.Game.Phase, "接过警徽马上能吹哨");
        }

        /// <summary>背景音乐：长度、响度、左右声道、首尾接得上。</summary>
        [Test] public void Music_LoopsCleanly()
        {
            var c = Resources.Load<AudioClip>("Paws/Music/AfterHours"); Assert.IsNotNull(c); Assert.AreEqual(2, c.channels); Assert.That(c.length, Is.InRange(120f, 240f)); var raw = System.IO.File.ReadAllBytes(System.IO.Path.Combine(Application.dataPath, "Paws/Shared/Resources/Paws/Music/AfterHours.wav")); var s = new float[(raw.Length - 44) / 2]; for (int i = 0; i < s.Length; i++) s[i] = System.BitConverter.ToInt16(raw, 44 + i * 2) / 32768f; int rate = c.frequency; Assert.AreEqual(s.Length / 2f / rate, c.length, .05f); float Rms(int from, int n) { double a = 0; for (int i = from; i < from + n; i++) a += s[i] * s[i]; return (float)System.Math.Sqrt(a / n); }
            Assert.Less(s.Max(x => Mathf.Abs(x)), .97f, "不破音"); Assert.That(Rms(0, s.Length), Is.InRange(.07f, .16f), "不大不小"); int w = rate * 2; var each = Enumerable.Range(0, s.Length / w).Select(k => Rms(k * w, w)).ToList(); Assert.Greater(each.Min(), .015f, "中间没有断开"); Assert.Greater(Rms(s.Length - rate / 5 * 2, rate / 5 * 2), .02f, "结尾没有停下来，直接接回开头");
            float jump = 0; for (int i = 2; i < rate * 20; i++) jump = Mathf.Max(jump, Mathf.Abs(s[i] - s[i - 2])); for (int ch = 0; ch < 2; ch++) Assert.LessOrEqual(Mathf.Abs(s[ch] - s[s.Length - 2 + ch]), jump * 1.5f, "接缝没有啪的一声");
        }
        [Test] public void Bell_And_Slap_AreClean()
        {
            foreach (string n in new[] { "TableBell", "PawSlap", "ButtonPop" }) { var c = Resources.Load<AudioClip>("Paws/" + n); Assert.IsNotNull(c, n); var s = new float[c.samples * c.channels]; Assert.IsTrue(c.GetData(s, 0)); Assert.That(s.Max(x => Mathf.Abs(x)), Is.InRange(.5f, .95f)); Assert.Less(Mathf.Abs(s[0]), .02f); Assert.Less(Mathf.Abs(s[s.Length - 1]), .02f); int peak = System.Array.FindIndex(s, x => Mathf.Abs(x) > .4f); Assert.Less(peak / (float)c.frequency, .02f, n + " 一放就响，不能拖"); }
        }
        [Test] public void Whistle_SoundsLikeOne()
        {
            var c = Whistle.Clip; Assert.IsNotNull(c); Assert.AreEqual(1, c.channels); int rate = c.frequency; var s = new float[c.samples]; Assert.IsTrue(c.GetData(s, 0)); float peak = s.Max(x => Mathf.Abs(x));
            Assert.That(peak, Is.InRange(.5f, .9f), "不破音"); Assert.Less(Mathf.Abs(s[0]), .02f); Assert.Less(Mathf.Abs(s[s.Length - 1]), .02f, "头尾不能有啪的一声");
            // 一口气吹到底：每 20 毫秒量一次响度。小球会让它抖一点，这是制作人要的，但中间不能真的断
            int w = rate / 50; var all = Enumerable.Range(0, s.Length / w).Select(k => Mathf.Sqrt(s.Skip(k * w).Take(w).Average(x => x * x))).ToList(); float ends = (all.FindLastIndex(x => x > .1f) + 1) / 50f;
            Assert.That(ends, Is.InRange(.8f, 2f), "一声"); Assert.That(SheriffTiming.ShoutSeconds - ends, Is.InRange(0f, .35f), "哨声停了才轮到指人，也不能干等");
            var loud = all.Skip(2).Take((int)(ends * 50) - 10).ToList(); Assert.Greater(loud.Min() / loud.Max(), .7f, "中间断了"); Assert.Greater(loud.Average(), .4f, "不够响");
            Debug.Log($"PAWS 哨声 {ends:F2} 秒，响度 {loud.Min():F2}–{loud.Max():F2}，最响 {peak:F2}");
        }
    }
}
