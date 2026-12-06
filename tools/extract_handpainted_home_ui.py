#!/usr/bin/env python3
"""
Cleanly extract the 5 bespoke hand-painted patisserie Home UI pieces from the two 1024x1024 sheets:
  Sheet 1 (plaques):
    - ui_home_play_btn.png      (600x186) Hero Play CTA (sculpted strawberry-jelly + brushed champagne gold)
    - ui_home_stage_plaque.png  (520x142) Stage Crest Plaque (buttercream porcelain + antique-gold blossom ends)
  Sheet 2 (chrome & dock):
    - ui_home_hud_pill.png      (360x112) Top HUD Resource Pill (brushed gold + vanilla porcelain, 9-slice friendly)
    - ui_home_widget_frame.png  (168x168) Scalloped Porcelain & Rose-Gold Activity Badge Saucer
    - ui_home_dock_bar.png      (1080x236) Carved Rosewood & Cream-Marble Bottom Counter Dock (full-bleed bottom!)

Uses Exterior Flood-Fill White Removal + Edge Anti-Aliasing & Color Decontamination so warm cream interiors
remain 100% opaque while outer edges have zero white halo!
"""
from __future__ import annotations

from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path("/Users/huyi/dk_proj/code_5")
OUT = ROOT / "public" / "art" / "ui"
OUT.mkdir(parents=True, exist_ok=True)

SHEET_PLAQUES = Path(
    "/Users/huyi/.gemini/antigravity/brain/2250120e-ac74-43a3-9e41-715446842508/patisserie_ui_plaques_sheet_v2_1796483805767.jpg"
)
SHEET_CHROME = Path(
    "/Users/huyi/.gemini/antigravity/brain/2250120e-ac74-43a3-9e41-715446842508/patisserie_ui_asset_sheet_1796483784395.jpg"
)


