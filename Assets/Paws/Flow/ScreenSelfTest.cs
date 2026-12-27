#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>
    /// 只在开发版里有。用 -screenSelfTest 文件夹 启动程序：切成全屏，把每一种界面都走一遍，看窗口有没有自己缩回去；再切回窗口、拖成别的大小，看进出大堂会不会改掉它。
    /// 顺便在筹码柜台算几道题。约半分钟，自己退出。加 -batchmode 就不弹窗口，只查算题。
    /// </summary>
    public sealed class ScreenSelfTest : MonoBehaviour
    {
        static string Folder() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-screenSelfTest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        public static bool Asked => Folder() != null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot() { if (!Asked) return; var t = new GameObject("ScreenSelfTest").AddComponent<ScreenSelfTest>(); DontDestroyOnLoad(t.gameObject); }

        FlowApp app; Keyboard keys; Mouse mouse; string dir, log = ""; int errors, shots; bool watch; Vector2Int want; FullScreenMode mode; bool slipped;
        void Start()
        {
            dir = Folder(); Directory.CreateDirectory(dir); InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d); keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse"); keys.MakeCurrent(); mouse.MakeCurrent();
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } }; app = FlowRunner.Ensure(); StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(110); Say("超时，停在 " + (app.Page != null ? app.Page.GetType().Name : "场景里")); Application.Quit(3); }
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what); }
        IEnumerator Until(string what, Func<bool> ok, float most) { for (float t = 0; !ok() && t < most; t += Time.unscaledDeltaTime) yield return null; Expect(what, ok()); }
        static string Now => Screen.width + "×" + Screen.height + " " + Screen.fullScreenMode;
        void Update() { if (watch && !slipped && (Screen.width != want.x || Screen.height != want.y || Screen.fullScreenMode != mode)) { slipped = true; Expect("窗口自己变了：" + Now + "，在 " + (app.Page != null ? app.Page.GetType().Name : "场景里"), false); } }
        /// <summary>从现在起，窗口一帧都不许变。</summary>
        void Hold() { want = new Vector2Int(Screen.width, Screen.height); mode = Screen.fullScreenMode; slipped = false; watch = true; }
        void Held(string what) { Expect(what + "，一直是 " + Now, !slipped); watch = false; }
        IEnumerator Key(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return null; yield return null; InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return null; yield return null; }
        IEnumerator Click(string n)
        {
            PawsButton b = null; for (float t = 0; (b = app.Reachable().OfType<PawsButton>().FirstOrDefault(x => x.name == n)) == null && t < 20; t += Time.unscaledDeltaTime) yield return null; if (b == null) { Expect("找得到按钮 " + n, false); yield break; }
            Vector2 p = b.transform.position; foreach (bool down in new[] { false, true, false }) { var m = new MouseState { position = p }; InputSystem.QueueStateEvent(mouse, down ? m.WithButton(MouseButton.Left) : m); yield return null; yield return null; }
        }
        IEnumerator Shot(string n) { if (!Real) yield break; yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }
        static bool Real => !Application.isBatchMode;
        /// <summary>筹码柜台算题：鼠标点、键盘上面一排、小键盘都答得了；每答一题顺手敲个回车，不会退出去，也不会多算。</summary>
        IEnumerator Sums()
        {
            app.Use(HallDo.Chips, ""); yield return new WaitForSecondsRealtime(.3f); yield return Shot("筹码柜台"); yield return Click("Btn_算题赚筹码"); yield return Until("算题页", On<SumPage>, 3); if (!(app.Page is SumPage p)) yield break; int start = app.Rooms.Room.Me.Chips, n = 0, tens = 0;
            for (; n < 40 && (n < 12 || tens < 2) && app.Page == p; n++)
            {
                int a = p.Now.Answer, way = n % 3; if (a == 10) tens++; Key Of(int d) => way == 2 ? UnityEngine.InputSystem.Key.Numpad0 + d : d == 0 ? UnityEngine.InputSystem.Key.Digit0 : UnityEngine.InputSystem.Key.Digit1 + (d - 1);
                if (way == 0) yield return Click("Num" + a); else if (a == 10) { yield return Key(Of(1)); yield return Key(Of(0)); } else yield return Key(Of(a)); if (n == 2) yield return Shot("算对了"); yield return Key(way == 2 ? UnityEngine.InputSystem.Key.NumpadEnter : UnityEngine.InputSystem.Key.Enter); yield return Key(UnityEngine.InputSystem.Key.Enter); for (float t = 0; p.Showing && t < 4; t += Time.unscaledDeltaTime) yield return null; yield return Key(UnityEngine.InputSystem.Key.Enter);
            }
            Expect("敲了好多下回车，还在算题页", app.Page == p); Expect("鼠标、键盘、小键盘一共答对 " + n + " 题（" + tens + " 题答案是 10），赚了 " + p.Earned, p.Earned == n * SumPay.Each && app.Rooms.Room.Me.Chips == start + n * SumPay.Each);
            {   // 方向键照样能选数字，再敲回车就是答它
                yield return Key(UnityEngine.InputSystem.Key.RightArrow); var on = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject; Expect("按方向键先选到数字 " + (on != null ? on.name : "没选到"), on != null && on.name.StartsWith("Num")); yield return Key(UnityEngine.InputSystem.Key.Enter); Expect("选中数字敲回车就算答了", app.Page == p && p.Showing); for (float t = 0; p.Showing && t < 4; t += Time.unscaledDeltaTime) yield return null;
            }
            yield return Key(UnityEngine.InputSystem.Key.Escape);
        }
        bool On<T>() where T : Page => app.Page is T;

        IEnumerator ToTheHallAndBack()
        {
            yield return Click("Btn_开一局"); yield return Click("Go"); yield return Until("进了大堂", () => app.AtHall && app.Page == null, 25); yield return new WaitForSecondsRealtime(.6f);
        }
        IEnumerator Leave() { yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Click("Leave"); yield return Click("Btn_离开"); yield return Until("回到主菜单", On<MenuPage>, 25); yield return new WaitForSecondsRealtime(.5f); }

        IEnumerator Walk()
        {
            yield return Until("启动页", On<SplashPage>, 10); yield return new WaitForSecondsRealtime(.8f); if (!Real) { yield return Click("Btn_进店"); app.PageLayer.GetComponentInChildren<InputField>().text = "算题猫"; yield return Click("Next"); yield return Click("Ok"); yield return Until("主菜单", On<MenuPage>, 5); yield return ToTheHallAndBack(); yield return Sums(); yield return Until("回到大堂", () => app.AtHall && app.Page == null, 3); Say(errors == 0 ? "全部通过" : "有 " + errors + " 处不对"); yield return null; Application.Quit(errors == 0 ? 0 : 1); yield break; }
            Expect("一开始是窗口 " + Now, !Screen.fullScreen);
            Screen.fullScreen = true; yield return Until("自己切成全屏 " + Now, () => Screen.fullScreen, 3); yield return new WaitForSecondsRealtime(1); Expect("设置里跟着记成全屏", GameSettings.Current.Fullscreen); { var full = Screen.mainWindowDisplayInfo; Expect("按屏幕本来的大小画 " + Now, Screen.width == full.width && Screen.height == full.height); } Hold();
            yield return Click("Btn_进店"); app.PageLayer.GetComponentInChildren<InputField>().text = "全屏猫"; yield return Click("Next"); yield return Click("Ok"); yield return Until("主菜单", On<MenuPage>, 5);
            yield return Click("Btn_设置"); yield return Click("画质0"); yield return new WaitForSecondsRealtime(.3f); yield return Click("画质1"); yield return Shot("设置"); yield return Key(UnityEngine.InputSystem.Key.Escape); yield return new WaitForSecondsRealtime(.3f); yield return ToTheHallAndBack(); yield return Shot("大堂");
            yield return Sums();
            yield return Until("回到大堂", () => app.AtHall && app.Page == null, 3); yield return Key(UnityEngine.InputSystem.Key.G); yield return new WaitForSecondsRealtime(.3f); yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Leave();
            yield return Click("Btn_开一局"); yield return Click("Solo"); yield return Until("上了牌桌", () => app.AtTable && app.Page == null, 40); yield return new WaitForSecondsRealtime(1); yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Click("End"); yield return Until("结算页", On<ResultPage>, 25); yield return new WaitForSecondsRealtime(.4f); app.BackToMenu(); yield return Until("又回到主菜单", On<MenuPage>, 5); Held("全屏走了一整圈");
            // 切回窗口，拖成一个设置里没有的大小
            Screen.SetResolution(1130, 640, FullScreenMode.Windowed); yield return Until("切回窗口 " + Now, () => !Screen.fullScreen && Screen.width == 1130, 3); yield return new WaitForSecondsRealtime(.8f); Expect("设置里跟着记成窗口", !GameSettings.Current.Fullscreen); Hold(); yield return ToTheHallAndBack(); yield return Leave(); Held("自己拖的大小进出大堂不变");
            yield return Click("Btn_设置"); yield return Click("窗口1"); yield return Until("在设置里切全屏", () => Screen.fullScreen, 3); yield return new WaitForSecondsRealtime(.5f); var d = Screen.mainWindowDisplayInfo; Expect("铺满屏幕 " + Now, Screen.width == d.width && Screen.height == d.height); yield return Click("窗口0"); yield return Until("在设置里切回窗口", () => !Screen.fullScreen && Screen.width == GameSettings.Current.Width, 3);
            Say(errors == 0 ? "全部通过" : "有 " + errors + " 处不对"); yield return null; Application.Quit(errors == 0 ? 0 : 1);
        }
    }
}
#endif
