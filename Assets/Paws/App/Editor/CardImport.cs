using UnityEditor;
using UnityEngine;

namespace Paws.App.Editor
{
    /// <summary>牌面图片放进 Resources/Paws/Cards 就自动套用这套导入设置，不用手动调。</summary>
    sealed class CardImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Paws/Cards/")) return;
            var t = (TextureImporter)assetImporter; t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.None; t.mipmapEnabled = true; t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.maxTextureSize = 2048; t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
