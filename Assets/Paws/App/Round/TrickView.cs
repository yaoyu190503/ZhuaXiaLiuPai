using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 加单、抽牌、贴牌的画面：谁打的、有什么效果；选人时的名单和圈；被选中时摊开的一排牌背；谁能贴、还剩多久。
    /// 只负责显示和看鼠标指着什么，规则在 RoundGame 和 CardTrick。
    /// </summary>
    public sealed class TrickView
    {
        // ---- 可调 ----
        const float Wide = 640, ChipWidth = 158, ChipHeight = 50;
        /// <summary>摊开的牌背多宽、两张之间最多隔多少、整排最多多宽，鼠标指着时抬高多少。设计像素。</summary>
        const float CardWidth = 128, CardStep = 142, RowMost = 1080, Raise = 26;
        const float CardHeight = CardWidth * SeatMetrics.CardHeight / SeatMetrics.CardWidth;

        sealed class Chip { public int Seat; public RectTransform Box; public Shape Face; public Text Name, Key; }
        readonly RoundDirector dir; readonly RectTransform canvas, panel, list, row; readonly Shape back, time, track, ring; readonly Text title, note; readonly List<Chip> chips = new List<Chip>(); readonly List<RectTransform> cards = new List<RectTransform>(); readonly List<int> ids = new List<int>(); int hover = -1; float step;
        CardTrick T => dir.Game.Trick; SheriffDirector S => dir.Sheriff;

        /// <summary>轮到本人选人。</summary>
        public bool Choosing => T.Phase == TrickPhase.Choose && T.From == dir.Me;
        /// <summary>轮到本人挑一张。</summary>
        public bool Picking => T.Phase == TrickPhase.Pick && T.Target == dir.Me;
        /// <summary>鼠标指着哪个座位（选人时）或第几张牌（挑牌时），没有是 -1。</summary>
        public int Hover { get => hover; set { if (hover == value) return; hover = value; if (value >= 0) UiSounds.Pop(); } }

        public TrickView(RoundDirector d, RectTransform root, RectTransform stage)
        {
            dir = d; canvas = root; ring = Ui.Oval(root, 0, 0, 100, 100, FlowStyle.None, 9, "TrickRing"); ring.Rough = 2.2f;
            back = Ui.Rect(stage, (FlowStyle.W - Wide) / 2, 12, Wide, 108, FlowStyle.Green, 5, 12, "Trick"); back.Shadow = new Color(.04f, .03f, .06f, .8f); panel = back.rectTransform; title = Ui.Title(panel, "", 0, 2, Wide, 62, 40, FlowStyle.LampLight, TextAnchor.MiddleCenter, 5); note = Ui.Label(panel, "", 14, 60, Wide - 28, 38, 23, FlowStyle.Cream, TextAnchor.MiddleCenter);
            track = Ui.Rect(panel, 18, 98, Wide - 36, 6, FlowStyle.Dusk, 0, 0, "Track"); time = Ui.Rect(panel, 18, 98, Wide - 36, 6, FlowStyle.Lamp, 0, 0, "Time"); time.Rough = 0; var r = time.rectTransform; r.pivot = new Vector2(0, .5f); r.anchoredPosition = new Vector2(18, r.anchoredPosition.y);

            int n = S.Others.Count; float w = n * (ChipWidth + 12) - 12; list = Ui.Box(stage, "TrickPeople", (FlowStyle.W - w) / 2, 130, w, ChipHeight);
            for (int i = 0; i < n; i++)
            {
                int seat = S.Others[i]; var face = Ui.Rect(list, i * (ChipWidth + 12), 0, ChipWidth, ChipHeight, FlowStyle.Cream, 4, 8, "Pick" + seat); var c = new Chip { Seat = seat, Box = face.rectTransform, Face = face };
                c.Key = Ui.Label(c.Box, (i + 1).ToString(), 6, 3, 34, ChipHeight - 6, 26, FlowStyle.Brick, TextAnchor.MiddleCenter); c.Name = Ui.Label(c.Box, S.ShortOf(seat), 40, 3, ChipWidth - 50, ChipHeight - 6, 24, FlowStyle.Ink, TextAnchor.MiddleCenter); chips.Add(c);
            }
            row = Ui.Box(canvas, "TrickCards", 0, 0, 10, CardHeight); row.anchorMin = row.anchorMax = new Vector2(.5f, .5f); row.pivot = new Vector2(.5f, .5f); row.anchoredPosition = new Vector2(0, 40);
            Changed(TrickPhase.None); Refresh(0, true);
        }

        public void Changed(TrickPhase p)
        {
            hover = -1; bool from = T.From == dir.Me, to = T.Target == dir.Me; string who = p == TrickPhase.None || from ? "" : S.ShortOf(T.From), whom = T.Target < 0 || to ? "" : S.ShortOf(T.Target);
            Show(panel, p != TrickPhase.None); Show(list, Choosing); Show(row, Picking); bool clock = p == TrickPhase.Choose || p == TrickPhase.Pick || p == TrickPhase.Stick; Show(track.rectTransform, clock); Show(time.rectTransform, clock); back.Paint(p == TrickPhase.Extra ? FlowStyle.Green : p == TrickPhase.Stick ? Teal : FlowStyle.Plum, FlowStyle.Ink); note.rectTransform.anchoredPosition = new Vector2(note.rectTransform.anchoredPosition.x, -(clock ? 56 : 60) - 19);
            switch (p)
            {
                case TrickPhase.Extra: Put(title, from ? Lang.T("你打出了加单！") : Lang.F("{0}打出了加单！", who)); Put(note, from ? Lang.T("其他人每人摸 1 张，你不用摸") : Lang.F("除了{0}，每人摸 1 张，你也要摸", who)); break;
                case TrickPhase.Choose: Put(title, from ? Lang.T("选一个人") : Lang.F("{0}打出了抽牌！", who)); Put(note, from ? Lang.T("点那只动物，或按数字键，让他从你手里抽走 1 张") : Lang.T("正在选人，选中谁，谁就从他手里抽走 1 张")); break;
                case TrickPhase.Pick: Put(title, to ? Lang.F("{0}选了你！", who) : from ? Lang.F("你选了{0}", whom) : Lang.F("{0} 选了 {1}", who, whom)); Put(note, to ? Lang.T("从他手里挑 1 张，点下面的牌背") : from ? Lang.F("{0}正在挑你的牌…", whom) : Lang.F("{0}正在从他手里挑 1 张…", whom)); if (to) Lay(); break;
                case TrickPhase.Show: Put(title, to ? Lang.T("你抽走了 1 张") : Lang.F("{0}抽走了 1 张", whom)); Put(note, Result()); break;
                case TrickPhase.Stick: Sticking(); break;
            }
        }
        /// <summary>贴牌的底色，和牌面一样是青色。</summary>
        static readonly Color Teal = new Color(.090f, .376f, .416f);
        /// <summary>等人贴的时候：自己手里有就催一下，只有自己看得到这句。</summary>
        void Sticking()
        {
            int n = dir.Game.Number; bool can = dir.Game.CanPlay(dir.Me);
            Put(title, can ? Lang.F("你有 {0}，快贴！", n) : T.From == dir.Me ? Lang.T("你打出了贴牌！") : Lang.F("{0}打出了贴牌！", S.ShortOf(T.From))); Put(note, can ? Lang.F("把 {0} 拖上去，再从你的下家接着出", n) : Lang.F("谁有 {0}，都能马上再贴 1 张", n)); back.Paint(Teal, can ? FlowStyle.Lamp : FlowStyle.Ink);
        }
        /// <summary>抽走的是哪张，只有给的人和拿的人看得到名字。</summary>
        string Result()
        {
            string card = ""; if (T.From == dir.Me || T.Target == dir.Me) foreach (var c in dir.Game.Hands(T.Target).Hand) if (c.Id == T.Card && c.Known) card = c.Face.DisplayName; int left = dir.Game.Hands(T.From).Hand.Count;
            if (T.Target == dir.Me) return card != "" ? Lang.F("你抽到了 {0}", card) : Lang.T("你抽到了 1 张牌"); if (T.From == dir.Me) return left == 0 ? Lang.F("你的 {0} 归他了，你的牌出完了！", card) : Lang.F("你的 {0} 归他了", card); return Lang.F(left == 0 ? /*zh*/"{0}手里没牌了！" : /*zh*/"{0}手里少了 1 张", S.ShortOf(T.From));
        }

        /// <summary>把他手里的牌一张张摊开，只看得到牌背。</summary>
        void Lay()
        {
            foreach (var c in cards) Ui.Remove(c.gameObject); cards.Clear(); ids.Clear(); var hand = dir.Game.Hands(T.From).Hand; int n = hand.Count; step = n < 2 ? CardStep : Mathf.Min(CardStep, (RowMost - CardWidth) / (n - 1)); var art = CardArt.Back(); row.sizeDelta = new Vector2(CardWidth + step * (n - 1), CardHeight);
            for (int i = 0; i < n; i++)
            {
                var b = Ui.Box(row, "PickCard" + i, i * step, 0, CardWidth, CardHeight); var edge = Ui.Rect(b, -4, -4, CardWidth + 8, CardHeight + 8, FlowStyle.Ink, 0, 9, "Edge"); edge.Shadow = new Color(.04f, .03f, .06f, .7f); edge.ShadowOffset = new Vector2(5, -6); var img = Ui.Box(b, "Back", 0, 0, CardWidth, CardHeight).gameObject.AddComponent<RawImage>(); img.raycastTarget = false; if (art != null) img.texture = art; else img.color = FlowStyle.Dusk; cards.Add(b); ids.Add(hand[i].Id);
            }
        }
        /// <summary>第 n 张的编号。</summary>
        public int CardAt(int n) => n >= 0 && n < ids.Count ? ids[n] : 0;

        /// <summary>calm：警长没在抓人。加单发牌时可能被哨声打断，先收起来。</summary>
        public void Refresh(float dt, bool calm)
        {
            var p = T.Phase; Show(panel, p != TrickPhase.None && calm); if (p == TrickPhase.None) { Show(ring.rectTransform, false); return; } if (p == TrickPhase.Show) Put(note, Result()); if (p == TrickPhase.Stick) Sticking(); if (Picking && ids.Count != dir.Game.Hands(T.From).Hand.Count) Lay();   // 联机时他的手牌可能晚一点才到
            if (time.gameObject.activeSelf) { time.rectTransform.localScale = new Vector3(T.Left, 1, 1); time.color = T.Left < .3f ? FlowStyle.Brick : FlowStyle.Lamp; }
            if (Choosing) foreach (var c in chips) c.Face.color = c.Seat == hover ? FlowStyle.Lamp : FlowStyle.Cream;
            if (Picking) for (int i = 0; i < cards.Count; i++) { var c = cards[i]; float to = -CardHeight / 2 + (i == hover ? Raise : 0), k = dt <= 0 ? 1 : 1 - Mathf.Exp(-dt * 22); c.anchoredPosition = new Vector2(c.anchoredPosition.x, Mathf.Lerp(c.anchoredPosition.y, to, k)); }
            int at = Choosing ? hover : p == TrickPhase.Pick && T.Target != dir.Me ? T.Target : -1; bool show = at >= 0 && S.View.OnScreen(at, out var mid, out var size) && Circle(mid, size); Show(ring.rectTransform, show); if (show) ring.Paint(FlowStyle.None, FlowStyle.Lamp);
        }
        bool Circle(Vector2 mid, Vector2 size) { var r = ring.rectTransform; r.anchorMin = mid - size; r.anchorMax = mid + size; r.anchoredPosition = r.sizeDelta = Vector2.zero; return true; }

        /// <summary>鼠标指着谁或哪张牌。</summary>
        public int At(Vector2 screen)
        {
            var cam = dir.Cam; if (Picking) { for (int i = cards.Count - 1; i >= 0; i--) if (RectTransformUtility.RectangleContainsScreenPoint(cards[i], screen, cam)) return i; return -1; }
            if (!Choosing) return -1; foreach (var c in chips) if (RectTransformUtility.RectangleContainsScreenPoint(c.Box, screen, cam)) return c.Seat;
            Vector2 v = cam.ScreenToViewportPoint(screen); int best = -1; float near = 1; foreach (var c in chips) if (S.View.OnScreen(c.Seat, out var mid, out var size)) { float d = new Vector2((v.x - mid.x) / size.x, (v.y - mid.y) / size.y).magnitude; if (d < near) { near = d; best = c.Seat; } } return best;
        }
        static void Show(RectTransform r, bool on) { if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }
    }
}
