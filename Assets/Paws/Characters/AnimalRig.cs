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
        public Task Warm(string animalId, AnimalLook look = null) { Backstage.Open(); return AnimalRig.Warm(AnimalCatalog.Find(animalId), AnimalLook.Clean(look)); }
        public void Ahead(IEnumerable<(string Id, AnimalLook Look)> who) => Backstage.Line(who);
    }

    /// <summary>
    /// 后台：没人催的时候把动物一只一只备好，点到哪只都马上能换。一次只备两只，电脑不会吵；算好的每帧装几毫秒，画面不卡。
    /// </summary>
    sealed class Backstage : MonoBehaviour
    {
        const int AtOnce = 2; const float SettleMs = 3;
        static Backstage one; static int quality = -1; readonly Queue<(AnimalRecord Who, AnimalLook Look)> line = new Queue<(AnimalRecord, AnimalLook)>(); readonly List<(Task<HeadModel> Head, Task All, AnimalRecord Who, AnimalLook Look)> busy = new List<(Task<HeadModel>, Task, AnimalRecord, AnimalLook)>();
        internal static void Open() { if (one != null || !Application.isPlaying) return; var g = new GameObject("Backstage") { hideFlags = HideFlags.HideAndDontSave }; DontDestroyOnLoad(g); one = g.AddComponent<Backstage>(); }
        /// <summary>换一张名单，按先后备。已经在备的接着备完，已经有的不会再做。</summary>
        internal static void Line(IEnumerable<(string Id, AnimalLook Look)> who)
        {
            Open(); if (one == null) return; int q = GameSettings.Current.Quality; if (quality >= 0 && quality != q) MeshBank.Drop("_q" + quality); quality = q; one.line.Clear(); if (who != null) foreach (var w in who) one.line.Enqueue((AnimalCatalog.Find(w.Id), AnimalLook.Clean(w.Look)));
        }
        void Update()
        {
            MeshBank.Settle(SettleMs);
            for (int i = busy.Count - 1; i >= 0; i--) { var b = busy[i]; if (b.All != null ? b.All.IsCompleted : b.Head.IsFaulted) busy.RemoveAt(i); else if (b.All == null && b.Head.IsCompleted) busy[i] = (b.Head, AnimalRig.Warm(b.Who, b.Look), b.Who, b.Look); }
            while (busy.Count < AtOnce && line.Count > 0) { var (who, look) = line.Dequeue(); busy.Add((Task.Run(() => HeadModel.For(who, look)), null, who, look)); }
        }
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
            Set(Ink.Fur, fur); Set(Ink.Light, light); Set(Ink.Accent, accent); Set(Ink.Paw, paw); var body = AnimalBodies.For(a.Id); Set(Ink.Toe, body.Toe == Ink.Light ? light : body.Toe == Ink.Accent ? accent : paw); Set(Ink.Claw, PawsMat.Hex(body.ClawHex), .35f);
            float dim = paw.grayscale; Set(Ink.Pad, dim < .35f ? Mix(PawsMat.Hex("#C08E90"), paw, .10f) : Mix(rose, paw, .25f), .22f); // 深色手配灰粉肉垫，浅色手配粉色肉垫
            Set(Ink.Shirt, Mix(PawsMat.Hex("#E8DAC0"), cloth, .16f)); Set(Ink.Apron, cloth, .08f); Set(Ink.Pocket, Mix(cloth, Color.white, .13f), .08f); Set(Ink.Trim, Mix(scarf, cream, .15f), .08f);
            Set(Ink.Scarf, scarf); Set(Ink.ScarfDark, Mix(scarf, cream, .72f)); Set(Ink.Trousers, Mix(PawsMat.Hex("#3A3540"), cloth, .15f));
            Set(Ink.Lapel, cloth.grayscale < .26f ? Mix(cloth, Color.white, .15f) : Mix(cloth, dark, .32f), .34f); Set(Ink.Hide, cloth, .46f);
            Set(Ink.EyeWhite, PawsMat.Hex("#FBF5E6"), .55f); Set(Ink.Iris, PawsMat.Hex(plan.Eye.IrisHex), .6f); Set(Ink.Pupil, PawsMat.Hex("#17111A"), .75f); mats[(int)Ink.Glint] = PawsMat.Glow(new Color(1, .98f, .92f), .55f);
            Set(Ink.Lid, plan.DarkLids ? Mix(accent, light, .12f) : Mix(fur, accent, .11f)); Set(Ink.Brow, plan.BrowHex != null ? PawsMat.Hex(plan.BrowHex) : fur.grayscale - accent.grayscale > .12f ? Mix(accent, dark, .25f) : light); Set(Ink.Nose, PawsMat.Hex(plan.NoseHex), plan.NoseHex == "#231B22" ? .55f : .3f); Set(Ink.Mouth, dark, .1f); Set(Ink.Tongue, PawsMat.Hex("#D9707A"), .3f);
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
        /// <summary>会挡住自己视线的那些：头、帽子、领子。</summary>
        internal IReadOnlyList<GameObject> Covers => hiddenForSelf; internal BodyPlan Body => body; internal CoatPlan Hairs => coat; internal string Wear => wear; internal int Quality => q; internal string WoolKey => Wool(coat);
        public void SetFirstPerson(bool on) { foreach (var g in hiddenForSelf) g.SetActive(!on); }

        readonly AnimalLook look; readonly bool plain; readonly BodyPlan body; readonly string wear; readonly Sleeve sleeve; readonly int q;
        // 网格的名字。各种戴的东西所有动物共用；身体和手臂有自己的花纹，每只动物每种衣服一份；头和头上的毛跟着五官大小走
        static string HeadKey(AnimalRecord a, AnimalLook l) => "head_" + a.Id + "_" + l.ShapeKey;
        static string FurKey(AnimalRecord a, AnimalLook l, int q) => "fur_head_" + a.Id + "_" + l.ShapeKey + "_q" + q;
        static string EarKey(AnimalRecord a, AnimalLook l, int side) => "ear_" + a.Id + "_" + l.ShapeKey + (side > 0 ? "_R" : "_L");
        static string SnoutKey(AnimalRecord a, AnimalLook l) => "snout_" + a.Id + "_" + l.ShapeKey;
        static string TorsoKey(AnimalRecord a, string wear, bool standing) => "body_torso_" + a.Id + "_" + wear + (standing ? "_up" : "");
        static string MouthKey(AnimalRecord a, AnimalLook l) => "mouth_" + a.Id + "_" + l.ShapeKey;
        /// <summary>毛一样长的动物，手上的毛共用一份。</summary>
        static string Wool(CoatPlan c) => c.Kind == CoatKind.None ? "none" : c.Kind + "_" + Mathf.RoundToInt(c.Under * 1e4f) + "_" + Mathf.RoundToInt(c.Lie * 100) + "_" + Mathf.RoundToInt(c.Long > 0 ? c.Arm * 1e4f : 0) + "_" + c.Layers;

        /// <summary>在后台把这一位要用的头和毛先算好，之后 Create 就快了。返回的任务完成时说明都算好了。</summary>
        public static Task Warm(AnimalRecord a, AnimalLook look, bool standing = false)
        {
            int q = GameSettings.Current.Quality; var plan = HeadModel.For(a, look); bool own = look.PlainShape; string wear = look.OutfitFor(a); bool usual = wear == a.Outfit; Task W(string key, System.Func<object> make, bool keep = true, Task after = null) => MeshBank.Warm(key, make, keep, after);   // keep 要和下面真正拿来用时说的一样
            var shell = W(HeadKey(a, look), () => plan.Build(), own); var fur = W(FurKey(a, look, q), () => plan.BuildCoat(q), own, shell); var coat = AnimalCoats.For(a.Id).At(q); var body = AnimalBodies.For(a.Id); var sleeve = Tailor.SleeveOf(wear);
            var ears = plan.Plan.Ear == null ? Task.CompletedTask : Task.WhenAll(W(EarKey(a, look, -1), () => plan.BuildEar(-1), own), W(EarKey(a, look, 1), () => plan.BuildEar(1), own), W("fur_" + EarKey(a, look, -1) + "_q" + q, () => plan.BuildEarCoat(-1, q), own), W("fur_" + EarKey(a, look, 1) + "_q" + q, () => plan.BuildEarCoat(1, q), own));
            var snout = W(SnoutKey(a, look), () => plan.BuildSnout(), own, shell); var snoutFur = W("fur_" + SnoutKey(a, look) + "_q" + q, () => plan.BuildSnoutCoat(q), own, fur);
            return Task.WhenAll(shell, fur, snout, snoutFur, ears, W(MouthKey(a, look), () => plan.BuildMouth(), own), W(TorsoKey(a, wear, standing), () => BodyShapes.BuildTorso(body, wear, standing), usual), W("fur_torso_" + a.Id + "_" + wear + "_q" + q, () => BodyShapes.BuildTorsoCoat(coat, body, wear), usual), W("fur_upper_" + a.Id + sleeve + "_q" + q, () => BodyShapes.BuildUpperCoat(coat, body, sleeve)), W("fur_fore_" + a.Id + sleeve + "_q" + q, () => BodyShapes.BuildForeCoat(coat, body, sleeve)),
                look.NeckFor(a) == "scarf" ? Task.CompletedTask : W("fur_neck_" + a.Id + "_" + wear + "_q" + q, () => BodyShapes.BuildNeckCoat(coat, body, wear), false));
        }

        /// <summary>standing：站着的，不带腿；腿和尾巴由 Walker 接上去。</summary>
        public AnimalRig(AnimalRecord a, AnimalLook looks, Transform seat, bool standing = false)
        {
            AnimalId = a.Id; look = looks; plain = look.PlainShape; q = GameSettings.Current.Quality; body = AnimalBodies.For(a.Id); wear = look.OutfitFor(a); sleeve = Tailor.SleeveOf(wear); bool usual = wear == a.Outfit; var head = HeadModel.For(a, look); ink = new Palette(look.Dress(a), head.Plan); coat = head.Plan.Coat.At(q); Root = Prim.Node("Rig_" + a.Id, seat);
            Hair(Part("Torso", Root, TorsoKey(a, wear, standing), () => BodyShapes.BuildTorso(body, wear, standing), usual), "fur_torso_" + a.Id + "_" + wear + "_q" + q, () => BodyShapes.BuildTorsoCoat(coat, body, wear), usual);
            Head = Prim.Node("Head", Root, SeatMetrics.HeadCenter);
            var shell = Part("Shell", Head, HeadKey(a, look), head.Build, plain); Hair(shell, FurKey(a, look, q), () => head.BuildCoat(q), plain); hiddenForSelf.Add(shell); Eyes(head, shell.transform); var bruise = shell.gameObject.AddComponent<BruiseLife>(); bruise.At[0] = head.CheekAt(-1); bruise.At[1] = head.CheekAt(1); var nose = Snout(a, head, shell.transform); Mouth(a, head, shell.transform, nose); var ears = Ears(a, head, shell.transform);
            // 戴的东西。全挂在头或脖子上，本人视角里和头壳一起藏起来，不会挡自己的视线
            string at = look.NeckFor(a); var line = Tailor.LineOf(wear); var neck = Part(at == "scarf" ? "Scarf" : "Neck", Root, "body_neck_" + at + "_" + line, () => Wardrobe.Neck(at, line)); if (at != "scarf") Hair(neck, "fur_neck_" + a.Id + "_" + wear + "_q" + q, () => BodyShapes.BuildNeckCoat(coat, body, wear), false); hiddenForSelf.Add(neck);
            if (look.Hat != "") { var m = Wardrobe.HatPlace(look.Hat, head); var hat = Part("Hat", Head, "hat_" + look.Hat, () => Wardrobe.Hat(look.Hat)); hat.transform.localPosition = m.GetColumn(3); hat.transform.localRotation = m.rotation; hat.transform.localScale = m.lossyScale; hiddenForSelf.Add(hat); }
            if (look.Earring != "") for (int side = -1; side <= 1; side += 2) { var ring = Part("Earring", Head, "earring_" + look.Earring, () => Wardrobe.Earring(look.Earring)); ring.transform.localPosition = Wardrobe.EarringPlace(head, side); if (ears != null) ring.transform.SetParent(ears.Ears[side < 0 ? 0 : 1].Base, true); hiddenForSelf.Add(ring); } // 挂在耳朵上，跟着耳朵动
            if (look.Glasses != "") hiddenForSelf.Add(Part("Glasses", Head, "glasses_" + look.Glasses + "_" + a.Id + "_" + look.ShapeKey, () => Wardrobe.Glasses(look.Glasses, head), false));

            void Put(RigAnchor k, Transform parent, Vector3 local) => anchors[k] = Prim.Node(k.ToString(), parent, local);
            Put(RigAnchor.Eye, Head, SeatMetrics.Eye - SeatMetrics.HeadCenter); // 所有动物眼高相同，不影响公平
            Put(RigAnchor.Mouth, Head, head.Mouth); Put(RigAnchor.Chin, Head, head.Chin); Put(RigAnchor.NapeRight, Head, head.NapeRight); Put(RigAnchor.NapeLeft, Head, head.NapeLeft);
            Put(RigAnchor.ChestPocket, Root, SeatMetrics.ChestPocket); Put(RigAnchor.Fan, Root, SeatMetrics.Fan); Signs(shell);
            arms[0] = BuildArm(HandSide.Left); arms[1] = BuildArm(HandSide.Right); EyeLife.Meet(this);
        }

        /// <summary>警徽别在哪里、光环浮在哪里。围巾垂在自己左边，警徽就别在右胸，贴着衣服，稍微朝正前方；光环在脑袋或帽子上面一点，往前倾，坐在对面也看得出是个圈。</summary>
        void Signs(GameObject shell)
        {
            var at = BodyShapes.Torso.Hit(new Vector3(BadgeX, BadgeY, .5f), Vector3.back); var n = Vector3.Slerp(BodyShapes.Torso.Normal(at), Vector3.forward, .45f); var b = Prim.Node("Badge", Root, at + n * (wear == "bare" ? .026f : .016f), Quaternion.LookRotation(n)); anchors[RigAnchor.Badge] = b;
            float top = shell.GetComponent<MeshFilter>().sharedMesh.bounds.max.y; var hat = Head.Find("Hat"); if (hat != null) { var box = hat.GetComponent<MeshFilter>().sharedMesh.bounds; for (int i = 0; i < 8; i++) top = Mathf.Max(top, (hat.localPosition + hat.localRotation * Vector3.Scale(hat.localScale, box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)))).y); }
            anchors[RigAnchor.Halo] = Prim.Node("Halo", Head, new Vector3(0, top + HaloGap, .01f), Quaternion.Euler(HaloLean, 0, 0));
        }
        const float BadgeX = .120f, BadgeY = .988f, HaloGap = .046f, HaloLean = 16;

        /// <summary>眼珠和上下眼皮单独做，挂在头壳下面，由 EyeLife 转动和眨眼。</summary>
        void Eyes(HeadModel head, Transform shell)
        {
            var e = head.Plan.Eye; var life = shell.gameObject.AddComponent<EyeLife>(); life.Rig = this; life.Slow = e.Slow;
            for (int side = -1; side <= 1; side += 2)
            {
                float open = e.Open - (side < 0 ? e.DropLeft : 0); var m = head.EyeAt(side); var at = Prim.Node("Eye", shell, m.GetColumn(3), m.rotation); at.localScale = m.lossyScale; string lid = AnimalId + "_" + Mathf.RoundToInt(open);
                Transform P(string name, string key, System.Func<Shape> make) { var g = Part(name, at, key, make); g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g.transform; }
                var ball = P("Ball", "eye_ball", EyeShapes.Ball); ball.GetComponent<MeshRenderer>().sharedMaterial = PawsMat.Eye(PawsMat.Hex("#FBF5E6"), PawsMat.Hex(e.IrisHex), e.Iris, e.Pupil, e.PupilWide, open);
                life.Eyes.Add(new EyeLife.One { Ball = ball, Up = P("LidUp", "eye_up_" + lid, () => EyeShapes.Up(open, e.Low)), Low = P("LidLow", "eye_low_" + AnimalId, () => EyeShapes.Low(e.Low)), Side = side, Open = open, Lower = e.Low, Slant = e.Slant, Yaw = e.Yaw, Look = e.Look });
            }
            life.Pose(0);
        }

        /// <summary>说话时才露出来的嘴，挂在头壳下面，由 MouthLife 张合。</summary>
        void Mouth(AnimalRecord a, HeadModel head, Transform shell, Transform nose)
        {
            var at = Prim.Node("Talk", shell); var mesh = MeshBank.Get(MouthKey(a, look), head.BuildMouth, out var inks, at.gameObject, plain); if (mesh == null) return; var r = at.gameObject.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = mesh; r.bones = new[] { shell, nose }; r.rootBone = shell; r.quality = SkinQuality.Bone2; var box = mesh.bounds; box.Expand(.12f); r.localBounds = box;
            var m = new Material[inks.Length]; for (int i = 0; i < m.Length; i++) m[i] = ink[inks[i]]; r.sharedMaterials = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.enabled = false; shell.gameObject.AddComponent<MouthLife>().Skin = r;
        }

        /// <summary>鼻头和周围一圈单独做，由 NoseLife 晃。返回鼻子那根骨头。</summary>
        Transform Snout(AnimalRecord a, HeadModel head, Transform shell)
        {
            var plan = head.Nose; var bone = Prim.Node("NoseBone", shell, plan.Pivot); var life = shell.gameObject.AddComponent<NoseLife>(); life.Bone = bone; life.Plan = plan; life.Slow = head.Plan.Eye.Slow; var bones = new[] { shell, bone }; string key = SnoutKey(a, look);
            var on = Prim.Node("Snout", shell); Skin(on, key, () => head.BuildSnout(), true, bones, shell, .05f); var fur = Prim.Node("Fur", on); if (!Skin(fur, "fur_" + key + "_q" + q, () => head.BuildSnoutCoat(q), false, bones, shell, .05f)) Object.DestroyImmediate(fur.gameObject); return bone;
        }
        /// <summary>挂一块绑了骨头的网格。skin=true 是皮，false 是毛。grow 是动起来最多超出原来的框多少。</summary>
        internal bool Skin(Transform on, string name, System.Func<object> make, bool skin, Transform[] bones, Transform rootBone, float grow)
        {
            var mesh = MeshBank.Get(name, make, out var inks, on.gameObject, plain); if (mesh == null) return false; on.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; // 网格也挂一份在这里，量头有多大、手会不会碰到头时用
            var r = on.gameObject.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = mesh; r.bones = bones; r.rootBone = rootBone; r.quality = SkinQuality.Bone2; var box = mesh.bounds; box.Expand(grow); r.localBounds = box;
            var m = new Material[inks.Length]; for (int i = 0; i < m.Length; i++) m[i] = skin ? ink[inks[i]] : ink.Fur(inks[i]); r.sharedMaterials = m; r.shadowCastingMode = skin ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; return true;
        }

        /// <summary>两只耳朵单独做，挂在头壳下面，由 EarLife 抖和晃。第 0 只是左耳。</summary>
        EarLife Ears(AnimalRecord a, HeadModel head, Transform shell)
        {
            if (head.Plan.Ear == null) return null; var life = shell.gameObject.AddComponent<EarLife>(); life.Slow = head.Plan.Eye.Slow;
            for (int side = -1; side <= 1; side += 2)
            {
                int s = side; string key = EarKey(a, look, side); var at = head.EarAt(side); var ear = head.EarOf(side); var b = head.EarJoints(side); var hold = Prim.Node("Ear", shell, at.position, at.rotation);
                var one = new EarLife.One { Plan = ear, Bones = b, Holder = hold, Side = side }; one.Base = Prim.Node("Base", hold); one.Mid = Prim.Node("Mid", one.Base, b.Mid); one.End = Prim.Node("End", one.Mid, b.End - b.Mid); var bones = new[] { hold, one.Base, one.Mid, one.End }; life.Ears.Add(one);
                float grow = ear.Height * .8f; Skin(hold, key, () => head.BuildEar(s), true, bones, hold, grow); var fur = Prim.Node("Fur", hold); if (!Skin(fur, "fur_" + key + "_q" + q, () => head.BuildEarCoat(s, q), false, bones, hold, grow)) Object.DestroyImmediate(fur.gameObject);
            }
            return life;
        }

        /// <summary>keep=false 的是给这一位单独做的，用完会放掉。</summary>
        internal GameObject Part(string name, Transform parent, string key, System.Func<Shape> make, bool keep = true)
        {
            var t = Prim.Node(name, parent); t.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshBank.Get(key, make, out var inks, t.gameObject, keep);
            var m = new Material[inks.Length]; for (int i = 0; i < m.Length; i++) m[i] = ink[inks[i]]; t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = m; return t.gameObject;
        }

        /// <summary>给一块身体长毛。挂在那块身体下面，跟着一起动、一起藏；不投影子，影子由身体投。</summary>
        internal void Hair(GameObject on, string key, System.Func<Coat> make, bool keep = true)
        {
            var mesh = MeshBank.Get(key, make, out var inks, on, keep); if (mesh == null) return; var t = Prim.Node("Fur", on.transform); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>();
            var m = new Material[inks.Length]; for (int i = 0; i < m.Length; i++) m[i] = ink.Fur(inks[i]); r.sharedMaterials = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        ArmRig BuildArm(HandSide side)
        {
            var r = new ArmRig(); float s = side == HandSide.Right ? 1 : -1; string tag = side.ToString(), wool = Wool(coat); float toe = body.Toe == Ink.Paw ? 1 : body.ToeFrom; string hand = tag + Mathf.RoundToInt(toe * 1000);
            r.Shoulder = Prim.Node("Shoulder_" + side, Root, SeatMetrics.For(SeatMetrics.Shoulder, side), Quaternion.Euler(60, 0, 0)); Hair(Part("Upper", r.Shoulder, "arm_upper_" + AnimalId + "_" + wear, () => BodyShapes.BuildUpper(body, wear)), "fur_upper_" + AnimalId + sleeve + "_q" + q, () => BodyShapes.BuildUpperCoat(coat, body, sleeve));
            r.Elbow = Prim.Node("Elbow", r.Shoulder, Vector3.forward * r.UpperLength, Quaternion.Euler(-70, 0, 0)); Hair(Part("Fore", r.Elbow, "arm_fore_" + AnimalId + "_" + (sleeve >= Sleeve.Long ? wear : "bare"), () => BodyShapes.BuildFore(body, wear)), "fur_fore_" + AnimalId + sleeve + "_q" + q, () => BodyShapes.BuildForeCoat(coat, body, sleeve));
            r.Wrist = Prim.Node("Wrist", r.Elbow, Vector3.forward * r.ForeLength); r.Palm = Prim.Node("Palm", r.Wrist, new Vector3(0, 0, .045f)); Hair(Part("PalmMesh", r.Palm, "hand_palm_" + hand, () => BodyShapes.BuildPalm(s, toe)), "fur_palm_" + hand + wool, () => BodyShapes.BuildPalmCoat(s, toe, coat));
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
