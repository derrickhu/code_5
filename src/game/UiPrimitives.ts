// @size-exempt
/**
 * 《奶油泡泡屋》v1.1 商业级 4× 超采样 9-Slice 美术 UI 渲染原语库
 * 全部面板、卡片、按钮、标题缎带、顶栏胶囊、进度槽与关闭勋章均由 NineSlicePlane 驱动，
 * 彻底告别代码画扁平圆角白框！
 */
import * as PIXI from 'pixi.js';
import { getDisplayFontStack, getRoundFontStack } from '../core/FontLoader';
import { getLoadedTexture, isTextureLoaded } from '../core/TexLoader';
import { vibrateLight } from '../core/PlatformApi';

export const FONT_STACK = '"NaiyouRound", "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", sans-serif';

export type JellyButtonTone =
  | 'primary'
  | 'gold'
  | 'mint'
  | 'purple'
  | 'cream'
  | 'sky'
  | 'soft'
  | 'ad_emerald'
  | 'ad_gold'
  | 'ad_purple'
  | 'disabled';

interface ButtonSkinMeta {
  texKey: string;
  text: number;
  stroke?: number;
  defaultIcon?: string;
}

const BUTTON_SKIN: Record<JellyButtonTone, ButtonSkinMeta> = {
  primary:    { texKey: 'ui_btn_rose',       text: 0xffffff, stroke: 0x7d1c43 },
  gold:       { texKey: 'ui_btn_gold',       text: 0x5c2c02, stroke: 0xfff5c4 },
  mint:       { texKey: 'ui_btn_mint',       text: 0xffffff, stroke: 0x105c42 },
  sky:        { texKey: 'ui_btn_sky',        text: 0xffffff, stroke: 0x144b7d },
  purple:     { texKey: 'ui_btn_purple',     text: 0xffffff, stroke: 0x3f1b7c },
  cream:      { texKey: 'ui_btn_cream',      text: 0x6b3248 },
  soft:       { texKey: 'ui_btn_soft_cream', text: 0x805050 },
  ad_emerald: { texKey: 'ui_btn_ad_emerald', text: 0xffffff, stroke: 0x064f2c, defaultIcon: 'icon_ad_video_white' },
  ad_gold:    { texKey: 'ui_btn_ad_gold',    text: 0x592900, stroke: 0xfff6cc, defaultIcon: 'icon_ad_video_gold' },
  ad_purple:  { texKey: 'ui_btn_ad_purple',  text: 0xffffff, stroke: 0x35126e, defaultIcon: 'icon_ad_video_white' },
  disabled:   { texKey: 'ui_btn_soft_cream', text: 0x997c84 },
};

/** Build a crisp 9-slice skinned UI element (graceful tinted fallback if texture not decoded yet). */
export function createNineSlice(
  texKey: string,
  x: number,
  y: number,
  w: number,
  h: number,
  left: number,
  top: number,
  right: number,
  bottom: number,
): PIXI.DisplayObject {
  if (isTextureLoaded(texKey)) {
    const tex = getLoadedTexture(texKey);
    const l = Math.min(left, Math.floor(tex.width * 0.45), Math.floor(w * 0.45));
    const r = Math.min(right, Math.floor(tex.width * 0.45), Math.floor(w * 0.45));
    const t = Math.min(top, Math.floor(tex.height * 0.45), Math.floor(h * 0.45));
    const b = Math.min(bottom, Math.floor(tex.height * 0.45), Math.floor(h * 0.45));
    const plane = new PIXI.NineSlicePlane(tex, l, t, r, b);
    plane.position.set(x, y);
    plane.width = Math.max(2, w);
    plane.height = Math.max(2, h);
    return plane;
  }
  const g = new PIXI.Graphics();
  g.lineStyle(3, 0xd8a8b8, 1);
  g.beginFill(0xfffaf4, 1);
  g.drawRoundedRect(x, y, w, h, Math.min(28, h * 0.4));
  g.endFill();
  return g;
}

