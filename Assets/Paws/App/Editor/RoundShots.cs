using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>一局牌的截图：抽身份、发牌、出牌、摸牌、赢了。手动推进时间摆拍。</summary>
    static class RoundShots
    {
        const float Dt = 1f / 60;
        static RoundGame G(TableScene t) => t.Round.Game;
        static HandsController H(TableScene t, int seat) => (HandsController)t.Hands[seat];
        static TableScene Make(int seats, int seed = 20261224) { var t = new GameObject("Table").AddComponent<TableScene>(); var s = TableSession.Default(seats); s.FullRound = true; s.Seed = seed; t.Build(s); t.Cam.Camera.aspect = 16f / 9; foreach (HandsController h in t.Hands) h.AutoPerform = false; t.Round.AutoPlay = false; Run(t, .9f); return t; }
        static void Run(TableScene t, float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) { t.Sheriff.Advance(Dt); t.Round.Advance(Dt); foreach (HandsController h in t.Hands) h.Advance(Dt); t.Sheriff.MoveBadge(Dt); t.Round.Refresh(Dt); } t.PileView.Refresh(); t.Sheriff.View.Refresh(Dt); }
        /// <summary>抽好身份，让 sheriff 号座位当警长。</summary>
        static TableScene Open(int seats, int sheriff, float after = 0)
        {
            var t = Make(seats, 20261224 + shift); int slot = Enumerable.Range(0, seats).First(G(t).IsSheriffCard); G(t).TakeRole(sheriff, slot); foreach (int s in G(t).Seats) if (s != sheriff) G(t).TakeAnyRole(s); Run(t, after > 0 ? after : RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .3f); return t;
        }
        /// <summary>轮到谁就替谁打一张，number 是 0 就随便。</summary>
        static bool Play(TableScene t, int number = 0, float wait = .7f)
        {
            int s = G(t).Turn; var m = H(t, s).Model; var c = m.Hand.FirstOrDefault(x => G(t).Fits(s, x) && (number == 0 || x.Face.Number == number)); bool did = c != null && m.PlayNow(c, m.Now); if (!did) G(t).Draw(s); Run(t, wait); while (G(t).Busy != null) Run(t, .2f); return did;
        }
        static Camera Cam(TableScene t) { t.Round.Refresh(0); return t.Cam.Camera; }
        /// <summary>打到响铃牌落桌。from 是谁打的，-1 随便；后面自己推进时间。</summary>
        static TableScene Rung(int seats, int from, int me = 0)
        {
            for (int seed = 1; ; seed++)
            {
                var t = Open(seats, from); var m = H(t, from).Model; var c = m.Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Bell); if (c == null) { Object.DestroyImmediate(t.gameObject); shift++; continue; } shift = 0; m.PlayNow(c, m.Now); Run(t, .7f); return t;
            }
        }
        static int shift;
        /// <summary>from 号打出这种特殊牌，已经落桌，手也收好了。</summary>
        static TableScene Trick(int seats, int from, CardKind kind) { for (; ; ) { var t = Open(seats, from); var m = H(t, from).Model; var c = m.Hand.FirstOrDefault(x => x.Face.Kind == kind); if (c == null) { Object.DestroyImmediate(t.gameObject); shift++; continue; } shift = 0; m.PlayNow(c, m.Now); Run(t, .75f); return t; } }
        [PawsShot("round_i_extra")] static Camera ExtraOther() { var t = Trick(4, 2, CardKind.Extra); Run(t, .75f); return Cam(t); }
        [PawsShot("round_i_extra6")] static Camera ExtraMine() { var t = Trick(6, 0, CardKind.Extra); Run(t, 1.1f); return Cam(t); }
        /// <summary>me 手里有没有同数字的，都摆出来看。</summary>
        static TableScene Stick(int seats, int from, bool mine) { for (int k = 0; ; k += 3) { shift = k; var t = Trick(seats, from, CardKind.Stick); bool have = H(t, 0).Model.Hand.Any(c => c.Face.Number == G(t).Number && c.Face.Kind == CardKind.Normal); if (have == mine) return t; Object.DestroyImmediate(t.gameObject); } }
        [PawsShot("round_k_stick_can")] static Camera StickCan() { var t = Stick(4, 1, true); Run(t, .5f); return Cam(t); }
        [PawsShot("round_k_stick_wait6")] static Camera StickWait() { var t = Stick(6, 2, false); Run(t, .5f); return Cam(t); }
        [PawsShot("round_k_stuck")] static Camera Stuck() { var t = Stick(4, 1, true); Run(t, .3f); var m = H(t, 0).Model; m.PlayNow(m.Hand.First(c => c.Face.Number == G(t).Number && c.Face.Kind == CardKind.Normal), m.Now); Run(t, .8f); return Cam(t); }
        [PawsShot("round_i_choose")] static Camera Choose() { var t = Trick(4, 0, CardKind.Draw); t.Round.View.Trick.Hover = 2; Run(t, .5f); return Cam(t); }
        [PawsShot("round_i_choose6")] static Camera Choose6() { var t = Trick(6, 0, CardKind.Draw); t.Round.View.Trick.Hover = 4; Run(t, .5f); return Cam(t); }
        [PawsShot("round_i_chosen")] static Camera Chosen() { var t = Trick(5, 0, CardKind.Draw); G(t).Choose(0, 3); Run(t, .6f); return Cam(t); }
        [PawsShot("round_i_pick")] static Camera PickOne() { var t = Trick(4, 1, CardKind.Draw); G(t).Choose(1, 0); Run(t, .4f); t.Round.View.Trick.Hover = 3; Run(t, .3f); return Cam(t); }
        [PawsShot("round_i_took")] static Camera Took() { var t = Trick(4, 1, CardKind.Draw); G(t).Choose(1, 0); Run(t, .4f); G(t).Pick(0, H(t, 1).Model.Hand[3].Id); Run(t, .75f); return Cam(t); }
        [PawsShot("round_i_lost")] static Camera LostOne() { var t = Trick(4, 0, CardKind.Draw); G(t).Choose(0, 1); Run(t, .4f); G(t).Pick(1, H(t, 0).Model.Hand[3].Id); Run(t, .7f); return Cam(t); }
        [PawsShot("round_i_watch6")] static Camera Watch() { var t = Trick(6, 2, CardKind.Draw); G(t).Choose(2, 4); Run(t, .6f); return Cam(t); }
        [PawsShot("round_j_stamp")] static Camera Stamp()
        {
            for (; ; shift++) { var t = Open(4, 3); var m = H(t, 0).Model; var c = m.Hand.FirstOrDefault(x => x.Face.Kind == CardKind.Ledger); if (c == null) { Object.DestroyImmediate(t.gameObject); continue; } shift = 0; while (m.Hand.Count > 3) { var x = m.Hand.First(y => y != c); m.Give(x); H(t, 2).Model.Receive(x); } m.Stamp(c); m.BeginTouch(c.Id, m.Now); m.EndTouch(false, m.Now); Run(t, .6f); return Cam(t); }
        }
        static void ToRing(TableScene t) { while (G(t).Bell.Phase == BellPhase.Ready) Run(t, Dt); }
        static void Slap(TableScene t, params int[] ms) { for (int i = 0; i < ms.Length; i++) if (ms[i] > 0) G(t).SlapFor(i, ms[i]); }

        [PawsShot("round_a_roles4")] static Camera Roles4() { var t = Make(4); t.Round.Roles.Hover = 1; Run(t, .3f); return Cam(t); }
        [PawsShot("round_a_roles6")] static Camera Roles6() { var t = Make(6); G(t).TakeRole(2, 4); G(t).TakeRole(5, 0); Run(t, .9f); return Cam(t); }
        [PawsShot("round_a_waiting")] static Camera Waiting() { var t = Make(4); G(t).TakeRole(0, 2); G(t).TakeRole(1, 0); Run(t, 1f); return Cam(t); }
        [PawsShot("round_b_sheriff")] static Camera ImSheriff() => Cam(Open(4, 0, 1.3f));
        [PawsShot("round_b_citizen")] static Camera ImCitizen() => Cam(Open(5, 2, 1.3f));
        [PawsShot("round_c_deal")] static Camera Deal() => Cam(Open(4, 0, RoundTiming.RevealSeconds + .95f));
        [PawsShot("round_d_first")] static Camera First() => Cam(Open(4, 0, RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .6f));
        [PawsShot("round_d_other")] static Camera Other() { var t = Open(4, 0); Play(t); return Cam(t); }
        [PawsShot("round_d_other6")] static Camera Other6() { var t = Open(6, 1); Play(t); Play(t); return Cam(t); }
        [PawsShot("round_d_pull")] static Camera Pull() { var t = Open(4, 2, 0); var m = H(t, 2).Model; m.BeginTouch(m.Hand[2].Id, m.Now); m.BeginDrag(m.Now); H(t, 2).DragTarget = new Pose(H(t, 2).Setup.Rig.Root.TransformPoint(HandsTuning.PullAt), H(t, 2).Setup.Rig.Root.rotation * Quaternion.Euler(HandsTuning.PullTilt, 0, 0)); Run(t, .4f); return Cam(t); }
        [PawsShot("round_d_slam")] static Camera Slam() { var t = Open(4, 2, 0); var m = H(t, 2).Model; m.PlayNow(m.Hand[2], m.Now); Run(t, .2f); return Cam(t); }
        [PawsShot("round_e_mine")] static Camera Mine() { var t = Open(4, 0); for (int i = 0; i < 40 && !(t.Round.MyTurn && i > 3 && G(t).CanPlay(0) && G(t).Number > 0); i++) Play(t, 0, .5f); Run(t, 1.6f); return Cam(t); }
        [PawsShot("round_e_draw")] static Camera MustDraw() { for (; ; shift++) { var t = Open(4, 1); while (G(t).Turn >= 0 && !(t.Round.MyTurn && !G(t).CanPlay(0))) Play(t, 0, .3f); if (G(t).Turn < 0) { Object.DestroyImmediate(t.gameObject); continue; } shift = 0; Run(t, 1.5f); return Cam(t); } }   // 有的牌局一直到打完我都有牌能出，换一局再找
        [PawsShot("round_e_wrong")] static Camera Wrong() { var t = Open(4, 1); for (int i = 0; i < 8 && !t.Round.MyTurn; i++) Play(t, 0, .4f); Run(t, 1.4f); var m = H(t, 0).Model; var c = m.Hand.First(x => !G(t).Fits(x.Face.Number)); m.BeginTouch(c.Id, m.Now); m.BeginDrag(m.Now); H(t, 0).DragTarget = HandsInput.DragPose(Cam(t), H(t, 0).Setup.Rig.Root, new Vector2(.56f, .55f)); m.DropReady = true; Run(t, .3f); return Cam(t); }
        [PawsShot("round_h_bell_ready")] static Camera BellReady() => Cam(Rung(4, 2));
        [PawsShot("round_h_bell_ready6")] static Camera BellReady6() => Cam(Rung(6, 0));
        [PawsShot("round_h_bell_ring")] static Camera BellRing() { var t = Rung(4, 2); ToRing(t); Run(t, .15f); return Cam(t); }
        [PawsShot("round_h_bell_slap")] static Camera BellSlap() { var t = Rung(4, 2); ToRing(t); Run(t, .3f); Slap(t, 281, 0, 300); Run(t, .16f); return Cam(t); }
        [PawsShot("round_h_bell_side")] static Camera BellSide() { var t = Rung(4, 2); ToRing(t); Run(t, .3f); Slap(t, 281, 290, 300); Run(t, .2f); Cam(t).enabled = false; H(t, 0).Setup.Rig.SetFirstPerson(false); H(t, 0).ShowPublic(true); var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = new Vector3(1.05f, 1.75f, -1.1f); c.transform.LookAt(new Vector3(0, .85f, 0)); c.fieldOfView = 52; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); return c; }
        [PawsShot("round_h_bell_lost")] static Camera BellLost() { var t = Rung(4, 2); ToRing(t); Run(t, .7f); Slap(t, 655, 402, 381, 610); Run(t, .7f); return Cam(t); }
        [PawsShot("round_h_bell_won6")] static Camera BellWon6() { var t = Rung(6, 3); ToRing(t); Run(t, .9f); Slap(t, 288, 402, 381, 610, 873, 455); Run(t, .7f); return Cam(t); }
        [PawsShot("round_f_top")] static Camera Top()
        {
            var t = Open(5, 1); for (int i = 0; i < 9; i++) Play(t, 0, .5f); Cam(t).enabled = false; H(t, 0).Setup.Rig.SetFirstPerson(false); H(t, 0).ShowPublic(true);
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = new Vector3(.25f, 1.50f, -.55f); c.transform.LookAt(new Vector3(0, .72f, .02f)); c.fieldOfView = 58; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }
        /// <summary>让这几个座位都只剩一张牌。</summary>
        static Camera LastOne(int seats, int sheriff, params int[] who) { var t = Open(seats, sheriff); foreach (int s in who) { var m = H(t, s).Model; int to = Enumerable.Range(0, seats).First(x => !who.Contains(x)); while (m.Hand.Count > 1) { var c = m.Hand[0]; m.Give(c); H(t, to).Model.Receive(c); } } Run(t, 1.6f); return Cam(t); }
        [PawsShot("round_l_last_turn")] static Camera LastTurn() => LastOne(4, 2, 2);
        [PawsShot("round_l_last_two")] static Camera LastTwo() => LastOne(4, 1, 2, 3);
        [PawsShot("round_l_last_me")] static Camera LastMe() => LastOne(4, 0, 0);
        [PawsShot("round_l_last_six")] static Camera LastSix() => LastOne(6, 4, 1, 4, 5);
        /// <summary>打完算筹码用的假房间：前 people 位是真人，其余是电脑。chips 是第一位（自己）手里还有多少。</summary>
        static void Bank(TableScene t, int people, int chips) { var r = new RoomState { Phase = RoomPhase.InGame }; for (int i = 0; i < people; i++) r.Players.Add(new SeatPlayer { Seat = i, Peer = i, Chips = i == 0 ? chips : 10000 }); G(t).Settle = r.PayUp; }
        static Camera End(int sheriff, int seats = 4, int people = 0, int chips = 10000) { var t = Open(seats, sheriff); if (people > 0) Bank(t, people, chips); int s = sheriff; var m = H(t, s).Model; while (m.Hand.Count > 1) { var c = m.Hand[0]; m.Give(c); H(t, (s + 1) % seats).Model.Receive(c); } Run(t, .3f); if (G(t).Phase == RoundPhase.Play) m.PlayNow(m.Hand[0], m.Now); Run(t, .8f); return Cam(t); }
        /// <summary>打完以后的自由活动：谁揍谁。</summary>
        static Camera Party(int seats, int winner, float s, params (int from, int to)[] hits)
        {
            End(winner, seats); var t = Object.FindFirstObjectByType<TableScene>(); foreach (var h in hits) H(t, h.from).Model.Punch(h.to, H(t, h.from).Model.Now); for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) { Run(t, Dt); t.Punches.Advance(Dt); t.Punches.Refresh(Dt); } return Cam(t);
        }
        [PawsShot("round_m_party")] static Camera PartyA() => Party(4, 2, .5f, (0, 2), (1, 2));
        [PawsShot("round_m_party6")] static Camera PartyB() => Party(6, 0, .6f, (2, 4), (3, 2), (5, 4));
        /// <summary>这几位正在说话，loud 是各人现在有多响。</summary>
        static Camera Voices(int seats, params (int seat, float loud)[] who)
        {
            var t = Open(seats, 2 % seats); for (int i = 0; i < 40; i++) { foreach (var w in who) t.Voice.Rows.Say(w.seat, true, Mathf.Clamp01(w.loud * (.55f + .45f * Mathf.Sin(i * .9f + w.seat * 2) * Mathf.Sin(i * .23f + w.seat))), .03f); t.Voice.Rows.Refresh(.03f); } t.Voice.Advance(0); return Cam(t);
        }
        [PawsShot("round_n_voice_me")] static Camera VoiceMe() => Voices(4, (0, .9f));
        [PawsShot("round_n_voice_two")] static Camera VoiceTwo() => Voices(4, (0, .8f), (3, 1f));
        [PawsShot("round_n_voice_six")] static Camera VoiceSix() => Voices(6, (4, 1f), (1, .7f), (5, .9f));
        [PawsShot("round_g_won")] static Camera Won() => End(0);
        [PawsShot("round_g_lost")] static Camera Lost() => End(2);
        [PawsShot("round_h_paid_won")] static Camera PaidWon() => End(0, 4, 4);
        [PawsShot("round_h_paid_lost")] static Camera PaidLost() => End(2, 4, 4);
        [PawsShot("round_h_paid_short")] static Camera PaidShort() => End(2, 4, 4, 300);
        [PawsShot("round_h_paid_hotel")] static Camera PaidHotel() => End(2, 5, 2);
        /// <summary>牌桌上的左上角：和真的一样从大堂的房间开局，赢了一局，积分板跟着变。</summary>
        [PawsShot("round_h_board")] static Camera WithBoard()
        {
            PawsBootstrap.Register(); string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "paws_shot"); if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); var canvas = Flow.FlowRunner.MakeCanvas(null); var rooms = new LocalRoomService(7); var app = new Flow.FlowApp(canvas, new Flow.FlowStore(dir) { FirstLanguage = Lang.Now }, rooms) { LoadScene = _ => { } }; app.Me.Name = "狐狸不吃葱"; app.Me.AnimalId = "fox"; app.Me.Done = true;
            TableSession s = null; rooms.Started += x => s = x; rooms.Create(app.Me.Name, "fox", 6, RoomAccess.Code, null); for (int i = 0; i < 4000 && (rooms.Room == null || rooms.Room.Players.Count < 5); i++) rooms.Tick(.02f); var ps = rooms.Room.Players; ps[1].Chips = 12400; ps[2].Chips = 800; ps[2].Debt = 2000; ps[3].Chips = 7350; rooms.Call(GameCatalog.Paws, "hotel", 6, true); for (int i = 0; i < 400 && s == null; i++) rooms.Tick(.02f);
            var t = new GameObject("Table").AddComponent<TableScene>(); s.Seed = 20261224; t.Build(s); t.Cam.Camera.aspect = 16f / 9; foreach (HandsController h in t.Hands) h.AutoPerform = false; t.Round.AutoPlay = false; app.AttachTable(null, null); app.Tick(.01f); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = t.Cam.Camera; canvas.planeDistance = .05f; canvas.sortingOrder = 50; canvas.scaleFactor = .8f;
            Run(t, .9f); int me = s.LocalSeat, slot = Enumerable.Range(0, s.SeatCount).First(G(t).IsSheriffCard); G(t).TakeRole(me, slot); foreach (int k in G(t).Seats) if (k != me) G(t).TakeAnyRole(k); Run(t, RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .3f); var m = H(t, me).Model; while (m.Hand.Count > 1) { var c = m.Hand[0]; m.Give(c); H(t, (me + 1) % s.SeatCount).Model.Receive(c); } Run(t, .3f); m.PlayNow(m.Hand[0], m.Now); app.Tick(.01f); Run(t, .8f); app.Tick(.01f); Canvas.ForceUpdateCanvases(); return Cam(t);
        }
    }
}
