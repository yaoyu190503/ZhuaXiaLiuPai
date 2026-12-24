using System;
using System.Collections.Generic;
using UnityEngine;
using Paws.Core;

namespace Paws.Characters
{
    // 头部坐标：原点在头骨骼（SeatMetrics.HeadCenter），+Z 朝前，+Y 朝上，单位米。成对的零件只写右边（X 为正）。

    /// <summary>头壳：颅骨、两颊、下颌。</summary>
    public sealed class SkullPart
    {
        public Vector3 Size, At, Cheek, CheekAt, Jaw, JawAt;
        /// <summary>两颊翘出来的毛簇长度，0 是没有。</summary>
        public float Tuft; public Vector3 TuftFrom = new Vector3(.112f, -.028f, .002f), TuftDir = new Vector3(1, -.50f, -.42f);
    }
    /// <summary>口鼻：一根从脸伸出来的锥柱，加左右两片胡须垫和下巴。</summary>
    public sealed class MuzzlePart
    {
        public Vector3 Root, Tip, Scale = Vector3.one; public float RootR, TipR;
        public Vector3 Puff, PuffAt, Chin, ChinAt;
        public Vector3 Nose; public float NoseY, NoseSink = .5f;
        /// <summary>嘴线，从正中到嘴角的大概位置，会自动贴到脸上。</summary>
        public Vector3[] Mouth; public float Smirk;
        /// <summary>嘴的高度和下巴的前后位置，用来放锚点。</summary>
        public float MouthY, ChinZ;
        public int Whiskers; public float WhiskerLength, WhiskerThick = .0022f, WhiskerDroop; public Vector3 WhiskerAt;
    }
    /// <summary>耳朵：一片有厚度的瓢。</summary>
    public sealed class EarPart
    {
        public Vector3 At, Euler; public float Height, Width, Depth = .010f, Cup = .30f;
        /// <summary>0 是圆耳，1 是尖耳。</summary>
        public float Point; 
        /// <summary>耳尖向前（正）或向后弯的角度，做折耳。</summary>
        public float Fold;
        /// <summary>耳尖深色部分占的比例。</summary>
        public float DarkTip; public bool InnerFluff;
    }
    /// <summary>眼睛：眼球、虹膜、瞳孔、上下眼皮。</summary>
    public sealed class EyePart
    {
        public Vector2 At; public float R = .030f, Sink = .42f, Yaw = 9, Wide = 1, Tall = 1;
        /// <summary>上眼皮边缘的角度：90 全睁，0 盖住一半。Low 是下眼皮。</summary>
        public float Open = 50, Low = 52;
        /// <summary>眼皮倾斜，正数是外高内低（狡猾），负数是外低内高（无辜）。</summary>
        public float Slant; public float Iris = 38, Pupil = 20; public string IrisHex = "#6B4326"; public Vector2 Look;
    }
    /// <summary>眉毛：从内到外的一笔。</summary>
    public sealed class BrowPart { public Vector2 In, Out; public float Arch = .006f, Thick = .0065f, LiftRight, LiftLeft; }

    public sealed class HeadPlan
    {
        public SkullPart Skull; public MuzzlePart Muzzle; public EarPart Ear; public EyePart Eye; public BrowPart Brow;
        /// <summary>面纹：函数大于 0 的地方换色，按先后顺序盖上去。</summary>
        public readonly List<KeyValuePair<Ink, Func<Vector3, float>>> Marks = new List<KeyValuePair<Ink, Func<Vector3, float>>>();
        /// <summary>角、门牙、刺冠之类只有一两只动物有的东西。</summary>
        public readonly List<Action<Shape, Sdf>> Extras = new List<Action<Shape, Sdf>>();
        public HeadPlan Mark(Ink ink, Func<Vector3, float> f) { Marks.Add(new KeyValuePair<Ink, Func<Vector3, float>>(ink, f)); return this; }
        public HeadPlan Extra(Action<Shape, Sdf> f) { Extras.Add(f); return this; }
    }

