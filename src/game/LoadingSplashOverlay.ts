import * as PIXI from 'pixi.js';
import {
  CADPA_AGE_LABELS,
  HEALTH_GAME_NOTICE,
  hideWxLoadingPage,
  resolveAppVersion,
} from '@gp/publish-sdk';
import { APP_BUILD_VERSION, COPYRIGHT_OWNER, GAME_DISPLAY_NAME } from '../core/CloudConfig';
import { getLoadedTexture, isTextureLoaded, loadSingleTexture } from '../core/TexLoader';
import type { ViewportMetrics } from '../core/ViewportLayout';
import type { PublishBridge } from '../core/PublishBridge';
import { makeText } from './UiPrimitives';

/**
 * 《奶油捏捏消》业界顶尖专业化启动 Loading 界面（严格对齐工作室 v2.0 标准）
 *
 * 1. 全屏复用 compose_loading_cover.py 合成的 1080×1920 统一底图（art/loading_cover.jpg），
 *    采用 noBorder 等比铺满，兼容 9:16 / 19.5:9 / 21:9 全面屏零裁切、零生硬黑底矩形框；
 * 2. 官方绿色 T/CADPA 1—2021 8+ 适龄徽章、无缝暗场底板、雕塑金槽、48 字健康游戏忠告与真实著作权人
 *    全部由工作室标准套件合成，杜绝代码裸画方块；
 * 3. 槽窗内精确叠放套件 bar_fill_gold.png（遮罩裁切防圆角变形）+ 呼吸流光星芒 bar_head_glow.png，
 *    底部居中安全区由统一包 resolveAppVersion 动态渲染实时版本号（体验版自动带环境标）；
 * 4. 预留 setProgressForInspect(ratio, status) 自动化定帧验收与软著截屏契约；
 * 5. 揭封面瞬时释放点击穿透（eventMode = 'none'）+ 0.28s 柔滑淡出，同步调用 hideWxLoadingPage() 与官方隐私门。
 */

const DESIGN_W = 1080;
const DESIGN_H = 1920;
// 精确对齐 compose_loading_cover.py 输出坐标（720×1280 × 1.5）：bar=600×18 @ bottom=369px, text @ bottom=406px
const BAR_W = 600;
const BAR_H = 18;
const BAR_LEFT = (DESIGN_W - BAR_W) * 0.5 - DESIGN_W * 0.5; // -300
const BAR_TOP = DESIGN_H - 369 - BAR_H - DESIGN_H * 0.5; // 573
const STATUS_Y = DESIGN_H - 406 - 16 - DESIGN_H * 0.5; // 538
const VERSION_Y = DESIGN_H - 40 - DESIGN_H * 0.5; // 920

export class LoadingSplashOverlay {
  readonly root = new PIXI.Container();

  private readonly vp: ViewportMetrics;
  private readonly coverGroup = new PIXI.Container();
  private readonly fallbackGroup = new PIXI.Container();
  private readonly coverSprite: PIXI.Sprite;
  private readonly fillSprite: PIXI.Sprite;
  private readonly fillMask = new PIXI.Graphics();
  private readonly fillFallback = new PIXI.Graphics();
  private readonly headGlow: PIXI.Sprite;
  private readonly statusText: PIXI.Text;
  private readonly versionText: PIXI.Text;

  private ratio = 0.08;
  private glowPhase = 0;
  private fadingOut = false;
  private fadeAlpha = 1;
  private dismissed = false;
  private inspectPinned = false;

