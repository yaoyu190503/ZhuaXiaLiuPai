using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>运行时的壳：画布、键盘、换场景、分辨率和画质。换场景时不销毁。</summary>
    public sealed class FlowRunner : MonoBehaviour
    {
        static FlowRunner self; FlowApp app; Camera bootCamera; FlowInput ime; bool typing, freed, restore, wasVisible; CursorLockMode wasLocked;

        public static FlowApp Ensure()
        {
            if (self != null) return self.app;
            var g = new GameObject("Flow"); DontDestroyOnLoad(g); self = g.AddComponent<FlowRunner>(); self.Init(); return self.app;
        }

        void Init()
        {
            var c = MakeCanvas(transform); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 100;
            var s = c.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var e = new GameObject("EventSystem"); e.transform.SetParent(transform, false); e.AddComponent<EventSystem>(); ime = e.AddComponent<FlowInput>(); e.AddComponent<InputSystemUIInputModule>().inputOverride = ime;
            // 启动场景里没有镜头，这里放一个只负责清屏
            bootCamera = new GameObject("BootCamera").AddComponent<Camera>(); bootCamera.transform.SetParent(transform, false); bootCamera.cullingMask = 0; bootCamera.clearFlags = CameraClearFlags.SolidColor; bootCamera.backgroundColor = FlowStyle.NightDeep; bootCamera.gameObject.AddComponent<AudioListener>();
            full = Screen.fullScreen; app = new FlowApp(c, new FlowStore(SaveFolder()) { FirstLanguage = SystemLanguage(), OnlyLanguage = OnlyLanguage() }, MakeRooms()) { Quit = Application.Quit, ApplyScreen = Apply, ApplyWindow = Window, LoadScene = n => SceneManager.LoadSceneAsync(n) };
            SceneManager.sceneLoaded += (sc, _) => { if (bootCamera != null) bootCamera.gameObject.SetActive(sc.name == PawsScenes.Boot); };
            bootCamera.gameObject.SetActive(SceneManager.GetActiveScene().name == PawsScenes.Boot);
        }

        /// <summary>平时是真的联机；自动走一遍流程时用本机假房间，不用等真人。</summary>
        static IRoomService MakeRooms()
        {
            var args = System.Environment.GetCommandLineArgs(); NetRoomService.OnlyThisPc = System.Array.Exists(args, a => a.EndsWith("SelfTest"));   // 自动检查只连自己，不惊动防火墙
#if DEVELOPMENT_BUILD
            if (FlowSelfTest.Folder() != null || ScreenSelfTest.Asked) return new LocalRoomService();
#endif
            return new NetRoomService();
        }
        void OnApplicationQuit() => app?.Rooms.Leave();   // 关掉游戏也跟大家说一声，别人不用干等

        /// <summary>第一次打开：跟这台电脑的系统语言，不是中文也不是德语的就用英语。</summary>
        static string SystemLanguage()
        {
            switch (Application.systemLanguage) { case UnityEngine.SystemLanguage.Chinese: case UnityEngine.SystemLanguage.ChineseSimplified: case UnityEngine.SystemLanguage.ChineseTraditional: return Lang.Chinese; case UnityEngine.SystemLanguage.German: return Lang.German; default: return Lang.English; }
        }
        /// <summary>自动检查固定用中文，不管玩家设的是什么；想看别的语言加 -lang en。平时是 null。</summary>
        static string OnlyLanguage()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-lang"); if (i >= 0 && i + 1 < a.Length && Lang.Has(a[i + 1])) return a[i + 1];
            return System.Array.Exists(a, x => x.EndsWith("SelfTest") || x == "-worldCheck" || x == "-pawsSmoke") ? Lang.Chinese : null;
        }

        /// <summary>平时存在系统给的存档目录；自动走流程时存到别处，不碰玩家的存档。</summary>
        string SaveFolder()
        {
#if DEVELOPMENT_BUILD
            string test = FlowSelfTest.Folder(); if (test != null)
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-ime")) gameObject.AddComponent<ImeSelfTest>().Out = test; else
#endif
                gameObject.AddComponent<FlowSelfTest>().Out = test; return System.IO.Path.Combine(test, "save"); }
