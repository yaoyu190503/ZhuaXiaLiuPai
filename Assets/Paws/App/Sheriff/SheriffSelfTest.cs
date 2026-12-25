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
    /// 只在开发版里有。用 -sheriffSelfTest 文件夹 启动程序，会用模拟的键鼠把警长抓人走一遍，
    /// 截图和结果写进那个文件夹（result.txt），约 50 秒后自己退出。退出码 0 表示全部通过。
    /// 哨声会调得很轻。
    /// </summary>
    public sealed class SheriffSelfTest : MonoBehaviour
    {
        string dir, log = ""; int errors, shots; Keyboard keys; Mouse mouse; float loud; readonly float[] heard = new float[1024];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-sheriffSelfTest"); if (i < 0 || i + 1 >= a.Length) return;
            var t = new GameObject("SheriffSelfTest").AddComponent<SheriffSelfTest>(); t.dir = a[i + 1]; DontDestroyOnLoad(t.gameObject);
        }
        void Start()
        {
            Directory.CreateDirectory(dir); Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d); HandsPerformer.Peace = true; keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse");
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } else if (m.Contains("audio listener")) { errors++; Say("报错 " + m); } }; StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(120); Say("超时"); Application.Quit(3); }
        void Update() { AudioListener.GetOutputData(heard, 0); foreach (float v in heard) loud = Mathf.Max(loud, Mathf.Abs(v)); }

        // ---- 小工具 ----
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what + (ok || D == null ? "" : $"　现在：{G.Phase} 指着 {G.Aim} 判 {G.Verdict} 警长 {G.Sheriff}")); }
        TableScene T; SheriffDirector D => T != null ? T.Sheriff : null; SheriffGame G => D.Game;
        HandsController H(int seat) => HandsController.All.First(h => h != null && h.Setup.Seat == seat);
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        IEnumerator Hold(float seconds, params Key[] k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Wait(seconds); }
        IEnumerator Tap(Key k) { yield return Hold(.05f, k); yield return Hold(.05f); }
        IEnumerator Point(Vector2 p, bool down) { InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); yield return null; yield return null; }
        IEnumerator RightClick() { foreach (bool down in new[] { true, false }) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Right, down)); yield return null; yield return null; } }
        /// <summary>画面中间偏下，手牌上面：指不到任何人，头也基本朝前。</summary>
        static Vector2 Nobody => new Vector2(Screen.width * .5f, Screen.height * .42f);
        Vector2 at;
        /// <summary>像人一样把鼠标移到某只动物身上：鼠标一动头也跟着转，所以要边移边对。</summary>
        IEnumerator AimAt(int seat) { at = Nobody; for (int i = 0; i < 60; i++) { if (D.View.OnScreen(seat, out var mid, out _)) at = Vector2.Lerp(at, new Vector2(mid.x * Screen.width, mid.y * Screen.height), .15f); yield return Point(at, false); } }
        IEnumerator Until(SheriffPhase p, float most) { for (float t = 0; G.Phase != p && t < most; t += Time.unscaledDeltaTime) yield return null; }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }
        IEnumerator Table(int seats, bool still) { TableSession.Current = TableSession.Default(seats); T = null; SceneManager.LoadScene(PawsScenes.Table); yield return null; for (float t = 0; D == null && t < 20; t += Time.unscaledDeltaTime) { T = FindFirstObjectByType<TableScene>(); yield return null; } if (still) foreach (var h in HandsController.All) h.AutoPerform = false; yield return Wait(1); }
        /// <summary>让一位陪练真的藏牌：夹着牌摸下巴，一直按着。</summary>
        void Hide(int seat) { var m = H(seat).Model; m.BeginTouch(m.Hand[3].Id, m.Now); m.EndTouch(false, m.Now); if (!m.Press(HandAction.TouchChin, true, m.Now)) Expect("座位 " + seat + " 开始藏牌", false); }
        bool AllHome => HandsController.All.All(h => h.Model.Frozen && !h.Model.IsBusy && !h.Model.IsSmoking && h.Model.Hiding == null);

        IEnumerator Walk()
        {
            yield return Wait(.5f); yield return Table(4, true); GameSettings.Current.Volume = .12f; Expect("坐下就是警长", D != null && D.IsMe(G.Sheriff) && G.Phase == SheriffPhase.Watching); yield return Point(Nobody, false); yield return Wait(.5f);
            var lively = FindObjectsByType<Paws.Characters.EyeLife>(FindObjectsSortMode.None); var shutBefore = new bool[lively.Length]; var flappy = FindObjectsByType<Paws.Characters.EarLife>(FindObjectsSortMode.None); float flap = 0; int blinks = 0; float lowest = 99, highest = -99; for (float t = 0; t < 7; t += Time.deltaTime) { for (int i = 0; i < lively.Length; i++) { bool now = lively[i].Shut > .7f; if (now && !shutBefore[i]) blinks++; shutBefore[i] = now; lowest = Mathf.Min(lowest, lively[i].Gaze.x); highest = Mathf.Max(highest, lively[i].Gaze.x); } foreach (var f in flappy) for (int i = 0; i < f.Count; i++) flap = Mathf.Max(flap, f.Bent(i)); yield return null; }
            Expect("别人的耳朵自己在动，最多歪 " + flap.ToString("0") + " 度", flappy.Length >= 2 && flap > 4); Expect("邻座 7 秒里一共眨了 " + blinks + " 次眼，眼珠转了 " + (highest - lowest).ToString("0") + " 度", lively.Length == 3 && blinks >= 3 && highest - lowest > 10); yield return Shot("大家的眼睛");
            var eye = T.Cam.Camera.transform; float Turned() => Mathf.DeltaAngle(H(0).Setup.Rig.Seat().eulerAngles.y, eye.eulerAngles.y); yield return Point(new Vector2(Screen.width * .97f, Screen.height * .55f), false); yield return Wait(.6f); Expect("鼠标移到右边，头往右转了 " + Turned().ToString("0") + " 度", Turned() > 30); yield return Shot("看右边"); yield return Point(Nobody, false); yield return Wait(.6f); Expect("鼠标回到中间，头也转回来", Mathf.Abs(Turned()) < 1);

            // 右键揍对面那位：真的鼠标、真的画面
            yield return AimAt(2); int cardsBefore = H(0).Model.Hand.Count; loud = 0; yield return RightClick(); yield return Wait(.27f); yield return Shot("揍他"); var cheek = H(2).Setup.Rig.Head.GetComponentInChildren<Paws.Shared.IBruise>(true); float Blue() => Mathf.Max(cheek.Left(-1), cheek.Left(1));
            Expect("对着谁按右键就揍到谁，他脸上青了", T.Punches.Hits == 1 && Blue() > 2); yield return Wait(.8f); yield return Shot("脸上的淤青"); Expect("听得到揍人的声音 " + loud.ToString("0.000"), loud > .01f); yield return Wait(2.6f); Expect("3 秒后淤青没了，牌一张没变", Blue() <= 0 && H(0).Model.Hand.Count == cardsBefore && !H(0).Model.IsBusy); yield return Point(Nobody, false);

            // 抓对：对面在藏牌，自己同时在抽烟
            yield return Hold(.4f, Key.W); Hide(2); H(1).Model.Press(HandAction.Smoke, false, H(1).Model.Now); yield return Wait(1.1f); yield return Shot("看到有人藏牌"); loud = 0; yield return Hold(.05f, Key.W, Key.F);
            Expect("按 F 就吹哨", G.Phase == SheriffPhase.Shout); yield return Hold(.35f); yield return Shot("抓住了"); yield return Wait(.25f); Expect("所有人的手都收回原位", AllHome); yield return Wait(.15f); Expect("哨声真的放出来了，音量 " + loud.ToString("0.000"), loud > .02f);
            yield return Until(SheriffPhase.Pointing, 2); Expect("开始指人", G.Phase == SheriffPhase.Pointing); yield return Hold(.3f, Key.S, Key.RightArrow); Expect("指人时谁的手都动不了", AllHome); yield return Hold(.05f);
            yield return AimAt(2); yield return Wait(.6f); Expect("鼠标移到谁身上，手就指着谁", G.Aim == 2); yield return Shot("指人"); yield return Point(at, true); yield return Point(at, false); Expect("指对了，牌收回他手里", G.Verdict == SheriffVerdict.Right && H(2).Model.Hand.Count == 7 && H(2).Model.Hidden.Count == 0 && H(2).Model.Hand.Any(c => c.Id == G.Returned)); yield return Wait(.45f); yield return Shot("牌抽出来给大家看"); yield return Wait(.3f); yield return Shot("指对了");
            yield return Until(SheriffPhase.Passing, 4); Expect("判完先交警徽，这时还是我当警长", G.Phase == SheriffPhase.Passing && G.Sheriff == 0 && D.Badge.Wearer == 0); yield return Wait(.55f); yield return Shot("拿起警徽"); Expect("警徽拿在手里", Vector3.Distance(D.Badge.Star.position, H(0).Fingertips) < .03f); yield return Wait(.6f); yield return Shot("别到他胸口"); yield return Wait(.55f); Expect("警徽别在他胸口，光环在他头上", D.Badge.Wearer == 2 && D.Badge.Star.parent == H(2).Setup.Rig.Anchor(Paws.Shared.RigAnchor.Badge) && D.Badge.Halo.parent == H(2).Setup.Rig.Anchor(Paws.Shared.RigAnchor.Halo)); yield return Shot("光环亮了");
            yield return Until(SheriffPhase.Watching, 7); yield return Hold(.5f, Key.A); Expect("判完恢复行动，警徽交给被抓的人", H(0).Model.Paw.Action == HandAction.TouchChin && G.Sheriff == 2); yield return Hold(.3f); yield return Tap(Key.F); Expect("警徽交出去，F 就没用了", G.Phase == SheriffPhase.Watching); yield return Shot("警徽换人"); yield return Tap(Key.F2); Expect("F2 要回警徽", G.CanBlow(0));

            // 指错：没人藏牌，按数字键
            yield return Point(Nobody, false); yield return Tap(Key.F); yield return Until(SheriffPhase.Pointing, 3); yield return Tap(Key.Digit1); Expect("数字键 1 指最左边那位，指错了", G.Verdict == SheriffVerdict.Wrong && G.Target == D.Others[0]); Expect("罚摸 1 张：手里 8 张，牌堆少 1 张", H(0).Model.Hand.Count == 8 && T.Pile.Count == 90 - 4 * 7 - 1 && G.Fined == 1); yield return Wait(.3f); yield return Shot("指错了"); yield return Wait(.8f); yield return Shot("牌飞过来"); yield return Wait(.7f); yield return Shot("罚摸到手");
            yield return Until(SheriffPhase.Watching, 7); yield return Tap(Key.F); Expect("指错后 2 秒内不能再吹", G.Phase == SheriffPhase.Watching); yield return Wait(2); yield return Tap(Key.F); Expect("过了 2 秒又能吹", G.Phase == SheriffPhase.Shout);

            // 菜单停住，不指人会超时
            yield return Until(SheriffPhase.Pointing, 3); yield return Tap(Key.Escape); yield return Wait(.2f); float left = G.Left; yield return Shot("指人时开菜单"); yield return Wait(1.5f); Expect("开着菜单，时间停住", D.InputBlocked && Mathf.Approximately(left, G.Left)); yield return Tap(Key.Escape); yield return Wait(.3f); Expect("关上菜单接着指", !D.InputBlocked && G.Phase == SheriffPhase.Pointing && G.Left < left);
            yield return Until(SheriffPhase.Verdict, SheriffTiming.PointSeconds + 1); Expect("一直不指，时间到了算没抓到，不罚牌", G.Verdict == SheriffVerdict.NoOne && H(0).Model.Hand.Count == 8); Expect("成绩：对 1 错 2", D.CaughtRight == 1 && D.CaughtWrong == 2);

            // 抬起牌马上松手，手还在往回收时吹哨，也算抓到
            yield return Until(SheriffPhase.Watching, 7); yield return Wait(2.2f); Hide(1); var quick = H(1).Model; yield return Wait(.15f); quick.Release(HandAction.TouchChin, true, quick.Now); yield return Wait(.25f); yield return Shot("松手后手还在收"); Expect("抬起牌马上松手，0.25 秒后手还没回去", quick.IsReturning && quick.IsCatchable); yield return Tap(Key.F); yield return Until(SheriffPhase.Pointing, 3); yield return Tap(Key.Digit1); Expect("这时吹哨也抓得到，牌还在他手里", G.Verdict == SheriffVerdict.Right && G.Target == 1 && quick.Hand.Count == 7 && quick.Hidden.Count == 0); yield return Until(SheriffPhase.Watching, 7); yield return Tap(Key.F2);

            // 吹哨途中换桌，新桌要干干净净
            yield return Until(SheriffPhase.Watching, 7); yield return Wait(2.2f); yield return Tap(Key.F); bool mid2 = G.Phase == SheriffPhase.Shout; yield return Table(6, false); Expect("吹哨途中离开再坐下，一切从头", mid2 && G.Phase == SheriffPhase.Watching && HandsController.All.Count == 6 && HandsController.All.All(h => !h.Model.Frozen));

            // 换陪练当警长，自己藏牌
            D.Appoint(3); yield return null; Expect("座位 4 当警长", G.Sheriff == 3); yield return Tap(Key.F); Expect("不是警长，按 F 没用", G.Phase == SheriffPhase.Watching); yield return Shot("别人当警长");
            { var eyes = H(3).Setup.Rig.Root.GetComponentInChildren<Paws.Characters.EyeLife>(); float turned = 0; var stared = new System.Collections.Generic.HashSet<Transform>(); for (float t = 0; t < 40 && (t < 3 || stared.Count < 2 || turned <= 25); t += Time.unscaledDeltaTime) { if (G.Phase != SheriffPhase.Watching) { yield return null; continue; } if (G.Sheriff != 3) D.Appoint(3); turned = Mathf.Max(turned, Mathf.Abs(Mathf.DeltaAngle(0, (Quaternion.Inverse(T.Table.SeatRoot(3).rotation) * H(3).Setup.Rig.Head.rotation).eulerAngles.y))); if (eyes.Focus != null) stared.Add(eyes.Focus); yield return null; }   // 先盯谁是随机的，斜对面的人只要转 22 度，等到他盯过邻座为止
              Expect("陪练警长挨个盯人，头真的转过去：看了 " + stared.Count + " 个人，最多转 " + turned.ToString("0") + " 度", stared.Count >= 2 && turned > 25); yield return Until(SheriffPhase.Watching, 12); if (G.Sheriff != 3) D.Appoint(3); yield return Wait(.3f); }
            var mine = H(0).Model; mine.BeginTouch(mine.Hand[2].Id, mine.Now); mine.EndTouch(false, mine.Now); yield return Hold(1.7f, Key.D); G.Blow(3); yield return Wait(.7f); Expect("别人吹哨，自己的手也被收回来", AllHome && mine.Hand.Count == 7); yield return Hold(.05f);
            for (float t = 0; G.Aim < 0 && G.Phase != SheriffPhase.Verdict && t < 5; t += Time.unscaledDeltaTime) yield return null; yield return Wait(.5f); yield return Shot("别人指人"); yield return Until(SheriffPhase.Verdict, 5); Expect("陪练警长会自己指人", G.Verdict == SheriffVerdict.Right || G.Verdict == SheriffVerdict.Wrong); yield return Wait(.2f); yield return Shot("别人的结果");
            yield return Until(SheriffPhase.Watching, 7); int before = HandsController.All.Sum(h => h.Model.Stats().EmptyActs + h.Model.Stats().Smokes); yield return Wait(4); Expect("判完以后陪练接着表演", HandsController.All.Sum(h => h.Model.Stats().EmptyActs + h.Model.Stats().Smokes) > before);
            Say("走完，问题数 " + errors); yield return Wait(.2f); Application.Quit(errors == 0 ? 0 : 2);
        }
    }
}
#endif
