#!/usr/bin/env python3
"""《三国占城令》v0.6.0 业界顶级美术重构脚本：
1. 8 座高区分度建筑（彻底告别 4 座一样绿瓦木屋！露天黄金元宝库/高耸巨弩箭塔/翡翠军帐/紫金名将殿/鎏金2★霸营/魏军熔金矿炉/猩红尖刺魏营/双塔黑曜主堡）
2. 英雄去「大头兵」重构（白马银枪常山赵云 + 3.2头身红脸美髯武圣关羽 + 紫金双翎虎将 + 协调比例蜀汉枪兵/诸葛连弩）
3. 2x2 纯黑底布手绘战斗特效（game-vfx-pipeline 光学反预乘零黑边：关羽青龙刀气 / 赵云龙胆枪芒 / 锐金劈斩 / 星芒受击爆裂）
"""
from __future__ import annotations
import concurrent.futures
import os
import pathlib
import subprocess
import sys
import time
import numpy as np
from PIL import Image, ImageDraw, ImageFont

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
ART_BLD = ROOT / "Assets/Resources/Art/Buildings"
ART_UNIT = ROOT / "Assets/Resources/Art/Units"
ART_VFX = ROOT / "Assets/Resources/Art/Vfx"
WORK = pathlib.Path("/tmp/zcds_v06_art")
WORK.mkdir(parents=True, exist_ok=True)
ART_VFX.mkdir(parents=True, exist_ok=True)

GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"
EXTRACT_VFX = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/game-vfx-pipeline/scripts/extract_black_vfx.py"

STYLE_BLD = (
    "Supercell Clash Royale / Hex Warriors stylized 3D game isometric diorama building icon, "
    "high-contrast crisp silhouette readable at 50px on a mobile phone, rich vibrant hand-painted PBR ceramic & metallic textures, "
    "three-quarter top-down 45-degree game camera view, centered full object with generous margin, "
    "isolated on pure solid flat white #FFFFFF background, ZERO ground shadow, ZERO hex tile base, NO text, NO labels, NO letters."
)

BUILDINGS = [
    ("bld_granary",
     "OPEN-AIR Imperial Golden Treasury & Coin Vault with NO ROOF AT ALL: a sparkling overflowing mountain of giant chunky gleaming golden sycee ingots (gold yuanbao) and radiant gold coins piled high in a circular white-jade stone vault basin with golden grain sacks and a small spinning golden wooden winch beam. Predominantly BRIGHT RADIANT SUNNY GOLD color so it instantly reads as a GOLD MINE at tiny phone size! " + STYLE_BLD),
    ("bld_tower_pagoda",
     "Ultra-tall narrow vertical ivory-marble & bronze Three Kingdoms Defense Watchtower Spire crowned with an OVERSIZED glowing bronze Zhuge multi-bolt repeating crossbow ballista turret mounted on the open top battlement, emerald banner pennants fluttering. Tall dramatic tower silhouette completely distinct from low camps! " + STYLE_BLD),
    ("bld_barracks_shu",
     "Bright EMERALD-GREEN domed Three Kingdoms Military War Tent Pavilion (vivid jade-green curved silk war canopy with golden ridge trim, NOT a dark brown house), tall crimson-gold Shu war banner pole flying beside the open entrance, rack of gleaming spears and shields outside. Clean vivid emerald military camp silhouette! " + STYLE_BLD),
    ("bld_barracks_heavy",
     "Majestic ROYAL AMETHYST-PURPLE & GOLD Three Kingdoms Epic Hero Martial Shrine: vivid royal-purple curved glazed pavilion roof with gleaming golden dragon finials, purple-and-gold armored gateway framed by giant crossed emerald crescent blade and silver spear ornaments, glowing arcane purple hearth light inside. Instantly distinct ROYAL PURPLE & GOLD elite silhouette! " + STYLE_BLD),
    ("bld_barracks_elite",
     "Radiant IMPERIAL GOLDEN 2-Star Double-Tiered War Bastion: blazing polished gold tiered palace roof with twin sculpted golden dragons, luminous golden-jade pillars, and a floating golden laurel ring hovering around the keep. Instantly reads as an upgraded 2-STAR GOLDEN SUPER BARRACKS! " + STYLE_BLD),
    ("bld_enemy_mine",
     "OPEN-AIR Dark-Iron Wei Molten Gold Forge with NO ROOF AT ALL: a rugged dark obsidian iron mine pit overflowing with giant blazing fiery orange-gold ore crystals, molten gold ingots, and a small iron minecart. Bright fiery molten gold core framed by dark iron so it instantly reads as an ENEMY GOLD MINE! " + STYLE_BLD),
    ("bld_enemy_barracks",
     "Fierce SPIKED SCARLET-RED & OBSIDIAN-IRON Wei Military War Tent: vivid crimson-red angular war canopy with sharp black iron roof spikes, crossed dark halberds and horned crimson skull-tiger war banner. Vivid SCARLET & BLACK silhouette immediately distinct from green Shu camps! " + STYLE_BLD),
    ("bld_enemy_citadel",
     "Massive TWIN-SPIRED OBSIDIAN & SCARLET Imperial Wei Main Citadel Fortress: heavy dark charcoal-iron fortified walls, two tall pointed crimson-roofed watch spires flanking a glowing fiery red central dragon gate, dramatic dark-red banners. Unmistakable boss fortress silhouette! " + STYLE_BLD),
]

