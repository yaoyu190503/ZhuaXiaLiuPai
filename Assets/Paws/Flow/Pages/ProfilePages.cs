using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>选动物。左边是 3D 预览，右边是卡片，二十只一页看完。再多才分页。</summary>
    public sealed class AnimalPage : Page
    {
        const int PerPage = 21, Columns = 7;
        readonly IReadOnlyList<AnimalRecord> list; readonly string confirm; readonly Action<string> done; readonly Action back; readonly AnimalLook look;
        string picked; int page; RectTransform grid; Text name, trait, pageText; PawsButton prev, next, ok;

        public AnimalPage(IReadOnlyList<AnimalRecord> all, string current, string confirmText, Action<string> onDone, Action onBack, AnimalLook wearing = null) { look = wearing; list = all; picked = current; confirm = confirmText; done = onDone; back = onBack; }

        public override void Build()
        {
            Scene(FlowStyle.Plum, 900, 112, -15, 1.05f, 742); Header("挑一只动物", "换装");
            var big = Ui.Card(Root, 60, 150, 430, 584, FlowStyle.Green, "Preview"); Preview = new AnimalPreview(big, 3, 3, 400, 398, FlowStyle.Green); Ui.Rect(big, 0, 400, 406, 160, FlowStyle.Wood, 5, 6);
            name = Ui.Label(big, "", 28, 410, 210, 62, 42, FlowStyle.Cream); Ui.Label(big, "拖动可以转身", 236, 424, 146, 36, 18, FlowStyle.CreamDim, TextAnchor.MiddleRight, false); trait = Ui.Para(big, "", 28, 476, 350, 70, 24, FlowStyle.CreamDim);
            grid = Ui.Box(Root, "Grid", 526, 150, 1024, 584);
            prev = Ui.Button(Root, "上一页", 526, 762, 140, 62, Look.Night, () => Turn(-1), 24); pageText = Ui.Label(Root, "", 676, 762, 150, 62, 24, FlowStyle.Cream, TextAnchor.MiddleCenter); next = Ui.Button(Root, "下一页", 836, 762, 140, 62, Look.Night, () => Turn(1), 24);
            Ui.Button(Root, "随机", 1016, 762, 140, 62, Look.Cream, Random, 25); ok = Ui.Button(Root, confirm, 1186, 750, 360, 80, Look.Lamp, () => done(picked), 32, "Ok"); First = ok;
            int at = Math.Max(0, list.ToList().FindIndex(a => a.Id == picked)); if (!list[at].ModelReady) at = Math.Max(0, list.ToList().FindIndex(a => a.ModelReady)); picked = list[at].Id; page = at / PerPage; Refresh();
        }

        int Pages => Mathf.Max(1, (list.Count + PerPage - 1) / PerPage);
        void Turn(int d) { page = Mathf.Clamp(page + d, 0, Pages - 1); Refresh(); }
        void Random() { var free = list.Where(a => a.ModelReady && a.Id != picked).ToList(); if (free.Count == 0) return; picked = free[UnityEngine.Random.Range(0, free.Count)].Id; page = list.ToList().FindIndex(a => a.Id == picked) / PerPage; Refresh(); }
        void Pick(string id) { picked = id; Refresh(); foreach (var b in grid.GetComponentsInChildren<PawsButton>()) if (b.name == "Animal_" + id && PawsButton.KeyboardMode) b.Select(); }

        void Refresh()
        {
            Ui.Clear(grid); float w = 134, h = 184, gx = 14, gy = 16;
            for (int i = 0; i < PerPage; i++)
            {
                int k = page * PerPage + i; if (k >= list.Count) break; var a = list[k]; float x = i % Columns * (w + gx), y = i / Columns * (h + gy);
                var b = Ui.Button(grid, null, x, y, w, h, Look.Card, () => Pick(a.Id), 24, "Animal_" + a.Id); bool sel = a.Id == picked; b.interactable = a.ModelReady; b.Chosen = sel;
                Ui.Rect(b.Body, 8, 8, w - 16, 128, !a.ModelReady ? FlowStyle.NightDeep : sel ? FlowStyle.Brick : Tint(k), 4, 7); AnimalPortrait.Draw(b.Body, a, 19, 26, 96, !a.ModelReady);
                Ui.Badge(b.Body, a.Number.ToString(), 11, 11, 34, a.Number % 2 == 1, 16); Ui.Label(b.Body, a.DisplayName, 4, 138, w - 8, 40, 24, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }
            pageText.text = (page + 1) + " / " + Pages; prev.interactable = page > 0; next.interactable = page < Pages - 1; prev.Repaint(); next.Repaint(); bool many = Pages > 1; prev.gameObject.SetActive(many); next.gameObject.SetActive(many); pageText.gameObject.SetActive(many);
            var p = list.First(a => a.Id == picked); name.text = p.DisplayName; trait.text = p.Trait; if (Preview.AnimalId != p.Id) Preview.Show(p, look);
        }
        static Color Tint(int k) { switch (k % 4) { case 0: return FlowStyle.Night; case 1: return FlowStyle.Green; case 2: return FlowStyle.Dusk; default: return FlowStyle.BackBlue; } }
        public override void GoBack() => back();
    }

    /// <summary>个人资料：改名、换动物、随机、自定义角色。从主菜单和候场都能进。</summary>
    public sealed class ProfilePage : Page
    {
        readonly bool inRoom; string draftName, draftAnimal; AnimalLook draftLook; NameField name;
        public ProfilePage(bool fromRoom = false, string nameDraft = null, string animalDraft = null, AnimalLook lookDraft = null) { inRoom = fromRoom; draftName = nameDraft; draftAnimal = animalDraft; draftLook = lookDraft; }
        /// <summary>换一只动物时，帽子和衣服留着，毛色和五官回到新动物自己的。</summary>
        public static AnimalLook Moved(AnimalLook l) { l = AnimalLook.Clean(l); l.Fur = l.Light = ""; l.Eyes = l.Nose = l.Ears = 1; return l; }

        public override void Build()
        {
            draftName ??= App.Me.Name; draftAnimal ??= App.Me.AnimalId; draftLook ??= AnimalLook.Clean(App.Me.Look); var a = AnimalCatalog.Find(draftAnimal);
            Scene(FlowStyle.Dusk, 860, 128, -18, 1.1f, 760); Header("个人资料", "常客");
            var card = Ui.Card(Root, 150, 170, 440, 600, FlowStyle.Green, "Preview"); Preview = new AnimalPreview(card, 3, 3, 410, 428, FlowStyle.Green); Preview.Show(a, draftLook); Ui.Badge(card, a.Number.ToString(), 16, 14, 66, true, 30); Ui.Rect(card, 0, 430, 416, 146, FlowStyle.Wood, 5, 6); Ui.Label(card, a.DisplayName, 30, 442, 350, 58, 40, FlowStyle.Cream); Ui.Para(card, a.Trait, 30, 504, 350, 54, 23, FlowStyle.CreamDim);
            var form = Ui.Card(Root, 660, 170, 790, 440, FlowStyle.NightDeep, "Form"); Ui.Label(form, "昵称", 44, 24, 300, 42, 27, FlowStyle.Cream); name = new NameField(form, draftName, 44, 74, 678, Save); First = name.Field; name.Field.onValueChanged.AddListener(v => draftName = v);
            Ui.Label(form, "动物", 44, 216, 300, 42, 27, FlowStyle.Cream); Ui.Button(form, "换一只", 44, 266, 215, 74, Look.Cream, Swap, 27); Ui.Button(form, "随机一只", 275, 266, 215, 74, Look.Cream, Random, 27); Ui.Button(form, "自定义角色", 506, 266, 216, 74, Look.Lamp, Dress, 27);
            Ui.Label(form, inRoom ? "正在候场，改好后要重新点准备。" : "名字和动物只存在这台电脑上。", 44, 354, 678, 40, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            Ui.Button(Root, inRoom ? "保存，回到候场" : "保存", 660, 650, 790, 86, Look.Lamp, Save, 33, "Save");
        }
        void Swap() { string n = draftName; App.Show(new AnimalPage(AnimalCatalog.All, draftAnimal, "换成它", id => App.Show(new ProfilePage(inRoom, n, id, id == draftAnimal ? draftLook : Moved(draftLook))), () => App.Show(new ProfilePage(inRoom, n, draftAnimal, draftLook)), Moved(draftLook))); }
        void Dress() { string n = draftName; App.Show(new MakeoverPage(draftAnimal, draftLook, n, "就这样", (l, called) => App.Show(new ProfilePage(inRoom, called, draftAnimal, l)), () => App.Show(new ProfilePage(inRoom, n, draftAnimal, draftLook)))); }
        void Random() { var free = AnimalCatalog.All.Where(a => a.ModelReady && a.Id != draftAnimal).ToList(); if (free.Count > 0) App.Show(new ProfilePage(inRoom, draftName, free[UnityEngine.Random.Range(0, free.Count)].Id, Moved(draftLook))); }
        void Save()
        {
            string n = name.Accept(); if (n == null) { App.Toast(name.Check.Message); return; }
            App.Me.Name = n; App.Me.AnimalId = draftAnimal; App.Me.Look = draftLook; App.SaveProfile(); if (inRoom) App.Rooms.ChangeProfile(n, draftAnimal, draftLook); Leave(); if (App.Store.Warning == "") App.Toast("改好了");
        }
        void Leave() { if (inRoom && App.Rooms.Room != null) App.Show(new LobbyPage()); else App.Show(new MenuPage()); }
        public override void GoBack() => Leave();
    }
}
