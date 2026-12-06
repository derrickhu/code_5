import {
  CloudBaseHttpClient,
  DEFAULT_PUBLISH_AUTH_BASE_URL,
  GameManageClient,
  PublishAnalyticsClient,
  PublishAuth,
  collectMiniGameDeviceInfo,
  copyToClipboard,
  createAutoMiniGameAdapters,
  defaultWxPrivacyGate,
  formatVersionFooter,
  hideWxLoadingPage,
  resolveAppVersion,
  type AppVersionSnapshot,
  type ClaimCodeReply,
  type GameManageState,
  type PublishSession,
  type PublishStorageAdapter,
} from '@gp/publish-sdk';
import {
  ANALYTICS_GAME_KEY,
  APP_BUILD_VERSION,
  CLOUD_FALLBACK_ORIGIN,
  CLOUD_PRIMARY_ORIGIN,
  CLOUD_SAVE_PULL_PATH,
  CLOUD_SAVE_PUSH_PATH,
  GAME_DISPLAY_NAME,
  MANAGE_GAME_KEY,
  PUBLISH_AUTH_GAME_KEY,
  SAVE_CLOUD_META_KEY,
} from './CloudConfig';
import { getNativeApi, isDevtoolsEnv, isMiniGameEnv } from './PlatformApi';
import { CURRENT_SCHEMA_VERSION, type SaveStore } from '../sim/SaveStore';
import type { SaveData } from '../sim/types';

type CloudAuthority = 'unknown' | 'confirmed' | 'cacheOnly';

interface CloudSyncMeta {
  updatedAt: number;
  baseRemoteUpdatedAt: number;
  dirty: boolean;
  lastSyncAt: number;
}

export interface GmWipeResult {
  ok: boolean;
  cloudSynced: boolean;
  message: string;
}

export interface DiagnosticSnapshot {
  version: AppVersionSnapshot;
  versionFooter: string;
  platform: string;
  userId: string;
  openId: string;
  unionId: string;
  unionReady: boolean;
  playerCode: string;
  gmAllowed: boolean;
  gmSource: string;
  cloudStatus: string;
}

function parseJsonObject(raw: unknown): Record<string, unknown> | null {
  if (!raw) return null;
  if (typeof raw === 'string') {
    try {
      return JSON.parse(raw) as Record<string, unknown>;
    } catch {
      return null;
    }
  }
  return typeof raw === 'object' ? (raw as Record<string, unknown>) : null;
}

/**
 * 《奶油捏捏消》(code_5 / gameKey: naiyou) 统一 PubSDK 薄适配层（全部底座协议委托 @gp/publish-sdk）
 *
 * 1. 统一登录主路径：PublishAuth.init + PublishAuth.login（输出标准 [Identity] 日志 + 透传 UnionID）
 * 2. 经分埋点：PublishAnalyticsClient（严守 setUserId -> trackSessionStart 时序 + 周期/onHide 冲刷）
 * 3. 旁路通用游戏管理：GameManageClient（远程 GM 白名单 + 8 位短码 + 5 连点 6 位一次性认领码，fail-closed）
 * 4. CloudBase 云存档：pullSave / pushSave / baseRemoteUpdatedAt 409 STALE_UPDATE 下行覆盖 / cacheOnly 保护 / onHide 落盘
 * 5. 微信合规：defaultWxPrivacyGate 官方隐私门 + copyToClipboard + hideWxLoadingPage + 动态版本号
 * 6. 工作室 GM 标配：gmWipeSave（严格权限校验 + 清空本地双槽 + 强制覆写云端 + 重置全新初始档）
 */
export class PublishBridge {
  readonly save: SaveStore;
  readonly analytics: PublishAnalyticsClient;
  readonly manage: GameManageClient;

  private readonly storage: PublishStorageAdapter;
  private readonly cloudHttp: CloudBaseHttpClient;
  private readonly platformName: string;
  private readonly changeListeners = new Set<() => void>();

  private session: PublishSession | null = null;
  private authority: CloudAuthority = 'unknown';
  private meta: CloudSyncMeta;
  private pushTimer: ReturnType<typeof setTimeout> | null = null;
  private flushing = false;
  private sessionStarted = false;
  private bootPromise: Promise<void> | null = null;
  private lastHideAt = 0;

