using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Paws.Core;
using Paws.Party;
using Paws.Shared;
using Paws.World;
using Object = UnityEngine.Object;

namespace Paws.App
{
    /// <summary>桌上要写字的一处：在世界的哪里、写什么、什么底色。</summary>
    public struct TwentyMark { public enum Kind { Total, Active, Win, Lose, Bet } public Vector3 At; public string Text; public Kind Look; public bool Mine; }

    /// <summary>
    /// 二十一点桌上会动的一切：大象庄家、牌、筹码、轮到谁的亮圈。
    /// 它只看桌面的快照，和手里已经摆好的比一比：多出来的牌就从牌靴里发过去，少了的收走。规则一概不管，所以每台电脑上演的都一样。
    /// 位置都用桌子的坐标，见 Felt21。
    /// </summary>
    public sealed class TwentyDesk
    {
        // ---- 可调，秒和米 ----
        /// <summary>发一张、翻一张、筹码滑过去各多久；牌飞起来多高；赢了的筹码看多久再收走；走到多近庄家招呼一声。</summary>
        const float Fly = .42f, Flip = .36f, Slide = .42f, Lift = .040f, Admire = 1.9f, Greet = 2.7f;

        sealed class Thing
        {
            public Transform T; public Vector3 A, B; public Quaternion Qa, Qb; public float Ra, Rb, From, Time, High; public bool Dies; public Action Then;
            public int Card, Chair, Hand, N, Amount; public float Roll; public bool Kept;
        }
        readonly Transform root; readonly Func<int, SeatPlayer> who; readonly Func<int, IWalker> body; readonly List<Thing> cards = new List<Thing>(), piles = new List<Thing>(), leaving = new List<Thing>(); readonly List<(float At, Action Do)> later = new List<(float, Action)>(); readonly Transform ring; readonly bool[] ready = new bool[TwentyTable.Chairs];
        readonly Task warm; IWalker dealer; ITalker mouth; float clock, lineUntil, lineFrom, yaw, pitch, vy, vp; TwentyPhase was; int turn = -1, shoe; bool fresh = true, greeted; Vector3? gaze; float gazeUntil; TwentyTable t = new TwentyTable();
        AudioSource speaker; AudioClip slide, down, chip, chips, win, ding;
        /// <summary>桌上现在要写的字，和庄家嘴里正说的一句。</summary>
        public readonly List<TwentyMark> Marks = new List<TwentyMark>(); public string Line { get; private set; } = "";
        public IWalker Dealer => dealer;
        /// <summary>摆着的牌和还在飞的东西有几样，检查用。</summary>
        public int CardsOut => cards.Count; public int Moving => cards.Concat(piles).Concat(leaving).Count(x => clock < x.From + x.Time); public int Leaving => leaving.Count; public int PilesOut => piles.Count; public int Sounds { get; private set; }

        /// <summary>who 按连接号找人，body 找他在大堂里的身子（没有就是 null）。</summary>
        public TwentyDesk(Transform table, Func<int, SeatPlayer> who, Func<int, IWalker> body)
        {
            root = Prim.Node("Game", table); this.who = who; this.body = body; warm = PawsFactories.Walkers.Warm(AnimalCatalog.Dealer); ring = Shapes.Put("TurnRing", root, Shapes.Turned("TurnRing", 40, false, false, new Vector3(.078f, 0), new Vector3(.078f, .0022f), new Vector3(.070f, .0022f), new Vector3(.070f, 0)), PawsMat.Glow(PawsMat.Hex("#F2AE38"), 1.6f), shadow: false); ring.gameObject.SetActive(false);
            speaker = root.gameObject.AddComponent<AudioSource>(); speaker.playOnAwake = false; speaker.spatialBlend = .75f; speaker.minDistance = 1.2f; speaker.maxDistance = 9; speaker.rolloffMode = AudioRolloffMode.Linear; speaker.dopplerLevel = 0; AudioClip Load(string n) { var c = Resources.Load<AudioClip>("Paws/" + n); if (c == null) Debug.LogError("缺少声音 Resources/Paws/" + n + ".wav"); return c; }
            slide = Load("CardSlide"); down = Load("CardDown"); chip = Load("ChipDown"); chips = Load("ChipSlide"); win = Load("ChipWin"); ding = Load("TurnDing");
        }
        void Play(AudioClip c, float loud, float pitch = 1) { Sounds++; if (c == null || !Application.isPlaying) return; speaker.pitch = pitch * (.96f + .08f * UnityEngine.Random.value); speaker.PlayOneShot(c, GameSettings.Current.Volume * loud); }
        /// <summary>自己往桌上加了筹码。</summary>
        public void Click() => Play(chip, .55f);

