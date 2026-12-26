using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Paws.Core;
using Paws.Flow;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>
    /// 牌桌上和大堂里的语音：把自己的小包交给 Link，把别人的小包分到各自的嘴边，再在右上角显示麦克风开没开、谁在说话。
    /// 联机时 Link 是 NetVoice，由房主转给大家；自己练习时是 ParrotLink：对面那位陪练会把你的话学一遍。
    /// </summary>
    public sealed class VoiceTable : MonoBehaviour
    {
        public readonly Dictionary<int, VoiceSpeaker> Speakers = new Dictionary<int, VoiceSpeaker>();
        /// <summary>学你说话的是哪个座位。</summary>
        public int ParrotSeat { get; private set; } = -1;
        IVoiceLink link; IVoice voice; ITalker mine; int me; readonly float[] pcm = new float[VoiceFormat.Frame]; Shape lamp, bar; Text text; float barWidth; RectTransform tag;
        /// <summary>谁在说话的头像和语音条。没有镜头时是 null。</summary>
        public VoiceRows Rows { get; private set; }
        /// <summary>有页面打开时不收 M 键，免得改名字时打个 m 就静音了。</summary>
        public bool InputBlocked;

        public static VoiceTable Create(Transform parent, TableSession session, List<ICharacterRig> rigs, List<SeatPlayer> players, ISeatCamera cam, IVoice voice, System.Func<int, string> nameOf = null)
        {
            var t = new GameObject("VoiceTable").AddComponent<VoiceTable>(); t.transform.SetParent(parent, false); t.Init(session, rigs, players, cam, voice, nameOf ?? (seat => players.First(p => p.Seat == seat).Name)); return t;
        }
        void Init(TableSession s, List<ICharacterRig> rigs, List<SeatPlayer> players, ISeatCamera cam, IVoice v, System.Func<int, string> nameOf)
        {
            me = s.LocalSeat; float best = 99; for (int i = 0; i < rigs.Count; i++)
            {
                int seat = players[i].Seat; if (seat == me) { mine = rigs[i].Root.GetComponentInChildren<ITalker>(true); continue; } Speakers[seat] = VoiceSpeaker.Create(rigs[i]); float off = Mathf.Abs((seat - me + s.SeatCount) % s.SeatCount - s.SeatCount * .5f); if (off < best) { best = off; ParrotSeat = seat; }
            }
            Use(s.Online ? new NetVoice(s.Wire) : (IVoiceLink)new ParrotLink { Seat = ParrotSeat }); if (cam != null) Hud(cam.Camera, players, nameOf); voice = v; if (voice != null) { voice.Packed += Out; voice.Want(this, true); } Refresh();
        }
        /// <summary>换一条传声音的路。</summary>
        public void Use(IVoiceLink to) { if (link != null) link.Got -= Receive; link = to; if (link != null) link.Got += Receive; }

        void Out(byte[] packet, int length) { packet[1] = (byte)me; link?.Send(packet, length); }
        /// <summary>收到一包。坏包、自己的、不在桌上的都不理。</summary>
        public void Receive(byte[] packet, int length) { if (VoiceCodec.Decode(packet, length, pcm, out int seat, out ushort order) && seat != me && Speakers.TryGetValue(seat, out var s)) s.Buffer.Push(order, pcm); }

        void Update()
        {
            if (link is ParrotLink p) p.On = GameSettings.Current.VoiceParrot && GameSettings.Current.Voice != 0; link?.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f)); if (voice != null && mine != null && voice.Talking) mine.Say(voice.Loud, voice.Bright);
            var k = Keyboard.current; if (k != null && !InputBlocked && k[Key.M].wasPressedThisFrame) Toggle(); Advance(Mathf.Min(Time.unscaledDeltaTime, .1f));
        }
        /// <summary>推进右上角的画面。截图和测试直接调用。</summary>
        public void Advance(float dt)
        {
            if (Rows != null) { Rows.Say(me, voice != null && voice.Talking, voice != null ? voice.Loud : 0, dt); foreach (var s in Speakers) Rows.Say(s.Key, s.Value.Buffer.Playing, s.Value.Buffer.Loud, dt); Rows.Refresh(dt); }
            Refresh();
        }
        /// <summary>M 键：语音关着就打开，开着就静音或恢复。</summary>
        public void Toggle() { if (GameSettings.Current.Voice == 0) { GameSettings.Current.Voice = 1; if (voice != null) voice.Muted = false; GameSettings.Apply(GameSettings.Current); } else if (voice != null) voice.Muted = !voice.Muted; }

        // ---- 右上角的小牌，在“Esc 菜单”下面 ----
        void Hud(Camera c, List<SeatPlayer> players, System.Func<int, string> nameOf)
        {
            var g = new GameObject("VoiceHud", typeof(RectTransform)); g.transform.SetParent(transform, false); var v = g.AddComponent<Canvas>(); v.renderMode = RenderMode.ScreenSpaceCamera; v.worldCamera = c; v.planeDistance = Mathf.Max(c.nearClipPlane * 1.5f, .055f); v.sortingOrder = 19;
            var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(FlowStyle.W, FlowStyle.H); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            const float w = 250; var r = tag = Ui.Rect(g.transform, 0, 0, w, 42, new Color(.08f, .07f, .11f, .86f), 0, 6, "Voice").rectTransform; r.anchorMin = r.anchorMax = r.pivot = Vector2.one; r.anchoredPosition = new Vector2(-20, -62);
            lamp = Ui.Oval(r, 13, 14, 13, 13, FlowStyle.Lamp, 0, "Lamp"); text = Ui.Label(r, "", 36, 1, w - 44, 34, 19, FlowStyle.Cream); barWidth = w - 20; Ui.Rect(r, 10, 36, barWidth, 3, FlowStyle.Dusk, 0, 0, "Track"); bar = Ui.Rect(r, 10, 36, barWidth, 3, FlowStyle.Lamp, 0, 0, "Level"); bar.Rough = 0; var b = bar.rectTransform; b.pivot = new Vector2(0, .5f); b.anchoredPosition = new Vector2(10, b.anchoredPosition.y); Rows = new VoiceRows(g.transform, players, me, nameOf);
        }
        void Refresh()
        {
            if (text == null) return; bool free = !Rows.Mine; if (tag.gameObject.activeSelf != free) tag.gameObject.SetActive(free); int mode = GameSettings.Current.Voice; bool on = mode != 0 && voice != null && voice.Live && !voice.Muted, talk = on && voice.Talking;
            string say = mode == 0 ? Lang.T("语音关着　按 M 打开") : voice == null ? Lang.T("语音不可用") : voice.Problem != null ? (voice.Problem.Length > (Lang.Latin ? 26 : 10) ? Lang.T("麦克风没声音　看设置") : voice.Problem) : voice.Muted ? Lang.T("已静音　按 M 恢复") : mode == 2 ? Lang.T("按住 T 说话　M 静音") : Lang.T("麦克风开着　M 静音");
            if (text.text != say) text.text = say; var c = talk ? FlowStyle.LampLight : on ? FlowStyle.Lamp : FlowStyle.Brick; if (mode == 0) c = FlowStyle.CreamDim; if (lamp.color != c) lamp.color = c; bar.rectTransform.localScale = new Vector3(on ? Mathf.Max(.001f, voice.Loud) : .001f, 1, 1);
        }
        void OnDestroy() { Use(null); if (voice != null) { voice.Packed -= Out; voice.Want(this, false); } }
    }
}