STYLE_HERO = (
    "Top-tier stylized 3D mobile strategy game hero figurine (Clash Royale / Brawl Stars / Honor of Kings sculpted 3D miniature quality), "
    "HEROIC ATHLETIC 3.2-head stylized proportions (broad heroic shoulders, confident sculpted warrior face with sharp expressive eyes — strictly NO baby-doll giant bobblehead, NO dot eyes, NO rosy toddler cheeks!), "
    "dynamic 3/4 front-right heroic battle stance, rich metallic PBR armor and flowing silk cloth lighting, crisp silhouette readable at 65px on mobile, "
    "centered full-body character with generous margin on pure solid flat white #FFFFFF background, ZERO shadow, ZERO pedestal, NO text."
)

HEROES = [
    ("unit_shu_zhaoyun", "gemini-3-pro-image",
     "Legendary Three Kingdoms Hero ZHAO YUN (常山赵云) MOUNTED ON A PRANCING SNOW-WHITE ARMORED WARHORSE (白马银枪 照夜玉狮子)! "
     "Handsome fierce young general wearing gleaming silver-white dragon-scale plate armor with glacier-cyan trim, tall silver phoenix-crest helm with flowing long white horsetail plume, billowing luminous cyan-white silk cape, "
     "charging diagonally forward-right on a muscular snow-white warhorse with silver-blue barding while thrusting a LONG RADIANT SILVER-CYAN DRAGON-GALL SPEAR (龙胆亮银枪) gleaming with ice-blue energy! "
     "Unmistakable legendary white-horse cavalry silhouette! " + STYLE_HERO),
    ("unit_shu_guanyu", "gemini-3-pro-image",
     "Epic Three Kingdoms Martial God GUAN YU (武圣关羽): towering broad-shouldered heroic general with iconic warm crimson-flushed warrior face, fierce narrow phoenix eyes, long majestic sweeping black beard reaching his chest, "
     "imperial emerald-green scholar-general war cap with golden band, ornate gilded dragon shoulder pauldrons over emerald battle robe with flowing green cape, gripping an OVERSIZED gleaming emerald-and-gold Green Dragon Crescent Blade halberd (青龙偃月刀) in a commanding warrior stance! " + STYLE_HERO),
    ("unit_wei_boss", "gemini-3-pro-image",
     "Legendary Three Kingdoms Crimson Warlord Boss (吕布/张辽风范): towering imposing armored warlord wearing ornate obsidian-and-gold demon-plate armor, iconic golden coronet helmet with TWO VERY LONG SWEEPING CRIMSON PHEASANT-TAIL FEATHERS (紫金双翎), billowing crimson cape, "
     "wielding a massive glowing crimson-gold Sky Piercer Crescent Halberd (方天画戟) in an intimidating heroic stance! " + STYLE_HERO),
    ("unit_shu_spear", "gemini-3-pro-image",
     "Agile Shu Han Vanguard Spearman (蜀汉精锐枪兵): athletic 3-head stylized Three Kingdoms foot soldier in crisp celadon-emerald lamellar armor with bronze pauldrons, pointed bronze-and-jade helmet with bright red tassel, holding a sharp gleaming long spear forward with a round jade-trimmed buckler shield. Cohesive heroic miniature style matching Guan Yu! " + STYLE_HERO),
    ("unit_shu_archer", "gemini-3-pro-image",
     "Agile Shu Han Zhuge Crossbowman (诸葛连弩手): athletic 3-head stylized Three Kingdoms marksman wearing sleek dark-emerald scout hood & quilted jade-leather armor with golden trim and bolt quiver on back, aiming a distinct chunky wooden-and-bronze Zhuge Repeating Crossbow with glowing jade arrow tip! " + STYLE_HERO),
]

