using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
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
        /// <summary>每个人抽烟的样子。按住 Q 抽、松开收、告诉大家，都由这里管，小游戏不用写。</summary>
        public PartySmoke Smoke(int peer) => smokes[peer]; readonly Dictionary<int, PartySmoke> smokes = new Dictionary<int, PartySmoke>(); RectTransform hint; bool puffing;
        /// <summary>互相揍人：鼠标指着谁按右键就揍谁，大家都看得到。也由这里管，小游戏不用写。</summary>
        public Brawl Fight { get; }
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
            foreach (var b in bodies) { var p = b.Value.Rig.Root.gameObject.AddComponent<PartySmoke>(); p.Init(b.Value); smokes[b.Key] = p; }
            Fight = new Brawl(s.Parent, () => Eyes.Camera) { Me = Me.Peer, Tell = who => Setup.Punch(who) }; foreach (var b in bodies) Fight.Put(b.Key, b.Value.Rig, !b.Value.Mine); Setup.Punched += Fight.Punch;
            Fight.Landed += (from, to, side) => { if (to != Me.Peer) return; (Eyes as IKnock)?.Knock(Brawl.Jolt(side)); Setup.Say(Lang.F("{0} 揍了你一拳", Name(from))); };
            hint = Ui.Rect(Screen, 0, 0, 224, 98, new Color(.08f, .07f, .11f, .88f), 0, 12, "KeyHint").rectTransform; hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(.5f, 0); hint.anchoredPosition = new Vector2(670, 19); Text Row(float y, string text) => Ui.Label(hint, text, 50, y, 168, 42, 21, FlowStyle.Cream, TextAnchor.MiddleCenter);
            var mouse = Ui.Rect(hint, 14, 9, 26, 36, FlowStyle.Cream, 0, 9, "Mouse").transform; Ui.Rect(mouse, 14, 2, 10, 15, FlowStyle.Lamp, 0, 4); Row(6, Lang.T("揍鼠标指着的人")); Ui.Rect(hint, 10, 54, 34, 34, FlowStyle.LampLight, 0, 6); Ui.Label(hint, "Q", 10, 54, 34, 34, 22, FlowStyle.Ink, TextAnchor.MiddleCenter); Row(50, Lang.T("按住抽烟"));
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
            foreach (var p in now.Purses) if (p.Peer != Me.Peer && smokes.TryGetValue(p.Peer, out var s)) s.Smoking = p.Smoking; bool on = now.Stage == PartyStage.Play; if (hint.gameObject.activeSelf != on) hint.gameObject.SetActive(on);
            Tags.End(); On.End(); first = false;
        }
        /// <summary>按着 Q 没有。自己的手马上动，不等房主回话；开着菜单就当松开了。</summary>
        void Puff()
        {
            bool on = !blocked && Now != null && Now.Stage != PartyStage.Wait && Keyboard.current != null && Keyboard.current.qKey.isPressed; if (on == puffing) return; puffing = smokes[Me.Peer].Smoking = on; Setup.Do(PartyHost.Smoke, on ? 1 : 0);
        }
        /// <summary>按了右键：揍鼠标指着的那位。</summary>
        void Swing()
        {
            var m = Mouse.current; if (blocked || Now == null || Now.Stage == PartyStage.Wait || m == null || !m.rightButton.wasPressedThisFrame) return; int who = Fight.At(Eyes.Camera.ScreenToViewportPoint(m.position.ReadValue())); if (who < 0) Setup.Say(Lang.T("把鼠标移到一位玩家身上，再按右键")); else Fight.Punch(Me.Peer, who);
        }
        public virtual void Step(float dt) { Puff(); Swing(); On.Step(dt); foreach (var b in bodies.Values) b.Step(dt); foreach (var s in smokes.Values) s.Step(dt); Fight.Step(dt); foreach (var s in smokes) if (Fight.Busy(s.Key)) s.Value.Follow(); Tags.Step(); Bar.Step(Now != null && Now.Stage == PartyStage.Play && Now.Table != null ? Now.Table.Left : 0); }
    }
}
