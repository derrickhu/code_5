import type { PublishStorageAdapter } from '@gp/publish-sdk';

export type HostKind = 'douyin' | 'wechat' | 'web';

export interface MiniGameApi {
  getSystemInfoSync?: () => {
    screenWidth?: number;
    screenHeight?: number;
    pixelRatio?: number;
    platform?: string;
    statusBarHeight?: number;
    safeArea?: { top?: number; bottom?: number; left?: number; right?: number; width?: number; height?: number };
    safeAreaInsets?: { top?: number; bottom?: number };
  };
  getMenuButtonBoundingClientRect?: () => {
    top?: number;
    bottom?: number;
    left?: number;
    right?: number;
    width?: number;
    height?: number;
  };
  createCanvas?: () => any;
  createOffscreenCanvas?: (opts: { type: string; width: number; height: number }) => any;
  createImage?: () => any;
  createInnerAudioContext?: (opts?: { useWebAudioImplement?: boolean }) => any;
  getStorageSync?: (key: string) => any;
  setStorageSync?: (key: string, value: string) => void;
  removeStorageSync?: (key: string) => void;
  onShow?: (cb: () => void) => void;
  onHide?: (cb: () => void) => void;
  vibrateShort?: (opts: { type?: 'heavy' | 'medium' | 'light' }) => void;
  showToast?: (opts: { title: string; icon?: string; duration?: number }) => void;
  showShareMenu?: (opts: any) => void;
  onShareAppMessage?: (cb: () => any) => void;
  onShareTimeline?: (cb: () => any) => void;
  createRewardedVideoAd?: (opts: { adUnitId: string; multiton?: boolean }) => any;
  nextTick?: (cb: () => void) => void;
}

/** 严守先 tt 后 wx 的宿主检测顺序（同时兼容 globalThis / GameGlobal / 模块顶层自由变量） */
export function detectMiniGameHost(): HostKind {
  const g = globalThis as unknown as { tt?: MiniGameApi; wx?: MiniGameApi; GameGlobal?: { tt?: MiniGameApi; wx?: MiniGameApi } };
  const gg = g.GameGlobal;
  if ((typeof g.tt !== 'undefined' && g.tt) || (gg && gg.tt) || (typeof (globalThis as any).tt !== 'undefined' && (globalThis as any).tt)) {
    return 'douyin';
  }
  if ((typeof g.wx !== 'undefined' && g.wx) || (gg && gg.wx)) {
    return 'wechat';
  }
  return 'web';
}

export function getNativeApi(): MiniGameApi | null {
  const host = detectMiniGameHost();
  const g = globalThis as unknown as { tt?: MiniGameApi; wx?: MiniGameApi; GameGlobal?: { tt?: MiniGameApi; wx?: MiniGameApi } };
  const gg = g.GameGlobal;
  if (host === 'douyin') return g.tt ?? gg?.tt ?? null;
  if (host === 'wechat') return g.wx ?? gg?.wx ?? null;
  return null;
}

export function isMiniGameEnv(): boolean {
  return detectMiniGameHost() !== 'web';
}

export function isDevtoolsEnv(): boolean {
  const api = getNativeApi();
  if (!api?.getSystemInfoSync) return true;
  try {
    return api.getSystemInfoSync()?.platform === 'devtools';
  } catch {
    return false;
  }
}

export function isIosDevice(): boolean {
  const api = getNativeApi();
  if (!api?.getSystemInfoSync) return false;
  try {
    return api.getSystemInfoSync()?.platform === 'ios';
  } catch {
    return false;
  }
}

export function isOhosDevice(): boolean {
  const api = getNativeApi();
  if (!api?.getSystemInfoSync) return false;
  try {
    const p = String(api.getSystemInfoSync()?.platform || '').toLowerCase();
    return p === 'ohos' || p.includes('harmony');
  } catch {
    return false;
  }
}

export function createNativeImage(): any {
  const api = getNativeApi();
  if (api && typeof api.createImage === 'function') {
    return api.createImage();
  }
  if (typeof Image !== 'undefined') {
    return new Image();
  }
  return null;
}

export function resolveAssetPath(relPath: string): string {
  const clean = relPath.replace(/^\.\//, '');
  return isMiniGameEnv() ? clean : `./${clean}`;
}

export function createHostStorageAdapter(): PublishStorageAdapter {
  const api = getNativeApi();
  if (api && typeof api.getStorageSync === 'function' && typeof api.setStorageSync === 'function') {
    return {
      get(key: string): string | null {
        try {
          const val = api.getStorageSync!(key);
          if (typeof val === 'string' && val.length > 0) return val;
          return null;
        } catch {
          return null;
        }
      },
      set(key: string, value: string): void {
        try {
          api.setStorageSync!(key, value);
        } catch {
          // ignore
        }
      },
      remove(key: string): void {
        try {
          api.removeStorageSync?.(key);
        } catch {
          // ignore
        }
      },
    };
  }

  const mem = new Map<string, string>();
  const ls = typeof globalThis !== 'undefined' && 'localStorage' in globalThis ? globalThis.localStorage : null;
  return {
    get(key: string): string | null {
      try {
        return ls ? ls.getItem(key) : (mem.get(key) ?? null);
      } catch {
        return mem.get(key) ?? null;
      }
    },
    set(key: string, value: string): void {
      mem.set(key, value);
      try {
        ls?.setItem(key, value);
      } catch {
        // ignore
      }
    },
    remove(key: string): void {
      mem.delete(key);
      try {
        ls?.removeItem(key);
      } catch {
        // ignore
      }
    },
  };
}

let lastVibrateAt = 0;
export function vibrateLight(minIntervalMs = 45): void {
  const api = getNativeApi();
  if (!api?.vibrateShort) return;
  const now = Date.now();
  if (now - lastVibrateAt < minIntervalMs) return;
  lastVibrateAt = now;
  try {
    api.vibrateShort({ type: 'light' });
  } catch {
    // ignore unsupported device
  }
}

export function diagLog(msg: string): void {
  try {
    const g = globalThis as unknown as { GameGlobal?: { __code5Diag?: (s: string) => void } };
    g.GameGlobal?.__code5Diag?.(msg);
  } catch {
    // ignore
  }
}
