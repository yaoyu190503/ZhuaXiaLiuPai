using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>出牌的提示画面：抽身份、轮到谁、能接哪几个数字、该摸牌了、谁赢了。只负责显示，规则在 RoundGame。</summary>
    public sealed class RoundView
    {
        // ---- 可调 ----
        /// <summary>“轮到你了”停多久、淡出多久；临时提示停多久。秒。</summary>
        const float CallSeconds = 1.25f, CallFade = .3f, NudgeSeconds = 2f;
        const float Dot = 46;
        static readonly Color dark = new Color(.08f, .07f, .11f, .90f);

        readonly RoundDirector dir; readonly RectTransform canvas, stage, roles, strip, ask, call, mark, ribbon, partyTime; readonly CanvasGroup callFade; readonly Text rolesTitle, rolesNote, who, want, askText, callNote, markText, word, reason, paid; readonly Shape rolesTime, time, partyLeft, stripBack, askBack, ribbonBack, ring;
        readonly Shape[] dots = new Shape[RoundGame.Highest]; readonly Text[] nums = new Text[RoundGame.Highest]; string nudge; float nudgeLeft, callLeft, beat;
        /// <summary>抢铃的画面。</summary>
        public BellView Bell { get; private set; }
        /// <summary>加单、抽牌、贴牌的画面。</summary>
        public TrickView Trick { get; private set; }
        public RectTransform Canvas => canvas;
        RoundGame G => dir.Game;

        // ---- 只剩 1 张：头顶标红 ----
        sealed class Last { public RectTransform Box; public Text Say; public float Age; }
        readonly Dictionary<int, Last> lasts = new Dictionary<int, Last>();
        /// <summary>刚变成 1 张时弹一下，多少秒；头在画面外时，牌子贴着画面边多远（画面宽的几成）。</summary>
        static readonly Vector2 LastOwn = new Vector2(-250, 262); const float LastPop = .34f, LastEdge = .088f, LastLow = .53f, LastHigh = .765f;
        /// <summary>右上角语音小牌的左边，离画面右边多远。头顶的牌子不伸进去。</summary>
        const float VoiceLeft = 296, VoiceBottom = 104;
        /// <summary>右上角“谁在说话”那几行最低到哪里，设计像素。</summary>
        public System.Func<float> TalkBottom;
        /// <summary>这个座位只剩一张牌了，大家都看得到。藏牌的动作没做完之前，那张牌还算在手里。</summary>
        public bool LastOf(int seat) => G.Phase == RoundPhase.Play && dir.Sheriff.Game.Hands(seat).Hand.Count == 1;

        void Lasts(float dt)
        {
            foreach (int s in G.Seats)
            {
                var l = lasts[s]; bool on = LastOf(s); Show(l.Box, on); if (!on) { l.Age = 0; continue; } l.Age += dt; bool still = GameSettings.Current.ReduceShake; l.Box.localScale = Vector3.one * (still ? 1 : 1 + .45f * Mathf.Pow(1 - Mathf.Clamp01(l.Age / LastPop), 2) + .035f * Mathf.Sin(beat * 4.2f)); if (s == dir.Me) continue;
                var at = Above(s, out bool seen); l.Box.anchorMin = l.Box.anchorMax = at; l.Box.anchoredPosition = new Vector2(0, 10); float w = seen ? 150 : 236; if (l.Box.sizeDelta.x != w) l.Box.sizeDelta = new Vector2(w, 40); Put(l.Say, seen ? Lang.T("只剩 1 张") : Lang.F("{0} 只剩 1 张", dir.Sheriff.ShortOf(s)));
            }
        }
        /// <summary>他头顶（光环、帽子的上面）在画面哪里。头不在画面里时，给靠他那一边的画面边上，seen 是 false。</summary>
        Vector2 Above(int seat, out bool seen)
        {
            var cam = dir.Cam; var rig = dir.RigOf(seat); var head = rig.Anchor(RigAnchor.Halo).position + Vector3.up * .035f; var c = cam.WorldToViewportPoint(head); seen = c.z > .25f && c.x > .03f && c.x < .97f && c.y > .3f && c.y < 1.15f; if (seen) return new Vector2(Mathf.Clamp(c.x, LastEdge * .6f, 1 - LastEdge * .6f), Mathf.Min(c.y, .845f));
            return new Vector2(cam.transform.InverseTransformPoint(head).x < 0 ? LastEdge : 1 - LastEdge, c.z > .25f && c.x > -.12f && c.x < 1.12f ? Mathf.Clamp(c.y, LastLow, LastHigh) : LastLow);   // 露出半张脸的，牌子还在他头顶上；整个头都看不到的，放在他的手上方
        }

        public RoundView(RoundDirector d)
        {
            dir = d; var cam = d.Cam; var g = new GameObject("RoundHud", typeof(RectTransform)); g.transform.SetParent(d.transform, false); var v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceCamera; v.worldCamera = cam; v.planeDistance = Mathf.Max(cam.nearClipPlane * 1.55f, .0575f); v.sortingOrder = 15;   // 在按键面板上面，抓人的大字下面
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; canvas = (RectTransform)g.transform;
            ring = Ui.Oval(canvas, 0, 0, 100, 100, FlowStyle.None, 8, "PileRing"); ring.Rough = 2f;

            // 只剩 1 张的红牌子，浮在他头顶；自己的在手牌上方
            foreach (int seat in d.Game.Seats)
            {
                bool own = seat == d.Me; var l = new Last(); var b = Ui.Rect(canvas, 0, 0, own ? 190 : 150, 40, FlowStyle.Brick, 4, 8, "Last" + seat); b.Line = FlowStyle.Cream; l.Box = b.rectTransform; l.Box.pivot = new Vector2(.5f, 0); l.Say = Ui.Label(l.Box, own ? Lang.T("你只剩 1 张") : Lang.T("只剩 1 张"), 6, 1, own ? 178 : 138, 37, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); var say = l.Say.rectTransform; say.anchorMin = Vector2.zero; say.anchorMax = Vector2.one; say.offsetMin = new Vector2(4, 2); say.offsetMax = new Vector2(-4, -1);
                if (own) { l.Box.anchorMin = l.Box.anchorMax = new Vector2(.5f, 0); l.Box.anchoredPosition = LastOwn; } lasts[seat] = l; Show(l.Box, false);
            }

            // 轮到谁的小牌，浮在他头顶
            float mw = Lang.Latin ? 214 : 156; var m = Ui.Rect(canvas, 0, 0, mw, 38, FlowStyle.Lamp, 4, 8, "Mark"); mark = m.rectTransform; mark.pivot = new Vector2(.5f, 0); markText = Ui.Label(mark, "", 6, 1, mw - 12, 36, 22, FlowStyle.Ink, TextAnchor.MiddleCenter); if (markText is LatinText oneLine) oneLine.Mode = LatinText.Rows.One; Ui.Poly(mark, mw / 2 - 15, 34, 30, 15, FlowStyle.Lamp, 4, 0, 1, 1, 1, .5f, 0);

            stage = Ui.Box(canvas, "Stage", 0, 0, FlowStyle.W, FlowStyle.H); stage.anchorMin = stage.anchorMax = new Vector2(.5f, 1); stage.pivot = new Vector2(.5f, 1); stage.anchoredPosition = Vector2.zero;

            // 抽身份
            var r = Ui.Rect(stage, 420, 14, 760, 104, dark, 4, 10, "Roles"); r.Line = FlowStyle.Lamp; roles = r.rectTransform; rolesTitle = Ui.Label(roles, "", 20, 6, 720, 48, 32, FlowStyle.LampLight, TextAnchor.MiddleCenter); rolesNote = Ui.Label(roles, "", 20, 54, 720, 32, 21, FlowStyle.Cream, TextAnchor.MiddleCenter, false); rolesTime = Bar(roles, 18, 90, 724);

            // 轮到谁、能接几
            stripBack = Ui.Rect(stage, 520, 12, 640, 66, dark, 4, 9, "Turn"); strip = stripBack.rectTransform; who = Ui.Label(strip, "", 14, 4, 196, 50, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); want = Ui.Label(strip, "", 494, 4, 134, 50, 23, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            for (int i = 0; i < dots.Length; i++) { dots[i] = Ui.Oval(strip, 216 + i * (Dot + 9), 6, Dot, Dot, FlowStyle.Lamp, 4, "Num" + (i + 1)); nums[i] = Ui.Label(dots[i].transform, (i + 1).ToString(), 0, 0, Dot, Dot - 2, 28, FlowStyle.Ink, TextAnchor.MiddleCenter); }
            time = Bar(strip, 14, 56, 612);

            // 该摸牌了，或者临时一句话
            askBack = Ui.Rect(stage, 560, 86, 560, 46, FlowStyle.Brick, 4, 8, "Ask"); ask = askBack.rectTransform; askText = Ui.Label(ask, "", 14, 2, 532, 42, 24, FlowStyle.Cream, TextAnchor.MiddleCenter);

            call = Ui.Box(stage, "Call", 440, 132, 800, 130); callFade = call.gameObject.AddComponent<CanvasGroup>(); callFade.blocksRaycasts = false; Ui.Title(call, Lang.T("轮到你了"), 0, 0, 800, 80, 64, FlowStyle.LampLight, TextAnchor.MiddleCenter, 7); callNote = Ui.Title(call, "", 0, 76, 800, 44, 32, FlowStyle.Cream, TextAnchor.MiddleCenter, 4);

            ribbonBack = Ui.Rect(stage, 440, 14, 720, 150, FlowStyle.Green, 6, 14, "Ribbon"); ribbonBack.Shadow = new Color(.04f, .03f, .06f, .8f); ribbon = ribbonBack.rectTransform; word = Ui.Title(ribbon, "", 0, 2, 720, 98, 72, FlowStyle.Cream, TextAnchor.MiddleCenter, 6); reason = Ui.Label(ribbon, "", 20, 95, 680, 38, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); paid = Ui.Label(ribbon, "", 20, 70, 680, 34, 25, FlowStyle.LampLight, TextAnchor.MiddleCenter); partyTime = Ui.Box(ribbon, "Party", 0, 0, 720, 150); partyLeft = Bar(partyTime, 24, 135, 672);
            Bell = new BellView(d, canvas, stage); Trick = new TrickView(d, canvas, stage);
        }
        static Shape Bar(Transform p, float x, float y, float w)
        {
            Ui.Rect(p, x, y, w, 6, FlowStyle.Dusk, 0, 0, "Track"); var b = Ui.Rect(p, x, y, w, 6, FlowStyle.Lamp, 0, 0, "Time"); b.Rough = 0; var r = b.rectTransform; r.pivot = new Vector2(0, .5f); r.anchoredPosition = new Vector2(x, r.anchoredPosition.y); return b;
        }

        /// <summary>临时提示一句，例如为什么现在不能摸牌。</summary>
        public void Nudge(string text) { nudge = text; nudgeLeft = NudgeSeconds; }

        public void Changed(RoundPhase p)
        {
            nudgeLeft = callLeft = 0; var s = dir.Sheriff;
            if (p == RoundPhase.Roles) Put(rolesNote, Lang.F("{0} 张牌：1 张警长，{1} 张平民。抽到警长的先出牌。", G.RoleCount, G.RoleCount - 1));
            if (p == RoundPhase.Reveal) { bool mine = G.Sheriff == dir.Me; ribbonBack.color = mine ? FlowStyle.Night : FlowStyle.Green; Put(word, mine ? Lang.T("你是警长") : Lang.T("你是平民")); Put(reason, mine ? Lang.T("你先出牌，然后往左手边一位一位轮") : Lang.F("{0}抽到警长，先出牌", s.NameOf(G.Sheriff))); }
            if (p == RoundPhase.Over) { bool mine = G.Winner == dir.Me; ribbonBack.color = mine ? FlowStyle.Green : FlowStyle.BrickDeep; Put(word, mine ? Lang.T("你赢了！") : Lang.F("{0}赢了", s.ShortOf(G.Winner))); if (G.Bill != null) { word.fontSize = 54; word.rectTransform.anchoredPosition = new Vector2(360, -37); reason.rectTransform.anchoredPosition = new Vector2(360, -118); Put(paid, Paid(G.Bill)); } }
        }
        /// <summary>打完谁付了多少筹码，只说和自己有关的；别人的看左上角积分板。</summary>
        string Paid(RoundBill b)
        {
            var l = b.Of(dir.Me); if (l == null) return Lang.F("大家按剩下的牌，一共付给你 {0} 筹码", Chips.Say(b.Total)); string to = b.ToHotel ? Lang.T("酒店") : dir.Sheriff.ShortOf(G.Winner);
            return l.Short ? l.Paid == 0 ? Lang.F("你剩 {0} 张牌，手里没有筹码可付了", l.Cards) : Lang.F("你剩 {0} 张牌，把最后的 {1} 筹码付给了{2}", l.Cards, Chips.Say(l.Paid), to) : Lang.F("你剩 {0} 张牌，付给{2} {1} 筹码", l.Cards, Chips.Say(l.Paid), to);
        }
        public void TurnBegan(int seat)
        {
            nudgeLeft = 0; bool mine = seat == dir.Me; callLeft = mine ? CallSeconds : 0; if (mine) Put(callNote, G.CanPlay(seat) ? G.Wanted : G.NeedsStamp(seat) ? Lang.T("只剩私账，摸一张给它盖章") : Lang.T("没有能接的，去牌堆摸一张")); Put(who, mine ? Lang.T("轮到你") : Lang.F("轮到 {0}", dir.Sheriff.ShortOf(seat))); Put(markText, mine ? "" : Lang.F("轮到 {0}", dir.Sheriff.ShortOf(seat))); Put(want, G.Wanted);
            who.color = mine ? FlowStyle.LampLight : FlowStyle.Cream; stripBack.Paint(dark, mine ? FlowStyle.Lamp : FlowStyle.Ink);
            if (G.Sticker >= 0) Nudge(G.Sticker == dir.Me ? Lang.F("你贴上了 {0}，从你的下家接着出", G.Number) : Lang.F("{0}贴上了 {1}，从他的下家接着出", dir.Sheriff.ShortOf(G.Sticker), G.Number));
            for (int i = 0; i < dots.Length; i++) { bool last = G.Number == i + 1, can = G.Fits(i + 1); dots[i].Paint(last ? FlowStyle.Brick : can ? FlowStyle.Lamp : FlowStyle.Dusk, last ? FlowStyle.Cream : FlowStyle.Ink); nums[i].color = last ? FlowStyle.Cream : can ? FlowStyle.Ink : FlowStyle.Grey; }
        }

        public void Refresh(float dt)
        {
            Show(canvas, !dir.InputBlocked); if (dir.InputBlocked) return; bool calm = !dir.Paused, play = G.Phase == RoundPhase.Play && calm && G.Busy == null; Bell.Refresh(dt); Trick.Refresh(dt, calm); beat += dt; nudgeLeft = Mathf.Max(0, nudgeLeft - dt); if (calm) callLeft = Mathf.Max(0, callLeft - dt);
            Show(roles, G.Phase == RoundPhase.Roles); if (G.Phase == RoundPhase.Roles) { bool done = G.SlotOf(dir.Me) >= 0; Put(rolesTitle, dir.Waiting ? Lang.T("等大家坐好…") : done ? Lang.T("抽好了，等大家都抽完一起翻") : Lang.T("先抽身份：点一张牌")); Fill(rolesTime, G.Left); }
            Show(ribbon, G.Phase == RoundPhase.Reveal && G.Clock > .35f || G.Phase == RoundPhase.Over); bool party = G.Phase == RoundPhase.Over; Show(partyTime, party); if (party) { Put(reason, Lang.F("自由活动 {0} 秒　对着谁按右键就揍谁", Mathf.Max(1, Mathf.CeilToInt(RoundTiming.PartySeconds - G.Clock)))); Fill(partyLeft, G.Left); }
            Show(strip, play); if (play) Fill(time, G.Left);
            bool must = play && dir.MyTurn && !G.CanPlay(dir.Me); Show(ask, play && (must || nudgeLeft > 0)); if (ask.gameObject.activeSelf) { bool say = nudgeLeft > 0; Put(askText, say ? nudge : G.NeedsStamp(dir.Me) ? Lang.T("只剩私账　按 E 摸一张，顺便给它盖章，以后就能打") : Lang.T("没有能接的牌　点牌堆，或按 E 摸一张")); askBack.color = say ? dark : FlowStyle.Brick; }
            Show(call, play && callLeft > 0); if (call.gameObject.activeSelf) { float t = CallSeconds - callLeft; bool still = GameSettings.Current.ReduceShake; call.localScale = Vector3.one * (still ? 1 : 1 + .35f * Mathf.Pow(1 - Mathf.Clamp01(t / .16f), 2)); callFade.alpha = Mathf.Min(Mathf.Clamp01(t / .08f), Mathf.Clamp01(callLeft / CallFade)); }

            Lasts(dt); Vector2 mid = Vector2.zero, size = Vector2.zero; bool on = play && !dir.MyTurn && dir.Sheriff.View.OnScreen(G.Turn, out mid, out size) && mid.x > .03f && mid.x < .97f && mid.y + size.y < .985f; Show(mark, on);
            if (on)
            {
                var top = Above(G.Turn, out bool head); if (!head) top = new Vector2(mid.x, mid.y + size.y); bool red = LastOf(G.Turn); top.y = Mathf.Min(top.y, .838f); float wide = Mathf.Max(FlowStyle.W, canvas.rect.width), low = 1 - (Mathf.Max(VoiceBottom, TalkBottom != null ? TalkBottom() : 0) + 76) / FlowStyle.H, back = top.y < low ? 0 : Mathf.Max(0, top.x * wide + (red ? 162 : 80) - (wide - VoiceLeft)); if (red) { var b = lasts[G.Turn].Box; b.anchorMin = b.anchorMax = top; b.anchoredPosition = new Vector2(-81 - back, 16); }
                mark.anchorMin = mark.anchorMax = top; mark.anchoredPosition = new Vector2((red ? 81 : 0) - back, 17 + 3 * Mathf.Sin(beat * 5));   // 他也只剩 1 张时，两块牌子并排，不往下压到光环
            }
            bool circle = must && Pile(out mid, out size); Show(ring.rectTransform, circle); if (circle) { size *= 1 + .07f * Mathf.Sin(beat * 7); var r = ring.rectTransform; r.anchorMin = mid - size; r.anchorMax = mid + size; r.anchoredPosition = r.sizeDelta = Vector2.zero; ring.Paint(FlowStyle.None, FlowStyle.LampLight); }
        }
        /// <summary>牌堆在画面上的位置和大小。</summary>
        bool Pile(out Vector2 mid, out Vector2 size)
        {
            var cam = dir.Cam; var c = cam.WorldToViewportPoint(dir.PileAt); mid = c; var side = cam.WorldToViewportPoint(dir.PileAt + cam.transform.right * .095f); size = new Vector2(Mathf.Abs(side.x - c.x), Mathf.Abs(side.x - c.x) * cam.aspect * .72f); return c.z > .2f;
        }
        static void Fill(Shape bar, float left) { bar.rectTransform.localScale = new Vector3(left, 1, 1); bar.color = left < .3f ? FlowStyle.Brick : FlowStyle.Lamp; }
        static void Show(RectTransform r, bool on) { if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }
    }
}