/** Double-layer strawberry-ceramic + warm porcelain parchment modal with gold corner filigree. */
export function createModalPanel(x: number, y: number, w: number, h: number): PIXI.DisplayObject {
  return createNineSlice('ui_panel_modal', x, y, w, h, 72, 72, 72, 72);
}

/** Tactile glazed pastry card (cream porcelain / active rose / champagne gold). */
export function createPastryCard(kind: 'cream' | 'active' | 'gold', x: number, y: number, w: number, h: number): PIXI.DisplayObject {
  const key = kind === 'active' ? 'ui_card_active' : kind === 'gold' ? 'ui_card_gold' : 'ui_card_cream';
  return createNineSlice(key, x, y, w, h, 48, 48, 48, 52);
}

/** Warm recessed almond-cream inset tray for stats / rewards / sub-sections. */
export function createInsetWell(x: number, y: number, w: number, h: number): PIXI.DisplayObject {
  return createNineSlice('ui_well_inset', x, y, w, h, 44, 44, 44, 44);
}

/** Hand-painted brushed antique-gold & vanilla porcelain HUD resource pill (9-slice stretched smoothly at native aspect!). */
export function createHudPill(x: number, y: number, w: number, h: number): PIXI.DisplayObject {
  if (isTextureLoaded('ui_home_hud_pill')) {
    const tex = getLoadedTexture('ui_home_hud_pill');
    const s = h / tex.height;
    const rawW = Math.max(tex.width * 0.6, w / s);
    const plane = new PIXI.NineSlicePlane(tex, 88, 0, 88, 0);
    plane.width = rawW;
    plane.height = tex.height;
    plane.scale.set(s);
    plane.position.set(x, y);
    return plane;
  }
  return createNineSlice('ui_pill_hud', x, y, w, h, 44, 0, 44, 0);
}

/** Hand-painted scalloped rose-gold porcelain saucer frame for side activity icons & settings medallion! */
export function createWidgetBadge(x: number, y: number, w: number, h: number): PIXI.DisplayObject {
  if (isTextureLoaded('ui_home_widget_frame')) {
    const sp = new PIXI.Sprite(getLoadedTexture('ui_home_widget_frame'));
    sp.position.set(x, y);
    sp.width = w;
    sp.height = h;
    return sp;
  }
  return createNineSlice('ui_widget_badge', x, y, w, h, 36, 36, 36, 40);
}

/** Hand-painted French patisserie carved rosewood scrollwork & cream-marble bottom navigation counter bar! */
export function createDockBar(x: number, y: number, w: number, h: number): PIXI.DisplayObject {
  if (isTextureLoaded('ui_home_dock_bar')) {
    const c = new PIXI.Container();
    c.position.set(x, y);
    const tex = getLoadedTexture('ui_home_dock_bar');
    const barScale = w / tex.width;
    const barH = Math.round(tex.height * barScale);
    // Warm cream marble extension beneath the painted bar so tall phones (Home Indicator safeBottom) stay 100% seamless!
    if (h > barH - 6) {
      const ext = new PIXI.Graphics();
      ext.beginFill(0xf3e4d2, 1);
      ext.drawRect(0, Math.max(0, barH - 22), w, h - Math.max(0, barH - 22) + 12);
      ext.endFill();
      c.addChild(ext);
    }
    const sp = new PIXI.Sprite(tex);
    sp.width = w;
    sp.height = barH;
    sp.position.set(0, -14);
    c.addChild(sp);
    return c;
  }
  return createNineSlice('ui_dock_bar', x, y, w, h, 16, 56, 16, 16);
}

/** Folded-ear swallowtail commercial title ribbon plaque with bubbly NaiyouDisplay typography & vertical gloss gradient! */
export function createRibbonBanner(
  theme: 'rose' | 'gold',
  cx: number,
  cy: number,
  w: number,
  h: number,
  label: string,
  fontSize = 38,
): PIXI.Container {
  const c = new PIXI.Container();
  c.position.set(cx, cy);
  const bg = createNineSlice(theme === 'gold' ? 'ui_banner_gold' : 'ui_banner_rose', -w * 0.5, -h * 0.5, w, h, 158, 0, 158, 0);
  c.addChild(bg);
  const txt = makeText(label, fontSize, theme === 'gold' ? 0x623102 : 0xffffff, true, {
    display: true,
    align: 'center',
    gradient: theme === 'gold' ? ['#7a3c02', '#4f2200'] : ['#ffffff', '#fff0c4'],
    stroke: theme === 'gold' ? 0xfff6d0 : 0x7a1a40,
    strokeThickness: 6,
    dropShadow: theme !== 'gold',
  });
  txt.anchor.set(0.5);
  txt.position.set(0, -6);
  c.addChild(txt);
  return c;
}