VFX_PROMPT = (
    "2x2 grid of FOUR separate hand-painted 2D anime/game combat visual effects on a PURE PITCH BLACK #000000 background. "
    "Strict generous black margin around each of the 4 isolated effects, ZERO grid lines, ZERO borders, ZERO text, ZERO labels, ZERO characters. "
    "Top-left: sweeping vibrant EMERALD-GREEN and GOLD crescent moon halberd slash wave arc with white-hot leading edge and floating jade sparks (Guan Yu blade cleave). "
    "Top-right: blazing SILVER-WHITE and GLACIER-CYAN spiraling dragon-lance piercing spear thrust beam with electric ice-cyan energy rings and sharp white core (Zhao Yun spear thrust). "
    "Bottom-left: sharp fiery GOLDEN-AMBER metallic sword slash arc with crisp white sparks for melee clash. "
    "Bottom-right: explosive radiant GOLD and WHITE-HOT starburst impact shockwave with dynamic radial energy streaks and flying embers. "
    "Clean saturated anime painterly strokes, high contrast glowing cores against pure #000000 pitch black background."
)

_SESSION = None

def remove_bg_birefnet(in_path: pathlib.Path, out_path: pathlib.Path, max_dim: int = 512):
    global _SESSION
    from rembg import remove, new_session
    if _SESSION is None:
        _SESSION = new_session("birefnet-general", providers=["CPUExecutionProvider"])
    raw = Image.open(in_path).convert("RGBA")
    cut = remove(raw, session=_SESSION)
    arr = np.array(cut)
    # Clean faint alpha dust + trim transparent border tightly with 4% pad
    arr[arr[:, :, 3] < 22, 3] = 0
    alpha = arr[:, :, 3]
    ys, xs = np.where(alpha > 20)
    if len(xs) == 0:
        raise RuntimeError(f"Empty cutout for {in_path}")
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = Image.fromarray(arr[y0:y1, x0:x1], "RGBA")
    pad = int(max(crop.width, crop.height) * 0.04)
    padded = Image.new("RGBA", (crop.width + pad * 2, crop.height + pad * 2), (0, 0, 0, 0))
    padded.paste(crop, (pad, pad), crop)
    padded.thumbnail((max_dim, max_dim), Image.Resampling.LANCZOS)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    padded.save(out_path, optimize=True)
    print(f"  [cutout ok] {out_path.name} -> {padded.size}")


