#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Paws.Party;

namespace Paws.App
{
    /// <summary>小游戏的自动检查里都用得上的几步。</summary>
    public static class PartyCheck
    {
        /// <summary>用一只假鼠标指着对面第一位，按右键揍一拳，看他脸上青了没有。结果写在 Ok 里。</summary>
        public static bool Ok { get; private set; }
        public static IEnumerator Punch(PartyScene scene)
        {
            Ok = false; var room = (PartyRoom)scene.Room; int me = scene.Setup.Me.Peer, foe = scene.Setup.People.OrderBy(p => Mathf.Abs((p.Seat - scene.Setup.Me.Seat + scene.Setup.Session.SeatCount) % scene.Setup.Session.SeatCount - scene.Setup.Session.SeatCount * .5f)).First(p => p.Peer != me).Peer; var eye = room.Eyes.Camera; var root = room.Body(foe).Rig.Root;
            var mouse = InputSystem.AddDevice<Mouse>("CheckMouse"); mouse.MakeCurrent(); Vector2 At() => eye.WorldToScreenPoint(root.TransformPoint(new Vector3(0, 1.13f, .04f))); void Put(bool down) { var m = new MouseState { position = At() }; InputSystem.QueueStateEvent(mouse, down ? m.WithButton(MouseButton.Right) : m); }
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime) { Put(false); yield return null; } int n = room.Fight.Hits; Put(true); yield return null; Put(false); for (float t = 0; t < 1.2f && !(room.Fight.Hits > n && room.Fight.Blue(foe) > 0); t += Time.unscaledDeltaTime) yield return null; Ok = room.Fight.Blue(foe) > 0;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width, Screen.height) * .5f }); yield return new WaitForSecondsRealtime(Back); Ok &= !room.Fight.Busy(me);
        }
        /// <summary>打中以后，手收回来还要多久。</summary>
        const float Back = 1;
    }
}
#endif
