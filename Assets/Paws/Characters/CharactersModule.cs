using Paws.Shared;

namespace Paws.Characters
{
    /// <summary>动物组的登记口：把自己的实现填进 PawsFactories。启动时由 App 统一调用。</summary>
    public static class CharactersModule
    {
        public static void Register() { PawsFactories.Characters = new AnimalFactory(); PawsFactories.Walkers = new WalkerFactory(); }
    }
}
