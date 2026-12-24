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
    /// <summary>右键揍人：打到指着的那位脸上，青 3 秒，不碰牌；手忙、被叫停时打不了。</summary>
    public class PunchTests
    {
        const string EditModeKeys = "RUN_PLAYER_UPDATES_IN_EDIT_MODE"; const float Dt = 1f / 60;
        Keyboard kb; Mouse mouse; TableScene t; PunchDirector p;

        [SetUp] public void Up() { PawsBootstrap.Register(); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, true); kb = InputSystem.AddDevice<Keyboard>("TestKeys"); mouse = InputSystem.AddDevice<Mouse>("TestMouse"); }
        [TearDown] public void Down() { InputSystem.RemoveDevice(kb); InputSystem.RemoveDevice(mouse); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, false); if (t != null) Object.DestroyImmediate(t.gameObject); }

        void Sit(int seats, bool bots = false) { t = new GameObject("Table").AddComponent<TableScene>(); t.Build(TableSession.Default(seats)); t.Cam.Camera.aspect = 16f / 9; p = t.Punches; Assert.IsNotNull(p); foreach (HandsController h in t.Hands) h.AutoPerform = bots; Frame(); }
        HandsController H(int seat) => (HandsController)t.Hands[seat];
        IBruise Face(int seat) => t.Rigs[seat].Head.GetComponentInChildren<IBruise>(true);
        float Blue(int seat) => Mathf.Max(Face(seat).Left(-1), Face(seat).Left(1));
        void Frame() { InputSystem.Update(); kb.MakeCurrent(); mouse.MakeCurrent(); p.Read(mouse); t.Sheriff.Read(kb, mouse); t.Sheriff.Advance(Dt); p.Advance(Dt); foreach (HandsController h in t.Hands) { h.ReadInput(); h.Advance(Dt); } t.Sheriff.View.Refresh(Dt); p.Refresh(Dt); }
        void Wait(float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) Frame(); }
        void Keys(params Key[] k) { InputSystem.QueueStateEvent(kb, new KeyboardState(k)); Frame(); }
        void RightClick(Vector2 at) { foreach (bool down in new[] { false, true, false }) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Right, down)); Frame(); } }
        /// <summary>把头转到能看见这位，返回他在屏幕上的位置。</summary>
        Vector2 LookAt(int seat)
        {
            var look = (Paws.World.SeatCameraView)t.Cam; for (float x = 0; x <= 1; x += .1f) foreach (int s in new[] { 1, -1 }) { look.LookNow(x * s, 0); if (t.Sheriff.View.OnScreen(seat, out var mid, out _) && mid.x > .15f && mid.x < .85f) return t.Cam.Camera.ViewportToScreenPoint(mid); }
            Assert.Fail("看不见 " + seat); return default;
        }

        [Test] public void RightClick_BruisesTheOnePointedAt_ForThreeSeconds([Values(4, 5, 6)] int seats)
        {
            Sit(seats); for (int who = 1; who < seats; who++)
            {
                var at = LookAt(who); RightClick(at); Assert.AreEqual(who, H(0).Model.Paw.Target, "揍的是指着的那位"); Assert.AreEqual(0, Blue(who)); Wait(HandTiming.PunchHit - .05f); int n = p.Hits; float near = 9;
                for (int i = 0; i < 12; i++) { Frame(); var arm = t.Rigs[0].Arm(HandSide.Right); near = Mathf.Min(near, new[] { -1, 1 }.Min(s => Vector3.Distance(arm.Palm.position, Face(who).Spot(s)))); }
                Assert.AreEqual(n + 1 - (n == who ? 1 : 0), p.Hits); Assert.AreEqual(who, p.Hits, "只打中一次"); Assert.Greater(Blue(who), 2.5f); Assert.Less(near, .075f, "拳头真的到了 " + who + " 的脸上"); for (int s = 0; s < seats; s++) if (s != who) Assert.AreEqual(0, Blue(s), "别人不青");
                Wait(HandTiming.BruiseSeconds - .3f); Assert.IsFalse(H(0).Model.IsBusy); Assert.Greater(Blue(who), 0, "还没到 3 秒"); Wait(.4f); Assert.AreEqual(0, Blue(who), "3 秒以后没了");
                foreach (HandsController h in t.Hands) Assert.AreEqual(HandTiming.StartingCards, h.Model.Hand.Count, "不碰牌"); Assert.AreEqual(Vector3.one, t.Rigs[0].Arm(HandSide.Right).Elbow.localScale, "手臂变回原来的长短"); Assert.AreEqual(Vector3.one, t.Rigs[0].Arm(HandSide.Right).Wrist.localScale);
            }
        }
        [Test] public void Bruise_ColoursSkinAndFur_ThenLeavesNothing()
        {
            Sit(4); var shell = ((Component)Face(2)).transform; RightClick(LookAt(2)); Wait(.8f); var film = shell.Find("Bruise").GetComponent<MeshRenderer>(); Assert.IsTrue(film.enabled); var hair = shell.Find("Fur").GetComponent<Renderer>(); Assert.IsTrue(hair.HasPropertyBlock()); Wait(3); Assert.IsFalse(film.enabled); Assert.IsFalse(hair.HasPropertyBlock());
        }
        [Test] public void SecondPunch_GoesToTheOtherCheek() { Sit(4); var at = LookAt(2); RightClick(at); Wait(1.1f); RightClick(at); Wait(.5f); Assert.Greater(Face(2).Left(-1), 0); Assert.Greater(Face(2).Left(1), 0); }
        [Test] public void NoOneUnderTheMouse_NothingHappens() { Sit(4); LookAt(2); RightClick(new Vector2(4, 4)); Wait(.5f); Assert.AreEqual(0, p.Hits); StringAssert.Contains("移到一位玩家", H(0).Model.TopText()); }
        [Test] public void EmptyPawSmoking_PutsItDownFirst() { Sit(4); var at = LookAt(2); Keys(Key.W); Wait(.5f); Assert.IsTrue(H(0).Model.IsSmoking); RightClick(at); Keys(); Wait(.7f); Assert.AreEqual(1, p.Hits); }
        [Test] public void HidingOrStopped_CannotPunch()
        {
            Sit(4); var at = LookAt(2); H(0).Model.MayHide = null; var m = H(0).Model; m.BeginTouch(m.Hand[2].Id, m.Now); m.EndTouch(false, m.Now); Assert.IsTrue(m.Press(HandAction.TouchChin, true, m.Now)); p.Read(null); Assert.IsFalse(m.Punch(2, m.Now)); Assert.IsNotNull(m.Hiding, "藏着的牌还在藏"); m.Release(HandAction.TouchChin, true, m.Now); Wait(1);
            t.Sheriff.Game.Blow(t.Sheriff.Game.Sheriff); Frame(); RightClick(at); Wait(.4f); Assert.AreEqual(0, p.Hits, "吹哨以后不能揍人"); p.InputBlocked = true; RightClick(at); Wait(.4f); Assert.AreEqual(0, p.Hits);
        }
        [Test] public void HitPlayer_HeadTurnsAway_AndSettles()
        {
            Sit(4); var head = t.Rigs[2].Head; var before = head.forward; RightClick(LookAt(2)); float most = 0; for (int i = 0; i < 40; i++) { Frame(); most = Mathf.Max(most, Vector3.Angle(before, head.forward)); } Assert.Greater(most, 12); Wait(2); Assert.Less(Vector3.Angle(before, head.forward), 16);
        }
        [Test] public void GettingHit_ShakesMyView_NotMyCards()
        {
            Sit(4); LookAt(2); var cam = t.Cam.Camera.transform; var was = cam.rotation; H(2).Model.Punch(0, H(2).Model.Now); float most = 0; for (int i = 0; i < 40; i++) { Frame(); ((Paws.World.SeatCameraView)t.Cam).Step(null, Dt); most = Mathf.Max(most, Quaternion.Angle(was, cam.rotation)); }
            Assert.Greater(most, 3); Assert.Less(most, 9); StringAssert.Contains("揍了你", H(0).Model.TopText()); for (int i = 0; i < 90; i++) ((Paws.World.SeatCameraView)t.Cam).Step(null, Dt); Assert.Less(Quaternion.Angle(was, cam.rotation), .2f); Assert.AreEqual(7, H(0).Model.Hand.Count);
        }
        [Test] public void Bots_HitBack()
        {
            Sit(4, true); int back = 0; for (int k = 0; k < 14; k++) { H(0).Model.Punch(2, H(0).Model.Now); bool got = false; for (int i = 0; i < 240; i++) { Frame(); got |= H(2).Model.Paw.Target == 0; } if (got) back++; } Assert.Greater(back, 3, "多半会打回来"); Assert.Less(back, 14, "也不是每次"); foreach (HandsController h in t.Hands) Assert.AreEqual(h.Model.Total, h.Model.Hand.Count + h.Model.Hidden.Count + h.Model.Played.Count);
        }
        [Test] public void Sound_IsClean() { var c = Resources.Load<AudioClip>("Paws/PawPunch"); Assert.IsNotNull(c); var s = new float[c.samples]; c.GetData(s, 0); Assert.Less(Mathf.Abs(s[0]), .02f); Assert.Less(Mathf.Abs(s[s.Length - 1]), .02f); Assert.Less(s.Max(Mathf.Abs), .99f); Assert.Greater(s.Max(Mathf.Abs), .5f); }
    }
}
