#!/usr/bin/env python3
"""Style B1 production art pipeline: BiRefNet zero-halo matting + dark-backing QA contact sheet."""
import os
import sys
import shutil
from pathlib import Path
from PIL import Image, ImageDraw
import numpy as np

os.environ.setdefault("OMP_NUM_THREADS", "8")

ROOT = Path("/Users/huyi/dk_proj/code_5")
OUT_DIR = ROOT / "public" / "art"
OUT_DIR.mkdir(parents=True, exist_ok=True)
ARTIFACTS = Path("/Users/huyi/.gemini/antigravity/brain/2250120e-ac74-43a3-9e41-715446842508")
CADPA_SRC = Path("/Users/huyi/dk_proj/game-skills/skills/10-dev/02-engine/minigame-ui-ux/assets/loading/cadpa_8.png")

_SESSION = None


def get_session():
    global _SESSION
    if _SESSION is None:
        from rembg import new_session
        _SESSION = new_session("birefnet-general", providers=["CPUExecutionProvider"])
    return _SESSION


def mat_and_trim(crop_img: Image.Image, max_dim: int = 384, alpha_cutoff: int = 12, pad: int = 4) -> Image.Image:
    from rembg import remove
    # Ensure white border margin so BiRefNet never clips edges
    m = 16
    bordered = Image.new("RGB", (crop_img.width + m * 2, crop_img.height + m * 2), (255, 255, 255))
    bordered.paste(crop_img.convert("RGB"), (m, m))
    out = remove(bordered, session=get_session()).convert("RGBA")
    arr = np.array(out, dtype=np.uint8)
    # Alpha-dust cleanup + subtle white fringe de-spill on semi-transparent rim
    a = arr[:, :, 3]
    arr[a < alpha_cutoff, 3] = 0
    # De-halo rim pixels where alpha is partial and RGB is near pure white
    rim = (a >= alpha_cutoff) & (a < 180)
    if np.any(rim):
        rgb = arr[:, :, :3].astype(np.float32)
        af = (a.astype(np.float32) / 255.0)[:, :, None]
        # Un-premultiply white matte gently where luminance is high
        est = np.clip((rgb - 255.0 * (1.0 - af)) / np.maximum(af, 0.25), 0, 255)
        blend = 0.65
        arr[rim, :3] = (rgb[rim] * (1.0 - blend) + est[rim] * blend).astype(np.uint8)

    cleaned = Image.fromarray(arr, "RGBA")
    bbox = cleaned.getbbox()
    if bbox:
        cleaned = cleaned.crop(bbox)
    # Resize cleanly keeping aspect
    w, h = cleaned.size
    scale = min(max_dim / max(w, 1), max_dim / max(h, 1), 1.0)
    if scale < 1.0:
        cleaned = cleaned.resize((max(1, int(round(w * scale))), max(1, int(round(h * scale)))), Image.LANCZOS)
    canvas = Image.new("RGBA", (cleaned.width + pad * 2, cleaned.height + pad * 2), (0, 0, 0, 0))
    canvas.paste(cleaned, (pad, pad))
    return canvas


def slice_grid(sheet_path: Path, rows: int, cols: int, names: list[str], max_dim: int = 320):
    img = Image.open(sheet_path).convert("RGB")
    w, h = img.size
    cw = w / cols
    ch = h / rows
    idx = 0
    for r in range(rows):
        for c in range(cols):
            if idx >= len(names):
                break
            name = names[idx]
            idx += 1
            x0 = int(round(c * cw))
            y0 = int(round(r * ch))
            x1 = int(round((c + 1) * cw))
            y1 = int(round((r + 1) * ch))
            crop = img.crop((x0, y0, x1, y1))
            matted = mat_and_trim(crop, max_dim=max_dim)
            dst = OUT_DIR / f"{name}.png"
            matted.save(dst, "PNG", optimize=True)
            print(f"[ART] {dst.name}: {matted.size[0]}x{matted.size[1]} ({dst.stat().st_size // 1024} KB)")