def gen_image(name: str, prompt: str, model: str, out_raw: pathlib.Path):
    if out_raw.exists() and out_raw.stat().st_size > 30000:
        print(f"  [cached] {out_raw.name}")
        return out_raw
    pf = WORK / f"{name}_prompt.txt"
    pf.write_text(prompt, encoding="utf-8")
    for attempt in range(1, 4):
        cmd = [
            "/usr/bin/python3", GEN_SCRIPT, "image",
            "--prompt-file", str(pf),
            "--output", str(out_raw),
            "--model", model,
            "--aspect-ratio", "1:1",
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and out_raw.exists() and out_raw.stat().st_size > 20000:
            print(f"  [gen ok] {out_raw.name} ({model})")
            return out_raw
        err = (res.stderr or res.stdout or "").strip()[-200:]
        print(f"  [retry {attempt}/3] {name}: {err}")
        time.sleep(6 * attempt)
    raise RuntimeError(f"Failed generating {name}")


def main():
    t0 = time.time()
    print("=== Step 1: Parallel Vertex AI Generation (8 Buildings + 5 Heroes + 2x2 VFX Sheet) ===")
    jobs = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=5) as ex:
        for name, prompt in BUILDINGS:
            jobs.append((name, "bld", ex.submit(gen_image, name, prompt, "gemini-2.5-flash-image", WORK / f"raw_{name}.png")))
        for name, model, prompt in HEROES:
            jobs.append((name, "hero", ex.submit(gen_image, name, prompt, model, WORK / f"raw_{name}.png")))
        vfx_fut = ex.submit(gen_image, "vfx_hero_slashes", VFX_PROMPT, "gemini-2.5-flash-image", WORK / "raw_vfx_hero_slashes.png")

        raw_results = []
        for name, kind, fut in jobs:
            raw_results.append((name, kind, fut.result()))
        vfx_raw = vfx_fut.result()

    print(f"\n=== Step 2: BiRefNet CPU Zero-Halo Cutouts ({time.time()-t0:.1f}s elapsed) ===")
    for name, kind, raw_p in raw_results:
        dest = (ART_BLD if kind == "bld" else ART_UNIT) / f"{name}.png"
        remove_bg_birefnet(raw_p, dest, max_dim=512)

    print("\n=== Step 3: Optical Luminance Un-Premultiply VFX Extraction (game-vfx-pipeline) ===")
    subprocess.run([
        "/usr/bin/python3", EXTRACT_VFX,
        "--input", str(vfx_raw),
        "--output", str(ART_VFX),
        "--names", "fx_guanyu_cleave,fx_zhaoyun_dragon,fx_steel_slash,fx_hero_impact",
        "--grid", "2x2",
        "--max-dim", "384",
        "--qa-out", str(WORK / "qa_vfx_sunlit.jpg"),
    ], check=True)

    # Build clean visual QA board showing ALL 8 new buildings + 5 new heroes side-by-side!
    f_lbl = ImageFont.truetype("/System/Library/Fonts/Hiragino Sans GB.ttc", 22)
    b_canvas = Image.new("RGB", (260 * 4, 290 * 2 + 300), (24, 38, 40))
    dr = ImageDraw.Draw(b_canvas)
    for i, (name, _) in enumerate(BUILDINGS):
        im = Image.open(ART_BLD / f"{name}.png").convert("RGBA")
        im.thumbnail((220, 220), Image.Resampling.LANCZOS)
        x = (i % 4) * 260 + 20
        y = (i // 4) * 290 + 16
        b_canvas.paste(im, (x + (220 - im.width) // 2, y + (220 - im.height) // 2), im)
        dr.text((x, y + 232), name, font=f_lbl, fill=(248, 228, 160))
    # Row 3: 5 heroes
    hw = (260 * 4) // 5
    for i, (name, _, _) in enumerate(HEROES):
        im = Image.open(ART_UNIT / f"{name}.png").convert("RGBA")
        im.thumbnail((190, 225), Image.Resampling.LANCZOS)
        x = i * hw + 10
        y = 588
        b_canvas.paste(im, (x + (hw - 20 - im.width) // 2, y + (225 - im.height) // 2), im)
        dr.text((x + 6, y + 236), name.replace("unit_", ""), font=f_lbl, fill=(130, 245, 185))
    b_canvas.save("/Users/huyi/.gemini/antigravity/brain/9086acc5-bb88-472c-8f43-ab9d28ccde9a/v06_buildings_heroes_qa.jpg", "JPEG", quality=92)
    # Copy VFX QA too
    if (WORK / "qa_vfx_sunlit.jpg").exists():
        Image.open(WORK / "qa_vfx_sunlit.jpg").save("/Users/huyi/.gemini/antigravity/brain/9086acc5-bb88-472c-8f43-ab9d28ccde9a/v06_vfx_qa.jpg", "JPEG", quality=92)
    print(f"\nDONE ALL v0.6.0 base art & VFX in {time.time()-t0:.1f}s!")


if __name__ == "__main__":
    main()