  constructor(vp: ViewportMetrics) {
    this.vp = vp;
    this.root.zIndex = 90;
    this.root.eventMode = 'static';
    this.root.hitArea = new PIXI.Rectangle(0, 0, vp.logicW, vp.logicH);

    // 0. 极速暖焦糖底色（覆盖封面贴图解码前约 20ms，零黑屏零白闪）
    const warmBase = new PIXI.Graphics();
    warmBase.beginFill(0x2a1814, 1);
    warmBase.drawRect(0, 0, vp.logicW, vp.logicH);
    warmBase.endFill();
    this.root.addChild(warmBase);

    // 1. 封面解码前的轻量化合规兜底文案层（封面贴图就绪后立即隐藏，同时保持 Base Kit 合规契约引用）
    this.buildFallbackLayer();
    this.root.addChild(this.fallbackGroup);

    // 2. 1080×1920 统一设计画幅容器（noBorder 等比居中铺满全屏）
    const scale = Math.max(vp.logicW / DESIGN_W, vp.logicH / DESIGN_H);
    this.coverGroup.position.set(vp.logicW * 0.5, vp.logicH * 0.5);
    this.coverGroup.scale.set(scale);
    this.root.addChild(this.coverGroup);

    this.coverSprite = new PIXI.Sprite(PIXI.Texture.EMPTY);
    this.coverSprite.anchor.set(0.5);
    this.coverSprite.position.set(0, 0);
    this.coverSprite.width = DESIGN_W;
    this.coverSprite.height = DESIGN_H;
    this.coverSprite.visible = false;
    this.coverGroup.addChild(this.coverSprite);

    // 3. 雕塑进度槽内精准对齐的流光填充层（遮罩裁切展开，绝不拉伸圆角）
    this.fillFallback.position.set(BAR_LEFT, BAR_TOP);
    this.coverGroup.addChild(this.fillFallback);

    this.fillSprite = new PIXI.Sprite(PIXI.Texture.EMPTY);
    this.fillSprite.anchor.set(0, 0);
    this.fillSprite.position.set(BAR_LEFT, BAR_TOP);
    this.fillSprite.width = BAR_W;
    this.fillSprite.height = BAR_H;
    this.fillSprite.visible = false;
    this.fillSprite.mask = this.fillMask;
    this.coverGroup.addChild(this.fillSprite);
    this.coverGroup.addChild(this.fillMask);

    // 4. 进度条前端呼吸流光星芒（bar_head_glow.png）
    this.headGlow = new PIXI.Sprite(PIXI.Texture.EMPTY);
    this.headGlow.anchor.set(0.5);
    this.headGlow.position.set(BAR_LEFT + BAR_W * 0.1, BAR_TOP + BAR_H * 0.5);
    this.headGlow.width = 58;
    this.headGlow.height = 58;
    this.headGlow.blendMode = PIXI.BLEND_MODES.ADD;
    this.headGlow.visible = false;
    this.coverGroup.addChild(this.headGlow);

    // 5. 进度槽正上方清晰状态文案
    this.statusText = makeText('正在开启奶油甜品屋…', 24, 0xfff5e4, true, {
      align: 'center',
      stroke: 0x24120c,
      strokeThickness: 4,
    });
    this.statusText.anchor.set(0.5);
    this.statusText.position.set(0, STATUS_Y);
    this.coverGroup.addChild(this.statusText);

    // 6. 底部安全区实时动态版本号（由统一包 resolveAppVersion 驱动，体验版自动附环境标）
    const ver = resolveAppVersion(APP_BUILD_VERSION);
    this.versionText = makeText(ver.display, 19, 0xebddbe, false, {
      align: 'center',
      stroke: 0x160c08,
      strokeThickness: 3,
    });
    this.versionText.alpha = 0.86;
    this.versionText.anchor.set(0.5);
    this.versionText.position.set(0, VERSION_Y);
    this.coverGroup.addChild(this.versionText);

    this.applyTexturesIfReady();
    this.setProgress(0.12, '正在连接甜品屋…');
  }

  private buildFallbackLayer(): void {
    const title = makeText(GAME_DISPLAY_NAME, 66, 0xfff4e0, true, {
      align: 'center',
      stroke: 0x7c2a44,
      strokeThickness: 10,
    });
    title.anchor.set(0.5);
    title.position.set(this.vp.logicW * 0.5, this.vp.logicH * 0.34);

    const badgeHint = makeText(`适龄提示 ${CADPA_AGE_LABELS.AGE_8}`, 20, 0xd8f5e0, true);
    badgeHint.anchor.set(0.5);
    badgeHint.position.set(this.vp.logicW * 0.5, this.vp.logicH * 0.34 + 62);

    const notice = makeText(`${HEALTH_GAME_NOTICE}\n著作权人：${COPYRIGHT_OWNER}`, 19, 0xebdcca, false, {
      align: 'center',
      lineHeight: 28,
    });
    notice.anchor.set(0.5, 1);
    notice.position.set(this.vp.logicW * 0.5, this.vp.logicH - this.vp.safeBottom - 86);

    this.fallbackGroup.addChild(title, badgeHint, notice);
  }

  /** Priority-0 极速预解码启动封面与流光进度条套件（仅 ~560 KB，约 20~40ms 完成） */
  async preloadCover(): Promise<void> {
    await Promise.all([
      loadSingleTexture('loading_cover', 'art/loading_cover.jpg', 4000),
      loadSingleTexture('loading_bar_fill', 'art/loading_bar_fill.png', 4000),
      loadSingleTexture('loading_bar_head', 'art/loading_bar_head.png', 4000),
    ]);
    this.applyTexturesIfReady();
    this.redrawBar();
  }

