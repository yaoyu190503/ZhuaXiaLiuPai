using System;

namespace Paws.Core
{
    /// <summary>
    /// 房间服务。现在是本机假实现 LocalRoomService，以后换成 Steam 时只换这一层。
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

        void Create(string name, string animalId, int seatCount, RoomAccess access, Action<RoomReply> done);
        void Join(string code, string name, string animalId, Action<RoomReply> done);
        void CancelPending();
        void Leave();

        RoomReply SetReady(bool ready);
        RoomReply MoveTo(int seat);
        RoomReply ChangeProfile(string name, string animalId);
        RoomReply Kick(int seat);
        RoomReply StartCountdown();
        RoomReply CancelCountdown();
        /// <summary>一局结束后回到候场。</summary>
        RoomReply ReturnToLobby();

        void Tick(float deltaTime);
    }
}
