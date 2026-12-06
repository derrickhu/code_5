import { describe, expect, it } from 'vitest';
import {
  PublishAuth,
  type PublishHostLoginAdapter,
  type PublishStorageAdapter,
  type PublishTransportAdapter,
} from '@gp/publish-sdk';
import {
  PUBLISH_AUTH_GAME_KEY,
  SAVE_BACKUP_KEY,
  SAVE_PENDING_WIPE_KEY,
  SAVE_PRIMARY_KEY,
} from './CloudConfig';
import { PublishBridge } from './PublishBridge';
import { SaveStore } from '../sim/SaveStore';
import { GameSim } from '../sim/GameSim';

function createMemStorage(): PublishStorageAdapter & { store: Map<string, string> } {
  const store = new Map<string, string>();
  return {
    store,
    get(key: string): string | null {
      return store.get(key) ?? null;
    },
    set(key: string, value: string): void {
      store.set(key, value);
    },
    remove(key: string): void {
      store.delete(key);
    },
  };
}

function createWxHost(code = 'wx_code_test'): PublishHostLoginAdapter {
  return {
    platform: 'wechat',
    async getLoginCode() {
      return { code };
    },
  };
}

describe('PubSDK DualSlot SaveStore & Mandatory GM Save Wipe Standard', () => {
  it('rotates dual slots on save and completely clears both slots on wipeToFresh()', () => {
    const mem = createMemStorage();
    const save = new SaveStore(mem);

    // Advance progress, coins, workshop, charms, mute preferences
    save.gmJumpToLevel(12);
    save.gmGrantResources(5000, 10);
    save.gmMaxWorkshop();
    save.gmUnlockAllCharms();
    save.toggleBgm(); // bgmMuted -> true
    expect(save.data.unlockedLevel).toBe(12);
    expect(save.data.coins).toBeGreaterThanOrEqual(5000);
    expect(mem.store.has(SAVE_PRIMARY_KEY)).toBe(true);
    expect(mem.store.has(SAVE_BACKUP_KEY)).toBe(true);

    // Execute mandatory GM wipe
    save.wipeToFresh(Date.now() + 1000);

    // Must reset to fresh Level 1 starter state while preserving audio mute toggle
    expect(save.data.unlockedLevel).toBe(1);
    expect(save.data.currentLevel).toBe(1);
    expect(save.data.coins).toBe(180);
    expect(save.data.stars).toBe(0);
    expect(save.data.blasterChargeLv).toBe(1);
    expect(save.data.kittenNestLv).toBe(1);
    expect(save.data.unlockedCharms).toEqual(['charm_macaron_cat']);
    expect(save.data.bgmMuted).toBe(true);
    // Old backup slot must be wiped (not stale level-12 snapshot!)
    expect(mem.store.has(SAVE_BACKUP_KEY)).toBe(false);

    // Reloading from storage confirms fresh Level 1 persists cleanly
    const reloaded = new SaveStore(mem);
    expect(reloaded.data.unlockedLevel).toBe(1);
    expect(reloaded.data.coins).toBe(180);
    expect(reloaded.data.blasterChargeLv).toBe(1);
  });

  it('supports GM difficulty inspection jump, unlock-all, and instant 3-star win', () => {
    const mem = createMemStorage();
    const save = new SaveStore(mem);
    const jumped = save.gmJumpToLevel(9);
    expect(jumped).toBe(9);
    expect(save.data.unlockedLevel).toBe(9);
    expect(save.data.currentLevel).toBe(9);

    save.gmUnlockAllLevels();
    expect(save.data.unlockedLevel).toBe(30);

    const sim = new GameSim();
    sim.startLevel(9);
    expect(sim.gmInstantWin()).toBe(true);
    expect(sim.phase).toBe('won');
    const winEv = sim.drainEvents().find((e) => e.type === 'win');
    expect(winEv).toBeDefined();
    if (winEv && winEv.type === 'win') {
      expect(winEv.levelId).toBe(9);
      expect(winEv.starsEarned).toBe(3);
    }
  });
});

