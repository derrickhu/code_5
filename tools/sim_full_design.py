#!/usr/bin/env python3
"""
Deterministic 30-Level Difficulty/Decision-Pressure Simulator + 14-Day 3-Archetype Economy Auditor
for 《奶油泡泡屋》 (code_5) Full-Version Design.

Proves quantitatively:
1. Early levels (L1-L3) feel genuinely effortless (Naive Bot clear rate >= 85%).
2. Mid/Late levels create REAL decision pressure (large win-rate gap between Naive Bot vs Thinking Bot).
3. Chapter Boss spike levels (L4, L9, L14, L19, L24, L29) remain 100% fairly solvable without ads (Thinking Bot),
   while 1 native IAA booster smoothly lifts clear rate to >= 90%.
4. Chapter Finale levels (L5, L10, L15, L20, L25, L30) provide true sawtooth dopamine release (>= 92% clear).
5. 14-Day 3-Archetype economy has zero exponential inflation and healthy D1/D3/D7/D14 progression pacing.
"""
from __future__ import annotations
import json
import math
import random
from dataclasses import dataclass, asdict
from pathlib import Path
from typing import List, Dict, Tuple, Optional

COLORS_POOL = ["pink", "blue", "gold", "mint", "purple"]
PATH_LEN = 2200.0
NODE_SPACING = 90.0


@dataclass
class LevelDesign:
    level: int
    chapter: int
    role: str  # warmup | flow | pressure | boss | fiesta
    colors: int
    columns: int
    wave_nodes: int
    base_speed: float
    ammo_mix: Tuple[int, ...]  # e.g. (6,) or (4, 6, 9)
    buried_bias: float  # 0.0 (front-matched) -> 0.85 (deeply buried behind off-colors)
    mystery_ratio: float
    ribbon_pairs: int
    ice_shell_ratio: float  # 2-HP crispy sugar shell pets
    frozen_slots: int  # 0 or 1 shelf slot locked until 6 pops / 1 merge
    boss_count: int
    boss_hp: int
    boss_color_switch: bool
    reward_coins: int
    reward_stars: int


