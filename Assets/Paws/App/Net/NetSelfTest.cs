#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Paws.Core;
using Paws.Flow;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 只在开发版里有。同时开两个程序：一个 -netSelfTest 文件夹 -netRole host，一个 -netRole guest，两个都加 -netShare 同一个文件夹（用来传房间码和对答案）。
    /// 房主开桌，客人填码进来，打一整局，对一遍两边的牌；再开第二局，房主中途走掉，看客人有没有平安回到主菜单。只连这台电脑自己。
    /// </summary>
    public sealed class NetSelfTest : MonoBehaviour
    {
        string dir, share, log = ""; bool host; int errors, shots, voices; Keyboard keys; Mouse mouse; FlowApp app;

        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Arg("-netSelfTest") == null) return; var t = new GameObject("NetSelfTest").AddComponent<NetSelfTest>(); DontDestroyOnLoad(t.gameObject); }
        void Start()
        {
            if (float.TryParse(Arg("-netLag"), out float lag)) { NetPipe.Lag = lag; NetPipe.Jitter = lag / 2; } dir = Arg("-netSelfTest"); share = Arg("-netShare") ?? dir; host = Arg("-netRole") != "guest"; Directory.CreateDirectory(dir); Directory.CreateDirectory(share); InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d); keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse"); keys.MakeCurrent(); mouse.MakeCurrent();
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } }; app = FlowRunner.Ensure(); StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(170); Say("超时，停在 " + (app.Page != null ? app.Page.GetType().Name : "牌桌")); Application.Quit(3); }
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what + (ok || T == null || T.Round == null ? "" : $"　现在：{G.Phase} 轮到 {G.Turn} 桌上 {G.Number} 警长 {T.Sheriff.Game.Sheriff} {T.Sheriff.Game.Phase}")); }
        IEnumerator Until(string what, Func<bool> done, float most) { for (float t = 0; !done() && t < most; t += Time.unscaledDeltaTime) yield return null; Expect(what, done()); }
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }

        // ---- 两个程序互相传话 ----
        void Tell(string name, string text) { string p = Path.Combine(share, name + ".txt"); File.WriteAllText(p + ".part", text); if (File.Exists(p)) File.Delete(p); File.Move(p + ".part", p); }
        string Told(string name) { string p = Path.Combine(share, name + ".txt"); try { return File.Exists(p) ? File.ReadAllText(p) : null; } catch (IOException) { return null; } }

        // ---- 键鼠 ----
        IEnumerator Click(string n)
        {
            PawsButton b = null; for (float t = 0; (b = app.Reachable().OfType<PawsButton>().FirstOrDefault(x => x.name == n)) == null && t < 20; t += Time.unscaledDeltaTime) yield return null; if (b == null) { Expect("找得到按钮 " + n, false); yield break; }
            Vector2 p = b.transform.position; yield return Point(p, false); yield return Point(p, true); yield return Point(p, false); yield return null;
        }
        Vector2 at; IEnumerator Point(Vector2 p, bool down) { at = p; InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); yield return null; yield return null; }
        IEnumerator Aim(Func<Vector3> target, bool down = false) { for (int i = 0; i < 40; i++) { Vector2 p = T.Cam.Camera.WorldToScreenPoint(target()); yield return Point(Vector2.Lerp(at, p, .24f), down); } }
        IEnumerator Tap(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Wait(.05f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.05f); }

        TableScene T; RoundGame G => T.Round.Game; int Me => T.Round.Me; HandsModel M(int seat) => ((HandsController)T.Hands.First(h => h.Setup.Seat == seat)).Model; HandsController Mine => (HandsController)T.Hands.First(h => h.Setup.IsLocal);
        bool MyChance { get { var m = M(Me); return G.Phase == RoundPhase.Play && G.Turn == Me && !T.Round.Paused && !m.Frozen && m.Touch == null && m.Flight == null && !m.Carrying.HasValue; } }
        /// <summary>不用鼠标，直接打一张能打的，没有就摸。走的是和鼠标一样的操作，一样会发给房主。</summary>
        void PlayQuick() { if (!MyChance) return; var m = M(Me); if (!G.CanPlay(Me)) { G.Draw(Me); return; } var c = m.Hand.First(x => G.Fits(x.Face.Number)); if (m.BeginTouch(c.Id, HandSide.Right, m.Now)) { m.BeginDrag(m.Now); m.EndTouch(true, m.Now); } }
        /// <summary>平时有人打响铃牌，替自己拍一下，不耽误别的检查。专门查抢铃时关掉。</summary>
        bool autoSlap = true; void LateUpdate() { if (autoSlap && T != null && T.Round != null && G.Bell.Phase == BellPhase.Slap && G.Bell.Clock > .35f) G.Slap(Me); }
        /// <summary>等到轮到真人、没人在抢铃：接下来十几秒没人出牌，手不会忽然被定住。</summary>
        IEnumerator Calm() { for (float t = 0; t < 60; t += Time.unscaledDeltaTime) { bool person = G.Turn == 0 || G.Turn == 1; if (G.Phase == RoundPhase.Play && !G.Bell.On && person && G.Clock < 5 && !T.Round.Paused) yield break; if (person && G.Clock >= 5) PlayQuick(); yield return null; } }
        string Sum() => G.Winner + "|" + string.Join(",", G.Table.Select(c => c.Id + ":" + c.Face.ArtName)) + "|" + T.Pile.Count + "|" + string.Join(";", G.Seats.Select(s => string.Join(",", M(s).Hand.Select(c => c.Id)) + "/" + string.Join(",", M(s).Hidden.Select(c => c.Id))));

        IEnumerator EnterTable(string mark)
        {
            yield return Click("Ready"); yield return Until("大家都准备好了" + mark, () => app.Rooms.Room != null && (app.Rooms.Room.AllReady || app.Rooms.Room.Phase != RoomPhase.Lobby), 20); if (host) yield return Click("Start");
            yield return Until("牌桌摆好了" + mark, () => (T = FindFirstObjectByType<TableScene>()) != null && T.Net != null && app.AtTable, 45); yield return Until("等到对方坐好才开始" + mark, () => !T.Round.Waiting && (host || T.Net.Guest.Synced), 30);
        }

        IEnumerator Walk()
        {
            app.BootReady(); yield return Until("启动", () => app.Page != null, 15); app.Me.Name = host ? "房主老周" : "朋友阿珍"; app.Me.AnimalId = host ? "fox" : "cat"; app.Me.Look = host ? new AnimalLook { Hat = "fedora" } : new AnimalLook { Glasses = "round" }; app.SaveProfile(); GameSettings.Current.Voice = 1; GameSettings.Current.VoiceVolume = .2f; app.Show(new MenuPage()); FakeMic.Speak = false;
            if (host)
            {
                yield return Click("Btn_创建房间"); yield return Shot("开桌"); yield return Click("Seats4"); yield return Click("Go"); yield return Until("开好了，在候场", () => app.Page is LobbyPage, 5); Tell("code", app.Rooms.Room.Code); yield return Shot("候场_等人"); yield return Until("朋友进来了", () => app.Rooms.Room.Players.Count == 2, 40);
            }
            else
            {
                yield return Click("Btn_输入房间码"); yield return Shot("加入"); yield return Until("拿到房间码", () => Told("code") != null, 40); app.PageLayer.GetComponentInChildren<UnityEngine.UI.InputField>().text = Told("code"); yield return Click("Join"); yield return Until("填码就进来了", () => app.Page is LobbyPage, 10);
            }
            yield return Wait(1); yield return Shot("候场_两个人"); yield return EnterTable(""); T.Net.Wire.Voice += (_, __) => voices++; if (host) Tell("star", Enumerable.Range(0, 4).First(G.IsSheriffCard).ToString());

            // 抽身份：警长那张留给客人，这样后面藏牌、抓人每次都一样。真打的时候谁也不知道是哪张
            yield return Until("知道哪张是警长", () => Told("star") != null, 5); int.TryParse(Told("star"), out int star); int want = host ? (star + 1) % 4 : star; yield return Tap(Key.Digit1 + want); yield return Until("抽到了第 " + (want + 1) + " 张", () => G.SlotOf(Me) == want, 3); yield return Shot("抽身份");
            yield return Until("一起翻身份", () => G.Phase == RoundPhase.Reveal, 20); yield return Wait(1.2f); yield return Shot("翻身份"); yield return Until("发完牌开打", () => G.Phase == RoundPhase.Play, 12); Tell("sheriff_" + host, G.Sheriff.ToString()); yield return Until("两边警长是同一位", () => Told("sheriff_" + !host) == G.Sheriff.ToString(), 5); Expect("客人是警长", G.Sheriff == 1);

            // 语音：两边都说一秒，两边都听得到
            FakeMic.Speak = true; yield return Wait(1.2f); FakeMic.Speak = false; yield return Wait(.6f); Expect("听得到对方说话 " + voices + " 包", voices > 25); Expect("语音走的快路", ((NetRoomService)app.Rooms).FastVoice);

            // 客人用真的键盘藏一张牌（末尾带着的那张），房主那边也要看到藏好了
            var guest = M(1); int hidden = 0;
            yield return Calm(); if (!host) { yield return Until("手空着", () => !guest.Frozen && guest.Touch == null && !T.Round.Paused, 20); var c = guest.Hand[1]; guest.BeginTouch(c.Id, HandSide.Left, guest.Now); guest.EndTouch(false, guest.Now); Tell("hiding", ""); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftShift)); yield return Wait(.1f); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftShift, Key.D)); yield return Wait(1); yield return Shot("自己在藏牌"); yield return Wait(1.3f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.3f); Tell("hidden", guest.Hidden.Count.ToString()); }
            else { yield return Until("看得到朋友在做动作", () => guest[HandSide.Left].Action == HandAction.TouchNape, 30); yield return Wait(.8f); yield return Aim(() => T.Table.SeatRoot(1).TransformPoint(new Vector3(0, 1.15f, 0))); yield return Shot("看朋友藏牌"); yield return Until("他藏完了", () => Told("hidden") != null, 12); yield return Wait(.4f); int.TryParse(Told("hidden"), out hidden); Expect("藏了几张，两边一样 " + hidden, guest.Hidden.Count == hidden && hidden == 1); }

            // 用鼠标拖一张牌出去；对方看得到牌举起来
            for (float t = 0; t < 40 && !(MyChance && G.CanPlay(Me)); t += Time.unscaledDeltaTime) { if (MyChance) PlayQuick(); yield return null; }
            if (MyChance)
            {
                int before = G.Table.Count; var m = M(Me); var c = m.Hand.Last(x => G.Fits(x.Face.Number)); yield return Aim(() => { var p = Mine.Fan.PoseOf(c); return p.position + p.rotation * new Vector3(-.030f, .045f, 0); }); yield return Point(at, true); var to = new Vector2(Screen.width * .5f, Screen.height * .6f); for (int i = 1; i <= 14; i++) yield return Point(Vector2.Lerp(at, to, .25f), true); yield return Wait(.5f); yield return Shot("拖着一张牌"); yield return Point(at, false); yield return Wait(.8f); Expect("拖出去打成了", m.Played.Contains(c) || G.Table.Contains(c)); yield return Shot("打出去以后");
            }

            // 抢铃：手里有接得上的响铃牌就先打它。客人快、房主慢，两边看到的名次要一样
            Tell("bell_ready_" + host, ""); yield return Until("两边都准备好抢铃", () => Told("bell_ready_" + !host) != null, 45); autoSlap = false;
            for (float t = 0; !G.Bell.On && t < 60; t += Time.unscaledDeltaTime)
            {
                if (G.Phase == RoundPhase.Play && G.Clock > .4f && !T.Round.Paused) for (int s = 0; s < 4; s++) { if (s != G.Turn || (s != Me && !(host && s > 1))) continue; var who = M(s); var ring = who.Hand.FirstOrDefault(c => c.Known && c.Face.Kind == CardKind.Bell && G.Fits(c.Face.Number)); if (ring != null && !who.Frozen && who.Touch == null && !who.Carrying.HasValue) { if (s == Me) { who.BeginTouch(ring.Id, HandSide.Right, who.Now); who.BeginDrag(who.Now); who.EndTouch(true, who.Now); } else who.PlayNow(ring, who.Now); } else if (s == Me) PlayQuick(); }
                yield return null;
            }
            Expect("有人打出响铃牌", G.Bell.On); yield return Wait(.3f); yield return Shot("准备抢铃"); yield return Until("铃响了", () => G.Bell.Phase == BellPhase.Slap, 5); yield return Until("看准了再拍", () => G.Bell.Clock > (host ? .95f : .22f) || G.Bell.Phase != BellPhase.Slap, 3); yield return Tap(Key.Space); Expect("拍到了，" + G.Bell.TimeOf(Me) + " 毫秒", G.Bell.TimeOf(Me) > 0); yield return Shot("拍下去");
            yield return Until("亮名次", () => G.Bell.Phase == BellPhase.Result, 5); int slow = G.Bell.Loser; string rank = slow + "|" + string.Join(",", G.Seats.Select(s => G.Bell.TimeOf(s))); Tell("bell_" + host, rank); Expect("房主最慢（或者哪位没拍）：" + rank, slow == 0 || (slow > 1 && G.Bell.TimeOf(slow) < 0)); yield return Wait(.3f); yield return Shot("名次"); yield return Until("两边名次一样", () => Told("bell_" + !host) == rank, 5); yield return Until("抢完接着打", () => !G.Bell.On, 6); autoSlap = true;

            // 房主藏牌，客人当警长，看到了就吹哨、指房主。两边都要听到哨、看到判定，警徽交给房主
            Tell("caught_ready_" + host, ""); yield return Until("两边都准备好抓人", () => Told("caught_ready_" + !host) != null, 45); var law = T.Sheriff.Game; var thief = M(0);
            if (host)
            {
                yield return Calm(); yield return Until("手空着", () => !thief.Frozen && thief.Touch == null && !T.Round.Paused, 20); var c = thief.Hand[1]; thief.BeginTouch(c.Id, HandSide.Left, thief.Now); thief.EndTouch(false, thief.Now); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftShift)); yield return Wait(.1f); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftShift, Key.D));
                yield return Until("被哨声打断", () => law.Phase == SheriffPhase.Shout, 4); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Shot("被抓现场");
            }
            else
            {
                yield return Until("看到房主在藏牌", () => thief[HandSide.Left].Hides, 30); yield return Wait(.5f); Expect("能吹哨", law.CanBlow(Me)); yield return Tap(Key.F); yield return Until("哨响了", () => law.Phase == SheriffPhase.Shout, 3); yield return Until("可以指人", () => law.Phase == SheriffPhase.Pointing, 4); yield return Aim(() => T.Table.SeatRoot(0).TransformPoint(new Vector3(0, 1.2f, 0))); yield return Shot("我在指人"); yield return Tap(Key.Digit1 + T.Sheriff.Others.IndexOf(0));
            }
            yield return Until("判了：指对了", () => law.Phase == SheriffPhase.Verdict && law.Verdict == SheriffVerdict.Right && law.Target == 0, 9); Expect("被抓的牌回到房主手里", law.Returned > 0 && thief.Hand.Any(c => c.Id == law.Returned)); yield return Wait(.4f); yield return Shot("判完"); yield return Until("警徽到了房主面前", () => law.Sheriff == 0 && law.Phase == SheriffPhase.Watching, 8);
            Say("延迟 " + app.Rooms.GetType().Name + " " + ((NetRoomService)app.Rooms).Ping + " 毫秒");

            // 两边都加快打完
            Time.timeScale = 4; for (float t = 0; t < 60 && G.Phase != RoundPhase.Over; t += Time.unscaledDeltaTime) { PlayQuick(); yield return null; } Time.timeScale = 1; Expect("打完了，赢家 " + G.Winner, G.Phase == RoundPhase.Over); yield return Wait(1); string sum = Sum(); Tell("sum_" + host, sum); yield return Shot("有人赢了"); yield return Until("两边的牌一张不差", () => Told("sum_" + !host) == sum, 6); if (errors > 0) Say("自己 " + sum + "\n对方 " + Told("sum_" + !host));
            if (!host) Expect("看不到别人手里的牌", T.Hands.Where(h => h.Setup.Seat != Me).All(h => M(h.Setup.Seat).Hand.All(c => !c.Known)));
            yield return Until("去结算", () => app.Page is ResultPage, 20); yield return Shot("结算"); yield return Click("Btn_再来一局"); yield return Until("回到候场", () => app.Page is LobbyPage && app.Rooms.Room.Phase == RoomPhase.Lobby, 15); yield return Shot("又在候场");

            // 第二局：房主中途走掉
            yield return EnterTable("（第二局）"); yield return Wait(1.5f);
            if (host) { yield return Tap(Key.Escape); yield return Wait(.3f); yield return Shot("牌桌菜单"); yield return Click("Leave"); yield return Wait(.2f); yield return Click("Btn_离开"); yield return Until("回到主菜单", () => app.Page is MenuPage, 15); Expect("房间没了", app.Rooms.Room == null); }
            else { yield return Until("房主走了，平安回到主菜单", () => app.Page is MenuPage && app.DialogOpen, 30); yield return Shot("房主走了"); Expect("房间没了", app.Rooms.Room == null); }
            Say("走完，问题数 " + errors); yield return Wait(.5f); Application.Quit(errors == 0 ? 0 : 1);
        }
    }
}
#endif
