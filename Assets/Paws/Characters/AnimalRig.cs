using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.Characters
{
    public sealed class AnimalFactory : ICharacterFactory
    {
        public ICharacterRig Create(string animalId, Transform seatRoot, int seatIndex, AnimalLook look = null) => new AnimalRig(AnimalCatalog.Find(animalId), AnimalLook.Clean(look), seatRoot);
        public Task Warm(string animalId, AnimalLook look = null) => AnimalRig.Warm(AnimalCatalog.Find(animalId), AnimalLook.Clean(look));
    }

    /// <summary>把资料里的几种主色变成各部位的材质。</summary>
    public sealed class Palette
    {
        readonly Material[] mats = new Material[System.Enum.GetValues(typeof(Ink)).Length];
        public Material this[Ink i] => mats[(int)i];
        /// <summary>同一个颜色的毛。</summary>
        public Material Fur(Ink i) => PawsMat.Fur(mats[(int)i].GetColor("_BaseColor"));
        public Palette(AnimalRecord a, HeadPlan plan)
        {
            Color fur = PawsMat.Hex(a.Fur), light = PawsMat.Hex(a.FurLight), accent = PawsMat.Hex(a.Accent), paw = PawsMat.Hex(a.Paw), cloth = PawsMat.Hex(a.Cloth), scarf = PawsMat.Hex(a.Scarf);
            Color dark = PawsMat.Hex("#231B22"), cream = PawsMat.Hex("#F3E6CC"), rose = PawsMat.Hex("#D98F88");
            void Set(Ink i, Color c, float s = .06f) => mats[(int)i] = PawsMat.Lit(c, s); Color Mix(Color x, Color y, float t) => Color.Lerp(x, y, t);
            Set(Ink.Fur, fur); Set(Ink.Light, light); Set(Ink.Accent, accent); Set(Ink.Paw, paw); Set(Ink.Claw, PawsMat.Hex("#EFE2C6"), .35f);
            float dim = paw.grayscale; Set(Ink.Pad, dim < .35f ? Mix(PawsMat.Hex("#C08E90"), paw, .10f) : Mix(rose, paw, .25f), .22f); // 深色手配灰粉肉垫，浅色手配粉色肉垫
            Set(Ink.Shirt, Mix(PawsMat.Hex("#E8DAC0"), cloth, .16f)); Set(Ink.Apron, cloth, .08f); Set(Ink.Pocket, Mix(cloth, Color.white, .13f), .08f); Set(Ink.Trim, Mix(scarf, cream, .15f), .08f);
            Set(Ink.Scarf, scarf); Set(Ink.ScarfDark, Mix(scarf, cream, .72f)); Set(Ink.Trousers, Mix(PawsMat.Hex("#3A3540"), cloth, .15f));
            Set(Ink.EyeWhite, PawsMat.Hex("#FBF5E6"), .55f); Set(Ink.Iris, PawsMat.Hex(plan.Eye.IrisHex), .6f); Set(Ink.Pupil, PawsMat.Hex("#17111A"), .75f); mats[(int)Ink.Glint] = PawsMat.Glow(new Color(1, .98f, .92f), .55f);
            Set(Ink.Lid, plan.DarkLids ? Mix(accent, light, .12f) : Mix(fur, accent, .22f)); Set(Ink.Brow, plan.BrowHex != null ? PawsMat.Hex(plan.BrowHex) : fur.grayscale - accent.grayscale > .12f ? Mix(accent, dark, .25f) : light); Set(Ink.Nose, PawsMat.Hex(plan.NoseHex), plan.NoseHex == "#231B22" ? .55f : .3f); Set(Ink.Mouth, dark, .1f);
            Set(Ink.Hat, scarf, .10f); Set(Ink.HatBand, scarf.grayscale > .55f ? Mix(scarf, dark, .62f) : Mix(scarf, cream, .70f), .10f); Set(Ink.HatPale, PawsMat.Hex("#F7F1E4"), .08f); Set(Ink.Straw, PawsMat.Hex("#E4BF72"), .10f); Set(Ink.Gold, PawsMat.Hex("#EDB43A"), .62f); Set(Ink.Pearl, PawsMat.Hex("#F6EFE8"), .80f); Set(Ink.Frame, PawsMat.Hex("#2A2026"), .55f); Set(Ink.Lens, PawsMat.Hex("#14121A"), .90f);
            Set(Ink.EarInner, Mix(rose, fur, .30f)); Set(Ink.EarTip, accent); Set(Ink.Horn, PawsMat.Hex("#CDB58A"), .25f); Set(Ink.Tooth, PawsMat.Hex("#FFF6DD"), .4f);
        }
    }

    /// <summary>坐在桌边的一只动物。关节、朝向和锚点与 StubRig 一致，动作组可以直接换用。</summary>
    public sealed class AnimalRig : ICharacterRig
    {
        readonly ArmRig[] arms = new ArmRig[2]; readonly Dictionary<RigAnchor, Transform> anchors = new Dictionary<RigAnchor, Transform>(); readonly List<GameObject> hiddenForSelf = new List<GameObject>(); readonly Palette ink; readonly CoatPlan coat;
        public string AnimalId { get; } public Transform Root { get; } public Transform Head { get; }
        public ArmRig Arm(HandSide side) => arms[(int)side];
        public Transform Anchor(RigAnchor a) => anchors[a];
        public void SetFirstPerson(bool on) { foreach (var g in hiddenForSelf) g.SetActive(!on); }

        readonly AnimalLook look; readonly bool plain;
        // 网格的名字。衣服、手臂和各种戴的东西所有动物共用；头和头上的毛跟着五官大小走
        static string HeadKey(AnimalRecord a, AnimalLook l) => "head_" + a.Id + "_" + l.ShapeKey;
        static string FurKey(AnimalRecord a, AnimalLook l, int q) => "fur_head_" + a.Id + "_" + l.ShapeKey + "_q" + q;
        /// <summary>毛一样长的动物，手臂和手上的毛共用一份。</summary>
        static string Wool(CoatPlan c) => c.Kind + "_" + Mathf.RoundToInt(c.Under * 1e4f) + "_" + Mathf.RoundToInt(c.Lie * 100) + "_" + Mathf.RoundToInt(c.Long > 0 ? c.Arm * 1e4f : 0) + "_" + c.Layers;

        /// <summary>在后台把这一位要用的头和毛先算好，之后 Create 就快了。返回的任务完成时说明都算好了。</summary>
        public static Task Warm(AnimalRecord a, AnimalLook look)
        {
            int q = GameSettings.Current.Quality; var shell = MeshBank.Warm(HeadKey(a, look), () => HeadModel.For(a, look).Build()); var fur = MeshBank.Warm(FurKey(a, look, q), () => HeadModel.For(a, look).BuildCoat(q), shell);
            var coat = AnimalCoats.For(a.Id).At(q); var arm = MeshBank.Warm("fur_fore_" + Wool(coat), () => BodyShapes.BuildForeCoat(coat)); return Task.WhenAll(shell, fur, arm);
        }

        public AnimalRig(AnimalRecord a, AnimalLook looks, Transform seat)
        {
            AnimalId = a.Id; look = looks; plain = look.PlainShape; int q = GameSettings.Current.Quality; var head = HeadModel.For(a, look); ink = new Palette(look.Dress(a), head.Plan); coat = head.Plan.Coat.At(q); Root = Prim.Node("Rig_" + a.Id, seat);
            Part("Torso", Root, "body_torso_" + look.Outfit, () => BodyShapes.BuildTorso(look.Outfit));
            Head = Prim.Node("Head", Root, SeatMetrics.HeadCenter);
            var shell = Part("Shell", Head, HeadKey(a, look), head.Build, plain); Hair(shell, FurKey(a, look, q), () => head.BuildCoat(q), plain); hiddenForSelf.Add(shell);
            // 戴的东西。全挂在头或脖子上，本人视角里和头壳一起藏起来，不会挡自己的视线
            var neck = Part(look.Neck == "" ? "Scarf" : "Neck", Root, "body_neck_" + look.Neck, () => Wardrobe.Neck(look.Neck)); if (look.Neck != "") Hair(neck, "fur_neck_" + Wool(coat), () => BodyShapes.BuildNeckCoat(coat)); hiddenForSelf.Add(neck);
            if (look.Hat != "") { var m = Wardrobe.HatPlace(look.Hat, head); var hat = Part("Hat", Head, "hat_" + look.Hat, () => Wardrobe.Hat(look.Hat)); hat.transform.localPosition = m.GetColumn(3); hat.transform.localRotation = m.rotation; hat.transform.localScale = m.lossyScale; hiddenForSelf.Add(hat); }
            if (look.Earring != "") for (int side = -1; side <= 1; side += 2) { var ring = Part("Earring", Head, "earring_" + look.Earring, () => Wardrobe.Earring(look.Earring)); ring.transform.localPosition = Wardrobe.EarringPlace(head, side); hiddenForSelf.Add(ring); }
            if (look.Glasses != "") hiddenForSelf.Add(Part("Glasses", Head, "glasses_" + look.Glasses + "_" + a.Id + "_" + look.ShapeKey, () => Wardrobe.Glasses(look.Glasses, head), false));

            void Put(RigAnchor k, Transform parent, Vector3 local) => anchors[k] = Prim.Node(k.ToString(), parent, local);
            Put(RigAnchor.Eye, Head, SeatMetrics.Eye - SeatMetrics.HeadCenter); // 所有动物眼高相同，不影响公平
            Put(RigAnchor.Mouth, Head, head.Mouth); Put(RigAnchor.Chin, Head, head.Chin); Put(RigAnchor.NapeRight, Head, head.NapeRight); Put(RigAnchor.NapeLeft, Head, head.NapeLeft);
            Put(RigAnchor.ChestPocket, Root, SeatMetrics.ChestPocket); Put(RigAnchor.Fan, Root, SeatMetrics.Fan);
            arms[0] = BuildArm(HandSide.Left); arms[1] = BuildArm(HandSide.Right);
        }

        /// <summary>keep=false 的是给这一位单独做的，用完会放掉。</summary>
        GameObject Part(string name, Transform parent, string key, System.Func<Shape> make, bool keep = true)
        {
            var t = Prim.Node(name, parent); t.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshBank.Get(key, make, out var inks, t.gameObject, keep);
            var m = new Material[inks.Length]; for (int i = 0; i < m.Length; i++) m[i] = ink[inks[i]]; t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = m; return t.gameObject;
        }

        /// <summary>给一块身体长毛。挂在那块身体下面，跟着一起动、一起藏；不投影子，影子由身体投。</summary>
        void Hair(GameObject on, string key, System.Func<Coat> make, bool keep = true)
        {
            var mesh = MeshBank.Get(key, make, out var inks, on, keep); if (mesh == null) return; var t = Prim.Node("Fur", on.transform); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>();
            var m = new Material[inks.Length]; for (int i = 0; i < m.Length; i++) m[i] = ink.Fur(inks[i]); r.sharedMaterials = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        ArmRig BuildArm(HandSide side)
        {
            var r = new ArmRig(); float s = side == HandSide.Right ? 1 : -1; string tag = side.ToString(), wool = Wool(coat);
            r.Shoulder = Prim.Node("Shoulder_" + side, Root, SeatMetrics.For(SeatMetrics.Shoulder, side), Quaternion.Euler(60, 0, 0)); Part("Upper", r.Shoulder, "arm_upper_" + look.Outfit, () => BodyShapes.BuildUpper(look.Outfit));
            r.Elbow = Prim.Node("Elbow", r.Shoulder, Vector3.forward * r.UpperLength, Quaternion.Euler(-70, 0, 0)); Hair(Part("Fore", r.Elbow, "arm_fore_" + look.Outfit, () => BodyShapes.BuildFore(look.Outfit)), "fur_fore_" + wool, () => BodyShapes.BuildForeCoat(coat));
            r.Wrist = Prim.Node("Wrist", r.Elbow, Vector3.forward * r.ForeLength); r.Palm = Prim.Node("Palm", r.Wrist, new Vector3(0, 0, .045f)); Hair(Part("PalmMesh", r.Palm, "hand_palm_" + tag, () => BodyShapes.BuildPalm(s)), "fur_palm_" + tag + wool, () => BodyShapes.BuildPalmCoat(s, coat));
            // Fingers[0..3] 按手掌局部 X 从小到大排（和占位身体一样），Fingers[4] 是拇指。每根骨头的初始旋转都是零，张开的角度放在外面的 Base 上。
            r.Fingers = new Transform[5];
            for (int i = 0; i < 4; i++)
            {
                float k = i - 1.5f; bool outer = Mathf.Abs(k) > 1; var b = Prim.Node("FingerBase" + i, r.Palm, new Vector3(k * BodyShapes.FingerGap, BodyShapes.KnuckleLift, BodyShapes.FingerRootZ - (outer ? .005f : 0)), Quaternion.Euler(0, k * 7f, 0));
                r.Fingers[i] = Prim.Node("Finger" + i, b); Finger(r.Fingers[i], outer ? "outer" : "inner", BodyShapes.FingerLength * (outer ? .90f : 1), BodyShapes.FingerRadius);
            }
            // 拇指的转轴在掌心里（像真手的大鱼际），握拢时从掌下绕过来和四指对捏；也因此它的 X 不会排到食指、中指前面
            var dir = new Vector3(-s * .80f, -.14f, .60f); var thumb = Prim.Node("ThumbBase", r.Palm, new Vector3(-s * .010f, -.006f, -.022f), Quaternion.LookRotation(dir, new Vector3(-s * .55f, .80f, -.2f)));
            r.Fingers[4] = Prim.Node("Thumb", thumb); Finger(r.Fingers[4], "thumb", BodyShapes.ThumbLength, BodyShapes.FingerRadius * 1.08f);
            void Finger(Transform bone, string which, float length, float radius) => Hair(Part("Mesh", bone, "hand_finger_" + which, () => BodyShapes.BuildFinger(length, radius)), "fur_finger_" + which + wool, () => BodyShapes.BuildFingerCoat(length, radius, coat));
            r.CardGrip = Prim.Node("CardGrip", r.Palm, new Vector3(0, -.03f, .07f), Quaternion.Euler(90, 0, 0));
            r.CigaretteGrip = Prim.Node("CigaretteGrip", r.Palm, new Vector3(.012f * s, .005f, .085f), Quaternion.Euler(0, 90 * -s, 0)); return r;
        }
    }
}