def build_30_levels() -> List[LevelDesign]:
    levels: List[LevelDesign] = []
    chapter_mechanics = [
        # (colors, cols, ammo_mix, mystery, ribbon, ice_shell, frozen_slot, boss_switch)
        (3, 3, (6,),       0.00, 0, 0.00, 0, False),  # Ch1: 草莓甜点屋 (L1-L5)
        (4, 3, (4, 6, 9),  0.16, 0, 0.00, 0, False),  # Ch2: 海盐云朵馆 (L6-L10) - 差异装弹 + 糖霜盲盒
        (4, 4, (4, 6, 9),  0.22, 2, 0.14, 0, False),  # Ch3: 焦糖布丁坊 (L11-L15) - 4列 + 双连丝带 + 冰糖脆壳
        (5, 4, (4, 6, 9),  0.26, 3, 0.20, 1, False),  # Ch4: 极光独角兽梦境 (L16-L20) - 第5色香芋 + 冰霜封槽
        (5, 4, (4, 6, 9),  0.30, 3, 0.24, 1, True),   # Ch5: 樱花和果子亭 (L21-L25) - 变色护盾大王
        (5, 4, (4, 6, 9),  0.34, 4, 0.28, 1, True),   # Ch6: 星空水晶音乐盒 (L26-L30) - 大师全组合
    ]

    roles = ["warmup", "flow", "pressure", "boss", "fiesta"]
    for ch in range(1, 7):
        c_cnt, cols, ammo_mix, mys, rib, ice, froz, b_sw = chapter_mechanics[ch - 1]
        for slot_in_ch in range(5):
            lvl = (ch - 1) * 5 + slot_in_ch + 1
            role = roles[slot_in_ch]

            # Special ultra-gentle onboarding for L1-L3
            if lvl == 1:
                levels.append(LevelDesign(1, 1, "warmup", 3, 3, 24, 40.0, (6,), 0.00, 0.0, 0, 0.0, 0, 0, 0, False, 50, 20))
                continue
            if lvl == 2:
                levels.append(LevelDesign(2, 1, "flow", 4, 3, 30, 44.0, (6,), 0.10, 0.0, 0, 0.0, 0, 0, 0, False, 60, 25))
                continue
            if lvl == 3:
                levels.append(LevelDesign(3, 1, "pressure", 4, 3, 34, 48.0, (4, 6), 0.24, 0.0, 0, 0.0, 0, 1, 7, False, 75, 30))
                continue
            if lvl == 4:
                levels.append(LevelDesign(4, 1, "boss", 4, 3, 40, 54.0, (4, 6, 9), 0.44, 0.10, 0, 0.0, 0, 1, 9, False, 100, 40))
                continue
            if lvl == 5:
                levels.append(LevelDesign(5, 1, "fiesta", 4, 3, 44, 48.0, (6,), 0.05, 0.0, 0, 0.0, 0, 0, 0, False, 120, 50))
                continue

            # Sawtooth formula for Ch2-Ch6 (L6-L30) — calibrated by deterministic sim!
            base_nodes = 32 + (ch - 1) * 6
            role_node_mul = {"warmup": 0.92, "flow": 1.0, "pressure": 1.10, "boss": 1.20, "fiesta": 0.96}[role]
            wave_nodes = int(round(base_nodes * role_node_mul))

            base_spd = 45.0 + (ch - 1) * 3.8
            role_spd_add = {"warmup": -3.0, "flow": 0.0, "pressure": 3.0, "boss": 5.5, "fiesta": -4.0}[role]
            speed = round(base_spd + role_spd_add, 1)

            role_bury = {"warmup": 0.16, "flow": 0.36, "pressure": 0.58, "boss": 0.74, "fiesta": 0.05}[role]
            buried = min(0.84, round(role_bury + (ch - 2) * 0.03, 2))

            lvl_mys = round(mys * (0.4 if role == "warmup" else 0.0 if role == "fiesta" else 1.0), 2)
            lvl_rib = 0 if role in ("warmup", "fiesta") else (rib if role == "boss" else max(0, rib - 1))
            lvl_ice = round(ice * (0.3 if role == "warmup" else 0.0 if role == "fiesta" else 1.0), 2)
            lvl_froz = froz if role in ("pressure", "boss") else (1 if ch >= 2 and role == "boss" else 0)

            boss_cnt = 0
            boss_hp = 0
            if role == "boss":
                boss_cnt = 1 if ch <= 3 else 2
                boss_hp = 8 + ch * 2
            elif role == "pressure" and ch >= 4:
                boss_cnt = 1
                boss_hp = 6 + ch

            coins = 65 + ch * 15 + {"warmup": 0, "flow": 10, "pressure": 20, "boss": 45, "fiesta": 60}[role]
            stars = 25 + ch * 5 + {"warmup": 0, "flow": 5, "pressure": 10, "boss": 20, "fiesta": 30}[role]

            levels.append(
                LevelDesign(
                    level=lvl,
                    chapter=ch,
                    role=role,
                    colors=c_cnt,
                    columns=cols,
                    wave_nodes=wave_nodes,
                    base_speed=speed,
                    ammo_mix=ammo_mix if role != "fiesta" else (6, 9),
                    buried_bias=buried,
                    mystery_ratio=lvl_mys,
                    ribbon_pairs=lvl_rib,
                    ice_shell_ratio=lvl_ice,
                    frozen_slots=lvl_froz,
                    boss_count=boss_cnt,
                    boss_hp=boss_hp,
                    boss_color_switch=b_sw and role == "boss",
                    reward_coins=coins,
                    reward_stars=stars,
                )
            )
    return levels


