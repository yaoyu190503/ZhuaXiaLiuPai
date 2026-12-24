using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>
    /// 网格仓库：同一个名字只做一次。原样的动物一直留着；调过五官的头、换过衣服的身子没人用了就放掉，只留最近几个，免得来回试把内存占满。
    /// 做头和长毛要两三百毫秒，可以先用 Warm 放到后台算，等真要用时再拿。
    /// </summary>
    public static class MeshBank
    {
        const int Spare = 26; // 没人用的定制网格最多留几份（头、鼻头、头上的毛、两只耳朵和耳朵的毛、眼镜、换了衣服的身子和身上的毛各算一份）
        sealed class Entry { public Mesh Mesh; public Ink[] Inks = new Ink[0]; public bool Keep, Bald; public int Users, Stamp; }
        static readonly Dictionary<string, Entry> all = new Dictionary<string, Entry>(); static readonly Dictionary<string, Task<object>> brewing = new Dictionary<string, Task<object>>(); static int clock;

        public static bool Has(string key) => all.TryGetValue(key, out var e) && (e.Bald || e.Mesh != null);
        public static int CustomCount => all.Values.Count(e => !e.Keep);

        /// <summary>后台先算着。work 里不能碰场景里的东西，只能算 Shape 和 Coat。</summary>
        public static Task Warm(string key, Func<object> work, Task after = null)
        {
            if (Has(key)) return Task.CompletedTask; if (brewing.TryGetValue(key, out var t)) return t; return brewing[key] = after == null ? Task.Run(work) : after.ContinueWith(_ => work());
        }

        /// <summary>拿网格；没有就现做，后台正在算就等它。没有毛的动物拿到 null。user 是用它的物体，销毁时自动还。</summary>
        internal static Mesh Get(string key, Func<object> make, out Ink[] inks, GameObject user, bool keep)
        {
            if (!Has(key))
            {
                object made; if (brewing.TryGetValue(key, out var t)) { brewing.Remove(key); made = t.Result; } else made = make();
                var n = new Entry { Keep = keep }; if (made is Shape s) n.Mesh = s.ToMesh(key, out n.Inks); else if (made is Coat c && !c.Empty) n.Mesh = c.ToMesh(key, out n.Inks); else n.Bald = true; all[key] = n;
            }
            var e = all[key]; e.Stamp = ++clock; if (!e.Keep && user != null) { e.Users++; user.AddComponent<Borrowed>().Key = key; Sweep(); } inks = e.Inks; return e.Mesh;
        }
        internal static void Return(string key) { if (all.TryGetValue(key, out var e)) e.Users--; }
        static void Sweep()
        {
            foreach (var old in all.Where(p => !p.Value.Keep && p.Value.Users <= 0).OrderByDescending(p => p.Value.Stamp).Skip(Spare).ToList()) { if (old.Value.Mesh != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(old.Value.Mesh); else UnityEngine.Object.DestroyImmediate(old.Value.Mesh); } all.Remove(old.Key); }
        }
    }

    /// <summary>挂在用定制网格的物体上，物体没了就告诉仓库。</summary>
    [ExecuteAlways] sealed class Borrowed : MonoBehaviour { public string Key; void OnDestroy() => MeshBank.Return(Key); }
}
