namespace Paws.Shared
{
    /// <summary>开发用的按键和面板开不开：编辑器、开发版、专门用来自查的包里开着，发给别人玩的正式版关着。</summary>
    public static class PawsDev
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static bool On => true;
#else
        public static bool On => false;
#endif
    }
}
