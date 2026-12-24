#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>
    /// 只在开发版里有。用 -worldCheck 文件夹 启动程序：用假鼠标和假键盘检查右键转头、C 回正、换人数、雨在流，再量 6 人桌的帧时间，写进 result.txt 后自己退出。
    /// 加 -worldPerfOnly 只量帧时间。
    /// </summary>
    sealed class WorldSelfCheck : MonoBehaviour
    {
        string dir, log = ""; int bad; ITableView table; SeatCameraView cam; Mouse mouse; Keyboard keys;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-worldCheck"); if (i < 0 || i + 1 >= a.Length) return;
            var c = new GameObject("WorldSelfCheck").AddComponent<WorldSelfCheck>(); c.dir = a[i + 1]; DontDestroyOnLoad(c.gameObject);
        }
        void Say(string s) { log += s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) bad++; Say((ok ? "通过 " : "失败 ") + what); }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir); Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { bad++; Say("报错 " + m + "\n" + s); } }; StartCoroutine(Guard());
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d);
            mouse = InputSystem.AddDevice<Mouse>(); keys = InputSystem.AddDevice<Keyboard>();
            var makeTable = PawsFactories.Table; PawsFactories.Table = (p, n) => table = makeTable(p, n); var makeCam = PawsFactories.SeatCamera; PawsFactories.SeatCamera = r => { var c = makeCam(r); cam = (SeatCameraView)c; return c; };
            yield return new WaitForSecondsRealtime(1.5f); TableSession.Current = TableSession.Default(6); SceneManager.LoadScene(PawsScenes.Table); yield return new WaitForSecondsRealtime(2f); Say("窗口 " + Screen.width + "×" + Screen.height + "，显卡 " + SystemInfo.graphicsDeviceName);
            if (!Environment.GetCommandLineArgs().Contains("-worldPerfOnly")) { yield return Look(); yield return Rain(); }
            yield return Perf();
            if (!Environment.GetCommandLineArgs().Contains("-worldPerfOnly")) yield return Seats();
            Say("完成，问题 " + bad); Application.Quit(bad == 0 ? 0 : 1);
        }
        IEnumerator Guard() { yield return new WaitForSecondsRealtime(110); Say("超时"); Application.Quit(3); }

        void Put(MouseButton? b, Vector2 delta) { var s = new MouseState { position = new Vector2(Screen.width / 2, Screen.height / 2), delta = delta }; if (b != null) s = s.WithButton(b.Value); InputSystem.QueueStateEvent(mouse, s); }
        IEnumerator Drag(MouseButton b, Vector2 step, int frames) { for (int i = 0; i < frames; i++) { Put(b, step); yield return null; } Put(null, Vector2.zero); yield return null; yield return null; }
        IEnumerator Press(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return null; yield return null; InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return null; }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".png"), t.EncodeToPNG()); Destroy(t); }

        IEnumerator Look()
        {
            float rest = cam.Look.Rest; yield return Shot("look_0"); yield return Drag(MouseButton.Left, new Vector2(20, 0), 10); Expect("左键拖动不转头", Mathf.Abs(cam.Look.Yaw) < .01f);
            yield return Drag(MouseButton.Right, new Vector2(12, 3), 25); float y = cam.Look.Yaw, p = cam.Look.Pitch; Expect("右键拖动转头，左右 " + y.ToString("0.0") + " 上下 " + p.ToString("0.0"), y > 15 && p < rest); yield return new WaitForSecondsRealtime(.4f); Expect("松开后停住", cam.Look.Yaw == y); yield return Shot("look_1_right");
            yield return Drag(MouseButton.Right, new Vector2(-60, -30), 40); Expect("到上限就停，左右 " + cam.Look.Yaw.ToString("0.0") + " 上下 " + cam.Look.Pitch.ToString("0.0"), cam.Look.Yaw == -WorldTuning.YawMax && cam.Look.Pitch == WorldTuning.PitchMax);
            yield return Press(Key.C); float mid = cam.Look.Yaw; yield return new WaitForSecondsRealtime(1f); Expect("C 平滑回正，中途 " + mid.ToString("0.0"), Mathf.Abs(mid) > 1 && Mathf.Abs(cam.Look.Yaw) < .1f && Mathf.Abs(cam.Look.Pitch - rest) < .1f);
            cam.InputBlocked = true; yield return Drag(MouseButton.Right, new Vector2(20, 0), 10); Expect("菜单打开时不响应", Mathf.Abs(cam.Look.Yaw) < .1f); cam.InputBlocked = false;
            var old = JsonUtility.ToJson(GameSettings.Current); var s = JsonUtility.FromJson<GameSettings>(old); s.LookSpeed = 2; s.FieldOfView = 78; GameSettings.Apply(s); yield return null; Expect("视野角立刻变成 78", Mathf.Abs(cam.Camera.fieldOfView - 78) < .01f); yield return Drag(MouseButton.Right, new Vector2(12, 0), 25);
            Expect("镜头速度 2 倍，转了 " + cam.Look.Yaw.ToString("0.0"), Mathf.Abs(cam.Look.Yaw / y - 2) < .15f); s = JsonUtility.FromJson<GameSettings>(old); GameSettings.Apply(s); cam.Look.Snap(); yield return null; Expect("设置改回来也立刻生效", cam.Camera.fieldOfView == s.FieldOfView);
        }

        IEnumerator Rain()
        {
            const int N = 6; var m = FindFirstObjectByType<RainDrift>().GetComponent<Renderer>().sharedMaterial; float a = m.GetTextureOffset("_BaseMap").y; int W = Screen.width, H = Screen.height, x0 = (int)(W * .39f), x1 = (int)(W * .58f), y0 = (int)(H * .83f), y1 = (int)(H * .94f); var f = new Color32[N][];
            for (int i = 0; i < N; i++) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); f[i] = t.GetPixels32(); Destroy(t); yield return new WaitForSecondsRealtime(.5f); }
            // 几张里最暗的当背景（楼和灯），多出来的亮就是雨；再看后一张要往上挪几个像素才和前一张对得上
            var bg = new int[W * H]; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int k = y * W + x; bg[k] = 255; for (int i = 0; i < N; i++) bg[k] = Mathf.Min(bg[k], f[i][k].g); }
            int best = 0; double top = -1, none = 0; for (int d = -14; d <= 14; d++) { double e = 0; for (int i = 0; i + 1 < N; i++) for (int y = y0 + 14; y < y1 - 14; y++) for (int x = x0; x < x1; x++) { int p = y * W + x, q = (y - d) * W + x; e += (f[i][p].g - bg[p]) * (f[i + 1][q].g - bg[q]); } if (d == 0) none = e; if (e > top) { top = e; best = d; } }
            Expect("雨在往下流：贴图移动 " + Mathf.Repeat(m.GetTextureOffset("_BaseMap").y - a, 1).ToString("0.000") + "，画面里每半秒往下 " + best + " 像素（吻合度比不动高 " + (top / Math.Max(1, none)).ToString("0.0") + " 倍）", best > 0 && top > none * 1.1);
        }

        IEnumerator Seats()
        {
            int before = 0; foreach (int n in new[] { 4, 5, 6, 5, 4, 6, 4 })
            {
                table.SetSeatCount(n); Expect("换到 " + n + " 人，当帧就是 " + table.SeatCount, table.SeatCount == n && table.Root.Cast<Transform>().Count(t => t.name.StartsWith("Seat")) == n); string[] pets = { "fox", "otter" }, names = { "我", "阿布", "雨夜水獭", "一二三四五六七八九十甲乙", "Momo_0123456", "打烊前最后一位客人" }; ICharacterRig me = null;
                for (int i = 0; i < n; i++) { var r = PawsFactories.Characters.Create(pets[i % 2], table.SeatRoot(i), i); r.SetFirstPerson(i == 0); table.SetNamePlate(i, names[i]); if (i == 0) me = r; }
                PawsFactories.SeatCamera(me); yield return new WaitForSecondsRealtime(.4f); yield return Shot("seats_" + n);
                if (n != 4) continue; yield return Resources.UnloadUnusedAssets(); int now = Resources.FindObjectsOfTypeAll<Mesh>().Length + FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length; if (before == 0) before = now; else Expect("回到 4 人时网格加物体总数 " + before + "→" + now, Mathf.Abs(now - before) <= 2);
            }
        }

        // ── 帧时间 ──
        IEnumerator Perf()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; cam.Look.Snap(); var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; var lights = FindObjectsByType<Light>(FindObjectsSortMode.None); var key = lights.First(l => l.name == "Key");
            // 数值和流程组设置画质时用的一样
            void Rp(int q) { rp.renderScale = new[] { .7f, .85f, 1f }[q]; rp.msaaSampleCount = new[] { 1, 2, 4 }[q]; rp.shadowDistance = new[] { 4f, 6f, 9f }[q]; }
            void World(int q) { GameSettings.Current.Quality = q; GameSettings.Apply(GameSettings.Current); }
            int keep = GameSettings.Current.Quality; Rp(2); World(2); Say("环境零件（不含动物）" + table.Root.GetComponentsInChildren<Renderer>().Count(x => x.GetComponentsInParent<Transform>().All(t => !t.name.StartsWith("Rig_"))) + " 个"); yield return Measure("6 人，高画质"); yield return Shot("perf_high");
            key.shadows = LightShadows.Hard; yield return Measure("  高，影子改硬边"); key.shadows = LightShadows.None; yield return Measure("  高，关掉影子"); key.shadows = LightShadows.Soft;
            var small = lights.Where(l => l.name == "BarGlow" || l.name == "Up" || l.name == "WindowLight").ToList(); foreach (var l in small) l.enabled = false; yield return Measure("  高，关掉三盏小灯"); foreach (var l in small) l.enabled = true;
            var diner = GameObject.Find("Diner"); diner.SetActive(false); yield return Measure("  高，去掉餐馆外壳"); diner.SetActive(true); var rigs = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Rig_")).ToList(); foreach (var r in rigs) foreach (var x in r.GetComponentsInChildren<Renderer>()) x.enabled = false; yield return Measure("  高，去掉动物"); foreach (var r in rigs) foreach (var x in r.GetComponentsInChildren<Renderer>(true)) x.enabled = true;
            Rp(0); World(0); yield return Measure("6 人，低画质"); yield return Shot("perf_low"); Rp(keep); World(keep); QualitySettings.vSyncCount = 1;
        }
        static ProfilerRecorder Rec(string n) => ProfilerRecorder.StartNew(ProfilerCategory.Render, n, 120);
        static long Mid(ProfilerRecorder r) { var v = r.ToArray().Select(x => x.Value).OrderBy(x => x).ToList(); return v.Count == 0 ? 0 : v[v.Count / 2]; }
        readonly FrameTiming[] ft = new FrameTiming[1];
        IEnumerator Measure(string what)
        {
            for (int i = 0; i < 20; i++) yield return null;
            using var draws = Rec("Draw Calls Count"); using var pass = Rec("SetPass Calls Count"); using var tris = Rec("Triangles Count"); using var casters = Rec("Shadow Casters Count");
            var t = new System.Collections.Generic.List<float>(); double cpu = 0, gpu = 0; int k = 0; float end = Time.realtimeSinceStartup + 1.6f; while (Time.realtimeSinceStartup < end) { yield return null; t.Add(Time.unscaledDeltaTime * 1000); FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) == 1) { cpu += ft[0].cpuMainThreadFrameTime; gpu += ft[0].gpuFrameTime; k++; } }
            t.Sort(); k = Mathf.Max(1, k); Say($"{what}：平均 {t.Average():0.00} 毫秒，99% 帧在 {t[(int)(t.Count * .99f)]:0.00} 内，主线程 {cpu / k:0.00}，显卡 {gpu / k:0.00}，绘制 {Mid(draws)}，材质切换 {Mid(pass)}，三角形 {Mid(tris)}，投影物体 {Mid(casters)}");
        }
    }
}
#endif
