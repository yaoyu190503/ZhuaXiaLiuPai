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

        event Action Changed;
        /// <summary>房间里发生的事，一句中文，例如“阿珍 坐下了”。</summary>
        event Action<string> Notice;
        /// <summary>倒计时走完，带着开局信息。</summary>
        event Action<TableSession> Started;
        /// <summary>房间没了，不是自己要走的：房主走了、断线了、被请出去了。带着原因。</summary>
        event Action<string> Lost;
        /// <summary>房主：重新看看这台电脑有哪些网络，更新房间码。</summary>
        void FindDoors();

        /// <summary>look 是自定义的打扮，不填就是动物本来的样子。place 是在哪里打，bots 是空座位要不要电脑补。</summary>
        void Create(string name, string animalId, int seatCount, RoomAccess access, Action<RoomReply> done, AnimalLook look = null, string place = "", bool bots = true);
        void Join(string code, string name, string animalId, Action<RoomReply> done, AnimalLook look = null);
        void CancelPending();
        void Leave();

        RoomReply SetReady(bool ready);
        RoomReply MoveTo(int seat);
        /// <summary>look 不填就保持现在的打扮。</summary>
        RoomReply ChangeProfile(string name, string animalId, AnimalLook look = null);
        RoomReply Kick(int seat);
        /// <summary>房主：空座位要不要电脑补，在哪里打。</summary>
        RoomReply SetBots(bool on);
        RoomReply SetPlace(string id);
        RoomReply StartCountdown();
        RoomReply CancelCountdown();
        /// <summary>一局结束后回到候场。</summary>
        RoomReply ReturnToLobby();

        void Tick(float deltaTime);
    }
}
