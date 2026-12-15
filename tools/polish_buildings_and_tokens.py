#!/usr/bin/env python3
"""
Idempotent optical clarity & tactile vinyl-toy rim polish for Buildings & Tokens.
Always reads from tmp/art_backup_v104/ (created once on first run) so repeated runs
never double-process or degrade source PNGs.
"""
import os
import shutil
import numpy as np
from PIL import Image, ImageEnhance, ImageFilter, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BACKUP = os.path.join(ROOT, "tmp", "art_backup_v104")
BLD_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Buildings")
TOK_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Tokens")


def ensure_backup(src_dir: str, sub: str):
    dst = os.path.join(BACKUP, sub)
    os.makedirs(dst, exist_ok=True)
    for fn in sorted(os.listdir(src_dir)):
        if not fn.endswith(".png"):
            continue
        bpath = os.path.join(dst, fn)
        if not os.path.exists(bpath):
            shutil.copy2(os.path.join(src_dir, fn), bpath)
    return dst


def add_self_hued_outline(img: Image.Image, radius: float = 3.2, darken: float = 0.28,
                          min_outline_dark: tuple = (24, 18, 16), alpha_boost: float = 0.92) -> Image.Image:
    """
    Add a crisp, soft-antialiased self-hued dark outline around the silhouette (vinyl-toy / Clash craft)
    so buildings & tokens pop sharply at 80-110px on mobile screens with zero white halo.
    """
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3] / 255.0

    # Dilate alpha smoothly via max filter + small gaussian AA
    a_img = Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8), mode="L")
    k = max(3, int(round(radius * 2)) | 1)
    dilated = a_img.filter(ImageFilter.MaxFilter(k)).filter(ImageFilter.GaussianBlur(radius=0.85))
    dil_a = np.array(dilated, dtype=np.float32) / 255.0
    # Tighten outer halo ramp so it's crisp, not fuzzy
    dil_a = np.clip((dil_a - 0.14) / 0.52, 0.0, 1.0) * alpha_boost

    # Sample nearby interior color for self-hued outline (never dull gray or harsh pure black)
    premul = Image.fromarray(np.clip(rgb * alpha[:, :, None], 0, 255).astype(np.uint8), mode="RGB")
    blur_rgb = np.array(premul.filter(ImageFilter.GaussianBlur(radius=radius + 2.0)), dtype=np.float32)
    blur_a = np.array(a_img.filter(ImageFilter.GaussianBlur(radius=radius + 2.0)), dtype=np.float32) / 255.0
    local_rgb = blur_rgb / np.maximum(blur_a[:, :, None], 0.08)
    outline_rgb = np.clip(local_rgb * darken, 0, 255)
    # Mix gently with warm espresso floor so very bright ivory roofs still get crisp dark rim
    floor_rgb = np.array(min_outline_dark, dtype=np.float32)[None, None, :]
    outline_rgb = np.minimum(outline_rgb, np.array([78.0, 62.0, 52.0])) * 0.72 + floor_rgb * 0.28

    # Composite original premultiplied FG over outline BG
    out_a = alpha + dil_a * (1.0 - alpha)
    safe_out_a = np.maximum(out_a, 1e-5)
    out_rgb = (rgb * alpha[:, :, None] + outline_rgb * (dil_a * (1.0 - alpha))[:, :, None]) / safe_out_a[:, :, None]

    res = np.zeros_like(arr, dtype=np.uint8)
    res[:, :, :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[:, :, 3] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(res, mode="RGBA")


def unsharp_rgb_preserve_alpha(img: Image.Image, radius: float = 1.6, percent: int = 125, threshold: int = 2) -> Image.Image:
    rgba = img.convert("RGBA")
    r, g, b, a = rgba.split()
    rgb = Image.merge("RGB", (r, g, b))
    sharp = rgb.filter(ImageFilter.UnsharpMask(radius=radius, percent=percent, threshold=threshold))
    sr, sg, sb = sharp.split()
    return Image.merge("RGBA", (sr, sg, sb, a))


def lift_dark_enemy_building(img: Image.Image, lift_gamma: float = 0.74, shadow_floor: float = 28.0,
                             sat_boost: float = 1.24, warm_shift: tuple = (1.08, 1.02, 0.96)) -> Image.Image:
    """
    Rescue near-black obsidian enemy castles/barracks/mines so their stone battlements,
    crimson banners, and amber molten glow remain razor-clear at 90px mobile scale.
    """
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    rgb = arr[:, :, :3] / 255.0
    a = arr[:, :, 3]

    # Smooth shadow/midtone lift without clipping highlights (lava/flames stay crisp)
    lifted = np.power(np.clip(rgb, 0.0, 1.0), lift_gamma)
    # Lift crushed blacks softly toward warm slate-stone
    lifted = lifted * (1.0 - shadow_floor / 255.0) + (shadow_floor / 255.0)
    # Apply subtle sunlit warm-key balance
    ws = np.array(warm_shift, dtype=np.float32)[None, None, :]
    lifted = np.clip(lifted * ws, 0.0, 1.0)

    # Local highlight pop on crimson/gold details
    res_arr = np.zeros_like(arr, dtype=np.uint8)
    res_arr[:, :, :3] = np.clip(lifted * 255.0, 0, 255).astype(np.uint8)
    res_arr[:, :, 3] = np.clip(a, 0, 255).astype(np.uint8)
    out = Image.fromarray(res_arr, mode="RGBA")

    r, g, b, al = out.split()
    rgb_im = Image.merge("RGB", (r, g, b))
    rgb_im = ImageEnhance.Color(rgb_im).enhance(sat_boost)
    rgb_im = ImageEnhance.Contrast(rgb_im).enhance(1.12)
    r, g, b = rgb_im.split()
    return Image.merge("RGBA", (r, g, b, al))


def polish_building(fn: str, src_path: str, dst_path: str):
    im = Image.open(src_path).convert("RGBA")

    if fn == "bld_enemy_citadel.png":
        im = lift_dark_enemy_building(im, lift_gamma=0.72, shadow_floor=30.0, sat_boost=1.28, warm_shift=(1.10, 1.02, 0.97))
        im = unsharp_rgb_preserve_alpha(im, radius=1.8, percent=145, threshold=2)
        im = add_self_hued_outline(im, radius=3.5, darken=0.25, min_outline_dark=(28, 16, 16), alpha_boost=0.95)
    elif fn == "bld_enemy_barracks.png":
        im = lift_dark_enemy_building(im, lift_gamma=0.76, shadow_floor=24.0, sat_boost=1.26, warm_shift=(1.10, 1.00, 0.96))
        im = unsharp_rgb_preserve_alpha(im, radius=1.8, percent=145, threshold=2)
        im = add_self_hued_outline(im, radius=3.5, darken=0.26, min_outline_dark=(30, 14, 14), alpha_boost=0.95)
    elif fn == "bld_enemy_mine.png":
        # Lift obsidian volcanic rim to warm basalt-bronze while preserving bright molten core
        im = lift_dark_enemy_building(im, lift_gamma=0.78, shadow_floor=24.0, sat_boost=1.20, warm_shift=(1.08, 1.03, 0.96))
        im = unsharp_rgb_preserve_alpha(im, radius=1.7, percent=135, threshold=2)
        im = add_self_hued_outline(im, radius=3.5, darken=0.26, min_outline_dark=(28, 18, 14), alpha_boost=0.95)
    else:
        # Player buildings: sunlit clarity, crisp roof micro-contrast, subtle rich self-hued outline
        r, g, b, a = im.split()
        rgb = Image.merge("RGB", (r, g, b))
        rgb = ImageEnhance.Brightness(rgb).enhance(1.06 if fn == "bld_barracks_heavy.png" else 1.04)
        rgb = ImageEnhance.Contrast(rgb).enhance(1.10)
        rgb = ImageEnhance.Color(rgb).enhance(1.12)
        r, g, b = rgb.split()
        im = Image.merge("RGBA", (r, g, b, a))
        im = unsharp_rgb_preserve_alpha(im, radius=1.6, percent=135, threshold=2)
        im = add_self_hued_outline(im, radius=3.4, darken=0.28, min_outline_dark=(24, 20, 16), alpha_boost=0.94)

    im.save(dst_path, "PNG", optimize=True)


def polish_token(fn: str, src_path: str, dst_path: str):
    im = Image.open(src_path).convert("RGBA")

    # Boost contrast & color richness so tokens read crisply against bright celadon hexes
    r, g, b, a = im.split()
    rgb = Image.merge("RGB", (r, g, b))
    if fn == "tok_mystery.png":
        # Only boost the central gold '?' emblem (strictly inside central bounding box, never the sunlit jade side bevel!)
        arr = np.array(im, dtype=np.float32)
        h, w, _ = arr.shape
        yy, xx = np.mgrid[0:h, 0:w]
        center_roi = (xx > w * 0.30) & (xx < w * 0.66) & (yy > h * 0.14) & (yy < h * 0.58)
        R, G, B, A = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
        is_gold = center_roi & (R - B > 26) & (G - B > 14) & (A > 80)
        # Gently deepen the celadon die stone so it separates crisply from the pale celadon hex tile
        stone = (~is_gold) & (A > 10)
        arr[stone, 0] = np.clip(arr[stone, 0] * 0.80, 0, 255)
        arr[stone, 1] = np.clip(arr[stone, 1] * 0.86, 0, 255)
        arr[stone, 2] = np.clip(arr[stone, 2] * 0.88, 0, 255)
        # Boost gold '?' brilliance & saturation
        arr[is_gold, 0] = np.clip(arr[is_gold, 0] * 1.24 + 26, 0, 255)
        arr[is_gold, 1] = np.clip(arr[is_gold, 1] * 1.16 + 14, 0, 255)
        arr[is_gold, 2] = np.clip(arr[is_gold, 2] * 0.62, 0, 255)
        im = Image.fromarray(arr.astype(np.uint8), mode="RGBA")
        # Clean dark bronze rim strictly around the central '?' glyph
        gold_mask = Image.fromarray((is_gold.astype(np.uint8) * 255), mode="L")
        gold_dil = np.array(gold_mask.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(0.8)), dtype=np.float32) / 255.0
        rim = np.clip(gold_dil - is_gold.astype(np.float32), 0.0, 1.0) * (A > 40) * center_roi
        arr2 = np.array(im, dtype=np.float32)
        arr2[:, :, 0] = arr2[:, :, 0] * (1.0 - rim * 0.62) + 46.0 * (rim * 0.62)
        arr2[:, :, 1] = arr2[:, :, 1] * (1.0 - rim * 0.62) + 32.0 * (rim * 0.62)
        arr2[:, :, 2] = arr2[:, :, 2] * (1.0 - rim * 0.62) + 16.0 * (rim * 0.62)
        im = Image.fromarray(np.clip(arr2, 0, 255).astype(np.uint8), mode="RGBA")
    else:
        rgb = ImageEnhance.Brightness(rgb).enhance(1.05)
        rgb = ImageEnhance.Contrast(rgb).enhance(1.16)
        rgb = ImageEnhance.Color(rgb).enhance(1.22)
        r, g, b = rgb.split()
        im = Image.merge("RGBA", (r, g, b, a))

    im = unsharp_rgb_preserve_alpha(im, radius=1.5, percent=145, threshold=2)
    im = add_self_hued_outline(im, radius=3.8, darken=0.22, min_outline_dark=(22, 24, 22), alpha_boost=0.96)
    im.save(dst_path, "PNG", optimize=True)


