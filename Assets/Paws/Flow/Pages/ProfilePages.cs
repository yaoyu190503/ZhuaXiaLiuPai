using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>选动物。左边大图的位置留给动物组的 3D 预览，右边是卡片，每页 10 张。</summary>
    public sealed class AnimalPage : Page
    {
        const int PerPage = 10, Columns = 5;
        readonly IReadOnlyList<AnimalRecord> list; readonly string confirm; readonly Action<string> done; readonly Action back;
        string picked; int page; RectTransform grid; Text name, trait, pageText; PawsButton prev, next, ok;
        /// <summary>3D 预览放这里：清空它的子物体，放一张 RawImage 就行。</summary>
        public RectTransform PreviewSlot { get; private set; }

        public AnimalPage(IReadOnlyList<AnimalRecord> all, string current, string confirmText, Action<string> onDone, Action onBack) { list = all; picked = current; confirm = confirmText; done = onDone; back = onBack; }

        public override void Build()
        {
            Scene(FlowStyle.Plum, 900, 112, -15, 1.05f, 742); Header("挑一只动物", "换装");
            var big = Ui.Card(Root, 60, 150, 430, 584, FlowStyle.Green, "Preview"); PreviewSlot = Ui.Box(big, "PreviewSlot", 24, 24, 358, 358); Ui.Rect(big, 0, 400, 406, 160, FlowStyle.Wood, 5, 6);
            name = Ui.Label(big, "", 28, 410, 350, 62, 42, FlowStyle.Cream); trait = Ui.Para(big, "", 28, 476, 350, 70, 24, FlowStyle.CreamDim);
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
            Ui.Clear(grid); float w = 192, h = 282, gx = 16, gy = 20;
            for (int i = 0; i < PerPage; i++)
            {
                int k = page * PerPage + i; if (k >= list.Count) break; var a = list[k]; float x = i % Columns * (w + gx), y = i / Columns * (h + gy);
                var b = Ui.Button(grid, null, x, y, w, h, Look.Card, () => Pick(a.Id), 24, "Animal_" + a.Id); bool sel = a.Id == picked; b.interactable = a.ModelReady; b.Chosen = sel;
                Ui.Rect(b.Body, 10, 10, w - 20, 186, !a.ModelReady ? FlowStyle.NightDeep : sel ? FlowStyle.Brick : Tint(k), 4, 7); AnimalPortrait.Draw(b.Body, a, 36, 40, 132, !a.ModelReady);
                Ui.Badge(b.Body, a.Number.ToString(), 14, 14, 40, a.Number % 2 == 1, 19); Ui.Label(b.Body, a.DisplayName, 8, 200, w - 16, 40, 27, FlowStyle.Ink, TextAnchor.MiddleCenter); Ui.Label(b.Body, a.ModelReady ? a.Trait : "还在做", 8, 238, w - 16, 32, 18, new Color(.32f, .24f, .28f), TextAnchor.MiddleCenter, false);
            }
            pageText.text = (page + 1) + " / " + Pages; prev.interactable = page > 0; next.interactable = page < Pages - 1; prev.Repaint(); next.Repaint();
            var p = list.First(a => a.Id == picked); name.text = p.DisplayName; trait.text = p.Trait; Ui.Clear(PreviewSlot); AnimalPortrait.Draw(PreviewSlot, p, 16, 16, 326);
        }
        static Color Tint(int k) { switch (k % 4) { case 0: return FlowStyle.Night; case 1: return FlowStyle.Green; case 2: return FlowStyle.Dusk; default: return FlowStyle.BackBlue; } }
        public override void GoBack() => back();
    }

    /// <summary>个人资料：改名、换动物、随机。从主菜单和候场都能进。</summary>
    public sealed class ProfilePage : Page
    {
        readonly bool inRoom; string draftName, draftAnimal; NameField name;
        public ProfilePage(bool fromRoom = false, string nameDraft = null, string animalDraft = null) { inRoom = fromRoom; draftName = nameDraft; draftAnimal = animalDraft; }

        public override void Build()
        {
            draftName ??= App.Me.Name; draftAnimal ??= App.Me.AnimalId; var a = AnimalCatalog.Find(draftAnimal);
            Scene(FlowStyle.Dusk, 860, 128, -18, 1.1f, 760); Header("个人资料", "常客");
            var card = Ui.Card(Root, 150, 170, 440, 600, FlowStyle.Green, "Preview"); Ui.Badge(card, a.Number.ToString(), 16, 14, 66, true, 30); AnimalPortrait.Draw(card, a, 56, 84, 306); Ui.Rect(card, 0, 430, 416, 146, FlowStyle.Wood, 5, 6); Ui.Label(card, a.DisplayName, 30, 442, 350, 58, 40, FlowStyle.Cream); Ui.Para(card, a.Trait, 30, 504, 350, 54, 23, FlowStyle.CreamDim);
            var form = Ui.Card(Root, 660, 170, 790, 440, FlowStyle.NightDeep, "Form"); Ui.Label(form, "昵称", 44, 24, 300, 42, 27, FlowStyle.Cream); name = new NameField(form, draftName, 44, 74, 678, Save); First = name.Field; name.Field.onValueChanged.AddListener(v => draftName = v);
            Ui.Label(form, "动物", 44, 216, 300, 42, 27, FlowStyle.Cream); Ui.Button(form, "换一只", 44, 266, 330, 74, Look.Cream, Swap, 28); Ui.Button(form, "随机一只", 392, 266, 330, 74, Look.Cream, Random, 28);
            Ui.Label(form, inRoom ? "正在候场，改好后要重新点准备。" : "名字和动物只存在这台电脑上。", 44, 354, 678, 40, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            Ui.Button(Root, inRoom ? "保存，回到候场" : "保存", 660, 650, 790, 86, Look.Lamp, Save, 33, "Save");
        }
        void Swap() { string n = draftName; App.Show(new AnimalPage(AnimalCatalog.All, draftAnimal, "换成它", id => App.Show(new ProfilePage(inRoom, n, id)), () => App.Show(new ProfilePage(inRoom, n, draftAnimal)))); }
        void Random() { var free = AnimalCatalog.All.Where(a => a.ModelReady && a.Id != draftAnimal).ToList(); if (free.Count > 0) App.Show(new ProfilePage(inRoom, draftName, free[UnityEngine.Random.Range(0, free.Count)].Id)); }
        void Save()
        {
            string n = name.Accept(); if (n == null) { App.Toast(name.Check.Message); return; }
            App.Me.Name = n; App.Me.AnimalId = draftAnimal; App.SaveProfile(); if (inRoom) App.Rooms.ChangeProfile(n, draftAnimal); Leave(); if (App.Store.Warning == "") App.Toast("改好了");
        }
        void Leave() { if (inRoom && App.Rooms.Room != null) App.Show(new LobbyPage()); else App.Show(new MenuPage()); }
        public override void GoBack() => Leave();
    }
}