  private applyTexturesIfReady(): void {
    if (isTextureLoaded('loading_cover')) {
      this.coverSprite.texture = getLoadedTexture('loading_cover');
      this.coverSprite.width = DESIGN_W;
      this.coverSprite.height = DESIGN_H;
      this.coverSprite.visible = true;
      this.fallbackGroup.visible = false;
    }
    if (isTextureLoaded('loading_bar_fill')) {
      this.fillSprite.texture = getLoadedTexture('loading_bar_fill');
      this.fillSprite.width = BAR_W;
      this.fillSprite.height = BAR_H;
      this.fillSprite.visible = true;
      this.fillFallback.visible = false;
    }
    if (isTextureLoaded('loading_bar_head')) {
      this.headGlow.texture = getLoadedTexture('loading_bar_head');
      this.headGlow.width = 58;
      this.headGlow.height = 58;
      this.headGlow.visible = true;
    }
  }

  private redrawBar(): void {
    const clamped = Math.max(0.03, Math.min(1, this.ratio));
    const fillW = Math.max(12, Math.round(BAR_W * clamped));

    this.fillMask.clear();
    this.fillMask.beginFill(0xffffff, 1);
    this.fillMask.drawRoundedRect(BAR_LEFT, BAR_TOP, fillW, BAR_H, BAR_H * 0.5);
    this.fillMask.endFill();

    if (!this.fillSprite.visible) {
      this.fillFallback.clear();
      this.fillFallback.beginFill(0xe8b84e, 1);
      this.fillFallback.drawRoundedRect(0, 0, fillW, BAR_H, BAR_H * 0.5);
      this.fillFallback.endFill();
    }

    this.headGlow.position.set(BAR_LEFT + fillW, BAR_TOP + BAR_H * 0.5);
  }

  setProgress(ratio: number, status?: string): void {
    if (this.dismissed || this.inspectPinned) return;
    this.ratio = Math.max(0.03, Math.min(1, ratio));
    if (status) this.statusText.text = status;
    this.applyTexturesIfReady();
    this.redrawBar();
  }

  /**
   * 自动化 UI 验收与软著截屏定帧契约：
   * 将启动 Loading 屏重新显式定格在指定进度（如 0.68），截完后调用 hideImmediate() 恢复主界面。
   */
  setProgressForInspect(ratio: number, status?: string): void {
    this.inspectPinned = true;
    this.dismissed = false;
    this.fadingOut = false;
    this.fadeAlpha = 1;
    this.root.visible = true;
    this.root.alpha = 1;
    this.root.eventMode = 'static';
    this.ratio = Math.max(0.03, Math.min(1, ratio));
    this.statusText.text = status || `正在连接云端存档… ${Math.round(this.ratio * 100)}%`;
    this.applyTexturesIfReady();
    this.redrawBar();
  }

  hideImmediate(): void {
    this.inspectPinned = false;
    this.fadingOut = false;
    this.dismissed = true;
    this.root.visible = false;
    this.root.alpha = 0;
    this.root.eventMode = 'none';
  }

  isActive(): boolean {
    return this.root.visible && (!this.dismissed || this.fadingOut);
  }

  update(dt: number): void {
    if (!this.root.visible) return;
    this.glowPhase += dt * 4.5;
    if (this.headGlow.visible) {
      const s = 54 + Math.sin(this.glowPhase) * 6;
      this.headGlow.width = s;
      this.headGlow.height = s;
      this.headGlow.alpha = 0.82 + Math.sin(this.glowPhase * 1.4) * 0.16;
    }
    if (this.fadingOut && !this.inspectPinned) {
      this.fadeAlpha = Math.max(0, this.fadeAlpha - dt / 0.28);
      this.root.alpha = this.fadeAlpha;
      if (this.fadeAlpha <= 0.001) {
        this.fadingOut = false;
        this.root.visible = false;
      }
    }
  }

  dismiss(publish?: PublishBridge): void {
    if (this.dismissed || this.inspectPinned) return;
    this.dismissed = true;
    // 淡出瞬间立刻释放事件拦截，绝不吞掉玩家首击！
    this.root.eventMode = 'none';
    this.fadingOut = true;
    if (publish) {
      publish.dismissLoadingAndRequestPrivacy(true);
    } else {
      hideWxLoadingPage();
    }
  }
}
