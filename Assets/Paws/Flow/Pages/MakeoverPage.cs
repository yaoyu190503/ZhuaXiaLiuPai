using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;
using Rng = UnityEngine.Random;

namespace Paws.Flow
{
    /// <summary>
    /// 自定义角色：左边是大的 3D 预览，下面能改名字；右边分四页：装饰、五官、衣服、毛色。选什么左边马上变。
    /// 能选的东西全在 Core 的 LookCatalog 里，那边加一行，这里自动多一格。
    /// </summary>
    public sealed class MakeoverPage : Page
    {
        static string[] Tabs => new[] { Lang.T("装饰"), Lang.T("五官"), Lang.T("衣服"), Lang.T("毛色") };
        readonly AnimalRecord animal; readonly AnimalLook was; readonly string confirm, called; readonly Action<AnimalLook, string> done; readonly Action back; NameField name;
        string typed; AnimalLook look; int tab; readonly List<Action> own = new List<Action>(); RectTransform body; readonly List<PawsButton> tabs = new List<PawsButton>();
        /// <summary>现在的打扮。</summary>
        public AnimalLook Current => look;

        public MakeoverPage(string animalId, AnimalLook current, string myName, string confirmText, Action<AnimalLook, string> onDone, Action onBack, int openTab = 0) { called = typed = myName ?? ""; animal = AnimalCatalog.Find(animalId); was = AnimalLook.Clean(current); look = was.Clone(); confirm = confirmText; done = onDone; back = onBack; tab = openTab; }

