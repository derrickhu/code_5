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
  executeStandardGmWipe,
  formatVersionFooter,
  hideWxLoadingPage,
  resolveAppVersion,
  type AppVersionSnapshot,
  type ClaimCodeReply,
  type GameManageState,
  type PublishHostLoginAdapter,
  type PublishSession,
  type PublishStorageAdapter,
  type PublishTransportAdapter,
  type ReleaseControlState,
  type VersionGateStatus,
} from '@gp/publish-sdk';
import {
  ANALYTICS_GAME_KEY,
  APP_BUILD_VERSION,
  CLOUD_FALLBACK_ORIGIN,
  CLOUD_PRIMARY_ORIGIN,
  CLOUD_SAVE_PULL_PATH,
  CLOUD_SAVE_PUSH_PATH,
  CLOUD_SAVE_WIPE_PATH,
  GAME_DISPLAY_NAME,
  MANAGE_GAME_KEY,
  PUBLISH_AUTH_GAME_KEY,
  SAVE_BACKUP_KEY,
  SAVE_CLOUD_META_KEY,
  SAVE_PENDING_WIPE_KEY,
  SAVE_PRIMARY_KEY,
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
  domainBlocked: boolean;
  lastNetworkHint: string;
  releaseControl: ReleaseControlState;
}

export interface PublishBridgeTestOverrides {
  adapters?: {
    host: PublishHostLoginAdapter;
    transport: PublishTransportAdapter;
    storage: PublishStorageAdapter;
  };
  isDevtools?: () => boolean;
  isMiniGame?: () => boolean;
  disableTimers?: boolean;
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

function isWeChatDomainBlockedError(msg: string): boolean {
  const lower = String(msg || '').toLowerCase();
  return (
    lower.includes('domain list') ||
    lower.includes('not in domain') ||
    lower.includes('合法域名') ||
    lower.includes('url not in')
  );
}

/**
 * 《奶油捏捏消》(code_5 / gameKey: naiyou) 统一 PubSDK 薄适配层（全部底座协议委托最新 @gp/publish-sdk）
 *
 * 1. 统一登录主路径：PublishAuth.init + PublishAuth.login + onSessionChange 监听（含开放平台 UnionID 后台静默补刷）
 * 2. 经分埋点：PublishAnalyticsClient（严守 setUserId -> trackSessionStart 时序 + 启动冲刷 + 周期/onHide 冲刷）
 * 3. 旁路通用游戏管理：GameManageClient（远程 GM 白名单 + 8 位短码 + 5 连点 6 位认领码 + release_control 版本闸门，fail-closed）
 * 4. CloudBase 云存档：pullSave / pushSave / wipeSave / baseRemoteUpdatedAt 409 STALE_UPDATE 下行覆盖 / cacheOnly 保护 / onHide 落盘
 * 5. 微信合规：defaultWxPrivacyGate 官方隐私门 + copyToClipboard + hideWxLoadingPage + 动态版本号
 * 6. 工作室 GM 标配：executeStandardGmWipe（严格权限校验 + 清空本地双槽 + /save/wipe 物理删档 + forceWipe 兜底 + 离线防复活标记）
 */
export class PublishBridge {
  readonly save: SaveStore;
  readonly analytics: PublishAnalyticsClient;
  readonly manage: GameManageClient;

  private readonly storage: PublishStorageAdapter;
  private readonly cloudHttp: CloudBaseHttpClient;
  private readonly platformName: string;
  private readonly isDevtoolsFn: () => boolean;
  private readonly isMiniGameFn: () => boolean;
  private readonly disableTimers: boolean;
  private readonly changeListeners = new Set<() => void>();
  private readonly unsubSession: () => void;

  private session: PublishSession | null = null;
  private authority: CloudAuthority = 'unknown';
  private meta: CloudSyncMeta;
  private pushTimer: ReturnType<typeof setTimeout> | null = null;
  private analyticsTimer: ReturnType<typeof setInterval> | null = null;
  private flushing = false;
  private wiping = false;
  private startupRunning = false;
  private sessionStarted = false;
  private manageFetchedWithUnion = false;
  private domainBlocked = false;
  private lastNetworkError = '';
  private bootPromise: Promise<void> | null = null;
  private lastHideAt = 0;

