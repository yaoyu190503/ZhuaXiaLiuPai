#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 只在开发版里有。用 -voiceSelfTest 文件夹 启动程序，用合成的声音把语音走一遍：开关、说话、对面学舌、嘴的张合、静音、按住说话。
    /// 全程用假麦克风，不会录真的声音；放出来的声音调得很轻。约 40 秒后自己退出，退出码 0 表示全部通过。
    /// </summary>
    public sealed class VoiceSelfTest : MonoBehaviour
    {
        string dir, log = ""; int errors, shots; Keyboard keys; readonly float[] heard = new float[1024]; float loud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-voiceSelfTest"); if (i < 0 || i + 1 >= a.Length) return; var t = new GameObject("VoiceSelfTest").AddComponent<VoiceSelfTest>(); t.dir = a[i + 1]; DontDestroyOnLoad(t.gameObject);
        }
        void Start()
        {
            Directory.CreateDirectory(dir); Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys");
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } }; StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(100); Say("超时"); Application.Quit(3); }
        void Update() { AudioListener.GetOutputData(heard, 0); foreach (float v in heard) loud = Mathf.Max(loud, Mathf.Abs(v)); }
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what); }
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        IEnumerator Hold(float s, params Key[] k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Wait(s); }
        IEnumerator Tap(Key k) { yield return Hold(.08f, k); yield return Hold(.08f); }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }

        IEnumerator Walk()
        {
            yield return Wait(.5f); TableSession.Current = TableSession.Default(4); SceneManager.LoadScene(PawsScenes.Table); TableScene T = null; yield return null; for (float t = 0; (T == null || T.Voice == null) && t < 20; t += Time.unscaledDeltaTime) { T = FindFirstObjectByType<TableScene>(); yield return null; }
            GameSettings.Current.Voice = 0; GameSettings.Current.VoiceVolume = .15f; GameSettings.Current.VoiceParrot = true; FakeMic.Speak = false; foreach (var h in HandsController.All) h.AutoPerform = false; var hub = VoiceHub.Current; yield return Wait(1);
            Expect("默认不开麦克风", !hub.Live && hub.Sent == 0); yield return Shot("语音关着"); yield return Tap(Key.M); yield return Wait(.5f); Expect("按 M 打开", hub.Live && GameSettings.Current.Voice == 1); int before = hub.Sent; yield return Wait(1.5f); Expect("没人说话就不往外送", hub.Sent == before && !hub.Talking);

            var other = T.Voice.Speakers[T.Voice.ParrotSeat]; var rest = T.Voice.Speakers.Where(s => s.Key != T.Voice.ParrotSeat).Select(s => s.Value).ToArray(); loud = 0; FakeMic.Speak = true; yield return Wait(.6f); Expect("说话时听得到自己", hub.Talking && hub.Loud >= 0); Expect("右上角出来自己的头像", T.Voice.Rows.Mine && T.Voice.Rows.Seats.SequenceEqual(new[] { 0 })); yield return Shot("自己在说话"); yield return Wait(1.7f); Expect("我说的时候对面不抢话", other.Mouth.Open == 0); FakeMic.Speak = false; int said = hub.Sent - before;
            float most = 0, wrong = 0; int swings = 0; bool open = false, shot = false, row = false, stray = false; for (float t = 0; t < 4.2f; t += Time.unscaledDeltaTime) { float o = other.Mouth.Open; most = Mathf.Max(most, o); if (open ? o < .25f : o > .5f) { open = !open; swings++; } foreach (var r in rest) wrong = Mathf.Max(wrong, r.Mouth.Open); row |= T.Voice.Rows.Seats.Contains(T.Voice.ParrotSeat); foreach (int s in T.Voice.Rows.Seats) if (s != 0 && s != T.Voice.ParrotSeat) stray = true; if (!shot && o > .8f) { shot = true; yield return Shot("对面张着嘴说话"); } yield return null; }
            for (float t = 0; other.Buffer.Playing && t < 3; t += Time.unscaledDeltaTime) yield return null; yield return Wait(.4f);   // 电脑忙的时候会说得晚一点，等他说完再看
            Expect("对面学了一遍，嘴一张一合 " + swings / 2 + " 次，最大张到 " + most.ToString("0.00"), swings >= 10 && most > .7f); Expect("别人的嘴没动", wrong == 0); Expect("对面说话时出来的是他的头像", row && !stray); yield return Wait(1.2f); Expect("说完就收起来", !T.Voice.Rows.Seats.Any()); Expect("真的放出了声音，音量 " + loud.ToString("0.000"), loud > .01f); Expect("说完嘴就闭上", other.Mouth.Open == 0); Expect("没有断断续续：送出 " + said + " 包，补了 " + other.Buffer.Patched + "，来晚 " + other.Buffer.Late, said > 90 && other.Buffer.Patched + other.Buffer.Late < 8);

            yield return Tap(Key.M); Expect("再按 M 静音", hub.Muted); before = hub.Sent; FakeMic.Speak = true; yield return Wait(1.5f); Expect("静音时一包都不送", hub.Sent - before <= 1 && !hub.Talking); yield return Shot("已静音"); yield return Tap(Key.M); yield return Wait(.6f); Expect("恢复", !hub.Muted && hub.Talking);
            GameSettings.Current.Voice = 2; yield return Wait(.6f); before = hub.Sent; yield return Wait(1); Expect("按住说话：没按就不送", hub.Sent - before <= 1); yield return Hold(1, Key.T); Expect("按住 T 就送", hub.Sent - before > 30 && hub.Talking); yield return Shot("按住说话"); yield return Hold(.5f); Expect("松开就停", !hub.Talking);
            FakeMic.Speak = false; SceneManager.LoadScene(PawsScenes.Boot); yield return Wait(1.5f); Expect("离开牌桌，麦克风就关了", !hub.Live); GameSettings.Current.Voice = 0; Say("走完，问题数 " + errors); Application.Quit(errors == 0 ? 0 : 1);
        }
    }
}
#endif
