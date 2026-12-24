using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    public static class PawsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Register()
        {
            Paws.World.WorldModule.Register(); Paws.Characters.CharactersModule.Register();
            Paws.Hands.HandsModule.Register(); Paws.Flow.FlowModule.Register();
        }
    }

    /// <summary>启动场景。</summary>
    public sealed class BootScene : MonoBehaviour
    {
        void Start() { if (PawsFactories.StartFlow != null) PawsFactories.StartFlow(); else SceneManager.LoadScene(PawsScenes.Table); }
    }

    /// <summary>牌桌场景：按开局信息摆桌子、请动物入座、装上双手和镜头。</summary>
    public sealed class TableScene : MonoBehaviour
    {
        public bool Lab;
        public ITableView Table { get; private set; }
        public readonly List<ICharacterRig> Rigs = new List<ICharacterRig>();
        public readonly List<IHandsDriver> Hands = new List<IHandsDriver>();
        public ISeatCamera Cam { get; private set; }
        TableSession session; float began;

        void Start()
        {
            session = (!Lab ? TableSession.Current : null) ?? TableSession.Default(); began = Time.time; Build();
            if (!Lab && PawsFactories.TableMenu != null) PawsFactories.TableMenu(Result, Block);
        }

        public void Build(TableSession s = null)
        {
            if (s != null) session = s;
            Table = PawsFactories.Table(transform, session.SeatCount);
            var deck = Shuffled(session.Seed);
            foreach (var p in session.Players.OrderBy(x => x.Seat))
            {
                var rig = PawsFactories.Characters.Create(p.AnimalId, Table.SeatRoot(p.Seat), p.Seat); Rigs.Add(rig); Table.SetNamePlate(p.Seat, p.Name);
                bool me = p.Seat == session.LocalSeat; rig.SetFirstPerson(me);
                if (me) Cam = PawsFactories.SeatCamera != null ? PawsFactories.SeatCamera(rig) : FallbackCamera.Create(rig);
            }
            for (int i = 0; i < Rigs.Count; i++)
            {
                var cards = deck.GetRange(i * HandTiming.StartingCards, HandTiming.StartingCards);
                if (PawsFactories.Hands != null) Hands.Add(PawsFactories.Hands(new HandsSetup { Rig = Rigs[i], Table = Table, Seat = i, IsLocal = i == session.LocalSeat, Cards = cards, Camera = i == session.LocalSeat ? Cam.Camera : null }));
            }
        }

        static List<CardItem> Shuffled(int seed)
        {
            var d = CardCatalog.BuildDeck(); var r = new System.Random(seed);
            for (int i = d.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (d[i], d[j]) = (d[j], d[i]); }
            return d;
        }
        TableResult Result() { var h = Hands.FirstOrDefault(x => x.Setup.IsLocal); var r = h != null ? h.Stats() : new TableResult(); r.Seconds = Time.time - began; return r; }
        void Block(bool on) { foreach (var h in Hands) if (h.Setup.IsLocal) h.InputBlocked = on; if (Cam != null) Cam.InputBlocked = on; }
    }

    sealed class FallbackCamera : ISeatCamera
    {
        public Camera Camera { get; private set; } public bool InputBlocked { get; set; }
        public void Recenter() { }
        public void SitAt(ICharacterRig rig) { Camera.transform.SetParent(rig.Anchor(RigAnchor.Eye), false); Camera.transform.localRotation = Quaternion.Euler(14, 0, 0); }
        public static ISeatCamera Create(ICharacterRig rig)
        {
            var c = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); c.gameObject.AddComponent<AudioListener>(); c.fieldOfView = 62; c.nearClipPlane = .03f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f);
            var f = new FallbackCamera { Camera = c }; f.SitAt(rig); return f;
        }
    }
}
