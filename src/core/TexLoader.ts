import * as PIXI from 'pixi.js';
import { createNativeImage, resolveAssetPath } from './PlatformApi';

export const ART_KEYS: Record<string, string> = {
  loading_cover: 'art/loading_cover.jpg',
  loading_bar_fill: 'art/loading_bar_fill.png',
  loading_bar_head: 'art/loading_bar_head.png',
  bg_cream_tray: 'art/stage/bg_cream_tray_bleed.jpg',
  bg_home_shop: 'art/bg_home_shop.jpg',
  logo_naiyou: 'art/ui/logo_naiyou.png',
  cadpa_8: 'art/cadpa_8.png',
  // Bespoke Hand-Painted Patisserie Home UI Art (zero programmatic flat boxes!)
  ui_home_play_btn: 'art/ui/ui_home_play_btn.png',
  ui_home_stage_plaque: 'art/ui/ui_home_stage_plaque.png',
  ui_home_hud_pill: 'art/ui/ui_home_hud_pill.png',
  ui_home_widget_frame: 'art/ui/ui_home_widget_frame.png',
  ui_home_widget_ribbon_rose: 'art/ui/ui_home_widget_ribbon_rose.png',
  ui_home_widget_ribbon_gold: 'art/ui/ui_home_widget_ribbon_gold.png',
  ui_arrow_left: 'art/ui/ui_arrow_left.png',
  ui_arrow_right: 'art/ui/ui_arrow_right.png',
  ui_home_dock_bar: 'art/ui/ui_home_dock_bar.png',
  // 4x Supersampled 9-Slice Commercial Patisserie UI Kit
  ui_panel_modal: 'art/ui/ui_panel_modal.png',
  ui_banner_rose: 'art/ui/ui_banner_rose.png',
  ui_banner_gold: 'art/ui/ui_banner_gold.png',
  ui_card_cream: 'art/ui/ui_card_cream.png',
  ui_card_active: 'art/ui/ui_card_active.png',
  ui_card_gold: 'art/ui/ui_card_gold.png',
  ui_well_inset: 'art/ui/ui_well_inset.png',
  ui_pill_hud: 'art/ui/ui_pill_hud.png',
  ui_dock_bar: 'art/ui/ui_dock_bar.png',
  ui_hero_crest: 'art/ui/ui_hero_crest.png',
  ui_widget_badge: 'art/ui/ui_widget_badge.png',
  ui_btn_close: 'art/ui/ui_btn_close.png',
  ui_bar_bg: 'art/ui/ui_bar_bg.png',
  ui_bar_rose: 'art/ui/ui_bar_rose.png',
  ui_bar_gold: 'art/ui/ui_bar_gold.png',
  ui_bar_mint: 'art/ui/ui_bar_mint.png',
  ui_btn_rose: 'art/ui/ui_btn_rose.png',
  ui_btn_gold: 'art/ui/ui_btn_gold.png',
  ui_btn_mint: 'art/ui/ui_btn_mint.png',
  ui_btn_sky: 'art/ui/ui_btn_sky.png',
  ui_btn_purple: 'art/ui/ui_btn_purple.png',
  ui_btn_cream: 'art/ui/ui_btn_cream.png',
  // Studio Universal Rewarded Video Ad Kit & High-Contrast Battle Cannon Bays
  ui_btn_ad_emerald: 'art/ui/ui_btn_ad_emerald.png',
  ui_btn_ad_gold: 'art/ui/ui_btn_ad_gold.png',
  ui_btn_ad_purple: 'art/ui/ui_btn_ad_purple.png',
  ui_btn_soft_cream: 'art/ui/ui_btn_soft_cream.png',
  icon_ad_video_white: 'art/ui/icon_ad_video_white.png',
  icon_ad_video_gold: 'art/ui/icon_ad_video_gold.png',
  icon_play_jewel: 'art/ui/icon_play_jewel.png',
  ui_slot_pedestal: 'art/ui/ui_slot_pedestal.png',
  ui_slot_pedestal_tight: 'art/ui/ui_slot_pedestal_tight.png',
  ui_queue_bay: 'art/ui/ui_queue_bay.png',
  ui_queue_bay_match: 'art/ui/ui_queue_bay_match.png',
  ui_queue_bay_merge: 'art/ui/ui_queue_bay_merge.png',
  ui_booster_pad_stock: 'art/ui/ui_booster_pad_stock.png',
  ui_booster_pad_ad: 'art/ui/ui_booster_pad_ad.png',
  ui_booster_pad_urgent: 'art/ui/ui_booster_pad_urgent.png',
  // Core gameplay sprites
  pet_pink_cat: 'art/pet_pink_cat.png',
  pet_blue_bunny: 'art/pet_blue_bunny.png',
  pet_gold_duck: 'art/pet_gold_duck.png',
  pet_mint_bear: 'art/pet_mint_bear.png',
  pet_purple_taro: 'art/pet_purple_taro.png',
  pet_boss_jelly: 'art/pet_boss_jelly.png',
  pet_kitten_bubble: 'art/pet_kitten_bubble.png',
  blaster_pink: 'art/blaster_pink.png',
  blaster_blue: 'art/blaster_blue.png',
  blaster_gold: 'art/blaster_gold.png',
  blaster_mint: 'art/blaster_mint.png',
  blaster_purple: 'art/blaster_purple.png',
  blaster_mystery_box: 'art/blaster_mystery_box.png',
  blaster_lv2_crown: 'art/blaster_lv2_crown.png',
  blaster_lv2_pink: 'art/ui/blaster_lv2_pink.png',
  blaster_lv2_blue: 'art/ui/blaster_lv2_blue.png',
  blaster_lv2_gold: 'art/ui/blaster_lv2_gold.png',
  blaster_lv2_mint: 'art/ui/blaster_lv2_mint.png',
  blaster_lv2_purple: 'art/ui/blaster_lv2_purple.png',
  blaster_lv3_unicorn: 'art/blaster_lv3_unicorn.png',
  overlay_frost_slot: 'art/stage/overlay_frost_slot.png',
  icon_cream_jar: 'art/ui/icon_cream_jar_hd.png',
  icon_workshop_badge: 'art/icon_workshop_badge.png',
  icon_coin: 'art/icon_coin.png',
  icon_star: 'art/icon_star.png',
  icon_checkin: 'art/ui/icon_checkin_hd.png',
  icon_quest: 'art/ui/icon_quest_hd.png',
  icon_gacha: 'art/ui/icon_gacha_hd.png',
  icon_challenge_trophy: 'art/ui/icon_challenge_trophy.png',
  icon_home_house: 'art/icon_home_house.png',
  icon_booster_shuffle: 'art/icon_booster_shuffle.png',
  icon_booster_rainbow: 'art/icon_booster_rainbow.png',
  icon_booster_hammer: 'art/icon_booster_hammer.png',
  icon_map_scroll: 'art/icon_map_scroll.png',
  icon_welfare_bag: 'art/icon_welfare_bag.png',
  icon_settings_gear: 'art/ui/icon_settings_gear_hd.png',
  charm_macaron_cat: 'art/stage/charm_macaron_cat.png',
  charm_star_bunny: 'art/stage/charm_star_bunny.png',
  charm_pudding_duck: 'art/stage/charm_pudding_duck.png',
  charm_unicorn_crown: 'art/stage/charm_unicorn_crown.png',
};

