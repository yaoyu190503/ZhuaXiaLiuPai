using System;
using System.Collections.Generic;
using UnityEngine;
using Paws.Core;
using Paws.Shared;
using Paws.World;

namespace Paws.Party
{
    /// <summary>
    /// 桌上摆着的牌和筹码。每次桌面变了，把现在该有的全报一遍，每样起个不变的名字：
    /// 新出现的自己飞过来，换了地方的自己挪过去，扣着的牌变成知道是几就自己翻开，没再提到的自己收走。
    /// 位置都用桌面的坐标：原点在桌心的桌面上，米，y 是离桌面多高。
    /// </summary>
    public sealed class PartyProps
    {
        /// <summary>飞一趟、翻一张多久；一口气来好几样时，后一样比前一样晚多少；飞起来多高。秒、米。</summary>
        const float Fly = .42f, Flip = .36f, Next = .09f, Lift = .05f;
        sealed class Thing { public Transform T; public bool IsCard, Kept, Dies; public int Value; public Vector3 P, A, B; public Quaternion Q = Quaternion.identity, Qa, Qb; public float Ra, Rb, Roll, From, Time, High, Sa = 1, Sb = 1; }
        readonly Transform root; readonly Dictionary<string, Thing> things = new Dictionary<string, Thing>(); readonly List<Thing> leaving = new List<Thing>(); readonly List<string> gone = new List<string>(); readonly Action<PartySound> sound; float clock, wait; bool calm, slid, clinked;
        /// <summary>新牌从哪里来，收走的牌到哪里去。平时是桌子正中间。</summary>
        public Vector3 Deck = Vector3.zero;
        /// <summary>收走的筹码滑到谁那里去，例如赢家面前。不填就原地收掉。</summary>
        public Vector3? ChipsTo;
        /// <summary>还在动的有几样；桌上一共有几张牌、几摞筹码，检查用。</summary>
        public int Moving { get { int n = leaving.Count; foreach (var x in things.Values) if (clock < x.From + x.Time) n++; return n; } }
        public int Cards { get { int n = 0; foreach (var x in things.Values) if (x.IsCard) n++; return n; } } public int Piles => things.Count - Cards;

        readonly CardSheet sheet; internal PartyProps(Transform table, Action<PartySound> sound, CardSheet cards = null) { sheet = cards; root = Prim.Node("Props", table, new Vector3(0, SeatMetrics.TableTop + .0034f, 0)); this.sound = sound; }
        internal void Begin(bool calm) { this.calm = calm; wait = 0; slid = clinked = false; ChipsTo = null; foreach (var x in things.Values) x.Kept = false; }
        internal void End()
        {
            gone.Clear(); foreach (var x in things) if (!x.Value.Kept) gone.Add(x.Key); foreach (string id in gone)
            {
                var x = things[id]; things.Remove(id); if (calm) { Kill(x.T); continue; } x.Dies = true; leaving.Add(x); bool stay = !x.IsCard && ChipsTo == null; if (stay) x.Sb = 0; Go(x, x.IsCard ? Deck : ChipsTo ?? x.B, x.IsCard ? Quaternion.identity : x.Qb, x.IsCard && x.Value != Poker.Hidden ? 180 : x.Rb, Fly, x.IsCard ? Lift : 0, 0); if (!x.IsCard && !clinked) { clinked = true; sound(PartySound.ChipsSlide); }
            }
        }