def process_base():
    # 1. Backdrop 1080x1920
    bg_src = ARTIFACTS / "bg_cream_tray_1796457412203.jpg"
    bg = Image.open(bg_src).convert("RGB")
    bg_resized = bg.resize((1080, 1920), Image.LANCZOS)
    bg_dst = OUT_DIR / "bg_cream_tray.jpg"
    bg_resized.save(bg_dst, "JPEG", quality=92, optimize=True)
    print(f"[ART] {bg_dst.name}: 1080x1920 ({bg_dst.stat().st_size // 1024} KB)")

    # 2. Splash hero art
    hero_src = ROOT / "demos" / "styles" / "style_B1_cream_squishy.jpg"
    if hero_src.exists():
        hero = Image.open(hero_src).convert("RGB").resize((1080, 1920), Image.LANCZOS)
        hero_dst = OUT_DIR / "splash_b1_hero.jpg"
        hero.save(hero_dst, "JPEG", quality=90, optimize=True)
        print(f"[ART] {hero_dst.name}: 1080x1920 ({hero_dst.stat().st_size // 1024} KB)")

    # 3. Official CADPA 8+
    if CADPA_SRC.exists():
        shutil.copy2(CADPA_SRC, OUT_DIR / "cadpa_8.png")
        print(f"[ART] cadpa_8.png copied ({(OUT_DIR / 'cadpa_8.png').stat().st_size // 1024} KB)")

    # 4. DIY Charms 2x2
    charms_src = ARTIFACTS / "sprites_diy_charms_1796457417810.jpg"
    slice_grid(
        charms_src,
        rows=2,
        cols=2,
        names=["charm_macaron_cat", "charm_star_bunny", "charm_pudding_duck", "charm_unicorn_crown"],
        max_dim=360,
    )


def build_dark_qa_sheet():
    pngs = sorted([p for p in OUT_DIR.glob("*.png") if p.name != "cadpa_8.png"])
    if not pngs:
        return
    cols = 4
    rows = (len(pngs) + cols - 1) // cols
    cell = 260
    sheet = Image.new("RGB", (cols * cell, rows * cell), (32, 34, 48))
    draw = ImageDraw.Draw(sheet)
    for i, p in enumerate(pngs):
        r, c = divmod(i, cols)
        im = Image.open(p).convert("RGBA")
        scale = min((cell - 52) / max(im.width, 1), (cell - 66) / max(im.height, 1), 1.0)
        nw, nh = max(1, int(im.width * scale)), max(1, int(im.height * scale))
        im_r = im.resize((nw, nh), Image.LANCZOS)
        ox = c * cell + (cell - nw) // 2
        oy = r * cell + (cell - 26 - nh) // 2 + 6
        sheet.paste(im_r, (ox, oy), im_r)
        draw.rectangle([c * cell, r * cell, (c + 1) * cell - 1, (r + 1) * cell - 1], outline=(70, 74, 96))
        draw.text((c * cell + 10, (r + 1) * cell - 22), p.stem, fill=(235, 240, 255))
    qa_out = ROOT / "tools" / "_qa_sprites_dark.png"
    sheet.save(qa_out, "PNG")
    print(f"[QA] Dark-backing sprite sheet saved -> {qa_out}")


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "base"
    if mode == "base":
        process_base()
    elif mode == "pets":
        sheet = Path(sys.argv[2])
        slice_grid(
            sheet,
            rows=2,
            cols=3,
            names=["pet_pink_cat", "pet_blue_bunny", "pet_gold_duck", "pet_mint_bear", "pet_boss_jelly", "pet_kitten_bubble"],
            max_dim=280,
        )
    elif mode == "blasters":
        sheet = Path(sys.argv[2])
        slice_grid(
            sheet,
            rows=2,
            cols=3,
            names=["blaster_pink", "blaster_blue", "blaster_gold", "blaster_mint", "blaster_lv2_crown", "blaster_lv3_unicorn"],
            max_dim=280,
        )
    elif mode == "sprint1":
        sheet = Path(sys.argv[2])
        slice_grid(
            sheet,
            rows=2,
            cols=3,
            names=[
                "pet_purple_taro",
                "blaster_purple",
                "blaster_mystery_box",
                "overlay_frost_slot",
                "icon_cream_jar",
                "icon_workshop_badge",
            ],
            max_dim=280,
        )
    build_dark_qa_sheet()
