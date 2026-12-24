using System;
using System.Collections.Generic;
using UnityEngine;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 自定义角色：初始界面点“自定义角色”进来的下一步。左边是能左右翻的动物，下面是“随机一只”和“自定义角色外观”；
    /// 右边二十只头像都摆出来，点哪只就是哪只。第一次启动、个人资料和候场里换动物，用的也是这一页。
    /// </summary>
    public sealed class RolePage : Page
    {
        /// <summary>正在选的角色。</summary>
        public sealed class Role { public string Animal, Name; public AnimalLook Look; }
        readonly Role role; readonly string confirm; readonly Action<Role> done, live, back; AnimalPick pick; readonly Dictionary<string, PawsButton> faces = new Dictionary<string, PawsButton>();

        /// <summary>live：每换一次就叫，初始界面用它马上存好。onBack 不给的话，返回和确认一样，选的都算数。</summary>
        public RolePage(Role now, string confirmText, Action<Role> onDone, Action<Role> onLive = null, Action<Role> onBack = null) { role = now; confirm = confirmText; done = onDone; live = onLive; back = onBack ?? onDone; }

        const float Mid = 352, GridX = 690, GridY = 184, GridWide = 850, GridTall = 586, Gap = 12; const int Columns = 5;
        public override void Build()
        {
            Scene(FlowStyle.Plum, Mid + 20, 112, -10, 1.15f, 742); Header(Lang.T("自定义角色"), Lang.T("换装")); faces.Clear();
            pick = new AnimalPick(Root, Mid, 190, 330, 474, role.Name, role.Animal, role.Look, (id, look) => { role.Animal = id; role.Look = look; live?.Invoke(role); Mark(); }); Preview = pick.Preview; role.Animal = pick.Id;
            Ui.Button(Root, Lang.T("随机一只"), 76, 694, 266, 76, Look.Lamp, pick.Random, 27, "AnimalRandom"); Ui.Button(Root, Lang.T("自定义角色外观"), 362, 694, 266, 76, Look.Cream, Dress, 27, "Dress");
            Ui.Rect(Root, 76, 784, 552, 38, new Color(.08f, .07f, .11f, .8f), 0, 7, "Note"); Ui.Label(Root, Lang.T("换一只动物，帽子和衣服会跟着你。"), 76, 782, 552, 40, 21, FlowStyle.CreamDim, TextAnchor.MiddleCenter, false);

            Ui.Label(Root, Lang.T("点哪只，就是哪只"), GridX, 128, 700, 48, 27, FlowStyle.Cream); var all = AnimalCatalog.All; int rows = (all.Count + Columns - 1) / Columns; float w = (GridWide - (Columns - 1) * Gap) / Columns, h = (GridTall - (rows - 1) * Gap) / rows, face = h - 62;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i]; var b = Ui.Button(Root, null, GridX + i % Columns * (w + Gap), GridY + i / Columns * (h + Gap), w, h, Look.Card, () => pick.Pick(a.Id), 20, "Face_" + a.Id); faces[a.Id] = b; b.interactable = a.ModelReady;
                Ui.Rect(b.Body, 7, 7, w - 14, h - 44, a.ModelReady ? Tint(i) : FlowStyle.NightDeep, 3, 6); AnimalPortrait.Draw(b.Body, a, (w - face) / 2, 10, face, !a.ModelReady); Ui.Label(b.Body, a.DisplayName, 6, h - 36, w - 12, 34, 22, FlowStyle.Ink, TextAnchor.MiddleCenter);
            }
            First = Ui.Button(Root, confirm, 1180, 790, 360, 80, Look.Lamp, () => done(role), 32, "Ok"); Mark();
        }
        static Color Tint(int k) { switch (k % 4) { case 0: return FlowStyle.Night; case 1: return FlowStyle.Green; case 2: return FlowStyle.Dusk; default: return FlowStyle.BackBlue; } }
        void Mark() { foreach (var b in faces) if (b.Value.Chosen != (b.Key == role.Animal)) b.Value.Chosen = b.Key == role.Animal; }

        /// <summary>打扮完回到这一页，接着选。</summary>
        void Dress() => App.Show(new MakeoverPage(role.Animal, role.Look, role.Name, Lang.T("完成"), (l, n) => { role.Look = l; role.Name = n; live?.Invoke(role); Again(); }, Again));
        void Again() => App.Show(new RolePage(role, confirm, done, live, back));
        public CardTurn Cards => pick.Cards;
        public override void Tick(float dt) => pick.Cards.Tick(dt);
        public override void Closed() => pick?.Cards.Finish();
        public override void GoBack() => back(role);
    }
}
