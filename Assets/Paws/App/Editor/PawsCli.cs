using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>
    /// 一次启动做完：-executeMethod Paws.App.Editor.PawsCli.Run -paws setup,test,shots,build [-shotFilter 前缀] [-release 正式版] [-releaseCheck 正式版的设置，只多带自动检查]
    /// 结果看日志里以 PAWS 开头的行。退出码 0 成功，2 测试失败，3 截图出错，4 打包失败，5 其他错误。
    /// </summary>
    public static class PawsCli
    {
        const string Res = "Assets/Paws/Shared/Resources/Paws/", Set = "Assets/Settings/";
        /// <summary>打包放哪里。制作人可能正开着平时那份在玩，自查用 -buildTo 打到别处，不去动它。</summary>
        public static string ExePath => Arg("-buildTo") ?? "Builds/ZhuaXiaLiuPai/ZhuaXiaLiuPai.exe";
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool Flag(string n) => Array.IndexOf(Environment.GetCommandLineArgs(), n) >= 0;

        [MenuItem("爪下留牌/重建全部")] public static void Setup()
        {
            Directory.CreateDirectory(Set); Directory.CreateDirectory("Assets/Scenes");
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Set + "PawsURP.asset");
            if (rp == null)
            {
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(rd, Set + "PawsRenderer.asset");
                rp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(rp, Set + "PawsURP.asset");
            }
            rp.supportsHDR = true; rp.msaaSampleCount = 4; rp.shadowDistance = 9; rp.maxAdditionalLightsCount = 8;
            var so = new SerializedObject(rp);
            void B(string p, bool v) { var q = so.FindProperty(p); if (q != null) q.boolValue = v; else Debug.LogWarning("PAWS 没有这个设置 " + p); }
            B("m_AdditionalLightShadowsSupported", true); B("m_SoftShadowsSupported", true); void I(string p, int v) { var q = so.FindProperty(p); if (q != null) q.intValue = v; else Debug.LogWarning("PAWS 没有这个设置 " + p); }
            I("m_AdditionalLightsShadowmapResolution", 4096); I("m_AdditionalLightsShadowResolutionTierHigh", 2048);   // 吊灯照出来的手影和牌影要清楚
            so.ApplyModifiedProperties(); EditorUtility.SetDirty(rp);
            GraphicsSettings.defaultRenderPipeline = rp; QualitySettings.renderPipeline = rp;
            Material M(string n, Action<Material> f, string shader = "Universal Render Pipeline/Lit")
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Res + n + ".mat"); if (m == null) { m = new Material(Shader.Find(shader)); f(m); AssetDatabase.CreateAsset(m, Res + n + ".mat"); }
                else { f(m); EditorUtility.SetDirty(m); } return m;
            }
            M("BaseLit", m => m.SetFloat("_Smoothness", .15f));
            M("BaseFur", _ => { }, "Paws/Fur"); M("BaseEye", _ => { }, "Paws/Eye"); M("BaseBruise", _ => { }, "Paws/Bruise");
            M("BaseGlow", m => { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; m.SetColor("_EmissionColor", Color.white); });
            M("BaseCard", m => { m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetFloat("_Smoothness", .1f); });
            M("BaseClear", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent; m.SetFloat("_Smoothness", 0); m.SetShaderPassEnabled("ShadowCaster", false);
            });
            Scene<BootScene>(PawsScenes.Boot, _ => { }); Scene<TableScene>(PawsScenes.Table, _ => { }); Scene<TableScene>(PawsScenes.HandsLab, t => t.Lab = true); Scene<HallScene>(PawsScenes.Hall, _ => { }); Scene<PartyScene>(PawsScenes.Party, _ => { });
            EditorBuildSettings.scenes = new[] { PawsScenes.Boot, PawsScenes.Hall, PawsScenes.Table, PawsScenes.HandsLab, PawsScenes.Party }.Select(n => new EditorBuildSettingsScene("Assets/Scenes/" + n + ".unity", true)).ToArray();
            PlayerSettings.companyName = "ZhuaXiaLiuPai"; PlayerSettings.productName = "爪下留牌"; PlayerSettings.bundleVersion = "0.1.0"; PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            AssetDatabase.SaveAssets(); Debug.Log("PAWS setup ok");
        }

        static void Scene<T>(string name, Action<T> f) where T : MonoBehaviour
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.24f, .26f, .36f); RenderSettings.ambientEquatorColor = new Color(.20f, .17f, .19f); RenderSettings.ambientGroundColor = new Color(.10f, .08f, .08f); RenderSettings.skybox = null;
            f(new GameObject(name).AddComponent<T>()); EditorSceneManager.SaveScene(s, "Assets/Scenes/" + name + ".unity");
        }

        [MenuItem("爪下留牌/打包 Windows 开发版")] public static void BuildMenu() => Build(false, false);
        /// <summary>release：给别人玩的正式版，没有开发面板和自动检查。check：同样是正式版，只把自动检查编进去，用来测，不发出去。</summary>
        static bool Build(bool release, bool check)
        {
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(), locationPathName = ExePath, targetGroup = BuildTargetGroup.Standalone, target = BuildTarget.StandaloneWindows64,
                options = release || check ? BuildOptions.None : BuildOptions.Development, extraScriptingDefines = check ? new[] { "DEVELOPMENT_BUILD" } : null });
            Debug.Log("PAWS build " + r.summary.result + " errors=" + r.summary.totalErrors + " MB=" + r.summary.totalSize / 1048576); return r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }

        [MenuItem("爪下留牌/拍全部截图")] public static void ShotsMenu() => Shots(null);
        static bool Shots(string filter)
        {
            bool ok = true; PawsBootstrap.Register();
            // 平时拍中文；PAWS_LANG=en,de 时每种语言各拍一遍，存到 Shots/en、Shots/de，顺便报出漏翻的和缩得太小的字
            foreach (string say in (Environment.GetEnvironmentVariable("PAWS_LANG") ?? Lang.Chinese).Split(',')) ok &= Shots(filter, say); GameSettings.Apply(new GameSettings()); return ok;
        }
        static bool Shots(string filter, string say)
        {
            bool ok = true; string into = say == Lang.Chinese ? "Shots/" : "Shots/" + say + "/"; Directory.CreateDirectory(into);
            foreach (var m in TypeCache.GetMethodsWithAttribute<PawsShotAttribute>())
            {
                var a = (PawsShotAttribute)Attribute.GetCustomAttribute(m, typeof(PawsShotAttribute)); if (filter != null && !filter.Split('+').Any(f => a.Name.StartsWith(f))) continue;
                try
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.24f, .26f, .36f); RenderSettings.ambientEquatorColor = new Color(.20f, .17f, .19f); RenderSettings.ambientGroundColor = new Color(.10f, .08f, .08f);
                    GameSettings.Apply(new GameSettings { Language = say }); var cam = (Camera)m.Invoke(null, null); Canvas.ForceUpdateCanvases();
                    var rt = new RenderTexture(a.Width, a.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = a.Samples }; cam.targetTexture = rt; Canvas.ForceUpdateCanvases(); cam.Render(); cam.Render(); RenderTexture.active = rt;
                    var t = new Texture2D(a.Width, a.Height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, a.Width, a.Height), 0, 0); File.WriteAllBytes(into + a.Name + ".png", t.EncodeToPNG());
                    RenderTexture.active = null; cam.targetTexture = null; Debug.Log("PAWS shot " + a.Name); if (Lang.Latin) Proofread(a.Name);
                }
                catch (Exception e) { ok = false; Debug.LogError("PAWS shot FAILED " + a.Name + " " + (e.InnerException ?? e)); }
            }
            return ok;
        }

        /// <summary>拍英语、德语时：画面上还有中文（玩家名字除外），或者字缩得太小，就记一行。</summary>
        static void Proofread(string shot)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text)) continue; string s = t.text.Replace("\n", "/"); if (s.Any(c => c >= 0x3001 && c <= 0x9FFF || c >= 0xFF01 && c <= 0xFF60)) Debug.Log("PAWS zh " + Lang.Now + " " + shot + " | " + s);
                if (t is LatinText l) { if (!l.Fits || l.Drawn < 13 && l.Drawn < l.fontSize || l.Drawn < l.fontSize * .6f) Debug.Log("PAWS small " + Lang.Now + " " + l.Drawn + "/" + l.fontSize + (l.Fits ? "" : " 放不下") + " " + shot + " | " + s); }
            }
        }

        sealed class Tests : ICallbacks
        {
            public int Pass, Fail, Skip; public bool Done;
            public void RunStarted(ITestAdaptor t) { } public void TestStarted(ITestAdaptor t) { if (!t.HasChildren) System.IO.File.AppendAllText("Logs/test_now.txt", System.DateTime.Now.ToString("HH:mm:ss ") + t.FullName + "\n"); }   // 万一有一项转不出来，看最后一行就知道是谁
            public void RunFinished(ITestResultAdaptor r) { Pass = r.PassCount; Fail = r.FailCount; Skip = r.SkipCount + r.InconclusiveCount; Done = true; }
            public void TestFinished(ITestResultAdaptor r) { if (!r.HasChildren && r.TestStatus == TestStatus.Failed) Debug.LogError("PAWS test FAILED " + r.FullName + Line(r.StackTrace) + "\n" + r.Message); }
        }
        /// <summary>没过的是测试里第几行。</summary>
        static string Line(string trace) { var m = System.Text.RegularExpressions.Regex.Match(trace ?? "", @"(\w+\.cs):(?:line )?(\d+)"); return m.Success ? "  @" + m.Groups[1].Value + ":" + m.Groups[2].Value : ""; }
        static bool Test()
        {
            System.IO.File.Delete("Logs/test_now.txt"); var api = ScriptableObject.CreateInstance<TestRunnerApi>(); var cb = new Tests(); api.RegisterCallbacks(cb);
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, groupNames = Arg("-testFilter") != null ? new[] { Arg("-testFilter") } : null }) { runSynchronously = true });
            Debug.Log($"PAWS test done={cb.Done} pass={cb.Pass} fail={cb.Fail} skip={cb.Skip}"); return cb.Done && cb.Fail == 0 && cb.Pass > 0;
        }

        public static void Run()
        {
            int code = 0;
            try
            {
                var what = (Arg("-paws") ?? "test").Split(',');
                if (what.Contains("setup")) Setup();
                if (what.Contains("test") && !Test()) code = 2;
                if (what.Contains("shots") && !Shots(Arg("-shotFilter"))) code = code == 0 ? 3 : code;
                if (what.Contains("build") && !Build(Flag("-release"), Flag("-releaseCheck"))) code = 4;
            }
            catch (Exception e) { Debug.LogError("PAWS crashed " + e); code = 5; }
            Debug.Log("PAWS exit " + code); EditorApplication.Exit(code);
        }
    }
}
