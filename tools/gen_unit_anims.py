#!/usr/bin/env python3
"""《三国占城令》(code_5) 8 兵种 64 帧真实走路+攻击动画批量生产与脚底对齐打包脚本。
产出：每个兵种 1 张 1024x512 (4x2) 无缝精灵表 Assets/Resources/Art/Units/<unit>_anim.png
  - Row 0 (上排 y=0..255):  Walk 0, 1, 2, 3（真实迈步/奔马循环）
  - Row 1 (下排 y=256..511): Attack 0, 1, 2, 3（蓄力 -> 出手劈砍/刺枪/拉弓 -> 收招 -> 回防）
同步输出 64 帧深浅双底目检联系表 /tmp/zcds_anims/qa_all_64frames.jpg。
"""
import os
import pathlib
import subprocess
import sys
import time
from PIL import Image, ImageDraw

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
UNITS_DIR = ROOT / "Assets" / "Resources" / "Art" / "Units"
WORK = pathlib.Path("/tmp/zcds_anims")
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

UNITS = [
    (
        "unit_shu_spear",
        "cute chibi Three Kingdoms Shu Han miniature figurine spearman in glossy celadon-green porcelain armor, bronze helmet, wooden spear with emerald tassel",
        False,
        "spear thrusting forward aggressively",
    ),
    (
        "unit_shu_archer",
        "cute chibi Three Kingdoms Shu Han miniature figurine crossbowman in jade-green cloth tunic, leather hood, holding wooden Zhuge repeating crossbow",
        False,
        "raising repeating crossbow, pulling trigger and shooting a bright bolt forward",
    ),
    (
        "unit_shu_guanyu",
        "cute chibi Three Kingdoms hero Guan Yu miniature porcelain figurine with long black beard, emerald green scholar robe, flowing cape, holding Green Dragon Crescent Blade halberd",
        False,
        "swinging the Green Dragon Crescent Blade halberd in a powerful overhead downward cleave",
    ),
    (
        "unit_shu_zhaoyun",
        "cute chibi Three Kingdoms hero Zhao Yun miniature porcelain figurine in gleaming silver-white and jade dragon armor, white flowing cloak, holding silver dragon lance",
        False,
        "lunging forward in a heroic piercing lance thrust with cloak whipping back",
    ),
    (
        "unit_wei_soldier",
        "cute chibi Three Kingdoms Wei miniature figurine infantryman in matte dark-iron obsidian armor with crimson cloth trim, holding bronze round shield and iron sword",
        False,
        "bashing shield and slashing iron sword forward diagonally",
    ),
    (
        "unit_wei_archer",
        "cute chibi Three Kingdoms Wei miniature figurine archer in dark charcoal armor with vermilion plume helmet, holding recurve war bow",
        False,
        "drawing recurve bowstring fully back and releasing a volley arrow",
    ),
    (
        "unit_wei_cavalry",
        "cute chibi Three Kingdoms Wei armored heavy cavalry miniature figurine riding a dark black warhorse with crimson barding and spear",
        True,
        "warhorse rearing up while rider thrusts heavy iron cavalry lance downward",
    ),
    (
        "unit_wei_boss",
        "cute chibi Three Kingdoms fierce warlord miniature figurine boss with tall dual pheasant-tail feathers on golden-iron crown, obsidian crimson heavy armor, holding massive crescent halberd",
        False,
        "slamming massive crescent halberd in a devastating wide sweeping smash",
    ),
]


def walk_prompt(desc: str, is_horse: bool) -> str:
    if is_horse:
        poses = (
            "Top-Left cell: warhorse galloping phase 1, front legs stretched far forward, hind legs pushing off, rider leaning forward with lance. "
            "Top-Right cell: warhorse galloping phase 2, all four hooves tucked mid-stride under body, cape flowing. "
            "Bottom-Left cell: warhorse galloping phase 3, hind legs stretched far back, front hooves landing, energetic bounce. "
            "Bottom-Right cell: warhorse galloping phase 4, gathered stride collecting power for next leap."
        )
    else:
        poses = (
            "Top-Left cell: walking phase 1, left leg stepped clearly forward, right leg back, weapon tilted forward ready. "
            "Top-Right cell: walking phase 2, mid-stride passing upright pose, legs near center, slight head bob up. "
            "Bottom-Left cell: walking phase 3, right leg stepped clearly forward, left leg back, opposite arm and tunic/cape swinging. "
            "Bottom-Right cell: walking phase 4, passing contact pose with slight energetic knee bend before next step."
        )
    return (
        f"2x2 game sprite animation sheet of the EXACT same character from the reference image: {desc}. "
        f"Museum-grade painted ceramic miniature tabletop figurine style (Style A), warm soft top-left studio lighting, crisp silhouette, identical face, armor colors, proportions, and 3/4 view facing right in all 4 cells. "
        f"Arrange 4 distinct walk-cycle keyframes neatly in a 2x2 grid with generous pure solid white (#FFFFFF) spacing between each character, standing directly with bare feet/hooves on pure flat white background (no floor shadows, no bases, no pedestals, no grid lines, no boxes). "
        f"{poses} "
        f"NO TEXT, no numbers, no labels, no borders, no pedestals."
    )


