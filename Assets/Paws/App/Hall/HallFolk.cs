using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 大堂里的另一个人。房主一秒发来十几次位置，这里晚一点点播放，把两次之间补顺；脚怎么迈、头怎么转，动物自己会算。
    /// </summary>
    public sealed class HallFolk
    {
        // ---- 可调，秒 ----
        /// <summary>晚多少播放，留出下一次消息赶到的时间；再抹平多少，跳的时候高低抹得少一点，不然落地发飘；隔这么久没消息，就当中间一直站着没动。</summary>
        const float Behind = .11f, Smooth = .055f, Hop = .022f, Still = .16f, Beat = 1 / 15f;

        public readonly int Peer; public readonly string Key; public SeatPlayer Player; public IWalker Walker { get; private set; }
        /// <summary>现在站在哪里。</summary>
        public Vector3 At { get; private set; }
        public bool Here => Walker != null;
        /// <summary>坐在哪里，null 是站着。</summary>
        public HallSeat Seat { get; private set; }
        readonly List<(float T, WalkSpot S)> past = new List<(float, WalkSpot)>(); readonly Task warm; double heard = -1; float yaw, pitch; Vector3 vel; StepSounds steps; HallSmoke smoke;

        public static string KeyOf(SeatPlayer p) => p.AnimalId + "|" + p.Look.Key;
        public HallFolk(SeatPlayer p) { Peer = p.Peer; Player = p; Key = KeyOf(p); warm = PawsFactories.Walkers.Warm(p.AnimalId, p.Look); }

        /// <summary>看一眼有没有新消息。now 是这边的钟。</summary>
        public void Hear(WalkSpot s, double time, float now)
        {
            if (time == heard) return; heard = time; int n = past.Count; if (n > 0 && now - past[n - 1].T > Still) past.Add((now - Beat, past[n - 1].S)); past.Add((now, s)); if (past.Count > 24) past.RemoveRange(0, 8);
        }
        WalkSpot When(float t)
        {
            int i = past.Count - 1; while (i > 0 && past[i].T > t) i--; if (i == past.Count - 1 || past[i].T > t) return past[i].S; var a = past[i]; var b = past[i + 1]; float k = Mathf.InverseLerp(a.T, b.T, t);
            return new WalkSpot(Mathf.Lerp(a.S.X, b.S.X, k), Mathf.Lerp(a.S.Z, b.S.Z, k), Mathf.LerpAngle(a.S.Yaw, b.S.Yaw, k), Mathf.Lerp(a.S.Pitch, b.S.Pitch, k), a.S.Seat, Mathf.Lerp(a.S.High, b.S.High, k), a.S.Smoke);
        }
        public void Step(Transform parent, float now, float dt, IReadOnlyList<HallSeat> seats = null)
        {
            if (past.Count == 0) return; var s = When(now - Behind); Seat = seats != null && s.Seat > 0 && s.Seat <= seats.Count ? seats[s.Seat - 1] : null; var to = Seat != null ? Seat.At : new Vector3(s.X, s.High, s.Z);
            if (Walker == null)
            {
                if (Application.isPlaying && !warm.IsCompleted) return; Walker = PawsFactories.Walkers.Create(Player.AnimalId, parent, Player.Look); Walker.Seat = Seat; Walker.Put(At = to, yaw = s.Yaw); pitch = s.Pitch; steps = StepSounds.Create(Walker, 1); smoke = new HallSmoke(parent, Walker, false);   // 毛先在后台算好，走进来的时候别人不会卡一下
            }
            if ((to - At).sqrMagnitude > 4) { At = to; vel = Vector3.zero; } else { float y = Mathf.Lerp(At.y, to.y, 1 - Mathf.Exp(-dt / Hop)); if (to.y <= 0 && y < .004f) y = 0; At = Vector3.SmoothDamp(At, to, ref vel, Smooth, Mathf.Infinity, dt); At = new Vector3(At.x, y, At.z); } float k = 1 - Mathf.Exp(-dt * 18); yaw = Mathf.LerpAngle(yaw, s.Yaw, k); pitch = Mathf.Lerp(pitch, s.Pitch, k); Walker.Seat = Seat; Walker.Smoking = s.Smoke; Walker.Step(At, WalkSpot.Turn(yaw), pitch, dt); steps.Step();
        }
        /// <summary>画手上的烟。等拳头的动作也摆好了再叫，烟才跟着手走。</summary>
        public void Puff(float dt) => smoke?.Step(dt);
        public void Remove() { if (Walker == null) return; smoke.Dispose(); if (Application.isPlaying) Object.Destroy(Walker.Root.gameObject); else Object.DestroyImmediate(Walker.Root.gameObject); Walker = null; }
    }

    /// <summary>大堂里手上的烟和吐出来的烟，和牌桌上是同一支。手怎么动是动物自己演的，这里照着摆。没抽过就什么都不建。</summary>
    public sealed class HallSmoke
    {
        /// <summary>自己吐的烟在自己眼前多浓。大堂里不用看牌，比牌桌上浓一点。</summary>
        const float Own = .72f;
        readonly Transform parent; readonly IWalker who; readonly bool mine; CigaretteView view; int puffs;
        /// <summary>手里有烟；空中还飘着几片烟。检查用。</summary>
        public bool Out => who.Smoke.Out; public int Live => view != null ? view.LivePuffs : 0;
        public HallSmoke(Transform parent, IWalker who, bool mine) { this.parent = parent; this.who = who; this.mine = mine; puffs = who.Smoke.Puffs; }
        public void Step(float dt)
        {
            var s = who.Smoke; if (view == null) { if (!s.Out) return; view = new CigaretteView(parent, mine ? Own : 1); }
            view.Show(s.Out); if (s.Out) view.Set(s.At, s.At, 1, true, s.Heat); if (puffs != s.Puffs) { puffs = s.Puffs; view.Exhale(s.Mouth, s.Way); } view.Tick(dt);
        }
        public void Dispose() { view?.Dispose(); view = null; }
    }

    /// <summary>脚步声：每落一只脚响一下，四种轮着来。跑得快就响一点。跳起来落地时两只脚一起响。</summary>
    public sealed class StepSounds : MonoBehaviour
    {
        // ---- 可调 ----
        /// <summary>走着多响，跑起来多响，跳完落地多响。</summary>
        const float Soft = .28f, Loud = .55f, Thud = .85f; const int Kinds = 4;
        static AudioClip[] clips; AudioSource source; IWalker who; int last, lands; public int Count { get; private set; } public int Thuds { get; private set; }

        /// <summary>space：0 不分远近（自己的脚），1 按位置。</summary>
        public static StepSounds Create(IWalker w, float space)
        {
            if (clips == null || clips[0] == null) { clips = new AudioClip[Kinds]; for (int i = 0; i < Kinds; i++) if ((clips[i] = Resources.Load<AudioClip>("Paws/Step" + (i + 1))) == null) Debug.LogError("缺少脚步声 Resources/Paws/Step" + (i + 1) + ".wav"); }
            var s = w.Root.gameObject.AddComponent<StepSounds>(); s.who = w; var a = s.source = w.Root.gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = space; a.minDistance = 1.2f; a.maxDistance = 9; a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0; s.last = Mathf.FloorToInt(w.Steps * 2); s.lands = w.Landings; return s;
        }
        public void Step()
        {
            if (lands != who.Landings) { lands = who.Landings; Thuds++; if (Application.isPlaying) { source.pitch = .84f; source.PlayOneShot(clips[lands % Kinds], GameSettings.Current.Volume * Thud); source.PlayOneShot(clips[(lands + 1) % Kinds], GameSettings.Current.Volume * Thud * .7f); } }
            int n = Mathf.FloorToInt(who.Steps * 2); if (n == last) return; last = n; if (who.Speed < .6f) return; Count++; if (!Application.isPlaying) return;
            source.pitch = .94f + .12f * Mathf.Repeat(n * .381966f, 1); source.PlayOneShot(clips[(n % Kinds + Kinds) % Kinds], GameSettings.Current.Volume * Mathf.Lerp(Soft, Loud, Mathf.InverseLerp(WalkMetrics.Walk, WalkMetrics.Run, who.Speed)));
        }
    }
}
