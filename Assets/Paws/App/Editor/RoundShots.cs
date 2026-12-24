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
        static void Run(TableScene t, float s) { for (int i = 0; i < Mathf.RoundToInt(s / Dt); i++) { t.Sheriff.Advance(Dt); t.Round.Advance(Dt); foreach (HandsController h in t.Hands) h.Advance(Dt); t.Round.Refresh(Dt); } t.PileView.Refresh(); t.Sheriff.View.Refresh(Dt); }
        /// <summary>抽好身份，让 sheriff 号座位当警长。</summary>
        static TableScene Open(int seats, int sheriff, float after = 0)
        {
            var t = Make(seats); int slot = Enumerable.Range(0, seats).First(G(t).IsSheriffCard); G(t).TakeRole(sheriff, slot); foreach (int s in G(t).Seats) if (s != sheriff) G(t).TakeAnyRole(s); Run(t, after > 0 ? after : RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .3f); return t;
        }
        /// <summary>轮到谁就替谁打一张，number 是 0 就随便。</summary>
        static bool Play(TableScene t, int number = 0, float wait = .7f)
        {
            int s = G(t).Turn; var m = H(t, s).Model; var c = m.Hand.FirstOrDefault(x => G(t).Fits(x.Face.Number) && (number == 0 || x.Face.Number == number)); bool did = c != null && m.PlayNow(c, m.Now); if (!did) G(t).Draw(s); Run(t, wait); return did;
        }
        static Camera Cam(TableScene t) => t.Cam.Camera;

        [PawsShot("round_a_roles4")] static Camera Roles4() { var t = Make(4); t.Round.Roles.Hover = 1; Run(t, .3f); return Cam(t); }
        [PawsShot("round_a_roles6")] static Camera Roles6() { var t = Make(6); G(t).TakeRole(2, 4); G(t).TakeRole(5, 0); Run(t, .9f); return Cam(t); }
        [PawsShot("round_a_waiting")] static Camera Waiting() { var t = Make(4); G(t).TakeRole(0, 2); G(t).TakeRole(1, 0); Run(t, 1f); return Cam(t); }
        [PawsShot("round_b_sheriff")] static Camera ImSheriff() => Cam(Open(4, 0, 1.3f));
        [PawsShot("round_b_citizen")] static Camera ImCitizen() => Cam(Open(5, 2, 1.3f));
        [PawsShot("round_c_deal")] static Camera Deal() => Cam(Open(4, 0, RoundTiming.RevealSeconds + .95f));
        [PawsShot("round_d_first")] static Camera First() => Cam(Open(4, 0, RoundTiming.RevealSeconds + RoundTiming.DealSeconds + .6f));
        [PawsShot("round_d_other")] static Camera Other() { var t = Open(4, 0); Play(t); return Cam(t); }
        [PawsShot("round_d_other6")] static Camera Other6() { var t = Open(6, 1); Play(t); Play(t); return Cam(t); }
        [PawsShot("round_d_pull")] static Camera Pull() { var t = Open(4, 2, 0); var m = H(t, 2).Model; m.BeginTouch(m.Hand[2].Id, HandSide.Right, m.Now); m.BeginDrag(m.Now); H(t, 2).DragTarget = new Pose(H(t, 2).Setup.Rig.Root.TransformPoint(SeatMetrics.For(HandsTuning.PullAt, HandSide.Right)), H(t, 2).Setup.Rig.Root.rotation * Quaternion.Euler(HandsTuning.PullTilt, 0, 0)); Run(t, .4f); return Cam(t); }
        [PawsShot("round_d_slam")] static Camera Slam() { var t = Open(4, 2, 0); var m = H(t, 2).Model; m.PlayNow(m.Hand[2], m.Now); Run(t, .2f); return Cam(t); }
        [PawsShot("round_e_mine")] static Camera Mine() { var t = Open(4, 0); for (int i = 0; i < 40 && !(t.Round.MyTurn && i > 3 && G(t).CanPlay(0) && G(t).Number > 0); i++) Play(t, 0, .5f); Run(t, 1.6f); return Cam(t); }
        [PawsShot("round_e_draw")] static Camera MustDraw() { var t = Open(4, 1); for (int k = 0; k < 60; k++) { if (t.Round.MyTurn && !G(t).CanPlay(0)) break; Play(t, 0, .3f); } Run(t, 1.5f); return Cam(t); }
        [PawsShot("round_e_wrong")] static Camera Wrong() { var t = Open(4, 1); for (int i = 0; i < 8 && !t.Round.MyTurn; i++) Play(t, 0, .4f); Run(t, 1.4f); var m = H(t, 0).Model; var c = m.Hand.First(x => !G(t).Fits(x.Face.Number)); m.BeginTouch(c.Id, HandSide.Right, m.Now); m.BeginDrag(m.Now); H(t, 0).DragTarget = HandsInput.DragPose(Cam(t), H(t, 0).Setup.Rig.Root, new Vector2(.56f, .55f), HandSide.Right); m.DropReady = true; Run(t, .3f); return Cam(t); }
        [PawsShot("round_f_top")] static Camera Top()
        {
            var t = Open(5, 1); for (int i = 0; i < 9; i++) Play(t, 0, .5f); Cam(t).enabled = false; H(t, 0).Setup.Rig.SetFirstPerson(false); H(t, 0).ShowPublic(true);
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = new Vector3(.25f, 1.50f, -.55f); c.transform.LookAt(new Vector3(0, .72f, .02f)); c.fieldOfView = 58; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }
        static Camera End(int sheriff) { var t = Open(4, sheriff); int s = sheriff; var m = H(t, s).Model; while (m.Hand.Count > 1) { var c = m.Hand[0]; m.BeginTouch(c.Id, HandSide.Left, m.Now); m.EndTouch(false, m.Now); m.Press(HandSide.Left, HandAction.LowerHand, true, m.Now); Run(t, 2.1f); m.Release(HandSide.Left, HandAction.LowerHand, m.Now); Run(t, .3f); } if (G(t).Phase == RoundPhase.Play) m.PlayNow(m.Hand[0], m.Now); Run(t, .8f); return Cam(t); }
        [PawsShot("round_g_won")] static Camera Won() => End(0);
        [PawsShot("round_g_lost")] static Camera Lost() => End(2);
    }
}
