#!/usr/bin/env python3
"""
Extract crisp halo-free v1.7 hand-painted patisserie icons & Home UI chrome into public/art/ui/ (0 KB Main cost!).
Uses exterior-only flood-fill + anti-aliased RGB edge decontamination so cream/ivory interiors stay 100% solid opaque.
"""
from __future__ import annotations

from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

BRAIN = Path("/Users/huyi/.gemini/antigravity/brain/2250120e-ac74-43a3-9e41-715446842508")
CHROME_SHEET = BRAIN / "patisserie_ui_chrome_sheet_1796486310983.jpg"
ICON_SHEET = BRAIN / "patisserie_ui_icon_sheet_v3_1796486354639.jpg"

OUT_DIR = Path("/Users/huyi/dk_proj/code_5/public/art/ui")
QA_SHEET = Path("/Users/huyi/dk_proj/code_5/tools/_qa_v17_hd_icons_chrome.png")


def cutout_exterior_white(crop: Image.Image, target_w: int | None = None, target_h: int | None = None) -> Image.Image:
    rgb = np.array(crop.convert("RGB"), dtype=np.float32)
    h, w, _ = rgb.shape
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    sat = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    is_bg_cand = (lum > 236.0) & (sat < 22.0)

    # Exterior-only BFS flood fill from all 4 borders (never touches cream interiors!)
    bg = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_bg_cand[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_bg_cand[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and is_bg_cand[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))

    alpha = np.where(bg, 0.0, 255.0).astype(np.float32)

    # Soft anti-aliased edge ring + white-matte RGB decontamination
    for _ in range(2):
        pad_bg = np.pad(bg, 1, mode="constant", constant_values=True)
        adj_bg = (
            pad_bg[:-2, 1:-1] | pad_bg[2:, 1:-1] | pad_bg[1:-1, :-2] | pad_bg[1:-1, 2:]
            | pad_bg[:-2, :-2] | pad_bg[:-2, 2:] | pad_bg[2:, :-2] | pad_bg[2:, 2:]
        )
        edge = (~bg) & adj_bg & (lum > 180.0) & (sat < 55.0)
        if not np.any(edge):
            break
        t = np.clip((248.0 - lum) / 72.0, 0.0, 1.0)
        alpha = np.where(edge, np.minimum(alpha, t * 255.0), alpha)
        bg = bg | (alpha < 14.0)

    # Un-premultiply partial edge pixels against #FFFFFF to kill white halo!
    a01 = np.clip(alpha / 255.0, 0.0, 1.0)
    partial = (a01 > 0.03) & (a01 < 0.98)
    for c in range(3):
        ch = rgb[:, :, c]
        decontam = np.clip((ch - (1.0 - a01) * 255.0) / np.maximum(a01, 0.08), 0.0, 255.0)
        rgb[:, :, c] = np.where(partial, decontam, ch)

    rgba = np.dstack([
        np.clip(rgb, 0, 255).astype(np.uint8),
        np.clip(alpha, 0, 255).astype(np.uint8),
    ])
    im = Image.fromarray(rgba, "RGBA")

    # Tight bounding-box trim with 4px clean transparent margin
    bbox = im.getbbox()
    if bbox:
        pad = 4
        im = im.crop((
            max(0, bbox[0] - pad),
            max(0, bbox[1] - pad),
            min(im.width, bbox[2] + pad),
            min(im.height, bbox[3] + pad),
        ))

    if target_w and target_h:
        im = im.resize((target_w, target_h), Image.Resampling.LANCZOS)
    elif target_w:
        nh = max(1, round(im.height * target_w / im.width))
        im = im.resize((target_w, nh), Image.Resampling.LANCZOS)
    elif target_h:
        nw = max(1, round(im.width * target_h / im.height))
        im = im.resize((nw, target_h), Image.Resampling.LANCZOS)

    # Subtle unsharp on RGB only so icons stay ultra-crisp when downscaled on mobile!
    r, g, b, a = im.split()
    rgb_sharp = Image.merge("RGB", (r, g, b)).filter(ImageFilter.UnsharpMask(radius=0.9, percent=95, threshold=2))
    sr, sg, sb = rgb_sharp.split()
    return Image.merge("RGBA", (sr, sg, sb, a))


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    chrome = Image.open(CHROME_SHEET)
    cw, ch = chrome.size
    icons = Image.open(ICON_SHEET)
    iw, ih = icons.size

    extracted: list[tuple[str, Image.Image]] = []

    # 1. Chrome sheet (2x2)
    chrome_crops = [
        ("ui_home_widget_ribbon_rose.png", (0, 0, cw // 2, ch // 2), 260, None),
        ("ui_home_widget_ribbon_gold.png", (cw // 2, 0, cw, ch // 2), 260, None),
        ("ui_arrow_left.png", (0, ch // 2, cw // 2, ch), 144, 144),
        ("ui_arrow_right.png", (cw // 2, ch // 2, cw, ch), 144, 144),
    ]
    for name, box, tw, th in chrome_crops:
        out = cutout_exterior_white(chrome.crop(box), tw, th)
        out.save(OUT_DIR / name, optimize=True)
        extracted.append((name, out))

    # 2. High-res 3x2 activity icons (320px native crisp art -> saved at 288px max dim, razor-sharp!)
    col_w = iw // 3
    row_h = ih // 2
    icon_crops = [
        ("icon_checkin_hd.png", (0, 0, col_w, row_h)),
        ("icon_cream_jar_hd.png", (col_w, 0, col_w * 2, row_h)),
        ("icon_quest_hd.png", (col_w * 2, 0, iw, row_h)),
        ("icon_gacha_hd.png", (0, row_h, col_w, ih)),
        ("icon_settings_gear_hd.png", (col_w, row_h, col_w * 2, ih)),
        ("icon_challenge_trophy.png", (col_w * 2, row_h, iw, ih)),
    ]
    for name, box in icon_crops:
        raw = cutout_exterior_white(icons.crop(box))
        # Fit squarely inside 288x288 preserving aspect ratio for crisp retina rendering
        scale = min(288.0 / raw.width, 288.0 / raw.height)
        nw, nh = max(1, round(raw.width * scale)), max(1, round(raw.height * scale))
        out = raw.resize((nw, nh), Image.Resampling.LANCZOS)
        out.save(OUT_DIR / name, optimize=True)
        extracted.append((name, out))

    # Print sizes & build dark-plum QA contact sheet
    total_kb = 0.0
    for name, im in extracted:
        kb = (OUT_DIR / name).stat().st_size / 1024.0
        total_kb += kb
        print(f"Saved {name:32s} {im.size[0]:4d}x{im.size[1]:4d}  {kb:6.1f} KB")
    print(f"Total v1.7 hand-painted icons + chrome (art_ui subpkg): {total_kb:.1f} KB")

    qa = Image.new("RGBA", (1120, 740), (64, 24, 46, 255))
    positions = [
        (30, 30), (320, 30), (620, 20), (800, 20),
        (30, 220), (320, 220), (610, 220),
        (30, 480), (320, 480), (610, 480),
    ]
    for (name, im), (px, py) in zip(extracted, positions):
        disp = im.copy()
        disp.thumbnail((240, 220), Image.Resampling.LANCZOS)
        qa.alpha_composite(disp, (px, py))
    qa.save(QA_SHEET)
    print(f"Saved QA sheet: {QA_SHEET}")


if __name__ == "__main__":
    main()
