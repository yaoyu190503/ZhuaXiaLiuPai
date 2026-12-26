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
    /// 只在开发版里有。用 -roundSelfTest 文件夹 启动程序，会用模拟的键鼠从抽身份打起：点牌、拖牌、拖错、摸牌，
    /// 然后加快到 5 倍打到有人赢，再去结算页。截图和结果写进那个文件夹（result.txt），约一分钟后自己退出。退出码 0 表示全部通过。
    /// </summary>
    public sealed class RoundSelfTest : MonoBehaviour
    {
        string dir, log = ""; int errors, shots; Keyboard keys; Mouse mouse; float loud; readonly float[] heard = new float[1024];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-roundSelfTest"); if (i < 0 || i + 1 >= a.Length) return;
            var t = new GameObject("RoundSelfTest").AddComponent<RoundSelfTest>(); t.dir = a[i + 1]; DontDestroyOnLoad(t.gameObject);
        }
        void Start()
        {
            Directory.CreateDirectory(dir); Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d); HandsPerformer.Peace = true; keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse");
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } }; StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(300); Say("超时"); Application.Quit(3); }
        void Update() { AudioListener.GetOutputData(heard, 0); foreach (float v in heard) loud = Mathf.Max(loud, Mathf.Abs(v)); }

        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what + (ok || D == null ? "" : $"　现在：{G.Phase} 轮到 {G.Turn} 桌上 {G.Number} 警长 {D.Sheriff.Game.Sheriff}")); }
        TableScene T; RoundDirector D => T != null ? T.Round : null; RoundGame G => D.Game;
        HandsController H(int seat) => HandsController.All.First(h => h != null && h.Setup.Seat == seat);
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        IEnumerator Tap(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Wait(.05f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.05f); }
        Vector2 at; IEnumerator Point(Vector2 p, bool down) { at = p; InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); yield return null; yield return null; }
        static Vector2 Nobody => new Vector2(Screen.width * .5f, Screen.height * .46f);
        /// <summary>鼠标一动头也跟着转，所以边移边对。</summary>
        IEnumerator Aim(Func<Vector3> target, bool down = false) { for (int i = 0; i < 45; i++) { Vector2 p = D.Cam.WorldToScreenPoint(target()); yield return Point(Vector2.Lerp(at, p, .22f), down); } }
        IEnumerator Click(Func<Vector3> target) { yield return Aim(target); yield return Point(at, true); yield return Point(at, false); }
        IEnumerator Until(Func<bool> done, float most, Action each = null) { for (float t = 0; !done() && t < most; t += Time.unscaledDeltaTime) { each?.Invoke(); yield return null; } }
        /// <summary>等的时候要是有人打了响铃牌，替自己拍一下。</summary>
        /// <summary>牌架上最上面是这张，正面朝着自己，在画面里够大。</summary>
        bool OnStand(CardItem c) { var p = T.Table.PlayPile; var top = p.GetChild(p.childCount - 1); var cam = T.Cam.Camera; float wide = Mathf.Abs(cam.WorldToViewportPoint(top.TransformPoint(new Vector3(SeatMetrics.CardWidth / 2, 0, 0))).x - cam.WorldToViewportPoint(top.TransformPoint(new Vector3(-SeatMetrics.CardWidth / 2, 0, 0))).x); return top.name == "Card_" + c.Face.ArtName && wide > .08f && Vector3.Angle(top.forward, top.position - cam.transform.position) < 45; }
        void AutoSlap() { if (G.Bell.Phase == BellPhase.Slap && G.Bell.Clock > .4f) G.Slap(0); }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }
        IEnumerator Table(int seats, int seed) { var s = TableSession.Default(seats); s.FullRound = true; s.Seed = seed; TableSession.Current = s; T = null; SceneManager.LoadScene(PawsScenes.Table); yield return null; yield return Until(() => { T = FindFirstObjectByType<TableScene>(); return D != null; }, 20); }
        /// <summary>抓住牌的左上角（数字那里，不会被旁边的牌挡住），拖到桌上松手。</summary>
        IEnumerator Drag(CardItem c, string shot = null)
        {
            Vector3 Corner() { var p = H(0).Fan.PoseOf(c); return p.position + p.rotation * new Vector3(-.030f, .045f, 0); }
            yield return Aim(Corner); yield return Point(at, true); var from = at; var to = new Vector2(Screen.width * .5f, Screen.height * .56f); for (int i = 1; i <= 14; i++) yield return Point(Vector2.Lerp(from, to, i / 14f), true); yield return Wait(.15f); if (shot != null) yield return Shot(shot); yield return Point(to, false); yield return Point(Nobody, false);
        }
        static bool On(string page) { var p = Paws.Flow.FlowRunner.Ensure().Page; return p != null && p.GetType().Name == page; }

        IEnumerator Walk()
        {
            yield return Wait(.5f); yield return Table(4, 12); GameSettings.Current.Volume = .12f; Expect("开局先抽身份", D != null && G.Phase == RoundPhase.Roles && G.RoleCount == 4); yield return Point(Nobody, false); yield return Wait(1.0f); yield return Shot("抽身份");
            yield return Tap(Key.F); Expect("还没有警长，按 F 没用", D.Sheriff.Game.Phase == SheriffPhase.Watching); int pick = Enumerable.Range(0, 4).First(i => G.TakenBy(i) < 0); yield return Click(() => D.Roles.CardAt(pick).position); Expect("点哪张就抽到哪张", G.SlotOf(0) == pick); yield return Wait(.4f); yield return Shot("抽好了");
            yield return Until(() => G.Phase == RoundPhase.Reveal, 20); Expect("大家都抽完，一起翻开", G.Phase == RoundPhase.Reveal); yield return Wait(1.2f); yield return Shot("翻开身份"); int boss = G.Sheriff; Expect("警徽摆到抽到警长的人面前，座位 " + (boss + 1), D.Sheriff.Game.Sheriff == boss);
            yield return Until(() => G.Phase == RoundPhase.Deal, 5); yield return Wait(1f); yield return Shot("发牌"); yield return Until(() => G.Phase == RoundPhase.Play, 5); Expect("警长先出牌", G.Turn == boss);

            // 等到轮到自己
            loud = 0; int before = G.Table.Count; yield return Until(() => G.Table.Count > before || D.MyTurn, 25); if (!D.MyTurn) { yield return Wait(.6f); Expect("陪练自己打出了一张，桌上是 " + G.Number, G.Table.Count > before && D.Slaps > 0); Expect("听得到牌声，音量 " + loud.ToString("0.000"), loud > .004f); yield return Shot("陪练出牌"); }
            bool Ready() => D.MyTurn && !D.Paused && G.CanPlay(0) && H(0).Model.Hand.Any(c => !G.Fits(c.Face.Number) && G.MayPlay(0, c)) && H(0).Model.Hand.Any(c => G.Fits(0, c) && c.Face.Kind == CardKind.Normal);
            void Pass() { AutoSlap(); if (!D.MyTurn || D.Paused || G.Clock < .6f || Ready()) return; var h = H(0).Model; var c = h.Hand.Where(x => G.Fits(0, x)).OrderBy(x => x.Face.Kind == CardKind.Normal).FirstOrDefault(); if (c != null) h.PlayNow(c, h.Now); else if (G.Hands(0).Hand.Count < 12) D.TryDraw(); }   // 手牌不合适就先照常打，常规牌留到最后
            for (int again = 0; ; again++)   // 要等一手“有能出的常规牌、也有不能出的”。一把等不到就重新发一把，全凭运气的事不能死等
            {
                Time.timeScale = 3; yield return Until(() => Ready() || G.Phase == RoundPhase.Over || G.Phase == RoundPhase.Play && H(0).Model.Hand.Count < 4, 20, Pass); Time.timeScale = 1; if (Ready() || again == 6) break; Say("这把没等到合适的牌，重新发第 " + (again + 1) + " 次");
                yield return Table(4, 20 + again); yield return Wait(1); G.TakeRole(0, Enumerable.Range(0, 4).First(i => G.TakenBy(i) < 0)); yield return Until(() => G.Phase == RoundPhase.Play, 30);
            }
            Expect("轮到自己了，桌上是 " + G.Number, Ready()); D.AutoPlay = false; foreach (var h in HandsController.All) h.AutoPerform = false; yield return Until(() => !D.Paused && HandsController.All.All(h => h.Model.Hiding == null && !h.Model.Frozen), 20); yield return Wait(.5f); yield return Shot("轮到你");   // 有人正藏着牌、警长正在抓，就先等他们完
            var m = H(0).Model; var bad = m.Hand.First(c => !G.Fits(c.Face.Number) && G.MayPlay(0, c)); var good = m.Hand.First(c => G.Fits(0, c) && c.Face.Kind == CardKind.Normal); int had = m.Hand.Count; yield return Drag(bad, "拖了不能出的"); Expect("数字不挨着就退回来：" + m.TopText(), m.Hand.Count == had && D.MyTurn && m.TopText().Contains("只能接")); yield return Wait(.6f);
            yield return Tap(Key.E); Expect("手里有能出的，不让摸", m.Hand.Count == had && D.MyTurn); yield return Shot("不让摸"); int slaps = D.Slaps; yield return Drag(good, "拖了能出的"); Expect("打出去了，轮到左手边", m.Hand.Count == had - 1 && G.Turn == D.Sheriff.Others[0] && G.Number == good.Face.Number); yield return Wait(.6f); Expect("落桌一声", D.Slaps == slaps + 1); Expect("牌架上最上面是刚打出的 " + good.Face.DisplayName, OnStand(good)); yield return Shot("打出去了"); loud = 0;
            yield return Tap(Key.E); Expect("没轮到不能摸", m.Hand.Count == had - 1);

            // 菜单里时间停住
            D.AutoPlay = true; yield return Tap(Key.Escape); yield return Wait(.2f); float left = G.Left; yield return Wait(1.2f); Expect("开着菜单，回合停住", D.InputBlocked && Mathf.Approximately(left, G.Left)); yield return Tap(Key.Escape); yield return Wait(.2f); Expect("关上菜单接着打", !D.InputBlocked);

            // 抢铃：谁轮到时手里有接得上的响铃牌就打出来
            Time.timeScale = 3; for (float t = 0; !G.Bell.On && t < 40; t += Time.unscaledDeltaTime) { if (G.Phase == RoundPhase.Play && !D.Paused && G.Clock > .3f && G.Turn >= 0 && !(D.MyTurn && G.Clock < .8f)) { var who = H(G.Turn).Model; var ring = who.Hand.FirstOrDefault(c => c.Face.Kind == CardKind.Bell && G.Fits(c.Face.Number)) ?? (D.MyTurn ? who.Hand.FirstOrDefault(c => G.Fits(0, c)) : null); if (ring != null) who.PlayNow(ring, who.Now); else if (D.MyTurn) D.TryDraw(); } yield return null; }
            Time.timeScale = 1; Expect("有人打出响铃牌", G.Bell.Phase == BellPhase.Ready); yield return Wait(.35f); yield return Tap(Key.Space); Expect("铃没响就按，不算", G.Bell.TimeOf(0) < 0); yield return Shot("准备抢铃"); loud = 0; int rings = D.Rings; yield return Until(() => G.Bell.Phase == BellPhase.Slap, 4); Expect("铃响了", G.Bell.Phase == BellPhase.Slap && D.Rings == rings + 1); yield return Wait(.12f); yield return Shot("铃响了"); yield return Wait(.1f); if (G.Bell.TooEarly) yield return Wait(.3f); yield return Tap(Key.Space); int ms = G.Bell.TimeOf(0); Expect("按空格拍到了，" + ms + " 毫秒", ms > 0); Expect("铃声听得到，音量 " + loud.ToString("0.000"), loud > .01f); yield return Shot("拍下去");
            yield return Until(() => G.Bell.Phase == BellPhase.Result, 4); yield return Wait(.3f); yield return Shot("谁最慢"); int slow = G.Bell.Loser; Expect("最慢的是座位 " + (slow + 1) + "，多摸 1 张", slow >= 0 && G.Bell.Fined && G.Bell.Ranking().Last() == slow); yield return Until(() => !G.Bell.On, 5); Expect("抢完轮到下一位", G.Phase == RoundPhase.Play && !H(0).Model.Frozen);

            // 加快打完：自己有能出的就出，没有就按 E
            foreach (var h in HandsController.All) h.AutoPerform = true; Time.timeScale = 5; int mine = 0, drew = 0, turns = G.Turns; float worst = 0, asked = 0; bool drawShot = false, stuck = false, red = false;
            for (float t = 0; G.Phase != RoundPhase.Over && t < 200; t += Time.unscaledDeltaTime)
            {
                worst = Mathf.Max(worst, Time.unscaledDeltaTime); if (D.Sheriff.Game.Phase == SheriffPhase.Pointing && D.Sheriff.IsMe(D.Sheriff.Game.Sheriff)) D.Sheriff.Game.Accuse(D.Sheriff.Others[0]);
                AutoSlap(); int few = G.Phase == RoundPhase.Play && !D.InputBlocked && !red ? G.Seats.Where(s => D.View.LastOf(s)).DefaultIfEmpty(-1).First() : -1;
                if (few >= 0) { red = true; Time.timeScale = 1; yield return null; yield return null; Expect("座位 " + (few + 1) + " 只剩 1 张，头顶标红", !D.View.LastOf(few) || D.GetComponentsInChildren<RectTransform>().Any(x => x.name == "Last" + few)); yield return Wait(.35f); yield return Shot("只剩1张"); Time.timeScale = 5; }
                if (!stuck && G.Sticking && G.CanPlay(0) && !D.Paused && G.Trick.Clock > .4f && m.Hiding == null)
                {
                    stuck = true; Time.timeScale = 1; int n = G.Number, pile = G.Table.Count; yield return Wait(.15f); yield return Shot("可以贴牌"); var same = m.Hand.FirstOrDefault(c => G.Fits(0, c));
                    if (G.Sticking && same != null && m.PlayNow(same, m.Now)) { bool done = G.Sticker == 0 && G.Number == n && G.Table.Count > pile && (G.Turn == 0 || G.Turn == G.After(0) || G.Phase == RoundPhase.Over); Expect("贴上了 1 张 " + n + "，算我刚出完，从下家接着", done); mine++; yield return Wait(.5f); yield return Shot("贴上了"); } else Say("被别人抢先贴了"); Time.timeScale = 5;
                }
                if (D.MyTurn && !D.Paused && G.Clock > .5f && Time.unscaledTime > asked) { asked = Time.unscaledTime + .25f; var c = m.Hand.FirstOrDefault(x => G.Fits(0, x)); if (c != null) { if (m.PlayNow(c, m.Now)) mine++; } else { if (!drawShot) { drawShot = true; Time.timeScale = 1; yield return Wait(.3f); yield return Shot("该摸牌了"); int n = m.Hand.Count; yield return Tap(Key.E); Expect("没有能接的，按 E 摸到一张", m.Hand.Count == n + 1); yield return Wait(1.1f); yield return Shot("摸到一张"); Time.timeScale = 5; } else yield return Tap(Key.E); drew++; } }
                yield return null;
            }
            Time.timeScale = 1; Expect("打到有人赢：座位 " + (G.Winner + 1) + "，一共 " + (G.Turns - turns) + " 个回合，自己出了 " + mine + " 张、摸了 " + drew + " 次", G.Phase == RoundPhase.Over && G.Winner >= 0 && H(G.Winner).Model.Hand.Count == 0); int all = T.Pile.Count + HandsController.All.Sum(h => h.Model.Total); Expect("90 张牌一张不少：" + all, all == 90); Say("最长一帧 " + (worst * 1000).ToString("0") + " 毫秒");
            { var room = Paws.Flow.FlowRunner.Ensure().Rooms.Room; if (room == null) Expect("没进大堂的练习不算筹码", G.Bill == null); else Expect("算了筹码，一共 " + (G.Bill != null ? G.Bill.Total : 0) + "，我手里 " + room.Me.Chips, G.Bill != null && G.Bill.Lines.All(l => l.Cards == H(l.Seat).Model.Hand.Count) && room.Me.Chips == Chips.Start + G.Bill.NetOf(D.Me)); }
            int win = G.Winner; string name = D.Sheriff.NameOf(win); HandsPerformer.Peace = false; int hits = T.Punches.Hits, cards = G.Table.Count; float since = Time.unscaledTime - G.Clock; yield return Wait(1.4f); yield return Shot("赢了，自由活动"); yield return Point(Nobody, true); yield return Point(Nobody, false); yield return Tap(Key.Space); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W)); yield return Wait(.8f); Expect("打完了自己还能抽烟，点一下也不会跳走", H(0).Model.IsSmoking && !On("ResultPage")); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.6f); yield return Shot("自由活动打成一团");
            int fists = 0, table = -1; yield return Until(() => On("ResultPage"), 20, () => { if (T != null) { fists = T.Punches.Hits - hits; table = G.Table.Count; } }); float took = Time.unscaledTime - since; Expect("自由活动里打了 " + fists + " 拳，牌没动过", fists > 0 && table == cards); Expect("自由活动 " + took.ToString("0.0") + " 秒后自动去结算", On("ResultPage") && took > 4.6f && took < 7.5f); yield return Wait(1); yield return Shot("结算，赢家是" + name);

            HandsPerformer.Peace = true;
            // 背景音乐：平时在放，抢铃和吹哨时压低，设置里能关
            var song = MusicPlayer.Current; GameSettings.Current.Music = .25f; GameSettings.Current.Volume = 0; song.Quiet = false; yield return Wait(3.5f); loud = 0; yield return Wait(1.5f); float usual = loud; Expect("音乐在放，音量 " + usual.ToString("0.000"), song.Source.isPlaying && usual > .004f); float was = song.Source.time; MusicPlayer.Duck(.1f, 3); yield return Wait(.5f); loud = 0; yield return Wait(1.5f); Expect("该让位时压低，音量 " + loud.ToString("0.000"), loud < usual * .5f && song.Source.time > was); yield return Until(() => song.Level > .99f, 6); Expect("过后慢慢回来", song.Level > .99f); GameSettings.Current.Music = 0; yield return Wait(.8f); Expect("音量拉到底就停", !song.Source.isPlaying); song.Quiet = true; GameSettings.Current.Music = .5f; GameSettings.Current.Volume = .12f;

            // 6 人桌抽身份，抽到一半离开
            yield return Table(6, 5); yield return Point(Nobody, false); yield return Wait(2.2f); yield return Shot("6人抽身份"); Expect("6 人桌 6 张身份牌", G.RoleCount == 6 && HandsController.All.Count == 6); yield return Tap(Key.Digit3); yield return Until(() => G.Phase == RoundPhase.Play, 30); Expect("6 人桌也开打了", G.Phase == RoundPhase.Play); yield return Wait(2.5f); yield return Shot("6人开打");
            yield return Table(4, 9); Expect("打到一半换桌，一切从头", G.Phase == RoundPhase.Roles && HandsController.All.Count == 4); Say("走完，问题数 " + errors); yield return Wait(.2f); Application.Quit(errors == 0 ? 0 : 2);
        }
    }
}
#endif
