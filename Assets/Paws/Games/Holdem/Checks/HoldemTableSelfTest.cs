#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using System.Linq;
using Paws.Core;
using Paws.App;
using Paws.Flow;
using Paws.Party;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Paws.Games.Holdem
{
    // 开发包专项检查。沿用 FlowRunner 的 SelfTest 隔离存档和本机房间。
    public sealed class HoldemTableSelfTest : MonoBehaviour
    {
        FlowApp app;
        Keyboard keys;
        int errors;
        string step;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args=System.Environment.GetCommandLineArgs();
            int i=System.Array.IndexOf(args,"-holdemTableSelfTest");
            if (i<0 || i+1>=args.Length) return;
            var go=new GameObject("HoldemCheck");
            DontDestroyOnLoad(go);
            go.AddComponent<HoldemTableSelfTest>();
        }

        void Mark(string s) { step=s; Debug.Log("HoldemCheck "+s); }
        IEnumerator Start()
        {
            Application.runInBackground=true;
            Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception || t==LogType.Error || t==LogType.Assert) errors++;};
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var device in InputSystem.devices.Where(d=>d is Keyboard || d is Mouse).ToArray())
                InputSystem.DisableDevice(device);
            keys=InputSystem.AddDevice<Keyboard>("HoldemKeys");
            keys.MakeCurrent();
            app=FlowRunner.Ensure();
            StartCoroutine(Walk());
            yield return new WaitForSecondsRealtime(240);
            Debug.LogError("HoldemCheck timeout "+step);
            Application.Quit(3);
        }

        IEnumerator Click(string id)
        {
            Mark(id);
            yield return null;
            Button b=null;
            while(b==null)
            {
                b=app.PageLayer.GetComponentsInChildren<Button>().FirstOrDefault(x=>x.name==id && x.IsInteractable());
                yield return null;
            }
            b.onClick.Invoke();
            yield return null;
        }

        IEnumerator Tap(Key k)
        {
            InputSystem.QueueStateEvent(keys,new KeyboardState(k));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return null;
        }

        IEnumerator Walk()
        {
            Mark("boot");
            app.BootReady();
            while(app.Page==null) yield return null;
            app.Me.Name="Alex";
            app.Me.AnimalId="fox";
            app.Show(new MenuPage());
            yield return Click("Btn_"+Lang.T("开一局"));
            yield return Click("Seats4");
            yield return Click("Go");
            while(!app.AtHall || app.Page!=null) yield return null;
            Mark("hall");
            yield return new WaitForSecondsRealtime(.8f);
            yield return Tap(Key.G);
            yield return Click("Game_holdem");
            yield return Click("Seats2");
            yield return Click("Go");
            Mark("loading");
            while(!app.AtParty || app.Rooms.Party?.Stage!=PartyStage.Play) yield return null;
            var scene=FindFirstObjectByType<PartyScene>();
            var room=(HoldemRoom)scene.Room;
            var puff=room.Body(app.Rooms.Room.Me.Peer).Rig.Root.GetComponent<PartySmoke>();
            int last=0;
            bool fired=false, smoke=false, full=false;
            while(!app.AtHall)
            {
                if (scene!=null && scene.Failed!=null) { Debug.LogError(scene.Failed); Application.Quit(2); yield break; }
                if (app.Rooms.Party?.Table is HoldemTable t && app.Rooms.Party.Stage==PartyStage.Play)
                {
                    if (last!=t.Hand) Mark("hand "+(last=t.Hand));
                    full|=t.Board.Count==5;
                    smoke|=puff.Puffs>0;
                    if (t.Actor==app.Rooms.Room.Me.Peer)
                    {
                        if (!fired && room.Bar.Press('3'))
                        {
                            fired=true;
                            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Q));
                            yield return new WaitForSecondsRealtime(2.2f);
                            bool held=puff.Smoking && app.Rooms.Party.Purses.First(p=>p.Peer==app.Rooms.Room.Me.Peer).Smoking;
                            InputSystem.QueueStateEvent(keys,new KeyboardState());
                            yield return new WaitForSecondsRealtime(.3f);
                            smoke|=puff.Puffs>0;
                            yield return new WaitForSecondsRealtime(.5f);
                            bool down=!puff.Busy && !app.Rooms.Party.Purses.Any(p=>p.Smoking);
                            if (!held || !down || !room.Bar.Press('C')) Debug.LogError("Q / C failed "+held+down);
                            else Mark("Q held while raising, released, C passed");
                            yield return PartyCheck.Punch(scene);
                            if (PartyCheck.Ok) Mark("right click punch passed"); else Debug.LogError("Punch failed");
                        }
                        if (!room.Bar.Press('1')) room.Bar.Press('E');
                    }
                }
                yield return new WaitForSecondsRealtime(.1f);
            }
            Mark("returned to hall, hands="+last+" smoke="+smoke+" river="+full+" errors="+errors);
            Application.Quit(errors==0 && fired && smoke && last==5 && full ? 0 : 1);
        }
    }
}
#endif
