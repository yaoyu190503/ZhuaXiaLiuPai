using System;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>语音聊天的设置和试麦：右边是自己的动物，对着麦克风说话，它的嘴跟着动。</summary>
    public sealed class VoicePage : Page
    {
        readonly Action back; public VoicePage(Action onBack) { back = onBack; }
        static GameSettings S => GameSettings.Current; bool dirty; Text state; RectTransform level; Text micName; float slow;
        const float BarWidth = 560;
        public override void Build()
        {
            Scene(FlowStyle.Dusk, 1180, 110, -8, .95f, 806); Header(Lang.T("语音聊天"), Lang.T("开嗓")); var l = Ui.Card(Root, 60, 142, 730, 640, FlowStyle.NightDeep, "Left"); var r = Ui.Card(Root, 810, 142, 730, 640, FlowStyle.NightDeep, "Right");
            Name(l, 0, Lang.T("语音")); Pick(l, 0, new[] { Lang.T("关"), Lang.T("一直开"), Lang.T("按住 T") }, S.Voice, i => { S.Voice = i; if (PawsFactories.Voice != null) PawsFactories.Voice.Muted = false; }, "Mode");
            Name(l, 1, Lang.T("麦克风")); Ui.Button(l, "◀", 246, 146, 60, 60, Look.Cream, () => Turn(-1), 24, "MicPrev"); Ui.Rect(l, 316, 146, 278, 60, FlowStyle.Dusk, 4, 7); micName = Ui.Label(l, "", 324, 148, 262, 56, 21, FlowStyle.Cream, TextAnchor.MiddleCenter); Ui.Button(l, "▶", 604, 146, 60, 60, Look.Cream, () => Turn(1), 24, "MicNext");
            Name(l, 2, Lang.T("别人的声音")); string Percent(float v) => v <= 0 ? Lang.T("静音") : Mathf.RoundToInt(v * 100) + "%"; var t = Ui.Label(l, Percent(S.VoiceVolume), 566, 246, 100, 60, 24, FlowStyle.Cream, TextAnchor.MiddleRight); Ui.Slide(l, 258, 254, 290, 44, 0, 1, S.VoiceVolume, v => { S.VoiceVolume = v; t.text = Percent(v); dirty = true; });
            Name(l, 3, Lang.T("陪练学舌")); Pick(l, 3, new[] { Lang.T("关"), Lang.T("开") }, S.VoiceParrot ? 1 : 0, i => S.VoiceParrot = i == 1, "Parrot");
            Ui.Para(l, (App.Rooms.IsOnline ? Lang.T("联机时，同桌的人都听得到你。") : Lang.T("现在还没联机，别人听不到你。")) + "\n" + Lang.T("自己练习时打开“陪练学舌”，对面那位会把你的话学一遍。\n在牌桌上按 M 可以随时静音。戴耳机声音最干净。"), 34, 456, 640, 140, 23, FlowStyle.CreamDim);
            Preview = new AnimalPreview(r, 3, 3, 700, 452, FlowStyle.Night); Preview.Show(AnimalCatalog.Find(App.Me.AnimalId), App.Me.Look); Preview.Focus(true); Preview.Talks = true; Ui.Rect(r, 0, 452, 706, 164, FlowStyle.Wood, 5, 6);
            state = Ui.Label(r, "", 30, 462, 646, 60, 25, FlowStyle.Cream, TextAnchor.MiddleCenter); Ui.Rect(r, (706 - BarWidth) / 2, 540, BarWidth, 26, FlowStyle.Dusk, 4, 6, "Track"); var bar = Ui.Rect(r, (706 - BarWidth) / 2 + 4, 544, BarWidth - 8, 18, FlowStyle.LampLight, 0, 0, "Level"); bar.Rough = 0; level = bar.rectTransform; level.pivot = new Vector2(0, .5f); level.anchoredPosition = new Vector2((706 - BarWidth) / 2 + 4, level.anchoredPosition.y); Refresh();
        }
        void Name(Transform p, int row, string name) => Ui.Label(p, name, 34, 54 + row * 100, 210, 44, 27, FlowStyle.Cream);
        void Pick(Transform p, int row, string[] opts, int cur, Action<int> set, string name)
        {
            float w = (418 - (opts.Length - 1) * 12) / opts.Length; var made = new PawsButton[opts.Length];
            for (int i = 0; i < opts.Length; i++) { int k = i; made[i] = Ui.Button(p, opts[i], 246 + i * (w + 12), 46 + row * 100, w, 60, Look.Night, () => { set(k); foreach (var b in made) if (b != null) b.Chosen = b == made[k]; App.SaveSettings(); Refresh(); }, 25, name + i); made[i].Chosen = i == cur; if (row == 0 && i == cur) First = made[i]; }
        }
        /// <summary>第 0 个是跟着 Windows 走，后面是找到的每一个。</summary>
        void Turn(int step)
        {
            var all = PawsFactories.Voice != null ? PawsFactories.Voice.Mics : new string[0]; int at = Array.IndexOf(all, S.Mic) + 1; at = (at + step + all.Length + 1) % (all.Length + 1); S.Mic = at == 0 ? "" : all[at - 1]; App.SaveSettings(); Refresh();
        }
        void Refresh()
        {
            var v = PawsFactories.Voice; string n = S.Mic == "" ? Lang.T("跟 Windows 一样") : S.Mic; micName.text = n.Length > 20 ? n.Substring(0, 19) + "…" : n;
            state.text = v == null ? Lang.T("这里用不了麦克风") : S.Voice == 0 ? Lang.T("左边打开语音，对着麦克风说句话试试") : v.Problem ?? (!v.Live ? Lang.T("正在打开麦克风…") : v.Talking ? Lang.T("听到你了") : S.Voice == 2 ? Lang.T("按住 T 说句话试试") : Lang.T("说句话试试"));
            float loud = v != null && v.Live ? v.Loud : 0; slow = Mathf.Max(loud, slow - Time.deltaTime * 2.5f); level.localScale = new Vector3(Mathf.Max(.001f, slow), 1, 1);
        }
        public override void Tick(float dt) { Refresh(); if (dirty && (UnityEngine.InputSystem.Mouse.current == null || !UnityEngine.InputSystem.Mouse.current.leftButton.isPressed)) { dirty = false; App.SaveSettings(); } }
        public override void Closed() { if (dirty) { dirty = false; App.SaveSettings(); } }
        public override void GoBack() => back();
    }
}
