using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;
using Paws.World;

namespace Paws.App
{
    /// <summary>
    /// 二十一点画在屏幕上的：左下角自己的筹码（大堂里一直有），桌上每手牌的点数和注码，庄家说的话，坐下以后底下那一排按钮，打完五手的名次。
    /// 按钮能不能按都问 TwentyTable.Can，和房主用的是同一套规矩。
    /// </summary>
    public sealed class TwentyHud
    {
        // ---- 可调 ----
        /// <summary>桌上的字，多远开始淡、多远看不见（米）；刚点的注码等房主回话最多等多久（秒）。</summary>
        const float Fade = 3.2f, Gone = 4.4f, Trust = 1.2f;
        static readonly Color back = new Color(.08f, .07f, .11f, .88f);

        readonly RectTransform root, marks, purse, panel, sheet; readonly Camera cam; readonly IRoomService rooms; readonly Text money, debt, round, status; readonly Tag line; readonly List<Tag> tags = new List<Tag>(); readonly CanvasGroup panelGroup; readonly RectTransform buttons;
        sealed class Tag { public RectTransform Box; public Shape Back; public Text Name; public CanvasGroup Group; public string Text; public int Look = -1; }
        readonly List<(char Key, PawsButton Button, Action Do)> keys = new List<(char, PawsButton, Action)>(); string mode = "", purseKey = "", sheetKey = ""; int bet = -1; float trust;
        /// <summary>点了一个筹码。</summary>
        public event Action Clicked;
        /// <summary>底下那排现在写着什么，检查用。</summary>
        public string Status => status.text; public bool Open => panel.gameObject.activeSelf; public bool Ranking => sheet.gameObject.activeSelf; public string Money => money.text + debt.text;
        TwentyTable T => rooms.Twenty; SeatPlayer Me => rooms.Room?.Me;
        /// <summary>要按“起身”时叫它。</summary>
        public Action Leave;

        public TwentyHud(HallHud hud, Camera c, IRoomService r)
        {
            cam = c; rooms = r; root = (RectTransform)hud.Canvas.transform; if (hud.Canvas.GetComponent<GraphicRaycaster>() == null) hud.Canvas.gameObject.AddComponent<GraphicRaycaster>(); marks = Ui.Fill(root, "Marks"); marks.SetSiblingIndex(1); line = Make(26); line.Box.name = "DealerLine";
            purse = Ui.Rect(root, 0, 0, 300, 50, back, 0, 7, "Purse").rectTransform; Pin(purse, Vector2.zero, new Vector2(20, 92)); Chip(purse, 12, 9, 32, 3); money = Ui.Label(purse, "", 54, 1, 240, 48, 27, FlowStyle.LampLight); debt = Ui.Label(purse, "", 160, 1, 240, 48, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); round = Ui.Label(purse, "", 16, 44, 340, 34, 19, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            panel = Ui.Rect(root, 0, 0, 900, 142, back, 0, 12, "Table21").rectTransform; Pin(panel, new Vector2(.5f, 0), new Vector2(0, 12)); panelGroup = panel.gameObject.AddComponent<CanvasGroup>(); status = Ui.Label(panel, "", 20, 6, 860, 42, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); buttons = Ui.Box(panel, "Buttons", 0, 50, 900, 84); panel.gameObject.SetActive(false);
            sheet = Ui.Box(root, "Ranking", 0, 0, 760, 560); Pin(sheet, new Vector2(.5f, .5f), new Vector2(0, 60)); sheet.gameObject.SetActive(false);
        }
        static void Pin(RectTransform r, Vector2 corner, Vector2 at) { r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = at; }
        static void Left(Text t, float x, float y, float w) { var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.sizeDelta = new Vector2(w, r.sizeDelta.y); r.anchoredPosition = new Vector2(x, -y); }
        /// <summary>一枚筹码的小图。kind 是第几种。</summary>
        public static RectTransform Chip(Transform on, float x, float y, float s, int kind)
        {
            var o = Ui.Oval(on, x, y, s, s, PawsMat.Hex(ChipPile.Hex[kind]), Mathf.Max(2, s * .06f), "Chip"); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Ui.Oval(o.transform, s * (.5f + .39f * Mathf.Cos(a)) - s * .07f, s * (.5f + .39f * Mathf.Sin(a)) - s * .07f, s * .14f, s * .14f, FlowStyle.Cream, 0, "Notch"); } Ui.Oval(o.transform, s * .21f, s * .21f, s * .58f, s * .58f, FlowStyle.Cream, Mathf.Max(1, s * .035f), "Face"); return o.rectTransform;
        }

