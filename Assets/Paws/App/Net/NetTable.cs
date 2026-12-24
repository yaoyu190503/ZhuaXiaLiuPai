using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using Paws.World;

namespace Paws.App
{
    /// <summary>
    /// 把联机的收发接到牌桌上。每帧排在最后：双手动完了，再把这一帧的变化发出去。
    /// 规则和消息都在 Core/Net，这里只管画面要用的：头朝哪边、牌拖到哪里、有人走了换电脑、房主收桌了去结算。
    /// </summary>
    [DefaultExecutionOrder(300)]
    public sealed class NetTable : MonoBehaviour
    {
        public TableHost Host { get; private set; }
        public TableGuest Guest { get; private set; }
        public ITableWire Wire { get; private set; }
        readonly Dictionary<int, HandsController> hands = new Dictionary<int, HandsController>(); RoundDirector round; SeatCameraView cam; int me; Action finish;

        /// <summary>没联机、或者双手没接上时返回 null。</summary>
        public static NetTable Create(Transform parent, TableSession s, IEnumerable<IHandsDriver> drivers, ISeatCamera cam, SheriffDirector sheriff, RoundDirector round, Action finish)
        {
            if (!s.Online || sheriff == null) return null; var g = new GameObject("NetTable"); g.transform.SetParent(parent, false); var n = g.AddComponent<NetTable>(); n.Init(s, drivers.OfType<HandsController>(), cam, sheriff, round, finish); return n;
        }

        void Init(TableSession s, IEnumerable<HandsController> all, ISeatCamera c, SheriffDirector sheriff, RoundDirector r, Action done)
        {
            Wire = s.Wire; me = s.LocalSeat; round = r; cam = c as SeatCameraView; finish = done; foreach (var h in all) hands[h.Setup.Seat] = h; var models = hands.ToDictionary(h => h.Key, h => h.Value.Model);
            if (s.Follows) { Guest = new TableGuest(Wire, models, me, r?.Game, sheriff.Game, s.Deal.Book); Guest.Closed += Closed; return; }
            Host = new TableHost(Wire, models, s.Players.Where(p => !p.Bot && p.Seat != me).Select(p => p.Seat), r?.Game, sheriff.Game); Host.Vacated += seat => { hands[seat].TakeOver(); round?.AddBot(seat); };
            foreach (var h in hands) if (h.Value.Setup.Remote) { int seat = h.Key; h.Value.Clock = dt => Host.Clock(seat, dt); } if (round != null) round.Hold = () => Host.Waiting;
        }

        /// <summary>房主收桌了。已经打完的话不催，让大家把“谁赢了”看完。</summary>
        void Closed() { if (round == null || round.Game.Phase != RoundPhase.Over) finish?.Invoke(); }

        void LateUpdate() => Step(Mathf.Min(Time.deltaTime, .1f));
        public void Step(float dt)
        {
            var mine = hands[me].Show(cam != null ? cam.Look.Yaw : 0, cam != null ? cam.Look.Pitch - cam.Look.Rest : 0); mine.Person = true;
            if (Host != null) { Host.Poses[me] = mine; foreach (var h in hands) if (h.Key != me && !h.Value.Setup.Remote) Host.Poses[h.Key] = h.Value.Show(0, 0); Host.Tick(dt); } else { Guest.Mine = mine; Guest.Tick(dt); }
            var seen = Host != null ? Host.Poses : Guest.Poses; foreach (var h in hands) if (h.Value.Setup.Remote) h.Value.Seen = seen[h.Key]; Wire.Flush();
        }
        void OnDestroy() { Host?.Dispose(); Guest?.Dispose(); }
    }

    /// <summary>语音走联机的路。</summary>
    public sealed class NetVoice : IVoiceLink
    {
        readonly ITableWire wire; Action<byte[], int> got;
        public NetVoice(ITableWire w) { wire = w; }
        public void Send(byte[] packet, int length) => wire.SendVoice(packet, length);
        public event Action<byte[], int> Got { add { if (got == null) wire.Voice += Pass; got += value; } remove { got -= value; if (got == null) wire.Voice -= Pass; } }
        void Pass(byte[] b, int n) => got?.Invoke(b, n);
        public void Tick(float dt) { }
    }
}
