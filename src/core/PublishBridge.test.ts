import { describe, expect, it } from 'vitest';
import type { PublishStorageAdapter } from '@gp/publish-sdk';
import { SAVE_BACKUP_KEY, SAVE_PRIMARY_KEY } from './CloudConfig';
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