def build_contact_sheet(out_path: str):
    items = []
    for fn in sorted(os.listdir(BLD_DIR)):
        if fn.endswith(".png"):
            items.append((fn, os.path.join(BLD_DIR, fn), (195, 114, 96) if "enemy" in fn else (142, 184, 162)))
    for fn in sorted(os.listdir(TOK_DIR)):
        if fn.endswith(".png"):
            items.append((fn, os.path.join(TOK_DIR, fn), (142, 184, 162)))

    cols, cw, ch = 4, 256, 276
    rows = (len(items) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cw, rows * ch), (24, 34, 34))
    draw = ImageDraw.Draw(sheet)
    for idx, (fn, path, bg) in enumerate(items):
        r, c = divmod(idx, cols)
        x0, y0 = c * cw, r * ch
        draw.rectangle([x0 + 4, y0 + 4, x0 + cw - 4, y0 + ch - 26], fill=bg)
        im = Image.open(path).convert("RGBA")
        im.thumbnail((cw - 24, ch - 44), Image.Resampling.LANCZOS)
        ox = x0 + (cw - im.width) // 2
        oy = y0 + 8 + ((ch - 34) - im.height) // 2
        sheet.paste(im, (ox, oy), im)
        draw.text((x0 + 10, y0 + ch - 20), fn, fill=(235, 240, 236))
    sheet.save(out_path, "PNG")


def main():
    bld_bak = ensure_backup(BLD_DIR, "Buildings")
    tok_bak = ensure_backup(TOK_DIR, "Tokens")

    for fn in sorted(os.listdir(bld_bak)):
        if fn.endswith(".png"):
            polish_building(fn, os.path.join(bld_bak, fn), os.path.join(BLD_DIR, fn))
            print(f"  [BLD] polished {fn}")

    for fn in sorted(os.listdir(tok_bak)):
        if fn.endswith(".png"):
            polish_token(fn, os.path.join(tok_bak, fn), os.path.join(TOK_DIR, fn))
            print(f"  [TOK] polished {fn}")

    sheet = os.path.join(ROOT, "tmp", "buildings_tokens_sheet_after.png")
    build_contact_sheet(sheet)
    print(f"Contact sheet saved -> {sheet}")


if __name__ == "__main__":
    main()