  constructor(save: SaveStore) {
    this.save = save;
    const adapters = createAutoMiniGameAdapters();
    this.storage = adapters.storage;
    this.platformName = adapters.host.platform;

    // 1. Unified Login Primary Path (independent publish-auth SCF, zero game-analysis coupling)
    PublishAuth.init({
      authBaseUrl: DEFAULT_PUBLISH_AUTH_BASE_URL,
      gameKey: PUBLISH_AUTH_GAME_KEY,
      host: adapters.host,
      transport: adapters.transport,
      storage: adapters.storage,
      timeoutMs: 8000,
    });
    this.session = PublishAuth.getSession();

    // 2. CloudBase HTTP client (primary *.service.tcloudbase.com + status==0 fallback)
    this.cloudHttp = new CloudBaseHttpClient(
      adapters.transport,
      CLOUD_PRIMARY_ORIGIN,
      CLOUD_FALLBACK_ORIGIN,
    );

    // 3. Unified Analytics Client (strictly isolated gameKey)
    const devInfo = collectMiniGameDeviceInfo();
    this.analytics = new PublishAnalyticsClient();
    this.analytics.init({
      gameKey: ANALYTICS_GAME_KEY,
      platform: this.platformName,
      appVersion: APP_BUILD_VERSION,
      storage: adapters.storage,
      transport: adapters.transport,
      primaryOrigin: CLOUD_PRIMARY_ORIGIN,
      fallbackOrigin: CLOUD_FALLBACK_ORIGIN,
      device: {
        brand: devInfo.brand,
        model: devInfo.model,
        system: devInfo.system,
        sdk_version: devInfo.sdk_version,
        screen_w: devInfo.screen_w,
        screen_h: devInfo.screen_h,
        network: devInfo.network,
        benchmark_level: devInfo.benchmark_level,
        device_tier: devInfo.device_tier,
      },
    });
    this.analytics.installGlobalErrorHook();

    // 4. Bypass GameManageClient (remote GM whitelist + 8-char short code + 6-digit claim code)
    this.manage = new GameManageClient({
      gameKey: MANAGE_GAME_KEY,
      transport: adapters.transport,
      storage: adapters.storage,
      isDevtools: isDevtoolsEnv,
      primaryOrigin: CLOUD_PRIMARY_ORIGIN,
      fallbackOrigin: CLOUD_FALLBACK_ORIGIN,
    });

    this.meta = this.loadMeta();

    // Subscribe to local save mutations for debounced cloud push
    this.save.onDirty(() => {
      this.meta.updatedAt = Math.max(this.save.data.updatedAt || Date.now(), this.meta.updatedAt + 1);
      this.meta.dirty = true;
      this.saveMeta();
      this.schedulePush();
    });

    this.bindLifecycleHooks();
  }

  onStateChange(listener: () => void): () => void {
    this.changeListeners.add(listener);
    return () => this.changeListeners.delete(listener);
  }

  private emitStateChange(): void {
    for (const cb of this.changeListeners) {
      try { cb(); } catch { /* isolate */ }
    }
  }

  // ==================== STARTUP SEQUENCE (prewarm -> awaitStartupSync -> bindUser -> session_start) ====================

  /** 启动预热：登录 -> 绑定经分用户 -> 触发 session_start -> 拉取云存档(超时降级 cacheOnly) + 旁路拉取远程 GM */
  prewarmAndSync(timeoutMs = 6000): Promise<void> {
    if (this.bootPromise) return this.bootPromise;
    this.bootPromise = (async () => {
      const work = this.runStartupPipeline();
      let timer: ReturnType<typeof setTimeout> | null = null;
      const timeout = new Promise<void>((resolve) => {
        timer = setTimeout(() => {
          if (this.authority === 'unknown') {
            this.authority = 'cacheOnly';
            this.emitStateChange();
          }
          resolve();
        }, timeoutMs);
      });
      await Promise.race([work, timeout]);
      if (timer) clearTimeout(timer);
      this.ensureSessionStarted();
    })();
    return this.bootPromise;
  }

