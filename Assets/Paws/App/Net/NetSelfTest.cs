#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 房主开门，客人填码进来，在大堂里一起走走、说说话，客人叫大家坐下，打一整局，对一遍两边的牌；回大堂，房主再叫一局，房主中途走掉，看客人有没有平安回到主菜单。只连这台电脑自己。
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
            HandsPerformer.Peace = true; foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d); keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse"); keys.MakeCurrent(); mouse.MakeCurrent();
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + s); } }; app = FlowRunner.Ensure(); StartCoroutine(Guard());
        }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(330); Say("超时，停在 " + (app.Page != null ? app.Page.GetType().Name : app.AtHall ? "大堂" : "牌桌")); Application.Quit(3); }
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(dir, "result.txt"), log); }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what + (ok || T == null || T.Round == null ? "" : $"　现在：{G.Phase} 轮到 {G.Turn} 桌上 {G.Number} 警长 {T.Sheriff.Game.Sheriff} {T.Sheriff.Game.Phase}")); }
        IEnumerator Until(string what, Func<bool> done, float most) { for (float t = 0; !done() && t < most; t += Time.unscaledDeltaTime) yield return null; Expect(what, done()); }
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        /// <summary>加 -lang de 时用外语跑：屏幕上除了两位的名字，不许有中文。对方那边是中文，发来的话也要翻好。</summary>
        void Foreign(string n) { if (!Lang.Latin) return; var zh = FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled).Select(t => t.text.Replace("房主老周", "").Replace("朋友阿珍", "").Replace("中文", "")).Where(t => t.Any(c => c >= 0x3001 && c <= 0x9FFF)).ToList(); Expect(Lang.Now + " " + n + " 没有漏翻的中文 " + string.Join(" / ", zh), zh.Count == 0); }
        /// <summary>加 -batchmode 跑就不弹窗口，也就截不了图，别的照查。</summary>
        IEnumerator Shot(string n) { Foreign(n); if (Application.isBatchMode) yield break; yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, (++shots).ToString("00") + "_" + n + ".png"), t.EncodeToPNG()); Destroy(t); }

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
        IEnumerator Aim(Func<Vector3> target, bool down = false) { float t = 0; for (int i = 0; i < 40 || t < .9f; i++) { Vector2 p = T.Cam.Camera.WorldToScreenPoint(target()); yield return Point(Vector2.Lerp(at, p, .24f), down); t += Time.unscaledDeltaTime; } }   // 不弹窗口时一秒几百帧，光数帧数的话头还没转到位
        IEnumerator Tap(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Wait(.05f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.05f); }

        TableScene T; RoundGame G => T.Round.Game; int Me => T.Round.Me; HandsModel M(int seat) => ((HandsController)T.Hands.First(h => h.Setup.Seat == seat)).Model; HandsController Mine => (HandsController)T.Hands.First(h => h.Setup.IsLocal);
        bool MyChance { get { var m = M(Me); return G.Phase == RoundPhase.Play && G.Turn == Me && !T.Round.Paused && !m.Frozen && m.Touch == null && m.Flight == null && m.Hiding == null; } }
        /// <summary>不用鼠标，直接打一张能打的，没有就摸。走的是和鼠标一样的操作，一样会发给房主。</summary>
        void PlayQuick() { if (!MyChance) return; var m = M(Me); if (!G.CanPlay(Me)) { G.Draw(Me); return; } var c = m.Hand.First(x => G.Fits(Me, x)); if (m.BeginTouch(c.Id, m.Now)) { m.BeginDrag(m.Now); m.EndTouch(true, m.Now); } }
        /// <summary>平时有人打响铃牌，替自己拍一下，不耽误别的检查。专门查抢铃时关掉。</summary>
        /// <summary>本来就该认得的牌：打到桌上过的、被抓时亮给全桌看的、从我手里抽走的。</summary>
        readonly HashSet<int> fair = new HashSet<int>();
        void Watch() { foreach (var c in G.Table) fair.Add(c.Id); if (T.Sheriff.Game.Returned > 0) fair.Add(T.Sheriff.Game.Returned); if (G.Trick.Card > 0 && G.Trick.From == Me) fair.Add(G.Trick.Card); foreach (var c in M(Me).Hand) fair.Add(c.Id); }
        /// <summary>前半场要查的东西多，谁快出完了就先从牌堆补几张，免得还没查到抢铃和抓人，牌局就先打完了。</summary>
        bool topUp = true; void TopUp() { if (!host || !topUp || T == null || T.Round == null || G.Phase != RoundPhase.Play || G.Bell.On || T.Round.Paused) return; foreach (int s in G.Seats) { var m = M(s); while (m.Hand.Count < 4 && m.Touch == null && m.Flight == null && m.Hiding == null && T.Pile.Count > 0 && m.Draw(T.Pile) != null) { } } }
        bool autoSlap = true; void LateUpdate() { TopUp(); if (T != null && T.Round != null && G.Phase == RoundPhase.Play) Watch(); if (autoSlap && T != null && T.Round != null && G.Bell.Phase == BellPhase.Slap && G.Bell.Clock > .35f) G.Slap(Me); }
        /// <summary>等到轮到真人、没人在抢铃：接下来十几秒没人出牌，手不会忽然被定住。</summary>
        IEnumerator Calm() { for (float t = 0; t < 60; t += Time.unscaledDeltaTime) { bool person = G.Turn == 0 || G.Turn == 1; if (G.Phase == RoundPhase.Play && !G.Bell.On && person && G.Clock < 5 && !T.Round.Paused) yield break; if (person && G.Clock >= 5) PlayQuick(); yield return null; } }
        string Sum() => G.Winner + "|" + string.Join(",", G.Table.Select(c => c.Id + ":" + c.Face.ArtName)) + "|" + T.Pile.Count + "|" + string.Join(";", G.Seats.Select(s => string.Join(",", M(s).Hand.Select(c => c.Id)) + "/" + string.Join(",", M(s).Hidden.Select(c => c.Id))));

        HallScene H; HallFolk Pal => H.Folk.FirstOrDefault(); void Heard(byte[] data, int from) => voices++;
        /// <summary>大堂里：看得到对方；我走，他那边看到我走；转过去看着他；说话听得到，他的嘴也在动。</summary>
        IEnumerator Stroll()
        {
            H = FindFirstObjectByType<HallScene>(); ((ITableWire)app.Rooms).Voice += Heard; yield return Until("看得到对方站在大堂里", () => Pal != null, 25); yield return Wait(.8f); Tell("here_" + host, ""); yield return Until("两边都看到了", () => Told("here_" + !host) != null, 30); Expect("两个人没站在一块儿 " + (Pal.At - H.Me.At).magnitude.ToString("0.0") + " 米", (Pal.At - H.Me.At).magnitude > .5f);
            foreach (bool who in new[] { true, false })
            {
                if (who == host) { yield return Until("对方在看", () => Told("watch_" + who) != null, 20); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W)); yield return Wait(1.1f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.6f); Tell("walked_" + who, H.Me.At.x + "|" + H.Me.At.z + "|" + H.Me.Yaw); }
                else { var a = Pal.At; float jump = 0, top = 0; Vector3 last = a; Tell("watch_" + who, ""); bool shot = false; for (float t = 0; Told("walked_" + who) == null && t < 20; t += Time.unscaledDeltaTime) { yield return null; jump = Mathf.Max(jump, (Pal.At - last).magnitude); last = Pal.At; top = Mathf.Max(top, Pal.Walker.Speed); if (!shot && top > 1.8f) { shot = true; yield return Shot("他在走"); last = Pal.At; } } yield return Wait(.5f); var to = Told("walked_" + who).Split('|').Select(float.Parse).ToArray(); Expect("看到他走了 " + (Pal.At - a).magnitude.ToString("0.0") + " 米，最快 " + top.ToString("0.0") + "，一帧最多挪 " + (jump * 100).ToString("0") + " 厘米", (Pal.At - a).magnitude > 1.5f && top > 1.6f && jump < .4f); Expect("停在同一个地方，差 " + ((Pal.At - new Vector3(to[0], 0, to[1])).magnitude * 100).ToString("0") + " 厘米", (Pal.At - new Vector3(to[0], 0, to[1])).magnitude < .06f); }
                Tell("seen_" + who + "_" + host, ""); yield return Until("两边都看完", () => Told("seen_" + who + "_" + !host) != null, 20);
            }
            for (int i = 0; i < 60; i++) { var d = Pal.At - H.Me.At; float off = Mathf.DeltaAngle(H.Me.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(Mathf.Clamp(off * 3, -60, 60), 0) }); yield return null; yield return null; }
            FakeMic.Speak = true; float open = 0; for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) { open = Mathf.Max(open, Pal.Walker.Root.GetComponentInChildren<ITalker>().Open); if (t > .9f && open > .3f && voices > 0 && shots < 90) { yield return Shot("面对面说话"); shots += 90; } yield return null; } FakeMic.Speak = false; shots %= 90; yield return Wait(.5f); Expect("大堂里听得到对方 " + voices + " 包，他的嘴张到 " + open.ToString("0.00"), voices > 25 && open > .3f); Tell("talked_" + host, ""); yield return Until("两边都说完", () => Told("talked_" + !host) != null, 20); yield return HopAndSmoke(); yield return Fists();
        }

        /// <summary>面对面站着：一个人按空格跳、按住 Q 抽烟，另一个人都看得到。轮流来。</summary>
        IEnumerator HopAndSmoke()
        {
            foreach (bool who in new[] { true, false })
            {
                if (who == host)
                {
                    yield return Until("对方在看我跳", () => Told("look_" + who) != null, 20); Expect("跟前没有位子", H.Near == null); int n = H.Body.Landings; yield return Tap(Key.Space); yield return Until("跳起来，落了地", () => H.Body.Landings == n + 1 && H.Me.Grounded, 3); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Q)); yield return Until("自己手里有烟", () => H.Smoke.Out, 3); yield return Until("对方看到我抽了一口", () => Told("smoked_" + who) != null, 15); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Until("烟收起来了", () => !H.Smoke.Out, 4);
                }
                else
                {
                    float high = 0; int n = Pal.Walker.Landings; /* 截图会卡住几帧，要等他过了最高点再截，不然量到的偏矮 */ bool shot = false; Tell("look_" + who, ""); for (float t = 0; Pal.Walker.Landings == n && t < 12; t += Time.unscaledDeltaTime) { high = Mathf.Max(high, Pal.At.y); if (!shot && high > .3f && Pal.At.y < high - .01f) { shot = true; yield return Shot("他跳起来了"); } yield return null; } Expect("看到他跳了 " + (high * 100).ToString("0") + " 厘米，落了地", high > .36f && high < .44f && Pal.Walker.Landings == n + 1);
                    int puffs = Pal.Walker.Smoke.Puffs; yield return Until("看到他手里有烟", () => Pal.Walker.Smoke.Out, 6); yield return Until("看到他吐了一口", () => Pal.Walker.Smoke.Puffs > puffs, 6); yield return Wait(.35f); yield return Shot("他在抽烟"); Tell("smoked_" + who, ""); yield return Until("看到他把烟收起来", () => !Pal.Walker.Smoke.Out, 8);
                }
                Tell("hopped_" + who + "_" + host, ""); yield return Until("两边都看完了", () => Told("hopped_" + who + "_" + !host) != null, 20);
            }
        }

        /// <summary>还是面对面：一个人按右键揍一拳，两边都看到打中，挨打的那位脸上青了。轮流来。</summary>
        IEnumerator Fists()
        {
            foreach (bool who in new[] { true, false })
            {
                int me = app.Rooms.Room.Me.Peer, him = app.Rooms.Room.Players.First(p => p.Peer != me).Peer, n = H.Fight.Hits; Tell("guard_" + who + "_" + host, ""); yield return Until("都站好了", () => Told("guard_" + who + "_" + !host) != null, 20);
                if (who == host) { yield return Wait(.3f); InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right)); yield return null; yield return null; InputSystem.QueueStateEvent(mouse, new MouseState()); } yield return Until(who == host ? "我的拳头打到他了" : "他一拳打过来了", () => H.Fight.Hits == n + 1, 4); Expect("脸上青了的是挨打的那位", H.Fight.Blue(who == host ? him : me) > 1 && H.Fight.Blue(who == host ? me : him) <= (who ? 0 : 3)); yield return Shot(who == host ? "揍他一拳" : "挨了一拳"); yield return Wait(1);
                Tell("hit_" + who + "_" + host, ""); yield return Until("两边都看到了", () => Told("hit_" + who + "_" + !host) != null, 20);
            }
        }

        /// <summary>二十一点：两个人各挑一张吧凳按空格坐下，用按键打一手。两边看到的牌、注和筹码要一模一样。</summary>
        IEnumerator Twenty()
        {
            var r = app.Rooms; int me = r.Room.Me.Peer, chair = host ? 1 : 4, other = host ? 4 : 1; TwentyTable W() => r.Twenty; var s = H.View.Seats.First(x => x.Game == GameCatalog.Blackjack && x.Chair == chair); H.Me.Put(new Pose(s.Out, Quaternion.LookRotation(s.At - s.Out))); yield return Wait(.5f); yield return Tap(Key.Space);
            yield return Until("两个人都坐上了吧凳", () => W().ChairOf(me) == chair && !W().Seats[other].Empty && H.Me.Seat == s && Pal.Seat != null && Pal.Seat.Chair == other, 12); yield return Wait(1); yield return Shot("二十一点_下注"); yield return Tap(host ? Key.Digit1 : Key.Digit3); yield return Wait(.5f); int bet = W().Of(me).Bet; Expect("加了筹码，押 " + bet, bet == (host ? 600 : 1500)); yield return Tap(Key.E); bool shot = false;
            for (float t = 0; t < 70 && W().Phase != TwentyPhase.Pay; t += Time.unscaledDeltaTime) { if (W().Can(me, TwentyAct.NoInsure, 0)) { yield return Tap(Key.Digit2); yield return Wait(.3f); } else if (W().Can(me, TwentyAct.Stand, 0)) { if (!shot) yield return Shot("二十一点_轮到我"); shot = true; yield return Tap(Key.Digit2); yield return Wait(.3f); } yield return null; }
            Expect("打完一手", W().Phase == TwentyPhase.Pay); yield return Wait(.4f); string sum = string.Join(",", W().House) + "|" + string.Join(";", W().Seats.Select(x => x.Peer + ":" + x.Won + ":" + string.Join("/", x.Hands.Select(h => string.Join(",", h.Cards) + "=" + h.Bet)))) + "|" + string.Join(",", r.Room.Players.OrderBy(p => p.Peer).Select(p => p.Chips)); Expect("自己的筹码对得上 " + r.Room.Me.Chips, r.Room.Me.Worth == Chips.Start + W().Of(me).Won); yield return Shot("二十一点_结账"); Tell("t21_" + host, sum); yield return Until("两边的牌、注、筹码一样 " + sum, () => Told("t21_" + !host) == sum, 10);
            yield return Tap(Key.Space); yield return Until("都站起来了", () => W().ChairOf(me) < 0 && H.Me.Seat == null && Pal.Seat == null, 12); yield return Wait(1);
        }

        // ---- 接进来的小游戏，-netPart party 单独跑 ----
        PartyScene Q;
        /// <summary>小游戏画面里的按钮不归流程管，按名字找到它，用鼠标真的点一下。</summary>
        IEnumerator Press(string n) { var b = FindObjectsByType<PawsButton>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == n); if (b == null) { Expect("找得到按钮 " + n, false); yield break; } Vector2 p = b.GetComponentInParent<Canvas>().worldCamera.WorldToScreenPoint(b.transform.position); yield return Point(p, false); yield return Point(p, true); yield return Point(p, false); }
        IEnumerator SitDown(string mark, bool call)
        {
            if (call) { yield return Tap(Key.G); yield return Click("Game_sample"); yield return Click("Seats4"); yield return Click("Place_train"); yield return Shot("选小游戏"); yield return Click("Go"); } yield return Until("在数了" + mark, () => app.Counting, 40); yield return Wait(.5f); yield return Shot("倒计时");
            yield return Until("小游戏的桌子摆好了" + mark, () => (Q = FindFirstObjectByType<PartyScene>()) != null && app.AtParty && app.Rooms.Party != null, 45); yield return Until("等到对方也坐好才开始" + mark, () => app.Rooms.Party.Stage == PartyStage.Play, 25); Expect("画面没出错", Q.Failed == null);
        }
        IEnumerator PartyWalk()
        {
            var r = app.Rooms; int me = r.Room.Me.Peer; ((ITableWire)r).Voice += Heard; yield return Wait(1); yield return SitDown("", !host); string who = string.Join(",", Q.Setup.People.Select(p => p.Peer + p.AnimalId)); Tell("who_" + host, who); yield return Until("两边坐的是同样几位 " + who, () => Told("who_" + !host) == who, 10); yield return Shot("小游戏_开局");
            FakeMic.Speak = true; yield return Wait(1.2f); FakeMic.Speak = false; yield return Wait(.5f); Expect("小游戏里听得到对方 " + voices + " 包", voices > 25); var room = (Paws.Party.PartyRoom)Q.Room; bool menu = false, mouseDone = false, shot = false, leak = false, cheer = false; int most = 0;
            for (float t = 0; t < 170 && r.Party != null && r.Party.Stage == PartyStage.Play; t += Time.unscaledDeltaTime)
            {
                foreach (var p in Q.Setup.People) if (p.Peer != me && room.Body(p.Peer).Held.Any(c => c != Poker.Hidden)) leak = true; most = Mathf.Max(most, r.Party.OnTable(me)); if (!menu && !host && room.Bar.Keys == "") { menu = true; yield return Tap(Key.Escape); yield return Wait(.3f); yield return Shot("小游戏_客人菜单"); Expect("客人的菜单里不能收桌", app.Page is PartyMenuPage && !app.Reachable().Any(b => b.name == "Close")); yield return Tap(Key.Escape); }
                if (room.Bar.Keys == "12") { yield return Wait(.4f); if (!shot) yield return Shot("小游戏_轮到我"); shot = true; if (!mouseDone) { mouseDone = true; yield return Press("Party_1"); } else yield return Tap(Key.Digit1); yield return Wait(.4f); } if (!cheer && room.Tags.Count > 0 && r.Party != null && r.Party.Purses.All(p => p.OnTable == 0)) { cheer = true; yield return Wait(.5f); yield return Shot("小游戏_比大小"); } yield return null;
            }
            Expect("用鼠标和按键都跟上了，最多押 " + most, mouseDone && most == 200); Expect("没看到别人手里的牌", !leak); Expect("打完了，没作废", r.Party != null && r.Party.Stage == PartyStage.Done && !r.Party.Broken); yield return Wait(.6f); Expect("名次亮出来了", Q.Curtain.Now == PartySheet.Ranking); yield return Shot("小游戏_名次"); string sum = string.Join(",", r.Party.Purses.Select(p => p.Peer + ":" + p.Chips + ":" + p.Net)); Tell("psum_" + host, sum); yield return Until("两边的名次和筹码一样 " + sum, () => Told("psum_" + !host) == sum, 8); if (host) yield return Press("PartyHome");
            yield return Until("一起回到大堂", () => app.AtHall && app.Page == null && r.Room.Phase == RoomPhase.Lobby, 25); string purse = string.Join(",", r.Room.Players.OrderBy(p => p.Peer).Select(p => p.Peer + ":" + p.Chips)); Tell("ppurse_" + host, purse); yield return Until("筹码带回了大堂，两边一样 " + purse, () => Told("ppurse_" + !host) == purse, 25); Expect("我的筹码对得上", sum.Contains(me + ":" + r.Room.Me.Chips + ":")); yield return Wait(1); yield return Shot("又在大堂");
            // 第二局：客人打到一半走了，房主接着打，再收桌
            yield return SitDown("（第二局）", host); yield return Wait(2.2f); if (!host) { yield return Tap(Key.Escape); yield return Click("Leave"); yield return Wait(.2f); yield return Shot("小游戏_离开"); yield return Click("Btn_" + Lang.T("离开")); yield return Until("回到主菜单", () => app.Page is MenuPage, 20); Expect("房间没了", r.Room == null); }
            else { yield return Until("看到客人走了", () => r.Party != null && r.Party.Purses.Any(p => p.Gone), 30); yield return Wait(1); yield return Shot("小游戏_客人走了"); Expect("桌子还在，画面没出错", app.AtParty && Q.Failed == null && r.Room.Players.Count == 1); yield return Tap(Key.Escape); yield return Wait(.2f); yield return Shot("小游戏_房主菜单"); yield return Click("Close"); yield return Until("收桌，回到大堂", () => app.AtHall && app.Page == null, 20); }
            Say("走完，问题数 " + errors); yield return Wait(.5f); Application.Quit(errors == 0 ? 0 : 1);
        }

        IEnumerator EnterTable(string mark)
        {
            // 第一局客人叫，第二局房主叫
            bool call = host == (mark != ""); if (call) { yield return Tap(Key.G); yield return Click("Game_" + GameCatalog.Paws); yield return Click("Seats4"); yield return Click("Place_terrace"); if (mark == "") yield return Shot("选游戏"); yield return Click("Go"); } yield return Until("在数了" + mark, () => app.Counting, 40); yield return Wait(.5f); if (mark == "") yield return Shot("倒计时");
            if (mark == "") { if (host) yield return Tap(Key.X); yield return Until("房主喊等一下，两边都停", () => !app.Counting && app.AtHall, 6); yield return Wait(1); if (call) { yield return Tap(Key.G); yield return Click("Go"); } yield return Until("又在数了", () => app.Counting, 20); }
            yield return Until("牌桌摆好了" + mark, () => (T = FindFirstObjectByType<TableScene>()) != null && T.Net != null && app.AtTable, 45); yield return Until("等到对方坐好才开始" + mark, () => !T.Round.Waiting && (host || T.Net.Guest.Synced), 30);
        }

        IEnumerator Walk()
        {
            app.BootReady(); yield return Until("启动", () => app.Page != null, 15); app.Me.Name = host ? "房主老周" : "朋友阿珍"; app.Me.AnimalId = host ? "fox" : "cat"; app.Me.Look = host ? new AnimalLook { Hat = "fedora" } : new AnimalLook { Glasses = "round" }; app.SaveProfile(); GameSettings.Current.Voice = 1; GameSettings.Current.VoiceVolume = .2f; app.Show(new MenuPage()); FakeMic.Speak = false;
            if (host)
            {
                yield return Click("Btn_" + Lang.T("开一局")); yield return Click("Seats4"); yield return Click("Place_terrace"); yield return Shot("开桌"); yield return Click("Go"); yield return Until("开好了，在大堂", () => app.AtHall && app.Page == null, 25); Tell("code", app.Rooms.Room.Code); yield return Tap(Key.Tab); yield return Shot("前台_等人"); yield return Tap(Key.Escape); yield return Until("朋友进来了", () => app.Rooms.Room.Players.Count == 2, 60);
            }
            else
            {
                yield return Click("Btn_" + Lang.T("输入房间码")); yield return Shot("加入"); yield return Until("拿到房间码", () => Told("code") != null, 60); app.PageLayer.GetComponentInChildren<UnityEngine.UI.InputField>().text = Told("code"); yield return Click("Join"); yield return Until("填码就进来了", () => app.AtHall && app.Page == null, 25);
            }
            if (Arg("-netPart") == "party") { yield return PartyWalk(); yield break; }
            yield return Stroll(); yield return Twenty(); yield return EnterTable(""); voices = 0; ((ITableWire)app.Rooms).Voice -= Heard; T.Net.Wire.Voice += Heard; if (host) Tell("star", Enumerable.Range(0, 4).First(G.IsSheriffCard).ToString());

            // 抽身份：警长那张留给客人，这样后面藏牌、抓人每次都一样。真打的时候谁也不知道是哪张
            yield return Until("知道哪张是警长", () => Told("star") != null, 5); int.TryParse(Told("star"), out int star); int want = host ? (star + 1) % 4 : star; yield return Tap(Key.Digit1 + want); yield return Until("抽到了第 " + (want + 1) + " 张", () => G.SlotOf(Me) == want, 3); yield return Shot("抽身份");
            yield return Until("一起翻身份", () => G.Phase == RoundPhase.Reveal, 20); yield return Wait(1.2f); yield return Shot("翻身份"); yield return Until("发完牌开打", () => G.Phase == RoundPhase.Play, 12); Tell("sheriff_" + host, G.Sheriff.ToString()); yield return Until("两边警长是同一位", () => Told("sheriff_" + !host) == G.Sheriff.ToString(), 5); Expect("客人是警长", G.Sheriff == 1);

            // 语音：两边都说一秒，两边都听得到
            FakeMic.Speak = true; yield return Wait(1.2f); FakeMic.Speak = false; yield return Wait(.6f); Expect("听得到对方说话 " + voices + " 包", voices > 25); Expect("语音走的快路", ((NetRoomService)app.Rooms).FastVoice);

            // 客人现在是警长：按 D 藏不了。然后房主把警徽要过来，客人才能藏
            var guest = M(1); int hidden = 0; yield return Calm(); if (!host) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D)); yield return Wait(.6f); Expect("当警长时藏不了牌", guest.Hiding == null); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.3f); Tell("tried", ""); }
            else { yield return Until("客人试过了", () => Told("tried") != null, 40); T.Sheriff.Game.Appoint(0); }
            yield return Until("警徽先给房主", () => T.Sheriff.Game.Sheriff == 0, 10);

            // 客人用真的键盘藏一张牌（末尾带着的那张），房主那边也要看到藏好了
            yield return Calm(); if (!host) { yield return Until("手空着", () => !guest.Frozen && guest.Touch == null && !T.Round.Paused, 20); var c = guest.Hand[1]; guest.BeginTouch(c.Id, guest.Now); guest.EndTouch(false, guest.Now); Tell("hiding", ""); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D)); yield return Wait(1); yield return Shot("自己在藏牌"); yield return Wait(1.3f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Wait(.3f); Tell("hidden", guest.Hidden.Count.ToString()); }
            else { yield return Until("看得到朋友在做动作", () => guest.Paw.Action == HandAction.TouchChin, 30); yield return Wait(.8f); yield return Aim(() => T.Table.SeatRoot(1).TransformPoint(new Vector3(0, 1.15f, 0))); yield return Shot("看朋友藏牌"); yield return Until("他藏完了", () => Told("hidden") != null, 12); yield return Wait(.4f); int.TryParse(Told("hidden"), out hidden); Expect("藏了几张，两边一样 " + hidden, guest.Hidden.Count == hidden && hidden == 1); }

            if (host) T.Sheriff.Game.Appoint(1); yield return Until("警徽还给客人", () => T.Sheriff.Game.Sheriff == 1, 10);

            // 客人用鼠标右键揍房主，房主再揍回去：两边都看到拳头和淤青
            float Blue(int seat) { var f = ((HandsController)T.Hands.First(h => h.Setup.Seat == seat)).Setup.Rig.Head.GetComponentInChildren<Paws.Shared.IBruise>(true); return Mathf.Max(f.Left(-1), f.Left(1)); }
            foreach (int who in new[] { 1, 0 })
            {
                Tell("punch_" + who + "_" + host, ""); yield return Until("两边都准备好看拳头", () => Told("punch_" + who + "_" + !host) != null, 45); int to = 1 - who; if (Me == who) { yield return Calm(); yield return Aim(() => T.Table.SeatRoot(to).TransformPoint(new Vector3(0, 1.12f, .04f))); foreach (bool down in new[] { true, false }) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Right, down)); yield return null; yield return null; } }
                yield return Until((Me == who ? "我揍了 " : "被揍了，来自 ") + (Me == who ? to : who), () => M(who).Paw.Target == to, 40); yield return Until("座位 " + to + " 脸上青了", () => Blue(to) > 0, 3); yield return Shot(Me == who ? "我揍他" : "他揍我"); yield return Wait(1);
            }

            // 用鼠标拖一张牌出去；对方看得到牌举起来
            for (float t = 0; t < 40 && !(MyChance && G.CanPlay(Me)); t += Time.unscaledDeltaTime) { if (MyChance) PlayQuick(); yield return null; }
            if (MyChance)
            {
                int before = G.Table.Count; var m = M(Me); var c = m.Hand.Last(x => G.Fits(Me, x)); yield return Aim(() => { var p = Mine.Fan.PoseOf(c); return p.position + p.rotation * new Vector3(-.030f, .045f, 0); }); yield return Point(at, true); var to = new Vector2(Screen.width * .5f, Screen.height * .6f); for (int i = 1; i <= 14; i++) yield return Point(Vector2.Lerp(at, to, .25f), true); yield return Wait(.5f); yield return Shot("拖着一张牌"); yield return Point(at, false); yield return Wait(.8f); Expect("拖出去打成了", m.Played.Contains(c) || G.Table.Contains(c)); yield return Shot("打出去以后");
            }

            // 抢铃：手里有接得上的响铃牌就先打它。客人快、房主慢，两边看到的名次要一样
            Tell("bell_ready_" + host, ""); yield return Until("两边都准备好抢铃", () => Told("bell_ready_" + !host) != null, 45); autoSlap = false;
            for (float t = 0; !G.Bell.On && t < 60; t += Time.unscaledDeltaTime)
            {
                if (G.Phase == RoundPhase.Play && G.Clock > .4f && !T.Round.Paused) for (int s = 0; s < 4; s++) { if (s != G.Turn || (s != Me && !(host && s > 1))) continue; var who = M(s); var ring = who.Hand.FirstOrDefault(c => c.Known && c.Face.Kind == CardKind.Bell && G.Fits(c.Face.Number)); if (ring != null && !who.Frozen && who.Touch == null && who.Hiding == null) { if (s == Me) { who.BeginTouch(ring.Id, who.Now); who.BeginDrag(who.Now); who.EndTouch(true, who.Now); } else who.PlayNow(ring, who.Now); } else if (s == Me) PlayQuick(); }
                yield return null;
            }
            Expect("有人打出响铃牌", G.Bell.On); yield return Wait(.3f); yield return Shot("准备抢铃"); yield return Until("铃响了", () => G.Bell.Phase == BellPhase.Slap, 5); yield return Until("看准了再拍", () => G.Bell.Clock > (host ? .95f : .22f) || G.Bell.Phase != BellPhase.Slap, 3); yield return Tap(Key.Space); Expect("拍到了，" + G.Bell.TimeOf(Me) + " 毫秒", G.Bell.TimeOf(Me) > 0); yield return Shot("拍下去");
            yield return Until("亮名次", () => G.Bell.Phase == BellPhase.Result, 5); int slow = G.Bell.Loser; string rank = slow + "|" + string.Join(",", G.Seats.Select(s => G.Bell.TimeOf(s))); Tell("bell_" + host, rank); Expect("房主最慢（或者哪位没拍）：" + rank, slow == 0 || (slow > 1 && G.Bell.TimeOf(slow) < 0)); yield return Wait(.3f); yield return Shot("名次"); yield return Until("两边名次一样", () => Told("bell_" + !host) == rank, 5); yield return Until("抢完接着打", () => !G.Bell.On, 6); autoSlap = true;

            // 房主藏牌，客人当警长，看到了就吹哨、指房主。两边都要听到哨、看到判定，警徽交给房主
            Tell("caught_ready_" + host, ""); yield return Until("两边都准备好抓人", () => Told("caught_ready_" + !host) != null, 45); var law = T.Sheriff.Game; var thief = M(0);
            if (host)
            {
                yield return Calm(); yield return Until("手空着", () => !thief.Frozen && thief.Touch == null && !T.Round.Paused, 20); var c = thief.Hand[1]; thief.BeginTouch(c.Id, thief.Now); thief.EndTouch(false, thief.Now); InputSystem.QueueStateEvent(keys, new KeyboardState(Key.D));
                yield return Until("被哨声打断", () => law.Phase == SheriffPhase.Shout, 4); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Shot("被抓现场");
                var pal = T.Hands.Cast<HandsController>().First(h => h.Setup.Seat == 1); float Off() { var d = T.Table.SeatRoot(1).InverseTransformPoint(T.Table.SeatRoot(0).TransformPoint(SeatMetrics.HeadCenter)) - SeatMetrics.HeadCenter; return Mathf.Abs(Mathf.DeltaAngle(pal.Seen.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)); }
                yield return Until("朋友看着我，我这边他的头也朝着我", () => pal.Seen.Eyes && Off() < 16 && Mathf.Abs(Mathf.DeltaAngle(0, pal.Setup.Rig.Head.localEulerAngles.y)) > 18, 8); yield return Shot("朋友转头看我");
            }
            else
            {
                yield return Until("看到房主在藏牌", () => thief.Hiding != null, 30); yield return Wait(.5f); Expect("能吹哨", law.CanBlow(Me)); yield return Tap(Key.F); yield return Until("哨响了", () => law.Phase == SheriffPhase.Shout, 3); yield return Until("可以指人", () => law.Phase == SheriffPhase.Pointing, 4); yield return Aim(() => T.Table.SeatRoot(0).TransformPoint(new Vector3(0, 1.2f, 0))); yield return Shot("我在指人"); yield return Tap(Key.Digit1 + T.Sheriff.Others.IndexOf(0));
            }
            yield return Until("判了：指对了", () => law.Phase == SheriffPhase.Verdict && law.Verdict == SheriffVerdict.Right && law.Target == 0, 9); Expect("被抓的牌回到房主手里", law.Returned > 0 && thief.Hand.Any(c => c.Id == law.Returned)); yield return Wait(.4f); yield return Shot("判完"); yield return Until("开始交警徽", () => law.Phase == SheriffPhase.Passing && law.Sheriff == 1, 4); yield return Wait(1.2f); yield return Shot("别警徽"); yield return Until("警徽别到了房主胸口", () => law.Sheriff == 0 && law.Phase == SheriffPhase.Watching, 8);
            Say("延迟 " + app.Rooms.GetType().Name + " " + ((NetRoomService)app.Rooms).Ping + " 毫秒");

            // 两边都加快打完
            topUp = false;
            int purse = app.Rooms.Room.Me.Chips; string chips = ""; string Purses() => string.Join(",", app.Rooms.Room.Players.OrderBy(p => p.Peer).Select(p => p.Peer + ":" + p.Chips + ":" + p.Debt));
            Time.timeScale = 4; for (float t = 0; t < 130 && G.Phase != RoundPhase.Over; t += Time.unscaledDeltaTime) { PlayQuick(); yield return null; } Time.timeScale = 1; Expect("打完了，赢家 " + G.Winner, G.Phase == RoundPhase.Over); yield return Wait(1); string sum = Sum(); Tell("sum_" + host, sum); yield return Shot("有人赢了"); yield return Until("两边的牌一张不差", () => Told("sum_" + !host) == sum, 6); if (errors > 0) Say("自己 " + sum + "\n对方 " + Told("sum_" + !host));
            if (!host) { var leaked = T.Hands.Where(h => h.Setup.Seat != Me).SelectMany(h => M(h.Setup.Seat).Hand).Where(c => c.Known && !fair.Contains(c.Id)).Select(c => c.Id + ":" + c.Face.ArtName).ToArray(); Expect("除了亮出来过的 " + fair.Count + " 张，认不出别人手里的牌 " + string.Join(",", leaked), leaked.Length == 0); }
            {   // 筹码：账单和各人剩的牌对得上，两台电脑上每个人的数一样
                var bill = G.Bill; Expect("算出了账单，一共 " + (bill != null ? bill.Total : 0), bill != null && bill.Lines.Count == G.Seats.Count() - 1 && bill.Lines.All(l => l.Cards == M(l.Seat).Hand.Count && l.Paid == l.Due)); yield return Until("我的筹码按账单变了", () => app.Rooms.Room.Me.Chips == purse + bill.NetOf(Me), 4); chips = Purses(); Tell("purse_" + host, chips); yield return Until("两边的筹码一样 " + chips, () => Told("purse_" + !host) == chips, 6); Expect("左上角的积分板跟着变了", app.Page != null || app.Board.Showing && app.Board.Rows.Any(r => r.Peer == app.Rooms.Room.Me.Peer && r.Chips == app.Rooms.Room.Me.Chips));
            }
            { int hits = T.Punches.Hits, foe = host ? 1 : 0; bool swung = false; for (float t = 0; !swung && t < 2.5f && app.Page == null; t += Time.unscaledDeltaTime) { swung = M(Me).Punch(foe, M(Me).Now); yield return null; } Expect("打完了还能揍对方", swung); yield return Until("两边的拳头都看得到", () => T == null || T.Punches.Hits >= hits + 2, 3); yield return Shot("打完互揍"); }
            yield return Until("去结算", () => app.Page is ResultPage, 20); yield return Shot("结算"); yield return Click("Again"); yield return Until("回到大堂", () => app.AtHall && app.Page == null && app.Rooms.Room.Phase == RoomPhase.Lobby, 25); H = FindFirstObjectByType<HallScene>(); yield return Until("又看到对方了", () => H.Folk.Count() == 1, 25); yield return Wait(.5f); yield return Shot("又在大堂");
            {   // 筹码带回大堂，送朋友 500
                Expect("回来以后筹码还是那些 " + Purses(), Purses() == chips); int had = app.Rooms.Room.Me.Chips; Tell("back_" + host, ""); yield return Until("对方也回来了", () => Told("back_" + !host) != null, 25); if (host) Expect("送给朋友 500", app.Rooms.Give(Pal.Peer, 500).Ok); yield return Until("两边都看到送了 500", () => app.Rooms.Room.Me.Chips == had + (host ? -500 : 500), 6); yield return Wait(.6f); yield return Shot("送了筹码"); string after = Purses(); Tell("gave_" + host, after); yield return Until("两边的筹码还是一样 " + after, () => Told("gave_" + !host) == after, 6);
            }

            // 第二局：房主中途走掉
            yield return EnterTable("（第二局）"); yield return Wait(1.5f);
            if (host) { yield return Tap(Key.Escape); yield return Wait(.3f); yield return Shot("牌桌菜单"); yield return Click("Leave"); yield return Wait(.2f); yield return Click("Btn_" + Lang.T("离开")); yield return Until("回到主菜单", () => app.Page is MenuPage, 15); Expect("房间没了", app.Rooms.Room == null); }
            else { yield return Until("房主走了，平安回到主菜单", () => app.Page is MenuPage && app.DialogOpen, 30); yield return Shot("房主走了"); Expect("房间没了", app.Rooms.Room == null); }
            Say("走完，问题数 " + errors); yield return Wait(.5f); Application.Quit(errors == 0 ? 0 : 1);
        }
    }
}
#endif
