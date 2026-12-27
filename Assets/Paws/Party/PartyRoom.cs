using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.Party
{
    /// <summary>现成的声音。</summary>
    public enum PartySound { CardSlide, CardDown, Chip, ChipsSlide, Win, YourTurn }

    /// <summary>
    /// 现成的一间牌室：圆桌、坐着的动物、本人的镜头、手里的牌、桌上的牌和筹码、字牌、底下的按钮，都和整个游戏一个样子。
    /// 小游戏继承它，只写一个 Draw：照着现在的桌面，把该有的东西报一遍。怎么飞、怎么翻、怎么收，不用管。
    /// </summary>
    public abstract class PartyRoom : IPartyRoom
    {
        protected readonly PartySetup Setup; protected readonly ITableView Table; readonly Dictionary<int, PartyBody> bodies = new Dictionary<int, PartyBody>(); readonly List<ICharacterRig> rigs = new List<ICharacterRig>(); readonly AudioSource speaker; readonly Dictionary<PartySound, AudioClip> clips = new Dictionary<PartySound, AudioClip>(); bool first = true, blocked, mine;
        /// <summary>桌上的牌和筹码；字牌；底下的按钮条；一块 1600×900 的画布，想另外画什么可以放在这里。</summary>
        public PartyProps On { get; } public PartyTags Tags { get; } public PartyBar Bar { get; } public RectTransform Screen { get; }
        public ISeatCamera Eyes { get; } public IReadOnlyList<ICharacterRig> Rigs => rigs; public PartyBody Body(int peer) => bodies[peer];
        /// <summary>这个小游戏自己的那副牌，null 是扑克牌。自己另外摆牌时交给 PokerLook.Make 和 Show。</summary>
        protected CardSheet Cards { get; }
        /// <summary>现在的局面。</summary>
        protected PartyState Now { get; private set; }
        protected SeatPlayer Me => Setup.Me;

        protected PartyRoom(PartySetup s)
        {
            Setup = s; int seats = s.Session.SeatCount; Cards = PartyGames.Find(s.Session.Game)?.Cards; Table = PawsFactories.PlainTable(s.Parent, seats, s.Session.Place); foreach (var p in s.People)
            {
                var rig = PawsFactories.Characters.Create(p.AnimalId, Table.SeatRoot(p.Seat), p.Seat, p.Look); bool me = p == s.Me; rigs.Add(rig); rig.SetFirstPerson(me); Table.SetNamePlate(p.Seat, p.Name); if (me) Eyes = PawsFactories.SeatCamera(rig); bodies[p.Peer] = new PartyBody(rig, me, p.Seat, seats, Cards);
            }
            var g = new GameObject("PartyScreen", typeof(RectTransform)); g.transform.SetParent(s.Parent, false); var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = Eyes.Camera; c.planeDistance = Mathf.Max(Eyes.Camera.nearClipPlane * 1.6f, .06f); c.sortingOrder = 10; g.AddComponent<GraphicRaycaster>();
            var k = g.AddComponent<CanvasScaler>(); k.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; k.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); k.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; Screen = (RectTransform)g.transform;
            speaker = g.AddComponent<AudioSource>(); speaker.playOnAwake = false; speaker.spatialBlend = 0; foreach (var x in new[] { (PartySound.CardSlide, "CardSlide"), (PartySound.CardDown, "CardDown"), (PartySound.Chip, "ChipDown"), (PartySound.ChipsSlide, "ChipSlide"), (PartySound.Win, "ChipWin"), (PartySound.YourTurn, "TurnDing") }) clips[x.Item1] = Resources.Load<AudioClip>("Paws/" + x.Item2);
            On = new PartyProps(Table.Root, Play, Cards); Tags = new PartyTags(Screen, Eyes.Camera); Bar = new PartyBar(Screen, (act, n) => Setup.Do(act, n));
        }

        // ================= 小游戏写这个 =================
        /// <summary>
        /// 桌面变了，把现在桌上该有的东西全报一遍：On.Card、On.Chips、Hold、Tag、Turn、Bar.Set。没提到的会自己收走。
        /// was 是上一次的局面，第一次是 null；想知道“刚刚发生了什么”就拿两边比一比，再叫 Gesture 或 Play。
        /// </summary>
        protected abstract void Draw(PartyState was);

        // ================= 摆东西用的 =================
        /// <summary>这个人面前的桌垫上的一点，桌面坐标：right 往他右手边，toward 往桌子中间，米。桌垫宽约 0.42、深约 0.28。</summary>
        protected Vector3 Front(int peer, float right = 0, float toward = 0, float high = 0) { var s = SeatMetrics.Seat(Setup.Of(peer).Seat, Setup.Session.SeatCount); return s.position + s.rotation * new Vector3(right, high, .46f + toward); }
        /// <summary>桌子中间毡布上的一点，按我看过去的左右和远近。毡布半径 0.33。</summary>
        protected Vector3 Middle(float right = 0, float away = 0, float high = 0) => Quaternion.Euler(0, Yaw(Me.Peer), 0) * new Vector3(right, high, away);
        /// <summary>牌顶朝哪边，这个人看着是正的。桌子中间的牌用 Yaw(Me.Peer)，每个人看都是正的。</summary>
        protected float Yaw(int peer) => 360f / Setup.Session.SeatCount * Setup.Of(peer).Seat;
        /// <summary>这个人左手拿着哪几张。别人的牌用 Poker.Hidden。空的就是没牌。</summary>
        protected void Hold(int peer, IReadOnlyList<int> cards) { if (bodies[peer].Hold(cards) && !first) Play(PartySound.CardSlide); }
        protected void Hold(int peer, params int[] cards) => Hold(peer, (IReadOnlyList<int>)cards);
        /// <summary>轮到谁，谁的桌垫亮一圈；-1 是都不亮。轮到我时“叮”一声。</summary>
        protected void Turn(int peer) { var p = peer < 0 ? null : Setup.Of(peer); Table.SetTurn(p != null ? p.Seat : -1); bool me = p == Me; if (me && !mine && !first) Play(PartySound.YourTurn); mine = me; }
        /// <summary>在桌面坐标的一点上贴一块字牌。</summary>
        protected void Tag(string id, string text, Vector3 at, TagLook look = TagLook.Plain, float size = 1) => Tags.Put(id, text, Table.Root.TransformPoint(at + Vector3.up * SeatMetrics.TableTop), look, size);
        /// <summary>右手做个小动作。</summary>
        protected void Gesture(int peer, PartyGesture g) { if (!first) bodies[peer].Act(g); }
        public void Play(PartySound s) { if (!Application.isPlaying || !clips.TryGetValue(s, out var c) || c == null) return; speaker.pitch = .96f + .08f * UnityEngine.Random.value; speaker.PlayOneShot(c, GameSettings.Current.Volume * (s == PartySound.Win ? .7f : .5f)); }
        /// <summary>名字在这局里叫什么。</summary>
        protected string Name(int peer) => Setup.Of(peer)?.Name ?? "";

        // ================= 插口叫它 =================
        public bool InputBlocked { get => blocked; set { blocked = Bar.Blocked = value; Eyes.InputBlocked = value; } }
        public void Show(PartyState now)
        {
            if (now.Table == null) return; var was = Now; Now = now; On.Begin(first); Tags.Begin(); Draw(was);
            foreach (var p in now.Purses) { var who = Setup.Of(p.Peer); if (who == null || who == Me) continue; if (p.Gone || Setup.Uses) Tag("purse" + p.Peer, p.Gone ? Lang.F("{0}（走了）", who.Name) : Chips.Say(p.Chips), Front(p.Peer, 0, .235f, .045f), TagLook.Plain, .72f); }   // 名牌上方写着还有多少
            Tags.End(); On.End(); first = false;
        }
        public virtual void Step(float dt) { On.Step(dt); foreach (var b in bodies.Values) b.Step(dt); Tags.Step(); Bar.Step(Now != null && Now.Stage == PartyStage.Play && Now.Table != null ? Now.Table.Left : 0); }
    }
}
