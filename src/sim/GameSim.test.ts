import { describe, expect, it } from 'vitest';
import type { PublishStorageAdapter } from '@gp/publish-sdk';
import { LEVELS, TOTAL_CAMPAIGN_LEVELS } from '../balance/chapters';
import { DAILY_CHALLENGES } from '../balance/dailyChallenges';
import { computeOfflineJarCoins, computeWorkshopBuffs, getBlasterChargeUpgradeCost, MAX_WORKSHOP_LV } from '../balance/workshop';
import { GameSim } from './GameSim';
import { CURRENT_SCHEMA_VERSION, SaveStore } from './SaveStore';
import { TrackSpline } from './spline';
import type { GridCannon } from './types';

function pickSmartGridCannon(sim: GameSim): GridCannon | null {
  const ready = sim.gridCannons.filter((c) => sim.canDeployGridCannon(c.id).ok);
  if (ready.length === 0) return null;

  const visible = sim.nodes.filter((n) => n.dist >= 35 && !sim.isNodeInTunnel(n));
  const visibleColors = new Set(visible.map((n) => n.color));
  const frontColors = visible.slice(0, 8).map((n) => n.color);
  const lv1Counts = new Map<string, number>();
  const shelfAmmo = new Map<string, number>();
  const visibleHp = new Map<string, number>();

  for (const s of sim.slots) {
    if (!s) continue;
    if (s.level === 1) lv1Counts.set(s.color, (lv1Counts.get(s.color) ?? 0) + 1);
    shelfAmmo.set(s.color, (shelfAmmo.get(s.color) ?? 0) + s.ammo);
  }
  for (const n of visible) visibleHp.set(n.color, (visibleHp.get(n.color) ?? 0) + n.hp);

  let best: GridCannon | null = null;
  let bestScore = -1e9;
  for (const c of ready) {
    let sc = 0;
    const color = c.color;
    if ((lv1Counts.get(color) ?? 0) >= 2) sc += sim.frostSealedSlot >= 0 ? 440 : 350;
    const under = (shelfAmmo.get(color) ?? 0) < (visibleHp.get(color) ?? 0);
    if (frontColors[0] === color) sc += under ? 180 : 65;
    else if (frontColors.includes(color)) sc += under ? 130 : 45;
    else if (visibleColors.has(color)) sc += under ? 80 : 25;
    else sc -= 42;

    // Bonus for unblocking other cannons behind us (spatial peeling intelligence!)
    let unblocksUseful = 0;
    for (const other of sim.gridCannons) {
      if (other.id === c.id) continue;
      if (sim.getGridBlocker(other.id) === c.id) {
        unblocksUseful += frontColors.includes(other.color) || (lv1Counts.get(other.color) ?? 0) >= 2 ? 42 : 16;
      }
    }
    sc += unblocksUseful;
    if (c.length === 2 && under) sc += 22;
    if (sc > bestScore) {
      bestScore = sc;
      best = c;
    }
  }
  return best;
}

describe('TrackSpline & Upper-Arena Geometry', () => {
  it('samples smoothly across the compact upper-arena S-curve', () => {
    const spline = new TrackSpline();
    expect(spline.totalLength).toBeGreaterThan(1800);
    const start = spline.sampleAt(0);
    const mid = spline.sampleAt(spline.totalLength * 0.5);
    const end = spline.sampleAt(spline.totalLength);
    expect(start.y).toBeLessThan(mid.y);
    expect(mid.y).toBeLessThan(end.y);
    expect(end.y).toBeLessThan(760);
  });
});

