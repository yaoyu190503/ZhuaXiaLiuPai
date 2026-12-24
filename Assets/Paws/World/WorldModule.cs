using Paws.Shared;

namespace Paws.World
{
    /// <summary>环境组的登记口：把自己的实现填进 PawsFactories。启动时由 App 统一调用。</summary>
    public static class WorldModule
    {
        public static void Register() { PawsFactories.Table = TableView.Create; PawsFactories.SeatCamera = SeatCameraView.Create; }
    }
}