        /// <summary>一张扑克牌平放在桌上，牌顶朝 yaw（度，桌面坐标）。card 是 Poker.Hidden 就是扣着的。size 是大小，1 和二十一点桌上的一样。</summary>
        public void Card(string id, int card, Vector3 at, float yaw, float size = 1)
        {
            var q = Quaternion.Euler(0, yaw, 0); if (!things.TryGetValue(id, out var x))
            {
                x = things[id] = new Thing { IsCard = true, Value = card, T = PokerLook.Make(card, root, sheet) }; x.P = calm ? at : Deck; x.Q = q; x.Roll = calm || card == Poker.Hidden ? 0 : 180; x.Sa = x.Sb = size; Go(x, at, q, 0, calm ? 0 : Fly, Lift, Stagger()); if (!calm && !slid) { slid = true; sound(PartySound.CardSlide); } x.Kept = true; Place(x); return;
            }
            x.Kept = true; x.Sb = size; if (x.Value != card) { bool open = x.Value == Poker.Hidden; x.Value = card; PokerLook.Show(x.T, card, sheet); x.Roll = open && !calm ? 180 : 0; Go(x, at, q, 0, calm ? 0 : Flip, Lift * 1.4f, open ? Stagger() : 0); if (!calm) sound(PartySound.CardDown); } else if (Moved(x, at, q)) Go(x, at, q, 0, calm ? 0 : Fly, Lift * .5f, 0);
        }
        /// <summary>一摞筹码。数目变了就换一摞。from 是第一次出现时从哪里推过来的，不填就原地出现。</summary>
        public void Chips(string id, int amount, Vector3 at, Vector3? from = null)
        {
            if (amount <= 0) return; if (!things.TryGetValue(id, out var x)) { x = things[id] = new Thing { Value = amount, T = ChipPile.Make(root, amount) }; x.P = calm || from == null ? at : from.Value; Go(x, at, Quaternion.identity, 0, calm || from == null ? 0 : Fly, .01f, 0); if (!calm && !clinked) { clinked = true; sound(PartySound.Chip); } x.Kept = true; Place(x); return; }
            x.Kept = true; if (x.Value != amount) { x.Value = amount; ChipPile.Fill(x.T, amount); if (!calm && !clinked) { clinked = true; sound(PartySound.Chip); } } if (Moved(x, at, Quaternion.identity)) Go(x, at, Quaternion.identity, 0, calm ? 0 : Fly, .01f, 0);
        }
        float Stagger() { if (calm) return 0; float w = wait; wait += Next; return w; }
        static bool Moved(Thing x, Vector3 at, Quaternion q) => (x.B - at).sqrMagnitude > 1e-7f || Quaternion.Angle(x.Qb, q) > .1f;
        void Go(Thing x, Vector3 to, Quaternion q, float roll, float time, float high, float late) { x.A = x.P; x.Qa = x.Q; x.Ra = x.Roll; x.B = to; x.Qb = q; x.Rb = roll; x.From = clock + late; x.Time = time; x.High = high; }

        internal void Step(float dt)
        {
            clock += dt; foreach (var x in things.Values) Place(x); for (int i = leaving.Count - 1; i >= 0; i--) { var x = leaving[i]; Place(x); if (clock >= x.From + x.Time) { leaving.RemoveAt(i); Kill(x.T); } }
        }
        void Place(Thing x)
        {
            float k = x.Time <= 0 ? 1 : Mathf.Clamp01((clock - x.From) / x.Time), e = Mathf.SmoothStep(0, 1, k); x.Roll = Mathf.Lerp(x.Ra, x.Rb, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.2f, .95f, k))); x.P = Vector3.Lerp(x.A, x.B, e) + Vector3.up * (x.High * 4 * k * (1 - k)); x.Q = Quaternion.Slerp(x.Qa, x.Qb, e);
            x.T.localPosition = x.P + Vector3.up * (x.Roll > 90 ? PokerLook.Thick : 0); x.T.localRotation = x.Q * Quaternion.Euler(0, 0, x.Roll); x.T.localScale = Vector3.one * Mathf.Lerp(x.Sa, x.Sb, e); if (k >= 1) x.Sa = x.Sb;
        }
        static void Kill(Transform t) { if (Application.isPlaying) UnityEngine.Object.Destroy(t.gameObject); else UnityEngine.Object.DestroyImmediate(t.gameObject); }
    }
}