#endif
            // 自动检查一律用自己的临时存档：玩家自己的设置和名字，检查时既不读也不改
            { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.FindIndex(a, x => x.EndsWith("SelfTest") || x.EndsWith("Smoke") || x == "-worldCheck"); if (i >= 0 && i + 1 < a.Length) return System.IO.Path.Combine(a[i + 1], "save"); }
            return Application.persistentDataPath;
        }

        public static Canvas MakeCanvas(Transform parent)
        {
            var c = new GameObject("FlowCanvas", typeof(RectTransform)).AddComponent<Canvas>(); c.transform.SetParent(parent, false); c.gameObject.AddComponent<GraphicRaycaster>();
            c.additionalShaderChannels = AdditionalCanvasShaderChannels.None; return c;
        }

        void Update()
        {
            var k = Keyboard.current; var m = Mouse.current; bool now = false; var ev = EventSystem.current;
            if (ev != null && ev.currentSelectedGameObject != null) { var f = ev.currentSelectedGameObject.GetComponent<InputField>(); now = f != null && f.isFocused; }
            if (k != null)
            {
                if (k.tabKey.wasPressedThisFrame && app.HallKey('T', now)) { } else if (k.gKey.wasPressedThisFrame && app.HallKey('G', now)) { }   // 大堂里随时能按的两个键
                else if (k.tabKey.wasPressedThisFrame) app.MoveFocus(k.shiftKey.isPressed ? -1 : 1);
                else if (!now && (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame && (app.DialogOpen || app.Page == null || !app.Page.OwnEnter)) && (app.Page != null || app.DialogOpen))
                { PawsButton.SetKeyboardMode(true); if (ev != null && ev.currentSelectedGameObject == null) app.MoveFocus(1); }
                if (k.xKey.wasPressedThisFrame && !now) app.Hold();
                // 正在打字时，Esc 只退出输入框，不离开这一页
                if (k.escapeKey.wasPressedThisFrame) { if (now || typing) { if (ev != null) ev.SetSelectedGameObject(null); } else app.Escape(); }
            }
            if (m != null && (m.leftButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 9)) PawsButton.SetKeyboardMode(false);
            typing = now; ime.Want(now); if (ev != null) ev.sendNavigationEvents = k == null || !k.altKey.isPressed; /* Alt+Enter 是切全屏，别当成按了按钮 */ app.Tick(Time.unscaledDeltaTime); Noticed(); Pace(); FreeCursor(app.Page != null || app.DialogOpen);
        }

        /// <summary>菜单只画到每秒 60 帧左右，省电也安静；大堂和牌桌上不限制。</summary>
        void Pace()
        {
            double hz = Screen.currentResolution.refreshRateRatio.value; int want = app.Inside ? 1 : Mathf.Max(1, (int)System.Math.Round(hz / 60)); if (OnDemandRendering.renderFrameInterval != want) OnDemandRendering.renderFrameInterval = want;
        }

        /// <summary>有菜单页面时放出鼠标；从牌桌上打开的，关掉后还原成牌桌原来的样子。大堂自己会再锁上。</summary>
        void FreeCursor(bool free)
        {
            if (free == freed) return; freed = free;
            if (free) { restore = app.AtTable; if (restore) { wasLocked = Cursor.lockState; wasVisible = Cursor.visible; } Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (restore) { Cursor.lockState = wasLocked; Cursor.visible = wasVisible; }
        }

        /// <summary>全屏还是窗口、窗口多大。全屏就铺满整个屏幕，那几档大小只管窗口。</summary>
        static void Window(GameSettings s)
        {
            if (Application.isEditor) return;
            if (s.Fullscreen) { var d = Screen.mainWindowDisplayInfo; if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow || Screen.width != d.width || Screen.height != d.height) Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); }
            else if (Screen.width != s.Width || Screen.height != s.Height || Screen.fullScreenMode != FullScreenMode.Windowed) Screen.SetResolution(s.Width, s.Height, FullScreenMode.Windowed);
        }
        /// <summary>玩家自己按 Alt+Enter 切的全屏也算数，记进设置里，下次打开还是这样。</summary>
        void Noticed()
        {
            if (Application.isEditor || !app.Started || Screen.fullScreen == full) return; full = Screen.fullScreen; if (GameSettings.Current.Fullscreen == full) return; GameSettings.Current.Fullscreen = full; app.SaveSettings(); if (full) Window(GameSettings.Current); /* 按屏幕本来的大小画，不然是拿窗口那么大的画面拉大，会发虚 */ if (app.Page is SettingsPage) app.Redraw();
        }
        bool full;

        /// <summary>让画质生效。窗口不归这里管：进出大堂都会叫到这里，要是顺手改窗口，玩家自己切的全屏就会被缩回去。编辑器里不动，免得把工程设置改掉。</summary>
        static void Apply(GameSettings s)
        {
            if (Application.isEditor) return;
            var rp = (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset; if (rp == null) return;
            // 打包后的程序里只改内存，不会动到工程里的设置文件
            rp.renderScale = new[] { .7f, .85f, 1f }[s.Quality]; rp.msaaSampleCount = new[] { 1, 2, 4 }[s.Quality]; bool wide = self != null && self.app != null && self.app.AtHall; rp.shadowDistance = (wide ? new[] { 6f, 10f, 15f } : new[] { 4f, 6f, 9f })[s.Quality];   // 大堂比牌桌大得多
        }

        /// <summary>可选的分辨率：常见的几档里，屏幕放得下的。</summary>
        public static List<Vector2Int> Resolutions()
        {
            var all = new List<Vector2Int> { new Vector2Int(1280, 720), new Vector2Int(1280, 800), new Vector2Int(1600, 900), new Vector2Int(1680, 1050), new Vector2Int(1920, 1080), new Vector2Int(1920, 1200), new Vector2Int(2560, 1440), new Vector2Int(2560, 1600), new Vector2Int(3840, 2160) };
            var d = Screen.currentResolution; if (d.width >= 1280 && !Application.isBatchMode) all.RemoveAll(r => r.x > d.width || r.y > d.height);
            var cur = new Vector2Int(GameSettings.Current.Width, GameSettings.Current.Height); if (!all.Contains(cur)) all.Add(cur); all.Sort((a, b) => a.x != b.x ? a.x - b.x : a.y - b.y); return all;
        }
    }

    /// <summary>把中文输入法接到新的输入系统上。旧输入已关闭，uGUI 默认的那套会报错。</summary>
    public sealed class FlowInput : BaseInput
    {
        string composing = ""; bool on, placed; Vector2 cursor; Keyboard bound;
        void OnIme(IMECompositionString s) => composing = s.ToString();
        void Update() { if (bound == Keyboard.current) return; if (bound != null) bound.onIMECompositionChange -= OnIme; bound = Keyboard.current; if (bound != null) bound.onIMECompositionChange += OnIme; }
        protected override void OnDisable() { if (bound != null) bound.onIMECompositionChange -= OnIme; bound = null; base.OnDisable(); }
        public override string compositionString => composing;
        /// <summary>输入框自己只在点进去那一下说一次，窗口没在最前面时会落空，所以不听它的，听 Want。</summary>
        public override IMECompositionMode imeCompositionMode { get => on ? IMECompositionMode.On : IMECompositionMode.Off; set { } }
        /// <summary>每帧说一次现在是不是在打字。在打字就接上中文输入法，不在就断开，免得牌桌上按 W A S D 冒出拼音候选框。</summary>
        public void Want(bool typing)
        {
            if (typing != on) { on = typing; placed = false; composing = ""; Keyboard.current?.SetIMEEnabled(on); UnityEngine.Input.imeCompositionMode = on ? IMECompositionMode.On : IMECompositionMode.Off; }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            WindowsIme.Set(on); if (on && !placed) { placed = true; WindowsIme.Put(cursor); }
#endif
        }
        public override Vector2 compositionCursorPos { get => cursor; set { cursor = value; Keyboard.current?.SetIMECursorPosition(value); placed = false; } }
        public override bool mousePresent => Mouse.current != null;
        public override Vector2 mousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
    }
}
