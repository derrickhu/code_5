import type { SoundManager } from '../audio/SoundManager';
import {
  REWARDED_AD_UNIT_IDS,
  SHARE_IMAGE_PATH,
  SHARE_TIMELINE_TITLE,
  SHARE_TITLE,
  type RewardedAdPlacement,
} from './CloudConfig';
import { detectMiniGameHost, getNativeApi } from './PlatformApi';
import type { PublishBridge } from './PublishBridge';

interface RewardedVideoAdInstance {
  load?: () => Promise<void>;
  show: () => Promise<void>;
  onClose?: (cb: (res?: { isEnded?: boolean }) => void) => void;
  offClose?: (cb: (res?: { isEnded?: boolean }) => void) => void;
  onError?: (cb: (err?: { errCode?: number; errMsg?: string }) => void) => void;
  offError?: (cb: (err?: { errCode?: number; errMsg?: string }) => void) => void;
}

export interface RewardedAdShowRequest {
  placement: RewardedAdPlacement;
  title: string;
  desc: string;
  onReward: () => void;
  onCancelOrFail?: (msg?: string) => void;
  /** 流量主审批前未配 adUnitId 时的体验版交互模拟弹窗兜底 */
  onFallbackSimModal?: (title: string, desc: string, onComplete: () => void) => void;
}

/**
 * 激励视频广告统一服务：
 * - `isAdShowing` 互斥锁防止连点重入
 * - 微信多广告位严格传 `multiton: true` 并按 `adUnitId` 缓存实例（抖音不传 `multiton`）
 * - 播放期间自动静音 BGM，关闭后自动恢复
 * - 严格校验 `res && res.isEnded === true` 才发放奖励
 * - 全链路接入 PublishAnalyticsClient 广告事件
 */
export class RewardedAdService {
  private readonly instances = new Map<string, RewardedVideoAdInstance>();
  private _isAdShowing = false;

  constructor(
    private readonly publish: PublishBridge,
    private readonly sound: SoundManager,
  ) {}

  get isAdShowing(): boolean {
    return this._isAdShowing;
  }

  private getOrCreateAd(adUnitId: string): RewardedVideoAdInstance | null {
    const cached = this.instances.get(adUnitId);
    if (cached) return cached;

    const api = getNativeApi();
    if (!api || typeof api.createRewardedVideoAd !== 'function') return null;

    const host = detectMiniGameHost();
    try {
      // 微信多广告位必须传 multiton: true，抖音宿主严禁传 multiton
      const ad: RewardedVideoAdInstance =
        host === 'wechat'
          ? api.createRewardedVideoAd({ adUnitId, multiton: true })
          : api.createRewardedVideoAd({ adUnitId });
      if (ad) {
        this.instances.set(adUnitId, ad);
        return ad;
      }
    } catch (err) {
      console.warn('[AdService] createRewardedVideoAd failed:', err);
    }
    return null;
  }