  constructor(save: SaveStore, overrides?: PublishBridgeTestOverrides) {
    this.save = save;
    const rawAdapters = overrides?.adapters ?? createAutoMiniGameAdapters();
    this.storage = rawAdapters.storage;
    this.platformName = rawAdapters.host.platform;
    this.isDevtoolsFn = overrides?.isDevtools ?? isDevtoolsEnv;
    this.isMiniGameFn = overrides?.isMiniGame ?? isMiniGameEnv;
    this.disableTimers = Boolean(overrides?.disableTimers);

    // Non-intrusive transport diagnostic tap: detects WeChat `url not in domain list` without altering SDK retry behavior
    const diagTransport: PublishTransportAdapter = {
      request: async (reqOpts) => {
        try {
          const res = await rawAdapters.transport.request(reqOpts);
          if (res && res.statusCode > 0) {
            this.domainBlocked = false;
            this.lastNetworkError = '';
          }
          return res;
        } catch (err) {
          const msg = err instanceof Error ? err.message : String(err || 'network error');
          this.lastNetworkError = msg;
          if (isWeChatDomainBlockedError(msg)) {
            this.domainBlocked = true;
          }
          throw err;
        }
      },
    };

    // 1. Unified Login Primary Path (independent publish-auth SCF, zero game-analysis coupling)
    PublishAuth.init({
      authBaseUrl: DEFAULT_PUBLISH_AUTH_BASE_URL,
      gameKey: PUBLISH_AUTH_GAME_KEY,
      host: rawAdapters.host,
      transport: diagTransport,
      storage: rawAdapters.storage,
      timeoutMs: 8000,
    });
    this.session = PublishAuth.getSession();

    // 2. CloudBase HTTP client (primary *.service.tcloudbase.com + status==0 fallback)
    this.cloudHttp = new CloudBaseHttpClient(
      diagTransport,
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
      storage: rawAdapters.storage,
      transport: diagTransport,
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

    // 4. Bypass GameManageClient (remote GM whitelist + 8-char short code + 6-digit claim code + release_control)
    this.manage = new GameManageClient({
      gameKey: MANAGE_GAME_KEY,
      transport: diagTransport,
      storage: rawAdapters.storage,
      isDevtools: this.isDevtoolsFn,
      primaryOrigin: CLOUD_PRIMARY_ORIGIN,
      fallbackOrigin: CLOUD_FALLBACK_ORIGIN,
    });

    this.meta = this.loadMeta();

    // Subscribe to PublishAuth session updates (critical for @gp/publish-sdk silent UnionID refresh!)
    this.unsubSession = PublishAuth.onSessionChange((next) => {
      const prevUnion = this.session?.unionId || '';
      const prevUser = this.session?.userId || '';
      this.session = next;
      if (next?.userId && next.userId !== prevUser) {
        this.analytics.setUserId(next.userId, { trackLogin: true });
      }
      const unionJustArrived = Boolean(next?.unionId && next.unionId !== prevUnion);
      if (
        !this.startupRunning &&
        this.isMiniGameFn() &&
        next &&
        (unionJustArrived || (Boolean(next.unionId) && !this.manageFetchedWithUnion && !this.manage.getState().remoteGmEnabled))
      ) {
        void this.refreshGameManage(false);
      }
      this.emitStateChange();
    });

    // Subscribe to local save mutations for debounced cloud push
    this.save.onDirty(() => {
      if (this.wiping) return;
      this.meta.updatedAt = Math.max(this.save.data.updatedAt || Date.now(), this.meta.updatedAt + 1);
      this.meta.dirty = true;
      this.saveMeta();
      this.schedulePush();
    });

    this.bindLifecycleHooks();
  }

  dispose(): void {
    this.unsubSession();
    if (this.pushTimer) {
      clearTimeout(this.pushTimer);
      this.pushTimer = null;
    }
    if (this.analyticsTimer) {
      clearInterval(this.analyticsTimer);
      this.analyticsTimer = null;
    }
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

  /** 启动预热：登录 -> 绑定经分用户 -> 触发 session_start -> 并行拉取远程 GM + 云存档(超时降级 cacheOnly) */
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
    this.startupRunning = true;
    try {
      // Step 1: Primary Login Path (auto-schedules silent UnionID refresh if cached WeChat session lacks unionId)
      try {
        this.session = await PublishAuth.login();
      } catch (err) {
        const msg = err instanceof Error ? err.message : String(err || 'login failed');
        this.lastNetworkError = msg;
        if (isWeChatDomainBlockedError(msg)) this.domainBlocked = true;
        console.warn('[PublishBridge] login degraded to local cacheOnly:', msg);
        this.authority = 'cacheOnly';
      }

      // Step 2: Strict Analytics Order (setUserId BEFORE trackSessionStart)
      this.ensureSessionStarted();

      // Local Web preview (127.0.0.1) skips browser-CORS-blocked CloudBase endpoints cleanly;
      // WeChat/Douyin runtimes execute full live wx.request/tt.request pipeline without CORS restriction.
      if (!this.isMiniGameFn()) {
        this.authority = 'cacheOnly';
        this.emitStateChange();
        return;
      }

      // Step 3: Concurrently resolve Bypass GameManage (remote GM whitelist + short code) & Startup Cloud Save Pull
      // Awaiting both in parallel guarantees GM badge is ready BEFORE splash dismissal (zero delayed UI miss!)
      const pullWork = this.session?.userId
        ? this.pullSave()
        : Promise.resolve().then(() => {
            this.authority = 'cacheOnly';
            return false;
          });
      await Promise.allSettled([this.refreshGameManage(false), pullWork]);

      // Step 4: Flush startup analytics immediately & maintain periodic flush
      void this.analytics.flush();
      if (!this.disableTimers && !this.analyticsTimer) {
        this.analyticsTimer = setInterval(() => {
          if (this.isMiniGameFn() && this.analytics.getPendingCount() > 0) {
            void this.analytics.flush();
          }
        }, 30_000);
      }

      this.emitStateChange();
    } finally {
      this.startupRunning = false;
    }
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
    return this.isDevtoolsFn();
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
    return this.manage.hasPermission(perm);
  }

  getManageState(): GameManageState {
    return this.manage.getState();
  }

  getReleaseControl(): ReleaseControlState {
    return this.manage.getReleaseControl();
  }

  evaluateVersionGate(): VersionGateStatus {
    return this.manage.evaluateVersionGate(APP_BUILD_VERSION);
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
    if (this.domainBlocked) return '微信合法域名未配置（仅本地）';
    if (this.authority === 'confirmed') {
      return this.meta.dirty ? '云端已连 · 待同步' : '云端已同步';
    }
    if (this.authority === 'cacheOnly') {
      return '本地双槽保护中';
    }
    return '连接云端中…';
  }

  getLastNetworkHint(): string {
    if (this.domainBlocked) {
      return '检测到微信合法域名拦截（url not in domain list）：请先点右上角「…→打开调试」，或在公众平台配置 request 合法域名 rosa-env-d7grf78r5dbd37323.service.tcloudbase.com';
    }
    if (this.lastNetworkError) {
      return `最近网络异常：${this.lastNetworkError.slice(0, 120)}`;
    }
    return '';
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
        ? `远程授权 (${st.matchedBy || 'whitelist'} · ${st.scope || 'global'} · ${st.role || 'admin'})`
        : this.domainBlocked
          ? '普通玩家态（微信合法域名未配置导致请求被拦）'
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
      domainBlocked: this.domainBlocked,
      lastNetworkHint: this.getLastNetworkHint(),
      releaseControl: this.getReleaseControl(),
    };
  }

