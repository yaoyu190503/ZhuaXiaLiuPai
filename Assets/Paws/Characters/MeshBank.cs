using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Paws.Characters
{
    /// <summary>
    /// 网格仓库：同一个名字只做一次。原样的动物一直留着；调过五官的头、换过衣服的身子没人用了就放掉，只留最近几个，免得来回试把内存占满。
    /// 做头和长毛要两三百毫秒，可以先用 Warm 放到后台算；算好的由 Backstage 每帧装一点进来，等真要用时马上就有。
    /// </summary>
    public static class MeshBank
    {
        const int Spare = 26, SpareBody = 60; // 没人用的定制网格最多留几份：头上的（头、鼻头、毛、两只耳朵、眼镜各算一份），和换了衣服的身子（一只动物三份，二十只都留得下，主菜单里来回换才快）
        sealed class Entry { public Mesh Mesh; public Ink[] Inks = new Ink[0]; public bool Keep, Bald, Body; public int Users, Stamp; }
        static readonly Dictionary<string, Entry> all = new Dictionary<string, Entry>(); static readonly Dictionary<string, (Task<object> Job, bool Keep)> brewing = new Dictionary<string, (Task<object>, bool)>(); static int clock;

        public static bool Has(string key) => all.TryGetValue(key, out var e) && (e.Bald || e.Mesh != null);
        public static int CustomCount(bool body) => all.Values.Count(e => !e.Keep && e.Body == body);

        /// <summary>后台先算着。work 里不能碰场景里的东西，只能算 Shape 和 Coat。keep 和 Get 里的一样。</summary>
        public static Task Warm(string key, Func<object> work, bool keep = true, Task after = null)
        {
            if (Has(key)) return Task.CompletedTask; if (brewing.TryGetValue(key, out var b)) return b.Job; object Make() { var made = work(); (made as Shape)?.Pack(); if (made is Coat c && !c.Empty) c.Pack(); return made; }
            var t = after == null ? Task.Run(Make) : after.ContinueWith(_ => Make()); brewing[key] = (t, keep); return t;
        }
        /// <summary>把后台算好的装成网格，最多花这么多毫秒，装不完下次接着装。</summary>
        internal static void Settle(float ms)
        {
            if (brewing.Count == 0) return; var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.Elapsed.TotalMilliseconds < ms) { string key = null; foreach (var b in brewing) if (b.Value.Job.IsCompleted) { key = b.Key; break; } if (key == null) return; var one = brewing[key]; brewing.Remove(key); if (one.Job.IsFaulted) { Debug.LogException(one.Job.Exception); continue; } Put(key, one.Job.Result, one.Keep); }
        }
        /// <summary>换了画质，旧画质的毛用不上了。只在没有动物在用的时候叫。</summary>
        internal static void Drop(string ending) { foreach (string key in all.Keys.Where(k => k.EndsWith(ending)).ToList()) { if (all[key].Mesh != null) UnityEngine.Object.Destroy(all[key].Mesh); all.Remove(key); } }
        static void Put(string key, object made, bool keep) { var n = new Entry { Keep = keep, Stamp = ++clock, Body = key.Contains("_torso_") || key.Contains("_neck_") }; if (made is Shape s) n.Mesh = s.ToMesh(key, out n.Inks); else if (made is Coat c && !c.Empty) n.Mesh = c.ToMesh(key, out n.Inks); else n.Bald = true; all[key] = n; }

        /// <summary>拿网格；没有就现做，后台正在算就等它。没有毛的动物拿到 null。user 是用它的物体，销毁时自动还。</summary>
        internal static Mesh Get(string key, Func<object> make, out Ink[] inks, GameObject user, bool keep)
        {
            if (!Has(key))
            {
                object made; if (brewing.TryGetValue(key, out var b)) { brewing.Remove(key); made = b.Job.Result; } else made = make(); Put(key, made, keep);
            }
            var e = all[key]; e.Stamp = ++clock; if (!e.Keep && user != null) { e.Users++; user.AddComponent<Borrowed>().Key = key; Sweep(); } inks = e.Inks; return e.Mesh;
        }
        internal static void Return(string key) { if (all.TryGetValue(key, out var e)) e.Users--; }
        static void Sweep() { Sweep(false, Spare); Sweep(true, SpareBody); }
        static void Sweep(bool body, int spare)
        {
            foreach (var old in all.Where(p => !p.Value.Keep && p.Value.Body == body && p.Value.Users <= 0).OrderByDescending(p => p.Value.Stamp).Skip(spare).ToList()) { if (old.Value.Mesh != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(old.Value.Mesh); else UnityEngine.Object.DestroyImmediate(old.Value.Mesh); } all.Remove(old.Key); }
        }
    }

    /// <summary>挂在用定制网格的物体上，物体没了就告诉仓库。</summary>
    [ExecuteAlways] sealed class Borrowed : MonoBehaviour { public string Key; void OnDestroy() => MeshBank.Return(Key); }
}