  showRewarded(req: RewardedAdShowRequest): void {
    if (this._isAdShowing) {
      req.onCancelOrFail?.('视频正在加载中，请稍候…');
      return;
    }

    const adUnitId = (REWARDED_AD_UNIT_IDS[req.placement] || '').trim();
    this.publish.analytics.trackAdRequest(req.placement, 'rewarded', adUnitId);

    // 若尚未填入正式流量主 adUnitId 或处于 Web 本地预览，走体验版可控模拟弹窗
    if (!adUnitId || detectMiniGameHost() === 'web') {
      if (req.onFallbackSimModal) {
        this._isAdShowing = true;
        this.publish.analytics.trackAdShow(req.placement, 'rewarded', adUnitId || 'trial_sim');
        req.onFallbackSimModal(req.title, req.desc, () => {
          this._isAdShowing = false;
          this.publish.analytics.trackAdClose(req.placement, true, 'rewarded', adUnitId || 'trial_sim');
          req.onReward();
        });
      } else {
        req.onCancelOrFail?.('暂未配置广告位');
      }
      return;
    }

    const ad = this.getOrCreateAd(adUnitId);
    if (!ad) {
      this.publish.analytics.trackAdError(req.placement, -1, 'createRewardedVideoAd returned null', 'rewarded', adUnitId);
      req.onCancelOrFail?.('当前暂无可播放视频，请稍后再试');
      return;
    }

    this._isAdShowing = true;
    const prevBgmMuted = this.publish.save.data.bgmMuted;
    if (!prevBgmMuted) {
      this.sound.setBgmMuted(true);
    }

    const cleanup = () => {
      this._isAdShowing = false;
      if (!prevBgmMuted) {
        this.sound.setBgmMuted(false);
      }
      ad.offClose?.(handleClose);
      ad.offError?.(handleError);
    };

    const handleClose = (res?: { isEnded?: boolean }) => {
      cleanup();
      const completed = Boolean(res && res.isEnded === true);
      this.publish.analytics.trackAdClose(req.placement, completed, 'rewarded', adUnitId);
      if (completed) {
        req.onReward();
      } else {
        req.onCancelOrFail?.('需要完整观看视频才能领取奖励哦～');
      }
    };

    const handleError = (err?: { errCode?: number; errMsg?: string }) => {
      cleanup();
      this.publish.analytics.trackAdError(
        req.placement,
        Number(err?.errCode ?? -1),
        String(err?.errMsg ?? 'ad_error'),
        'rewarded',
        adUnitId,
      );
      req.onCancelOrFail?.('视频加载失败，请稍后再试');
    };

    ad.onClose?.(handleClose);
    ad.onError?.(handleError);

    this.publish.analytics.trackAdShow(req.placement, 'rewarded', adUnitId);
    ad.show().catch(() => {
      if (typeof ad.load === 'function') {
        ad.load()
          .then(() => ad.show())
          .catch((err) => handleError({ errMsg: String(err) }));
      } else {
        handleError({ errMsg: 'show_rejected' });
      }
    });
  }

  /** 模拟弹窗被用户点「暂不观看」取消时释放互斥锁 */
  releaseSimLock(placement: RewardedAdPlacement): void {
    if (this._isAdShowing) {
      this._isAdShowing = false;
      this.publish.analytics.trackAdClose(placement, false, 'rewarded', 'trial_sim');
    }
  }
}

/**
 * 启动首帧即开转发菜单 + 随包分享卡片注册（兼容微信好友转发与朋友圈分享）
 */
export function initShareMenu(publish: PublishBridge): void {
  const api = getNativeApi();
  const host = detectMiniGameHost();

  const buildPayload = (source: string, mode: 'friend' | 'timeline') => {
    publish.analytics.trackShare(`${source}_${mode}`, {
      level: publish.save.data.currentLevel,
    });
    return {
      title: mode === 'timeline' ? SHARE_TIMELINE_TITLE : SHARE_TITLE,
      imageUrl: SHARE_IMAGE_PATH,
      query: `from=share&source=${source}&lv=${publish.save.data.currentLevel}`,
    };
  };

  try {
    const g = globalThis as unknown as { GameGlobal?: { __sharePayloadFn?: typeof buildPayload } };
    if (g.GameGlobal) {
      g.GameGlobal.__sharePayloadFn = buildPayload;
    }
  } catch {
    // ignore
  }

  if (!api) return;

  try {
    api.showShareMenu?.({
      withShareTicket: true,
      menus: host === 'wechat' ? ['shareAppMessage', 'shareTimeline'] : ['shareAppMessage'],
    });
  } catch {
    // ignore unsupported platform
  }

  try {
    api.onShareAppMessage?.(() => buildPayload('menu', 'friend'));
  } catch {
    // ignore
  }

  if (host === 'wechat') {
    try {
      api.onShareTimeline?.(() => buildPayload('menu', 'timeline'));
    } catch {
      // ignore
    }
  }
}