  async refreshGameManage(forceReloginIfMissingUnion = false): Promise<boolean> {
    if (!this.isMiniGameFn()) return false;
    try {
      if (!this.session || (forceReloginIfMissingUnion && this.platformName === 'wechat' && !this.session.unionId)) {
        try {
          this.session = await PublishAuth.login({ forceRefresh: forceReloginIfMissingUnion });
        } catch (err) {
          const msg = err instanceof Error ? err.message : String(err || '');
          if (msg) {
            this.lastNetworkError = msg;
            if (isWeChatDomainBlockedError(msg)) this.domainBlocked = true;
          }
        }
      }
      const s = this.session;
      const userId = s?.userId || `local:${this.save.data.playerShortCode}`;
      const openId = s?.openId || this.save.data.playerShortCode;
      const unionId = s?.unionId || '';
      if (unionId) this.manageFetchedWithUnion = true;
      const ok = await this.manage.fetchGameConfig({
        platform: this.platformName,
        userId,
        openId,
        unionId,
        appVersion: APP_BUILD_VERSION,
      });
      const st = this.manage.getState();
      // eslint-disable-next-line no-console
      console.info(
        `[PublishBridge] game-config ok=${ok} unionReady=${Boolean(unionId)} gmAllowed=${this.isGmAllowed()} matchedBy=${st.matchedBy} scope=${st.scope} domainBlocked=${this.domainBlocked}`,
      );
      this.emitStateChange();
      return ok;
    } catch {
      this.emitStateChange();
      return false;
    }
  }

