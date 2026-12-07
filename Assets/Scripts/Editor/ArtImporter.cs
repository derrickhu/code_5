using UnityEditor;
using UnityEngine;

namespace SanGuo.EditorTools
{
    /// <summary>
    /// Style A「瓷玉微缩沙盘」美术与音频资产自动导入规范：
    /// - 微信小游戏一律 ASTC 4x4 原尺寸质量 100（绝不降分辨率换包体，mip=false 防真机发虚）；
    /// - 音频分级压缩：BGM 立体声 32kHz CompressedInMemory；短 SFX 单声道 44.1kHz DecompressOnLoad 零迟滞。
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Sfx/")) return;
            var ai = (AudioImporter)assetImporter;
            string f = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool isBgm = f.StartsWith("bgm_");

            ai.forceToMono = !isBgm;
            ai.loadInBackground = isBgm;
            var s = ai.defaultSampleSettings;
            s.loadType = isBgm ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = isBgm ? 0.38f : 0.72f;
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            s.sampleRateOverride = isBgm ? 32000u : 44100u;
            ai.defaultSampleSettings = s;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            ti.wrapMode = TextureWrapMode.Clamp;

            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "WeixinMiniGame",
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.ASTC_4x4,
                textureCompression = TextureImporterCompression.CompressedHQ,
                compressionQuality = 100,
            });
        }
    }
}
