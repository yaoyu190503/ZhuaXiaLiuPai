using System.Linq;
using Paws.Core;
using Paws.App;
using Paws.App.Shots;
using Paws.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Paws.Games.Lastbell.Editor
{
    static class LastbellShots
    {
        [PawsShot("party_lastbell_ring")] static Camera Ring() => Make(Phase.Ring);
        [PawsShot("party_lastbell_catch")] static Camera Catch() => Make(Phase.Catch);
        [PawsShot("party_lastbell_pay")] static Camera Pay() => Make(Phase.Result);
        [PawsShot("party_lastbell_q")] static Camera Smoke() => Make(Phase.Play);

        [PawsShot("party_lastbell_tricks")] static Camera Tricks() => Make(Phase.Play,1);
        [PawsShot("party_lastbell_choose")] static Camera Choose() => Make(Phase.Play,2);

        static Camera Make(Phase phase,int pose=0)
        {
            PawsBootstrap.Register();
            var session = new TableSession { Game = "lastbell", SeatCount = 6, Place = "hotel" };
            string[] ids = { "fox","panda","otter","frog","cat","raccoon" };
            string[] names = { "Alex","Lea","Sam","Noah","Kim","Finn" };
            for (int i=0; i<6; i++)
                session.Players.Add(new SeatPlayer { Seat=i, Peer=i, AnimalId=ids[i], Name=names[i], IsLocal=i==0 });
            var setup = PartySetup.For(new GameObject("Table").transform, session);
            var room = new LastbellRoom(setup);
            var camera = room.Eyes.Camera;
            camera.aspect = 16f / 9;
            var scaler = room.Screen.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            room.Screen.GetComponent<Canvas>().scaleFactor = .8f;
            var host = new PartyHost(PartyGames.Find("lastbell"), session.Players,
                n => session.Players.First(p=>p.Peer==n),new System.Random(33).Next);
            foreach (var p in session.Players) host.Arrive(p.Peer);
            var t = (LastbellTable)host.Game.Table;
            for (int i=0; i<900; i++)
            {
                if (phase==t.Phase && (phase==Phase.Catch ? t.Actor!=0 :
                    phase==Phase.Result || phase==Phase.Ring || t.Actor==0)) break;
                if (t.Phase==Phase.Play)
                {
                    int c=t.Choice(t.Of(t.Actor));
                    if (c<0) host.Do(t.Actor,LastbellGame.Draw,0);
                    else host.Do(t.Actor,LastbellGame.Play,c);
                }
                else host.Tick(t.Left+.1f);
            }
            if (t.Phase!=phase) throw new System.Exception("Required phase not reached");
            if (phase==Phase.Ring && t.Actor!=0)
            {
                var other=t.Of(t.Actor);
                var own=t.Of(0);
                var keep=own.Cards.ToArray();
                own.Cards.Clear();
                own.Cards.AddRange(other.Cards);
                other.Cards.Clear();
                other.Cards.AddRange(keep);
                t.Turn=0;
            }
            var state=host.See(0);
            if (pose!=0)
            {
                var demo=(LastbellTable)state.Table;
                demo.Top=5;
                demo.Direction=-1;
                demo.Of(0).Cards.Clear();
                demo.Of(0).Cards.AddRange(new[]{14,6,7,8,36,37,20,30});
            }
            room.Show(state);
            for (int i=0; i<30; i++) room.Step(1f/30);
            if (pose==2)
            {
                room.Screen.GetComponentsInChildren<Button>().Single(b=>b.name=="LastbellCard6").onClick.Invoke();
                if (!room.Choosing) throw new System.Exception("Colour picker not showing");
                room.Step(1f/30);
            }
            if (phase==Phase.Play && pose==0)
            {
                host.Do(0,LastbellGame.Smoke,0);
                host.Do(3,LastbellGame.Smoke,0);
                room.Show(host.See(0));
                for (int i=0;i<60;i++) room.Step(1f/30);
            }
            return camera;
        }
    }
}
