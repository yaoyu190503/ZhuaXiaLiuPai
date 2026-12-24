using UnityEngine;

namespace Paws.App
{
    /// <summary>
    /// 警长的哨声：带小球的警哨，制作人 2026-12-24 试听后选的 0 号。
    /// 一口气 0.92 秒，小球每秒转 36 圈，音高和响度跟着抖，所以有“咕噜噜”的感觉。这是故意的，不是断了。
    /// 声音是自己合成的（配方在 tools/whistle.py），存成不压缩的文件，进游戏后和试听时一模一样。
    /// 想换：替换 Shared/Resources/Paws/Whistle.wav；长短变了，SheriffTiming.ShoutSeconds 也要跟着改。
    /// </summary>
    public static class Whistle
    {
        static AudioClip clip;
        public static AudioClip Clip { get { if (clip == null) { clip = Resources.Load<AudioClip>("Paws/Whistle"); if (clip == null) Debug.LogError("缺少哨声 Resources/Paws/Whistle.wav"); } return clip; } }
    }
}
