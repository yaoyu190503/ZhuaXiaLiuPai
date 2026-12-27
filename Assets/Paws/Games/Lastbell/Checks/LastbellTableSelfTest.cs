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

namespace Paws.Games.Lastbell
{
    // 开发包专项检查。沿用 FlowRunner 的 SelfTest 隔离存档和本机房间。
    public sealed class LastbellTableSelfTest : MonoBehaviour
    {
        FlowApp app;
        Keyboard keys;
        int errors;
        string step;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args=System.Environment.GetCommandLineArgs();
            int i=System.Array.IndexOf(args,"-lastbellTableSelfTest");
            if (i<0 || i+1>=args.Length) return;
            var go=new GameObject("LastbellCheck");
            DontDestroyOnLoad(go);
            go.AddComponent<LastbellTableSelfTest>();
        }

        void Mark(string s) { step=s; Debug.Log("LastbellCheck "+s); }
        IEnumerator Start()
        {
            Application.runInBackground=true;
            Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception || t==LogType.Error || t==LogType.Assert) errors++;};
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var device in InputSystem.devices.Where(d=>d is Keyboard || d is Mouse).ToArray())
                InputSystem.DisableDevice(device);
            keys=InputSystem.AddDevice<Keyboard>("LastbellKeys");
            keys.MakeCurrent();
            app=FlowRunner.Ensure();
            StartCoroutine(Walk());
            yield return new WaitForSecondsRealtime(650);
            Debug.LogError("LastbellCheck timeout "+step);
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
            yield return Click("Game_lastbell");
            yield return Click("Seats2");
            yield return Click("Go");
            Mark("loading");
            while(!app.AtParty || app.Rooms.Party?.Stage!=PartyStage.Play) yield return null;
            var scene=FindFirstObjectByType<PartyScene>();
            var room=(LastbellRoom)scene.Room;
            var puff=room.Body(app.Rooms.Room.Me.Peer).Rig.Root.GetComponent<PartySmoke>();
            int last=0, plays=0, colours=0, draws=0, rings=0, catches=0;
            int me=app.Rooms.Room.Me.Peer;
            bool smoke=false;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Q));
            yield return new WaitForSecondsRealtime(2.2f);
            bool held=puff.Smoking && app.Rooms.Party.Purses.First(p=>p.Peer==me).Smoking;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return new WaitForSecondsRealtime(.3f);
            smoke=puff.Puffs>0;
            yield return new WaitForSecondsRealtime(.5f);
            if (!held || puff.Busy || app.Rooms.Party.Purses.Any(p=>p.Smoking)) Debug.LogError("Q failed "+held);
            yield return PartyCheck.Punch(scene);
            if (PartyCheck.Ok) Mark("right click punch passed"); else Debug.LogError("Punch failed");
            while(!app.AtHall)
            {
                if (scene!=null && scene.Failed!=null) { Debug.LogError(scene.Failed); Application.Quit(2); yield break; }
                if (app.Rooms.Party?.Table is LastbellTable t && app.Rooms.Party.Stage==PartyStage.Play)
                {
                    if (last!=t.Round) Mark("round "+(last=t.Round));
                    smoke|=puff.Puffs>0;
                    if (room.Choosing) { yield return Tap(Key.Digit2); colours++; }
                    else if (t.Phase==Phase.Play && t.Actor==me)
                    {
                        bool play=t.Of(me).Cards.Any(t.Fits);
                        yield return Tap(play?Key.Digit1:Key.E);
                        if (play) plays++; else draws++;
                    }
                    else if (t.Phase==Phase.Ring && t.Actor==me) { yield return Tap(Key.F); rings++; }
                    else if (t.Phase==Phase.Catch && t.Actor!=me) { yield return Tap(Key.R); catches++; }
                }
                yield return new WaitForSecondsRealtime(.18f);
            }
            Mark("returned to hall, rounds="+last+" plays="+plays+" draws="+draws+
                " colours="+colours+" F="+rings+" R="+catches+" smoke="+smoke+" chips="+app.Rooms.Room.Me.Chips+" errors="+errors);
            Application.Quit(errors==0 && plays>0 && smoke && last==3 ? 0 : 1);
        }
    }
}
#endif
