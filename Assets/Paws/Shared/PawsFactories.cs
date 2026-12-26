using System;
using System.Collections.Generic;
using UnityEngine;
using Paws.Core;

namespace Paws.Shared
{
    /// <summary>给一位玩家装上双手时需要的东西。</summary>
    public sealed class HandsSetup
    {
        public ICharacterRig Rig; public ITableView Table; public int Seat; public bool IsLocal;
        public List<CardItem> Cards = new List<CardItem>();
        /// <summary>本人的镜头。其他座位为 null。</summary>
        public Camera Camera;
        /// <summary>牌堆最上面那张的位置，摸的牌从这里飞过来。没有就从桌子中央来。</summary>
        public Transform DrawPile;
        /// <summary>联机的一局：练习用的按键（重置、慢放、开发面板）都不管用。</summary>
        public bool Online;
        /// <summary>这双手不归这台电脑管：别处的真人，或者照房主说的演。</summary>
        public bool Remote;
    }

    public interface IHandsDriver
    {
        HandsSetup Setup { get; }
        void ResetHands();
        TableResult Stats();
        /// <summary>菜单打开时设为 true，不再接收键鼠，并松开正在做的动作。</summary>
        bool InputBlocked { get; set; }
    }

    /// <summary>本人的第一人称镜头。</summary>
    public interface ISeatCamera { Camera Camera { get; } void SitAt(ICharacterRig rig); bool InputBlocked { get; set; } }

    /// <summary>摆一张桌子。place 是哪个地方，见 PlaceCatalog，空的是雨夜餐馆。</summary>
    public delegate ITableView MakeTable(Transform parent, int count, string place = "");

    /// <summary>各组把自己的实现登记到这里；没登记时用占位版，所以各组可以分头开工。</summary>
    public static class PawsFactories
    {
        public static ICharacterFactory Characters = new StubCharacterFactory();
        /// <summary>搭大堂。没登记时是 null。</summary>
        public static System.Func<Transform, IHallView> Hall;
        /// <summary>大堂里站着走路的动物。没登记时是 null。</summary>
        public static IWalkerFactory Walkers;
        public static MakeTable Table = StubTable.Create;
        /// <summary>同一张桌子、同一个地方，但是没有爪下留牌专用的桌铃、浅缝和烟灰缸，中间是一大块空着的毡布。接进来的小游戏用。</summary>
        public static MakeTable PlainTable = StubTable.Create;
        public static Func<ICharacterRig, ISeatCamera> SeatCamera;
        public static Func<HandsSetup, IHandsDriver> Hands;
        /// <summary>牌桌上的暂停菜单。参数：取结算数据；菜单开关时通知外面。</summary>
        public static Action<Func<TableResult>, Action<bool>> TableMenu;
        /// <summary>自己的麦克风。没登记时是 null，用之前先看一眼。</summary>
        public static IVoice Voice;
        /// <summary>从启动页开始整套流程。</summary>
        public static Action StartFlow;
    }
}
