using UnityEngine;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>接进来的小游戏里按 Esc：左边是去哪，右边是怎么玩。每个小游戏都用这一页，不用各写各的。</summary>
    public sealed class PartyMenuPage : Page
    {
        public override void Build()
        {
            Veil(); var g = GameCatalog.Find(TableSession.Current != null ? TableSession.Current.Game : ""); var room = App.Rooms.Room; bool host = room == null || room.IAmHost, alone = room == null || room.Players.Count < 2;
            var c = Ui.Card(Root, 220, 130, 520, 620, FlowStyle.NightDeep, "Menu"); Ui.Title(c, Lang.T("歇一会儿"), 36, 18, 360, 76, 46, FlowStyle.Cream); Ui.Seal(c, Lang.T("暂歇"), 420, 20, 42); Ui.Label(c, Lang.T("先不收你的操作，牌局照常往下走。"), 38, 96, 430, 36, 21, FlowStyle.CreamDim, TextAnchor.MiddleLeft, false); float y = 146;
            PawsButton B(string text, Look look, System.Action click, string name, float h = 74) { var b = Ui.Button(c, text, 38, y, 420, h, look, click, 28, name); y += h + 14; return b; }
            First = B(Lang.T("继续"), Look.Lamp, App.Home, "Stay", 88); B(Lang.T("设置"), Look.Cream, () => App.Show(new SettingsPage(() => App.Show(new PartyMenuPage()))), "Btn_设置"); if (host) B(alone ? Lang.T("收桌，回大堂") : Lang.T("收桌，大家一起回大堂"), Look.Night, Close, "Close"); B(Lang.T("离开大酒店"), Look.Brick, () => App.Ask(Lang.T("真的要离开？"), host && !alone ? Lang.T("你是房主，你走了这桌就散了，大家都会回到主菜单。") : alone ? Lang.T("想回来的话，再开一次，或者再输入一次房间码。") : Lang.T("会退出这个房间。押在桌上的筹码留在桌上，别人接着玩。"), (Lang.T("离开"), Look.Brick, App.LeaveParty), (Lang.T("留下"), Look.Night, null)), "Leave");
            Ui.Para(c, host ? Lang.T("收桌的话，还没分输赢的筹码都退回去。") : Lang.T("什么时候收桌，由房主决定。"), 38, y + 2, 420, 60, 20, FlowStyle.CreamDim, TextAnchor.UpperCenter);

            var k = Ui.Card(Root, 780, 130, 600, 620, FlowStyle.Dusk, "Guide"); Ui.Title(k, Lang.T(g.Name), 34, 16, 520, 64, 40, FlowStyle.LampLight, TextAnchor.MiddleLeft, 4); Ui.Label(k, Lang.T("怎么玩"), 36, 82, 400, 40, 25, FlowStyle.Cream); y = 130; if (g.Rules == null) return;
            float step = Mathf.Min(92, 440f / g.Rules.Guide.Count); foreach (string s in g.Rules.Guide) { Ui.Oval(k, 38, y + 13, 12, 12, FlowStyle.Lamp, 0, "Dot"); Ui.Para(k, s, 66, y, 490, step - 6, 24, FlowStyle.Cream); y += step; }
        }
        void Close() { App.Rooms.CloseParty(); App.Home(); }
        public override void GoBack() => App.Home();
    }
}
