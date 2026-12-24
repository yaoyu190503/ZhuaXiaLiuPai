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
        public float Tuft; public Vector3 TuftFrom = new Vector3(.104f, -.030f, .010f), TuftDir = new Vector3(1, -.55f, -.50f);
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
        /// <summary>两边嘴角一起抬高（正，笑）或压低（负，不高兴）。Philtrum 是鼻子到嘴的那条竖线。</summary>
        public float Smile; public bool Philtrum = true;
        /// <summary>说话时最多张开多高、多宽（从正中到一边），下唇多厚，单位米。</summary>
        public float Gape = .030f, GapeWide = .044f, GapeLip = .0062f;
        public int Whiskers; public float WhiskerLength, WhiskerThick = .0022f, WhiskerDroop; public Vector3 WhiskerAt;
    }
    /// <summary>耳朵：一片有厚度的瓢。</summary>
    public sealed class EarPart
    {
        public Vector3 At, Euler; public float Height, Width, Depth = .010f, Cup = .30f;
        /// <summary>0 是圆耳，1 是尖耳。</summary>
        public float Point;
        /// <summary>折耳：Fold 是向前弯的角度，FoldSide 是向外侧弯的角度，从耳长的 FoldFrom 处开始，到 FoldTo 处弯完。</summary>
        public float Fold, FoldSide, FoldFrom = .35f, FoldTo = .75f;
        /// <summary>耳尖换色的部分占的比例。Tassel 是耳尖那簇长毛的长度。</summary>
        public float DarkTip, Tassel; public bool InnerFluff; public int Rows = 8;
        /// <summary>晃起来的样子：Spring 是一秒晃几下（长耳朵慢），Damp 是停得多快，Most 是最多歪多少度。见 EarLife。</summary>
        public float Spring = 5.2f, Damp = .22f, Most = 24;
        public Ink Back = Ink.Fur, Inner = Ink.EarInner, Tip = Ink.EarTip;
    }
    /// <summary>眼睛：眼球、虹膜、瞳孔、上下眼皮。</summary>
    public sealed class EyePart
    {
        public Vector2 At; public float R = .030f, Sink = .42f, Yaw = 9, Wide = 1, Tall = 1;
        /// <summary>上眼皮边缘的角度：90 全睁，0 盖住一半。Low 是下眼皮。</summary>
        public float Open = 50, Low = 52;
        /// <summary>眼皮倾斜，正数是外高内低（狡猾），负数是外低内高（无辜）。</summary>
        public float Slant; public float Iris = 38, Pupil = 20; public string IrisHex = "#6B4326"; public Vector2 Look;
        /// <summary>瞳孔的横向比例：1 圆，小于 1 是猫的竖瞳，大于 1 是羊和蛙的横瞳。DropLeft 是左眼皮多垂下来的角度。</summary>
        public float PupilWide = 1, DropLeft;
        /// <summary>眨眼和转眼珠有多慢：1 平常，树懒那种慢性子大一些。</summary>
        public float Slow = 1;
    }
    /// <summary>眉毛：从内到外的一笔。</summary>
    public sealed class BrowPart
    {
        public Vector2 In, Out; public float Arch = .006f, Thick = .0065f, LiftRight, LiftLeft;
        /// <summary>Curl 是眉尾卷起来的半径；Broken 让右眉断成两截。</summary>
        public float Curl; public bool Broken;
    }

    public sealed class HeadPlan
    {
        public SkullPart Skull; public MuzzlePart Muzzle; public EyePart Eye; public BrowPart Brow;
        /// <summary>耳朵，null 是没有外耳。EarLeft 不为 null 时左耳单独做，用来一高一低。</summary>
        public EarPart Ear, EarLeft;
        public string NoseHex = "#231B22";
        /// <summary>自定义角色调的鼻子大小。圆盘鼻、小鼻孔这种自己画的鼻子要自己乘上它。</summary>
        public float NoseScale = 1;
        /// <summary>头顶还有一层东西（羊毛、头发、刺）时帽子要垫高多少；HatOver 给出那层东西的形状。</summary>
        public float HatLift; public Func<Sdf> HatOver;
        /// <summary>毛怎么长，见 AnimalCoats。</summary>
        public CoatPlan Coat;
        /// <summary>眉毛颜色，不填就按毛色自动挑深的或浅的。</summary>
        public string BrowHex;
        /// <summary>眼皮用面纹的深色，给眼睛周围是黑的动物。</summary>
        public bool DarkLids;
        /// <summary>往头壳里再加几块泥，比如蛙的眼包、水豚的方嘴。锚点会跟着算。</summary>
        public Action<Sdf> Lumps;
        /// <summary>面纹：函数大于 0 的地方换色，按先后顺序盖上去。</summary>
        public readonly List<KeyValuePair<Ink, Func<Vector3, float>>> Marks = new List<KeyValuePair<Ink, Func<Vector3, float>>>();
        /// <summary>角、门牙、刺冠之类只有一两只动物有的东西。</summary>
        public readonly List<Action<Shape, Sdf>> Extras = new List<Action<Shape, Sdf>>();
        public HeadPlan Mark(Ink ink, Func<Vector3, float> f) { Marks.Add(new KeyValuePair<Ink, Func<Vector3, float>>(ink, f)); return this; }
        public HeadPlan Extra(Action<Shape, Sdf> f) { Extras.Add(f); return this; }
    }

    /// <summary>零件库。AnimalCatalog 里填的头形、耳朵、口鼻就是这里的名字；每只动物自己的眉眼、面纹和特征写在 AnimalFaces。</summary>
    public static class HeadParts
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Dictionary<string, Func<SkullPart>> skulls = new Dictionary<string, Func<SkullPart>>
        {
            ["round"] = () => new SkullPart { Size = V(.150f, .120f, .130f), At = V(0, .022f, -.012f), Cheek = V(.084f, .066f, .082f), CheekAt = V(.074f, -.046f, .012f), Jaw = V(.082f, .048f, .080f), JawAt = V(0, -.075f, .030f) },
            ["wide"] = () => new SkullPart { Size = V(.160f, .098f, .130f), At = V(0, .024f, -.012f), Cheek = V(.092f, .066f, .084f), CheekAt = V(.082f, -.046f, .012f), Jaw = V(.090f, .048f, .080f), JawAt = V(0, -.080f, .030f) },
            ["wedge"] = () => new SkullPart { Size = V(.134f, .112f, .124f), At = V(0, .034f, -.016f), Cheek = V(.080f, .056f, .078f), CheekAt = V(.080f, -.034f, .012f), Tuft = .092f },
            ["broad"] = () => new SkullPart { Size = V(.162f, .130f, .134f), At = V(0, .028f, -.014f), Cheek = V(.096f, .072f, .086f), CheekAt = V(.080f, -.044f, .014f), Jaw = V(.092f, .050f, .082f), JawAt = V(0, -.078f, .030f) },
            ["block"] = () => new SkullPart { Size = V(.114f, .098f, .118f), At = V(0, .026f, -.030f), Cheek = V(.066f, .064f, .076f), CheekAt = V(.056f, -.050f, -.004f) },
            ["slim"] = () => new SkullPart { Size = V(.110f, .112f, .114f), At = V(0, .030f, -.014f), Cheek = V(.062f, .058f, .070f), CheekAt = V(.052f, -.036f, .014f), Jaw = V(.066f, .046f, .074f), JawAt = V(0, -.072f, .024f) },
            ["flat"] = () => new SkullPart { Size = V(.158f, .064f, .122f), At = V(0, -.014f, -.006f), Cheek = V(.088f, .050f, .084f), CheekAt = V(.086f, -.044f, .012f), Jaw = V(.110f, .042f, .096f), JawAt = V(0, -.070f, .028f) },
        };
        static readonly Dictionary<string, Func<MuzzlePart>> muzzles = new Dictionary<string, Func<MuzzlePart>>
        {
            ["short"] = () => new MuzzlePart
            {
                Root = V(0, -.030f, .085f), Tip = V(0, -.032f, .122f), RootR = .056f, TipR = .040f, Puff = V(.043f, .034f, .036f), PuffAt = V(.032f, -.046f, .134f), Chin = V(.036f, .024f, .032f), ChinAt = V(0, -.084f, .112f),
                Nose = V(.031f, .021f, .017f), NoseY = -.012f, MouthY = -.066f, ChinZ = .115f, Mouth = new[] { V(0, -.054f, .170f), V(.012f, -.070f, .165f), V(.036f, -.079f, .150f), V(.062f, -.072f, .128f), V(.080f, -.054f, .108f) },
                Whiskers = 3, WhiskerAt = V(.052f, -.042f, .150f), WhiskerLength = .062f, WhiskerThick = .0030f, WhiskerDroop = .016f,
            },
            ["long"] = () => new MuzzlePart
            {
                Root = V(0, -.034f, .080f), Tip = V(0, -.044f, .188f), RootR = .063f, TipR = .0345f, Scale = V(1, .88f, 1), Nose = V(.0245f, .0180f, .0165f), NoseY = -.029f, MouthY = -.060f, ChinZ = .140f,
                Mouth = new[] { V(0, -.058f, .222f), V(.015f, -.066f, .212f), V(.032f, -.068f, .182f), V(.047f, -.062f, .148f), V(.066f, -.044f, .115f) },
            },
            ["medium"] = () => new MuzzlePart
            {
                Root = V(0, -.034f, .078f), Tip = V(0, -.046f, .156f), RootR = .058f, TipR = .035f, Scale = V(1, .90f, 1), Nose = V(.0225f, .0165f, .0150f), NoseY = -.031f, MouthY = -.064f, ChinZ = .122f,
                Mouth = new[] { V(0, -.061f, .190f), V(.014f, -.069f, .181f), V(.031f, -.071f, .158f), V(.046f, -.064f, .134f), V(.061f, -.048f, .110f) },
            },
            ["button"] = () => new MuzzlePart
            {
                Root = V(0, -.032f, .088f), Tip = V(0, -.036f, .110f), RootR = .046f, TipR = .034f, Puff = V(.032f, .026f, .028f), PuffAt = V(.024f, -.047f, .124f), Chin = V(.028f, .020f, .026f), ChinAt = V(0, -.080f, .104f),
                Nose = V(.0165f, .0120f, .0110f), NoseY = -.023f, MouthY = -.058f, ChinZ = .105f, Mouth = new[] { V(0, -.049f, .150f), V(.010f, -.062f, .148f), V(.027f, -.069f, .138f), V(.045f, -.064f, .122f), V(.058f, -.053f, .110f) },
                Whiskers = 3, WhiskerAt = V(.040f, -.044f, .142f), WhiskerLength = .086f, WhiskerThick = .0022f, WhiskerDroop = .010f,
            },
            ["snout"] = () => new MuzzlePart // 圆盘鼻子在 AnimalFaces 里装
            {
                Root = V(0, -.030f, .080f), Tip = V(0, -.032f, .150f), RootR = .064f, TipR = .046f, Scale = V(1, .84f, 1), Chin = V(.040f, .026f, .036f), ChinAt = V(0, -.092f, .100f), MouthY = -.076f, ChinZ = .105f, Philtrum = false,
                Mouth = new[] { V(0, -.077f, .142f), V(.022f, -.082f, .138f), V(.044f, -.080f, .126f), V(.066f, -.068f, .112f), V(.082f, -.050f, .100f) },
            },
            ["block"] = () => new MuzzlePart // 方嘴在 AnimalFaces 里加
            {
                Nose = V(.036f, .015f, .010f), NoseY = .004f, NoseSink = .6f, MouthY = -.056f, ChinZ = .125f, Philtrum = true,
                Mouth = new[] { V(0, -.054f, .180f), V(.014f, -.062f, .180f), V(.032f, -.063f, .175f), V(.048f, -.059f, .165f), V(.062f, -.052f, .150f) },
            },
            ["wide"] = () => new MuzzlePart
            {
                Root = V(0, -.036f, .070f), Tip = V(0, -.040f, .084f), RootR = .060f, TipR = .056f, MouthY = -.046f, ChinZ = .085f, Philtrum = false, Gape = .036f, GapeWide = .088f, GapeLip = .0075f,
                Mouth = new[] { V(0, -.046f, .150f), V(.045f, -.049f, .130f), V(.090f, -.043f, .100f), V(.128f, -.028f, .060f), V(.152f, -.010f, .020f) },
            },
        };
        static readonly Dictionary<string, Func<EarPart>> ears = new Dictionary<string, Func<EarPart>>
        {
            ["round"] = () => new EarPart { At = V(.143f, .052f, -.030f), Euler = V(0, 12, -60), Height = .046f, Width = .034f, Depth = .011f, Cup = .34f, Spring = 7.5f, Damp = .30f, Most = 16 },
            ["small"] = () => new EarPart { At = V(.104f, .112f, -.022f), Euler = V(0, 14, -34), Height = .050f, Width = .040f, Depth = .013f, Cup = .34f, Spring = 7f, Damp = .28f, Most = 17 },
            ["pointed"] = () => new EarPart { At = V(.082f, .112f, -.022f), Euler = V(-4, 14, -15), Height = .148f, Width = .055f, Depth = .012f, Cup = .36f, Point = 1, DarkTip = .30f, InnerFluff = true },
            ["cat"] = () => new EarPart { At = V(.092f, .104f, -.018f), Euler = V(-4, 16, -20), Height = .100f, Width = .056f, Depth = .013f, Cup = .36f, Point = .95f, Spring = 5.6f, Most = 22 },
            ["tufted"] = () => new EarPart { At = V(.088f, .108f, -.020f), Euler = V(-4, 14, -18), Height = .112f, Width = .050f, Depth = .012f, Cup = .36f, Point = 1, DarkTip = .26f, InnerFluff = true, Tassel = .056f },
            ["folded"] = () => new EarPart { At = V(.092f, .110f, -.004f), Euler = V(4, 12, -22), Height = .120f, Width = .058f, Depth = .012f, Cup = .22f, Point = 1, Fold = 120, FoldFrom = .30f, FoldTo = .60f, Rows = 12, Spring = 4.0f, Damp = .18f, Most = 26 },
            ["lop"] = () => new EarPart { At = V(.054f, .122f, -.024f), Euler = V(-4, 8, -10), Height = .190f, Width = .040f, Depth = .012f, Cup = .30f, Point = .25f, FoldSide = 125, FoldFrom = .42f, FoldTo = .62f, Rows = 16, Spring = 2.9f, Damp = .16f, Most = 32 },
            ["side"] = () => new EarPart { At = V(.092f, .052f, -.024f), Euler = V(0, 22, -98), Height = .100f, Width = .032f, Depth = .010f, Cup = .36f, Point = .55f, Spring = 3.8f, Damp = .19f, Most = 26 },
        };

        public static HeadPlan For(AnimalRecord a, AnimalLook look)
        {
            var p = new HeadPlan
            {
                Skull = skulls[a.Head](), Muzzle = muzzles[a.Muzzle](), Ear = a.Ears == "none" ? null : ears[a.Ears](),
                Eye = new EyePart { At = new Vector2(.064f, .030f) }, Brow = new BrowPart { In = new Vector2(.040f, .076f), Out = new Vector2(.092f, .080f) }
            };
            AnimalFaces.Dress(a.Id, p); p.Coat = AnimalCoats.For(a.Id); Resize(p, look); return p;
        }

        /// <summary>眼睛、鼻子、耳朵按玩家调的倍数放大缩小。位置不动，眉毛跟着眼睛让开一点。</summary>
        static void Resize(HeadPlan p, AnimalLook look)
        {
            float e = look.Eyes, n = look.Nose, r = look.Ears; if (p.Brow != null) { float up = p.Eye.R * (e - 1) * .9f; p.Brow.In.y += up; p.Brow.Out.y += up; }
            p.Eye.R *= e; p.Muzzle.Nose *= n; p.NoseScale = n; foreach (var ear in new[] { p.Ear, p.EarLeft }) if (ear != null) { ear.Height *= r; ear.Width *= r; ear.Tassel *= r; }
        }
    }
}
