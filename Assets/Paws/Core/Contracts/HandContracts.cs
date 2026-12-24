namespace Paws.Core
{
    /// <summary>动物自己的左右手，不是屏幕上的左右。</summary>
    public enum HandSide { Left = 0, Right = 1 }

    /// <summary>四种动作。左手 W/A/S/D、右手 ↑/←/↓/→ 依次对应。</summary>
    public enum HandAction { None = 0, Smoke = 1, TouchChin = 2, LowerHand = 3, TouchNape = 4 }

    /// <summary>一只手现在处于哪一步。只给本人界面和开发面板看，不能让别的玩家看到。</summary>
    public enum HandPhase
    {
        Holding,    // 托着牌扇
        Exposed,    // 0–2 秒，手正往目标走。带着要藏的牌时，一按下就算在藏牌，警长吹哨就抓得到
        Settled,    // 满 2 秒，已到位；带牌且能藏的话，牌已藏好
        Returning,  // 松开后 0.12 秒收手
        Smoking     // 夹着烟
    }

    public static class HandTiming
    {
        public const float ActionSeconds = 2.0f;
        public const float ReturnSeconds = 0.12f;
        public const int StartingCards = 7;
    }
}
