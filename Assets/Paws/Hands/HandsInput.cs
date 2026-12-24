using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>
    /// 本人的键鼠。左手 W/A/S/D、右手 ↑/←/↓/→ 依次是抽烟、摸下巴、垂手、摸后颈，加 Shift 带牌；左键点选和拖牌。
    /// 视角跟着鼠标转归环境组，Esc 归流程组的菜单，这里都不碰。
    /// </summary>
    public sealed class HandsInput
    {
        static readonly Key[,] keys = { { Key.W, Key.A, Key.S, Key.D }, { Key.UpArrow, Key.LeftArrow, Key.DownArrow, Key.RightArrow } };
        readonly HandsController hands; readonly HandsHud hud; readonly HandsDevPanel dev; Vector2 pressedAt; CardItem slot;

        public HandsInput(HandsController c, HandsHud h, HandsDevPanel d) { hands = c; hud = h; dev = d; }

        public void Tick()
        {
            if (hands.InputBlocked || hands.Model.Frozen) { hands.Fan.Hover = 0; hands.Model.ShiftHeld = false; return; }
            var m = hands.Model; double now = m.Now; var k = Keyboard.current; var mouse = Mouse.current;
            if (k != null)
            {
                bool shift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed; if (m.ShiftHeld && !shift) m.ReleaseShift(now); m.ShiftHeld = shift;
                for (int s = 0; s < 2; s++) for (int j = 0; j < 4; j++)
                    {
                        KeyControl key = k[keys[s, j]]; if (key.wasReleasedThisFrame) m.Release((HandSide)s, (HandAction)(j + 1), now); if (key.wasPressedThisFrame) m.Press((HandSide)s, (HandAction)(j + 1), shift, now);
                    }
                if (k.rKey.wasPressedThisFrame) hands.ResetHands();
                if (!hands.Setup.Online) dev.Keys(k);
            }
            if (mouse != null) Point(m, mouse, now);
        }

        void Point(HandsModel m, Mouse mouse, double now)
        {
            var cam = hands.Setup.Camera; if (cam == null || Screen.height < 1) return; Vector2 at = mouse.position.ReadValue(); var view = cam.ScreenToViewportPoint(at); var ray = cam.ViewportPointToRay(view);
            if (mouse.leftButton.wasPressedThisFrame && !dev.Click(at))
            {
                slot = hands.Fan.Hit(ray); if (slot != null && m.BeginTouch(slot.Id, view.x < .5f ? HandSide.Left : HandSide.Right, now)) pressedAt = at;
            }
            hands.Fan.Hover = m.Touch == null && !m.Carrying.HasValue && m.Flight == null ? hands.Fan.Hit(ray)?.Id ?? 0 : 0;
            if (m.Touch != null)
            {
                if (!m.Dragging && (at - pressedAt).magnitude > HandsTuning.DragPixels * Screen.height / 900f) m.BeginDrag(now);
                if (m.Dragging) { hands.DragTarget = DragPose(cam, hands.Setup.Rig.Root, view, m.TouchSide); m.DropReady = IsDrop(view); }
                if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed) m.EndTouch(m.Dragging && IsDrop(view), now);
            }
        }

        public static bool IsDrop(Vector2 view) => view.y >= HandsTuning.DropLine && view.y <= 1 && view.x >= 0 && view.x <= 1;

        /// <summary>
        /// 鼠标所指方向上、伸手可及的地方。牌面只朝自己：不跟着鼠标左右转，也不伸得比邻座的眼睛更靠前，
        /// 否则拖到一侧时，另一侧的人会看到牌面。
        /// </summary>
        public static Pose DragPose(Camera cam, Transform seat, Vector2 view, HandSide side)
        {
            var p = seat.InverseTransformPoint(cam.ViewportPointToRay(view).GetPoint(HandsTuning.CarryDistance)); p.z = Mathf.Min(p.z, HandsTuning.CarryDeepest);
            return new Pose(seat.TransformPoint(p), seat.rotation * Quaternion.Euler(0, 0, side == HandSide.Right ? 5 : -5));
        }
    }
}
