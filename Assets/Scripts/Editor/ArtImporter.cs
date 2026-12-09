using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SanGuo.EditorTools
{
    /// <summary>
    /// Style A「瓷玉微缩沙盘」美术与音频资产自动导入规范（v0.3.0）：
    /// - 微信小游戏一律 ASTC 4x4 原尺寸质量 100（含 2048x512 8x2 Veo 丝滑动画图集，绝不降分辨率，mip=false 防发虚）；
    /// - Art/UI/ 下全部 4× 超采商业 UI 皮肤自动绑定精确 9-Slice spriteBorder（杜绝拉伸变形）；
    /// - 音频分级压缩：BGM 立体声 32kHz CompressedInMemory；短 SFX 单声道 44.1kHz DecompressOnLoad 零迟滞。
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 3;

        // 精确 9-Slice 切边表（Vector4 = left, bottom, right, top）
        static readonly Dictionary<string, Vector4> UiBorders = new Dictionary<string, Vector4>
        {
            { "ui_panel_modal",      new Vector4(76, 76, 76, 76) },
            { "ui_panel_lobby_dock", new Vector4(64, 64, 64, 64) },
            { "ui_hud_topbar",       new Vector4(64, 34, 64, 34) },
            { "ui_banner_ribbon",    new Vector4(156, 0, 156, 0) },
            { "ui_btn_jade",         new Vector4(48, 48, 48, 44) },
            { "ui_btn_gold",         new Vector4(48, 48, 48, 44) },
            { "ui_btn_slate",        new Vector4(44, 44, 44, 40) },
            { "ui_btn_crimson",      new Vector4(44, 44, 44, 40) },
            { "ui_card_jade",        new Vector4(52, 54, 52, 48) },
            { "ui_card_mahogany",    new Vector4(52, 54, 52, 48) },
            { "ui_card_gold",        new Vector4(52, 54, 52, 48) },
            { "ui_card_crimson",     new Vector4(52, 54, 52, 48) },
            { "ui_card_rare",        new Vector4(52, 54, 52, 48) },
            { "ui_card_epic",        new Vector4(52, 54, 52, 48) },
            { "ui_card_legend",      new Vector4(52, 54, 52, 48) },
            { "ui_tab_bar",          new Vector4(64, 34, 64, 34) },
            { "ui_tab_active",       new Vector4(44, 46, 44, 42) },
            { "ui_cutin_slash",      new Vector4(36, 22, 36, 22) },
            { "ui_pill_gold",        new Vector4(46, 42, 46, 38) },
            { "ui_pill_tag",         new Vector4(30, 22, 30, 22) },
            { "ui_bar_track",             new Vector4(18, 10, 18, 10) },
            { "ui_bar_fill_jade",         new Vector4(14, 8, 14, 8) },
            { "ui_bar_fill_crimson",      new Vector4(14, 8, 14, 8) },
            { "ui_panel_parchment_inner", new Vector4(56, 56, 56, 56) },
            { "ui_card_stat_ivory",       new Vector4(36, 30, 36, 30) },
            { "ui_btn_hud_circle",        new Vector4(34, 34, 34, 34) },
            { "ui_banner_power_surge",    new Vector4(96, 16, 96, 16) },
        };

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Sfx/")) return;
            var ai = (AudioImporter)assetImporter;
            string f = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool isBgm = f.StartsWith("bgm_");

            ai.forceToMono = !isBgm;
            ai.loadInBackground = isBgm;
            var s = ai.defaultSampleSettings;
            s.preloadAudioData = !isBgm;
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
            ti.filterMode = FilterMode.Bilinear;

            string key = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (UiBorders.TryGetValue(key, out Vector4 border))
                ti.spriteBorder = border;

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
