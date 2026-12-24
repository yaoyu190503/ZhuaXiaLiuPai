#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Hands
{
    /// <summary>
    /// 只在开发版里有。用 -handsSelfTest 文件夹 启动程序，会用模拟的鼠标和键盘把双手的操作走一遍，
    /// 截图和结果写进那个文件夹（result.txt），约 30 秒后自己退出。退出码 0 表示全部通过。
    /// 切出窗口那一步只动自己的窗口，不碰别的程序。
    /// </summary>
    public sealed class HandsSelfTest : MonoBehaviour
    {
        string dir, log = ""; int errors, shots; Keyboard keys; Mouse mouse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-handsSelfTest"); if (i < 0 || i + 1 >= a.Length) return;
            var t = new GameObject("HandsSelfTest").AddComponent<HandsSelfTest>(); t.dir = a[i + 1]; DontDestroyOnLoad(t.gameObject);
        }

        void Start()
        {
            Directory.CreateDirectory(dir); Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse");
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } }; StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(90); Say("超时"); Application.Quit(3); }

        // ---- 小工具 ----
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what + (ok || Me == null ? "" : "　现在：" + State)); }
        static HandsController Me => HandsController.All.FirstOrDefault(x => x != null && x.Setup.IsLocal);
        static HandsModel M => Me.Model;
        static string State => $"左 {M.PhaseText(HandSide.Left)}，右 {M.PhaseText(HandSide.Right)}，手里 {M.Hand.Count} 藏好 {M.Hidden.Count} 打出 {M.Played.Count}，提示“{M.TopText()}”";
        static bool Cards(int hand, int hidden, int played) => M.Hand.Count == hand && M.Hidden.Count == hidden && M.Played.Count == played;
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        IEnumerator Hold(float seconds, params Key[] k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Wait(seconds); }
        IEnumerator Tap(Key k) { yield return Hold(.06f, k); yield return Hold(.06f); }
        IEnumerator Point(Vector2 p, bool down) { InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); yield return null; yield return null; }
        IEnumerator Click(Vector2 p) { yield return Point(p, false); yield return Point(p, true); yield return Point(p, false); }
        static Vector2 On(CardItem c) { var p = Me.Fan.PoseOf(c); return Me.Setup.Camera.WorldToScreenPoint(p.position + p.rotation * new Vector3(-.03f, .05f, 0)); }
        static Vector2 At(float x, float y) => new Vector2(Screen.width * x, Screen.height * y);
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }
        IEnumerator Table(int seats) { TableSession.Current = TableSession.Default(seats); SceneManager.LoadScene(PawsScenes.Table); yield return null; float t = 0; while (Me == null && (t += Time.unscaledDeltaTime) < 20) yield return null; yield return Wait(1.2f); }

        // ---- 走一遍 ----
        IEnumerator Walk()
        {
            yield return Wait(.5f); yield return Table(4); Expect("坐进 4 人桌，手里 7 张", Me != null && Cards(7, 0, 0)); yield return Shot("坐下");
            var c = M.Hand[4]; yield return Click(On(c)); yield return Wait(.25f); Expect("点选一张牌", M.Selected == c); yield return Shot("选牌");

            yield return Tap(Key.V); yield return Hold(.05f, Key.LeftShift); yield return Hold(1.2f, Key.LeftShift, Key.RightArrow); Expect("Shift+→ 带牌摸后颈，1.2 秒还没藏", M.Carrying == HandSide.Right && Cards(7, 0, 0) && M[HandSide.Right].Card == c); yield return Shot("带牌摸后颈_对座小窗");
            yield return Hold(.95f, Key.LeftShift, Key.RightArrow); Expect("满 2 秒藏好", Cards(6, 1, 0) && M.Hidden[0] == c); yield return Hold(.4f); Expect("松开后手回到牌扇", !M.IsBusy(HandSide.Right));
            yield return Click(On(M.Hand[1])); yield return Hold(.05f, Key.LeftShift); yield return Hold(.9f, Key.LeftShift, Key.S); yield return Hold(.35f); Expect("左手垂手 0.9 秒就松开，牌还在手里", Cards(6, 1, 0) && !M.Carrying.HasValue);

            yield return Hold(2.3f, Key.W); Expect("左手抽烟，余牌在右手", M.IsSmoking(HandSide.Left) && M.Pocket <= 0); yield return Shot("抽烟");
            var d = M.Hand[2]; var from = On(d); yield return Point(from, false); yield return Point(from, true); yield return Point(from + new Vector2(0, 60), true); yield return Wait(.35f); yield return Point(At(.6f, .6f), true); yield return Wait(.3f); Expect("边抽烟边拖牌，余牌进胸袋", M.Dragging && M.TouchSide == HandSide.Right && M.DropReady && M.Pocket >= 1); yield return Shot("边抽烟边拖牌");
            yield return Point(At(.6f, .6f), false); yield return Wait(.45f); Expect("松手打出，烟还在抽", Cards(5, 1, 1) && M.IsSmoking(HandSide.Left)); yield return Shot("打出"); yield return Hold(1.2f); Expect("放下烟，余牌取出", !M.IsSmoking(HandSide.Left) && M.Pocket <= 0);
            var e = M.Hand[0]; from = On(e); yield return Point(from, false); yield return Point(from, true); yield return Point(from + new Vector2(0, 40), true); yield return Wait(.15f); yield return Point(from + new Vector2(0, 50), false); yield return Wait(.5f); Expect("拖到一半松手，牌退回", Cards(5, 1, 1) && M.Selected == e);

            yield return Tap(Key.V); yield return Wait(.2f); yield return Shot("对座全屏"); yield return Tap(Key.V);
            yield return Focus();
            yield return Hold(.7f, Key.S, Key.RightArrow); yield return Hold(.1f, Key.S, Key.RightArrow, Key.Escape); yield return Wait(.3f); Expect("打开菜单时两只手都收回", !M.IsBusy(HandSide.Left) && !M.IsBusy(HandSide.Right) && Me.InputBlocked); yield return Hold(.1f); yield return Tap(Key.Escape); yield return Wait(.2f); Expect("关上菜单又能操作", !Me.InputBlocked);

            yield return Tap(Key.R); yield return Wait(.3f); Expect("R 重置，牌全回来", Cards(7, 0, 0)); yield return Tap(Key.F1); yield return Shot("开发面板");
            var b = Me.GetComponentsInChildren<Text>().FirstOrDefault(x => x.text == "6 人桌"); Expect("开发面板有 6 人桌按钮", b != null); if (b != null) { yield return Click(RectTransformUtility.WorldToScreenPoint(Me.Setup.Camera, b.rectTransform.position)); float t = 0; while ((Me == null || Me.Setup.Table.SeatCount != 6) && (t += Time.unscaledDeltaTime) < 15) yield return null; yield return Wait(5.5f); }
            Expect("换到 6 人桌", Me != null && Me.Setup.Table.SeatCount == 6 && Cards(7, 0, 0)); yield return Shot("6人桌"); yield return Hold(1.4f, Key.LeftArrow, Key.S); Expect("两只手各做各的", M[HandSide.Right].Action == HandAction.TouchChin && M[HandSide.Left].Action == HandAction.LowerHand && M.Pocket >= 1); yield return Shot("两手一起"); yield return Hold(.3f);
            Say("走完，问题数 " + errors); yield return Wait(.3f); Application.Quit(errors == 0 ? 0 : 2);
        }

        // ---- 切出窗口 ----
        IEnumerator Focus()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var w = OwnWindow(); if (w == IntPtr.Zero) { Say("没验证 切出窗口：找不到自己的窗口"); yield break; }
            if (GetForegroundWindow() != w) { ShowWindow(w, 6); yield return Wait(.3f); ShowWindow(w, 9); SetForegroundWindow(w); yield return Wait(.6f); }
            real = GetForegroundWindow() == w; Say(real ? "切出窗口：真的最小化再还原" : "切出窗口：系统没给前台，改为给自己的窗口发同样的失焦消息");
            int hand = M.Hand.Count; var c = M.Hand[1]; yield return Click(On(c)); yield return Hold(.1f, Key.LeftArrow); yield return Hold(.05f, Key.LeftArrow, Key.LeftShift); yield return Hold(.8f, Key.LeftArrow, Key.LeftShift, Key.D); Expect("切出前：左手带牌，右手摸下巴", M.Carrying == HandSide.Left && M[HandSide.Right].Action == HandAction.TouchChin);
            Leave(w); float t = 0; while (Application.isFocused && (t += Time.unscaledDeltaTime) < 1) yield return null; yield return Wait(.4f);
            Expect("切出窗口：键还按着，两只手都自动收回，牌没丢", !Application.isFocused && !M.IsBusy(HandSide.Left) && !M.IsBusy(HandSide.Right) && !M.Carrying.HasValue && M.Hand.Count == hand && M.Hand.Contains(c));
            Back(w); yield return Hold(.5f); Expect("切回来窗口有焦点", Application.isFocused);
            var from = On(M.Hand[2]); yield return Point(from, true); yield return Point(from + new Vector2(0, 80), true); yield return Wait(.2f); bool dragging = M.Dragging; Leave(w); yield return Wait(.8f); Expect("拖着牌切出去：牌退回", dragging && !M.Dragging && M.Flight == null && M.Hand.Count == hand); Back(w); yield return Point(from, false); yield return Wait(.5f);
            yield return Hold(.5f, Key.D); Expect("回来以后还能操作", M[HandSide.Left].Action == HandAction.TouchNape); yield return Hold(.3f);
