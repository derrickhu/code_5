#!/usr/bin/env python3
"""
Generate 5 color-consistent Lv.2 Twin-Barrel Crown Blasters from blaster_lv2_crown.png!
Selectively hue-shifts ONLY the glossy pink crystal barrel body into each of the 5 gameplay colors
(pink, blue, gold, mint, purple), leaving the golden crown, gold rim, pearls & cream frosting 100% untouched!
Outputs to public/art/ui/blaster_lv2_<color>.png (art_ui subpackage -> 0 KB Main package cost!).
"""
from __future__ import annotations

from pathlib import Path
import colorsys
import numpy as np
from PIL import Image

SRC = Path("/Users/huyi/dk_proj/code_5/public/art/blaster_lv2_crown.png")
OUT_DIR = Path("/Users/huyi/dk_proj/code_5/public/art/ui")
QA_OUT = Path("/Users/huyi/dk_proj/code_5/tools/_qa_5color_crowns.png")

# Target (hue_deg, sat_mul, val_mul, sat_add) tuned to match pet_* & blaster_* exact candy palette!
COLOR_TARGETS: dict[str, tuple[float, float, float, float]] = {
    "pink":   (342.0, 1.38, 0.99, 0.08),  # Vivid strawberry pink (even richer than base!)
    "blue":   (204.0, 1.55, 1.00, 0.14),  # Vivid sky milk-candy blue (pet_blue_bunny)
    "gold":   (46.0,  1.65, 1.05, 0.18),  # Sunny mango-lemon yellow (pet_gold_duck)
    "mint":   (154.0, 1.50, 0.97, 0.13),  # Fresh matcha-mint green (pet_mint_bear)
    "purple": (276.0, 1.48, 0.96, 0.14),  # Vivid taro-grape purple (pet_purple_taro)
}


def recolor_body_keep_gold(im: Image.Image, target_h_deg: float, s_mul: float, v_mul: float, s_add: float) -> Image.Image:
    rgba = np.array(im.convert("RGBA"), dtype=np.float32)
    h_img, w_img, _ = rgba.shape
    out = rgba.copy()

    # Vectorized RGB -> HSV in [0..1]
    r = rgba[:, :, 0] / 255.0
    g = rgba[:, :, 1] / 255.0
    b = rgba[:, :, 2] / 255.0
    a = rgba[:, :, 3]

    cmax = np.maximum(np.maximum(r, g), b)
    cmin = np.minimum(np.minimum(r, g), b)
    delta = cmax - cmin

    hue = np.zeros_like(cmax)
    mask_r = (delta > 1e-5) & (cmax == r)
    mask_g = (delta > 1e-5) & (cmax == g)
    mask_b = (delta > 1e-5) & (cmax == b)
    hue[mask_r] = (60.0 * (((g[mask_r] - b[mask_r]) / delta[mask_r]) % 6.0))
    hue[mask_g] = (60.0 * (((b[mask_g] - r[mask_g]) / delta[mask_g]) + 2.0))
    hue[mask_b] = (60.0 * (((r[mask_b] - g[mask_b]) / delta[mask_b]) + 4.0))
    hue = np.mod(hue, 360.0)

    sat = np.where(cmax > 1e-5, delta / np.maximum(cmax, 1e-5), 0.0)
    val = cmax

    # Identify glossy pink/rose barrel pixels while PROTECTING:
    # - Warm gold crown & gold rims (hue ~24..64 deg with strong yellow/orange cast: g > b + 0.08)
    # - Whipped cream frosting & specular white highlights (very low saturation < 0.09 & high val > 0.85)
    # - Dark chocolate outlines (val < 0.28)
    # Note: In blaster_lv2_crown.png, the pink body has hue in [310..360] or [0..22] and r > g + 0.035!
    is_pink_hue = ((hue >= 300.0) | (hue <= 22.0)) & (r > g + 0.025)
    # Protect the golden crown emblem region in the upper-middle center (y: 0.30..0.55, x: 0.28..0.72) ONLY where it's yellow-gold
    ys = np.linspace(0.0, 1.0, h_img)[:, None]
    xs = np.linspace(0.0, 1.0, w_img)[None, :]
    in_crown_gold = (ys >= 0.28) & (ys <= 0.56) & (xs >= 0.27) & (xs <= 0.73) & (hue >= 18.0) & (hue <= 68.0)
    is_body = (a > 20.0) & is_pink_hue & (~in_crown_gold) & (sat >= 0.08) & (val >= 0.24)

    # Smooth weight for anti-aliased edge transitions
    w_sat = np.clip((sat - 0.07) / 0.14, 0.0, 1.0)
    w_val = np.clip((val - 0.22) / 0.16, 0.0, 1.0)
    # Protect bright specular highlights so glass sheen stays white-ish
    w_spec = np.clip((0.97 - val) / 0.10 + sat * 1.4, 0.0, 1.0)
    weight = np.where(is_body, w_sat * w_val * w_spec, 0.0)

    # Compute shifted RGB for target hue
    th = target_h_deg / 360.0
    ns = np.clip(sat * s_mul + s_add * (1.0 - np.clip((val - 0.85) / 0.15, 0.0, 1.0)), 0.0, 0.92)
    nv = np.clip(val * v_mul, 0.0, 1.0)

    # Vectorized HSV -> RGB
    h6 = th * 6.0
    hi = int(np.floor(h6)) % 6
    f = h6 - np.floor(h6)
    p = nv * (1.0 - ns)
    q = nv * (1.0 - f * ns)
    t = nv * (1.0 - (1.0 - f) * ns)
    if hi == 0:
        nr, ng, nb = nv, t, p
    elif hi == 1:
        nr, ng, nb = q, nv, p
    elif hi == 2:
        nr, ng, nb = p, nv, t
    elif hi == 3:
        nr, ng, nb = p, q, nv
    elif hi == 4:
        nr, ng, nb = t, p, nv
    else:
        nr, ng, nb = nv, p, q

    out[:, :, 0] = np.clip((r * (1.0 - weight) + nr * weight) * 255.0, 0.0, 255.0)
    out[:, :, 1] = np.clip((g * (1.0 - weight) + ng * weight) * 255.0, 0.0, 255.0)
    out[:, :, 2] = np.clip((b * (1.0 - weight) + nb * weight) * 255.0, 0.0, 255.0)

    return Image.fromarray(out.astype(np.uint8))


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    base = Image.open(SRC).convert("RGBA")
    imgs: list[tuple[str, Image.Image]] = []
    total_kb = 0.0
    for cname, params in COLOR_TARGETS.items():
        res = recolor_body_keep_gold(base, *params)
        p = OUT_DIR / f"blaster_lv2_{cname}.png"
        res.save(p, optimize=True)
        kb = p.stat().st_size / 1024.0
        total_kb += kb
        imgs.append((cname, res))
        print(f"Saved {p.name:24s} {res.size[0]}x{res.size[1]}  {kb:5.1f} KB")
    print(f"Total 5-color Lv.2 Crown sprites (art_ui subpkg): {total_kb:.1f} KB")

    qa = Image.new("RGBA", (1100, 360), (54, 22, 40, 255))
    for i, (_, im) in enumerate(imgs):
        disp = im.copy()
        disp.thumbnail((190, 300), Image.Resampling.LANCZOS)
        qa.alpha_composite(disp, (24 + i * 214, 30))
    qa.save(QA_OUT)
    print(f"Saved QA sheet: {QA_OUT}")


if __name__ == "__main__":
    main()