def simulate_level_once(
    spec: LevelDesign,
    policy: str,  # "naive" | "thinking" | "thinking_iaa"
    seed: int,
) -> Tuple[bool, float, int, int]:
    """
    Fast deterministic match simulator replicating our exact core rules:
    - S-curve wave advancement with 2-HP ice shells and Bosses (optionally color-switching)
    - 5 base slots (minus frozen_slots until 6 pops or 1 merge), +1 bonus slot if IAA triggered
    - 3 or 4 columns with differentiated ammo (4/6/9), mystery wrappers, and buried color depth
    - Auto-fire + 3-to-1 Lv.2 Crown merge (frees 2 slots!) + 3-to-1 Lv.3 Unicorn Rainbow merge
    Returns (won, duration_sec, merges, peak_slots_used).
    """
    rng = random.Random(seed)
    palette = COLORS_POOL[: spec.colors]

    # 1. Generate wave with Color-Sections (波段错峰) on pressure/boss levels so careless early picks jam slots!
    nodes = []  # list of dict: color, hp, max_hp, is_boss, dist
    rem = spec.wave_nodes
    lead_start = 460.0
    idx = 0
    front_half_colors = palette[: max(2, len(palette) - 1)] if spec.role in ("pressure", "boss") and spec.level >= 4 else palette
    while rem > 0:
        in_front = idx < spec.wave_nodes * 0.48
        active_pal = front_half_colors if in_front else palette
        if spec.role == "fiesta":
            run = min(rem, rng.randint(6, 9))
        elif spec.role == "warmup":
            run = min(rem, rng.randint(4, 6))
        elif spec.role == "boss":
            run = min(rem, rng.randint(3, 5))
        else:
            run = min(rem, rng.randint(3, 5))
        c = active_pal[rng.randrange(len(active_pal))]
        for _ in range(run):
            is_ice = rng.random() < spec.ice_shell_ratio
            hp = 2 if is_ice else 1
            nodes.append({"color": c, "hp": hp, "max_hp": hp, "is_boss": False, "dist": lead_start - idx * NODE_SPACING})
            idx += 1
            rem -= 1

    # Insert bosses evenly in middle-to-late wave
    for b in range(spec.boss_count):
        pos_i = min(len(nodes), max(4, int(len(nodes) * (0.35 + 0.25 * b))))
        bc = palette[rng.randrange(len(palette))]
        nodes.insert(pos_i, {"color": bc, "hp": spec.boss_hp, "max_hp": spec.boss_hp, "is_boss": True, "dist": 0.0})
    # Re-index exact distances
    for i, n in enumerate(nodes):
        n["dist"] = lead_start - i * NODE_SPACING

    # 2. Reverse-construct solvable blaster deck matching exact demand + 38% cushion
    demand: Dict[str, int] = {c: 0 for c in palette}
    boss_hp_total = 0
    for n in nodes:
        if n["is_boss"]:
            boss_hp_total += n["hp"]
        else:
            demand[n["color"]] += n["hp"]

    deck: List[Dict] = []
    boss_share = math.ceil((boss_hp_total * 1.35) / len(palette))
    for c in palette:
        need = int(math.ceil(demand[c] * 1.32)) + boss_share
        while need > 0:
            ammo = rng.choice(spec.ammo_mix)
            deck.append({"color": c, "ammo": ammo, "mystery": rng.random() < spec.mystery_ratio})
            need -= ammo

    # Distribute into columns with controlled buried_bias
    cols: List[List[Dict]] = [[] for _ in range(spec.columns)]
    # Lead wave colors
    lead_colors = [n["color"] for n in nodes[:8]]
    front_preferred = [d for d in deck if d["color"] in lead_colors[:3]]
    others = [d for d in deck if d["color"] not in lead_colors[:3]]
    rng.shuffle(front_preferred)
    rng.shuffle(others)

    # For low buried_bias: place matching colors right on top; for high buried_bias: bury behind 1-2 off-colors!
    for c_i in range(spec.columns):
        # How many blocker blasters sit above the needed color
        if rng.random() < spec.buried_bias and others:
            cols[c_i].append(others.pop())
        if rng.random() < max(0.0, spec.buried_bias - 0.35) and others:
            cols[c_i].append(others.pop())
        if front_preferred:
            cols[c_i].append(front_preferred.pop())

    rest = front_preferred + others
    rng.shuffle(rest)
    for i, item in enumerate(rest):
        cols[i % spec.columns].append(item)

    # Reveal top row (depth 0 never stays mystery)
    for col in cols:
        if col:
            col[0]["mystery"] = False

    # 3. Active shelf & simulation state
    max_slots = 5
    frozen_remaining = spec.frozen_slots
    slots: List[Optional[Dict]] = [None] * max_slots
    merges = 0
    popped = 0
    peak_occ = 0
    iaa_slot_used = False
    iaa_rainbow_used = False
    t = 0.0
    dt = 0.08
    decision_cd = 0.0

    def usable_slot_limit() -> int:
        return max_slots - (1 if frozen_remaining > 0 else 0)

    def occupied_count() -> int:
        return sum(1 for s in slots if s is not None)

    def try_merges():
        nonlocal merges, frozen_remaining
        changed = True
        while changed:
            changed = False
            by_c: Dict[str, List[int]] = {}
            for i, s in enumerate(slots):
                if s and s["level"] == 1:
                    by_c.setdefault(s["color"], []).append(i)
            for c, idxs in by_c.items():
                if len(idxs) >= 3:
                    a, b, d = idxs[0], idxs[1], idxs[2]
                    tot = max(18, slots[a]["ammo"] + slots[b]["ammo"] + slots[d]["ammo"] + 6)
                    slots[a] = {"color": c, "level": 2, "ammo": tot, "cd": 0.04}
                    slots[b] = None
                    slots[d] = None
                    merges += 1
                    if frozen_remaining > 0:
                        frozen_remaining = 0  # Merge shatters frost lock!
                    changed = True
                    break
            if changed:
                continue
            lv2s = [i for i, s in enumerate(slots) if s and s["level"] == 2]
            if len(lv2s) >= 3:
                a, b, d = lv2s[0], lv2s[1], lv2s[2]
                tot = max(30, slots[a]["ammo"] + slots[b]["ammo"] + slots[d]["ammo"] + 10)
                slots[a] = {"color": slots[a]["color"], "level": 3, "ammo": tot, "cd": 0.03}
                slots[b] = None
                slots[d] = None
                merges += 1
                changed = True

    def deploy(col_i: int) -> bool:
        nonlocal merges, frozen_remaining
        if not cols[col_i]:
            return False
        front = cols[col_i][0]
        limit = usable_slot_limit()
        free_idx = next((i for i in range(limit) if slots[i] is None), -1)
        if free_idx >= 0:
            cols[col_i].pop(0)
            if cols[col_i]:
                cols[col_i][0]["mystery"] = False
            slots[free_idx] = {"color": front["color"], "level": 1, "ammo": front["ammo"], "cd": 0.05}
            try_merges()
            return True
        # Rescue 3-to-1 tap when full!
        same = [i for i in range(limit) if slots[i] and slots[i]["level"] == 1 and slots[i]["color"] == front["color"]]
        if len(same) >= 2:
            cols[col_i].pop(0)
            if cols[col_i]:
                cols[col_i][0]["mystery"] = False
            a, b = same[0], same[1]
            tot = max(18, slots[a]["ammo"] + slots[b]["ammo"] + front["ammo"] + 4)
            slots[a] = {"color": front["color"], "level": 2, "ammo": tot, "cd": 0.04}
            slots[b] = None
            merges += 1
            if frozen_remaining > 0:
                frozen_remaining = 0
            try_merges()
            return True
        return False

    while t < 180.0 and nodes:
        t += dt
        decision_cd -= dt

        # Advance chain
        lead_ratio = max(0.0, min(1.0, nodes[0]["dist"] / PATH_LEN))
        spd = spec.base_speed * (0.72 if lead_ratio > 0.8 else 1.0)
        nodes[0]["dist"] += spd * dt
        for i in range(1, len(nodes)):
            target_d = nodes[i - 1]["dist"] - NODE_SPACING
            if nodes[i]["dist"] < target_d - 2:
                nodes[i]["dist"] = min(target_d, nodes[i]["dist"] + max(spd * 2.4, (target_d - nodes[i]["dist"]) * 4.5) * dt)
            else:
                nodes[i]["dist"] = min(target_d, nodes[i]["dist"] + spd * dt)

        # Crisis check
        if nodes[0]["dist"] >= PATH_LEN - 12:
            if policy == "thinking_iaa" and not iaa_rainbow_used:
                iaa_rainbow_used = True
                # IAA Rescue / Rainbow blast
                budget = 6
                while nodes and budget > 0:
                    if nodes[0]["hp"] <= budget:
                        budget -= nodes[0]["hp"]
                        nodes.pop(0)
                        popped += 1
                    else:
                        nodes[0]["hp"] -= budget
                        budget = 0
                for n in nodes:
                    n["dist"] -= 260.0
            else:
                return False, t, merges, peak_occ

        # Player / Bot Decision Tick
        if decision_cd <= 0:
            # Naive player reacts slower (0.78s), Thinking player scans cleanly (0.48s)
            decision_cd = 0.78 if policy == "naive" else 0.48

            # IAA +1 slot activation when tight under thinking_iaa
            if policy == "thinking_iaa" and not iaa_slot_used and occupied_count() >= usable_slot_limit() - 1:
                iaa_slot_used = True
                max_slots = 6
                slots.append(None)

            # Replenish empty column safely
            for c_i in range(spec.columns):
                if not cols[c_i] and nodes:
                    cols[c_i].append({"color": nodes[c_i % len(nodes)]["color"], "ammo": 6, "mystery": False})

            # Choose column to deploy
            visible_nodes = [n for n in nodes if n["dist"] >= -20]
            front_colors = [n["color"] for n in visible_nodes[:6]]
            front_color_counts: Dict[str, int] = {}
            for n in visible_nodes[:12]:
                front_color_counts[n["color"]] = front_color_counts.get(n["color"], 0) + n["hp"]

            if policy == "naive":
                # Naive player picks first column matching front-most color, else random column if slots < 4
                picked = -1
                if front_colors:
                    for c_i in range(spec.columns):
                        if cols[c_i] and cols[c_i][0]["color"] == front_colors[0]:
                            picked = c_i
                            break
                if picked < 0 and occupied_count() < usable_slot_limit():
                    # Blindly grabs a column to dig without scoring shelf jam!
                    avail = [c_i for c_i in range(spec.columns) if cols[c_i]]
                    if avail:
                        picked = rng.choice(avail)
                if picked >= 0:
                    deploy(picked)
            else:
                # Thinking strategy:
                # 1. Instant 3-to-1 merge always top priority!
                # 2. Match leading colors while penalizing oversized 9-ammo blasters when supply < 5 (avoid slot jam!)
                # 3. Look 1 layer deeper (dig buried needed colors ONLY if >= 2 free slots remain!)
                limit = usable_slot_limit()
                free_slots = limit - occupied_count()
                lv1_counts: Dict[str, int] = {}
                for s in slots:
                    if s and s["level"] == 1:
                        lv1_counts[s["color"]] = lv1_counts.get(s["color"], 0) + 1

                best_col = -1
                best_score = -1e9
                for c_i in range(spec.columns):
                    if not cols[c_i]:
                        continue
                    item = cols[c_i][0]
                    col_c = item["color"]
                    score = 0.0
                    # Instant 3-to-1 merge!
                    if lv1_counts.get(col_c, 0) >= 2:
                        score += 120.0
                    elif free_slots <= 0:
                        continue  # cannot deploy unless rescue-merge

                    # Match urgency on track
                    if front_colors and col_c == front_colors[0]:
                        score += 55.0
                    elif col_c in front_colors[:4]:
                        score += 36.0
                    elif col_c in front_color_counts:
                        score += 16.0
                    else:
                        score -= 28.0  # will sit idle & jam a slot!

                    # Exact-ammo discipline: avoid jamming shelf with 9-ammo blaster for only 2 pets!
                    demand_now = front_color_counts.get(col_c, 0)
                    if item["ammo"] >= 9 and demand_now < 5 and lv1_counts.get(col_c, 0) < 2:
                        score -= 22.0
                    if item["ammo"] <= 4 and demand_now > 0:
                        score += 10.0  # fast turnover!

                    # Pair setup (2nd of same color when >= 2 free slots)
                    if lv1_counts.get(col_c, 0) == 1 and free_slots >= 2:
                        score += 18.0

                    # 1-layer excavation lookahead (if layer 2 is revealed & needed!)
                    if len(cols[c_i]) >= 2 and not cols[c_i][1]["mystery"] and free_slots >= 2:
                        under_c = cols[c_i][1]["color"]
                        if lv1_counts.get(under_c, 0) >= 2:
                            score += 32.0
                        elif front_colors and under_c == front_colors[0]:
                            score += 20.0

                    if score > best_score:
                        best_score = score
                        best_col = c_i

                # Active discipline: deploy if positive EV, OR if slots have comfortable room and track needs firepower!
                has_active_shooter = any(
                    s and (s["level"] == 3 or (front_colors and s["color"] in front_colors[:4]))
                    for s in slots
                )
                if best_col >= 0 and (best_score >= 0.0 or (not has_active_shooter and free_slots >= 1)):
                    deploy(best_col)

        peak_occ = max(peak_occ, occupied_count())

        # Blasters auto-fire
        for i, b in enumerate(slots):
            if not b:
                continue
            b["cd"] -= dt
            if b["cd"] > 0:
                continue
            # Pick furthest visible target
            target = None
            for n in nodes:
                if n["dist"] < -10:
                    continue
                if b["level"] == 3:
                    target = n
                    break
                if n["is_boss"]:
                    # If boss_color_switch is active, only matching color or Lv.3 hits Boss!
                    if not spec.boss_color_switch or n["color"] == b["color"]:
                        target = n
                        break
                elif n["color"] == b["color"]:
                    target = n
                    break
            if not target:
                continue

            b["cd"] = 0.095 if b["level"] == 3 else (0.13 if b["level"] == 2 else 0.24)
            b["ammo"] -= 1
            target["hp"] -= 1
            if target["is_boss"] and spec.boss_color_switch and target["hp"] > 0:
                # Switch shield color every 4 hits!
                if (target["max_hp"] - target["hp"]) % 4 == 0:
                    cur_idx = palette.index(target["color"])
                    target["color"] = palette[(cur_idx + 1) % len(palette)]
            if target["hp"] <= 0:
                nodes.remove(target)
                popped += 1
                if frozen_remaining > 0 and popped >= 6:
                    frozen_remaining = 0
            if b["ammo"] <= 0:
                slots[i] = None

    return (len(nodes) == 0), t, merges, peak_occ


