using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>
    /// 开发面板，F1 开关：重置、换座位、换人数、慢放、从对座看自己。只在编辑器和开发版里有。
    /// 自己判断鼠标点在哪个按钮上，不建 EventSystem，免得和流程组的菜单抢。
    /// </summary>
    public sealed class HandsDevPanel
    {
        readonly HandsController hands; readonly RectTransform panel; readonly Text state; readonly Camera cam;
        readonly List<(RectTransform rect, Action act)> buttons = new List<(RectTransform, Action)>();
        Camera other; int view;   // 0 关，1 小窗，2 全屏
        static bool Allowed => Application.isEditor || Debug.isDebugBuild;

        public HandsDevPanel(HandsController c, HandsHud hud)
        {
            hands = c; cam = c.Setup.Camera; var root = (RectTransform)hud.Canvas.transform; var corner = new Vector2(0, 1); panel = HandsHud.Box("DevPanel", root, corner, new Vector2(16, -66), new Vector2(330, 244), PawsMat.Hex("#1A1424E8"));
            HandsHud.Label(panel, "开发面板　F1 开关", 18, true, TextAnchor.MiddleLeft, new Vector2(14, -8), new Vector2(300, 28), corner);
            Add("重置　R", 0, 0, 1, () => hands.ResetHands()); Add("慢放　L", 1, 0, 1, Slow);
            Add("换到下一个座位", 0, 1, 2, () => Sit(hands.Setup.Table.SeatCount, hands.Setup.Seat + 1));
            for (int n = 4; n <= 6; n++) { int k = n; Add(n + " 人桌", (n - 4) * .667f, 2, .64f, () => Sit(k, Mathf.Min(hands.Setup.Seat, k - 1))); }
            Add("从对座看自己　V", 0, 3, 2, View);
            state = HandsHud.Label(panel, "", 14, false, TextAnchor.MiddleLeft, new Vector2(14, -208), new Vector2(304, 28), corner); panel.gameObject.SetActive(false); Tell();
        }
        void Add(string text, float col, int row, float span, Action act)
        {
            var b = HandsHud.Box("Button", panel, new Vector2(0, 1), new Vector2(14 + col * 152, -44 - row * 41), new Vector2(span * 152 - 4, 35), PawsMat.Hex("#4A3A5C")); HandsHud.Label(b, text, 16, false, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(300, 35), new Vector2(.5f, .5f)); buttons.Add((b, act));
        }

        public void Toggle() => panel.gameObject.SetActive(!panel.gameObject.activeSelf);
        public void Keys(Keyboard k)
        {
            if (!Allowed) return; if (k.f1Key.wasPressedThisFrame) Toggle(); if (k.lKey.wasPressedThisFrame) Slow(); if (k.vKey.wasPressedThisFrame) View();
        }
        /// <summary>鼠标点下。点在面板上返回 true，不再当成点牌。</summary>
        public bool Click(Vector2 screen)
        {
            if (!panel.gameObject.activeInHierarchy || !RectTransformUtility.RectangleContainsScreenPoint(panel, screen, cam)) return false;
            foreach (var b in buttons) if (RectTransformUtility.RectangleContainsScreenPoint(b.rect, screen, cam)) { b.act(); break; }
            return true;
        }

        void Slow() { HandsClock.Scale = HandsClock.Scale < 1 ? 1 : HandsTuning.SlowMotion; Tell(); }
        void Tell() => state.text = "座位 " + (hands.Setup.Seat + 1) + "　" + hands.Setup.Table.SeatCount + " 人　" + (HandsClock.Scale < 1 ? "慢放 ×" + HandsTuning.SlowMotion : "正常速度") + (view == 1 ? "　对座小窗" : view == 2 ? "　对座全屏" : "");

        /// <summary>换人数或座位：改好开局信息，重新载入牌桌。</summary>
        static void Sit(int seats, int seat)
        {
            seat = (seat % seats + seats) % seats; var old = TableSession.Current; var s = TableSession.Default(seats, seat); s.FullRound = old != null && old.FullRound;
            if (old != null) { s.Seed = old.Seed; foreach (var p in s.Players) { var o = old.Players.Find(x => x.Seat == p.Seat); if (o != null) { p.Name = o.Name; p.AnimalId = o.AnimalId; p.Look = o.Look; } } }
            TableSession.Current = s; SceneManager.LoadScene(PawsScenes.Table);
        }

        // ================= 从对座看自己 =================
        void View() { view = (view + 1) % 3; if (view > 0) ShowOther(view == 2); else if (other != null) other.enabled = false; Tell(); }

        public Camera ShowOther(bool fullScreen)
        {
            if (other == null) { other = OppositeCamera(hands, "OtherSide"); other.transform.SetParent(hands.Setup.Table.Root, true); RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; }
            other.enabled = true; other.depth = cam.depth + 1; other.rect = fullScreen ? new Rect(0, 0, 1, 1) : new Rect(.685f, .60f, .305f, .385f); return other;
        }
        public static Camera OppositeCamera(HandsController h, string name)
        {
            int n = h.Setup.Table.SeatCount; var seat = h.Setup.Table.SeatRoot((h.Setup.Seat + n / 2) % n); var eye = seat.TransformPoint(SeatMetrics.Eye);
            var c = new GameObject(name).AddComponent<Camera>(); c.transform.position = eye; c.transform.LookAt(h.Setup.Rig.Seat().TransformPoint(new Vector3(0, .93f, .1f))); c.fieldOfView = 34; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }
        HandsController Opposite() { int n = hands.Setup.Table.SeatCount; return HandsController.All.Find(x => x != null && x.Setup.Table == hands.Setup.Table && x.Setup.Seat == (hands.Setup.Seat + n / 2) % n); }
        /// <summary>画对座镜头时：自己的头要露出来，对座的头要让开，选中的牌不抬高（别人看不出来）。画完还原。</summary>
        void Before(ScriptableRenderContext _, Camera c) { if (c == other) Swap(true); }
        void After(ScriptableRenderContext _, Camera c) { if (c == other) Swap(false); }
        void Swap(bool on) { hands.Setup.Rig.SetFirstPerson(!on); var o = Opposite(); if (o != null) { o.Setup.Rig.SetFirstPerson(on); o.Cigarette?.HideSmoke(on); } hands.ShowPublic(on); }

        public void Tick() { if (other != null && other.enabled) other.transform.position = hands.Setup.Table.SeatRoot((hands.Setup.Seat + hands.Setup.Table.SeatCount / 2) % hands.Setup.Table.SeatCount).TransformPoint(SeatMetrics.Eye); }
        public void Dispose() { RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; }
    }
}
