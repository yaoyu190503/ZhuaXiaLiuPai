using System.Linq;
using Paws.Core;
using Paws.App;
using Paws.App.Shots;
using Paws.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Paws.Games.Holdem.Editor
{
    // 六人全程跟注，停在常规截图不一定能拍到的局面。
    static class HoldemShots
    {
        [PawsShot("party_holdem_raise")] static Camera Raise() => Make(3, '3');
        [PawsShot("party_holdem_allin")] static Camera AllIn() => Make(5, '4');
        [PawsShot("party_holdem_show")] static Camera Show() => Make(5, ' ');

        [PawsShot("party_holdem_smoke")] static Camera Smoke() => Make(5,'3',3);
        [PawsShot("party_holdem_q")] static Camera OwnSmoke() => Make(3,'3',0);

        static Camera Make(int board, char button, int smoker = -1)
        {
            PawsBootstrap.Register();
            var session = new TableSession { Game = "holdem", SeatCount = 6, Place = "hotel" };
            string[] ids = { "fox","panda","otter","frog","cat","raccoon" };
            string[] names = { "Alex","Lea","Sam","Noah","Kim","Finn" };
            for (int i=0; i<6; i++)
                session.Players.Add(new SeatPlayer { Seat=i, Peer=i, AnimalId=ids[i], Name=names[i], IsLocal=i==0 });
            var setup = PartySetup.For(new GameObject("Table").transform, session);
            var room = new HoldemRoom(setup);
            var camera = room.Eyes.Camera;
            camera.aspect = 16f / 9;
            var scaler = room.Screen.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            room.Screen.GetComponent<Canvas>().scaleFactor = .8f;
            var host = new PartyHost(PartyGames.Find("holdem"), session.Players,
                n => session.Players.First(p=>p.Peer==n),new System.Random(33).Next);
            foreach (var p in session.Players) host.Arrive(p.Peer);
            var t = (HoldemTable)host.Game.Table;
            for (int i=0; i<100 && t.Stage != Phase.Show; i++)
            {
                if (t.Stage != Phase.Act) host.Tick(t.Left+.1f);
                else if (t.Actor == 0 && t.Board.Count == board && button != ' ') break;
                else host.Do(t.Actor,HoldemGame.Match,0);
            }
            room.Show(host.See(0));
            if (button != ' ' && !room.Bar.Press(button)) throw new System.Exception("Bet controls unavailable");
            for (int i=0; i<60; i++) room.Step(1f/30);
            if (smoker>=0)
            {
                if (!host.Do(smoker,PartyHost.Smoke,1)) throw new System.Exception("Smoke rejected");
                room.Show(host.See(0));
                if (smoker==0) room.Smoke(0).Smoking=true;
                for (int i=0;i<(smoker==0?48:80);i++) room.Step(1f/30);
                if (!room.Screen.Find("RaiseSlider").gameObject.activeSelf) throw new System.Exception("Raise cancelled");
            }
            return camera;
        }
    }
}
