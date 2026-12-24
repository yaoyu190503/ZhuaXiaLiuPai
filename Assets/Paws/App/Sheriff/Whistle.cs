using UnityEngine;

namespace Paws.App
{
    /// <summary>
    /// 警长的哨声：“体育老师铁哨”，制作人 2026-12-24 从六种里挑的 5 号。
    /// 一口气吹到底，1.3 秒，带吹气声和很轻的颤动。
    /// 声音是自己合成的（配方在 tools/whistle.py），存成不压缩的文件，进游戏后和试听时一模一样。
    /// 想换：替换 Shared/Resources/Paws/Whistle.wav；长短变了，SheriffTiming.ShoutSeconds 也要跟着改。
    /// </summary>
    public static class Whistle
    {
        static AudioClip clip;
        public static AudioClip Clip { get { if (clip == null) { clip = Resources.Load<AudioClip>("Paws/Whistle"); if (clip == null) Debug.LogError("缺少哨声 Resources/Paws/Whistle.wav"); } return clip; } }
    }
}
