using Paws.Core;
using Paws.Shared;

namespace Paws.World
{
    /// <summary>环境组的登记口：把自己的实现填进 PawsFactories。启动时由 App 统一调用。</summary>
    public static class WorldModule
    {
        public static void Register()
        {
            PawsFactories.Table = TableView.Create; PawsFactories.PlainTable = TableView.CreatePlain; PawsFactories.SeatCamera = SeatCameraView.Create; PawsFactories.Hall = HallView.Create;
            GameSettings.MarkConnected(nameof(GameSettings.LookSpeed)); GameSettings.MarkConnected(nameof(GameSettings.FieldOfView)); GameSettings.MarkConnected(nameof(GameSettings.ReduceShake));
        }
    }
}