        // ================= 每帧 =================
        /// <summary>seated：我坐在吧凳上。crowd 是别人站着、坐着的地方：我站在外面看时，被他们挡住的字不写。</summary>
        public void Step(bool seated, TwentyDesk desk, IEnumerable<Vector3> crowd, float dt)
        {
            var me = Me; if (me == null) return; trust = Mathf.Max(0, trust - dt); int chair = T.ChairOf(me.Peer); bool on = seated && chair >= 0; Purse(me, on, chair); if (panel.gameObject.activeSelf != on) { panel.gameObject.SetActive(on); mode = ""; } bool list = on && T.Phase == TwentyPhase.Report; if (sheet.gameObject.activeSelf != list) sheet.gameObject.SetActive(list); if (list) Rank(me); else sheetKey = "";
            if (on) Panel(me, T.Seats[chair]); hiders.Clear(); if (!on) hiders.AddRange(crowd); Marks(desk);
        }

        void Purse(SeatPlayer me, bool on, int chair)
        {
            int have = me.Chips; var s = on ? T.Seats[chair] : null; if (s != null && T.Phase == TwentyPhase.Bets) have -= Mathf.Min(Bet(s), have); string key = have + "|" + me.Debt + "|" + on + (s != null ? T.Played + "|" + T.Phase + s.Net : "") + Lang.Now + GameSettings.Current.TextSize; if (key == purseKey) return; purseKey = key;
            money.text = Chips.Say(have); float w = money.preferredWidth; Left(money, 54, 1, w + 4); debt.text = me.Debt > 0 ? Lang.F("欠酒店 {0}", Chips.Say(me.Debt)) : ""; float d = me.Debt > 0 ? debt.preferredWidth : 0; Left(debt, 54 + w + 18, 1, d + 4); round.gameObject.SetActive(on); float wide = 54 + w + (d > 0 ? d + 18 : 0) + 18;
            if (on) { int hand = Mathf.Min(TwentyTable.Hands, T.Played + (T.Phase is TwentyPhase.Pay or TwentyPhase.Report ? 0 : 1)); round.text = Lang.F("第 {0} / {1} 手　　这一轮 {2}", hand, TwentyTable.Hands, Chips.Net(s.Net)); float r = round.preferredWidth; Left(round, 16, 45, r + 4); wide = Mathf.Max(wide, r + 34); }
            purse.sizeDelta = new Vector2(wide, on ? 84 : 50); purse.anchoredPosition = new Vector2(20, on ? 16 : 92);
        }

