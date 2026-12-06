/**
 * Cross-platform custom rounded Chinese display & UI font loader (Web FontFace API + WeChat wx.loadFont).
 * Bundles two compact SIL OFL subsetted fonts inside the `art_ui` subpackage (0 KB Main package cost!):
 *   - NaiyouDisplay.ttf (站酷快乐体): playful bubbly casual display titles, Hero CTA, stage badges
 *   - NaiyouRound.ttf   (资源圆体 Heavy): warm plump rounded UI labels, HUD numbers & battle indicators
 */
import { getNativeApi, isMiniGameEnv, resolveAssetPath } from './PlatformApi';

const FALLBACK_STACK = '"PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", sans-serif';

let displayFamily = 'NaiyouDisplay';
let roundFamily = 'NaiyouRound';
let loaded = false;

export function getDisplayFontStack(): string {
  return `"${displayFamily}", "${roundFamily}", ${FALLBACK_STACK}`;
}

export function getRoundFontStack(): string {
  return `"${roundFamily}", ${FALLBACK_STACK}`;
}

export async function loadGameFonts(timeoutMs = 2000): Promise<void> {
  if (loaded) return;
  loaded = true;

  const dispPath = resolveAssetPath('art/ui/fonts/NaiyouDisplay.ttf');
  const roundPath = resolveAssetPath('art/ui/fonts/NaiyouRound.ttf');

  // 1. WeChat / Douyin MiniGame native font loader (called right after `art_ui` subpackage loads)
  if (isMiniGameEnv()) {
    const api = getNativeApi() as { loadFont?: (path: string) => string | null } | null;
    try {
      if (api?.loadFont) {
        const regDisp = api.loadFont(dispPath);
        if (regDisp && typeof regDisp === 'string') displayFamily = regDisp;
        const regRound = api.loadFont(roundPath);
        if (regRound && typeof regRound === 'string') roundFamily = regRound;
      }
    } catch (err) {
      console.warn('[FontLoader] native loadFont warn:', err);
    }
    return;
  }

  // 2. Web / Browser FontFace API
  if (typeof FontFace === 'undefined' || typeof document === 'undefined' || !document.fonts) return;

  const loadOne = async (name: string, url: string) => {
    try {
      const face = new FontFace(name, `url("${url}")`);
      const ready = await face.load();
      document.fonts.add(ready);
    } catch (err) {
      console.warn(`[FontLoader] web FontFace ${name} warn:`, err);
    }
  };

  await Promise.race([
    Promise.all([loadOne(displayFamily, dispPath), loadOne(roundFamily, roundPath)]),
    new Promise<void>((resolve) => setTimeout(resolve, timeoutMs)),
  ]);
}