const texCache = new Map<string, PIXI.Texture>();

export function getLoadedTexture(key: string): PIXI.Texture {
  return texCache.get(key) ?? PIXI.Texture.WHITE;
}

export function isTextureLoaded(key: string): boolean {
  const t = texCache.get(key);
  return Boolean(t && t.baseTexture.valid && t.width > 8 && t.height > 8);
}

/**
 * 通用本地贴图解码器：微信真机严禁走 PIXI.Assets.load / fetch，
 * 统一使用 wx.createImage() + 8 秒单图超时 + 尺寸>8校验。
 */
export function loadSingleTexture(key: string, relPath: string, timeoutMs = 8000): Promise<PIXI.Texture> {
  if (isTextureLoaded(key)) {
    return Promise.resolve(texCache.get(key)!);
  }
  const src = resolveAssetPath(relPath);
  return new Promise((resolve) => {
    const img = createNativeImage();
    if (!img) {
      resolve(PIXI.Texture.WHITE);
      return;
    }

    let settled = false;
    const timer = setTimeout(() => {
      if (settled) return;
      settled = true;
      console.warn('[TexLoader] timeout:', src);
      resolve(PIXI.Texture.WHITE);
    }, timeoutMs);

    const finish = (tex: PIXI.Texture) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      if (tex !== PIXI.Texture.WHITE) texCache.set(key, tex);
      resolve(tex);
    };

    const accept = (): boolean => {
      const w = Number(img.width || img.naturalWidth || 0);
      const h = Number(img.height || img.naturalHeight || 0);
      if (w <= 8 || h <= 8) return false;
      try {
        const bt = PIXI.BaseTexture.from(img);
        finish(new PIXI.Texture(bt));
      } catch {
        finish(PIXI.Texture.WHITE);
      }
      return true;
    };

    img.onload = () => {
      if (accept()) return;
      setTimeout(() => {
        if (!accept()) finish(PIXI.Texture.WHITE);
      }, 60);
    };
    img.onerror = () => {
      console.warn('[TexLoader] onerror:', src);
      finish(PIXI.Texture.WHITE);
    };
    img.src = src;
  });
}

export async function preloadAllArt(onProgress?: (p: number) => void): Promise<Map<string, PIXI.Texture>> {
  const entries = Object.entries(ART_KEYS);
  let done = 0;
  // 控制并发为 4 路，兼顾微信真机与鸿蒙解码队列稳定
  const concurrency = 4;
  let cursor = 0;

  const worker = async () => {
    while (cursor < entries.length) {
      const idx = cursor++;
      const [key, path] = entries[idx];
      await loadSingleTexture(key, path);
      done++;
      onProgress?.(done / entries.length);
    }
  };

  await Promise.all([worker(), worker(), worker(), worker()].slice(0, concurrency));
  return texCache;
}
