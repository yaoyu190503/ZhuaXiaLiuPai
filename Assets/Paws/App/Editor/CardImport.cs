using UnityEditor;
using UnityEngine;

namespace Paws.App.Editor
{
    /// <summary>牌面图片放进 Resources/Paws/Cards 就自动套用这套导入设置，不用手动调。</summary>
    sealed class CardImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Paws/Cards/")) return;
            var t = (TextureImporter)assetImporter; t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.ToLarger; /* 不是 2 的整数次幂就压缩不了，拉到 1024×2048，贴到牌上比例不变 */ t.mipmapEnabled = true; t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.maxTextureSize = 2048; t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
