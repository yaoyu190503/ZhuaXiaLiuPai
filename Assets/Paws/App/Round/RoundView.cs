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

        readonly RoundDirector dir; readonly RectTransform canvas, stage, roles, strip, ask, call, mark, ribbon; readonly CanvasGroup callFade; readonly Text rolesTitle, rolesNote, who, want, askText, callNote, markText, word, reason; readonly Shape rolesTime, time, stripBack, askBack, ribbonBack, ring;
        readonly Shape[] dots = new Shape[RoundGame.Highest]; readonly Text[] nums = new Text[RoundGame.Highest]; string nudge; float nudgeLeft, callLeft, beat;
        /// <summary>抢铃的画面。</summary>
        public BellView Bell { get; private set; }
        /// <summary>加单、抽牌的画面。</summary>
        public TrickView Trick { get; private set; }
        public RectTransform Canvas => canvas;
        RoundGame G => dir.Game;

        public RoundView(RoundDirector d)
        {
            dir = d; var cam = d.Cam; var g = new GameObject("RoundHud", typeof(RectTransform)); g.transform.SetParent(d.transform, false); var v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceCamera; v.worldCamera = cam; v.planeDistance = Mathf.Max(cam.nearClipPlane * 1.55f, .0575f); v.sortingOrder = 15;   // 在按键面板上面，抓人的大字下面
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; canvas = (RectTransform)g.transform;
            ring = Ui.Oval(canvas, 0, 0, 100, 100, FlowStyle.None, 8, "PileRing"); ring.Rough = 2f;

            // 轮到谁的小牌，浮在他头顶
            var m = Ui.Rect(canvas, 0, 0, 156, 38, FlowStyle.Lamp, 4, 8, "Mark"); mark = m.rectTransform; mark.pivot = new Vector2(.5f, 0); markText = Ui.Label(mark, "", 6, 1, 144, 36, 22, FlowStyle.Ink, TextAnchor.MiddleCenter); Ui.Poly(mark, 63, 34, 30, 15, FlowStyle.Lamp, 4, 0, 1, 1, 1, .5f, 0);

            stage = Ui.Box(canvas, "Stage", 0, 0, FlowStyle.W, FlowStyle.H); stage.anchorMin = stage.anchorMax = new Vector2(.5f, 1); stage.pivot = new Vector2(.5f, 1); stage.anchoredPosition = Vector2.zero;

            // 抽身份
            var r = Ui.Rect(stage, 420, 14, 760, 104, dark, 4, 10, "Roles"); r.Line = FlowStyle.Lamp; roles = r.rectTransform; rolesTitle = Ui.Label(roles, "", 20, 6, 720, 48, 32, FlowStyle.LampLight, TextAnchor.MiddleCenter); rolesNote = Ui.Label(roles, "", 20, 54, 720, 32, 21, FlowStyle.Cream, TextAnchor.MiddleCenter, false); rolesTime = Bar(roles, 18, 90, 724);

            // 轮到谁、能接几
            stripBack = Ui.Rect(stage, 520, 12, 640, 66, dark, 4, 9, "Turn"); strip = stripBack.rectTransform; who = Ui.Label(strip, "", 14, 4, 196, 50, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); want = Ui.Label(strip, "", 494, 4, 134, 50, 23, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            for (int i = 0; i < dots.Length; i++) { dots[i] = Ui.Oval(strip, 216 + i * (Dot + 9), 6, Dot, Dot, FlowStyle.Lamp, 4, "Num" + (i + 1)); nums[i] = Ui.Label(dots[i].transform, (i + 1).ToString(), 0, 0, Dot, Dot - 2, 28, FlowStyle.Ink, TextAnchor.MiddleCenter); }
            time = Bar(strip, 14, 56, 612);

            // 该摸牌了，或者临时一句话
            askBack = Ui.Rect(stage, 560, 86, 560, 46, FlowStyle.Brick, 4, 8, "Ask"); ask = askBack.rectTransform; askText = Ui.Label(ask, "", 14, 2, 532, 42, 24, FlowStyle.Cream, TextAnchor.MiddleCenter);

            call = Ui.Box(stage, "Call", 440, 132, 800, 130); callFade = call.gameObject.AddComponent<CanvasGroup>(); callFade.blocksRaycasts = false; Ui.Title(call, "轮到你了", 0, 0, 800, 80, 64, FlowStyle.LampLight, TextAnchor.MiddleCenter, 7); callNote = Ui.Title(call, "", 0, 76, 800, 44, 32, FlowStyle.Cream, TextAnchor.MiddleCenter, 4);

            ribbonBack = Ui.Rect(stage, 440, 14, 720, 150, FlowStyle.Green, 6, 14, "Ribbon"); ribbonBack.Shadow = new Color(.04f, .03f, .06f, .8f); ribbon = ribbonBack.rectTransform; word = Ui.Title(ribbon, "", 0, 2, 720, 98, 72, FlowStyle.Cream, TextAnchor.MiddleCenter, 6); reason = Ui.Label(ribbon, "", 20, 98, 680, 42, 25, FlowStyle.Cream, TextAnchor.MiddleCenter);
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
            if (p == RoundPhase.Roles) Put(rolesNote, G.RoleCount + " 张牌：1 张警长，" + (G.RoleCount - 1) + " 张平民。抽到警长的先出牌。");
            if (p == RoundPhase.Reveal) { bool mine = G.Sheriff == dir.Me; ribbonBack.color = mine ? FlowStyle.Night : FlowStyle.Green; Put(word, mine ? "你是警长" : "你是平民"); Put(reason, mine ? "你先出牌，然后往左手边一位一位轮" : s.NameOf(G.Sheriff) + "抽到警长，先出牌"); }
            if (p == RoundPhase.Over) { bool mine = G.Winner == dir.Me; ribbonBack.color = mine ? FlowStyle.Green : FlowStyle.BrickDeep; Put(word, mine ? "你赢了！" : s.ShortOf(G.Winner) + "赢了"); Put(reason, (mine ? "你" : s.NameOf(G.Winner)) + "第一个把牌出完　点一下去结算"); }
        }
        public void TurnBegan(int seat)
        {
            nudgeLeft = 0; bool mine = seat == dir.Me; callLeft = mine ? CallSeconds : 0; if (mine) Put(callNote, G.CanPlay(seat) ? G.Wanted : G.NeedsStamp(seat) ? "只剩私账，摸一张给它盖章" : "没有能接的，去牌堆摸一张"); Put(who, mine ? "轮到你" : "轮到 " + dir.Sheriff.ShortOf(seat)); Put(markText, mine ? "" : "轮到 " + dir.Sheriff.ShortOf(seat)); Put(want, G.Wanted);
            who.color = mine ? FlowStyle.LampLight : FlowStyle.Cream; stripBack.Paint(dark, mine ? FlowStyle.Lamp : FlowStyle.Ink);
            for (int i = 0; i < dots.Length; i++) { bool last = G.Number == i + 1, can = G.Fits(i + 1); dots[i].Paint(last ? FlowStyle.Brick : can ? FlowStyle.Lamp : FlowStyle.Dusk, last ? FlowStyle.Cream : FlowStyle.Ink); nums[i].color = last ? FlowStyle.Cream : can ? FlowStyle.Ink : FlowStyle.Grey; }
        }

        public void Refresh(float dt)
        {
            Show(canvas, !dir.InputBlocked); if (dir.InputBlocked) return; bool calm = !dir.Paused, play = G.Phase == RoundPhase.Play && calm && G.Busy == null; Bell.Refresh(dt); Trick.Refresh(dt, calm); beat += dt; nudgeLeft = Mathf.Max(0, nudgeLeft - dt); if (calm) callLeft = Mathf.Max(0, callLeft - dt);
            Show(roles, G.Phase == RoundPhase.Roles); if (G.Phase == RoundPhase.Roles) { bool done = G.SlotOf(dir.Me) >= 0; Put(rolesTitle, dir.Waiting ? "等大家坐好…" : done ? "抽好了，等大家都抽完一起翻" : "先抽身份：点一张牌"); Fill(rolesTime, G.Left); }
            Show(ribbon, G.Phase == RoundPhase.Reveal && G.Clock > .35f || G.Phase == RoundPhase.Over);
            Show(strip, play); if (play) Fill(time, G.Left);
            bool must = play && dir.MyTurn && !G.CanPlay(dir.Me); Show(ask, play && (must || nudgeLeft > 0)); if (ask.gameObject.activeSelf) { bool say = nudgeLeft > 0; Put(askText, say ? nudge : G.NeedsStamp(dir.Me) ? "只剩私账　按 E 摸一张，顺便给它盖章，以后就能打" : "没有能接的牌　点牌堆，或按 E 摸一张"); askBack.color = say ? dark : FlowStyle.Brick; }
            Show(call, play && callLeft > 0); if (call.gameObject.activeSelf) { float t = CallSeconds - callLeft; bool still = GameSettings.Current.ReduceShake; call.localScale = Vector3.one * (still ? 1 : 1 + .35f * Mathf.Pow(1 - Mathf.Clamp01(t / .16f), 2)); callFade.alpha = Mathf.Min(Mathf.Clamp01(t / .08f), Mathf.Clamp01(callLeft / CallFade)); }

            Vector2 mid = Vector2.zero, size = Vector2.zero; bool on = play && !dir.MyTurn && dir.Sheriff.View.OnScreen(G.Turn, out mid, out size) && mid.x > .03f && mid.x < .97f && mid.y + size.y < .985f; Show(mark, on);
            if (on) { mark.anchorMin = mark.anchorMax = new Vector2(mid.x, Mathf.Min(mid.y + size.y, .838f)); mark.anchoredPosition = new Vector2(0, 17 + 3 * Mathf.Sin(beat * 5)); }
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