        public override void Build()
        {
            Scene(FlowStyle.Plum, 330, 96, -8, 1.1f, 770); Header(Lang.T("自定义角色"), Lang.T("打扮")); tabs.Clear();
            var card = Ui.Card(Root, 60, 136, 560, 486, FlowStyle.Green, "Preview"); Preview = new AnimalPreview(card, 3, 3, 530, 394, FlowStyle.Green); Ui.Rect(card, 0, 396, 536, 66, FlowStyle.Wood, 5, 6);
            Ui.Label(card, animal.DisplayName, 28, 399, 260, 58, 35, FlowStyle.Cream); Ui.Label(card, Lang.T("拖动可以转身"), 300, 406, 210, 46, 20, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
            var tag = Ui.Card(Root, 60, 638, 560, 156, FlowStyle.NightDeep, "NameTag"); Ui.Label(tag, Lang.T("名字"), 22, 16, 80, 70, 27, FlowStyle.Cream); name = new NameField(tag, typed, 104, 10, 414, Accept); name.Field.onValueChanged.AddListener(v => typed = v);
            var words = Tabs; for (int i = 0; i < words.Length; i++) { int k = i; tabs.Add(Ui.Button(Root, words[i], 650 + i * 224, 136, 212, 66, Look.Night, () => Open(k), 29, "Tab" + i)); }
            body = Ui.Card(Root, 650, 216, 890, 560, FlowStyle.NightDeep, "Body");
            Ui.Button(Root, Lang.T("还原本来的样子"), 650, 798, 280, 70, Look.Night, Reset, 25, "Reset"); Ui.Button(Root, Lang.T("随机打扮"), 946, 798, 200, 70, Look.Cream, Shuffle, 25, "Shuffle"); First = Ui.Button(Root, confirm, 1180, 790, 360, 84, Look.Lamp, Accept, 33, "Done");
            Open(tab); Preview.Show(animal, look); Preview.Talks = true;
        }

        void Open(int k)
        {
            tab = k; Preview.Focus(k != 2); for (int i = 0; i < tabs.Count; i++) tabs[i].Chosen = i == k; Ui.Clear(body); own.Clear();
            if (k == 0)
            {
                float y = 14; y = Chips(Lang.T("帽子"), LookCatalog.Hats, () => look.Hat, v => look.Hat = v, y, "hat", 52); y = Chips(Lang.T("耳环"), LookCatalog.Earrings, () => look.Earring, v => look.Earring = v, y, "earring", 52); y = Chips(Lang.T("眼镜"), LookCatalog.Glasses, () => look.Glasses, v => look.Glasses = v, y, "glasses", 52);
                y = Chips(Lang.T("脖子"), LookCatalog.Necks, () => look.Neck, v => look.Neck = v, y, "neck", 52); Swatches(Lang.T("帽子、围巾和领带的颜色"), LookCatalog.ClothColors, () => animal.Scarf, () => look.Trim, v => look.Trim = v, y + 2, 16, "trim");
            }
            else if (k == 1)
            {
                Size(Lang.T("眼睛"), LookCatalog.Eyes, () => look.Eyes, v => look.Eyes = v, 0, "eyes"); Size(Lang.T("鼻子"), LookCatalog.Nose, () => look.Nose, v => look.Nose = v, 1, "nose"); Size(Lang.T("耳朵"), LookCatalog.Ears, () => look.Ears, v => look.Ears = v, 2, "ears");
                Ui.Para(body, (animal.Ears == "none" ? Lang.F("{0}没有外耳，调耳朵看不出变化。", animal.DisplayName) + "\n" : "") + Lang.T("只改长相，不影响手长和视野，大家玩起来一样公平。"), 40, 452, 780, 70, 21, FlowStyle.CreamDim);
            }
            else if (k == 2)
            {
                float y = Chips(Lang.T("款式"), LookCatalog.Outfits, () => look.OutfitFor(animal), v => look.Outfit = v, 18, "outfit"); y = Swatches(Lang.T("衣服颜色"), LookCatalog.ClothColors, () => look.OwnCloth(animal), () => look.Cloth, v => look.Cloth = v, y + 4, 8, "cloth"); Swatches(Lang.T("帽子、围巾和领带的颜色"), LookCatalog.ClothColors, () => animal.Scarf, () => look.Trim, v => look.Trim = v, y + 8, 16, "trim");
            }
            else
            {
                float y = Swatches(animal.Id == "frog" ? Lang.T("皮肤颜色（头、身体和手）") : Lang.T("毛色（头、身体和手）"), LookCatalog.FurColors, () => animal.Fur, () => look.Fur, v => look.Fur = v, 18, 8, "fur"); Swatches(animal.Id == "frog" ? Lang.T("肚皮颜色") : Lang.T("脸颊和肚子的浅色毛"), LookCatalog.FurColors, () => animal.FurLight, () => look.Light, v => look.Light = v, y + 10, 8, "light");
            }
        }

        /// <summary>一排文字选项，一行五个。返回下一排的位置。</summary>
        float Chips(string title, IReadOnlyList<LookItem> items, Func<string> get, Action<string> set, float y, string id, float h = 56)
        {
            const float w = 138, gap = 9; Ui.Label(body, title, 30, y, 90, h, 27, FlowStyle.Cream); var made = new List<PawsButton>();
            for (int i = 0; i < items.Count; i++) { var it = items[i]; int k = i; made.Add(Ui.Button(body, it.Name, 124 + i % 5 * (w + gap), y + i / 5 * (h + gap), w, h, Look.Night, () => { set(it.Id); for (int j = 0; j < made.Count; j++) made[j].Chosen = j == k; Changed(); }, 23, id + "_" + i)); made[i].Chosen = it.Id == get(); }
            return y + (items.Count + 4) / 5 * (h + gap) + 12;
        }

        /// <summary>色板，第一格是动物自己的颜色。perRow 决定大格还是小格。</summary>
        float Swatches(string title, IReadOnlyList<LookItem> colours, Func<string> mine, Func<string> get, Action<string> set, float y, int perRow, string id)
        {
            float gap = perRow > 8 ? 7 : 12, w = (798 - (perRow - 1) * gap) / perRow, h = perRow > 8 ? 46 : 62; var made = new List<PawsButton>(); Ui.Label(body, title, 30, y, 460, 40, 25, FlowStyle.Cream); var name = Ui.Label(body, "", 500, y, 328, 40, 23, FlowStyle.LampLight, TextAnchor.MiddleRight); y += 44;
            var all = new List<LookItem> { new LookItem("", Lang.T("本色")) }; all.AddRange(colours); void Mark() { for (int j = 0; j < made.Count; j++) { bool on = all[j].Id == get(); made[j].Chosen = on; if (on) name.text = all[j].Name; } }
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i]; var b = Ui.Button(body, null, 30 + i % perRow * (w + gap), y + i / perRow * (h + gap), w, h, Look.Card, () => { set(c.Id); Mark(); Changed(); }, 20, id + "_" + i); made.Add(b); float q = perRow > 8 ? 7 : 9; var fill = Shared.PawsMat.Hex(i == 0 ? mine() : c.Id);
                var patch = Ui.Rect(b.Body, q, q, w - q * 2, h - q * 2, fill, 0, 4); if (i == 0) { var word = Ui.Label(b.Body, perRow > 8 ? Lang.T("本") : Lang.T("本色"), 2, 0, w - 4, h, perRow > 8 ? 20 : 23, fill.grayscale > .5f ? FlowStyle.Ink : FlowStyle.Cream, TextAnchor.MiddleCenter); own.Add(() => { var now = Shared.PawsMat.Hex(mine()); patch.color = now; word.color = now.grayscale > .5f ? FlowStyle.Ink : FlowStyle.Cream; }); }
            }
            Mark(); return y + (all.Count + perRow - 1) / perRow * (h + gap) + 6;
        }