  /** 版本号 5 连点触发：若微信真机缺 UnionID 自动刷新主路径登录，再请求 5 分钟一次性 6 位认领码 */
  async requestClaimCode(): Promise<ClaimCodeReply> {
    if (!this.isMiniGameFn()) {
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
    // Also refresh game-config right after claim code in case UnionID was freshly acquired
    if (s?.unionId && !this.manage.getState().remoteGmEnabled) {
      void this.refreshGameManage(false);
    }
    this.emitStateChange();
    return reply;
  }

  // ==================== CLOUDBASE CLOUD SAVE (pull / push / wipe / 409 STALE_UPDATE / onHide) ====================

  private async executeRemoteWipeRequest(): Promise<{ available: boolean; success: boolean; error?: string }> {
    if (!this.isMiniGameFn() || (!this.session?.token && !this.session?.userId)) {
      return { available: false, success: false };
    }
    const headers: Record<string, string> = {};
    if (this.session.token) headers.Authorization = `Bearer ${this.session.token}`;

    // 1. Primary: physical document deletion via POST /naiyou-api/save/wipe
    try {
      const res = await this.cloudHttp.postPath(
        CLOUD_SAVE_WIPE_PATH,
        {
          userId: this.session.userId,
          platform: this.platformName,
          reason: 'gm_wipe',
        },
        { headers, timeoutMs: 8000 },
      );
      if (res.statusCode === 200) {
        this.storage.remove?.(SAVE_PENDING_WIPE_KEY);
        this.authority = 'confirmed';
        this.meta.baseRemoteUpdatedAt = 0;
        this.meta.dirty = false;
        this.meta.lastSyncAt = Date.now();
        this.saveMeta();
        return { available: true, success: true };
      }
    } catch (err) {
      const msg = err instanceof Error ? err.message : String(err || 'wipe error');
      if (isWeChatDomainBlockedError(msg)) {
        return { available: true, success: false, error: '微信合法域名未配置' };
      }
    }

    // 2. Fallback: forceWipe overwrite via POST /naiyou-api/save/push
    const pushed = await this.pushSave('wipe', { forceWipe: true });
    if (pushed) {
      this.storage.remove?.(SAVE_PENDING_WIPE_KEY);
      return { available: true, success: true };
    }
    return {
      available: true,
      success: false,
      error: this.domainBlocked ? '微信合法域名未配置' : this.lastNetworkError || '云端删档请求失败',
    };
  }

  async pullSave(): Promise<boolean> {
    if (!this.isMiniGameFn() || (!this.session?.token && !this.session?.userId)) {
      this.authority = 'cacheOnly';
      return false;
    }
    // Anti-ghost-resurrection guard: if a previous offline GM wipe is still pending cloud sync, wipe remote FIRST!
    if (this.storage.get(SAVE_PENDING_WIPE_KEY)) {
      const wipeOutcome = await this.executeRemoteWipeRequest();
      if (!wipeOutcome.success) {
        this.authority = 'cacheOnly';
        this.emitStateChange();
        return false;
      }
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
    if (!this.isMiniGameFn()) return false;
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
    if (this.authority === 'cacheOnly' || this.wiping || this.disableTimers) return;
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
    if (this.isMiniGameFn()) {
      void this.analytics.flush();
    } else {
      this.analytics.persistQueue();
    }
    return this.pushSave(reason, opts);
  }

  /** 设置页「立即同步」手动同步闭环（若微信端缺 UnionID 自动强刷登录并更新远程 GM） */
  async syncNow(): Promise<{ ok: boolean; message: string }> {
    try {
      await this.refreshGameManage(true);
      const pulled = await this.pullSave();
      if (pulled && this.authority === 'confirmed') {
        if (this.meta.dirty) {
          await this.pushSave('manual');
        }
        return { ok: true, message: '云端存档与账号状态已同步完成！' };
      }
      this.save.save();
      if (this.isMiniGameFn()) {
        void this.analytics.flush();
      } else {
        this.analytics.persistQueue();
      }
      if (this.domainBlocked) {
        return {
          ok: false,
          message: '微信合法域名未配置，请开启调试或配置 *.service.tcloudbase.com',
        };
      }
      return {
        ok: true,
        message: '本地主备双槽已保存（账号与 GM 配置已刷新）',
      };
    } catch {
      return { ok: false, message: '网络波动，已优先保护本地双槽存档' };
    }
  }

  // ==================== STUDIO STANDARD: GM ONE-CLICK SAVE WIPE (executeStandardGmWipe + /save/wipe) ====================

  /**
   * 全工作室 GM 标配必选能力（委托 @gp/publish-sdk executeStandardGmWipe）：
   * 权限校验 -> 竞态熔断锁 -> 清空本地双槽与元信息 -> 持久化防复活标记 -> 物理删档 /save/wipe (兜底 forceWipe) -> 重建第 1 关新手档
   */
  async gmWipeSave(): Promise<GmWipeResult> {
    if (this.pushTimer) {
      clearTimeout(this.pushTimer);
      this.pushTimer = null;
    }
    this.wiping = true;
    try {
      const result = await executeStandardGmWipe({
        manage: this.manage,
        storage: this.storage,
        savePrimaryKey: SAVE_PRIMARY_KEY,
        saveBackupKey: SAVE_BACKUP_KEY,
        extraLocalKeys: [SAVE_CLOUD_META_KEY],
        resetMemoryAndInitFresh: () => {
          const now = Date.now();
          this.save.wipeToFresh(now);
          this.meta = {
            updatedAt: now,
            baseRemoteUpdatedAt: 0,
            dirty: true,
            lastSyncAt: 0,
          };
          this.saveMeta();
          this.storage.set(SAVE_PENDING_WIPE_KEY, String(now));
        },
        wipeRemote: async () => this.executeRemoteWipeRequest(),
      });

      if (result.permissionDenied) {
        return { ok: false, cloudSynced: false, message: result.message };
      }

      this.analytics.track('gm_wipe_save', {
        cloud_synced: result.remoteWiped,
        platform: this.platformName,
      });
      if (this.isMiniGameFn()) {
        void this.analytics.flush();
      } else {
        this.analytics.persistQueue();
      }
      this.emitStateChange();

      return {
        ok: result.ok || result.localCleared,
        cloudSynced: result.remoteWiped,
        message: result.message,
      };
    } finally {
      this.wiping = false;
    }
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