describe('GameSim v2.0.0 2D Arrow-Unblocking Grid & Core Mechanics', () => {
  it('triggers 3-to-1 Lv.2 Crown merge from L1 2D Grid taps and Lv.3 Unicorn merge', () => {
    const sim = new GameSim();
    sim.startLevel(1);
    expect(sim.isGridMode).toBe(true);
    // First 3 cannons in L1 Row 0 are unblocked outward Pink cannons!
    const topPinks = sim.gridCannons.filter((c) => c.row === 0 && c.color === 'pink');
    expect(topPinks.length).toBe(3);
    expect(sim.deployGridCannon(topPinks[0].id)).toBe(true);
    expect(sim.deployGridCannon(topPinks[1].id)).toBe(true);
    expect(sim.deployGridCannon(topPinks[2].id)).toBe(true);
    expect(sim.getOccupiedSlotCount()).toBe(1);
    expect(sim.slots.find((s) => s !== null)?.level).toBe(2);

    sim.slots[0] = { id: 101, slotIndex: 0, color: 'pink', level: 2, ammo: 14, maxAmmo: 18, fireCooldown: 0.2, recoil: 0, popIn: 0, aimAngle: 0 };
    sim.slots[1] = { id: 102, slotIndex: 1, color: 'blue', level: 2, ammo: 14, maxAmmo: 18, fireCooldown: 0.2, recoil: 0, popIn: 0, aimAngle: 0 };
    sim.slots[2] = { id: 103, slotIndex: 2, color: 'gold', level: 2, ammo: 14, maxAmmo: 18, fireCooldown: 0.2, recoil: 0, popIn: 0, aimAngle: 0 };
    expect(sim.tryResolveMerges()).toBe(true);
    expect(sim.slots[0]?.level).toBe(3);
  });

  it('enforces 2D ray-blocking, 2-cell heavy cannons, Mystery unwrap, Ice-Count shatter, Energy Links, Garages & Key-Padlocks', () => {
    // 1. L1 Arrow Ray-Blocking: (1,1) points UP and is blocked by (0,1)!
    const sim1 = new GameSim();
    sim1.startLevel(1);
    const front01 = sim1.gridCannons.find((c) => c.row === 0 && c.col === 1)!;
    const behind11 = sim1.gridCannons.find((c) => c.row === 1 && c.col === 1)!;
    expect(sim1.canDeployGridCannon(behind11.id).ok).toBe(false);
    expect(sim1.deployGridCannon(behind11.id)).toBe(false);
    expect(behind11.bumpAnim).toBeGreaterThan(0);
    // Peel (0,1) -> immediately frees (1,1)!
    expect(sim1.deployGridCannon(front01.id)).toBe(true);
    expect(sim1.canDeployGridCannon(behind11.id).ok).toBe(true);

    // 2. L3 introduces 2-Cell Elongated Heavy Cannons
    const sim3 = new GameSim();
    sim3.startLevel(3);
    expect(sim3.gridCannons.some((c) => c.length === 2)).toBe(true);

    // 3. L5 introduces ❓ Mystery Cannons that unwrap when an adjacent cannon exits
    const sim5 = new GameSim();
    sim5.startLevel(5);
    const mys = sim5.gridCannons.find((c) => c.mysteryHidden)!;
    expect(mys).toBeDefined();
    // Airlift an adjacent neighbor to trigger adjacent unwrap cleanly
    const neighbor = sim5.gridCannons.find(
      (c) => c.id !== mys.id && Math.abs(c.row - mys.row) + Math.abs(c.col - mys.col) === 1,
    );
    if (neighbor) {
      expect(sim5.deployGridCannon(neighbor.id, true)).toBe(true);
      expect(mys.mysteryHidden).toBe(false);
    }

    // 4. L7 introduces ❄ Ice-Count Cannons (3 -> 2 -> 1 -> shatter!)
    const sim7 = new GameSim();
    sim7.startLevel(7);
    const iced = sim7.gridCannons.find((c) => c.iceCount > 0)!;
    expect(iced).toBeDefined();
    const initIce = iced.iceCount;
    expect(sim7.canDeployGridCannon(iced.id).reason).toBe('ice');
    const freeOne = sim7.gridCannons.find((c) => sim7.canDeployGridCannon(c.id).ok)!;
    expect(sim7.deployGridCannon(freeOne.id)).toBe(true);
    expect(iced.iceCount).toBe(initIce - 1);

    // 5. L9 introduces 🔗 Glowing Energy Linked Twin Pairs (both deploy together!)
    const sim9 = new GameSim();
    sim9.startLevel(9);
    const linked = sim9.gridCannons.find((c) => c.linkedId !== null);
    expect(linked).toBeDefined();

    // 6. L11 introduces 🚪 Underground Garage Spawners (spawns fresh cannon when cell in front vacates!)
    const sim11 = new GameSim();
    sim11.startLevel(11);
    expect(sim11.gridGarages.length).toBeGreaterThanOrEqual(1);
    const g = sim11.gridGarages[0];
    const initQ = g.queue.length;
    expect(initQ).toBeGreaterThanOrEqual(3);
    const inFront = sim11.gridCannons.find((c) => c.row === g.row - 1 && c.col === g.col);
    if (inFront) {
      expect(sim11.deployGridCannon(inFront.id, true)).toBe(true);
      expect(g.queue.length).toBe(initQ - 1);
      expect(sim11.gridCannons.some((c) => c.row === g.row - 1 && c.col === g.col)).toBe(true);
    }

    // 7. L13 introduces 🔑 Track Key Carrier + 🔒 Padlocked Grid Cannon!
    const sim13 = new GameSim();
    sim13.startLevel(13);
    const locked = sim13.gridCannons.find((c) => c.padlocked)!;
    expect(locked).toBeDefined();
    expect(sim13.canDeployGridCannon(locked.id).reason).toBe('padlock');
    sim13.slots[0] = { id: 801, slotIndex: 0, color: 'pink', level: 3, ammo: 45, maxAmmo: 45, fireCooldown: 0.01, recoil: 0, popIn: 0, aimAngle: 0 };
    let sawKeyUnlock = false;
    for (let i = 0; i < 200; i++) {
      sim13.tick(0.04);
      if (sim13.drainEvents().some((e) => e.type === 'key_unlock')) sawKeyUnlock = true;
    }
    expect(sawKeyUnlock).toBe(true);
    expect(locked.padlocked).toBe(false);
  });

  it('seals 5th slot with Cream Frost on L9 and shatters it immediately on 3-to-1 Merge', () => {
    const sim = new GameSim();
    sim.startLevel(9);
    expect(sim.frostSealedSlot).toBe(4);
    expect(sim.getUsableSlotCount()).toBe(4);

    sim.debugTriggerInstantMerge();
    const events = sim.drainEvents();
    expect(sim.frostSealedSlot).toBe(-1);
    expect(sim.getUsableSlotCount()).toBe(5);
    expect(events.some((e) => e.type === 'frost_shatter' && e.byMerge)).toBe(true);
  });

  it('supports all 5 native IAA boosters seamlessly (VIP Airlift, Bonus Slot, Rainbow Clear, Shuffle, Rescue)', () => {
    const sim = new GameSim();
    sim.startLevel(4);
    expect(sim.applyBooster('vip_airlift')).toBe(true);
    expect(sim.holdSlot).not.toBeNull();
    expect(sim.applyBooster('bonus_slot')).toBe(true); // shatters Frost on L4 -> maxSlots 5
    expect(sim.frostSealedSlot).toBe(-1);
    expect(sim.applyBooster('bonus_slot')).toBe(true); // expands 5 -> 6!
    expect(sim.maxSlots).toBe(6);
    expect(sim.applyBooster('rainbow_clear')).toBe(true);
    expect(sim.applyBooster('shuffle_queue')).toBe(true);
    sim.nodes[0].dist = sim.spline.totalLength + 10;
    sim.tick(0.03);
    expect(sim.phase).toBe('crisis');
    expect(sim.applyBooster('rescue_revive')).toBe(true);
    expect(sim.phase).toBe('playing');
  });

  it('applies gentle invisible pity blessing after 2 consecutive fails on hard levels', () => {
    const simNormal = new GameSim();
    simNormal.startLevel(14, { consecutiveFails: 0 });
    const simPity = new GameSim();
    simPity.startLevel(14, { consecutiveFails: 2 });
    expect(simPity.pityActive).toBe(true);
    expect(simPity.effectiveSpeed).toBeLessThan(simNormal.effectiveSpeed);
    expect(simPity.frostMeltGoal).toBeLessThan(simNormal.frostMeltGoal);
  });

  it('proves ALL 30 2D-Grid campaign levels are deterministically solvable without deadlock (Solver Gate)', () => {
    expect(LEVELS.length).toBe(TOTAL_CAMPAIGN_LEVELS);
    for (const lvl of LEVELS) {
      const sim = new GameSim();
      const wsLv = Math.min(10, Math.floor((lvl.id - 1) / 3) + 1);
      sim.startLevel(lvl.id, { buffs: computeWorkshopBuffs(wsLv, wsLv) });
      let steps = 0;
      let usedIaa = false;
      while (sim.phase === 'playing' && steps < 9000) {
        if (steps % 8 === 0) {
          const visible = sim.nodes.filter((n) => n.dist >= 35 && !sim.isNodeInTunnel(n));
          const visibleColors = new Set(visible.map((n) => n.color));
          const frontColors = visible.slice(0, 8).map((n) => n.color);

          // Urgent Bomb / Key Focus
          const urgentBomb = visible.find((n) => n.bombTimer !== undefined && n.bombTimer <= 6.5);
          const urgentKey = sim.gridCannons.some((c) => c.padlocked)
            ? visible.find((n) => n.modifiers.includes('key_carrier'))
            : undefined;
          const prio = urgentBomb ?? urgentKey;
          if (prio) sim.focusTargetId = prio.id;

          // VIP Hold management
          if (!sim.holdSlot && sim.getFreeSlotIndices().length === 0) {
            const idleIdx = sim.slots.findIndex((s) => s !== null && s.level === 1 && !visibleColors.has(s.color));
            if (idleIdx >= 0) sim.stashOrSwapSlot(idleIdx);
          } else if (
            sim.holdSlot &&
            (sim.holdSlot.level === 3 || frontColors.includes(sim.holdSlot.color)) &&
            sim.getFreeSlotIndices().length > 0
          ) {
            sim.deployFromHold();
          }

          const chosen = pickSmartGridCannon(sim);
          const freeSlots = sim.getFreeSlotIndices().length;
          const anyFiring = sim.slots.some((s) => s !== null && (s.level === 3 || visibleColors.has(s.color)));
          if (chosen && (freeSlots >= 2 || visibleColors.has(chosen.color) || !anyFiring || sim.dangerRatio > 0.65)) {
            sim.deployGridCannon(chosen.id);
          } else if (!usedIaa && (sim.dangerRatio > 0.65 || (!anyFiring && freeSlots === 0))) {
            usedIaa = true;
            sim.applyBooster('bonus_slot');
            sim.applyBooster('vip_airlift');
            sim.applyBooster('shuffle_queue');
            sim.applyBooster('rainbow_clear');
          }
        }
        sim.tick(0.04);
        if ((sim.phase as string) === 'crisis' && sim.revivesUsed < 1) {
          sim.applyBooster('rescue_revive');
        }
        steps++;
      }
      expect(sim.phase, `Level ${lvl.id} (${lvl.title}) must be cleanly solvable`).toBe('won');
    }
  });

  it('supports Tactical VIP Bay (stash/swap/return), Tap-to-Focus targeting, and 1:1 Lv.2 Rapid-Fire Crown', () => {
    const sim = new GameSim();
    sim.startLevel(1);
    const p0 = sim.gridCannons.find((c) => c.row === 0 && c.col === 0)!;
    const p1 = sim.gridCannons.find((c) => c.row === 0 && c.col === 1)!;
    const p2 = sim.gridCannons.find((c) => c.row === 0 && c.col === 2)!;

    expect(sim.deployGridCannon(p0.id)).toBe(true);
    expect(sim.slots[0]?.color).toBe('pink');
    expect(sim.stashOrSwapSlot(0)).toBe(true);
    expect(sim.slots[0]).toBeNull();
    expect(sim.holdSlot?.color).toBe('pink');

    expect(sim.deployFromHold()).toBe(true);
    expect(sim.holdSlot).toBeNull();
    expect(sim.slots[0]?.color).toBe('pink');

    expect(sim.deployGridCannon(p1.id)).toBe(true);
    expect(sim.deployGridCannon(p2.id)).toBe(true);
    const crown = sim.slots.find((s) => s && s.level === 2);
    expect(crown).toBeDefined();
    // Strict 1:1 conservation: 6 + 6 + 6 === 18 EXACTLY (zero phantom bonus ammo!)
    expect(crown!.ammo).toBe(18);
    expect(sim.getPerColorConservationAudit().isExact).toBe(true);

    const targetPink = sim.nodes.find((n) => n.color === 'pink' && n.dist >= 80)!;
    expect(targetPink).toBeDefined();
    const pos = sim.spline.sampleAt(targetPink.visualDist);
    expect(sim.pokeNodeAt(pos.x, pos.y, 90)).toBe(true);
    expect(sim.focusTargetId).toBe(targetPink.id);

    for (let i = 0; i < 15; i++) sim.tick(0.04);
    expect(sim.nodes.find((n) => n.id === targetPink.id)).toBeUndefined();
    expect(sim.getPerColorConservationAudit().isExact).toBe(true);
  });

  it('enforces STRICT 1:1 per-color Bubble/HP-to-Ammo parity across ALL 30 levels (0 exception!) and FULL-PLAYTHROUGH zero leftover cannons', () => {
    for (const lvl of LEVELS) {
      expect(lvl.gridPuzzle, `L${lvl.id} must define gridPuzzle`).toBeDefined();
      const sim = new GameSim();
      sim.startLevel(lvl.id);
      const hasBoss = lvl.wave.some((w) => w.isBoss);
      const hpByColor = new Map<string, number>();
      const cntByColor = new Map<string, number>();
      const ammoByColor = new Map<string, number>();
      let totalAmmo = 0;
      for (const w of lvl.wave) {
        const hp = w.hp ?? (w.isBoss ? 18 : 1);
        if (!w.isBoss) expect(hp, `L${lvl.id} normal cream bubble must be strictly 1 HP`).toBe(1);
        hpByColor.set(w.color, (hpByColor.get(w.color) ?? 0) + hp);
        cntByColor.set(w.color, (cntByColor.get(w.color) ?? 0) + 1);
      }
      for (const c of lvl.gridPuzzle!.cannons) {
        ammoByColor.set(c.color, (ammoByColor.get(c.color) ?? 0) + c.ammo);
        totalAmmo += c.ammo;
      }
      for (const g of lvl.gridPuzzle!.garages ?? []) {
        for (const q of g.queue) {
          ammoByColor.set(q.color, (ammoByColor.get(q.color) ?? 0) + q.ammo);
          totalAmmo += q.ammo;
        }
      }
      expect(totalAmmo, `L${lvl.id} total cannon ammo must equal HUD totalUnitsInLevel`).toBe(sim.totalUnitsInLevel);
      if (!hasBoss) {
        expect(totalAmmo, `L${lvl.id} non-boss total cannon ammo must equal exact bubble count`).toBe(sim.totalNodesInLevel);
      }
      for (const c of lvl.colors) {
        const hp = hpByColor.get(c) ?? 0;
        const ammo = ammoByColor.get(c) ?? 0;
        expect(hp, `L${lvl.id} color ${c} must appear in wave`).toBeGreaterThan(0);
        expect(ammo, `L${lvl.id} color ${c} total grid+garage ammo must equal exact wave HP (1:1 conservation)`).toBe(hp);
        if (!hasBoss) {
          expect(ammo, `L${lvl.id} non-boss color ${c} ammo must equal exact bubble count`).toBe(cntByColor.get(c) ?? 0);
        }
      }
      expect(sim.getPerColorConservationAudit().isExact, `L${lvl.id} initial conservation audit must be exact`).toBe(true);
    }

    // Dynamic full-playthrough per-tick invariant test on L1, L2, L3, L5(Boss), L7(Ice), L11(Garage):
    for (const testLv of [1, 2, 3, 5, 7, 11]) {
      const sim = new GameSim();
      sim.startLevel(testLv, { buffs: computeWorkshopBuffs(5, 5) });
      let steps = 0;
      while (sim.phase === 'playing' && steps < 9000) {
        if (steps % 8 === 0) {
          const visible = sim.nodes.filter((n) => n.dist >= 35 && !sim.isNodeInTunnel(n));
          const visibleColors = new Set(visible.map((n) => n.color));
          const frontColors = visible.slice(0, 8).map((n) => n.color);
          if (!sim.holdSlot && sim.getFreeSlotIndices().length === 0) {
            const idleIdx = sim.slots.findIndex((s) => s !== null && s.level === 1 && !visibleColors.has(s.color));
            if (idleIdx >= 0) sim.stashOrSwapSlot(idleIdx);
          } else if (sim.holdSlot && (sim.holdSlot.level === 3 || frontColors.includes(sim.holdSlot.color)) && sim.getFreeSlotIndices().length > 0) {
            sim.deployFromHold();
          }
          const chosen = pickSmartGridCannon(sim);
          const freeSlots = sim.getFreeSlotIndices().length;
          const anyFiring = sim.slots.some((s) => s !== null && (s.level === 3 || visibleColors.has(s.color)));
          if (chosen && (freeSlots >= 2 || visibleColors.has(chosen.color) || !anyFiring || sim.dangerRatio > 0.65)) {
            sim.deployGridCannon(chosen.id);
          }
        }
        sim.tick(0.04);
        const audit = sim.getPerColorConservationAudit();
        expect(audit.isExact, `L${testLv} step ${steps} drifted: ${JSON.stringify(audit.diff)}`).toBe(true);
        steps++;
      }
      expect(sim.phase, `L${testLv} must win cleanly without boosters`).toBe('won');
      expect(sim.gridCannons.length, `L${testLv} must have ZERO leftover cannons on board at win`).toBe(0);
      expect(sim.gridGarages.every((g) => g.queue.length === 0), `L${testLv} must have empty garages at win`).toBe(true);
      expect(sim.slots.every((s) => s === null), `L${testLv} must have ZERO leftover blasters in slots at win`).toBe(true);
      expect(sim.holdSlot, `L${testLv} must have empty VIP hold slot at win`).toBeNull();
      expect(sim.poppedUnits).toBe(sim.totalUnitsInLevel);
    }

    // Dynamic mid-shot Booster reconciliation test (rainbow_clear + shuffle_queue + vip_airlift while shots are in flight):
    const boosterSim = new GameSim();
    boosterSim.startLevel(1, { buffs: computeWorkshopBuffs(3, 3) });
    for (let step = 0; step < 300 && boosterSim.phase === 'playing'; step++) {
      if (step % 10 === 0) {
        const c = pickSmartGridCannon(boosterSim);
        if (c && boosterSim.getFreeSlotIndices().length > 0) boosterSim.deployGridCannon(c.id);
      }
      if (step === 65) boosterSim.applyBooster('shuffle_queue');
      if (step === 95) boosterSim.applyBooster('rainbow_clear');
      if (step === 120) boosterSim.applyBooster('vip_airlift');
      boosterSim.tick(0.04);
      const audit = boosterSim.getPerColorConservationAudit();
      expect(audit.isExact, `Booster test step ${step} drifted: ${JSON.stringify(audit.diff)}`).toBe(true);
    }
  });
});

