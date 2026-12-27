using System;

namespace Paws.Core
{
    /// <summary>
    /// 房间服务。NetRoomService 是真的联机，LocalRoomService 是给截图和测试用的本机假房间。以后换成 Steam 时只换这一层。
    /// 建房和加入要等回音，所以结果走回调；其余操作马上有结果。
    /// </summary>
    public interface IRoomService
    {
        /// <summary>当前房间，不在房间里时是 null。</summary>
        RoomState Room { get; }
        /// <summary>正在建房或加入，可以取消。</summary>
        bool Busy { get; }
        /// <summary>false 时界面上要标明“本机演示，还没联机”。</summary>
        bool IsOnline { get; }
        /// <summary>到房主来回多少毫秒，房主自己是 0。</summary>
        int Ping { get; }

        event Action Changed;
        /// <summary>房间里发生的事，一句中文，例如“阿珍 坐下了”。</summary>
        event Action<string> Notice;
        /// <summary>倒计时走完，带着开局信息。</summary>
        event Action<TableSession> Started;
        /// <summary>房间没了，不是自己要走的：房主走了、断线了、被请出去了。带着原因。</summary>
        event Action<string> Lost;
        /// <summary>房主：重新看看这台电脑有哪些网络，更新房间码。</summary>
        void FindDoors();

        /// <summary>look 是自定义的打扮，不填就是动物本来的样子。seatCount 是最多进来几个人。</summary>
        void Create(string name, string animalId, int seatCount, RoomAccess access, Action<RoomReply> done, AnimalLook look = null);
        void Join(string code, string name, string animalId, Action<RoomReply> done, AnimalLook look = null);
        void CancelPending();
        void Leave();

        /// <summary>叫大家坐下：玩什么、在哪里打、几把椅子、空椅子要不要电脑坐。谁都可以叫。</summary>
        RoomReply Call(string game, string place, int seats, bool bots);
        /// <summary>数着的时候喊一声等一下。谁都可以喊。</summary>
        RoomReply Hold();
        RoomReply MoveTo(int seat);
        /// <summary>look 不填就保持现在的打扮。</summary>
        RoomReply ChangeProfile(string name, string animalId, AnimalLook look = null);
        RoomReply Kick(int seat);
        /// <summary>送筹码给房间里的另一个人。peer 见 SeatPlayer.Peer。</summary>
        RoomReply Give(int peer, int n);
        /// <summary>算题赚筹码：我把 s 这道题答成 answer。答对了，房主就给我加上。</summary>
        bool Solve(Sum s, int answer);
        /// <summary>一局结束，大家回大堂。</summary>
        RoomReply ReturnToLobby();

        // ---- 大堂里走动 ----
        /// <summary>我现在站在这里。在大堂里就每帧说一次，什么时候发出去不用管。</summary>
        void Walk(WalkSpot me);
        /// <summary>这个人现在在大堂的哪里，这个消息是什么时候到的（秒）。不在大堂里就是 false。</summary>
        bool Where(int peer, out WalkSpot at, out double time);

        // ---- 二十一点：就在大堂里打 ----
        /// <summary>桌面现在的样子，房主算好发来的。永远有，没人玩时是空桌子。</summary>
        TwentyTable Twenty { get; }
        /// <summary>桌面变了。</summary>
        event Action Dealt;
        /// <summary>坐下、下注、要牌……n 是坐几号位或者押多少。能不能做由房主说了算。</summary>
        void Play(TwentyAct act, int n = 0);

        // ---- 互相揍人：大堂、二十一点、接进来的小游戏都用它 ----
        /// <summary>我揍 peer 一拳。自己这边的动作马上就演，不用等。</summary>
        void Punch(int peer);
        /// <summary>别人出拳了：谁揍谁，都是编号。我自己出的拳不会再报一次。</summary>
        event Action<int, int> Punched;

        // ---- 接进来的小游戏 ----
        /// <summary>小游戏的桌面，我该看见的那一份。没在玩就是 null，打完回大堂时也变回 null。</summary>
        PartyState Party { get; }
        /// <summary>小游戏开着没有。客人刚开局时桌面还在路上，Party 是 null，这个已经是 true：要分清“还没到”和“收桌了”就看它。</summary>
        bool PartyOpen { get; }
        /// <summary>小游戏的桌面变了。</summary>
        event Action PartyMoved;
        /// <summary>我这边的画面搭好了。大家都到了才开始。</summary>
        void PartyReady();
        /// <summary>我要做一件事。能不能做由房主说了算。</summary>
        void PlayParty(int act, int n = 0);
        /// <summary>房主：不玩了，押的都退，大家回大堂。</summary>
        void CloseParty();

        void Tick(float deltaTime);
    }
}
