// @size-exempt
/**
 * 统一竖屏全屏满画幅视口指标（Web + 微信/抖音小游戏双端同源）
 * - 标准 9:16：logicW = 1080, logicH = 1920
 * - 全面屏 19.5:9 / 20:9 / 21:9：锁宽 1080，logicH 满屏延展至 2337~2520，彻底消灭上下留白！
 * - 桌面宽屏：外层居中 9:16 手机框（Pillarbox）
 */
export const DESIGN_W = 1080;
export const DESIGN_H = 1920;

export interface ViewportMetrics {
  logicW: number;
  logicH: number;
  safeTop: number;
  safeBottom: number;
  capsuleAvoidRightX: number;
  /** Vertical offset to center fixed 1080x1920 playfield geometry inside tall screens */
  centerOffsetY: number;
  /** Physical canvas & scale (used by wxMain) */
  realW: number;
  realH: number;
  scale: number;
  offsetX: number;
  offsetY: number;
}

export function computePortraitViewport(opts: {
  screenW: number;
  screenH: number;
  dpr: number;
  statusBarPx?: number;
  capBottomPx?: number;
  capLeftPx?: number;
  bottomInsetPx?: number;
}): ViewportMetrics {
  const sw = Math.max(1, opts.screenW);
  const sh = Math.max(1, opts.screenH);
  const dpr = Math.min(2, Math.max(1, opts.dpr || 1));
  const realW = Math.round(sw * dpr);
  const realH = Math.round(sh * dpr);
  const aspect = sh / sw; // > 1.778 means tall portrait phone (19.5:9 = 2.164, 20:9 = 2.222)

  // Tall / standard portrait: width-locked FULL-HEIGHT canvas (ZERO top/bottom letterbox!)
  if (aspect >= 16 / 9 - 0.02) {
    const scale = realW / DESIGN_W;
    const logicW = DESIGN_W;
    const logicH = Math.max(DESIGN_H, Math.round(realH / scale));
    const pxToLogic = (px: number) => Math.round((px * dpr) / scale);

    const statusLogic = pxToLogic(opts.statusBarPx ?? 0);
    const capBottomLogic = pxToLogic(opts.capBottomPx ?? 0);
    const capLeftLogic = opts.capLeftPx && opts.capLeftPx > 0 ? pxToLogic(opts.capLeftPx) : DESIGN_W;
    const rawBottomLogic = pxToLogic(opts.bottomInsetPx ?? 0);

    // Tall phones (19.5:9+): place top HUD comfortably below status bar / capsule for full 1080px width!
    // Standard 9:16: keep HUD compact at top and horizontally avoid capsule on right.
    const isTall = logicH >= 2080;
    let safeTop: number;
    let capsuleAvoidRightX = DESIGN_W;

    if (capBottomLogic > 0) {
      if (isTall) {
        safeTop = Math.min(250, capBottomLogic + 16);
        capsuleAvoidRightX = DESIGN_W;
      } else {
        safeTop = Math.max(24, statusLogic + 10);
        capsuleAvoidRightX = Math.max(760, Math.min(DESIGN_W, capLeftLogic - 14));
      }
    } else {
      safeTop = isTall ? Math.max(76, statusLogic + 16) : Math.max(24, statusLogic + 10);
    }

    const safeBottom = rawBottomLogic > 0 ? Math.min(110, rawBottomLogic + 8) : isTall ? 46 : 16;
    const centerOffsetY = Math.round((logicH - DESIGN_H) * 0.5);

    return {
      logicW,
      logicH,
      safeTop,
      safeBottom,
      capsuleAvoidRightX,
      centerOffsetY,
      realW,
      realH,
      scale,
      offsetX: 0,
      offsetY: 0,
    };
  }

  // Widescreen / iPad fallback: centered 9:16 Pillarbox
  const scale = Math.min(realW / DESIGN_W, realH / DESIGN_H);
  const offsetX = Math.round((realW - DESIGN_W * scale) * 0.5);
  const offsetY = Math.round((realH - DESIGN_H * scale) * 0.5);
  return {
    logicW: DESIGN_W,
    logicH: DESIGN_H,
    safeTop: 26,
    safeBottom: 16,
    capsuleAvoidRightX: DESIGN_W,
    centerOffsetY: 0,
    realW,
    realH,
    scale,
    offsetX,
    offsetY,
  };
}