describe('SaveStore v1/v2->v3 Migration, Meta Systems & Workshop Economy Bounds', () => {
  it('migrates legacy v1 save losslessly (including vip_airlift default) and enforces Workshop & offline jar bounds', () => {
    const map = new Map<string, string>();
    const adapter: PublishStorageAdapter = {
      get: (k) => map.get(k) ?? null,
      set: (k, v) => { map.set(k, v); },
      remove: (k) => { map.delete(k); },
    };
    map.set('naiyou_save_v1', JSON.stringify({
      version: 1,
      unlockedLevel: 3,
      currentLevel: 3,
      stars: 105,
      unlockedCharms: ['charm_macaron_cat'],
      playerShortCode: 'CBLEGACY',
    }));

    const store = new SaveStore(adapter);
    expect(store.data.schemaVersion).toBe(CURRENT_SCHEMA_VERSION);
    expect(store.data.stars).toBe(105);
    expect(store.data.unlockedCharms).toContain('charm_macaron_cat');
    expect(store.data.coins).toBe(180);
    expect(store.data.blasterChargeLv).toBe(1);
    expect(store.getBoosterCount('vip_airlift')).toBe(2);
    expect(store.getBoosterCount('shuffle_queue')).toBe(2);

    expect(getBlasterChargeUpgradeCost(1)).toBe(140);
    expect(store.upgradeBlasterCharge()).toBe(true);
    expect(store.data.blasterChargeLv).toBe(2);
    expect(store.data.coins).toBe(40);
    expect(store.getDailyMetricValue('workshop')).toBe(1);
    expect(store.getClaimableDailyQuestCount()).toBe(1);
    expect(store.claimDailyQuest('q_workshop_1')?.coins).toBe(100);
    expect(getBlasterChargeUpgradeCost(MAX_WORKSHOP_LV)).toBe(0);

    expect(store.canClaimCheckIn()).toBe(true);
    const ci = store.claimCheckIn(1);
    expect(ci?.day).toBe(1);
    expect(store.canClaimCheckIn()).toBe(false);

    expect(store.canFreeGacha()).toBe(true);
    expect(store.spinGacha(false)).not.toBeNull();
    expect(store.canFreeGacha()).toBe(false);

    const now = Date.now();
    const jar = computeOfflineJarCoins(now - 1000 * 60 * 600, now, 1);
    expect(jar.fillRatio).toBe(1);
    expect(jar.coins).toBe(80);
  });

  it('pulls the front chain BACKWARD away from the kitten when mid/rear monsters are popped (Zuma Gap-Rollback)', () => {
    const sim = new GameSim();
    sim.startLevel(1);
    for (let i = 0; i < 30; i++) sim.tick(0.05);
    sim.drainEvents();

    const leadBefore = sim.nodes[0].dist;
    sim.nodes.splice(4, 2);

    let sawRollbackEvent = false;
    for (let i = 0; i < 16; i++) {
      sim.tick(0.05);
      for (const ev of sim.drainEvents()) {
        if (ev.type === 'chain_rollback') sawRollbackEvent = true;
      }
    }
    expect(sim.nodes[0].dist).toBeLessThan(leadBefore - 30);
    expect(sawRollbackEvent).toBe(true);
  });

  it('keeps Daily Special Challenges 1:1 ammo-conserved on 2D Grid and independent from mainline progression', () => {
    for (const ch of DAILY_CHALLENGES) {
      const spec = ch.buildLevelSpec();
      expect(spec.id).toBeGreaterThanOrEqual(100);
      expect(spec.gridPuzzle).toBeDefined();
      const hpByColor = new Map<string, number>();
      for (const w of spec.wave) hpByColor.set(w.color, (hpByColor.get(w.color) ?? 0) + (w.hp ?? 1));
      const ammoByColor = new Map<string, number>();
      for (const c of spec.gridPuzzle!.cannons) ammoByColor.set(c.color, (ammoByColor.get(c.color) ?? 0) + c.ammo);
      for (const g of spec.gridPuzzle!.garages ?? []) {
        for (const q of g.queue) ammoByColor.set(q.color, (ammoByColor.get(q.color) ?? 0) + q.ammo);
      }
      for (const [c, hp] of hpByColor.entries()) {
        expect(ammoByColor.get(c), `Daily ${ch.id} color ${c} must match 1:1`).toBe(hp);
      }
    }

    const mem = new Map<string, string>();
    const memAdapter: PublishStorageAdapter = {
      get: (k) => mem.get(k) ?? null,
      set: (k, v) => { mem.set(k, v); },
      remove: (k) => { mem.delete(k); },
    };
    const store = new SaveStore(memAdapter);
    const prevUnlocked = store.data.unlockedLevel;
    const prevCurrent = store.data.currentLevel;
    const first = store.recordDailyChallengeWin('dc_speed_rush', 140, 'vip_airlift', 1, 30, 2);
    expect(first.firstClearToday).toBe(true);
    expect(first.coinsGranted).toBe(140);
    expect(first.boosterGranted).toBe(1);
    expect(store.data.unlockedLevel).toBe(prevUnlocked);
    expect(store.data.currentLevel).toBe(prevCurrent);
    const repeat = store.recordDailyChallengeWin('dc_speed_rush', 140, 'vip_airlift', 1, 30, 1);
    expect(repeat.firstClearToday).toBe(false);
    expect(repeat.boosterGranted).toBe(0);
  });

  it('enforces Ticking Bomb Explode, Boss Half-HP Enrage, and Slot-Jam Surge', () => {
    const simBomb = new GameSim();
    simBomb.startLevel(3);
    const bomb = simBomb.nodes.find((n) => n.modifiers.includes('bomb_timer'))!;
    expect(bomb).toBeDefined();
    bomb.dist = 300;
    bomb.bombTimer = 0.06;
    const beforeLead = simBomb.nodes[0].dist;
    simBomb.tick(0.05);
    simBomb.tick(0.05);
    const evs = simBomb.drainEvents();
    expect(evs.some((e) => e.type === 'bomb_explode')).toBe(true);
    expect(simBomb.nodes[0].dist).toBeGreaterThan(beforeLead + 140);

    const simBoss = new GameSim();
    simBoss.startLevel(5);
    const boss = simBoss.nodes.find((n) => n.isBoss)!;
    boss.dist = 420;
    boss.hp = Math.floor(boss.maxHp * 0.5) + 1;
    simBoss.focusTargetId = boss.id;
    simBoss.slots[0] = { id: 802, slotIndex: 0, color: boss.color, level: 2, ammo: 10, maxAmmo: 10, fireCooldown: 0.01, recoil: 0, popIn: 0, aimAngle: 0 };
    let sawEnrage = false;
    for (let i = 0; i < 40; i++) {
      simBoss.tick(0.04);
      if (simBoss.drainEvents().some((e) => e.type === 'boss_enrage')) sawEnrage = true;
    }
    expect(boss.bossEnraged).toBe(true);
    expect(sawEnrage).toBe(true);

    const simJam = new GameSim();
    simJam.startLevel(5);
    const offColors: Array<'mint' | 'blue' | 'gold' | 'purple'> = ['mint', 'blue', 'gold', 'purple'];
    for (let i = 0; i < 4; i++) {
      simJam.slots[i] = { id: 810 + i, slotIndex: i, color: offColors[i], level: 1, ammo: 6, maxAmmo: 6, fireCooldown: 0.1, recoil: 0, popIn: 0, aimAngle: 0 };
    }
    for (let i = 0; i < simJam.nodes.length; i++) {
      if (simJam.nodes[i].dist >= -280) simJam.nodes[i].color = 'pink';
    }
    for (let i = 0; i < 30; i++) simJam.tick(0.04);
    expect(simJam.slotJamActive).toBe(true);
  });
});
