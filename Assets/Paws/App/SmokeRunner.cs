using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Paws.Core;

namespace Paws.App
{
    /// <summary>
    /// 打包后的自动试跑。命令行带 -pawsSmoke 输出文件夹 时才启动：
    /// 停在启动流程、再依次坐进 4、5、6 人桌（四个地方都去一遍，酒店那桌穿正装）和动作练习场，每处截图，把报错写进 smoke.txt，然后自己退出。
    /// 退出码 0 表示没有报错。
    /// </summary>
    public sealed class SmokeRunner : MonoBehaviour
    {
        readonly List<string> errors = new List<string>(); string dir, stalls = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int q = Array.IndexOf(a, "-pawsQuit"); if (q >= 0 && q + 1 < a.Length) { new GameObject("QuitEarly").AddComponent<QuitEarly>().After = float.Parse(a[q + 1], System.Globalization.CultureInfo.InvariantCulture); return; }
            int i = Array.IndexOf(a, "-pawsSmoke"); if (i < 0 || i + 1 >= a.Length) return;
            var r = new GameObject("SmokeRunner").AddComponent<SmokeRunner>(); r.dir = a[i + 1]; DontDestroyOnLoad(r.gameObject);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) errors.Add(t + " @" + Time.realtimeSinceStartup.ToString("F1") + "s " + m + "\n" + s); };
            yield return new WaitForSecondsRealtime(4); yield return Shot("0_boot");
            foreach (var (n, place) in new[] { (4, "diner"), (5, "train"), (6, "terrace"), (6, "hotel") })
            {
                var s = TableSession.Current = TableSession.Default(n); s.Place = place; string[] wear = { "suit", "tux", "gown", "tang", "trench", "pilot" }; if (place == "hotel") foreach (var p in s.Players) p.Look = new AnimalLook { Outfit = wear[p.Seat], Hat = p.Seat == 1 ? "tophat" : "" }; SceneManager.LoadScene(PawsScenes.Table);
                // 进桌时最长卡多久，坐稳之后最长一帧多久
                float load = 0, worst = 0; for (int i = 0; i < 10; i++) { yield return null; load = Mathf.Max(load, Time.unscaledDeltaTime); }
                for (float t = 0; t < 2.5f; t += Time.unscaledDeltaTime) { yield return null; if (t > .5f) worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                stalls += "\n" + place + " 进桌最长卡 " + (load * 1000).ToString("F0") + " 毫秒，坐稳后最长一帧 " + (worst * 1000).ToString("F0") + " 毫秒";
                yield return Shot("table_" + place + "_a"); yield return new WaitForSecondsRealtime(4);
                // 第二张低头看桌面，不管这台电脑的鼠标正停在哪里
                foreach (var v in FindObjectsByType<Paws.World.SeatCameraView>(FindObjectsSortMode.None)) { v.LookNow(-.12f, -.7f); v.InputBlocked = true; }
                yield return new WaitForSecondsRealtime(1); yield return Shot("table_" + place + "_b");
            }
            int frames = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(3); float fps = (Time.frameCount - frames) / (Time.realtimeSinceStartup - t0);
            SceneManager.LoadScene(PawsScenes.HandsLab); yield return new WaitForSecondsRealtime(4); yield return Shot("lab");
            File.WriteAllText(Path.Combine(dir, "smoke.txt"), "seconds=" + Time.realtimeSinceStartup.ToString("F0") + "\nfps6酒店=" + fps.ToString("F0") + stalls + "\nerrors=" + errors.Count + "\n" + string.Join("\n", errors));
            Application.Quit(errors.Count == 0 ? 0 : 1);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG()); Destroy(t);
        }
    }

    /// <summary>自查：命令行带 -pawsQuit 秒数 时，后台正忙着备二十只动物的时候就退出，看关不关得干净。</summary>
    sealed class QuitEarly : MonoBehaviour
    {
        public float After;
        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2); foreach (var a in AnimalCatalog.All) Paws.Shared.PawsFactories.Characters.Warm(a.Id, null);
            yield return new WaitForSecondsRealtime(After); Debug.Log("PAWS quit"); Application.Quit(0);
        }
    }
}
