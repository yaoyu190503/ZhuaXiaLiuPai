using UnityEngine;
using UnityEngine.Rendering;
using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>无品牌的烟和烟雾。左右各有一个搁烟的位置，但点着、拿在手里的永远只有一支。</summary>
    public sealed class CigaretteView
    {
        readonly Transform[] sticks = new Transform[2]; readonly Renderer[] embers = new Renderer[2]; readonly Transform root;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); static readonly int emission = Shader.PropertyToID("_EmissionColor"), baseColor = Shader.PropertyToID("_BaseColor");
        readonly Puffs puffs; readonly HandsSetup setup;

        public CigaretteView(HandsSetup s, Transform parent)
        {
            setup = s; root = Prim.Node("Smoking", parent); puffs = new Puffs(root, s.IsLocal ? HandsTuning.OwnSmoke : 1f);
            bool plainTable = s.Table is StubTable;
            for (int i = 0; i < 2; i++)
            {
                var side = (HandSide)i; if (side == HandSide.Left || plainTable) Dish(side);   // 右边的烟灰缸由环境组摆
                var t = sticks[i] = Prim.Node("Cigarette_" + side, root); float d = HandsTuning.CigRadius * 2, hold = HandsTuning.CigHold, f = HandsTuning.CigFilter, p = HandsTuning.CigPaper; var lie = Quaternion.Euler(90, 0, 0);
                Prim.Make(PrimitiveType.Cylinder, "Filter", t, new Vector3(0, 0, f / 2 - hold), new Vector3(d, f / 2, d), PawsMat.Lit("#C98F4E"), lie);
                Prim.Make(PrimitiveType.Cylinder, "Paper", t, new Vector3(0, 0, f + p / 2 - hold), new Vector3(d * .97f, p / 2, d * .97f), PawsMat.Lit("#F6F0E2"), lie);
                embers[i] = Prim.Make(PrimitiveType.Cylinder, "Ember", t, new Vector3(0, 0, f + p + .003f - hold), new Vector3(d * .92f, .003f, d * .92f), PawsMat.Glow(PawsMat.Hex("#FF6A2B"), 1f), lie).GetComponent<Renderer>();
            }
        }

        void Dish(HandSide side)
        {
            // 桌上只有右手边有烟灰缸，左手够不着，所以照样子在左边再摆一个
            var at = SeatMetrics.For(SeatMetrics.Ashtray, side); at.y = SeatMetrics.TableTop; var mate = side == HandSide.Left ? setup.Table.SeatRoot(setup.Seat).Find("Ashtray") : null;
            if (mate != null) { var c = Object.Instantiate(mate.gameObject, root).transform; c.name = "AshtrayLeft"; c.localPosition = at; c.localRotation = Quaternion.Inverse(mate.localRotation); return; }
            Material clay = PawsMat.Lit("#5B4A57", .35f), ash = PawsMat.Lit("#2C2630");
            Prim.Make(PrimitiveType.Cylinder, "Dish", root, at + Vector3.up * .007f, new Vector3(.088f, .007f, .088f), clay); Prim.Make(PrimitiveType.Cylinder, "Ash", root, at + Vector3.up * .0145f, new Vector3(.068f, .0008f, .068f), ash);
        }

        /// <summary>搁在烟灰缸边上的样子，世界坐标。</summary>
        public Pose Resting(ICharacterRig rig, HandSide side)
        {
            float s = side == HandSide.Right ? 1 : -1; var dir = new Vector3(-.30f * s, -.10f, .95f).normalized; var p = SeatMetrics.For(SeatMetrics.Ashtray, side) + new Vector3(.010f * s, .010f, -.030f);
            return new Pose(rig.Root.TransformPoint(p), rig.Root.rotation * Quaternion.LookRotation(dir));
        }

        /// <summary>w：在手里的程度；heat：烟头亮度 0–1；lit 点着。</summary>
        public void Set(HandSide side, Pose rest, Pose inHand, float w, bool lit, float heat)
        {
            int i = (int)side; sticks[i].SetPositionAndRotation(Vector3.Lerp(rest.position, inHand.position, w), Quaternion.Slerp(rest.rotation, inHand.rotation, w));
            var c = lit ? Color.Lerp(new Color(.55f, .10f, .03f), new Color(2.1f, .52f, .10f), heat) : Color.black; embers[i].GetPropertyBlock(block); block.SetColor(emission, c); block.SetColor(baseColor, lit ? new Color(1f, .42f, .17f) : new Color(.25f, .22f, .21f)); embers[i].SetPropertyBlock(block);
        }
        public void Exhale(Vector3 mouth, Vector3 dir) => puffs.Blow(mouth, dir);
        public void Tick(float dt) => puffs.Tick(dt);
        public int LivePuffs => puffs.Live;
        public void Dispose() => puffs.Dispose();
    }

    /// <summary>薄烟：几片柔边圆片，边飘边散，永远朝着正在画的那台镜头。</summary>
    sealed class Puffs
    {
        sealed class Bit { public Transform T; public Renderer R; public Vector3 P, V; public float Age = 99, Size, Alpha; }
        readonly Bit[] bits; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); readonly float strength; float amount; int next, seed = 1;
        static Mesh quad; static Material mat; static readonly int baseColor = Shader.PropertyToID("_BaseColor");
        public int Live { get { int n = 0; foreach (var b in bits) if (b.Age < HandsTuning.PuffLife) n++; return n; } }

        public Puffs(Transform root, float s)
        {
            strength = s; if (quad == null) Build(); bits = new Bit[HandsTuning.PuffCount * 2];
            for (int i = 0; i < bits.Length; i++) { var t = Prim.Node("Smoke", root); t.gameObject.AddComponent<MeshFilter>().sharedMesh = quad; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; t.gameObject.SetActive(false); bits[i] = new Bit { T = t, R = r }; }
            RenderPipelineManager.beginCameraRendering += Face; GameSettings.Changed += ReadSetting; ReadSetting();
        }
        public void Dispose() { RenderPipelineManager.beginCameraRendering -= Face; GameSettings.Changed -= ReadSetting; }
        /// <summary>设置里的“烟雾浓度”，0 就完全没有烟。</summary>
        void ReadSetting() => amount = GameSettings.Current.Smoke;

        static void Build()
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Smoke", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float r = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)) / 31.5f, a = Mathf.Clamp01(1 - r); px[y * n + x] = new Color(1, 1, 1, a * a * (3 - 2 * a)); }
            t.SetPixels(px); t.Apply(); mat = new Material(PawsMat.Clear(new Color(.93f, .92f, .88f, .5f))) { name = "Smoke", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset }; mat.SetTexture("_BaseMap", t);
            quad = new Mesh { name = "Smoke", hideFlags = HideFlags.DontSave | HideFlags.DontUnloadUnusedAsset, vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) }, normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        }

        public void Blow(Vector3 mouth, Vector3 dir)
        {
            var rnd = new System.Random(seed++); float R(float a) => (float)(rnd.NextDouble() * 2 - 1) * a;
            for (int i = 0; i < HandsTuning.PuffCount; i++)
            {
                var b = bits[next++ % bits.Length]; b.Age = -i * .07f; b.P = mouth; b.Size = .050f + .02f * (i % 3) + R(.008f); b.Alpha = HandsTuning.PuffAlpha * (1 - i * .06f);
                b.V = dir * (.23f + R(.03f)) + new Vector3(R(.045f), .055f + R(.03f), R(.045f));
            }
        }
        public void Tick(float dt)
        {
            foreach (var b in bits)
            {
                if (b.Age >= HandsTuning.PuffLife) { if (b.T.gameObject.activeSelf) b.T.gameObject.SetActive(false); continue; }
                b.Age += dt; bool on = b.Age > 0 && b.Age < HandsTuning.PuffLife; b.T.gameObject.SetActive(on); if (!on) continue;
                b.P += b.V * dt; b.V = b.V * Mathf.Exp(-1.7f * dt) + Vector3.up * (.055f * dt); float t = b.Age / HandsTuning.PuffLife;
                b.T.position = b.P; b.T.localScale = Vector3.one * b.Size * (.6f + 3.1f * Mathf.Sqrt(t)); block.SetColor(baseColor, new Color(.93f * HandsTuning.PuffBright, .92f * HandsTuning.PuffBright, .90f * HandsTuning.PuffBright, b.Alpha * strength * amount * Mathf.Clamp01(t * 3.5f) * (1 - t) * (1 - t))); b.R.SetPropertyBlock(block);
            }
        }
        void Face(ScriptableRenderContext _, Camera cam) { foreach (var b in bits) if (b.T != null && b.T.gameObject.activeSelf) b.T.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up); }
    }
}