        // ---- 底下那排按钮 ----
        /// <summary>我现在押着多少。刚点过就先按点的算，不等房主回话。</summary>
        int Bet(TwentySeat s) => trust > 0 && bet >= 0 ? bet : s.Bet;
        void Stake(TwentySeat s, int n) { bet = Mathf.Clamp(n, 0, Me.Chips) / Chips.Least * Chips.Least; trust = Trust; rooms.Play(TwentyAct.Bet, bet); Clicked?.Invoke(); }
        void Panel(SeatPlayer me, TwentySeat s)
        {
            var t = T; bool turn = t.Turn >= 0 && t.Seats[t.Turn] == s && t.Phase == TwentyPhase.Turns; bool Can(TwentyAct a) => t.Can(me.Peer, a, me.Chips); int left = Mathf.CeilToInt(t.Left); string wait = t.Left > 0 ? Lang.F("（{0}）", left) : ""; if (t.Phase != TwentyPhase.Bets) { bet = -1; trust = 0; }
            string say; var other = t.Turn >= 0 ? rooms.Room.Players.FirstOrDefault(p => p.Peer == t.Seats[t.Turn].Peer) : null; int stake = Bet(s);
            switch (t.Phase)
            {
                case TwentyPhase.Bets: say = s.Ready ? Lang.F("押了 {0}，等别人", Chips.Say(s.Bet)) + wait : Lang.F("押多少？　{0}", Chips.Say(stake)) + wait; break;
                case TwentyPhase.Insurance: say = !s.Playing ? Lang.T("这一手已经开打，下一手就有你") : s.Asked ? Lang.T("等别人答复") + wait : Lang.F("庄家亮着 A。押 {0} 买保险，他真是黑杰克就赔 {1}", Chips.Say(s.Hands[0].Bet / 2), Chips.Say(s.Hands[0].Bet)) + wait; break;
                case TwentyPhase.Turns: say = turn && t.Now != null ? (s.Hands.Count > 1 ? Lang.F("第 {0} 手　", t.TurnHand + 1) : "") + Lang.F("你有 {0} 点", t.Now.Total) + wait : !s.Playing ? Lang.T("这一手已经开打，下一手就有你") : other != null ? Lang.F("等 {0} 决定", rooms.Room.DisplayName(other)) + wait : ""; break;
                case TwentyPhase.Pay: say = !s.Playing ? Lang.T("下一手就有你") : s.Won > 0 ? Lang.F("赢了 {0}", Chips.Say(s.Won)) : s.Won < 0 ? Lang.F("输了 {0}", Chips.Say(-s.Won)) : Lang.T("平手，注码退给你"); break;
                case TwentyPhase.Report: say = s.Ready ? Lang.T("等别人") + wait : Lang.T("五手打完了") + wait; break;
                default: say = s.Playing || t.Phase == TwentyPhase.Idle ? Lang.T("发牌中") : Lang.T("这一手已经开打，下一手就有你"); break;
            }
            if (status.text != say) status.text = say; var tint = t.Phase == TwentyPhase.Pay && s.Playing ? s.Won > 0 ? FlowStyle.LampLight : s.Won < 0 ? FlowStyle.SkyBlue : FlowStyle.Cream : turn || t.Phase == TwentyPhase.Bets && !s.Ready ? FlowStyle.LampLight : FlowStyle.Cream; if (status.color != tint) status.color = tint;

            string kind = t.Phase == TwentyPhase.Bets ? s.Ready ? "change" : "bet" : t.Phase == TwentyPhase.Insurance && s.Playing && !s.Asked ? "insure" : turn ? "move" : t.Phase == TwentyPhase.Report && !s.Ready ? "again" : t.Phase == TwentyPhase.Pay && !s.Ready && s.Playing ? "next" : "none"; string now = kind + Lang.Now + GameSettings.Current.TextSize; if (now != mode) { mode = now; Lay(kind); }
            foreach (var k in keys) { bool ok = Allowed(k.Key, kind, me, s, stake, Can); if (k.Button.interactable != ok) { k.Button.interactable = ok; k.Button.Repaint(); } }
        }
        static bool Allowed(char key, string kind, SeatPlayer me, TwentySeat s, int stake, Func<TwentyAct, bool> can)
        {
            switch (kind)
            {
                case "bet": return key >= '1' && key <= '4' ? stake + Chips.Kinds[key - '1'] <= me.Chips : key == 'C' ? stake > 0 : key == 'V' ? stake < me.Chips / Chips.Least * Chips.Least : stake >= Chips.Least && stake <= me.Chips;
                case "move": return can(key == '1' ? TwentyAct.Hit : key == '2' ? TwentyAct.Stand : key == '3' ? TwentyAct.Double : TwentyAct.Split); case "insure": return can(key == '1' ? TwentyAct.Insure : TwentyAct.NoInsure); default: return true;
            }
        }
        TwentySeat Mine => T.Of(Me.Peer);
        void Lay(string kind)
        {
            Ui.Clear(buttons); keys.Clear(); float x = 0; const float H = 76, Gap = 12;
            void Add(char key, string text, float w, Look look, Action go, int chip = -1)
            {
                var b = Ui.Button(buttons, chip < 0 ? text : null, x, 2, w, H, look, null, 27, "T21_" + key); b.onClick.AddListener(() => go()); var cap = Ui.Rect(b.Body, 7, 7, 26, 26, look == Look.Night ? FlowStyle.Cream : FlowStyle.Ink, 0, 5, "Cap"); Ui.Label(cap.transform, key.ToString(), 0, 0, 26, 26, 17, look == Look.Night ? FlowStyle.Ink : FlowStyle.Cream, TextAnchor.MiddleCenter);
                if (chip >= 0) { Chip(b.Body, w / 2 - 13, 5, 42, chip); Ui.Label(b.Body, text, 4, 45, w - 8, 28, 22, FlowStyle.Cream, TextAnchor.MiddleCenter); } else if (b.Label != null) { b.Label.rectTransform.sizeDelta -= new Vector2(26, 0); b.Label.rectTransform.anchoredPosition += new Vector2(13, 0); } keys.Add((key, b, go)); x += w + Gap;
            }
            switch (kind)
            {
                case "bet":
                    for (int i = 0; i < Chips.Kinds.Length; i++) { int n = Chips.Kinds[i]; Add((char)('1' + i), Chips.Say(n), 104, Look.Night, () => { var s = Mine; if (s != null && Bet(s) + n <= Me.Chips) Stake(s, Bet(s) + n); }, i); }
                    Add('C', Lang.T("清空"), 128, Look.Cream, () => { if (Mine != null) Stake(Mine, 0); }); Add('V', Lang.T("全押"), 128, Look.Brick, () => { if (Mine != null) Stake(Mine, Me.Chips); }); Add('E', Lang.T("好了"), 176, Look.Lamp, () => { if (Mine != null && Bet(Mine) >= Chips.Least) { trust = 0; rooms.Play(TwentyAct.Ready); } }); break;
                case "change": Add('E', Lang.T("改一改"), 220, Look.Night, () => { if (Mine != null) Stake(Mine, Mine.Bet); }); break;
                case "insure": Add('1', Lang.T("买保险"), 240, Look.Lamp, () => rooms.Play(TwentyAct.Insure)); Add('2', Lang.T("不买"), 200, Look.Cream, () => rooms.Play(TwentyAct.NoInsure)); break;
                case "move": Add('1', Lang.T("要牌"), 200, Look.Lamp, () => rooms.Play(TwentyAct.Hit)); Add('2', Lang.T("停牌"), 200, Look.Cream, () => rooms.Play(TwentyAct.Stand)); Add('3', Lang.T("加倍"), 200, Look.Night, () => rooms.Play(TwentyAct.Double)); Add('4', Lang.T("分牌"), 200, Look.Night, () => rooms.Play(TwentyAct.Split)); break;
                case "next": Add('E', Lang.T("接着打"), 240, Look.Lamp, () => rooms.Play(TwentyAct.Ready)); break;
                case "again": Add('E', Lang.F("再打 {0} 手", TwentyTable.Hands), 300, Look.Lamp, () => rooms.Play(TwentyAct.Ready)); Add('Q', Lang.T("起身"), 200, Look.Cream, () => Leave?.Invoke()); break;
            }
            float wide = Mathf.Max(0, x - Gap); buttons.sizeDelta = new Vector2(wide, 84); buttons.anchorMin = buttons.anchorMax = new Vector2(.5f, 1); buttons.pivot = new Vector2(.5f, 1); buttons.anchoredPosition = new Vector2(0, -50); panel.sizeDelta = new Vector2(Mathf.Max(wide + 48, 620), keys.Count > 0 ? 142 : 56); var r = status.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 1); r.anchoredPosition = new Vector2(0, -7); r.sizeDelta = new Vector2(panel.sizeDelta.x - 40, 42);
        }
        /// <summary>按了键盘上的一个键。有这个按钮、现在能按，就当点了它。</summary>
        public bool Press(char key) { foreach (var k in keys) if (k.Key == key && Open && k.Button.interactable) { k.Do(); return true; } return false; }
        /// <summary>现在能按的键，检查用。</summary>
        public string Keys => Open ? new string(keys.Where(k => k.Button.interactable).Select(k => k.Key).ToArray()) : "";