  private async runStartupPipeline(): Promise<void> {
    // Step 1: Primary Login Path
    try {
      this.session = await PublishAuth.login();
    } catch (err) {
      console.warn('[PublishBridge] login degraded to local cacheOnly:', err instanceof Error ? err.message : err);
      this.authority = 'cacheOnly';
    }

    // Step 2: Strict Analytics Order (setUserId BEFORE trackSessionStart)
    this.ensureSessionStarted();

    // Local Web preview (127.0.0.1) skips browser-CORS-blocked CloudBase endpoints cleanly;
    // WeChat/Douyin runtimes execute full live wx.request/tt.request pipeline without CORS restriction.
    if (!isMiniGameEnv()) {
      this.authority = 'cacheOnly';
      this.emitStateChange();
      return;
    }

    // Step 3: Non-blocking Bypass GameManage (remote GM whitelist + short code)
    void this.refreshGameManage(false);

    // Step 4: Startup Cloud Save Pull
    if (this.session && this.session.userId) {
      await this.pullSave();
    } else {
      this.authority = 'cacheOnly';
    }
    this.emitStateChange();
  }

  private ensureSessionStarted(): void {
    if (this.sessionStarted) return;
    this.sessionStarted = true;
    const uid = this.session?.userId || `local:${this.save.data.playerShortCode}`;
    this.analytics.setUserId(uid, { trackLogin: Boolean(this.session?.userId) });
    this.analytics.trackSessionStart('main_boot', this.authority);
    this.analytics.trackBootMilestone('publish_sdk_ready');
  }

  // ==================== PRIVACY GATE & LOADING PAGE ====================

  dismissLoadingAndRequestPrivacy(interactive = true): void {
    hideWxLoadingPage();
    void defaultWxPrivacyGate.ensurePrivacy(interactive);
  }

  copyText(text: string): boolean {
    return copyToClipboard(text);
  }

  // ==================== IDENTITY & DUAL-TRACK GM GATING ====================

  isDevEnv(): boolean {
    return isDevtoolsEnv();
  }

  isRemoteGmEnabled(): boolean {
    return this.manage.getState().remoteGmEnabled;
  }

  /** 双轨 GM 门控：开发工具环境 || 经分后台远程白名单授权（真机默认 fail-closed） */
  isGmAllowed(): boolean {
    return this.isDevEnv() || this.manage.isGmAllowed();
  }

  hasGmPermission(perm: string): boolean {
    if (this.isDevEnv()) return true;
    const st = this.manage.getState();
    if (!st.remoteGmEnabled) return false;
    return st.permissions.includes('*') || st.permissions.includes(perm);
  }

  getManageState(): GameManageState {
    return this.manage.getState();
  }

  getNeutralPlayerId(): string {
    const code = this.manage.resolveNeutralPlayerId('');
    if (code) return code;
    return this.save.data.playerShortCode;
  }

  getVersionSnapshot(): AppVersionSnapshot {
    return resolveAppVersion(APP_BUILD_VERSION);
  }

  getVersionFooter(): string {
    return formatVersionFooter(GAME_DISPLAY_NAME, APP_BUILD_VERSION, this.getNeutralPlayerId());
  }

  getCloudStatusText(): string {
    if (this.flushing) return '云端同步中…';
    if (this.authority === 'confirmed') {
      return this.meta.dirty ? '云端已连 · 待同步' : '云端已同步';
    }
    if (this.authority === 'cacheOnly') {
      return '本地双槽保护中';
    }
    return '连接云端中…';
  }

  getDiagnosticSnapshot(): DiagnosticSnapshot {
    const ver = this.getVersionSnapshot();
    const st = this.manage.getState();
    const openId = this.session?.openId || st.openId || '';
    const unionId = this.session?.unionId || st.unionId || '';
    const userId = this.session?.userId || st.userId || '';
    const gmSource = this.isDevEnv()
      ? '开发工具环境 (devtools)'
      : st.remoteGmEnabled
        ? `远程授权 (${st.matchedBy || 'whitelist'} · ${st.role || 'admin'})`
        : '普通玩家态 (未授权)';
    return {
      version: ver,
      versionFooter: this.getVersionFooter(),
      platform: this.platformName,
      userId: userId || '(离线本地)',
      openId: openId || '(未登录)',
      unionId: unionId || '(暂无)',
      unionReady: Boolean(unionId),
      playerCode: this.getNeutralPlayerId(),
      gmAllowed: this.isGmAllowed(),
      gmSource,
      cloudStatus: this.getCloudStatusText(),
    };
  }