def atk_prompt(desc: str, is_horse: bool, atk_desc: str) -> str:
    return (
        f"2x2 game sprite combat attack animation sheet of the EXACT same character from the reference image: {desc}. "
        f"Museum-grade painted ceramic miniature tabletop figurine style (Style A), warm soft top-left studio lighting, crisp silhouette, identical face, armor colors, proportions, and 3/4 view facing right in all 4 cells. "
        f"Arrange 4 sequential combat attack keyframes neatly in a 2x2 grid with generous pure solid white (#FFFFFF) spacing between each character, standing directly with bare feet/hooves on pure flat white background (no floor shadows, no bases, no pedestals, no grid lines, no boxes). "
        f"Action: {atk_desc}. "
        f"Top-Left cell: frame 1 wind-up anticipation pose, body coiled back, weapon pulled far back ready to strike. "
        f"Top-Right cell: frame 2 peak impact strike pose, body lunging forward powerfully with weapon at maximum swing/release extension. "
        f"Bottom-Left cell: frame 3 dramatic follow-through pose, weapon carried through past torso, cape/tassels whipped forward dynamically. "
        f"Bottom-Right cell: frame 4 crisp recovery combat guard stance, settling feet back firmly on ground. "
        f"NO TEXT, no numbers, no labels, no borders, no pedestals."
    )


