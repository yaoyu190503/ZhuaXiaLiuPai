using System.Threading.Tasks;
using UnityEngine;
using Paws.Core;

namespace Paws.Shared
{
    /// <summary>身上的几个点。Badge 是胸口别警徽的地方，+Z 朝外；Halo 在头顶上面，跟着头转。</summary>
    public enum RigAnchor { Eye, Mouth, Chin, NapeLeft, NapeRight, ChestPocket, Fan, Badge, Halo }

    /// <summary>
    /// 一条手臂。动作组只转动 Shoulder、Elbow、Wrist 和手指，不改长度。
    /// 约定：手臂各骨骼的 +Z 指向下一节（肘、腕、指尖）；手掌的 +Y 是手背，-Y 是掌心。
    /// </summary>
    public sealed class ArmRig
    {
        public Transform Shoulder, Elbow, Wrist, Palm;
        /// <summary>牌夹在指间的位置：牌面中心放在这里，牌的 +Y 朝牌顶；牌背朝手背，这样对面只看得到牌背。</summary>
        public Transform CardGrip;
        /// <summary>烟夹在指间的位置：+Z 指向烟头。</summary>
        public Transform CigaretteGrip;
        /// <summary>每根手指一节根骨，绕自身 X 轴正转是弯曲握拢。</summary>
        public Transform[] Fingers = new Transform[0];
        public float UpperLength = SeatMetrics.UpperArm, ForeLength = SeatMetrics.ForeArm;
    }

    public interface ICharacterRig
    {
        string AnimalId { get; }
        Transform Root { get; }
        /// <summary>头部骨骼，可以转动看人。本人视角下外壳隐藏，但骨骼还在。</summary>
        Transform Head { get; }
        ArmRig Arm(HandSide side);
        Transform Anchor(RigAnchor anchor);
        /// <summary>true：隐藏会挡镜头的头壳，保留身体、手臂和手。</summary>
        void SetFirstPerson(bool on);
    }

    /// <summary>会自己眨眼、看人的眼睛。Watch 不填就随便看看桌上的人；填了就多半盯着它，比如选角色时盯着镜头。</summary>
    public interface IGaze
    {
        Transform Watch { get; set; }
        /// <summary>坐在桌上时盯着谁，头也跟着转过去。陪练警长用。null 是随便看。</summary>
        Transform Focus { get; set; }
        /// <summary>别的电脑告诉我他正看着哪个方向（座位坐标系，度，x 往他右手边，y 往下），头和眼睛都照着来。null 是自己找地方看。</summary>
        Vector2? Told { get; set; }
        /// <summary>现在看着哪个方向，和 Told 一样的量法。</summary>
        Vector2 Toward { get; }
        /// <summary>看人时头想跟着转多少度，x 往自己右边，y 往上。管头的人自己加上去。</summary>
        Vector2 Turn { get; }
    }

    /// <summary>脸上会青一块。side：-1 是动物自己的左脸，1 是右脸。</summary>
    public interface IBruise
    {
        /// <summary>这边脸上挨打的那一点，世界坐标。</summary>
        Vector3 Spot(int side);
        void Hit(int side);
        /// <summary>这边的淤青还剩几秒，没有是 0。</summary>
        float Left(int side);
        void Advance(float dt);
    }

    /// <summary>能被震一下的镜头：自己挨揍时用。x 往右，y 往上，单位是度。</summary>
    public interface IKnock { void Knock(Vector2 degrees); }

    public static class CharacterExtensions
    {
        /// <summary>
        /// 座位本身，不会动。本人的 Root 会跟着自己的镜头转（只在自己画面里），
        /// 所以桌上的东西、别人眼里的位置都要按座位算；手、牌扇这些跟着身体走的才按 Root 算。
        /// </summary>
        public static Transform Seat(this ICharacterRig rig) => rig.Root.parent != null ? rig.Root.parent : rig.Root;
    }

    public interface ICharacterFactory
    {
        /// <summary>look 是玩家给它做的打扮，不填就是动物本来的样子。</summary>
        ICharacterRig Create(string animalId, Transform seatRoot, int seatIndex, AnimalLook look = null);
        /// <summary>先在后台把费时间的部分算好，画面不会卡。完成以后再 Create 就很快；没等它完成就 Create 也行，会等一下。</summary>
        Task Warm(string animalId, AnimalLook look = null);
        /// <summary>接下来可能会用到这些，按先后趁空备好，不急。再叫一次就换成新名单，给 null 是不用备了。</summary>
        void Ahead(System.Collections.Generic.IEnumerable<(string Id, AnimalLook Look)> who);
    }

    /// <summary>环境组实现。换人数时重新排座位，座位物体沿用 SeatMetrics.Seat 的位置。</summary>
    public interface ITableView
    {
        Transform Root { get; }
        int SeatCount { get; }
        void SetSeatCount(int count);
        Transform SeatRoot(int index);
        /// <summary>出牌堆的位置，牌平放在桌面，+Y 朝上。</summary>
        Transform PlayPile { get; }
        void SetNamePlate(int seat, string text);
        /// <summary>轮到谁，谁的桌垫就亮一圈。-1 是都不亮。</summary>
        void SetTurn(int seat);
    }
}
