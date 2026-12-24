using System.Linq;
using UnityEngine;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>个人资料：改名、换动物、随机、改外观。从主菜单和候场都能进。</summary>
    public sealed class ProfilePage : Page
    {
        readonly bool inRoom; string draftName, draftAnimal; AnimalLook draftLook; NameField name;
        public ProfilePage(bool fromRoom = false, string nameDraft = null, string animalDraft = null, AnimalLook lookDraft = null) { inRoom = fromRoom; draftName = nameDraft; draftAnimal = animalDraft; draftLook = lookDraft; }
        /// <summary>换一只动物时，帽子和衣服留着，毛色和五官回到新动物自己的。</summary>
        public static AnimalLook Moved(AnimalLook l) { l = AnimalLook.Clean(l); l.Fur = l.Light = ""; l.Eyes = l.Nose = l.Ears = 1; return l; }

        public override void Build()
        {
            draftName ??= App.Me.Name; draftAnimal ??= App.Me.AnimalId; draftLook ??= AnimalLook.Clean(App.Me.Look); var a = AnimalCatalog.Find(draftAnimal);
            Scene(FlowStyle.Dusk, 860, 128, -18, 1.1f, 760); Header(Lang.T("个人资料"), Lang.T("常客"));
            var card = Ui.Card(Root, 150, 170, 440, 600, FlowStyle.Green, "Preview"); Preview = new AnimalPreview(card, 3, 3, 410, 428, FlowStyle.Green); Preview.Show(a, draftLook); Ui.Badge(card, a.Number.ToString(), 16, 14, 66, true, 30); Ui.Rect(card, 0, 430, 416, 146, FlowStyle.Wood, 5, 6); Ui.Label(card, a.DisplayName, 30, 442, 350, 58, 40, FlowStyle.Cream); Ui.Para(card, a.Trait, 30, 504, 350, 54, 23, FlowStyle.CreamDim);
            var form = Ui.Card(Root, 660, 170, 790, 440, FlowStyle.NightDeep, "Form"); Ui.Label(form, Lang.T("昵称"), 44, 24, 300, 42, 27, FlowStyle.Cream); name = new NameField(form, draftName, 44, 74, 678, Save); First = name.Field; name.Field.onValueChanged.AddListener(v => draftName = v);
            Ui.Label(form, Lang.T("动物"), 44, 216, 300, 42, 27, FlowStyle.Cream); Ui.Button(form, Lang.T("换一只"), 44, 266, 215, 74, Look.Cream, Swap, 27, "Swap"); Ui.Button(form, Lang.T("随机一只"), 275, 266, 215, 74, Look.Cream, Random, 27); Ui.Button(form, Lang.T("自定义角色外观"), 506, 266, 216, 74, Look.Lamp, Dress, 27, "Dress");
            Ui.Label(form, inRoom ? Lang.T("正在候场，改好后要重新点准备。") : Lang.T("名字和动物只存在这台电脑上。"), 44, 354, 678, 40, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false);
            Ui.Button(Root, inRoom ? Lang.T("保存，回到候场") : Lang.T("保存"), 660, 650, 790, 86, Look.Lamp, Save, 33, "Save");
        }
        /// <summary>到选角色界面去换。那边选的先记着，回来按“保存”才算数。</summary>
        void Swap() => App.Show(new RolePage(new RolePage.Role { Animal = draftAnimal, Look = draftLook, Name = draftName }, Lang.T("就选它"), r => App.Show(new ProfilePage(inRoom, r.Name, r.Animal, r.Look))));
        void Dress() { string n = draftName; App.Show(new MakeoverPage(draftAnimal, draftLook, n, Lang.T("就这样"), (l, called) => App.Show(new ProfilePage(inRoom, called, draftAnimal, l)), () => App.Show(new ProfilePage(inRoom, n, draftAnimal, draftLook)))); }
        void Random() { var free = AnimalCatalog.All.Where(a => a.ModelReady && a.Id != draftAnimal).ToList(); if (free.Count > 0) App.Show(new ProfilePage(inRoom, draftName, free[UnityEngine.Random.Range(0, free.Count)].Id, Moved(draftLook))); }
        void Save()
        {
            string n = name.Accept(); if (n == null) { App.Toast(name.Check.Message); return; }
            App.Me.Name = n; App.Me.AnimalId = draftAnimal; App.Me.Look = draftLook; App.SaveProfile(); if (inRoom) App.Rooms.ChangeProfile(n, draftAnimal, draftLook); Leave(); if (App.Store.Warning == "") App.Toast(Lang.T("改好了"));
        }
        void Leave() { if (inRoom && App.Rooms.Room != null) App.Show(new LobbyPage()); else App.Show(new MenuPage()); }
        public override void GoBack() => Leave();
    }
}
