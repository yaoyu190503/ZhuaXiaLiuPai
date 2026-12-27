using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Paws.Core;

namespace Paws.Shared
{
    // 小游戏的插口，画面这一半。规则那一半在 Core/Party/PartyContracts.cs。
    // 多数小游戏不用直接写这里的接口：继承工具箱里的 Paws.Party.PartyRoom，桌子、动物、镜头、手牌、筹码、按钮都是现成的。

    /// <summary>搭画面时交给小游戏的东西。</summary>
    public sealed class PartySetup
    {
        /// <summary>画面全放在它下面，离开时一起收走。</summary>
        public Transform Parent; public TableSession Session;
        /// <summary>一起玩的人，按座位排好。</summary>
        public IReadOnlyList<SeatPlayer> People; public SeatPlayer Me;
        /// <summary>我要做一件事：act 和 n 会原样送到裁判的 Do。能不能做由裁判说了算。</summary>
        public Action<int, int> Do = (act, n) => { };
        /// <summary>互相揍人：我揍 peer 一拳，告诉大家；屏幕上短短说一句。PartyRoom 都接好了，小游戏不用管。</summary>
        public Action<int> Punch = peer => { }; public Action<string> Say = text => { };
        /// <summary>别人出拳了：谁揍谁。</summary>
        public event Action<int, int> Punched; public void Punches(int from, int to) => Punched?.Invoke(from, to);
        /// <summary>这个游戏用不用筹码。</summary>
        public bool Uses => PartyGames.Find(Session.Game)?.UsesChips ?? false;
        public SeatPlayer Of(int peer) => People.FirstOrDefault(p => p.Peer == peer);

        public static PartySetup For(Transform parent, TableSession s) { var l = s.Players.OrderBy(p => p.Seat).ToList(); return new PartySetup { Parent = parent, Session = s, People = l, Me = l.First(p => p.Seat == s.LocalSeat) }; }
    }

    /// <summary>小游戏的画面。只管把桌面演出来，规矩一概不管。</summary>
    public interface IPartyRoom
    {
        /// <summary>本人的镜头。</summary>
        ISeatCamera Eyes { get; }
        /// <summary>坐着的动物，和 PartySetup.People 同一个次序。说话时声音从他们嘴边出来。</summary>
        IReadOnlyList<ICharacterRig> Rigs { get; }
        /// <summary>打开菜单时是 true：键盘和按钮都先不管用。</summary>
        bool InputBlocked { get; set; }
        /// <summary>桌面变了，照新的摆。第一次叫它时直接摆好，不用演；中间的变化可能一口气来好几次。</summary>
        void Show(PartyState now);
        /// <summary>每一帧。</summary>
        void Step(float dt);
    }

    /// <summary>搭画面的。写一个不带参数的实现，编号和规则的一样，启动时自己会被找到。</summary>
    public interface IPartyMaker { string Id { get; } IPartyRoom Build(PartySetup setup); }

    /// <summary>接进来的小游戏的画面，按编号找。</summary>
    public static class PartyRooms
    {
        static List<IPartyMaker> all;
        public static IReadOnlyList<IPartyMaker> All => all ?? (all = PartyGames.Scan<IPartyMaker>());
        public static IPartyMaker Find(string id) => All.FirstOrDefault(m => m.Id == id);
    }
}