/** Sculpted octagonal coral-strawberry close button (top-right of modals). */
export function createCloseButton(cx: number, cy: number, size: number, onTap: () => void): PIXI.Container {
  const c = new PIXI.Container();
  c.position.set(cx, cy);
  c.addChild(createIconSprite('ui_btn_close', size, 0, 0));
  wireTactileTap(c, onTap, { hitRect: new PIXI.Rectangle(-size * 0.55, -size * 0.55, size * 1.1, size * 1.1) });
  return c;
}

/** Glazed 9-slice progress bar track + luminous liquid fill. */
export function createGlazedBar(
  x: number,
  y: number,
  w: number,
  h: number,
  ratio: number,
  fillTheme: 'rose' | 'gold' | 'mint',
): PIXI.Container {
  const c = new PIXI.Container();
  c.position.set(x, y);
  c.addChild(createNineSlice('ui_bar_bg', 0, 0, w, h, 20, 0, 20, 0));
  const clamped = Math.max(0, Math.min(1, ratio));
  if (clamped > 0.015) {
    const pad = Math.max(3, Math.round(h * 0.12));
    const fillH = Math.max(8, h - pad * 2);
    const fillW = Math.max(fillH, Math.round((w - pad * 2) * clamped));
    const key = fillTheme === 'gold' ? 'ui_bar_gold' : fillTheme === 'mint' ? 'ui_bar_mint' : 'ui_bar_rose';
    c.addChild(createNineSlice(key, pad, pad, fillW, fillH, 16, 0, 16, 0));
  }
  return c;
}

export function makeText(
  content: string,
  size: number,
  color: number,
  bold = true,
  opts: {
    display?: boolean;
    gradient?: [string, string];
    dropShadow?: boolean;
    dropShadowColor?: string;
    align?: 'left' | 'center' | 'right';
    wordWrapWidth?: number;
    stroke?: number;
    strokeThickness?: number;
    lineHeight?: number;
    letterSpacing?: number;
  } = {},
): PIXI.Text {
  const styleOpts: Partial<PIXI.ITextStyle> = {
    fontFamily: opts.display ? getDisplayFontStack() : getRoundFontStack(),
    fontSize: size,
    fontWeight: opts.display ? '400' : bold ? '700' : '500',
    fill: opts.gradient ?? color,
    fillGradientType: PIXI.TEXT_GRADIENT.LINEAR_VERTICAL,
    align: opts.align ?? 'left',
    wordWrap: Boolean(opts.wordWrapWidth),
    wordWrapWidth: opts.wordWrapWidth ?? 0,
    breakWords: Boolean(opts.wordWrapWidth),
    lineJoin: 'round',
    letterSpacing: opts.letterSpacing ?? (opts.display ? 1.5 : 0.4),
  };
  if (opts.stroke !== undefined) {
    styleOpts.stroke = opts.stroke;
    styleOpts.strokeThickness = opts.strokeThickness ?? 4;
  }
  if (opts.dropShadow) {
    styleOpts.dropShadow = true;
    styleOpts.dropShadowColor = opts.dropShadowColor ?? '#5c1430';
    styleOpts.dropShadowBlur = 3;
    styleOpts.dropShadowDistance = 4;
    styleOpts.dropShadowAngle = Math.PI / 2;
    styleOpts.dropShadowAlpha = 0.45;
  }
  if (opts.lineHeight !== undefined) {
    styleOpts.lineHeight = opts.lineHeight;
  }
  const style = new PIXI.TextStyle(styleOpts);
  return new PIXI.Text(content, style);
}

