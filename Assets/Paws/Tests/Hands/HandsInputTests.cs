using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.Tests.Hands
{
    /// <summary>用虚拟键盘和鼠标真的按一遍，确认键位、Shift 带牌、点选、拖牌和菜单打开时的屏蔽。</summary>
    public class HandsInputTests
    {
        const string EditModeKeys = "RUN_PLAYER_UPDATES_IN_EDIT_MODE";
        Keyboard kb; Mouse mouse; GameObject root; HandsController c; Camera cam;

        [SetUp] public void Up()
        {
            InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, true);   // 让按键在编辑模式的测试里也生效
            kb = InputSystem.AddDevice<Keyboard>("TestKeys"); mouse = InputSystem.AddDevice<Mouse>("TestMouse"); kb.MakeCurrent(); mouse.MakeCurrent();
            root = new GameObject("T"); var t = StubTable.Create(root.transform, 4); var rig = new StubCharacterFactory().Create("fox", t.SeatRoot(0), 0);
            cam = new GameObject("Cam").AddComponent<Camera>(); cam.transform.SetParent(rig.Anchor(RigAnchor.Eye), false); cam.transform.localRotation = Quaternion.Euler(17, 0, 0); cam.fieldOfView = 64; cam.nearClipPlane = .03f;
            c = (HandsController)HandsController.Create(new HandsSetup { Rig = rig, Table = t, Seat = 0, IsLocal = true, Cards = CardCatalog.BuildDeck().Take(7).ToList(), Camera = cam }); Wait(.3f);
        }
        [TearDown] public void Down() { InputSystem.RemoveDevice(kb); InputSystem.RemoveDevice(mouse); InputSystem.settings.SetInternalFeatureFlag(EditModeKeys, false); Object.DestroyImmediate(root); HandsClock.Scale = 1; }

        void Frame(float dt = 1f / 60) { InputSystem.Update(); kb.MakeCurrent(); mouse.MakeCurrent(); c.ReadInput(); c.Advance(dt); }
        void Wait(float s) { for (int i = 0; i < Mathf.RoundToInt(s * 60); i++) Frame(); }
        void Hold(params Key[] keys) { InputSystem.QueueStateEvent(kb, new KeyboardState(keys)); Frame(); }
        void At(Vector2 p, bool down) { InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); Frame(); }
        Vector2 Spot(CardItem card) { var p = c.Fan.PoseOf(card); return cam.WorldToScreenPoint(p.position + p.rotation * new Vector3(-.030f, .050f, 0)); }
        void Click(int i) { var p = Spot(c.Model.Hand[i]); At(p, true); At(p, false); }

        [Test] public void AllEightKeys_StartTheRightAction()
        {
            var left = new[] { Key.W, Key.A, Key.S, Key.D }; var right = new[] { Key.UpArrow, Key.LeftArrow, Key.DownArrow, Key.RightArrow };
            for (int i = 0; i < 4; i++) foreach (var s in new[] { HandSide.Left, HandSide.Right }) { Hold(s == HandSide.Left ? left[i] : right[i]); Assert.AreEqual((HandAction)(i + 1), c.Model[s].Action); Hold(); Assert.IsNotNull(c.Model[s].Stop); Wait(.3f); Assert.AreEqual(HandAction.None, c.Model[s].Action); }
        }
        [Test] public void ClickSelects_ShiftCarries_LettingGoOfShiftReturns()
        {
            Click(2); Assert.AreSame(c.Model.Hand[2], c.Model.Selected); Hold(Key.LeftShift); Hold(Key.LeftShift, Key.RightArrow); Assert.IsTrue(c.Model[HandSide.Right].Hides); Wait(1); Hold(Key.RightArrow); Assert.IsNotNull(c.Model[HandSide.Right].Stop); Wait(.3f); Assert.AreEqual(7, c.Model.Hand.Count);
            Hold(); Hold(Key.LeftShift); Hold(Key.LeftShift, Key.S); Wait(2.1f); Assert.AreEqual(1, c.Model.Hidden.Count);
        }
        [Test] public void DragUp_Plays_AndShortDrag_Returns()
        {
            var card = c.Model.Hand[5]; var p = Spot(card); At(p, true); At(p + new Vector2(0, cam.pixelHeight * .08f), true); Wait(.2f); Assert.IsTrue(c.Model.Dragging); At(p + new Vector2(0, cam.pixelHeight * .08f), false); Assert.AreEqual(7, c.Model.Hand.Count); Wait(.5f);
            p = Spot(card); At(p, true); At(p + new Vector2(0, cam.pixelHeight * .3f), true); Wait(.2f); At(new Vector2(p.x, cam.pixelHeight * .6f), true); At(new Vector2(p.x, cam.pixelHeight * .6f), false); Assert.AreSame(card, c.Model.Played.Single()); Wait(2);
        }
        [Test] public void MenuOpen_LetsGoAndIgnoresKeys() { Hold(Key.W); Wait(1); c.InputBlocked = true; Wait(.3f); Assert.AreEqual(HandAction.None, c.Model[HandSide.Left].Action); Hold(); Hold(Key.S); Assert.AreEqual(HandAction.None, c.Model[HandSide.Left].Action); c.InputBlocked = false; Hold(); Hold(Key.S); Assert.AreEqual(HandAction.LowerHand, c.Model[HandSide.Left].Action); }
        [Test] public void DevKeys_Work() { Click(0); Hold(Key.R); Assert.IsNull(c.Model.Selected); Hold(); Hold(Key.L); Assert.AreEqual(HandsTuning.SlowMotion, HandsClock.Scale); Hold(); Hold(Key.L); Assert.AreEqual(1, HandsClock.Scale); Hold(); Hold(Key.F1); Hold(); Hold(Key.V); Assert.AreEqual(2, root.GetComponentsInChildren<Camera>().Length); Hold(); Hold(Key.V); Hold(); Hold(Key.V); Assert.AreEqual(1, root.GetComponentsInChildren<Camera>().Count(x => x.enabled)); }
    }
}