def gen_sheet(ref_img: pathlib.Path, prompt_text: str, out_raw: pathlib.Path):
    if out_raw.exists() and out_raw.stat().st_size > 20000:
        print(f"  [skip cached] {out_raw.name}")
        return
    out_raw.parent.mkdir(parents=True, exist_ok=True)
    pfile = out_raw.with_suffix(".txt")
    pfile.write_text(prompt_text, encoding="utf-8")
    for attempt in range(1, 5):
        cmd = [
            "/usr/bin/python3", GEN_SCRIPT, "image",
            "--prompt-file", str(pfile),
            "--image", str(ref_img),
            "--output", str(out_raw),
            "--model", "gemini-3.1-flash-image",
            "--aspect-ratio", "1:1",
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and out_raw.exists() and out_raw.stat().st_size > 20000:
            print(f"  [ok] {out_raw.name} ({out_raw.stat().st_size // 1024} KB)")
            return
        err = (res.stderr or res.stdout or "").strip()[-240:]
        wait = 18 * attempt
        print(f"  [retry {attempt}/4] {out_raw.name} failed ({err}); sleeping {wait}s...")
        time.sleep(wait)
    raise RuntimeError(f"Failed to generate {out_raw.name} after 4 attempts")


def matte_and_align_frame(cell_img: Image.Image, session, cell_size=256, foot_y=240, max_h=214, max_w=236) -> Image.Image:
    from rembg import remove
    rgba = remove(cell_img.convert("RGBA"), session=session)
    # Clean residual alpha dust (< 12 -> 0) and slight edge defringe
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 14:
                px[x, y] = (0, 0, 0, 0)
            elif a < 90 and r > 235 and g > 235 and b > 235:
                px[x, y] = (0, 0, 0, 0)
    bbox = rgba.getbbox()
    out = Image.new("RGBA", (cell_size, cell_size), (0, 0, 0, 0))
    if not bbox:
        return out
    crop = rgba.crop(bbox)
    cw, ch = crop.size
    scale = min(max_h / max(1, ch), max_w / max(1, cw))
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    dx = (cell_size - nw) // 2
    dy = max(4, foot_y - nh)
    out.paste(resized, (dx, dy), resized)
    return out


def split_2x2(sheet_path: pathlib.Path):
    im = Image.open(sheet_path).convert("RGBA")
    w, h = im.size
    hw, hh = w // 2, h // 2
    # Trim 2% inner/outer seam margin to prevent neighbor bleed
    mx, my = int(hw * 0.025), int(hh * 0.025)
    boxes = [
        (mx, my, hw - mx, hh - my),
        (hw + mx, my, w - mx, hh - my),
        (mx, hh + my, hw - mx, h - my),
        (hw + mx, hh + my, w - mx, h - my),
    ]
    return [im.crop(b) for b in boxes]


def main():
    WORK.mkdir(parents=True, exist_ok=True)
    raw_dir = WORK / "raw"
    raw_dir.mkdir(exist_ok=True)

    # Phase 1: Generate all 16 2x2 sheets via Vertex AI (sequential with gentle pacing)
    print("=== Phase 1: Generating 16 Walk & Attack 2x2 sheets ===")
    for name, desc, is_horse, atk_desc in UNITS:
        ref = UNITS_DIR / f"{name}.png"
        if not ref.exists():
            raise FileNotFoundError(f"Missing reference unit sprite: {ref}")
        print(f"[{name}]")
        gen_sheet(ref, walk_prompt(desc, is_horse), raw_dir / f"{name}_walk.png")
        time.sleep(2.5)
        gen_sheet(ref, atk_prompt(desc, is_horse, atk_desc), raw_dir / f"{name}_atk.png")
        time.sleep(2.5)

    # Phase 2: BiRefNet matte + foot-align + pack into 1024x512 (4x2) atlases
    print("\n=== Phase 2: BiRefNet Matting (CPUExecutionProvider) + Foot-Aligned 4x2 Atlas Packing ===")
    os.environ["OMP_NUM_THREADS"] = "8"
    from rembg import new_session
    session = new_session("birefnet-general", providers=["CPUExecutionProvider"])

    qa_rows = []
    for ui, (name, _, _, _) in enumerate(UNITS):
        t0 = time.time()
        walk_cells = split_2x2(raw_dir / f"{name}_walk.png")
        atk_cells = split_2x2(raw_dir / f"{name}_atk.png")

        atlas = Image.new("RGBA", (1024, 512), (0, 0, 0, 0))
        row_imgs = []
        for col, c in enumerate(walk_cells):
            f = matte_and_align_frame(c, session)
            atlas.paste(f, (col * 256, 0), f)
            row_imgs.append(f)
        for col, c in enumerate(atk_cells):
            f = matte_and_align_frame(c, session)
            atlas.paste(f, (col * 256, 256), f)
            row_imgs.append(f)

        out_atlas = UNITS_DIR / f"{name}_anim.png"
        atlas.save(out_atlas, optimize=True)
        print(f"  [{ui+1}/{len(UNITS)} atlas] {out_atlas.name}: {out_atlas.stat().st_size // 1024} KB ({time.time()-t0:.1f}s)")
        qa_rows.append((name, row_imgs))

    # Phase 3: Build 8x8 QA Contact Sheet on dual dark-slate / celadon backdrop
    cell_s = 144
    W = 180 + cell_s * 8
    H = 56 + cell_s * len(qa_rows)
    qa = Image.new("RGB", (W, H), (24, 38, 36))
    draw = ImageDraw.Draw(qa)
    draw.text((16, 16), "Style A 64-Frame Unit Animation QA (Col 0-3: Walk | Col 4-7: Attack)", fill=(246, 208, 96))
    for r, (name, frames) in enumerate(qa_rows):
        y = 56 + r * cell_s
        draw.text((12, y + 58), name.replace("unit_", ""), fill=(235, 240, 232))
        for c, f in enumerate(frames):
            x = 180 + c * cell_s
            bg = (40, 58, 54) if c < 4 else (58, 38, 36)
            if (r + c) % 2 == 1:
                bg = (118, 152, 138) if c < 4 else (142, 92, 78)
            draw.rectangle([x, y, x + cell_s - 2, y + cell_s - 2], fill=bg)
            sm = f.resize((cell_s - 4, cell_s - 4), Image.Resampling.LANCZOS)
            qa.paste(sm, (x + 2, y + 2), sm)
            # Foot baseline guide line
            fy = y + int(cell_s * 240 / 256)
            draw.line([x + 4, fy, x + cell_s - 6, fy], fill=(255, 220, 90), width=1)
    qa_path = WORK / "qa_all_64frames.jpg"
    qa.save(qa_path, quality=92)
    print(f"\n[DONE] QA contact sheet saved -> {qa_path}")


if __name__ == "__main__":
    main()