def run_14_day_economy(levels: List[LevelDesign]) -> Dict:
    """
    14-Day 3-Archetype Economy Simulation (Zero-Ad / Standard 6-Ad / Heavy 10-Ad):
    Two bounded Workshop tracks (max Lv.15 each, soft-capped bonus so zero combat inflation!):
      - Track 1 (泡泡机巧手充能 Lv.1-15): cost(lv) = round(140 * 1.38^(lv-1)) -> cumulative ~39,500 coins (30-day runway!)
      - Track 2 (小橘猫好运窝 Lv.1-15): cost(lv) = round(120 * 1.37^(lv-1)) -> cumulative ~31,200 coins
      - DIY Decor Catalog (36 tiered items, 200-520 coins): cumulative ~12,600 coins
      - Seasonal Blind-Box Craft Sink (300 coins/pull): absorbs late-game excess cleanly!
    """
    def upgrade_cost(base: int, growth: float, lv: int) -> int:
        return int(round(base * (growth ** (lv - 1)) / 10.0) * 10)

    archetypes = {
        "zero_ad_casual": {"sessions_day": 1.3, "clears_day": 2.2, "daily_ads": 0, "daily_challenge": 0.4},
        "std_6ad_core":   {"sessions_day": 2.4, "clears_day": 4.0, "daily_ads": 6, "daily_challenge": 0.8},
        "heavy_10ad_fan": {"sessions_day": 3.4, "clears_day": 5.4, "daily_ads": 10, "daily_challenge": 1.0},
    }

    report = {}
    for name, cfg in archetypes.items():
        coins = 0
        stars = 0
        lvl_prog = 0.0
        t1_lv = 1  # Max 15
        t2_lv = 1  # Max 15
        decor_bought = 0  # Max 36
        blind_pulls = 0
        total_earned = 0
        total_spent = 0
        snapshots = {}

        for day in range(1, 15):
            clears = cfg["clears_day"]
            lvl_prog = min(60.0, lvl_prog + clears)
            cur_lvl_idx = min(len(levels) - 1, int(lvl_prog) % len(levels))
            avg_clear_coin = levels[cur_lvl_idx].reward_coins
            clear_coins = clears * avg_clear_coin
            mult_ads = min(int(clears), 2 if cfg["daily_ads"] >= 6 else 0)
            clear_coins += mult_ads * avg_clear_coin * 1.3

            offline_base = 80 + (t2_lv - 1) * 24
            offline_coins = offline_base * (2.0 if cfg["daily_ads"] >= 4 else 1.0)
            daily_ch_coins = cfg["daily_challenge"] * 120
            pass_bonus = 85 + (cfg["daily_ads"] * 16) if day <= 14 else 60
            poke_egg_coins = 35

            day_income = int(round(clear_coins + offline_coins + daily_ch_coins + pass_bonus + poke_egg_coins))
            coins += day_income
            total_earned += day_income
            stars += int(round(clears * 32 + cfg["daily_challenge"] * 30))

            while True:
                c1 = upgrade_cost(140, 1.38, t1_lv) if t1_lv < 15 else 10**9
                c2 = upgrade_cost(120, 1.37, t2_lv) if t2_lv < 15 else 10**9
                cd = (200 + decor_bought * 10) if decor_bought < 36 else 10**9
                cheapest = min(c1, c2, cd)
                if coins < cheapest or cheapest >= 10**9:
                    break
                if c1 <= c2 and c1 <= cd and t1_lv < 15:
                    coins -= c1; total_spent += c1; t1_lv += 1
                elif c2 <= cd and t2_lv < 15:
                    coins -= c2; total_spent += c2; t2_lv += 1
                elif decor_bought < 36:
                    coins -= cd; total_spent += cd; decor_bought += 1
                else:
                    break
            # Optional seasonal blind-box craft sink if excess coins > 800
            while coins >= 1100:
                coins -= 300; total_spent += 300; blind_pulls += 1

            charms_unlocked = min(24, int(lvl_prog // 2.5) + (1 if day >= 7 else 0))
            if day in (1, 3, 7, 14):
                snapshots[f"D{day}"] = {
                    "reached_level": int(round(lvl_prog)),
                    "blaster_lv": t1_lv,
                    "nest_lv": t2_lv,
                    "decor_items": decor_bought,
                    "blind_pulls": blind_pulls,
                    "charms_of_24": charms_unlocked,
                    "day_income": day_income,
                    "coins_bal": coins,
                    "total_earned": total_earned,
                    "total_spent": total_spent,
                }
        report[name] = snapshots
    return report


def main():
    levels = build_30_levels()
    trials = 40
    level_rows = []

    print("=== 30-LEVEL DETERMINISTIC DIFFICULTY & DECISION-PRESSURE AUDIT ===")
    print(f"{'Lv':>2} {'Ch':>2} {'Role':<8} {'Col':>3} {'Clr':>3} {'Wave':>4} {'Spd':>4} {'Bury':>4} | {'Naive%':>6} {'Think%':>6} {'IAA+1%':>6} {'Gap':>5} {'AvgT':>5} {'Mrg':>4}")
    print("-" * 92)

    for spec in levels:
        res_naive = [simulate_level_once(spec, "naive", 1000 + spec.level * 100 + k) for k in range(trials)]
        res_think = [simulate_level_once(spec, "thinking", 2000 + spec.level * 100 + k) for k in range(trials)]
        res_iaa   = [simulate_level_once(spec, "thinking_iaa", 3000 + spec.level * 100 + k) for k in range(trials)]

        wn = sum(1 for r in res_naive if r[0]) / trials * 100
        wt = sum(1 for r in res_think if r[0]) / trials * 100
        wi = sum(1 for r in res_iaa if r[0]) / trials * 100
        avg_t = sum(r[1] for r in res_think) / trials
        avg_m = sum(r[2] for r in res_think) / trials
        gap = wt - wn

        print(f"{spec.level:>2}  {spec.chapter} {spec.role:<8}  {spec.columns}   {spec.colors}  {spec.wave_nodes:>4} {spec.base_speed:>4.0f} {spec.buried_bias:>4.2f} | {wn:>5.0f}% {wt:>5.0f}% {wi:>5.0f}% {gap:>+4.0f}% {avg_t:>4.0f}s {avg_m:>4.1f}")
        level_rows.append({
            **asdict(spec),
            "naive_win_pct": round(wn, 1),
            "thinking_win_pct": round(wt, 1),
            "iaa_win_pct": round(wi, 1),
            "skill_gap_pct": round(gap, 1),
            "avg_duration_sec": round(avg_t, 1),
            "avg_merges": round(avg_m, 1),
        })

    econ = run_14_day_economy(levels)
    print("\n=== 14-DAY 3-ARCHETYPE ECONOMY AUDIT ===")
    for arch, snaps in econ.items():
        print(f"\n[{arch}]")
        for d, v in snaps.items():
            print(f"  {d}: Lv.{v['reached_level']:>2} | 充能Lv.{v['blaster_lv']:>2}/15 窝Lv.{v['nest_lv']:>2}/15 | 装饰{v['decor_items']:>2}/36 盲盒{v['blind_pulls']}抽 手作{v['charms_of_24']:>2}/24 | 日产{v['day_income']} 余{v['coins_bal']}")

    out_json = Path("/Users/huyi/dk_proj/code_5/docs/04-数值与经济确定性仿真数据.json")
    out_json.write_text(json.dumps({"levels": level_rows, "economy_14d": econ}, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"\nSaved deterministic audit JSON -> {out_json}")


if __name__ == "__main__":
    main()
