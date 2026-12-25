#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace Paws.Flow
{
    /// <summary>
    /// 把 Windows 的中文输入法接到游戏窗口上，或者断开。新输入系统自带的开关（Keyboard.SetIMEEnabled）在打包版里不起作用，
    /// 输入法一直是断开的，拼音打出来只有字母，所以这里直接跟系统说。
    /// 平时必须断开，不然牌桌上按 W A S D 会冒出拼音候选框。
    /// </summary>
    public static class WindowsIme
    {
        static IntPtr window;
        /// <summary>现在接没接着。</summary>
        public static bool On { get { var w = Window(); var h = ImmGetContext(w); if (h == IntPtr.Zero) return false; ImmReleaseContext(w, h); return true; } }
        public static void Set(bool on) { var w = Window(); if (w == IntPtr.Zero || On == on) return; if (on) ImmAssociateContextEx(w, IntPtr.Zero, Default); else ImmAssociateContextEx(w, IntPtr.Zero, 0); }

        /// <summary>候选框出现在哪：竖条的下端，画面里从左上角数的像素。全屏时画面可能是放大显示的，要按窗口的真实大小换算。</summary>
        public static void Put(UnityEngine.Vector2 at)
        {
            var w = Window(); var h = ImmGetContext(w); if (h == IntPtr.Zero) return; GetClientRect(w, out Rect r); int x = (int)(at.x * r.R / Math.Max(1, UnityEngine.Screen.width)), y = (int)(at.y * r.B / Math.Max(1, UnityEngine.Screen.height));
            var c = new Form { Style = Point, X = x, Y = y }; ImmSetCompositionWindow(h, ref c); var d = new Candidate { Style = CandidatePos, X = x, Y = y + Under }; ImmSetCandidateWindow(h, ref d); ImmReleaseContext(w, h);
        }
        /// <summary>候选框离竖条下端多远，像素。</summary>
        const int Under = 6;
        const uint Point = 0x0002, CandidatePos = 0x0040;
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Form { public uint Style; public int X, Y; public Rect Area; }
        [StructLayout(LayoutKind.Sequential)] struct Candidate { public uint Index, Style; public int X, Y; public Rect Area; }
        [DllImport("imm32.dll")] static extern bool ImmSetCompositionWindow(IntPtr h, ref Form f);
        [DllImport("imm32.dll")] static extern bool ImmSetCandidateWindow(IntPtr h, ref Candidate f);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w, out Rect r);

        /// <summary>只认本进程的窗口，同时开着几个游戏也不会动到别的。</summary>
        public static IntPtr Window()
        {
            if (window != IntPtr.Zero) return window; uint me = GetCurrentProcessId(); var w = IntPtr.Zero; while ((w = FindWindowEx(IntPtr.Zero, w, "UnityWndClass", null)) != IntPtr.Zero) { GetWindowThreadProcessId(w, out uint pid); if (pid == me) return window = w; } return IntPtr.Zero;
        }
        const uint Default = 0x0010;   // IACE_DEFAULT：接回系统给这个窗口准备的那个输入法
        [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr w);
        [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr w, IntPtr h);
        [DllImport("imm32.dll")] static extern bool ImmAssociateContextEx(IntPtr w, IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    }
}
#endif
