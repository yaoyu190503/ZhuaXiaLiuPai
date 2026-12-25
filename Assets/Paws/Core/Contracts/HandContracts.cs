namespace Paws.Core
{
    /// <summary>动物自己的左右手，不是屏幕上的左右。左手一直拿着牌扇，会动的只有右手。</summary>
    public enum HandSide { Left = 0, Right = 1 }

    /// <summary>右手的两种动作。空手做是演给人看，夹着一张牌做就是藏牌。键位见 HandsModel.Key。</summary>
    public enum HandAction { None = 0, Smoke = 1, TouchChin = 2 }

    /// <summary>右手现在处于哪一步。只给本人界面和陪练警长看，不能让别的玩家看到。</summary>
    public enum HandPhase
    {
        Holding,    // 闲着，扶着牌扇
        Exposed,    // 0–2 秒，手往嘴边或下巴走；夹着牌的话，这段时间警长吹哨就抓得到
        Settled,    // 满 2 秒；夹着的牌已经滑下去藏好
        Returning   // 松开后半秒收手，或者刚出完牌
    }

    public static class HandTiming
    {
        /// <summary>藏一张牌一共多久，所有人、两种动作都一样。前面是手的动作，最后 DropSeconds 是牌往下掉。</summary>
        public const float ActionSeconds = 2.0f, DropSeconds = 0.5f, DropAt = ActionSeconds - DropSeconds;
        /// <summary>松手以后，手多久才回到牌扇，制作人 2026-12-25 定的半秒。夹着牌的话，这半秒里还算在藏，警长吹哨照样抓得到。空手也一样慢，免得看收手快慢就知道真假。</summary>
        public const float ReturnSeconds = 0.5f;
        /// <summary>空着的手正在抽烟、摸下巴，忽然要出牌或揍人：快点收完，不耽误操作。夹着牌时没有这一条。</summary>
        public const float RushSeconds = 0.12f;
        public const int StartingCards = 7;
        /// <summary>揍人：整个动作多久，出手后多久打到脸上，淤青留多久。</summary>
        public const float PunchSeconds = 0.95f, PunchHit = 0.26f, BruiseSeconds = 3f;
    }
}
