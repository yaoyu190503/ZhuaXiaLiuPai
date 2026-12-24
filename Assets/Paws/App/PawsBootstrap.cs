using UnityEngine;

namespace Paws.App
{
    public static class PawsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Register()
        {
            Paws.World.WorldModule.Register(); Paws.Characters.CharactersModule.Register();
            Paws.Hands.HandsModule.Register(); Paws.Flow.FlowModule.Register();
        }
    }
}
