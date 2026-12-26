using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>牌桌场景：按开局信息摆桌子、请动物入座、装上双手和镜头。</summary>
    public sealed class TableScene : MonoBehaviour
    {
        public bool Lab;
        public ITableView Table { get; private set; }
        public readonly List<ICharacterRig> Rigs = new List<ICharacterRig>();
        public readonly List<IHandsDriver> Hands = new List<IHandsDriver>();
        public ISeatCamera Cam { get; private set; }
        /// <summary>发完手牌剩下的牌，和它在桌上的样子。</summary>
        public DrawPile Pile { get; private set; }
        public DrawPileView PileView { get; private set; }
        /// <summary>警长抓人。双手没接上时是 null。</summary>
        public SheriffDirector Sheriff { get; private set; }
        /// <summary>右键揍人。双手没接上时是 null。</summary>
        public PunchDirector Punches { get; private set; }
        /// <summary>一局牌：抽身份、轮流出牌、胜负。动作练习时是 null。</summary>
        public RoundDirector Round { get; private set; }
        /// <summary>语音聊天。</summary>
        public VoiceTable Voice { get; private set; }
        /// <summary>联机的收发。没联机时是 null。</summary>
        public NetTable Net { get; private set; }
        TableSession session; float began;

        void Start()
        {
            session = (!Lab ? TableSession.Current : null) ?? TableSession.Default(); began = Time.time; Build();
            if (!Lab && PawsFactories.TableMenu != null) PawsFactories.TableMenu(Result, Block);
        }

        public void Build(TableSession s = null)
        {
            if (s != null) session = s;
            Table = PawsFactories.Table(transform, session.SeatCount, session.Place);
            PileStand.Create(Table, session.LocalSeat); var deal = session.Deal; var deck = deal == null ? Shuffled(session.Seed) : null;   // 联机时牌已经由房主发好了
            if (Application.isPlaying) foreach (var p in session.Players) PawsFactories.Characters.Warm(p.AnimalId, p.Look); // 几只一起在后台算，比一只一只等快得多
            foreach (var p in session.Players.OrderBy(x => x.Seat))
            {
                var rig = PawsFactories.Characters.Create(p.AnimalId, Table.SeatRoot(p.Seat), p.Seat, p.Look); Rigs.Add(rig); Table.SetNamePlate(p.Seat, p.Name);
                bool me = p.Seat == session.LocalSeat; rig.SetFirstPerson(me);
                if (me) Cam = PawsFactories.SeatCamera != null ? PawsFactories.SeatCamera(rig) : FallbackCamera.Create(rig);
            }
            var players = session.Players.OrderBy(x => x.Seat).ToList();   // 和 Rigs 同序；座位号可以不连续（空椅子）
            Pile = new DrawPile(deal != null ? deal.Pile : deck.Skip(Rigs.Count * HandTiming.StartingCards)); if (PawsFactories.Hands != null) PileView = DrawPileView.Create(Table.Root, Pile);
            for (int i = 0; i < Rigs.Count; i++)
            {
                var cards = deal != null ? deal.Hands[players[i].Seat] : deck.GetRange(i * HandTiming.StartingCards, HandTiming.StartingCards); bool me = players[i].Seat == session.LocalSeat;
                if (PawsFactories.Hands != null) Hands.Add(PawsFactories.Hands(new HandsSetup { Rig = Rigs[i], Table = Table, Seat = players[i].Seat, IsLocal = me, Cards = cards, Camera = me ? Cam.Camera : null, DrawPile = PileView.Top, Online = session.Online, Remote = session.Online && !me && !(session.Wire.IsHost && players[i].Bot) }));
            }
            Sheriff = SheriffDirector.Create(transform, Table, session, Hands, Cam, Pile);
            Punches = PunchDirector.Create(transform, session, Hands, Cam, Sheriff);
            if (session.FullRound) Round = RoundDirector.Create(transform, Table, session, Hands, Cam, Pile, PileView, Sheriff, Finish); Net = NetTable.Create(transform, session, Hands, Cam, Sheriff, Round, Finish);
            Voice = VoiceTable.Create(transform, session, Rigs, players, Cam, PawsFactories.Voice, Sheriff != null ? s => s == session.LocalSeat ? players.First(p => p.Seat == s).Name : Sheriff.ShortOf(s) : (System.Func<int, string>)null); if (Round != null && Voice.Rows != null) Round.View.TalkBottom = () => Voice.Rows.Bottom;
        }

        void Finish() => TableSession.Finished?.Invoke(Result());
        static List<CardItem> Shuffled(int seed)
        {
            var d = CardCatalog.BuildDeck(); var r = new System.Random(seed);
            for (int i = d.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (d[i], d[j]) = (d[j], d[i]); }
            return d;
        }
        TableResult Result() { var h = Hands.FirstOrDefault(x => x.Setup.IsLocal); var r = h != null ? h.Stats() : new TableResult(); r.Seconds = Time.time - began; if (Sheriff != null) { r.CaughtRight = Sheriff.CaughtRight; r.CaughtWrong = Sheriff.CaughtWrong; } if (Round != null && Round.Game.Winner >= 0) { r.Won = Round.Game.Winner == session.LocalSeat; r.Winner = Sheriff.NameOf(Round.Game.Winner); if (Round.Game.Bill != null) { r.Counted = true; r.Net = Round.Game.Bill.NetOf(session.LocalSeat); } } return r; }
        void Block(bool on) { foreach (var h in Hands) if (h.Setup.IsLocal) h.InputBlocked = on; if (Cam != null) Cam.InputBlocked = on; if (Sheriff != null) Sheriff.InputBlocked = on; if (Round != null) Round.InputBlocked = on; if (Punches != null) Punches.InputBlocked = on; }
    }

    sealed class FallbackCamera : ISeatCamera
    {
        public Camera Camera { get; private set; } public bool InputBlocked { get; set; }
        public void SitAt(ICharacterRig rig) { Camera.transform.SetParent(rig.Anchor(RigAnchor.Eye), false); Camera.transform.localRotation = Quaternion.Euler(14, 0, 0); }
        public static ISeatCamera Create(ICharacterRig rig)
        {
            var c = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); c.gameObject.AddComponent<AudioListener>(); c.fieldOfView = 62; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f);
            var f = new FallbackCamera { Camera = c }; f.SitAt(rig); return f;
        }
    }
}