    /// <summary>零件库和每只动物的拼法。加一只新动物：在库里选头形、耳朵、口鼻，再到 Dress 里写面纹和眉眼。</summary>
    public static class HeadParts
    {
        static readonly Dictionary<string, Func<SkullPart>> skulls = new Dictionary<string, Func<SkullPart>>
        {
            ["round"] = () => new SkullPart { Size = new Vector3(.156f, .120f, .132f), At = new Vector3(0, .022f, -.012f), Cheek = new Vector3(.086f, .068f, .082f), CheekAt = new Vector3(.076f, -.046f, .012f), Jaw = new Vector3(.085f, .050f, .080f), JawAt = new Vector3(0, -.075f, .030f) },
            ["wide"] = () => new SkullPart { Size = new Vector3(.160f, .098f, .130f), At = new Vector3(0, .024f, -.012f), Cheek = new Vector3(.092f, .066f, .084f), CheekAt = new Vector3(.082f, -.046f, .012f), Jaw = new Vector3(.090f, .048f, .080f), JawAt = new Vector3(0, -.080f, .030f) },
            ["wedge"] = () => new SkullPart { Size = new Vector3(.134f, .112f, .124f), At = new Vector3(0, .034f, -.016f), Cheek = new Vector3(.080f, .056f, .078f), CheekAt = new Vector3(.080f, -.034f, .012f), Tuft = .080f },
        };
        static readonly Dictionary<string, Func<MuzzlePart>> muzzles = new Dictionary<string, Func<MuzzlePart>>
        {
            ["short"] = () => new MuzzlePart
            {
                Root = new Vector3(0, -.030f, .085f), Tip = new Vector3(0, -.032f, .122f), RootR = .056f, TipR = .040f, Puff = new Vector3(.043f, .034f, .036f), PuffAt = new Vector3(.032f, -.046f, .134f),
                Chin = new Vector3(.036f, .024f, .032f), ChinAt = new Vector3(0, -.084f, .112f), Nose = new Vector3(.031f, .021f, .017f), NoseY = -.012f, MouthY = -.066f, ChinZ = .115f,
                Mouth = new[] { new Vector3(0, -.054f, .170f), new Vector3(.012f, -.070f, .165f), new Vector3(.036f, -.079f, .150f), new Vector3(.062f, -.072f, .128f), new Vector3(.080f, -.054f, .108f) },
                Whiskers = 3, WhiskerAt = new Vector3(.052f, -.042f, .150f), WhiskerLength = .062f, WhiskerThick = .0030f, WhiskerDroop = .016f,
            },
            ["long"] = () => new MuzzlePart
            {
                Root = new Vector3(0, -.034f, .080f), Tip = new Vector3(0, -.044f, .188f), RootR = .063f, TipR = .0345f, Scale = new Vector3(1, .88f, 1), Nose = new Vector3(.0245f, .0180f, .0165f), NoseY = -.029f, MouthY = -.060f, ChinZ = .140f,
                Mouth = new[] { new Vector3(0, -.058f, .222f), new Vector3(.015f, -.066f, .212f), new Vector3(.032f, -.068f, .182f), new Vector3(.047f, -.062f, .148f), new Vector3(.066f, -.044f, .115f) }, Smirk = .010f,
                Whiskers = 0,
            },
        };
        static readonly Dictionary<string, Func<EarPart>> ears = new Dictionary<string, Func<EarPart>>
        {
            ["round"] = () => new EarPart { At = new Vector3(.143f, .052f, -.030f), Euler = new Vector3(0, 12, -60), Height = .046f, Width = .034f, Depth = .011f, Cup = .34f },
            ["pointed"] = () => new EarPart { At = new Vector3(.082f, .112f, -.022f), Euler = new Vector3(-4, 14, -15), Height = .148f, Width = .055f, Depth = .012f, Cup = .36f, Point = 1, DarkTip = .30f, InnerFluff = true },
        };
        /// <summary>库里还没有的零件先用哪个顶上；这里也没写的用圆头、圆耳、短口鼻。</summary>
        static readonly Dictionary<string, string> standIn = new Dictionary<string, string> { ["slim"] = "wedge", ["cat"] = "pointed", ["tufted"] = "pointed" };
        static T Pick<T>(Dictionary<string, Func<T>> lib, string key, string fallback) => (lib.TryGetValue(key, out var f) || standIn.TryGetValue(key, out var k) && lib.TryGetValue(k, out f) ? f : lib[fallback])();