  async refreshGameManage(forceReloginIfMissingUnion = false): Promise<boolean> {
    if (!isMiniGameEnv()) return false;
    try {
      if (!this.session || (forceReloginIfMissingUnion && this.platformName === 'wechat' && !this.session.unionId)) {
        try {
          this.session = await PublishAuth.login({ forceRefresh: forceReloginIfMissingUnion });
        } catch {
          // keep existing session if offline
        }
      }
      const s = this.session;
      const userId = s?.userId || `local:${this.save.data.playerShortCode}`;
      const openId = s?.openId || this.save.data.playerShortCode;
      const unionId = s?.unionId || '';
      const ok = await this.manage.fetchGameConfig({
        platform: this.platformName,
        userId,
        openId,
        unionId,
        appVersion: APP_BUILD_VERSION,
      });
      this.emitStateChange();
      return ok;
    } catch {
      return false;
    }
  }

  /** 版本号 5 连点触发：若微信真机缺 UnionID 自动刷新主路径登录，再请求 5 分钟一次性 6 位认领码 */
  async requestClaimCode(): Promise<ClaimCodeReply> {
    if (!isMiniGameEnv()) {
      return {
        ok: false,
        playerCode: this.getNeutralPlayerId(),
        error: '请在微信小游戏端获取 6 位真机认领码',
      };
    }
    if (!this.session || (this.platformName === 'wechat' && !this.session.unionId)) {
      try {
        this.session = await PublishAuth.login({ forceRefresh: true });
      } catch {
        // fallback to cached identity
      }
    }
    const s = this.session;
    const reply = await this.manage.requestClaimCode({
      platform: this.platformName,
      userId: s?.userId || `local:${this.save.data.playerShortCode}`,
      openId: s?.openId || this.save.data.playerShortCode,
      unionId: s?.unionId || '',
      appVersion: APP_BUILD_VERSION,
    });
    this.emitStateChange();
    return reply;
  }

  // ==================== CLOUDBASE CLOUD SAVE (pull / push / 409 STALE_UPDATE / onHide) ====================

  async pullSave(): Promise<boolean> {
    if (!isMiniGameEnv() || (!this.session?.token && !this.session?.userId)) {
      this.authority = 'cacheOnly';
      return false;
    }
    try {
      const headers: Record<string, string> = {};
      if (this.session.token) headers.Authorization = `Bearer ${this.session.token}`;
      const res = await this.cloudHttp.postPath(
        CLOUD_SAVE_PULL_PATH,
        {
          userId: this.session.userId,
          platform: this.platformName,
          schemaVersion: CURRENT_SCHEMA_VERSION,
        },
        { headers, timeoutMs: 6000 },
      );

      if (res.statusCode !== 200) {
        // 404 (cloud function not yet created) or 5xx -> fail-safe cacheOnly (never overwrite local!)
        this.authority = 'cacheOnly';
        this.emitStateChange();
        return false;
      }

      const body = parseJsonObject(res.data);
      if (!body || body.ok === false) {
        this.authority = 'cacheOnly';
        this.emitStateChange();
        return false;
      }

      this.authority = 'confirmed';
      const exists = body.exists === true;
      const remoteUpdatedAt = Number(body.updatedAt || 0);
      const rawPayload = parseJsonObject(body.payload);

      if (!exists || !rawPayload) {
        // 空云档铁律：绝不清空本地，保留本地存档并标脏等待上行
        this.meta.baseRemoteUpdatedAt = 0;
        this.meta.dirty = true;
        this.saveMeta();
        this.schedulePush();
        this.emitStateChange();
        return true;
      }

      this.meta.baseRemoteUpdatedAt = remoteUpdatedAt;
      const localUpdatedAt = this.save.data.updatedAt || 0;
      if (remoteUpdatedAt > localUpdatedAt || !this.meta.dirty) {
        this.save.importCloudSnapshot(rawPayload as Partial<SaveData>, remoteUpdatedAt);
        this.meta.updatedAt = remoteUpdatedAt;
        this.meta.dirty = false;
        this.meta.lastSyncAt = Date.now();
        this.saveMeta();
      } else {
        this.meta.dirty = true;
        this.saveMeta();
        this.schedulePush();
      }
      this.emitStateChange();
      return true;
    } catch {
      this.authority = 'cacheOnly';
      this.emitStateChange();
      return false;
    }
  }

