using Paws.Core;
using Paws.Shared;

namespace Paws.Hands
{
    /// <summary>动作组的登记口：把自己的实现填进 PawsFactories。启动时由 App 统一调用。</summary>
    public static class HandsModule
    {
        public static void Register() { PawsFactories.Hands = HandsController.Create; GameSettings.MarkConnected(nameof(GameSettings.Smoke)); }
    }
}
