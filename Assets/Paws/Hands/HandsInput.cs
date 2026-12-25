using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>
    /// 本人的键鼠，都归右手：W 抽烟、A 摸下巴是空手，S、D 夹着选中的牌做同样的动作，也就是藏牌；左键点选和拖牌。
    /// 视角跟着鼠标转归环境组，Esc 归流程组的菜单，这里都不碰。
    /// </summary>
    public sealed class HandsInput
    {
        static readonly (Key key, HandAction act, bool carry)[] keys = { (Key.W, HandAction.Smoke, false), (Key.A, HandAction.TouchChin, false), (Key.S, HandAction.Smoke, true), (Key.D, HandAction.TouchChin, true) };
        readonly HandsController hands; readonly HandsHud hud; readonly HandsDevPanel dev; Vector2 pressedAt; CardItem slot; int want = -1;

        public HandsInput(HandsController c, HandsHud h, HandsDevPanel d) { hands = c; hud = h; dev = d; }

        public void Tick()
        {
            if (hands.InputBlocked || hands.Model.Frozen) { hands.Fan.Hover = 0; want = -1; return; }
            var m = hands.Model; double now = m.Now; var k = Keyboard.current; var mouse = Mouse.current;
            if (k != null)
            {
                bool fresh = false; for (int i = 0; i < keys.Length; i++) { var key = k[keys[i].key]; if (key.wasReleasedThisFrame) { m.Release(keys[i].act, keys[i].carry, now); if (want == i) want = -1; } if (key.wasPressedThisFrame) { want = i; fresh = true; } }
                if (want >= 0 && (fresh || !m.IsBusy)) { var key = keys[want]; Act(m, now); if (!k[key.key].isPressed) { m.Release(key.act, key.carry, now); want = -1; } }   // 按下和松开挤在同一帧里，也要算松开
                if (k.rKey.wasPressedThisFrame) hands.ResetHands();
                if (!hands.Setup.Online) dev.Keys(k);
            }
            if (mouse != null) Point(m, mouse, now);
        }

        /// <summary>按下动作键。没选牌就拿鼠标指着的那张。右手正在收回来的话先记着，手一空就开始，不用再按一次。</summary>
        void Act(HandsModel m, double now)
        {
            var k = keys[want]; if (k.carry && m.CanHide && m.Selected == null && hands.Fan.Hover != 0 && m.BeginTouch(hands.Fan.Hover, now)) m.EndTouch(false, now);
            if (m.Press(k.act, k.carry, now) || !m.IsReturning) want = -1;
        }

        void Point(HandsModel m, Mouse mouse, double now)
        {
            var cam = hands.Setup.Camera; if (cam == null || Screen.height < 1) return; Vector2 at = mouse.position.ReadValue(); var view = cam.ScreenToViewportPoint(at); var ray = cam.ViewportPointToRay(view);
            if (mouse.leftButton.wasPressedThisFrame && !dev.Click(at))
            {
                slot = hands.Fan.Hit(ray); if (slot != null && m.BeginTouch(slot.Id, now)) pressedAt = at;
            }
            hands.Fan.Hover = m.Touch == null && m.Hiding == null && m.Flight == null ? hands.Fan.Hit(ray)?.Id ?? 0 : 0;
            if (m.Touch != null)
            {
                if (!m.Dragging && (at - pressedAt).magnitude > HandsTuning.DragPixels * Screen.height / 900f) m.BeginDrag(now);
                if (m.Dragging) { hands.DragTarget = DragPose(cam, hands.Setup.Rig.Root, view); m.DropReady = IsDrop(view); }
                if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed) m.EndTouch(m.Dragging && IsDrop(view), now);
            }
        }

        public static bool IsDrop(Vector2 view) => view.y >= HandsTuning.DropLine && view.y <= 1 && view.x >= 0 && view.x <= 1;

        /// <summary>
        /// 鼠标所指方向上、伸手可及的地方。牌面只朝自己：不跟着鼠标左右转，也不伸得比邻座的眼睛更靠前，
        /// 否则拖到一侧时，另一侧的人会看到牌面。
        /// </summary>
        public static Pose DragPose(Camera cam, Transform seat, Vector2 view)
        {
            var p = seat.InverseTransformPoint(cam.ViewportPointToRay(view).GetPoint(HandsTuning.CarryDistance)); p.z = Mathf.Min(p.z, HandsTuning.CarryDeepest);
            return new Pose(seat.TransformPoint(p), seat.rotation * Quaternion.Euler(0, 0, 5));
        }
    }
}