#else
            Say("没验证 切出窗口：只在 Windows 打包版里测"); yield break;
#endif
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        bool real;
        void Leave(IntPtr w) { if (real) ShowWindow(w, 6); else { SendMessage(w, 0x0006, IntPtr.Zero, IntPtr.Zero); SendMessage(w, 0x001C, IntPtr.Zero, IntPtr.Zero); SendMessage(w, 0x0008, IntPtr.Zero, IntPtr.Zero); } }          // WM_ACTIVATE、WM_ACTIVATEAPP、WM_KILLFOCUS
        void Back(IntPtr w) { if (real) { ShowWindow(w, 9); SetForegroundWindow(w); } else { SendMessage(w, 0x001C, (IntPtr)1, IntPtr.Zero); SendMessage(w, 0x0006, (IntPtr)1, IntPtr.Zero); SendMessage(w, 0x0007, IntPtr.Zero, IntPtr.Zero); } }
        /// <summary>只认本进程的窗口，同时开着几个游戏也不会动到别的。</summary>
        static IntPtr OwnWindow()
        {
            uint me = GetCurrentProcessId(); var w = IntPtr.Zero; while ((w = FindWindowEx(IntPtr.Zero, w, "UnityWndClass", null)) != IntPtr.Zero) { GetWindowThreadProcessId(w, out uint pid); if (pid == me) return w; } return IntPtr.Zero;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, uint msg, IntPtr a, IntPtr b);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
#endif
    }
}
#endif