describe('PublishBridge Real-Device UnionID GM, Silent Refresh, Domain Diagnostics & Standard Wipe', () => {
  it('activates global UnionID GM immediately during prewarmAndSync on a real phone (isDevtools=false)', async () => {
    PublishAuth.clearSession();
    const mem = createMemStorage();
    const save = new SaveStore(mem);
    const seenUrls: string[] = [];

    const transport: PublishTransportAdapter = {
      async request(opts) {
        seenUrls.push(opts.url);
        if (opts.url.includes('/v1/auth/login')) {
          return {
            statusCode: 200,
            data: {
              ok: true,
              game_key: PUBLISH_AUTH_GAME_KEY,
              platform: 'wechat',
              user_id: 'wx:oOpenTest',
              open_id: 'oOpenTest',
              union_id: 'oUnionGmCore',
              union_ready: true,
              token: 'jwt_test_token',
              expires_at: Date.now() + 3600_000,
            },
          };
        }
        if (opts.url.includes('/api/client/v1/game-config')) {
          const body = opts.data as Record<string, unknown>;
          const matched = body.union_id === 'oUnionGmCore';
          return {
            statusCode: 200,
            data: {
              ok: true,
              identity: {
                user_id: 'wx:oOpenTest',
                open_id: 'oOpenTest',
                union_id: body.union_id || '',
                player_code: 'C7RF-G25K',
              },
              gm: matched
                ? {
                    enabled: true,
                    scope: 'global',
                    matched_by: 'unionid',
                    role: 'admin',
                    permissions: ['*'],
                    label: 'dk',
                  }
                : { enabled: false, scope: 'none', matched_by: 'none', role: 'none', permissions: [] },
            },
          };
        }
        if (opts.url.includes('/naiyou-api/save/pull')) {
          return { statusCode: 200, data: { ok: true, exists: false } };
        }
        if (opts.url.includes('/analytics-ingest/track')) {
          return { statusCode: 200, data: { ok: true } };
        }
        return { statusCode: 404, data: { ok: false } };
      },
    };

    const bridge = new PublishBridge(save, {
      adapters: { host: createWxHost(), transport, storage: mem },
      isDevtools: () => false,
      isMiniGame: () => true,
      disableTimers: true,
    });

    // Fail-closed BEFORE remote check resolves
    expect(bridge.isGmAllowed()).toBe(false);

    await bridge.prewarmAndSync(4000);

    // GM MUST already be unlocked right when prewarmAndSync resolves (before splash dismissal!)
    expect(bridge.isGmAllowed()).toBe(true);
    expect(bridge.getManageState().matchedBy).toBe('unionid');
    expect(bridge.getDiagnosticSnapshot().unionReady).toBe(true);
    expect(bridge.getDiagnosticSnapshot().playerCode).toBe('C7RF-G25K');
    expect(seenUrls.some((u) => u.includes('/analytics-ingest/track'))).toBe(true);
    bridge.dispose();
  });

  it('auto-rechecks GameManage and enables GM when PublishAuth silent UnionID refresh completes asynchronously', async () => {
    PublishAuth.clearSession();
    const mem = createMemStorage();
    // Seed a cached session with EMPTY unionId (simulating pre-OpenPlatform bind cache)
    const sessionKey = `__gp_publish_auth_${PUBLISH_AUTH_GAME_KEY}_wechat__`;
    mem.set(
      sessionKey,
      JSON.stringify({
        gameKey: PUBLISH_AUTH_GAME_KEY,
        platform: 'wechat',
        userId: 'wx:oOpenLegacy',
        openId: 'oOpenLegacy',
        unionId: '',
        anonymousOpenId: '',
        unionReady: false,
        token: 'jwt_old',
        expiresAt: Date.now() + 3600_000,
        ttlSec: 3600,
        serverTime: Date.now(),
      }),
    );

    const save = new SaveStore(mem);
    let stateChanges = 0;

    const transport: PublishTransportAdapter = {
      async request(opts) {
        if (opts.url.includes('/v1/auth/login')) {
          // Background silent refresh returns fresh union_id
          await new Promise((r) => setTimeout(r, 25));
          return {
            statusCode: 200,
            data: {
              ok: true,
              game_key: PUBLISH_AUTH_GAME_KEY,
              platform: 'wechat',
              user_id: 'wx:oOpenLegacy',
              open_id: 'oOpenLegacy',
              union_id: 'oUnionFresh',
              union_ready: true,
              token: 'jwt_fresh',
              expires_at: Date.now() + 3600_000,
            },
          };
        }
        if (opts.url.includes('/api/client/v1/game-config')) {
          const body = opts.data as Record<string, unknown>;
          const matched = body.union_id === 'oUnionFresh';
          return {
            statusCode: 200,
            data: {
              ok: true,
              identity: {
                user_id: 'wx:oOpenLegacy',
                open_id: 'oOpenLegacy',
                union_id: body.union_id || '',
                player_code: 'C7RF-G25K',
              },
              gm: matched
                ? { enabled: true, scope: 'global', matched_by: 'unionid', role: 'admin', permissions: ['*'] }
                : { enabled: false, scope: 'none', matched_by: 'none', role: 'none', permissions: [] },
            },
          };
        }
        return { statusCode: 200, data: { ok: true, exists: false } };
      },
    };

    const bridge = new PublishBridge(save, {
      adapters: { host: createWxHost(), transport, storage: mem },
      isDevtools: () => false,
      isMiniGame: () => true,
      disableTimers: true,
    });
    bridge.onStateChange(() => {
      stateChanges++;
    });

    await bridge.prewarmAndSync(4000);
    // Wait briefly for PublishAuth's background scheduleSilentUnionRefresh -> onSessionChange -> refreshGameManage
    await new Promise((r) => setTimeout(r, 80));

    expect(bridge.isGmAllowed()).toBe(true);
    expect(bridge.getDiagnosticSnapshot().unionId).toBe('oUnionFresh');
    expect(bridge.getManageState().matchedBy).toBe('unionid');
    expect(stateChanges).toBeGreaterThan(0);
    bridge.dispose();
  });

  it('stays fail-closed and flags domainBlocked diagnostic when WeChat blocks request domain', async () => {
    PublishAuth.clearSession();
    const mem = createMemStorage();
    const save = new SaveStore(mem);

    const transport: PublishTransportAdapter = {
      async request() {
        throw new Error('request:fail url not in domain list');
      },
    };

    const bridge = new PublishBridge(save, {
      adapters: { host: createWxHost(), transport, storage: mem },
      isDevtools: () => false,
      isMiniGame: () => true,
      disableTimers: true,
    });

    await bridge.prewarmAndSync(4000);

    expect(bridge.isGmAllowed()).toBe(false);
    const diag = bridge.getDiagnosticSnapshot();
    expect(diag.domainBlocked).toBe(true);
    expect(diag.lastNetworkHint).toContain('url not in domain list');

    // Non-GM real phone MUST be denied GM wipe (fail-closed)
    save.gmJumpToLevel(10);
    const denied = await bridge.gmWipeSave();
    expect(denied.ok).toBe(false);
    expect(save.data.unlockedLevel).toBe(10);
    bridge.dispose();
  });

  it('executes standardized GM physical /save/wipe and prevents offline ghost cloud resurrection', async () => {
    PublishAuth.clearSession();
    const mem = createMemStorage();
    const save = new SaveStore(mem);
    save.gmJumpToLevel(15);

    let wipeCalls = 0;
    let offline = true;

    const transport: PublishTransportAdapter = {
      async request(opts) {
        if (opts.url.includes('/v1/auth/login')) {
          return {
            statusCode: 200,
            data: {
              ok: true,
              game_key: PUBLISH_AUTH_GAME_KEY,
              platform: 'wechat',
              user_id: 'wx:oGmWiper',
              open_id: 'oGmWiper',
              union_id: 'oUnionGmCore',
              union_ready: true,
              token: 'jwt_gm',
              expires_at: Date.now() + 3600_000,
            },
          };
        }
        if (opts.url.includes('/api/client/v1/game-config')) {
          return {
            statusCode: 200,
            data: {
              ok: true,
              identity: { user_id: 'wx:oGmWiper', open_id: 'oGmWiper', union_id: 'oUnionGmCore', player_code: 'WIPE-0001' },
              gm: { enabled: true, scope: 'global', matched_by: 'unionid', role: 'admin', permissions: ['*'] },
            },
          };
        }
        if (opts.url.includes('/naiyou-api/save/wipe')) {
          if (offline) throw new Error('network offline');
          wipeCalls++;
          return { statusCode: 200, data: { ok: true, wiped: true, deleted: 1 } };
        }
        if (opts.url.includes('/naiyou-api/save/push')) {
          if (offline) throw new Error('network offline');
          return { statusCode: 200, data: { ok: true, updatedAt: Date.now() } };
        }
        if (opts.url.includes('/naiyou-api/save/pull')) {
          if (wipeCalls > 0) {
            return { statusCode: 200, data: { ok: true, exists: false } };
          }
          // Old stale cloud save at Level 15 that MUST NOT resurrect!
          return {
            statusCode: 200,
            data: { ok: true, exists: true, updatedAt: Date.now() + 99999, payload: { unlockedLevel: 15, currentLevel: 15 } },
          };
        }
        return { statusCode: 200, data: { ok: true } };
      },
    };

    const bridge = new PublishBridge(save, {
      adapters: { host: createWxHost(), transport, storage: mem },
      isDevtools: () => false,
      isMiniGame: () => true,
      disableTimers: true,
    });

    await bridge.prewarmAndSync(4000);
    expect(bridge.isGmAllowed()).toBe(true);

    // 1. Offline wipe: clears local immediately and persists SAVE_PENDING_WIPE_KEY
    const offlineWipe = await bridge.gmWipeSave();
    expect(offlineWipe.cloudSynced).toBe(false);
    expect(save.data.unlockedLevel).toBe(1);
    expect(mem.get(SAVE_PENDING_WIPE_KEY)).toBeTruthy();

    // 2. Network returns and pullSave runs: MUST execute /save/wipe FIRST so Level 15 does NOT resurrect!
    offline = false;
    await bridge.pullSave();
    expect(wipeCalls).toBe(1);
    expect(mem.get(SAVE_PENDING_WIPE_KEY)).toBeNull();
    expect(save.data.unlockedLevel).toBe(1);
    bridge.dispose();
  });
});