        // ---- 打完五手的名次 ----
        void Rank(SeatPlayer me)
        {
            var l = T.Ranking(); string key = Lang.Now + string.Join(",", l.Select(s => s.Peer + ":" + s.Net + s.Ready)); if (key == sheetKey) return; sheetKey = key; Ui.Clear(sheet); float h = 164 + l.Count * 66; sheet.sizeDelta = new Vector2(760, h); var c = Ui.Card(sheet, 0, 0, 760, h, FlowStyle.NightDeep, "Sheet"); Ui.Title(c, Lang.F("{0} 手打完", TwentyTable.Hands), 30, 10, 460, 74, 42, FlowStyle.Cream); Ui.Seal(c, Lang.T("名次"), 676, 6, 30);
            Ui.Label(c, Lang.T("这一轮"), 390, 72, 150, 34, 18, FlowStyle.CreamDim, TextAnchor.MiddleRight, false); Ui.Label(c, Lang.T("手里还有"), 556, 72, 150, 34, 18, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
            for (int i = 0; i < l.Count; i++)
            {
                var s = l[i]; var p = rooms.Room.Players.FirstOrDefault(x => x.Peer == s.Peer); if (p == null) continue; float y = 112 + i * 66; bool mine = p == me; Ui.Rect(c, 20, y, 696, 58, mine ? FlowStyle.LampDeep : FlowStyle.Dusk, 3, 8, "Row"); var ink = mine ? FlowStyle.Ink : FlowStyle.Cream; Ui.Badge(c, (1 + l.Count(o => o.Net > s.Net)).ToString(), 30, y + 7, 44, i == 0, 24);
                Ui.Label(c, rooms.Room.DisplayName(p) + (s.Ready ? "　" + Lang.T("再来") : ""), 90, y + 2, 300, 54, 25, ink); Ui.Label(c, Chips.Net(s.Net), 390, y + 2, 150, 54, 28, mine ? FlowStyle.Ink : s.Net > 0 ? FlowStyle.LampLight : s.Net < 0 ? FlowStyle.SkyBlue : FlowStyle.Cream, TextAnchor.MiddleRight);
                Ui.Label(c, Chips.Say(p.Chips), 556, y + (p.Debt > 0 ? 0 : 2), 150, p.Debt > 0 ? 36 : 54, 23, ink, TextAnchor.MiddleRight); if (p.Debt > 0) Ui.Label(c, Lang.F("欠酒店 {0}", Chips.Say(p.Debt)), 496, y + 32, 210, 24, 16, ink, TextAnchor.MiddleRight, false);
            }
        }

        // ---- 桌上的字和庄家的话 ----
        Tag Make(int size)
        {
            var b = Ui.Rect(marks, 0, 0, 100, 34, back, 0, 7, "Mark"); var t = new Tag { Box = b.rectTransform, Back = b, Group = b.gameObject.AddComponent<CanvasGroup>(), Name = Ui.Label(b.transform, "", 0, 0, 100, 34, size, FlowStyle.Cream, TextAnchor.MiddleCenter) }; t.Name.resizeTextForBestFit = false; t.Name.horizontalOverflow = HorizontalWrapMode.Overflow; t.Name.verticalOverflow = VerticalWrapMode.Overflow; t.Box.anchorMin = t.Box.anchorMax = t.Box.pivot = new Vector2(.5f, .5f); t.Group.alpha = 0; return t;
        }
        void Put(Tag g, string text, Vector3 at, int look, float near, float size, float tall)
        {
            if (g.Text != text || g.Look != look)
            {
                g.Text = text; g.Look = look; g.Name.text = text; float w = g.Name.preferredWidth + 22; g.Box.sizeDelta = new Vector2(Mathf.Max(w, tall * 1.25f), tall); var r = g.Name.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; var k = (TwentyMark.Kind)look; bool lit = k is TwentyMark.Kind.Active or TwentyMark.Kind.Win;
                g.Back.Paint(lit ? FlowStyle.Lamp : k == TwentyMark.Kind.Lose ? new Color(.42f, .14f, .12f, .92f) : back, FlowStyle.Ink); g.Back.SetVerticesDirty(); g.Name.color = lit ? FlowStyle.Ink : k == TwentyMark.Kind.Bet ? FlowStyle.LampLight : FlowStyle.Cream;
            }
            var v = cam.WorldToViewportPoint(at); bool on = text != "" && v.z > .15f && v.z < Gone && v.x > -.1f && v.x < 1.1f; g.Group.alpha = on ? 1 - Mathf.InverseLerp(Fade, Gone, v.z) : 0; if (!on) return; g.Box.anchorMin = g.Box.anchorMax = new Vector2(v.x, v.y); g.Box.anchoredPosition = Vector2.zero; g.Box.localScale = Vector3.one * Mathf.Clamp(near / v.z, .5f, 1.15f) * size;
        }
        readonly List<Vector3> hiders = new List<Vector3>();
        bool Hidden(Vector3 at) { Vector3 from = cam.transform.position, d = at - from; d.y = 0; float l = d.sqrMagnitude; foreach (var h in hiders) { var q = h - from; q.y = 0; float k = Vector3.Dot(q, d) / Mathf.Max(l, 1e-4f); if (k > .05f && k < .97f && (q - d * k).sqrMagnitude < .045f) return true; } return false; }
        void Marks(TwentyDesk desk)
        {
            int n = 0; if (desk != null) foreach (var m in desk.Marks) { if (hiders.Count > 0 && Hidden(m.At)) continue; if (n >= tags.Count) tags.Add(Make(24)); Put(tags[n++], m.Text, m.At, (int)m.Look, 1.05f, m.Look == TwentyMark.Kind.Bet ? .74f : m.Mine ? 1 : .88f, 36); } for (; n < tags.Count; n++) if (tags[n].Group.alpha > 0) tags[n].Group.alpha = 0;
            if (desk?.Dealer != null) Put(line, desk.Line, desk.Dealer.Root.position + Vector3.up * (WalkMetrics.EyeHeight + .50f), 0, 1.9f, 1, 42); else line.Group.alpha = 0;
        }
    }
}
