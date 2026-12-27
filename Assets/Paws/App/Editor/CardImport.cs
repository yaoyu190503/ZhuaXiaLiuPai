using UnityEditor;
using UnityEngine;

namespace Paws.App.Editor
{
    /// <summary>牌面图片放进 Resources/Paws/Cards 就自动套用这套导入设置，不用手动调。</summary>
    sealed class CardImport : AssetPostprocessor
    {
        public override uint GetVersion() => 6;
        /// <summary>音乐很长，打包时压缩；哨声、铃声、牌声那些短的保持原样，一叫就响。</summary>
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("Resources/Paws/")) return; var a = (AudioImporter)assetImporter; bool song = assetPath.Contains("/Music/"); a.forceToMono = false; a.loadInBackground = song; var s = a.defaultSampleSettings; s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; s.preloadAudioData = true;
            if (!song) { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.PCM; s.quality = 1; a.defaultSampleSettings = s; return; }
            s.loadType = AudioClipLoadType.CompressedInMemory; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .62f; a.defaultSampleSettings = s;
        }
        void OnPreprocessTexture()
        {
            if (assetPath.Contains("Resources/Paws/Places/")) { var p = (TextureImporter)assetImporter; p.mipmapEnabled = true; p.filterMode = FilterMode.Trilinear; p.wrapMode = TextureWrapMode.Clamp; p.maxTextureSize = 512; p.textureCompression = TextureImporterCompression.CompressedHQ; return; }   // “开一局”页上的场景小图
            if (!assetPath.Contains("Resources/Paws/Cards/")) return;
            var t = (TextureImporter)assetImporter; t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.ToLarger; /* 不是 2 的整数次幂就压缩不了，拉到 1024×2048，贴到牌上比例不变 */ t.mipmapEnabled = true; t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.GetSourceTextureWidthAndHeight(out int wide, out int _); t.maxTextureSize = wide > 2048 ? 4096 : 2048;   // 扑克牌、小游戏自己的牌，都是一整副在一张图上
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