        void Size(string title, LookRange r, Func<float> get, Action<float> set, int row, string id)
        {
            float y = 30 + row * 136; Ui.Label(body, title, 40, y, 120, 56, 30, FlowStyle.Cream); var t = Ui.Label(body, "", 600, y, 110, 56, 27, FlowStyle.LampLight, TextAnchor.MiddleRight); Slider s = null; PawsButton same = null;
            void Tell() { t.text = Mathf.RoundToInt(get() * 100) + "%"; if (same != null) { same.interactable = Mathf.Abs(get() - 1) > .01f; same.Repaint(); } }
            s = Ui.Slide(body, 180, y + 6, 400, 48, r.Min, r.Max, get(), v => { v = Mathf.Round(v * 20) / 20f; if (Mathf.Abs(v - get()) < .001f) return; set(v); Tell(); Changed(); }); s.name = id; Ui.Label(body, Lang.T("小"), 180, y + 56, 60, 34, 20, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); Ui.Label(body, Lang.T("大"), 520, y + 56, 60, 34, 20, FlowStyle.CreamDim, TextAnchor.MiddleRight, false);
            same = Ui.Button(body, Lang.T("原样"), 730, y + 2, 100, 54, Look.Cream, () => { set(1); s.SetValueWithoutNotify(1); Tell(); Changed(); }, 22, id + "_same"); Tell();
        }

        /// <summary>打扮和名字一起存。名字不合格就先别走。</summary>
        void Accept() { string n = name.Accept(); if (n == null) { App.Toast(name.Check.Message); return; } done(look, n); }
        void Changed() { foreach (var a in own) a(); Preview.Show(animal, look); }   // 换了款式，“本色”那一格也跟着变
        void Reset() { look = new AnimalLook(); Open(tab); Changed(); }
        /// <summary>随机一身：不是每样都戴，免得每次都像圣诞树。</summary>
        void Shuffle()
        {
            string One(IReadOnlyList<LookItem> l, float chance) => Rng.value < chance ? l[Rng.Range(1, l.Count)].Id : ""; float Near(LookRange r) => Mathf.Round(Mathf.Lerp(r.Min, r.Max, (Rng.value + Rng.value) / 2) * 20) / 20f; string before = look.Key;
            do look = new AnimalLook { Hat = One(LookCatalog.Hats, .75f), Earring = One(LookCatalog.Earrings, .35f), Glasses = One(LookCatalog.Glasses, .4f), Neck = One(LookCatalog.Necks, .6f), Outfit = LookCatalog.Outfits[Rng.Range(0, LookCatalog.Outfits.Count)].Id, Cloth = One(LookCatalog.ClothColors, .8f), Trim = One(LookCatalog.ClothColors, .8f), Fur = One(LookCatalog.FurColors, .45f), Eyes = Near(LookCatalog.Eyes), Nose = Near(LookCatalog.Nose), Ears = Near(LookCatalog.Ears) }; while (look.Key == before);
            Open(tab); Changed();
        }
        public override void GoBack() { if (look.Key == was.Key && typed == called) back(); else App.Ask(look.Key == was.Key ? Lang.T("名字不改了？") : Lang.T("不要这身打扮了？"), Lang.T("刚才改的还没保存。"), (Lang.T("不要了"), Look.Brick, back), (Lang.T("接着打扮"), Look.Night, null)); }
    }
}
