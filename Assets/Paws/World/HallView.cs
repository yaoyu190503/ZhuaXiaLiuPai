using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>大堂：打烊后的老酒店。搭建分在 HotelHall（屋子本身）和 HallCorners（四扇门、牌厅、商店、柜台）两处。</summary>
    public sealed class HallView : IHallView
    {
        public Transform Root { get; private set; }
        public WalkMap Map { get; } = new WalkMap();
        internal readonly List<HallSpot> Places = new List<HallSpot>(); public IReadOnlyList<HallSpot> Spots => Places; internal readonly List<HallSeat> Chairs = new List<HallSeat>(); public IReadOnlyList<HallSeat> Seats => Chairs;
        readonly List<(Text Text, Func<string> Say)> signs = new List<(Text, Func<string>)>(); internal MirrorView Mirror; internal Transform Blackjack; public Transform Table21 => Blackjack;

        public static IHallView Create(Transform parent)
        {
            var v = new HallView { Root = Prim.Node("Hall", parent) }; HallCorners.Stools(v); HotelHall.Build(v); HallCorners.Build(v); foreach (var s in v.Chairs) v.WayOut(s); v.Root.gameObject.AddComponent<HallLights>(); return v;
        }
        internal Text Sign(Transform on, Vector3 at, float w, float h, Color c, Func<string> say, bool bold = true) { var t = Label.Put("Sign", on, at, Vector3.forward, Vector3.up, w, h, c, say(), bold); signs.Add((t, say)); return t; }
        /// <summary>印在桌面上的字，坐在 +Z 那边的人看是正的。</summary>
        internal Text Lay(Transform on, Vector3 at, float w, float h, Color c, Func<string> say) { var t = Label.Put("Print", on, at, Vector3.up, Vector3.back, w, h, c, say(), true); signs.Add((t, say)); return t; }
        public void Rewrite() { foreach (var s in signs) Label.Write(s.Text, s.Say()); }
        internal HallSpot Spot(HallDo what, string id, Transform on, Vector3 a, Vector3 b, float reach = 1.35f) { var s = new HallSpot { Do = what, Id = id, A = Flat(on.TransformPoint(a)), B = Flat(on.TransformPoint(b)), Reach = reach }; Places.Add(s); return s; }
        static Vector3 Flat(Vector3 p) { p.y = 0; return p; }
        /// <summary>挡路的一块：在 on 的坐标里，中心 (x, z)，宽 w 深 d。</summary>
        internal void Solid(Transform on, float x, float z, float w, float d) { var p = on.TransformPoint(new Vector3(x, 0, z)); Map.Box(p.x, p.z, w, d, on.eulerAngles.y); }
        /// <summary>添一个能坐的位子：在 on 的坐标里，坐在 at，脸朝 yaw。</summary>
        internal HallSeat Seat(Transform on, Vector3 at, float yaw, float high) { var s = new HallSeat { No = Chairs.Count + 1, At = Flat(on.TransformPoint(at)), Yaw = Mathf.Repeat(on.eulerAngles.y + yaw, 360), High = high }; Chairs.Add(s); return s; }
        /// <summary>站起来以后站在哪：离座位最近、转得开身的地方，先看背后和两边，再看前面。</summary>
        void WayOut(HallSeat s)
        {
            float best = 1e9f; s.Out = s.At; bool open = s.Game == "" && s.RestZ <= 0; for (float far = .30f; far < 1.5f; far += .05f) for (int a = 0; a < 360; a += 15)
            {
                var d = Quaternion.Euler(0, s.Yaw + a, 0) * Vector3.forward; var p = s.At + d * far; if (Map.Room(p) < WalkMetrics.Radius + .03f) continue; float front = Mathf.Cos(a * Mathf.Deg2Rad), k = far + (open ? 1 - front : 1 + front) * .22f; if (k < best && Leads(p)) { best = k; s.Out = p; }
            }
        }
        /// <summary>从这里至少朝一个方向能直直走出去一米二：别站到家具围住的角落里。</summary>
        bool Leads(Vector3 p) { for (int a = 0; a < 360; a += 15) { var d = Quaternion.Euler(0, a, 0) * Vector3.forward * .1f; int n = 1; while (n <= 12 && Map.Room(p + d * n) >= WalkMetrics.Radius) n++; if (n > 12) return true; } return false; }
        /// <summary>一排六个，挨着门口站成两行，都朝屋里。</summary>
        public Pose Spawn(int i) { i = Mathf.Abs(i) % 6; return new Pose(new Vector3((i % 3 - 1) * .95f, 0, -4.35f + i / 3 * .85f), Quaternion.identity); }
        /// <summary>截图用：镜子现在就画一张。</summary>
        public void ReflectNow(Camera eyes) => Mirror.Now(eyes);
        public void Reflect(Camera eyes) { if (Mirror != null) Mirror.Look(eyes); }
    }

    /// <summary>大堂里没有灯照到的地方有多亮。</summary>
    public static class HallTone { public static readonly Color Sky = new Color(.40f, .36f, .37f), Middle = new Color(.34f, .29f, .27f), Ground = new Color(.21f, .16f, .15f); }

    /// <summary>画质“低”时关掉只起装饰作用的小灯。</summary>
    sealed class HallLights : MonoBehaviour
    {
        void OnEnable() { GameSettings.Changed += Apply; Apply(); }
        void OnDisable() => GameSettings.Changed -= Apply;
        void Apply() { int q = GameSettings.Current.Quality; foreach (var l in GetComponentsInChildren<Light>(true)) if (l.name == "Small") l.enabled = q > 0; else if (l.name == "Sun") l.shadows = q == 0 ? LightShadows.Hard : LightShadows.Soft; }
    }
}
