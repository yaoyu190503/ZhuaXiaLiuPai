using System;
using System.Linq;
using UnityEngine;
using Paws.Core;

namespace Paws.App
{
    public static class PawsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Register()
        {
            Paws.World.WorldModule.Register(); Paws.Characters.CharactersModule.Register();
            Paws.Hands.HandsModule.Register(); Paws.Flow.FlowModule.Register(); if (Application.isPlaying) { VoiceHub.Ensure(); MusicPlayer.Ensure(); }
            // 接进来的小游戏：样品平时不露面，自动检查时、或者加上 -partySample 才看得到
            if (Application.isPlaying) PartyGames.Samples = Environment.GetCommandLineArgs().Any(a => a == "-partySample" || a == "-flowSelfTest" || a == "-netSelfTest" || a == "-partySelfTest"); PartyHost.Log = s => Debug.LogError(s); foreach (string s in PartyGames.All.Count >= 0 ? PartyGames.Problems : null) Debug.LogError("小游戏接不进来：" + s);
        }
    }
}
