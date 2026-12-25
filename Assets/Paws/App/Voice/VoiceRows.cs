using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 右上角“谁在说话”：谁出声就弹出他的头像、名字和一条跟着音量走的语音条，停一会儿就收起来。
    /// 自己说话时，自己那一行顶替麦克风小牌的位置；别人按开口的先后往下排。
    /// </summary>
    public sealed class VoiceRows
    {
        // ---- 可调 ----
        /// <summary>不出声以后多久收起来，收起来要多久；弹出来要多久；音量多久记一格。秒。</summary>
        const float Linger = 1.0f, Fade = .25f, Pop = .14f, Beat = .06f;
        /// <summary>一行多宽多高，隔多远；自己那行、别人第一行离顶上多远；离右边多远。1600×900 的设计像素。</summary>
        const float Wide = 250, Tall = 46, Pitch = 52, MineTop = 60, OthersTop = 114, Right = 20;
        const int Bars = 13; const float BarWide = 5, BarStep = 7.4f, BarLow = 4, BarHigh = 28;

        sealed class Row { public int Seat; public RectTransform Box; public CanvasGroup Group; public Shape Back; public RectTransform[] Bar; public readonly float[] Past = new float[Bars]; public float Quiet = 99, Age, Peak, Tick, Top; }
        readonly Dictionary<int, Row> rows = new Dictionary<int, Row>(); readonly List<Row> shown = new List<Row>(); readonly int me;

        /// <summary>自己那一行正亮着，麦克风小牌先让开。</summary>
        public bool Mine => rows.TryGetValue(me, out var r) && shown.Contains(r);
        /// <summary>正亮着的座位，从上到下。</summary>
        public IEnumerable<int> Seats => shown.OrderBy(r => r.Top).Select(r => r.Seat);
        /// <summary>最下面一行的底边离顶上多远，设计像素。没有就是 0。</summary>
        public float Bottom => shown.Count == 0 ? 0 : shown.Max(r => r.Top) + Tall;

        public VoiceRows(Transform canvas, IEnumerable<SeatPlayer> players, int local, Func<int, string> nameOf)
        {
            me = local; foreach (var p in players)
            {
                bool own = p.Seat == me; var r = new Row { Seat = p.Seat, Bar = new RectTransform[Bars] }; var box = Ui.Box(canvas, "Talk" + p.Seat, 0, 0, Wide, Tall); box.anchorMin = box.anchorMax = box.pivot = Vector2.one; r.Box = box; r.Group = box.gameObject.AddComponent<CanvasGroup>(); r.Group.blocksRaycasts = false;
                r.Back = Ui.Rect(box, 24, 3, Wide - 24, Tall - 6, new Color(.08f, .07f, .11f, .96f), 3, 8, "Bubble"); r.Back.Line = own ? FlowStyle.Lamp : FlowStyle.Cream;
                var face = Ui.Rect(box, 0, 0, Tall, Tall, own ? FlowStyle.Green : FlowStyle.Night, 3, 7, "Face"); face.Line = own ? FlowStyle.Lamp : FlowStyle.Cream; var hole = Ui.Box(face.transform, "Hole", 3, 3, Tall - 6, Tall - 6); hole.gameObject.AddComponent<RectMask2D>(); AnimalPortrait.Draw(hole, AnimalCatalog.Find(p.AnimalId), 1, 1, Tall - 8, false, p.Look);
                float left = Wide - 10 - Bars * BarStep; Ui.Label(box, nameOf(p.Seat), Tall + 7, 5, left - Tall - 13, Tall - 11, 20, own ? FlowStyle.LampLight : FlowStyle.Cream);
                for (int i = 0; i < Bars; i++) { var b = Ui.Rect(box, left + i * BarStep, (Tall - BarHigh) / 2, BarWide, BarHigh, own ? FlowStyle.LampLight : FlowStyle.Cream, 0, 0, "Bar"); b.Rough = 0; r.Bar[i] = b.rectTransform; }
                rows[p.Seat] = r; box.gameObject.SetActive(false);
            }
        }

        /// <summary>每帧说一次：这个座位在不在出声，有多响（0–1）。</summary>
        public void Say(int seat, bool talking, float loud, float dt)
        {
            if (!rows.TryGetValue(seat, out var r)) return; bool on = shown.Contains(r); r.Quiet = talking ? 0 : r.Quiet + dt; if (!on && !talking) return;
            if (!on) { r.Age = r.Peak = r.Tick = 0; Array.Clear(r.Past, 0, Bars); r.Top = Place(r); shown.Add(r); r.Box.gameObject.SetActive(true); }
            r.Age += dt; r.Peak = Mathf.Max(r.Peak, talking ? loud : 0); r.Tick += dt; if (r.Tick >= Beat) { r.Tick %= Beat; Array.Copy(r.Past, 1, r.Past, 0, Bars - 1); r.Past[Bars - 1] = r.Peak; r.Peak = 0; }
            if (r.Quiet > Linger + Fade) { shown.Remove(r); r.Box.gameObject.SetActive(false); }
        }
        /// <summary>该在第几行。自己永远在最上面。</summary>
        float Place(Row r) { if (r.Seat == me) return MineTop; int n = 0; foreach (var o in shown) { if (o == r) break; if (o.Seat != me) n++; } return OthersTop + n * Pitch; }

        public void Refresh(float dt)
        {
            bool still = GameSettings.Current.ReduceShake; foreach (var r in shown)
            {
                r.Top = Mathf.MoveTowards(r.Top, Place(r), dt * 420); r.Box.anchoredPosition = new Vector2(-Right, -r.Top); r.Group.alpha = Mathf.Clamp01(r.Age / Pop) * (1 - Mathf.Clamp01((r.Quiet - Linger) / Fade)); r.Box.localScale = Vector3.one * (still ? 1 : 1 + .10f * (1 - Mathf.Clamp01(r.Age / Pop)));
                for (int i = 0; i < Bars; i++) r.Bar[i].localScale = new Vector3(1, Mathf.Lerp(BarLow / BarHigh, 1, r.Past[i]), 1);
            }
        }
    }
}