  async pushSave(reason: string, opts?: { forceWipe?: boolean }): Promise<boolean> {
    if (!isMiniGameEnv()) return false;
    if (this.flushing) return false;
    if (!this.session?.userId) return false;
    if (this.authority === 'cacheOnly' && !opts?.forceWipe) return false;
    if (!this.meta.dirty && !opts?.forceWipe) return true;

    this.flushing = true;
    this.emitStateChange();
    try {
      const headers: Record<string, string> = {};
      if (this.session.token) headers.Authorization = `Bearer ${this.session.token}`;
      const payload = this.save.exportCloudPayload();
      const res = await this.cloudHttp.postPath(
        CLOUD_SAVE_PUSH_PATH,
        {
          userId: this.session.userId,
          platform: this.platformName,
          schemaVersion: CURRENT_SCHEMA_VERSION,
          updatedAt: payload.updatedAt,
          baseRemoteUpdatedAt: opts?.forceWipe ? 0 : this.meta.baseRemoteUpdatedAt,
          forceWipe: opts?.forceWipe === true,
          reason,
          payload,
        },
        { headers, timeoutMs: 8000 },
      );

      if (res.statusCode === 409) {
        // 乐观并发冲突 (409 STALE_UPDATE)：拒绝旧缓存覆盖，自动改为下行拉取权威档
        this.flushing = false;
        if (!opts?.forceWipe) {
          await this.pullSave();
        }
        return false;
      }

      if (res.statusCode === 200) {
        const body = parseJsonObject(res.data);
        const savedAt = Number(body?.updatedAt || payload.updatedAt || Date.now());
        this.authority = 'confirmed';
        this.meta.baseRemoteUpdatedAt = savedAt;
        this.meta.updatedAt = savedAt;
        this.meta.dirty = false;
        this.meta.lastSyncAt = Date.now();
        this.saveMeta();
        return true;
      }
      return false;
    } catch {
      return false;
    } finally {
      this.flushing = false;
      this.emitStateChange();
    }
  }

  private schedulePush(): void {
    if (this.authority === 'cacheOnly') return;
    if (this.pushTimer) clearTimeout(this.pushTimer);
    this.pushTimer = setTimeout(() => {
      this.pushTimer = null;
      void this.pushSave('debounced');
    }, 2000);
  }

  /** 切后台 / 清档 / 关键里程碑立刻落盘并冲刷云端与埋点队列 */
  async flushNow(reason: string, opts?: { forceWipe?: boolean }): Promise<boolean> {
    if (this.pushTimer) {
      clearTimeout(this.pushTimer);
      this.pushTimer = null;
    }
    this.save.save();
    if (isMiniGameEnv()) {
      void this.analytics.flush();
    } else {
      this.analytics.persistQueue();
    }
    return this.pushSave(reason, opts);
  }

  /** 设置页「立即同步」手动同步闭环 */
  async syncNow(): Promise<{ ok: boolean; message: string }> {
    try {
      if (!this.session) {
        try {
          this.session = await PublishAuth.login({ forceRefresh: false });
        } catch {
          // stay offline
        }
      }
      await this.refreshGameManage(false);
      const pulled = await this.pullSave();
      if (pulled && this.authority === 'confirmed') {
        if (this.meta.dirty) {
          await this.pushSave('manual');
        }
        return { ok: true, message: '云端存档与账号状态已同步完成！' };
      }
      this.save.save();
      if (isMiniGameEnv()) {
        void this.analytics.flush();
      } else {
        this.analytics.persistQueue();
      }
      return {
        ok: true,
        message: '本地主备双槽已保存（账号与 GM 配置已刷新）',
      };
    } catch {
      return { ok: false, message: '网络波动，已优先保护本地双槽存档' };
    }
  }

