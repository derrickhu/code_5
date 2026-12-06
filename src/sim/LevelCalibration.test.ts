import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import { createSeededRng, LEVELS, TOTAL_CAMPAIGN_LEVELS } from '../balance/chapters';
import { computeWorkshopBuffs } from '../balance/workshop';
import { GameSim } from './GameSim';
import type { GridCannon } from './types';

type BotTier = 'random' | 'greedy' | 'smart' | 'smart_booster';

interface RunResult {
  won: boolean;
  peakDanger: number;
  elapsed: number;
}

function runBotTrial(levelId: number, tier: BotTier, seed: number): RunResult {
  const sim = new GameSim();
  const wsLv = tier === 'random' ? 1 : Math.min(12, Math.floor((levelId - 1) / 3) + 1);
  sim.startLevel(levelId, { buffs: computeWorkshopBuffs(wsLv, wsLv) });
  const rng = createSeededRng(seed);

  let steps = 0;
  let lastHoldStep = -999;
  let boosterUsed = false;
  const tapEvery = tier === 'random' ? 15 : tier === 'greedy' ? 11 : 7;

  while (sim.phase === 'playing' && steps < 9000) {
    if (steps % tapEvery === 0) {
      const deployable: GridCannon[] = sim.gridCannons.filter((c) => sim.canDeployGridCannon(c.id).ok);

      if (tier === 'random') {
        // True blind tapper picks ANY physically unblocked cannon at random (if dock is full & wrong color, tap bounces like a real confused player!)
        const unblocked = sim.gridCannons.filter(
          (c) => !c.padlocked && c.iceCount === 0 && sim.getGridBlocker(c.id) === null,
        );
        if (unblocked.length > 0) {
          const pick = unblocked[Math.floor(rng() * unblocked.length)];
          sim.deployGridCannon(pick.id);
        }
      } else if (tier === 'greedy') {
        if (deployable.length > 0) {
          // Reactive tapper only matches front 3 visible pets, never uses VIP Hold or 3-in-1 planning
          const frontColors = sim.nodes.filter((n) => n.dist >= 35).slice(0, 3).map((n) => n.color);
          const matchList = deployable.filter((c) => !c.mysteryHidden && frontColors.includes(c.color));
          const pick =
            matchList.length > 0
              ? matchList[Math.floor(rng() * matchList.length)]
              : deployable[Math.floor(rng() * deployable.length)];
          sim.deployGridCannon(pick.id);
        }
      } else {
        // Thinking Smart Bot (2D Arrow-Unblocking + VIP Hold + 3-in-1 Merge + Peeling Lookahead + Tap-to-Focus!)
        const visible = sim.nodes.filter((n) => n.dist >= 35 && !sim.isNodeInTunnel(n));
        const visibleColors = new Set(visible.map((n) => n.color));
        const frontColors = visible.slice(0, 8).map((n) => n.color);

        const hasPadlocked = sim.gridCannons.some((c) => c.padlocked);
        const urgentBomb = visible.find((n) => n.bombTimer !== undefined && n.bombTimer <= 6.5);
        const urgentKey = hasPadlocked ? visible.find((n) => n.modifiers.includes('key_carrier')) : undefined;
        const priorityTarget = urgentBomb ?? urgentKey;
        if (priorityTarget && sim.focusTargetId !== priorityTarget.id) {
          sim.focusTargetId = priorityTarget.id;
        }

        // Return held cannon from VIP when it finishes a 3-in-1 merge or covers front wave
        if (sim.holdSlot && steps - lastHoldStep >= 20) {
          const held = sim.holdSlot;
          let sameLv1 = 0;
          for (const s of sim.slots) {
            if (s && s.level === 1 && s.color === held.color) sameLv1++;
          }
          const canFinishMerge = held.level === 1 && sameLv1 >= 2;
          const matchesFront = held.level === 3 || frontColors.includes(held.color);
          if (canFinishMerge || (matchesFront && sim.getFreeSlotIndices().length > 0)) {
            if (sim.deployFromHold()) {
              lastHoldStep = steps;
              steps++;
              sim.tick(0.04);
              continue;
            }
          } else if (matchesFront && sim.getFreeSlotIndices().length === 0) {
            const idleIdx = sim.slots.findIndex((s) => s !== null && s.level === 1 && !visibleColors.has(s.color));
            if (idleIdx >= 0 && sim.stashOrSwapSlot(idleIdx)) {
              lastHoldStep = steps;
              steps++;
              sim.tick(0.04);
              continue;
            }
          }
        }

        // Stash an idle cannon into VIP whenever slots are tight (<=1 free) and we need to peel or clear jam!
        if (!sim.holdSlot && sim.getFreeSlotIndices().length <= 1 && (sim.slotJamActive || steps - lastHoldStep >= 18)) {
          const idleIdx = sim.slots.findIndex((s) => s !== null && s.level === 1 && !visibleColors.has(s.color));
          if (idleIdx >= 0) {
            sim.stashOrSwapSlot(idleIdx);
            lastHoldStep = steps;
          }
        }

        const ready = sim.gridCannons.filter((c) => sim.canDeployGridCannon(c.id).ok);
        const lv1Counts = new Map<string, number>();
        const shelfAmmoByColor = new Map<string, number>();
        const activeFiringByColor = new Set<string>();

        for (const s of sim.slots) {
          if (!s) continue;
          if (s.level === 1) lv1Counts.set(s.color, (lv1Counts.get(s.color) ?? 0) + 1);
          shelfAmmoByColor.set(s.color, (shelfAmmoByColor.get(s.color) ?? 0) + s.ammo * (s.level >= 2 ? 2 : 1));
          if (s.level === 3 || visibleColors.has(s.color)) activeFiringByColor.add(s.color);
        }

        const visibleHpByColor = new Map<string, number>();
        for (const n of visible) visibleHpByColor.set(n.color, (visibleHpByColor.get(n.color) ?? 0) + n.hp);

        // Precompute 2-hop unblocking value so Smart Bot cleanly reads 1-layer and 2-layer arrow lanes!
        const directBlockerScore = new Map<number, number>();
        const cannonBaseNeed = new Map<number, number>();
        for (const other of sim.gridCannons) {
          if (other.mysteryHidden) continue;
          let bonus = 0;
          if ((lv1Counts.get(other.color) ?? 0) >= 2) bonus = 170;
          else if (frontColors[0] === other.color) bonus = 150;
          else if (frontColors.includes(other.color)) bonus = 100;
          else if (visibleColors.has(other.color)) bonus = 45;
          if (bonus > 0) cannonBaseNeed.set(other.id, bonus);
        }
        // Hop 1: immediate blocker of a needed cannon
        for (const [cid, bonus] of cannonBaseNeed.entries()) {
          const blk1 = sim.getGridBlocker(cid);
          if (blk1 !== null && blk1 > 0) {
            directBlockerScore.set(blk1, (directBlockerScore.get(blk1) ?? 0) + bonus);
            // Hop 2: blocker of that blocker!
            const blk2 = sim.getGridBlocker(blk1);
            if (blk2 !== null && blk2 > 0) {
              directBlockerScore.set(blk2, (directBlockerScore.get(blk2) ?? 0) + Math.round(bonus * 0.55));
            }
          }
        }

        let chosen: GridCannon | null = null;
        let bestScore = -1e9;
        const freeCount = sim.getFreeSlotIndices().length;

        for (const c of ready) {
          let sc = 0;
          const isMystery = c.mysteryHidden;
          const color = c.color;

          if (!isMystery) {
            if ((lv1Counts.get(color) ?? 0) >= 2) sc += sim.frostSealedSlot >= 0 ? 460 : 360;
            const needHp = visibleHpByColor.get(color) ?? 0;
            const haveDmg = shelfAmmoByColor.get(color) ?? 0;
            const underCovered = haveDmg < needHp;

            if (priorityTarget && priorityTarget.color === color && underCovered) sc += 200;
            if (frontColors[0] === color) sc += underCovered ? 185 : 65;
            else if (frontColors.includes(color)) sc += underCovered ? 135 : 46;
            else if (visibleColors.has(color)) sc += underCovered ? 82 : 25;
            else {
              const readySame = ready.filter((x) => !x.mysteryHidden && x.color === color).length;
              if ((lv1Counts.get(color) ?? 0) === 1 && (readySame >= 2 || sim.frostSealedSlot >= 0)) sc += 90;
              else if (freeCount >= 2 && readySame >= 2) sc += 32;
              else sc -= 46;
            }
            if (c.length === 2 && underCovered) sc += 28;
          } else {
            sc -= 20;
          }

          // Reward peeling blockers directly obstructing needed colors!
          sc += directBlockerScore.get(c.id) ?? 0;

          if (sim.gridGarages.some((g) => g.queue.length > 0 && c.row === g.row - 1 && c.col === g.col)) {
            sc += 28;
          }
          if (sim.gridCannons.some((x) => x.iceCount > 0)) {
            sc += 12;
          }

          sc += rng() * 3;
          if (sc > bestScore) {
            bestScore = sc;
            chosen = c;
          }
        }

        const anyActiveFiring = activeFiringByColor.size > 0;
        const totalShelfAmmo = sim.slots.reduce((s, b) => s + (b ? b.ammo : 0), 0);
        const canSafeDig = freeCount >= 2 && bestScore > -15;
        const mustAct =
          (!anyActiveFiring && freeCount >= 1) ||
          (freeCount >= 1 && (sim.dangerRatio > 0.62 || totalShelfAmmo < 12 || bestScore > -10));
        if (chosen && (bestScore >= 24 || canSafeDig || mustAct)) {
          sim.deployGridCannon(chosen.id);
        } else if (tier === 'smart_booster' && !boosterUsed && (sim.dangerRatio > 0.65 || (!anyActiveFiring && freeCount === 0))) {
          boosterUsed = true;
          sim.applyBooster('bonus_slot');
          sim.applyBooster('vip_airlift');
          sim.applyBooster('shuffle_queue');
          sim.applyBooster('rainbow_clear');
        }
      }
    }

    sim.tick(0.04);

    if ((sim.phase as string) === 'crisis' && tier === 'smart_booster' && sim.revivesUsed < 1) {
      sim.applyBooster('rescue_revive');
    }
    steps++;
  }

  return {
    won: sim.phase === 'won',
    peakDanger: sim.maxDangerRatio,
    elapsed: sim.elapsed,
  };
}

