using Paws.Shared;

namespace Paws.Flow
{
    /// <summary>流程组的登记口：把自己的实现填进 PawsFactories。启动时由 App 统一调用。</summary>
    public static class FlowModule
    {
        public static void Register()
        {
            PawsFactories.StartFlow = () => FlowRunner.Ensure().BootReady();
            PawsFactories.TableMenu = (result, block) => FlowRunner.Ensure().AttachTable(result, block);
        }
    }
}