  // ==================== STUDIO STANDARD: GM ONE-CLICK SAVE WIPE (LOCAL + CLOUD) ====================

  /**
   * 全工作室 GM 标配必选能力：一键清档（清空本地主备双槽 + 强制覆写云端存档 + 重建第 1 关全新初始档）
   */
  async gmWipeSave(): Promise<GmWipeResult> {
    if (!this.isGmAllowed()) {
      return { ok: false, cloudSynced: false, message: '当前账号无 GM 权限' };
    }
    if (!this.hasGmPermission('wipe')) {
      return { ok: false, cloudSynced: false, message: '当前 GM 角色缺少 wipe 清档权限' };
    }

    if (this.pushTimer) {
      clearTimeout(this.pushTimer);
      this.pushTimer = null;
    }

    const now = Date.now();
    this.save.wipeToFresh(now);
    this.meta = {
      updatedAt: now,
      baseRemoteUpdatedAt: 0,
      dirty: true,
      lastSyncAt: 0,
    };
    this.saveMeta();

    let cloudSynced = false;
    if (this.session?.userId) {
      cloudSynced = await this.pushSave('wipe', { forceWipe: true });
    }

    this.analytics.track('gm_wipe_save', {
      cloud_synced: cloudSynced,
      platform: this.platformName,
    });
    if (isMiniGameEnv()) {
      void this.analytics.flush();
    } else {
      this.analytics.persistQueue();
    }
    this.emitStateChange();

    return {
      ok: true,
      cloudSynced,
      message: cloudSynced
        ? '已清档并同步覆写云端！进度已重置至第 1 关'
        : '已清空本地主备双槽！进度已重置至第 1 关',
    };
  }

  // ==================== LIFECYCLE HOOKS (onHide / onShow) ====================

  private bindLifecycleHooks(): void {
    const native = getNativeApi();
    if (native?.onHide) {
      native.onHide(() => {
        this.lastHideAt = Date.now();
        this.analytics.trackSessionEnd('app-hide');
        this.analytics.persistQueue();
        void this.flushNow('hide');
      });
    }
    if (native?.onShow) {
      native.onShow(() => {
        if (this.lastHideAt > 0) {
          this.analytics.trackAppShow(Math.max(0, Date.now() - this.lastHideAt));
        }
        void defaultWxPrivacyGate.ensurePrivacy(false);
        void this.refreshGameManage(false);
      });
    }
    if (typeof document !== 'undefined' && typeof document.addEventListener === 'function') {
      document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'hidden') {
          this.analytics.persistQueue();
          void this.flushNow('visibility-hidden');
        }
      });
    }
    if (typeof window !== 'undefined' && typeof window.addEventListener === 'function') {
      window.addEventListener('pagehide', () => {
        this.analytics.persistQueue();
        void this.flushNow('pagehide');
      });
    }
  }

  private loadMeta(): CloudSyncMeta {
    try {
      const raw = this.storage.get(SAVE_CLOUD_META_KEY);
      if (raw) {
        const p = JSON.parse(raw) as Partial<CloudSyncMeta>;
        return {
          updatedAt: Number(p.updatedAt || this.save.data.updatedAt || Date.now()),
          baseRemoteUpdatedAt: Number(p.baseRemoteUpdatedAt || 0),
          dirty: Boolean(p.dirty),
          lastSyncAt: Number(p.lastSyncAt || 0),
        };
      }
    } catch {
      // ignore corrupted meta
    }
    return {
      updatedAt: this.save.data.updatedAt || Date.now(),
      baseRemoteUpdatedAt: 0,
      dirty: false,
      lastSyncAt: 0,
    };
  }

  private saveMeta(): void {
    try {
      this.storage.set(SAVE_CLOUD_META_KEY, JSON.stringify(this.meta));
    } catch {
      // ignore
    }
  }
}
