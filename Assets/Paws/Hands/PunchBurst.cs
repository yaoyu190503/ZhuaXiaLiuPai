using Paws.Core;
using Paws.Shared;
using UnityEngine;

namespace Paws.Hands
{
    /// <summary>打中那一下的火星和声音。《爪下留牌》牌桌、大堂、二十一点、小游戏都用这一份。</summary>
    public sealed class PunchBurst
    {
        /// <summary>火星多大（米）、多久。</summary>
        const float Size = .150f, Seconds = .24f;
        readonly AudioSource speaker; readonly AudioClip thud; readonly Transform spark; readonly System.Random random = new System.Random(3); float star = 9;

        public PunchBurst(Transform parent)
        {
            speaker = new GameObject("PunchSound").AddComponent<AudioSource>(); speaker.transform.SetParent(parent, false); speaker.playOnAwake = false; speaker.spatialBlend = .5f; speaker.minDistance = 1.5f; thud = Resources.Load<AudioClip>("Paws/PawPunch");
            spark = Prim.Node("Spark", parent); Star(spark, 1, PawsMat.Glow(PawsMat.Hex("#FFC247"), .9f), 0); Star(spark, .62f, PawsMat.Glow(PawsMat.Hex("#FFF4D6"), 1f), -.004f); spark.gameObject.SetActive(false);
        }
        /// <summary>打在 at，拳头从 from 来。mine：是我打的或者打的是我，响一点；inMyFace：打在自己脸上，不放火星，不然满屏都是。</summary>
        public void Hit(Vector3 at, Vector3 from, bool mine, bool inMyFace)
        {
            speaker.transform.position = at; if (thud != null && Application.isPlaying) { speaker.pitch = .92f + .16f * (float)random.NextDouble(); speaker.PlayOneShot(thud, (mine ? 1 : .7f) * GameSettings.Current.Volume); }
            star = inMyFace ? 9 : 0; spark.position = at + (from - at).normalized * .012f; spark.localRotation = Quaternion.Euler(0, 0, (float)random.NextDouble() * 60);
        }
        public void Advance(float dt) => star += dt;
        /// <summary>火星朝着镜头。</summary>
        public void Face(Vector3 eye)
        {
            bool on = star < Seconds; if (spark.gameObject.activeSelf != on) spark.gameObject.SetActive(on); if (!on) return;
            float u = star / Seconds; spark.localScale = Vector3.one * (Size * (u < .25f ? Mathf.Lerp(.35f, 1.1f, u * 4) : Mathf.Lerp(1.1f, 0, (u - .25f) * (u - .25f) * 1.78f))); float roll = spark.localEulerAngles.z; spark.rotation = Quaternion.LookRotation(spark.position - eye) * Quaternion.Euler(0, 0, roll);
        }

        static void Star(Transform parent, float size, Material m, float z)
        {
            const int n = 9; var v = new Vector3[n * 2 + 1]; var t = new int[n * 6]; v[0] = new Vector3(0, 0, z); for (int i = 0; i < n * 2; i++) { float a = Mathf.PI * i / n, r = size * (i % 2 == 1 ? .56f : i % 4 == 0 ? 1 : .84f); v[i + 1] = new Vector3(Mathf.Sin(a) * r, Mathf.Cos(a) * r, z); t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i == n * 2 - 1 ? 1 : i + 2; }
            var mesh = new Mesh { name = "Star", vertices = v, triangles = t, hideFlags = HideFlags.DontSave }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); var g = Prim.Node("Star", parent); g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r2 = g.gameObject.AddComponent<MeshRenderer>(); r2.sharedMaterial = m; r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
