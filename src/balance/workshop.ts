// @size-exempt
import type { WorkshopBuffs } from '../sim/types';

export const MAX_WORKSHOP_LV = 15;
export const OFFLINE_CAP_MINUTES = 480; // 8 hours

export interface DecorThemeSpec {
  id: string;
  name: string;
  costCoins: number;
  cardTint: number;
  borderHex: number;
  badgeText: string;
}

export const DECOR_THEMES: readonly DecorThemeSpec[] = [
  { id: 'decor_strawberry', name: '经典草莓奶霜', costCoins: 0, cardTint: 0xfff8fb, borderHex: 0xf7d5e4, badgeText: '初始款' },
  { id: 'decor_seasalted', name: '海盐苏打云朵', costCoins: 220, cardTint: 0xf2fbff, borderHex: 0xbce3ff, badgeText: '奶油贴钻' },
  { id: 'decor_caramel', name: '焦糖布丁茶话', costCoins: 280, cardTint: 0xfffaf0, borderHex: 0xffe0a3, badgeText: '奶油贴钻' },
  { id: 'decor_aurora', name: '香芋极光梦境', costCoins: 360, cardTint: 0xf9f3ff, borderHex: 0xdfc4ff, badgeText: '极光闪粉' },
  { id: 'decor_sakura', name: '樱花和果子亭', costCoins: 450, cardTint: 0xfff3f7, borderHex: 0xffbed6, badgeText: '限定花瓣' },
  { id: 'decor_starry', name: '星空水晶殿堂', costCoins: 560, cardTint: 0xf0f4ff, borderHex: 0xc2d0ff, badgeText: '典藏星芒' },
] as const;

export function getBlasterChargeUpgradeCost(currentLv: number): number {
  if (currentLv >= MAX_WORKSHOP_LV) return 0;
  return Math.round((140 * Math.pow(1.38, currentLv - 1)) / 10) * 10;
}

export function getKittenNestUpgradeCost(currentLv: number): number {
  if (currentLv >= MAX_WORKSHOP_LV) return 0;
  return Math.round((120 * Math.pow(1.37, currentLv - 1)) / 10) * 10;
}

/**
 * Soft-capped Workshop buffs: meaningful feel upgrade without ever inflating past level design bounds!
 */
export function computeWorkshopBuffs(blasterChargeLv: number, kittenNestLv: number): WorkshopBuffs {
  const bLv = Math.max(1, Math.min(MAX_WORKSHOP_LV, blasterChargeLv));
  const nLv = Math.max(1, Math.min(MAX_WORKSHOP_LV, kittenNestLv));
  const bProg = (bLv - 1) / (MAX_WORKSHOP_LV - 1); // 0..1
  const nProg = (nLv - 1) / (MAX_WORKSHOP_LV - 1); // 0..1

  return {
    lv2MergeBonusAmmo: 0,
    lv2FireRateMul: Number((1.0 - bProg * 0.28).toFixed(3)),      // 1.0 -> 0.72 (faster Lv.2 Crown Gatling)
    lv3FireRateMul: Number((1.0 - bProg * 0.28).toFixed(3)),      // 1.0 -> 0.72 (faster Lv.3 Unicorn)
    dangerSlowdownFactor: Number((0.72 - nProg * 0.12).toFixed(3)), // 0.72 -> 0.60
    openingLuckyChance: Number((bProg * 0.28).toFixed(3)),        // 0 -> 28%
  };
}

/** 8-hour Offline Cream Jar cap (coins). */
export function getOfflineJarCapacity(kittenNestLv: number): number {
  const nLv = Math.max(1, Math.min(MAX_WORKSHOP_LV, kittenNestLv));
  return 80 + (nLv - 1) * 24; // 80 -> 416 coins
}

/**
 * Compute currently claimable offline Cream Jar coins (gentle minimum floor of 25 coins after >= 5m or demo preview).
 */
export function computeOfflineJarCoins(lastClaimAtMs: number, nowMs: number, kittenNestLv: number): {
  coins: number;
  fillRatio: number;
  elapsedMinutes: number;
} {
  const cap = getOfflineJarCapacity(kittenNestLv);
  const elapsedMinutes = Math.max(0, (nowMs - lastClaimAtMs) / 60000);
  const ratio = Math.min(1, elapsedMinutes / OFFLINE_CAP_MINUTES);
  const coins = Math.floor(cap * ratio);
  return { coins, fillRatio: ratio, elapsedMinutes };
}