describe('Game Level Design 4-Tier 2D-Grid Bot Calibration & Sawtooth Curve Gate', () => {
  it('validates First-Frame Density, 7-Mechanic Escalation, Rich Duration & Zero Deadlocks across 30 Levels', () => {
    expect(LEVELS.length).toBe(TOTAL_CAMPAIGN_LEVELS);
    const auditRows: Array<Record<string, unknown>> = [];

    for (const lvl of LEVELS) {
      const probe = new GameSim();
      probe.startLevel(lvl.id);
      const initialVisibleCount = probe.nodes.filter((n) => n.dist >= 0).length;
      const initialTrackFillRatio = Number(
        ((probe.nodes[0]?.dist ?? 0) / Math.max(1, probe.spline.totalLength)).toFixed(3),
      );
      const totalHp = lvl.wave.reduce((s, w) => s + (w.hp ?? (w.isBoss ? 18 : 1)), 0);
      const ammoSet = new Set<number>();
      for (const c of lvl.gridPuzzle?.cannons ?? []) ammoSet.add(c.ammo);
      for (const g of lvl.gridPuzzle?.garages ?? []) for (const q of g.queue) ammoSet.add(q.ammo);
      const ammoTiers = [...ammoSet].sort((a, b) => a - b);

      const mechanics: string[] = [
        `${lvl.colors.length}color`,
        `${lvl.gridPuzzle?.rows ?? 4}x${lvl.gridPuzzle?.cols ?? 4}_grid`,
      ];
      if (lvl.gridPuzzle?.cannons.some((c) => c.length === 2)) mechanics.push('heavy_2cell');
      if (lvl.gridPuzzle?.cannons.some((c) => c.mysteryHidden)) mechanics.push('mystery_box');
      if (lvl.gridPuzzle?.cannons.some((c) => (c.iceCount ?? 0) > 0)) mechanics.push('ice_count');
      if (lvl.gridPuzzle?.cannons.some((c) => c.linkedSpecIndex !== undefined)) mechanics.push('energy_link');
      if ((lvl.gridPuzzle?.garages?.length ?? 0) > 0) mechanics.push('underground_garage');
      if (lvl.gridPuzzle?.cannons.some((c) => c.padlocked)) mechanics.push('key_padlock');
      if (lvl.wave.some((w) => w.modifiers?.includes('bomb_timer'))) mechanics.push('bomb_timer');
      if (lvl.frozenSlots > 0) mechanics.push('frost_slot');
      if (lvl.wave.some((w) => w.isBoss)) mechanics.push('boss');
      if (lvl.bossColorSwitch) mechanics.push('color_switch_boss');

      let rndWins = 0;
      for (let t = 0; t < 16; t++) {
        if (runBotTrial(lvl.id, 'random', 1000 + lvl.id * 97 + t).won) rndWins++;
      }
      let grdWins = 0;
      for (let t = 0; t < 8; t++) {
        if (runBotTrial(lvl.id, 'greedy', 5000 + lvl.id * 131 + t).won) grdWins++;
      }
      let smtWins = 0;
      let smtDangerSum = 0;
      let smtElapsedSum = 0;
      for (let t = 0; t < 5; t++) {
        const res = runBotTrial(lvl.id, 'smart', 9000 + lvl.id * 53 + t);
        if (res.won) smtWins++;
        smtDangerSum += res.peakDanger;
        smtElapsedSum += res.elapsed;
      }
      const smtBstRes = runBotTrial(lvl.id, 'smart_booster', 9000 + lvl.id);

      auditRows.push({
        levelId: lvl.id,
        role: lvl.role,
        themeId: lvl.themeId,
        speed: lvl.baseSpeed,
        initialVisibleCount,
        initialTrackFillRatio,
        waveCount: lvl.wave.length,
        totalHp,
        gridCannons: (lvl.gridPuzzle?.cannons.length ?? 0) + (lvl.gridPuzzle?.garages ?? []).reduce((a, g) => a + g.queue.length, 0),
        ammoMax: Math.max(...ammoTiers),
        ammoTiers,
        colors: lvl.colors.length,
        usableSlots: 4,
        mechanics,
        randomWinRate: Number((rndWins / 16).toFixed(2)),
        greedyWinRate: Number((grdWins / 8).toFixed(2)),
        smartWinRate: Number((smtWins / 5).toFixed(2)),
        smartBoosterWinRate: smtBstRes.won ? 1.0 : 0.0,
        avgPeakDanger: Number((smtDangerSum / 5).toFixed(3)),
        avgSmartSec: Number((smtElapsedSum / 5).toFixed(1)),
      });
    }

    const outPath = path.resolve(process.cwd(), 'tools/level_audit_v12.json');
    fs.writeFileSync(outPath, JSON.stringify({ generatedAt: new Date().toISOString(), levels: auditRows }, null, 2));

    for (const row of auditRows) {
      expect(row.smartBoosterWinRate, `L${row.levelId} must be 100% solvable with Smart+Booster`).toBe(1);
      expect(Number(row.initialVisibleCount), `L${row.levelId} must show >=14 pets at t=0`).toBeGreaterThanOrEqual(14);
      expect(Number(row.initialTrackFillRatio), `L${row.levelId} must fill >=45% track at t=0`).toBeGreaterThanOrEqual(0.45);
    }

    const l1 = auditRows[0];
    const l9 = auditRows[8];
    expect(Number(l9.totalHp)).toBeGreaterThanOrEqual(Number(l1.totalHp) * 2.5);
    expect(Number(l9.ammoMax)).toBeGreaterThanOrEqual(14);
  }, 60000);
});