export function createIconSprite(assetKey: string, boxSize: number, cx = 0, cy = 0): PIXI.Sprite {
  const sp = new PIXI.Sprite(isTextureLoaded(assetKey) ? getLoadedTexture(assetKey) : PIXI.Texture.EMPTY);
  sp.anchor.set(0.5);
  sp.position.set(cx, cy);
  fitSpriteToBox(sp, assetKey, boxSize);
  return sp;
}

export function fitSpriteToBox(sp: PIXI.Sprite, assetKey: string, boxSize: number): void {
  if (!isTextureLoaded(assetKey)) {
    sp.visible = false;
    return;
  }
  const tex = getLoadedTexture(assetKey);
  sp.texture = tex;
  sp.visible = true;
  const maxDim = Math.max(1, tex.width, tex.height);
  sp.scale.set(boxSize / maxDim);
}

/** Standard 0.94 press-bounce feel and safe tap callback. */
export function wireTactileTap(
  target: PIXI.Container,
  onTap: () => void,
  opts: { hitRect?: PIXI.Rectangle; vibrate?: boolean; stopProp?: boolean } = {},
): void {
  target.eventMode = 'static';
  target.cursor = 'pointer';
  if (opts.hitRect) target.hitArea = opts.hitRect;

  let pressed = false;
  const origScaleX = target.scale.x || 1;
  const origScaleY = target.scale.y || 1;

  target.on('pointerdown', (e: PIXI.FederatedPointerEvent) => {
    if (opts.stopProp !== false) e.stopPropagation();
    pressed = true;
    target.scale.set(origScaleX * 0.94, origScaleY * 0.94);
  });

  const reset = () => {
    if (!pressed) return;
    pressed = false;
    target.scale.set(origScaleX, origScaleY);
  };

  target.on('pointerupoutside', reset);
  target.on('pointercancel', reset);
  target.on('pointerup', (e: PIXI.FederatedPointerEvent) => {
    if (opts.stopProp !== false) e.stopPropagation();
    const wasPressed = pressed;
    reset();
    if (wasPressed) {
      if (opts.vibrate !== false) vibrateLight();
      onTap();
    }
  });
}

