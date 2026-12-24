using UnityEngine;
using UnityEngine.SceneManagement;
using Paws.Core;
using Paws.Shared;

namespace Paws.App
{
    /// <summary>启动场景。</summary>
    public sealed class BootScene : MonoBehaviour
    {
        void Start() { if (PawsFactories.StartFlow != null) PawsFactories.StartFlow(); else SceneManager.LoadScene(PawsScenes.Table); }
    }
}