        public static HeadPlan For(AnimalRecord a)
        {
            var p = new HeadPlan
            {
                Skull = Pick(skulls, a.Head, "round"), Muzzle = Pick(muzzles, a.Muzzle, "short"), Ear = Pick(ears, a.Ears, "round"),
                Eye = new EyePart { At = new Vector2(.064f, .030f) }, Brow = new BrowPart { In = new Vector2(.040f, .076f), Out = new Vector2(.092f, .080f) }
            };
            Dress(a.Id, p); if (p.Marks.Count == 0) p.Mark(Ink.Light, LowFace); return p;
        }

        // ---------- 面纹用的小函数 ----------
        public static float Egg(Vector3 p, Vector3 c, Vector3 r) { var q = p - c; return (1 - new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).magnitude) * Mathf.Min(r.x, r.y, r.z); }
        public static float EggPair(Vector3 p, Vector3 c, Vector3 r) { p.x = Mathf.Abs(p.x); return Egg(p, c, r); }
        static float LowFace(Vector3 p) => Mathf.Max(Egg(p, new Vector3(0, -.075f, .115f), new Vector3(.092f, .060f, .110f)), Egg(p, new Vector3(0, -.125f, .040f), new Vector3(.100f, .060f, .130f)));

        /// <summary>每只动物自己的眉眼和面纹。</summary>
        static void Dress(string id, HeadPlan p)
        {
            switch (id)
            {
                case "otter": // 老好人：圆眼，眉毛内侧抬高，一脸“真不是我”
                    p.Eye = new EyePart { At = new Vector2(.066f, .034f), R = .031f, Open = 47, Low = 56, Slant = -9, Iris = 46, Pupil = 29, IrisHex = "#8A5228", Yaw = 10 };
                    p.Brow = new BrowPart { In = new Vector2(.040f, .088f), Out = new Vector2(.090f, .074f), Arch = .008f, Thick = .0080f, LiftLeft = .004f };
                    p.Mark(Ink.Light, q => // 从鼻子两侧到耳根以下全是浅色，连着喉咙
                    {
                        float x = Mathf.Abs(q.x), line = -.026f - Mathf.Max(0, x - .050f) * .34f - Mathf.InverseLerp(.07f, .0f, q.z) * .022f; return Mathf.Max(q.z < -.05f ? -.05f : line - q.y, EggPair(q, new Vector3(.034f, -.040f, .150f), new Vector3(.046f, .036f, .060f)));
                    }); break;
                case "fox": // 老油条：半眯眼，外眼角上挑，右眉挑起来，嘴角一边高
                    p.Eye = new EyePart { At = new Vector2(.063f, .028f), R = .032f, Wide = 1.10f, Open = 21, Low = 40, Slant = 15, Iris = 37, Pupil = 18, IrisHex = "#F0A92E", Yaw = 11, Look = new Vector2(4, -3) };
                    p.Brow = new BrowPart { In = new Vector2(.032f, .062f), Out = new Vector2(.098f, .092f), Arch = .008f, Thick = .0066f, LiftRight = .016f };
                    p.Mark(Ink.Light, q => // 白脸颊：鼻梁留一条橙色，往两边升到眼睛下面
                    {
                        float x = Mathf.Abs(q.x), k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.190f, .085f, q.z)), line = Mathf.Lerp(-.040f, -.020f, k) + Mathf.Max(0, x - .045f) * .30f - Mathf.Max(0, x - .115f) * 1.1f;
                        return q.z < -.055f ? -.05f : line - q.y;
                    });
                    break;
            }
        }
    }
}
