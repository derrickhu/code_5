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
        public override uint GetVersion() => 6;

        // 2× Retina (PPU=200) 精确 9-Slice 切边表（Vector4 = left, bottom, right, top；物理像素加倍，逻辑尺寸 1:1 保持不变，边缘锐度翻倍！）
        static readonly Dictionary<string, Vector4> UiBorders = new Dictionary<string, Vector4>
        {
            { "ui_panel_modal",           new Vector4(152, 152, 152, 152) },
            { "ui_panel_lobby_dock",      new Vector4(128, 128, 128, 128) },
            { "ui_hud_topbar",            new Vector4(128, 68, 128, 68) },
            { "ui_banner_ribbon",         new Vector4(312, 0, 312, 0) },
            { "ui_btn_jade",              new Vector4(64, 52, 64, 52) },
            { "ui_btn_gold",              new Vector4(96, 56, 96, 56) },
            { "ui_btn_slate",             new Vector4(64, 52, 64, 52) },
            { "ui_btn_crimson",           new Vector4(64, 52, 64, 52) },
            { "ui_banner_pass_gold",      new Vector4(96, 48, 96, 48) },
            { "ui_banner_profile_herald", new Vector4(56, 36, 108, 36) },
            { "ui_chest_crystal_blue",    new Vector4(72, 72, 72, 72) },
            { "ui_chest_crystal_gold",    new Vector4(72, 72, 72, 72) },
            { "ui_chest_crystal_amethyst",new Vector4(72, 72, 72, 72) },
            { "ui_chest_empty_frosted",   new Vector4(56, 56, 56, 56) },
            { "ui_frosted_pill",          new Vector4(68, 28, 68, 28) },
            { "ui_card_jade",             new Vector4(104, 108, 104, 96) },
            { "ui_card_mahogany",         new Vector4(104, 108, 104, 96) },
            { "ui_card_gold",             new Vector4(104, 108, 104, 96) },
            { "ui_card_crimson",          new Vector4(104, 108, 104, 96) },
            { "ui_card_rare",             new Vector4(104, 108, 104, 96) },
            { "ui_card_epic",             new Vector4(104, 108, 104, 96) },
            { "ui_card_legend",           new Vector4(104, 108, 104, 96) },
            { "ui_tab_bar",               new Vector4(112, 24, 112, 52) },
            { "ui_tab_active",            new Vector4(64, 54, 64, 54) },
            { "ui_cutin_slash",           new Vector4(72, 44, 72, 44) },
            { "ui_pill_gold",             new Vector4(92, 84, 92, 76) },
            { "ui_pill_tag",              new Vector4(60, 44, 60, 44) },
            { "ui_bar_track",             new Vector4(36, 20, 36, 20) },
            { "ui_bar_fill_jade",         new Vector4(28, 16, 28, 16) },
            { "ui_bar_fill_crimson",      new Vector4(28, 16, 28, 16) },
            { "ui_panel_parchment_inner", new Vector4(112, 112, 112, 112) },
            { "ui_card_stat_ivory",       new Vector4(72, 60, 72, 60) },
            { "ui_btn_hud_circle",        new Vector4(68, 68, 68, 68) },
            { "ui_banner_power_surge",    new Vector4(192, 32, 192, 32) },
        };

        // 同批生成的 2× Retina 非九宫格圆形徽章/光环（统一 PPU=200）
        static readonly HashSet<string> Retina2xUiExtras = new HashSet<string>
        {
            "ui_ult_medallion", "ui_ult_medallion_ready", "ui_btn_close",
            "ui_prod_ring", "ui_badge_ring", "ui_radial_ring", "ui_arrow_nav", "ui_notif_dot",
            "ui_hud_circle_frosted", "ui_battle_timer_crest",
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
            string lowerPath = assetPath.Replace('\\', '/').ToLowerInvariant();
            bool isWorldMiniature =
                lowerPath.Contains("/resources/art/buildings/") ||
                lowerPath.Contains("/resources/art/tokens/") ||
                (lowerPath.Contains("/resources/art/units/") && !lowerPath.EndsWith("_anim.png"));

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            // 世界沙盘微缩建筑/兵种/地块令牌在手机端需缩小 4~6 倍渲染：开启 Mipmap + Trilinear + 4x Aniso + 负 MipBias 彻底消除锯齿闪烁与发糊
            // 2D UI 皮肤、封面与帧图集仍保持 mipmapEnabled=false 确保像素级锐利且零帧间渗色
            ti.mipmapEnabled = isWorldMiniature;
            if (isWorldMiniature)
            {
                ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                ti.mipMapsPreserveCoverage = true;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 4;
                ti.mipMapBias = -0.45f;
            }
            else
            {
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 1;
                ti.mipMapBias = 0f;
            }
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            ti.wrapMode = TextureWrapMode.Clamp;

            string key = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (UiBorders.TryGetValue(key, out Vector4 border))
            {
                ti.spriteBorder = border;
                ti.spritePixelsToUnits = 200f;
            }
            else if (Retina2xUiExtras.Contains(key))
            {
                ti.spritePixelsToUnits = 200f;
            }
            else
            {
                ti.spritePixelsToUnits = 100f;
            }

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