def strip_exterior_white(im_rgb: Image.Image, white_thresh: int = 242, feather_thresh: int = 212) -> Image.Image:
    """
    Flood-fill pure/near-white pixels starting ONLY from the crop perimeter so bright cream interiors
    stay 100% opaque, then smoothly feather & decontaminate the 1-2px outer boundary against white.
    """
    arr = np.array(im_rgb.convert("RGB"), dtype=np.float32)
    h, w, _ = arr.shape
    min_c = arr.min(axis=2)
    sat = arr.max(axis=2) - min_c
    is_bg_cand = (min_c >= white_thresh) & (sat <= 14)

    visited = np.zeros((h, w), dtype=bool)
    q: deque[tuple[int, int]] = deque()

    for x in range(w):
        if is_bg_cand[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if is_bg_cand[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_bg_cand[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if is_bg_cand[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_bg_cand[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    alpha = np.where(visited, 0.0, 255.0).astype(np.float32)

    # Identify 2px exterior fringe adjacent to visited background for crisp halo-free alpha feathering
    bg_mask = visited.copy()
    for _ in range(2):
        padded = np.pad(bg_mask, 1, mode="constant", constant_values=True)
        dilated = (
            padded[:-2, 1:-1]
            | padded[2:, 1:-1]
            | padded[1:-1, :-2]
            | padded[1:-1, 2:]
            | padded[:-2, :-2]
            | padded[:-2, 2:]
            | padded[2:, :-2]
            | padded[2:, 2:]
        )
        fringe = dilated & (~bg_mask)
        # Soft fade only neutral-bright fringe pixels blended with the white canvas
        lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
        fade = np.clip((252.0 - lum) / max(1.0, 252.0 - float(feather_thresh)), 0.0, 1.0)
        soft_fringe = fringe & (lum > feather_thresh) & (sat < 36)
        alpha = np.where(soft_fringe, np.minimum(alpha, fade * 255.0), alpha)
        # Un-premultiply fringe RGB off white background (C_fg = (C - (1-a)*255) / a) to eliminate white ring!
        a01 = np.clip(alpha / 255.0, 0.05, 1.0)[:, :, None]
        decontam = np.clip((arr - (1.0 - a01) * 255.0) / a01, 0.0, 255.0)
        arr = np.where(soft_fringe[:, :, None], decontam, arr)
        bg_mask = bg_mask | (alpha < 12.0)

    rgba = np.dstack([arr, alpha]).astype(np.uint8)
    out = Image.fromarray(rgba, "RGBA")
    bbox = out.getbbox()
    if bbox:
        out = out.crop(bbox)
    return out


def add_subtle_drop_shadow(im: Image.Image, pad: int = 10, dy: int = 5, blur: float = 5.0, opacity: float = 0.26) -> Image.Image:
    w, h = im.size
    canvas = Image.new("RGBA", (w + pad * 2, h + pad * 2), (0, 0, 0, 0))
    a = im.split()[3]
    sh_alpha = a.point(lambda v: int(v * opacity))
    sh = Image.new("RGBA", (w + pad * 2, h + pad * 2), (76, 30, 48, 0))
    sh_a_canvas = Image.new("L", (w + pad * 2, h + pad * 2), 0)
    sh_a_canvas.paste(sh_alpha, (pad, pad + dy))
    sh_a_canvas = sh_a_canvas.filter(ImageFilter.GaussianBlur(radius=blur))
    sh.putalpha(sh_a_canvas)
    canvas = Image.alpha_composite(canvas, sh)
    canvas.paste(im, (pad, pad), im)
    return canvas


def fit_width(im: Image.Image, target_w: int) -> Image.Image:
    w, h = im.size
    target_h = max(1, round(h * (target_w / w)))
    return im.resize((target_w, target_h), Image.Resampling.LANCZOS)


def main() -> None:
    p_im = Image.open(SHEET_PLAQUES).convert("RGB")
    c_im = Image.open(SHEET_CHROME).convert("RGB")
    pw, ph = p_im.size
    cw, ch = c_im.size

    # 1. Hero Play Button (top half of plaques sheet)
    play_raw = strip_exterior_white(p_im.crop((0, 0, pw, int(ph * 0.50))))
    play_out = add_subtle_drop_shadow(fit_width(play_raw, 580), pad=10, dy=6, blur=5.5, opacity=0.30)

    # 2. Stage Crest Plaque (bottom half of plaques sheet)
    stage_raw = strip_exterior_white(p_im.crop((0, int(ph * 0.50), pw, ph)))
    stage_out = add_subtle_drop_shadow(fit_width(stage_raw, 500), pad=8, dy=4, blur=4.0, opacity=0.22)

    # 3. Top HUD Resource Pill (top band of chrome sheet: 0..31%)
    hud_raw = strip_exterior_white(c_im.crop((0, 0, cw, int(ch * 0.31))))
    hud_out = add_subtle_drop_shadow(fit_width(hud_raw, 340), pad=6, dy=4, blur=3.5, opacity=0.22)

    # 4. Scalloped Porcelain Activity Badge Frame (middle band: 31%..68%)
    widget_raw = strip_exterior_white(c_im.crop((0, int(ch * 0.31), cw, int(ch * 0.68))))
    widget_out = add_subtle_drop_shadow(fit_width(widget_raw, 152), pad=6, dy=4, blur=3.5, opacity=0.24)

    # 5. Carved Rosewood & Cream Marble Bottom Counter Bar (bottom band: 68%..100%)
    dock_raw = strip_exterior_white(c_im.crop((0, int(ch * 0.68), cw, ch)))
    # Trim slight left/right edge shadow & bottom foot so carved rosewood + cream marble spans flush edge-to-edge!
    dw, dh = dock_raw.size
    dock_trimmed = dock_raw.crop((18, 0, dw - 18, max(10, dh - 12)))
    dock_scaled = fit_width(dock_trimmed, 1080)
    # Add upward cast shadow above top molding rail only, keeping left/right/bottom flush edge-to-edge!
    sw, sh_h = dock_scaled.size
    dock_canvas = Image.new("RGBA", (sw, sh_h + 18), (0, 0, 0, 0))
    da = dock_scaled.split()[3].point(lambda v: int(v * 0.28))
    sh_a = Image.new("L", (sw, sh_h + 18), 0)
    sh_a.paste(da, (0, 12))
    sh_a = sh_a.filter(ImageFilter.GaussianBlur(radius=6.0))
    sh_rgba = Image.new("RGBA", (sw, sh_h + 18), (68, 26, 42, 0))
    sh_rgba.putalpha(sh_a)
    dock_canvas = Image.alpha_composite(dock_canvas, sh_rgba)
    dock_canvas.paste(dock_scaled, (0, 18), dock_scaled)
    dock_out = dock_canvas

    outputs = {
        "ui_home_play_btn": play_out,
        "ui_home_stage_plaque": stage_out,
        "ui_home_hud_pill": hud_out,
        "ui_home_widget_frame": widget_out,
        "ui_home_dock_bar": dock_out,
    }

    total = 0
    for name, img in outputs.items():
        dst = OUT / f"{name}.png"
        img.save(dst, format="PNG", optimize=True)
        sz = dst.stat().st_size
        total += sz
        print(f"Saved {name}.png ({img.size[0]}x{img.size[1]}): {sz / 1024:.1f} KB")
    print(f"Total 5 hand-painted Home UI assets (art_ui subpkg): {total / 1024:.1f} KB")

    # Visual QA contact sheet on dark plum canvas so any white fringe pops immediately!
    qa = Image.new("RGB", (1120, 740), (54, 34, 48))
    qa.paste(play_out, (30, 30), play_out)
    qa.paste(hud_out, (650, 48), hud_out)
    qa.paste(stage_out, (30, 260), stage_out)
    qa.paste(widget_out, (650, 220), widget_out)
    qa.paste(dock_out.resize((1060, round(dock_out.height * 1060 / dock_out.width)), Image.Resampling.LANCZOS), (30, 460), dock_out.resize((1060, round(dock_out.height * 1060 / dock_out.width)), Image.Resampling.LANCZOS))
    qa_path = ROOT / "tools" / "_qa_handpainted_home_ui.png"
    qa.save(qa_path)
    print(f"Saved QA sheet: {qa_path}")


if __name__ == "__main__":
    main()
