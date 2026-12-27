using System;
using System.Linq;
using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.App.Editor
{
    /// <summary>二十一点的截图：我坐在桌边，旁边几位朋友，一步步打到想拍的那一刻。</summary>
    static class TwentyShots
    {
        static HallScene Hall => HallSceneShots.Hall; static LocalRoomService Rooms => (LocalRoomService)HallSceneShots.App.Rooms; static TwentyTable T => Rooms.Twenty; static TwentySeat Me => T.Of(Rooms.Room.Me.Peer);
        static void Run(float s, Vector2 aim = default) => HallSceneShots.Run(s, new HallInput { Aim = aim });

        /// <summary>进大堂，朋友坐上 chairs 这几把，我坐 mine。</summary>
        static Camera Sit(int mine, params int[] chairs)
        {
            var c = HallSceneShots.Make(Mathf.Max(1, chairs.Length), new Vector3(-5.2f, 0, -3.35f), -90, 10, "fox", null, .2f); var who = Rooms.Room.Players.Where(p => !p.IsLocal).ToList(); Rooms.Play(TwentyAct.Sit, mine); for (int i = 0; i < chairs.Length; i++) Rooms.SeatFriend(who[i].Peer, chairs[i]); Run(1.2f); return c;
        }
        /// <summary>替我打：不到 stop 点就要牌，打到 until 为止。</summary>
        static void Play(Func<bool> until, int bet = 1000, int stop = 15, float most = 260)
        {
            for (float t = 0; t < most && !until(); t += .2f)
            {
                int me = Rooms.Room.Me.Peer; if (T.Phase == TwentyPhase.Bets && !Me.Ready) { Rooms.Play(TwentyAct.Bet, bet); Rooms.Play(TwentyAct.Ready); } else if (T.Phase == TwentyPhase.Insurance && !Me.Asked) Rooms.Play(TwentyAct.NoInsure); else if (T.Phase == TwentyPhase.Turns && !T.Busy && T.Turn >= 0 && T.Seats[T.Turn].Peer == me && T.Now != null) Rooms.Play(T.Now.Total < stop ? TwentyAct.Hit : TwentyAct.Stand);
                Run(.2f);
            }
        }
        static bool Mine => T.Phase == TwentyPhase.Turns && !T.Busy && T.Turn >= 0 && T.Seats[T.Turn].Peer == Rooms.Room.Me.Peer;

        [PawsShot("t21_a_bets")] static Camera Bets() { var c = Sit(2, 1, 4); Rooms.Play(TwentyAct.Bet, 1700); Run(3.4f, new Vector2(0, -.9f)); return c; }
        /// <summary>坐在桌边抽烟：自己看，和从对面看。</summary>
        [PawsShot("t21_a_smoke")] static Camera Smoke() { var c = Sit(2, 1, 4); HallSceneShots.Run(2.6f, new HallInput { Smoke = true, Aim = new Vector2(0, -.5f) }); return c; }
        /// <summary>坐在桌边揍旁边那位。</summary>
        [PawsShot("t21_a_punch")] static Camera Punch() { var c = Sit(1, 4, 0); var aim = new Vector2(0, -.3f); int who = Rooms.Room.Players.First(p => !p.IsLocal).Peer; Hall.Fight.Punch(Rooms.Room.Me.Peer, who); Run(.27f, aim); return c; }
        [PawsShot("t21_b_turn")] static Camera Turn() { var c = Sit(2, 1, 3); Play(() => Mine); Run(.9f, new Vector2(-.2f, -.75f)); return c; }
        [PawsShot("t21_b_side")] static Camera Side() { var c = Sit(0, 2, 5); Play(() => Mine); Run(.7f); return c; }
        [PawsShot("t21_c_win")] static Camera Win() { var c = Sit(3, 1, 4); Play(() => T.Phase == TwentyPhase.Pay && Me.Won > 0); Run(1.3f); return c; }
        [PawsShot("t21_c_split")] static Camera Split() { var c = Sit(3, 1); Play(() => Mine && T.Can(Rooms.Room.Me.Peer, TwentyAct.Split, Rooms.Room.Me.Chips), 500); Rooms.Play(TwentyAct.Split); Run(2.2f); return c; }
        [PawsShot("t21_d_report")] static Camera Report() { var c = Sit(2, 1, 3, 4); Play(() => T.Phase == TwentyPhase.Report); Run(.7f); return c; }
        /// <summary>README 用的一张：四位客人对大象，提示条收掉。</summary>
        [PawsShot("poster_twenty")] static Camera Poster() { var c = Sit(2, 0, 1, 3, 4); Play(() => T.Phase == TwentyPhase.Pay && Me.Won > 0); Run(1.4f); return HallSceneShots.Poster(c); }
        [PawsShot("t21_e_watch")] static Camera Watch() { var c = Sit(2, 1, 3, 4); Rooms.Play(TwentyAct.Rise); Run(.4f); Hall.Me.Put(new Pose(new Vector3(-4.7f, 0, -4.35f), Quaternion.Euler(0, -66, 0))); Hall.Me.Pitch = 9; Run(6.5f); return c; }
        [PawsShot("t21_f_deal")] static Camera Deal() { var c = Sit(2, 1, 4); Rooms.Play(TwentyAct.Ready); for (float t = 0; t < 9 && T.Phase != TwentyPhase.Deal; t += .1f) Run(.1f); Run(.75f, new Vector2(0, .7f)); return c; }
        [PawsShot("t21_g_page")] static Camera Page() => HallSceneShots.Make(3, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new Flow.GamePage(GameCatalog.Blackjack)), 1);
        [PawsShot("t21_g_desk")] static Camera Desk() => HallSceneShots.Make(3, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => { a.Rooms.Room.Me.Chips = 1300; a.Rooms.Room.Me.Debt = 2000; a.Show(new Flow.DeskPage()); }, 1);
        [PawsShot("t21_g_give")] static Camera Give() => HallSceneShots.Make(3, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => { a.Rooms.Room.Me.Chips = 1300; a.Show(new Flow.DeskPage()); a.Reachable().OfType<Flow.PawsButton>().First(b => b.name.StartsWith("Give")).onClick.Invoke(); }, .2f);
        [PawsShot("t21_g_rules")] static Camera Rules() => HallSceneShots.Make(0, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new Flow.RulesPage(a.Home)), .3f);
        [PawsShot("t21_g_result")] static Camera Result() => HallSceneShots.Make(0, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new Flow.ResultPage(new TableResult { Played = 5, Hidden = 1, Remaining = 7, Smokes = 4, EmptyActs = 9, CaughtRight = 1, CaughtWrong = 1, Seconds = 324, Winner = "柚子", Counted = true, Net = -700 })), .3f);
        [PawsShot("t21_h_board")] static Camera Board() => HallSceneShots.Make(4, new Vector3(-2.75f, 0, -2.5f), -72, 14, "fox", a => { var l = a.Rooms.Room.Players; l[0].Chips = 9300; l[1].Chips = 12400; l[2].Chips = 800; l[2].Debt = 2000; l[3].Chips = 7350; }, 1);
        [PawsShot("t21_g_guide")] static Camera Guide() => HallSceneShots.Make(0, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new Flow.TwentyPage(a.Home)), .3f);
        [PawsShot("t21_g_menu")] static Camera Menu() => HallSceneShots.Make(0, new Vector3(0, 0, -4.7f), 0, 0, "fox", a => a.Show(new Flow.HallMenuPage()), .3f);
        [PawsShot("t21_g_chips")] static Camera Chip() => HallSceneShots.Make(0, new Vector3(5.2f, 0, 2.75f), 90, 0, "fox", a => a.Use(HallDo.Chips, ""), .3f);
        [PawsShot("t21_z_sofa")] static Camera Sofa() { var c = HallSceneShots.Make(2, new Vector3(0, 0, -.95f), 0, 0, "fox", null, .4f); HallSceneShots.Run(.04f, new HallInput { Space = true }); HallSceneShots.Run(1.4f); HallSceneShots.Run(.4f, new HallInput { Look = new Vector2(14, -14) }); return c; }
    }
}
