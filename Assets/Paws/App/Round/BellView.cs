using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>抢铃的画面：准备、“拍！”、谁最慢。只负责显示，规则在 BellRace。</summary>
    public sealed class BellView
    {
        // ---- 可调 ----
        /// <summary>名次一行多高；“拍！”弹出来多久、刚弹出时放大几倍。</summary>
        const float Row = 40, PopSeconds = .09f, PopScale = 1.5f;
        /// <summary>桌铃在桌上哪里，从桌心算。和环境组摆的位置一致。</summary>
        static readonly Vector3 BellAt = new Vector3(0, SeatMetrics.TableTop + .035f, .185f);

        sealed class Line { public RectTransform Box; public Shape Face; public Text Rank, Name, Time; }
        readonly RoundDirector dir; readonly RectTransform canvas, ready, slap, board; readonly Shape readyBack, wave; readonly Text title, note, word, tip, head; readonly List<Line> lines = new List<Line>(); readonly Shape[] edges = new Shape[4]; float scold; bool hit;
        BellRace B => dir.Game.Bell; SheriffDirector S => dir.Sheriff;

        public BellView(RoundDirector d, RectTransform root, RectTransform stage)
        {
            dir = d; canvas = root; wave = Ui.Oval(root, 0, 0, 100, 100, FlowStyle.None, 9, "BellWave"); wave.Rough = 1.5f;
            for (int i = 0; i < 4; i++) { var e = Ui.Rect(root, 0, 0, 10, 10, FlowStyle.Lamp, 0, 0, "Edge" + i); e.Rough = 0; var r = e.rectTransform; bool flat = i < 2; r.anchorMin = i == 1 ? new Vector2(0, 1) : i == 3 ? new Vector2(1, 0) : Vector2.zero; r.anchorMax = i == 0 ? new Vector2(1, 0) : i == 2 ? new Vector2(0, 1) : Vector2.one; r.pivot = i == 1 || i == 3 ? Vector2.one : Vector2.zero; r.anchoredPosition = Vector2.zero; r.sizeDelta = flat ? new Vector2(0, 16) : new Vector2(16, 0); edges[i] = e; }

            readyBack = Ui.Rect(stage, 508, 12, 584, 108, FlowStyle.BrickDeep, 5, 12, "BellReady"); readyBack.Shadow = new Color(.04f, .03f, .06f, .8f); ready = readyBack.rectTransform; title = Ui.Title(ready, "", 0, 2, 584, 62, 40, FlowStyle.LampLight, TextAnchor.MiddleCenter, 5); note = Ui.Label(ready, "", 14, 62, 556, 38, 23, FlowStyle.Cream, TextAnchor.MiddleCenter);

            slap = Ui.Box(stage, "BellSlap", 500, 16, 600, 236); var s = Ui.Rect(slap, 60, 0, 480, 168, FlowStyle.Lamp, 7, 22, "Burst"); s.Shadow = new Color(.04f, .03f, .06f, .8f); s.ShadowOffset = new Vector2(8, -10); word = Ui.Title(slap, "拍！", 60, -8, 480, 168, 128, FlowStyle.Cream, TextAnchor.MiddleCenter, 10); var key = Ui.Rect(slap, 170, 176, 260, 56, FlowStyle.Cream, 5, 10, "Key"); tip = Ui.Label(key.transform, "", 8, 2, 244, 50, 30, FlowStyle.Ink, TextAnchor.MiddleCenter);

            int n = B.Seats.Count; var b = Ui.Rect(stage, 508, 10, 584, 78 + n * Row, new Color(.08f, .07f, .11f, .94f), 5, 12, "BellBoard"); b.Line = FlowStyle.Lamp; board = b.rectTransform; head = Ui.Label(board, "", 16, 8, 552, 52, 34, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            for (int i = 0; i < n; i++) { var f = Ui.Rect(board, 24, 64 + i * Row, 536, Row - 4, FlowStyle.Dusk, 0, 5, "Line" + i); lines.Add(new Line { Face = f, Box = f.rectTransform, Rank = Ui.Label(f.transform, "", 10, 0, 44, Row - 4, 23, FlowStyle.LampLight, TextAnchor.MiddleCenter), Name = Ui.Label(f.transform, "", 62, 0, 240, Row - 4, 23, FlowStyle.Cream), Time = Ui.Label(f.transform, "", 300, 0, 222, Row - 4, 23, FlowStyle.Cream, TextAnchor.MiddleRight) }); }
            Changed(BellPhase.None); Refresh(0);
        }

        static string Seconds(int ms) => (ms / 1000f).ToString("0.00") + " 秒";
        /// <summary>按早了，或者还不能按，提醒一下。</summary>
        public void Scold() => scold = .9f;

        public void Changed(BellPhase p)
        {
            Show(ready, p == BellPhase.Ready); Show(slap, p == BellPhase.Slap); Show(board, p == BellPhase.Result); scold = 0; hit = false;
            if (p == BellPhase.Ready) Put(title, B.From == dir.Me ? "你打出了响铃牌！" : S.ShortOf(B.From) + "打出了响铃牌！");
            if (p != BellPhase.Result) return;
            int slow = B.Loser; bool mine = slow == dir.Me; Put(head, slow < 0 ? "谁都没拍，这次不罚" : (mine ? "你" : S.ShortOf(slow)) + (B.TimeOf(slow) < 0 ? "没拍，" : "最慢，") + (B.Fined ? "多摸 1 张" : "牌堆空了，不用摸")); head.color = mine ? new Color(1, .55f, .45f) : FlowStyle.LampLight;
            var order = B.Ranking(); if (slow >= 0) { order.Remove(slow); order.Add(slow); }
            for (int i = 0; i < lines.Count; i++)
            {
                int seat = order[i], ms = B.TimeOf(seat); var l = lines[i]; bool last = seat == slow, me = seat == dir.Me; l.Face.color = last ? FlowStyle.Brick : me ? FlowStyle.Green : FlowStyle.Dusk;
                Put(l.Rank, (i + 1).ToString()); Put(l.Name, me ? "你" : S.ShortOf(seat)); Put(l.Time, (ms < 0 ? "没拍" : Seconds(ms)) + (last && B.Fined ? "　+1 张" : ""));
            }
        }

        public void Refresh(float dt)
        {
            var p = B.Phase; scold = Mathf.Max(0, scold - dt); bool ring = p == BellPhase.Slap, calm = GameSettings.Current.ReduceShake; int ms = B.TimeOf(dir.Me);
            if (p == BellPhase.Ready) { bool early = scold > 0; Put(note, early ? "按早了！等铃响了再按" : "爪子准备好，铃一响就按 空格，最慢的多摸 1 张"); readyBack.color = early ? FlowStyle.Brick : FlowStyle.BrickDeep; }
            if (ring)
            {
                if (!hit && ms >= 0) { hit = true; word.color = FlowStyle.Cream; }
                Put(word, ms >= 0 ? Seconds(ms) : "拍！"); word.fontSize = ms >= 0 ? 84 : 128; Put(tip, ms >= 0 ? "等其他人…" : B.TooEarly ? "按早了，稍等…" : "按 空格");
                slap.localScale = Vector3.one * (calm ? 1 : Mathf.Lerp(PopScale, 1, 1 - Mathf.Pow(1 - Mathf.Clamp01(B.Clock / PopSeconds), 3)));
            }
            float glow = ring && ms < 0 ? calm ? .8f : .55f + .45f * Mathf.Cos(B.Clock * 22) : 0; foreach (var e in edges) { Show(e.rectTransform, ring && ms < 0); var c = FlowStyle.LampLight; c.a = glow; e.color = c; }
            float t = B.Clock / .55f; bool wide = ring && t < 1 && Bell(out var mid, out float size); Show(wave.rectTransform, wide);
            if (wide) { Bell(out mid, out size); var s = new Vector2(size, size * dir.Cam.aspect * .62f) * (1 + 2.6f * t); var r = wave.rectTransform; r.anchorMin = mid - s; r.anchorMax = mid + s; r.anchoredPosition = r.sizeDelta = Vector2.zero; var c = FlowStyle.LampLight; c.a = 1 - t; wave.Paint(FlowStyle.None, c); }
        }
        /// <summary>桌铃在画面上的位置和大小。</summary>
        bool Bell(out Vector2 mid, out float size) { var cam = dir.Cam; var at = dir.TableRoot.TransformPoint(BellAt); var c = cam.WorldToViewportPoint(at); mid = c; size = Mathf.Abs(cam.WorldToViewportPoint(at + cam.transform.right * .045f).x - c.x); return c.z > .2f; }
        static void Show(RectTransform r, bool on) { if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }
        static void Put(Text t, string s) { if (t.text != s) t.text = s; }
    }
}