/** 4× Supersampled 9-Slice 3D Glazed Button with optional leading BiRefNet icon & sublabel. */
export function createJellyButton(opts: {
  x: number;
  y: number;
  w: number;
  h: number;
  r?: number;
  label: string;
  subLabel?: string;
  tone: JellyButtonTone;
  fontSize?: number;
  iconAsset?: string;
  iconSize?: number;
  onTap?: () => void;
}): {
  container: PIXI.Container;
  labelText: PIXI.Text;
  subText?: PIXI.Text;
  icon?: PIXI.Sprite;
} {
  const { x, y, w, h, label, subLabel, tone } = opts;
  const fontSize = opts.fontSize ?? Math.round(h * 0.34);
  const skin = BUTTON_SKIN[tone];

  const container = new PIXI.Container();
  container.position.set(x + w * 0.5, y + h * 0.5);

  // Uniform-scale 9-slice when button height < native 112px so rounded corners NEVER pinch into hexagons!
  const natH = 112;
  let bg: PIXI.DisplayObject;
  if (h < natH) {
    const s = h / natH;
    const rawW = Math.max(112, w / s);
    bg = createNineSlice(skin.texKey, -rawW * 0.5, -natH * 0.5, rawW, natH, 44, 42, 44, 48);
    bg.scale.set(s);
    bg.position.set((-rawW * 0.5) * s, (-natH * 0.5) * s);
  } else {
    bg = createNineSlice(skin.texKey, -w * 0.5, -h * 0.5, w, h, 44, 42, 44, 48);
  }
  container.addChild(bg);

  let icon: PIXI.Sprite | undefined;
  const resolvedIcon = opts.iconAsset ?? skin.defaultIcon;
  if (resolvedIcon) {
    const isz = opts.iconSize ?? Math.round(h * (subLabel ? 0.44 : 0.50));
    icon = createIconSprite(resolvedIcon, isz, 0, subLabel ? -Math.round(h * 0.16) + 2 : -5);
    container.addChild(icon);
  }

  const isVibrant = tone === 'primary' || tone === 'mint' || tone === 'sky' || tone === 'purple' || tone === 'ad_emerald' || tone === 'ad_purple';
  const useDisplay = fontSize >= 38;
  const labelText = makeText(label, fontSize, skin.text, true, {
    display: useDisplay,
    align: 'center',
    gradient: isVibrant ? ['#ffffff', '#fff2cf'] : undefined,
    stroke: skin.stroke,
    strokeThickness: skin.stroke ? (useDisplay ? 5.5 : 3.5) : 0,
    dropShadow: isVibrant,
  });
  labelText.anchor.set(0.5);
  labelText.position.set(0, subLabel ? -Math.round(h * 0.16) : -6);
  container.addChild(labelText);

  if (icon && icon.visible && icon.width > 4) {
    const gap = Math.max(10, Math.round(icon.width * 0.22));
    const totalW = icon.width + gap + labelText.width;
    const leftEdge = -totalW * 0.5;
    icon.x = leftEdge + icon.width * 0.5;
    labelText.x = leftEdge + icon.width + gap + labelText.width * 0.5;
  }

  let subText: PIXI.Text | undefined;
  if (subLabel) {
    subText = makeText(subLabel, Math.max(18, Math.round(fontSize * 0.58)), skin.text, true, { align: 'center' });
    subText.alpha = tone === 'gold' || tone === 'ad_gold' ? 0.88 : 0.94;
    subText.anchor.set(0.5);
    subText.position.set(0, Math.round(h * 0.21));
    container.addChild(subText);
  }

  if (opts.onTap) {
    wireTactileTap(container, opts.onTap, {
      hitRect: new PIXI.Rectangle(-w * 0.5, -h * 0.5, w, h),
    });
  }

  return { container, labelText, subText, icon };
}

/** Crisp notification red dot. */
export function createRedDot(x: number, y: number, countText = ''): PIXI.Container {
  const c = new PIXI.Container();
  c.position.set(x, y);
  const g = new PIXI.Graphics();
  const radius = countText ? 18 : 13;
  g.lineStyle(3.5, 0xffffff, 1);
  g.beginFill(0xe8315b, 1);
  g.drawCircle(0, 0, radius);
  g.endFill();
  c.addChild(g);
  if (countText) {
    const t = makeText(countText, 19, 0xffffff, true);
    t.anchor.set(0.5);
    c.addChild(t);
  }
  return c;
}

/** Render crisp 1..3 golden stars row. */
export function drawStarsRow(
  parent: PIXI.Container,
  earned: number,
  cx: number,
  cy: number,
  starSize: number,
  gap: number,
): void {
  const startX = cx - (starSize + gap);
  for (let i = 0; i < 3; i++) {
    const filled = i < earned;
    const x = startX + i * (starSize + gap);
    if (filled && isTextureLoaded('icon_star')) {
      parent.addChild(createIconSprite('icon_star', starSize, x, cy));
    } else {
      const g = new PIXI.Graphics();
      drawVectorStar(g, x, cy, starSize * 0.44, starSize * 0.21, filled ? 0xffc63b : 0xe3d2cc, filled ? 0xc2740c : 0xc7b2ac);
      parent.addChild(g);
    }
  }
}

export function drawVectorStar(
  g: PIXI.Graphics,
  cx: number,
  cy: number,
  outerR: number,
  innerR: number,
  fill: number,
  stroke: number,
): void {
  const pts: number[] = [];
  for (let i = 0; i < 10; i++) {
    const r = i % 2 === 0 ? outerR : innerR;
    const a = -Math.PI / 2 + (i * Math.PI) / 5;
    pts.push(cx + Math.cos(a) * r, cy + Math.sin(a) * r);
  }
  g.lineStyle(2.5, stroke, 1);
  g.beginFill(fill, 1);
  g.drawPolygon(pts);
  g.endFill();
  g.lineStyle(0);
}
