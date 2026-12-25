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
    /// <summary>用虚拟键盘和鼠标真的按一遍，确认键位、藏牌、点选、拖牌和菜单打开时的屏蔽。</summary>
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

        [Test] public void FourKeys_StartTheRightAction()
        {
            foreach (var (key, act, carry) in new[] { (Key.W, HandAction.Smoke, false), (Key.A, HandAction.TouchChin, false), (Key.S, HandAction.Smoke, true), (Key.D, HandAction.TouchChin, true) })
            {
                Click(3); Hold(key); var p = c.Model.Paw; Assert.AreEqual(act, p.Action); Assert.AreEqual(carry, p.Carry); Assert.AreEqual(carry, p.Card != null); Wait(.4f); Hold(); Assert.IsNotNull(p.Stop); Wait(.4f); Assert.AreEqual(carry, c.Model.IsCatchable, "收手这半秒里还抓得到"); Wait(.15f); Assert.AreEqual(HandAction.None, p.Action); Assert.AreEqual(7, c.Model.Hand.Count);
            }
            foreach (var k in new[] { Key.UpArrow, Key.LeftArrow, Key.DownArrow, Key.RightArrow }) { Hold(k); Assert.AreEqual(HandAction.None, c.Model.Paw.Action, "方向键不再用了"); Hold(); }
        }
        [Test] public void HoldingS_HidesTheSelectedCard() { Click(2); var card = c.Model.Selected; Hold(Key.S); Wait(1.4f); Assert.AreEqual(7, c.Model.Hand.Count); Wait(.7f); Assert.AreSame(card, c.Model.Hidden.Single()); Hold(); At(new Vector2(5, cam.pixelHeight - 5), false); Wait(.6f); Hold(Key.S); Assert.IsNull(c.Model.Hiding); StringAssert.Contains("先点一张牌", c.Model.TopText()); }
        /// <summary>点一下 S 马上松开，哪怕按下和松开挤在同一帧里：手都会收满半秒，期间一直抓得到，也不会卡在抬着的样子。</summary>
        [Test] public void TapS_ComesBackInHalfASecond([Values(false, true)] bool oneFrame)
        {
            Click(2); if (oneFrame) { InputSystem.QueueStateEvent(kb, new KeyboardState(Key.S)); InputSystem.QueueStateEvent(kb, new KeyboardState()); Frame(); } else { Hold(Key.S); Hold(); } Assert.IsNotNull(c.Model.Paw.Stop); Wait(.42f); Assert.IsTrue(c.Model.IsCatchable); Wait(.12f); Assert.IsFalse(c.Model.IsBusy); Assert.IsFalse(c.Model.IsCatchable); Assert.AreEqual(7, c.Model.Hand.Count);
        }
        /// <summary>没点选时，鼠标指着哪张就拿哪张。</summary>
        [Test] public void PointingAtACard_IsEnough() { var card = c.Model.Hand[4]; At(Spot(card), false); Hold(Key.D); Assert.AreSame(card, c.Model.Paw.Card); }
        /// <summary>松开 W 马上按住 S：手还在回来的路上，回来就接着做，不用再按一次。</summary>
        [Test] public void QuickSwitch_IsNotLost() { Click(1); Hold(Key.W); Wait(1); Hold(); Hold(Key.S); Assert.IsNull(c.Model.Paw.Card); Wait(.55f); Assert.IsNotNull(c.Model.Paw.Card); Hold(); Wait(.6f); Hold(Key.W); Wait(.5f); Hold(); Hold(Key.S); Hold(); Wait(.6f); Assert.AreEqual(HandAction.None, c.Model.Paw.Action, "已经松开的键不算"); }
        [Test] public void DraggingWhileSmoking_PutsItDown() { Hold(Key.W); Wait(2); var card = c.Model.Hand[5]; var p = Spot(card); void At2(Vector2 q, bool down) { InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W)); At(q, down); } At2(p, true); At2(p + new Vector2(0, cam.pixelHeight * .3f), true); for (int i = 0; i < 20; i++) At2(new Vector2(p.x, cam.pixelHeight * .6f), true); Assert.IsTrue(c.Model.Dragging); At2(new Vector2(p.x, cam.pixelHeight * .6f), false); Assert.AreSame(card, c.Model.Played.Single()); }
        [Test] public void DragUp_Plays_AndShortDrag_Returns()
        {
            var card = c.Model.Hand[5]; var p = Spot(card); At(p, true); At(p + new Vector2(0, cam.pixelHeight * .08f), true); Wait(.2f); Assert.IsTrue(c.Model.Dragging); At(p + new Vector2(0, cam.pixelHeight * .08f), false); Assert.AreEqual(7, c.Model.Hand.Count); Wait(.5f);
            p = Spot(card); At(p, true); At(p + new Vector2(0, cam.pixelHeight * .3f), true); Wait(.2f); At(new Vector2(p.x, cam.pixelHeight * .6f), true); At(new Vector2(p.x, cam.pixelHeight * .6f), false); Assert.AreSame(card, c.Model.Played.Single()); Wait(2);
        }
        [Test] public void MenuOpen_LetsGoAndIgnoresKeys() { var p = c.Model.Paw; Hold(Key.W); Wait(1); c.InputBlocked = true; Wait(.6f); Assert.AreEqual(HandAction.None, p.Action); Hold(); Hold(Key.A); Assert.AreEqual(HandAction.None, p.Action); c.InputBlocked = false; Hold(); Hold(Key.A); Assert.AreEqual(HandAction.TouchChin, p.Action); }
        [Test] public void DevKeys_Work() { Click(0); Hold(Key.R); Assert.IsNull(c.Model.Selected); Hold(); Hold(Key.L); Assert.AreEqual(HandsTuning.SlowMotion, HandsClock.Scale); Hold(); Hold(Key.L); Assert.AreEqual(1, HandsClock.Scale); Hold(); Hold(Key.F1); Hold(); Hold(Key.V); Assert.AreEqual(2, root.GetComponentsInChildren<Camera>().Length); Hold(); Hold(Key.V); Hold(); Hold(Key.V); Assert.AreEqual(1, root.GetComponentsInChildren<Camera>().Count(x => x.enabled)); }
    }
}