        // ================= 每帧 =================
        public void Step(float dt, Vector3 me)
        {
            clock += dt; for (int i = later.Count - 1; i >= 0; i--) if (clock >= later[i].At) { var d = later[i].Do; later.RemoveAt(i); d(); }
            foreach (var l in new[] { cards, piles, leaving }) for (int i = l.Count - 1; i >= 0; i--) { var x = l[i]; Place(x); if (clock < x.From + x.Time) continue; if (x.Then != null) { var d = x.Then; x.Then = null; d(); } else if (x.Dies) { l.RemoveAt(i); Kill(x.T.gameObject); } }
            bool on = turn >= 0 && t.Phase == TwentyPhase.Turns && t.Now != null; if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on); if (on) { var p = Felt21.Bet(turn, t.TurnHand, t.Seats[turn].Hands.Count); ring.localPosition = p.position + Vector3.up * .0012f; float k = GameSettings.Current.ReduceShake ? 1 : 1 + .06f * Mathf.Sin(clock * 5); ring.localScale = new Vector3(k, 1, k); }
            if (Line != "" && clock > lineUntil) Line = ""; Act(dt, me);
        }
        void Place(Thing x)
        {
            float k = x.Time <= 0 ? 1 : Mathf.Clamp01((clock - x.From) / x.Time), e = 1 - (1 - k) * (1 - k) * (1 - k * .35f); e = Mathf.Lerp(Mathf.SmoothStep(0, 1, k), e, .55f); if (k >= 1) e = 1; x.Roll = Mathf.Lerp(x.Ra, x.Rb, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .95f, k)));
            x.T.localPosition = Vector3.Lerp(x.A, x.B, e) + Vector3.up * (x.High * 4 * k * (1 - k) + (x.Roll > 90 ? PokerLook.Thick : 0)); x.T.localRotation = Quaternion.Slerp(x.Qa, x.Qb, e) * Quaternion.Euler(0, 0, x.Roll);
        }
        void Go(Thing x, Pose to, float roll, float time, float high, float wait = 0) { x.A = x.T.localPosition; if (x.Roll > 90) x.A.y -= PokerLook.Thick; x.Qa = x.T.localRotation * Quaternion.Euler(0, 0, -x.Roll); x.Ra = x.Roll; x.B = to.position; x.Qb = to.rotation; x.Rb = roll; x.From = clock + wait; x.Time = time; x.High = high; }
        static void Kill(GameObject g) { if (Application.isPlaying) Object.Destroy(g); else Object.DestroyImmediate(g); }
        void Later(float s, Action d) => later.Add((clock + s, d));

        // ================= 桌面变了 =================
        /// <summary>对着新的快照摆一遍。me 是我的连接号。第一次看见的桌子直接摆好，不演。</summary>
        public void Show(TwentyTable now, int me)
        {
            t = now; bool calm = fresh; fresh = false; Cards(calm); Piles(calm); Talk(calm, me); Write(me);
            for (int i = 0; i < ready.Length; i++) { var s = t.Seats[i]; if (s.Ready && !ready[i] && t.Phase == TwentyPhase.Bets && !calm) { body(s.Peer)?.Reach(HandSide.Right, World(Felt21.Bet(i).position + Vector3.up * .03f), .30f); Play(chip, .5f, .9f); } ready[i] = s.Ready; } was = t.Phase; turn = t.Turn;
        }
        Vector3 World(Vector3 p) => root.TransformPoint(p);

        void Cards(bool calm)
        {
            foreach (var x in cards) x.Kept = false; var want = new List<(int Chair, int Hand, int N, int Card, Pose At)>(); for (int n = 0; n < t.House.Count; n++) want.Add((-1, 0, n, t.House[n], Felt21.House(n, t.House.Count))); for (int c = 0; c < TwentyTable.Chairs; c++) { var h = t.Seats[c].Hands; for (int k = 0; k < h.Count; k++) for (int n = 0; n < h[k].Cards.Count; n++) want.Add((c, k, n, h[k].Cards[n], Felt21.Card(c, k, h.Count, n))); }
            var had = new Thing[want.Count]; for (int i = 0; i < want.Count; i++) { var w = want[i]; had[i] = cards.Find(x => !x.Kept && x.Chair == w.Chair && x.Hand == w.Hand && x.N == w.N && (x.Card == w.Card || x.Card == Poker.Hidden)); if (had[i] != null) had[i].Kept = true; }
            for (int i = 0; i < want.Count; i++) if (had[i] == null) { var w = want[i]; had[i] = cards.Find(x => !x.Kept && x.Chair == w.Chair && x.Card == w.Card); if (had[i] != null) { had[i].Kept = true; had[i].Hand = w.Hand; had[i].N = w.N; } }   // 分牌：同一张牌挪到另一手去
            int fresh = 0; for (int i = 0; i < want.Count; i++)
            {
                var w = want[i]; var x = had[i]; float roll = w.Card == Poker.Hidden ? 180 : 0;
                if (x == null)
                {
                    x = new Thing { T = PokerLook.Make(w.Card, root), Chair = w.Chair, Hand = w.Hand, N = w.N, Card = w.Card, Kept = true }; cards.Add(x); if (calm) { x.A = x.B = w.At.position; x.Qa = x.Qb = w.At.rotation; x.Ra = x.Rb = x.Roll = roll; Place(x); continue; }
                    x.T.localPosition = Felt21.Shoe + new Vector3(.02f, 0, .04f); x.T.localRotation = Quaternion.Euler(0, -14, 180); x.Roll = 180; float wait = fresh++ * .14f; Go(x, w.At, roll, Fly, Lift, wait); Place(x); Deal(w.At.position, w.Chair, wait); if (w.Chair >= 0 && t.Phase == TwentyPhase.Turns && !t.Busy && was == TwentyPhase.Turns) body(t.Seats[w.Chair].Peer)?.Reach(HandSide.Right, World(w.At.position + w.At.rotation * new Vector3(.02f, .03f, -.09f)), .25f);
                }
                else if (x.Card != w.Card) { x.Card = w.Card; PokerLook.Show(x.T, w.Card); if (calm) { x.Roll = x.Ra = x.Rb = 0; Place(x); } else { Go(x, w.At, 0, Flip, .055f); Play(down, .5f, 1.1f); if (dealer != null) Hand(HandSide.Right, w.At.position + Vector3.up * .05f, .30f); } }
                else if ((x.B - w.At.position).sqrMagnitude > 1e-8f) Go(x, w.At, roll, calm ? 0 : .28f, 0);
            }
            int gone = 0; for (int i = cards.Count - 1; i >= 0; i--) { var x = cards[i]; if (x.Kept) continue; cards.RemoveAt(i); Go(x, new Pose(Felt21.Discard + Vector3.up * (.004f + gone * .001f), Quaternion.Euler(0, 192, 0)), 180, calm ? 0 : .38f, .03f, gone++ * .03f); x.Dies = true; leaving.Add(x); } if (gone > 0 && !calm) { Play(slide, .5f, .85f); Hand(HandSide.Right, Felt21.Discard + Vector3.up * .07f, .55f); }
        }
        /// <summary>庄家的手：先去牌靴摸一张，再往那边一送。</summary>
        void Deal(Vector3 to, int chair, float wait)
        {
            Later(wait, () => { Play(slide, .62f); if (dealer == null) return; Hand(HandSide.Left, Felt21.Shoe + new Vector3(.03f, .06f, .02f), .18f); var side = to.x < .05f ? HandSide.Left : HandSide.Right; Later(.12f, () => Hand(side, Vector3.Lerp(new Vector3(0, Felt21.Top, -.12f), to, .62f) + Vector3.up * .07f, .26f)); }); gaze = to; gazeUntil = clock + wait + .7f;
        }
        readonly float[] busy = new float[2]; void Hand(HandSide side, Vector3 to, float s) { if (dealer == null) return; busy[(int)side] = clock + s; dealer.Reach(side, World(to), s); }

        // ---- 筹码 ----
        const int Insured = 9;
        void Piles(bool calm)
        {
            if (t.Phase == TwentyPhase.Pay) { if (was != TwentyPhase.Pay && !calm) Settle(); return; }
            foreach (var x in piles) x.Kept = false; for (int c = 0; c < TwentyTable.Chairs; c++)
            {
                var s = t.Seats[c]; if (s.Empty) continue; if (t.Phase == TwentyPhase.Bets) { if (!s.Gone) Pile(c, 0, s.Bet, Felt21.Bet(c), calm); continue; } for (int h = 0; h < s.Hands.Count; h++) Pile(c, h, s.Hands[h].Bet, Felt21.Bet(c, h, s.Hands.Count), calm); if (s.Insured > 0) Pile(c, Insured, s.Insured, new Pose(Felt21.Insurance(c), Quaternion.identity), calm);
            }
            for (int i = piles.Count - 1; i >= 0; i--) { var x = piles[i]; if (x.Kept) continue; piles.RemoveAt(i); bool lost = x.Hand == Insured; Go(x, new Pose(lost ? Felt21.Tray : Felt21.Mine(x.Chair), x.T.localRotation), 0, calm ? 0 : Slide, .02f); x.Dies = true; leaving.Add(x); if (!calm) { Play(chips, .4f); if (lost) Hand(HandSide.Right, Felt21.Insurance(x.Chair) + Vector3.up * .05f, .3f); } }
        }
        void Pile(int chair, int hand, int amount, Pose at, bool calm)
        {
            if (amount <= 0) return; var x = piles.Find(p => p.Chair == chair && p.Hand == hand);
            if (x == null) { x = new Thing { T = ChipPile.Make(root, amount), Chair = chair, Hand = hand, Amount = amount, Kept = true }; piles.Add(x); x.T.localPosition = Felt21.Mine(chair); x.T.localRotation = at.rotation; Go(x, at, 0, calm ? 0 : Slide, .02f); Place(x); if (!calm && t.Phase != TwentyPhase.Bets) Play(chips, .4f); return; }
            x.Kept = true; if (x.Amount != amount) { x.Amount = amount; ChipPile.Fill(x.T, amount); if (!calm && t.Phase != TwentyPhase.Bets) { Go(x, at, 0, .2f, .02f); Play(chips, .5f); } } if ((x.B - at.position).sqrMagnitude > 1e-8f) Go(x, at, 0, calm ? 0 : .28f, 0);
        }
        /// <summary>赔钱：输了的收进庄家的盘子，赢了的从盘子里推一摞过来，看一会儿再一起收回客人手边。</summary>
        void Settle()
        {
            int n = 0; bool any = false; foreach (var x in piles.ToList())
            {
                var s = t.Seats[x.Chair]; var home = new Pose(Felt21.Mine(x.Chair), x.T.localRotation); int pay; float wait = .30f + n++ * .10f; piles.Remove(x); leaving.Add(x);
                if (x.Hand == Insured) pay = t.HouseTotal == 21 && t.House.Count == 2 ? x.Amount * 2 : -1; else { if (x.Hand >= s.Hands.Count) { x.Dies = true; continue; } var r = s.Hands[x.Hand].Result; pay = r == TwentyResult.Win ? x.Amount : r == TwentyResult.Blackjack ? x.Amount * 3 / 2 : r == TwentyResult.Push ? 0 : -1; }
                if (pay < 0) { Go(x, new Pose(Felt21.Tray, x.T.localRotation), 0, Slide, .03f, wait); x.Dies = true; var from = x.B; Later(wait, () => { Play(chips, .4f); Hand(HandSide.Right, Vector3.Lerp(Felt21.Tray, x.A, .55f) + Vector3.up * .06f, .28f); }); continue; }
                void Home(Thing y) { y.Then = () => { Go(y, home, 0, Slide, .02f); y.Dies = true; }; } x.From = clock; x.Time = wait + Admire; x.A = x.B; x.High = 0; Home(x); if (pay == 0) continue; any = true; int peer = s.Peer;
                var extra = new Thing { T = ChipPile.Make(root, pay), Chair = x.Chair, Hand = x.Hand, Amount = pay }; extra.T.localPosition = Felt21.Tray; extra.T.localRotation = x.T.localRotation; leaving.Add(extra); var beside = new Pose(x.B + x.T.localRotation * new Vector3(0, 0, -.052f), x.T.localRotation); Go(extra, beside, 0, Slide, .03f, wait); Place(extra); extra.Then = () => { extra.A = extra.B; extra.From = clock; extra.Time = Admire - Slide; extra.High = 0; Home(extra); };
                Later(wait, () => { Play(chips, .5f); Hand(beside.position.x < 0 ? HandSide.Left : HandSide.Right, Vector3.Lerp(Felt21.Tray, beside.position, .6f) + Vector3.up * .06f, .30f); }); Later(wait + Admire - .1f, () => { Play(chip, .5f); body(peer)?.Reach(HandSide.Right, World(beside.position + Vector3.up * .04f), .30f); });
            }
            if (any) Later(.55f, () => Play(win, .5f));
        }

        // ---- 庄家说的话 ----
        void Say(string s) { Line = s; lineFrom = clock; lineUntil = clock + 1.5f + s.Length * (Lang.Latin ? .06f : .13f); }
        void Talk(bool calm, int me)
        {
            if (calm) { shoe = t.Shoe; return; }
            if (t.Phase == TwentyPhase.Turns && t.Turn >= 0 && (t.Turn != turn || was != TwentyPhase.Turns)) { var s = t.Seats[t.Turn]; if (s.Peer == me && !s.Gone) { Say(Lang.T("到你了，要牌还是停？")); Play(ding, .55f); } else if (!s.Gone) { var p = who(s.Peer); if (p != null) Say(Lang.F("该{0}了", p.Name)); } }
            if (t.Phase == was) return; switch (t.Phase)
            {
                case TwentyPhase.Bets: Say(was == TwentyPhase.Idle ? Lang.T("欢迎，请下注") : Lang.T("请下注")); break;
                case TwentyPhase.Deal: if (t.Shoe != shoe && shoe > 0) Say(Lang.T("换一靴新牌")); shoe = t.Shoe; break;
                case TwentyPhase.Insurance: Say(Lang.T("我亮着 A，要买保险吗？")); break;
                case TwentyPhase.House: Say(Lang.T("看看我这张")); break;
                case TwentyPhase.Pay: Say(t.House.Count == 2 && t.HouseTotal == 21 ? Lang.T("黑杰克，承让了") : t.HouseTotal > 21 ? Lang.F("{0} 点，我爆了", t.HouseTotal) : Lang.F("我是 {0} 点", t.HouseTotal)); break;
                case TwentyPhase.Report: Say(Lang.T("五手打完了，看看名次")); break;
            }
        }

        // ---- 庄家自己：看着该看的地方，手搭在桌边 ----
        void Act(float dt, Vector3 me)
        {
            if (dealer == null)
            {
                if (Application.isPlaying && !warm.IsCompleted) return; dealer = PawsFactories.Walkers.Create(AnimalCatalog.Dealer, root); dealer.Put(World(Felt21.Dealer), yaw = root.eulerAngles.y); mouth = dealer.Rig.Root.GetComponentInChildren<ITalker>(true);
            }
            var eye = World(Felt21.Dealer) + Vector3.up * WalkMetrics.EyeHeight; bool open = t.Phase != TwentyPhase.Idle; Vector3 to; if (gaze != null && clock < gazeUntil) to = World(gaze.Value); else if (t.Phase == TwentyPhase.Turns && t.Turn >= 0) to = World(Felt21.Stool(t.Turn).position) + Vector3.up * 1.12f; else if (t.Phase == TwentyPhase.House) to = World(new Vector3(0, Felt21.Top, .11f)); else { var d = me - World(Felt21.Dealer); d.y = 0; bool near = d.magnitude < 3.4f && Vector3.Dot(d, root.forward) > .2f; to = near ? me + Vector3.up * 1.15f : World(new Vector3(1.6f * Mathf.Sin(clock * .23f), 1.05f, 2.4f)); if (!open) { if (near && d.magnitude < Greet && !greeted) { greeted = true; Say(Lang.T("来玩两手？")); } else if (d.magnitude > Greet + 1.2f) greeted = false; } }
            var look = to - eye; float wantYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, wantPitch = -Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg; float rest = root.eulerAngles.y; wantYaw = rest + Mathf.Clamp(Mathf.DeltaAngle(rest, wantYaw), -58, 58); yaw = Mathf.SmoothDampAngle(yaw, wantYaw, ref vy, .16f, 500, Mathf.Max(dt, 1e-5f)); pitch = Mathf.SmoothDamp(pitch, Mathf.Clamp(wantPitch, -20, 34), ref vp, .16f, 500, Mathf.Max(dt, 1e-5f));
            if (open) for (int i = 0; i < 2; i++) if (clock >= busy[i]) dealer.Reach((HandSide)i, World(new Vector3(i == (int)HandSide.Left ? -.33f : .33f, Felt21.Top + .035f, -.165f)), .15f);
            dealer.Step(World(Felt21.Dealer), yaw, pitch, dt); if (mouth != null && Line != "" && clock < lineFrom + Line.Length * (Lang.Latin ? .055f : .13f)) mouth.Say(.25f + .55f * Mathf.Abs(Mathf.Sin(clock * 9.5f) * Mathf.Sin(clock * 4.1f + 1)), .45f);
        }

        // ================= 桌上的字 =================
        void Write(int me)
        {
            Marks.Clear(); if (t.House.Count > 0) { bool over = t.HouseTotal > 21; Marks.Add(new TwentyMark { At = World(Felt21.House(0, t.House.Count).position + new Vector3(Felt21.CardW / 2 + .055f, .01f, 0)), Text = over ? Lang.F("爆 {0}", t.HouseTotal) : t.House.Count == 2 && !t.HouseHides && t.HouseTotal == 21 ? Lang.T("黑杰克") : Points(t.House, t.Phase == TwentyPhase.Pay), Look = over ? TwentyMark.Kind.Lose : TwentyMark.Kind.Total }); }
            for (int c = 0; c < TwentyTable.Chairs; c++)
            {
                var s = t.Seats[c]; if (s.Empty) continue; bool mine = s.Peer == me && !s.Gone; for (int k = 0; k < s.Hands.Count; k++)
                {
                    var h = s.Hands[k]; if (h.Cards.Count == 0) continue; var p = Felt21.Card(c, k, s.Hands.Count, 0); bool paid = t.Phase == TwentyPhase.Pay; string text = h.Bust ? Lang.F("爆 {0}", h.Total) : s.Natural ? Lang.T("黑杰克") : Points(h.Cards, h.Done || paid); var look = h.Bust ? TwentyMark.Kind.Lose : t.Turn == c && t.TurnHand == k && t.Phase == TwentyPhase.Turns ? TwentyMark.Kind.Active : TwentyMark.Kind.Total;
                    if (paid) { int net = h.Result == TwentyResult.Blackjack ? h.Bet * 3 / 2 : h.Result == TwentyResult.Win ? h.Bet : h.Result == TwentyResult.Push ? 0 : -h.Bet; text = text + "　" + (net == 0 ? Lang.T("平") : Chips.Net(net)); look = net > 0 ? TwentyMark.Kind.Win : net < 0 ? TwentyMark.Kind.Lose : TwentyMark.Kind.Total; }
                    Marks.Add(new TwentyMark { At = World(p.position + p.rotation * new Vector3(.010f, .008f, -Felt21.CardH / 2 - .030f)), Text = text, Look = look, Mine = mine });
                    if (!paid) Marks.Add(new TwentyMark { At = World(Felt21.Bet(c, k, s.Hands.Count).position + new Vector3(0, .02f, 0) + Felt21.Bet(c).rotation * new Vector3(s.Hands.Count > 1 ? (k - .5f) * .17f : .115f, 0, 0)), Text = Chips.Say(h.Bet), Look = TwentyMark.Kind.Bet, Mine = mine });
                }
                if (t.Phase == TwentyPhase.Bets && !s.Gone && s.Bet > 0) Marks.Add(new TwentyMark { At = World(Felt21.Bet(c).position + new Vector3(0, .02f, 0) + Felt21.Bet(c).rotation * new Vector3(0, 0, .100f)), Text = s.Ready ? Chips.Say(s.Bet) + "　" + Lang.T("好了") : Chips.Say(s.Bet), Look = s.Ready ? TwentyMark.Kind.Active : TwentyMark.Kind.Bet, Mine = mine });
            }
        }
        /// <summary>几点。有能当 1 也能当 11 的 A，还没停时两个都写。</summary>
        static string Points(List<int> cards, bool done) { int n = Poker.Total(cards, out bool soft); return soft && !done && n < 21 ? n - 10 + " / " + n : n.ToString(); }
    }
}
