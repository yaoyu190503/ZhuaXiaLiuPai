using System;

namespace Paws.Core
{
    /// <summary>大堂里一个人站在哪里、看着哪边。联机时一秒要传十几次，所以压得很小：一次 8 个字节。单位米、度，低头是正的。</summary>
    public struct WalkSpot
    {
        public float X, Z, Yaw, Pitch;
        /// <summary>坐在几号位子上，0 是站着。前 Stools 号是二十一点桌边的吧凳。</summary>
        public int Seat; public const int Stools = 6;
        public WalkSpot(float x, float z, float yaw, float pitch = 0, int seat = 0) { X = x; Z = z; Yaw = yaw; Pitch = pitch; Seat = seat; }
        /// <summary>传过去看不出差别，就不用再传。</summary>
        public bool Same(WalkSpot o) => Seat == o.Seat && Math.Abs(X - o.X) < .01f && Math.Abs(Z - o.Z) < .01f && Math.Abs(Turn(Yaw - o.Yaw)) < .5f && Math.Abs(Pitch - o.Pitch) < 1f;
        /// <summary>转成 -180 到 180。</summary>
        public static float Turn(float a) { a %= 360; return a > 180 ? a - 360 : a < -180 ? a + 360 : a; }
    }
}
