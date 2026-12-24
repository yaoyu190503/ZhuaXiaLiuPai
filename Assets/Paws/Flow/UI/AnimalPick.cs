using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 能左右翻的动物牌：前面一张是你坐下后的样子，背后左右各一张牌背，两边是 ◀ ▶。
    /// 初始界面和选角色界面用的是同一个，所以两边的翻法、提前备好动物的办法都一样。
    /// </summary>
    public sealed class AnimalPick
    {
        /// <summary>现在是哪一只，穿什么。换了动物，帽子和衣服留着，毛色和五官回到新动物自己的。</summary>
        public string Id { get; private set; } public AnimalLook Look { get; private set; }
        public readonly AnimalPreview Preview; public readonly CardTurn Cards; readonly Action<string, AnimalLook> changed; readonly Text count, number, trait;

        /// <summary>mid 是大牌正中的横坐标，top 是牌顶。onChange 在每次换动物以后叫，第一次摆出来时不叫。</summary>
        public AnimalPick(Transform root, float mid, float top, float w, float h, string player, string id, AnimalLook look, Action<string, AnimalLook> onChange)
        {
            var all = Ready(); Id = all.Exists(a => a.Id == id) ? id : all[0].Id; Look = AnimalLook.Clean(look); changed = onChange; const float plate = 158; float iw = w - 24, ih = h - 24, back = w * .66f, bh = back * 740 / 510, by = top + h / 2 + 32 - bh / 2;
            var tag = Ui.Rect(root, mid - 160, top - 60, 320, 44, new Color(.08f, .07f, .11f, .86f), 0, 7, "Pick"); count = Ui.Label(tag.transform, "", 8, 0, 304, 43, 24, FlowStyle.LampLight, TextAnchor.MiddleCenter);
            var hold = Ui.Box(root, "Cards", 0, 0, FlowStyle.W, FlowStyle.H); var left = Ui.CardBack(hold, mid - w / 2 - 7 - back / 2, by, back, 13); var right = Ui.CardBack(hold, mid + w / 2 + 7 - back / 2, by, back, -13);
            var card = Ui.Card(hold, mid - w / 2, top, w, h, FlowStyle.Green, "Me"); Preview = new AnimalPreview(card, 3, 3, iw - 6, ih - plate - 2, FlowStyle.Green); number = Ui.Badge(card, "", 14, 12, 60, true, 27);
            Ui.Rect(card, 0, ih - plate, iw, plate, FlowStyle.Wood, 5, 6); Ui.Seal(card, Lang.T("常客"), 16, ih - plate + 26, 38, -3); Ui.Label(card, player, 72, ih - plate + 14, iw - 82, 60, 33, FlowStyle.Cream); trait = Ui.Para(card, "", 72, ih - plate + 76, iw - 82, 62, 20, FlowStyle.CreamDim); Cards = new CardTurn((RectTransform)card.parent, left, right);
            float ay = top + h / 2 - 49; Ui.Button(root, "◀", mid - w / 2 - 86, ay, 72, 98, Flow.Look.Lamp, () => Turn(-1), 32, "AnimalPrev"); Ui.Button(root, "▶", mid + w / 2 + 14, ay, 72, 98, Flow.Look.Lamp, () => Turn(1), 32, "AnimalNext"); Refresh();
        }

        /// <summary>做好的动物，按编号排。</summary>
        public static List<AnimalRecord> Ready() { var l = new List<AnimalRecord>(); foreach (var x in AnimalCatalog.All) if (x.ModelReady) l.Add(x); return l; }

        /// <summary>左右箭头：翻到上一只、下一只。</summary>
        public void Turn(int step) { var all = Ready(); int at = all.FindIndex(x => x.Id == Id); Change(all[(at + step + all.Count) % all.Count].Id, step); }
        /// <summary>点头像：直接翻到这一只。</summary>
        public void Pick(string id) { var all = Ready(); Change(id, all.FindIndex(x => x.Id == id) - all.FindIndex(x => x.Id == Id)); }
        public void Random() { var all = Ready(); all.RemoveAll(x => x.Id == Id); if (all.Count > 0) Pick(all[UnityEngine.Random.Range(0, all.Count)].Id); }
        void Change(string id, int way) { if (id == Id) return; Cards.Begin(way, Preview); UiSounds.Flip(); Id = id; Look = ProfilePage.Moved(Look); Refresh(); changed?.Invoke(Id, Look); }

        void Refresh()
        {
            var a = AnimalCatalog.Find(Id); var all = Ready(); int at = all.FindIndex(x => x.Id == Id); count.text = Lang.F("选你的动物　{0} / {1}", at + 1, all.Count); number.text = a.Number.ToString(); trait.text = Ui.Glue(Lang.F("{0}，{1}", a.DisplayName, a.Trait)); Preview.Show(a, Look);
            // 趁空把别的动物备好：先左右两边的，再往外
            var next = new List<(string, AnimalLook)> { (Id, Look) }; var wear = ProfilePage.Moved(Look); for (int i = 1; i <= all.Count / 2; i++) { next.Add((all[(at + i) % all.Count].Id, wear)); next.Add((all[(at - i + all.Count) % all.Count].Id, wear)); } Shared.PawsFactories.Characters.Ahead(next);
        }
    }
}
