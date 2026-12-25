#if DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 只在开发版里有。用 -flowSelfTest 文件夹 -ime 启动，查中文输入法：在自己的窗口里真的打一次拼音，看名字框收不收得到汉字。
    /// 只有自己的窗口在最前面时才按键，别的窗口一抢到前面就停下，不会打到别处去。
    /// </summary>
    public sealed class ImeSelfTest : MonoBehaviour
    {
        public string Out; string log = ""; int errors; FlowApp app; IntPtr win;
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(Out, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what); }
        void Start() { Directory.CreateDirectory(Out); app = FlowRunner.Ensure(); StartCoroutine(Walk()); }

        string State()
        {
            var h = ImmGetContext(win); string s = "输入法接着窗口：" + (h != IntPtr.Zero); if (h != IntPtr.Zero) { ImmGetConversionStatus(h, out uint conv, out _); s += "，打开：" + ImmGetOpenStatus(h) + "，模式 " + conv; ImmReleaseContext(win, h); } return s + "，键盘 " + (GetKeyboardLayout(0).ToInt64() & 0xffff).ToString("x4") + "，在最前 " + (GetForegroundWindow() == win) + "，正在拼 “" + (UnityEngine.EventSystems.EventSystem.current.currentInputModule?.input.compositionString) + "”";
        }
        /// <summary>候选框会出现在哪、名字框在哪，都是窗口里从左上角数的像素。</summary>
        string Where(InputField f, out bool near)
        {
            var h = ImmGetContext(win); var c = new Form { }; var cand = new Cand(); ImmGetCompositionWindow(h, ref c); bool has = ImmGetCandidateWindow(h, 0, ref cand); ImmReleaseContext(win, h); var q = new Vector3[4]; ((RectTransform)f.transform).GetWorldCorners(q); var cv = f.GetComponentInParent<Canvas>().rootCanvas; Vector2 a = RectTransformUtility.WorldToScreenPoint(cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera, q[0]), b = RectTransformUtility.WorldToScreenPoint(cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera, q[2]);
            near = has && cand.X > a.x && cand.X < b.x && cand.Y > Screen.height - b.y && cand.Y < Screen.height - a.y + 30; return $"名字框 横 {a.x:0}–{b.x:0} 竖 {Screen.height - b.y:0}–{Screen.height - a.y:0}；拼字位置 {c.X},{c.Y} 样式 {c.Style}；候选框 {(has ? cand.X + "," + cand.Y + " 样式 " + cand.Style : "没设")}；我们说的 {UnityEngine.EventSystems.EventSystem.current.currentInputModule.input.compositionCursorPos}";
        }
        [StructLayout(LayoutKind.Sequential)] struct Form { public uint Style; public int X, Y, L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Cand { public uint Index, Style; public int X, Y, L, T, R, B; }
        [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr w);
        [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr w, IntPtr h);
        [DllImport("imm32.dll")] static extern bool ImmGetCompositionWindow(IntPtr h, ref Form f);
        [DllImport("imm32.dll")] static extern bool ImmGetCandidateWindow(IntPtr h, uint i, ref Cand f);
        /// <summary>键盘鼠标多久没人碰了，秒。</summary>
        static float Idle() { var i = new LastInput { Size = 8 }; return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Time) / 1000f : 0; }
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
        IEnumerator Press(byte vk) { if (GetForegroundWindow() != win) { Say("窗口不在最前，不按"); yield break; } keybd_event(vk, (byte)MapVirtualKey(vk, 0), 0, UIntPtr.Zero); yield return new WaitForSecondsRealtime(.04f); keybd_event(vk, (byte)MapVirtualKey(vk, 0), 2, UIntPtr.Zero); yield return new WaitForSecondsRealtime(.12f); }
        IEnumerator Shot(string n) { ScreenCapture.CaptureScreenshot(Path.Combine(Out, n + ".png")); yield return new WaitForSecondsRealtime(.25f); }

        IEnumerator Walk()
        {
            for (float t = 0; !(app.Page is SplashPage) && t < 10; t += Time.unscaledDeltaTime) yield return null; yield return new WaitForSecondsRealtime(.5f); win = WindowsIme.Window(); Say("启动页　" + State());
            app.Show(new NamePage()); yield return new WaitForSecondsRealtime(.6f); var f = app.PageLayer.GetComponentInChildren<InputField>(); Say("名字框亮着 " + f.isFocused + "　" + State()); var h = ImmGetContext(win); Expect("名字框亮着时，输入法接在窗口上", h != IntPtr.Zero); if (h != IntPtr.Zero) ImmReleaseContext(win, h);
            if (Environment.GetCommandLineArgs().Contains("-imeType"))
            {
                f.text = ""; for (float t = 0; GetForegroundWindow() != win && t < 80; t += .5f) { yield return new WaitForSecondsRealtime(.5f); if (Idle() < 4) continue; keybd_event(0x12, 0, 0, UIntPtr.Zero); SetForegroundWindow(win); keybd_event(0x12, 0, 2, UIntPtr.Zero); yield return new WaitForSecondsRealtime(.6f); }   // 有人正在用电脑就等着，不抢
                for (int i = 0; i < 3; i++) { yield return null; bool a = WindowsIme.On; yield return new WaitForEndOfFrame(); Say("帧 " + i + " 更新后 " + a + "，帧末 " + WindowsIme.On + "，旧开关 " + UnityEngine.Input.imeCompositionMode + "，选中 " + UnityEngine.Input.imeIsSelected); } var was = GetKeyboardLayout(0); bool swap = (was.ToInt64() & 0xffff) != 0x0804; if (swap) { ActivateKeyboardLayout(LoadKeyboardLayout("00000804", 1), 0); yield return new WaitForSecondsRealtime(.5f); }
                Say("开始打　" + State()); foreach (byte k in new[] { 0x4E, 0x49, 0x48, 0x41, 0x4F }) yield return Press(k); yield return new WaitForSecondsRealtime(.4f); { string at = Where(f, out bool near); Say(at); Expect("候选框贴着名字框下面", near); } Say("打完拼音，框里 “" + f.text + "”，画面上 “" + f.textComponent.text + "”　" + State()); yield return Shot("拼到一半"); yield return Press(0x20); yield return new WaitForSecondsRealtime(.4f); Say("按空格以后，框里 “" + f.text + "”　" + State()); yield return Shot("打完"); Expect("打得进汉字", f.text.Any(c => c >= 0x4E00 && c < 0xA000)); if (swap) ActivateKeyboardLayout(was, 0);
            }
            app.Show(new SplashPage()); yield return new WaitForSecondsRealtime(.5f); Say("离开名字框　" + State()); h = ImmGetContext(win); Expect("不打字时输入法是断开的，牌桌上按 W A S D 不会冒出拼音", h == IntPtr.Zero); if (h != IntPtr.Zero) ImmReleaseContext(win, h);
            Say("走完，问题数 " + errors); Application.Quit(errors == 0 ? 0 : 2);
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] static extern IntPtr ActivateKeyboardLayout(IntPtr layout, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadKeyboardLayout(string id, uint flags);
        [DllImport("imm32.dll")] static extern bool ImmGetOpenStatus(IntPtr h);
        [DllImport("imm32.dll")] static extern bool ImmGetConversionStatus(IntPtr h, out uint conversion, out uint sentence);
    }
}
#endif
