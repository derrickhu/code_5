#!/usr/bin/env python3
"""《三国占城令》v0.3.0 Style A「瓷玉描金 · 紫檀云纹」4× 超采样 9-Slice 商业 UI 套件生成器。
严格遵循工作室 ui-craft-9slice-kit.md 标准：
- 全套 21 件标准美术 UI 皮肤（杜绝任何代码裸画纯色矩形！）
- 4× 超采样绘制 + LANCZOS 抗锯齿降采样 + 精准 9-Slice 安全切边（所有高光/纹理均水平均匀，拉伸零接缝）
- 输出目录：Assets/Resources/Art/UI/
- 同步生成深浅双底目检拼板 /tmp/zcds_ui_kit_qa.jpg
"""
from __future__ import annotations
import math
import pathlib
from PIL import Image, ImageDraw, ImageFilter

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
UI_DIR = ROOT / "Assets" / "Resources" / "Art" / "UI"
UI_DIR.mkdir(parents=True, exist_ok=True)
SS = 4  # 4x supersampling internal canvas
OUT_SCALE = 2  # True 2x Retina output (PPU=200 in ArtImporter.cs -> razor-sharp 1:1 physical pixel edges!)


def lerp_col(c1, c2, t):
    t = max(0.0, min(1.0, t))
    return tuple(int(round(a + (b - a) * t)) for a, b in zip(c1, c2))


def make_vgrad(w, h, stops):
    """Vertical multi-stop gradient RGBA image (horizontally uniform -> 100% seamless 9-slice!)."""
    im = Image.new("RGBA", (1, h))
    px = im.load()
    for y in range(h):
        t = y / max(1, h - 1)
        col = stops[-1][1]
        for i in range(len(stops) - 1):
            t0, c0 = stops[i]
            t1, c1 = stops[i + 1]
            if t0 <= t <= t1:
                u = (t - t0) / max(1e-6, t1 - t0)
                col = lerp_col(c0, c1, u)
                break
        px[0, y] = col
    return im.resize((w, h), Image.Resampling.NEAREST)


def rr_mask(w, h, r, box=None):
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    b = box if box is not None else (0, 0, w - 1, h - 1)
    d.rounded_rectangle(b, radius=r, fill=255)
    return m


def composite_grad(canvas, box, radius, stops):
    w, h = canvas.size
    x0, y0, x1, y1 = box
    bw, bh = max(1, x1 - x0 + 1), max(1, y1 - y0 + 1)
    grad = make_vgrad(bw, bh, stops)
    m = rr_mask(bw, bh, radius)
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    layer.paste(grad, (x0, y0), m)
    return Image.alpha_composite(canvas, layer)


def save_down(im: Image.Image, name: str, w: int, h: int) -> Image.Image:
    out = im.resize((w * OUT_SCALE, h * OUT_SCALE), Image.Resampling.LANCZOS)
    out.save(UI_DIR / f"{name}.png", optimize=True)
    return out


def build_bevel_button(name: str, w: int, h: int, r: int,
                       outline_col, lip_top, lip_bot,
                       face_stops, inner_rim_col, gloss_alpha=68):
    """3D glazed porcelain beveled button (horizontally uniform sheen for seamless 9-slice)."""
    W, H, R = w * SS, h * SS, r * SS
    pad = (2 if h <= 44 else 4) * SS
    lip = (2 if h <= 44 else (6 if h <= 72 else 10)) * SS
    out_w = (2 if h <= 44 else 4) * SS

    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    # Crisp compact drop shadow (prevents hazy airbrush halo around buttons/pills!)
    if h > 44:
        sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        ImageDraw.Draw(sh).rounded_rectangle([pad, pad + 4 * SS, W - pad - 1, H - 2 * SS], radius=R, fill=(6, 10, 10, 118))
        sh = sh.filter(ImageFilter.GaussianBlur(1.7 * SS))
        im = Image.alpha_composite(im, sh)

    # Outer dark glaze border
    im = composite_grad(im, (pad, pad, W - pad - 1, H - pad - 1), R, [(0.0, outline_col), (1.0, outline_col)])
    # 3D bottom thick lip
    im = composite_grad(im, (pad + out_w, pad + out_w, W - pad - out_w - 1, H - pad - out_w - 1), max(4, R - out_w),
                        [(0.0, lip_top), (1.0, lip_bot)])
    # Raised top face
    fx0, fy0 = pad + out_w, pad + out_w
    fx1, fy1 = W - pad - out_w - 1, H - pad - out_w - lip - 1
    fr = max(4, R - out_w)
    im = composite_grad(im, (fx0, fy0, fx1, fy1), fr, face_stops)

    # Top horizontal ceramic glass-varnish sheen (strictly horizontal -> zero 9-slice seam!)
    fh = fy1 - fy0 + 1
    sh_y1 = fy0 + max(2 * SS, int(fh * 0.44))
    if gloss_alpha > 0 and sh_y1 > fy0 + 3 * SS:
        im = composite_grad(im, (fx0 + 3 * SS, fy0 + 2 * SS, fx1 - 3 * SS, sh_y1), max(2, fr - 3 * SS),
                            [(0.0, (255, 252, 236, gloss_alpha)), (0.75, (255, 250, 228, int(gloss_alpha * 0.25))), (1.0, (255, 250, 228, 0))])

    # Crisp fine inner gilded/porcelain rim line + smooth glazed bevel sheen (v0.7.1 ZERO stamped circular rivets!)
    if fy1 - fy0 > 8 * SS:
        rim = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        ImageDraw.Draw(rim).rounded_rectangle([fx0 + 3 * SS, fy0 + 3 * SS, fx1 - 3 * SS, fy1 - 3 * SS],
                                              radius=max(4, fr - 3 * SS), outline=inner_rim_col, width=2 * SS)
        # Subtle warm bottom bevel reflection line for sculpted porcelain depth
        if fy1 - fy0 >= 44 * SS:
            ImageDraw.Draw(rim).line([(fx0 + 18 * SS, fy1 - 5 * SS), (fx1 - 18 * SS, fy1 - 5 * SS)],
                                     fill=(255, 248, 224, 58), width=2 * SS)
        im = Image.alpha_composite(im, rim)

    return save_down(im, name, w, h)


def build_panel_modal(name: str, w: int, h: int, r: int,
                      outer_top, outer_bot, inner_top, inner_bot,
                      gold_hi, gold_lo, draw_corners=True):
    """Double-framed carved rosewood & brushed antique-gold modal/dock panel."""
    W, H, R = w * SS, h * SS, r * SS
    pad = 6 * SS
    frame_t = 12 * SS

    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    # Crisp sculpted ambient shadow (half-radius blur for razor-sharp panel borders!)
    sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle([pad, pad + 4 * SS, W - pad - 1, H - 2 * SS], radius=R, fill=(4, 8, 8, 145))
    sh = sh.filter(ImageFilter.GaussianBlur(2.0 * SS))
    im = Image.alpha_composite(im, sh)

    # Outer dark outline + carved rosewood/bronze lip
    im = composite_grad(im, (pad, pad, W - pad - 1, H - pad - 1), R, [(0.0, (24, 14, 10, 255)), (1.0, (14, 8, 6, 255))])
    im = composite_grad(im, (pad + 3 * SS, pad + 3 * SS, W - pad - 4 * SS, H - pad - 4 * SS), R - 3 * SS,
                        [(0.0, gold_hi), (0.35, gold_lo), (0.7, (146, 108, 46, 255)), (1.0, (98, 70, 28, 255))])

    # Main carved rosewood lacquer frame
    m0 = pad + 8 * SS
    im = composite_grad(im, (m0, m0, W - m0 - 1, H - m0 - 1), R - 8 * SS,
                        [(0.0, outer_top), (0.5, lerp_col(outer_top, outer_bot, 0.45)), (1.0, outer_bot)])

    # Recessed inner well with fine inner gold filigree border
    i0 = pad + frame_t + 6 * SS
    im = composite_grad(im, (i0 - 2 * SS, i0 - 2 * SS, W - i0 + 1 * SS, H - i0 + 1 * SS), R - 14 * SS,
                        [(0.0, (238, 204, 118, 195)), (1.0, (148, 110, 48, 180))])
    im = composite_grad(im, (i0, i0, W - i0 - 1, H - i0 - 1), max(6, R - 16 * SS),
                        [(0.0, inner_top), (0.55, lerp_col(inner_top, inner_bot, 0.5)), (1.0, inner_bot)])

    # Top subtle skylight sheen inside inner well
    im = composite_grad(im, (i0 + 4 * SS, i0 + 2 * SS, W - i0 - 5 * SS, i0 + 26 * SS), max(4, R - 20 * SS),
                        [(0.0, (255, 236, 188, 36)), (1.0, (255, 236, 188, 0))])

    # Four carved Chinese fretwork corner brackets (strictly inside 76px 9-slice corner margins!)
    if draw_corners:
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(ov)
        c_off = i0 + 8 * SS
        arm = 24 * SS
        lw = 3 * SS
        col_g = (232, 194, 106, 220)
        corners = [
            (c_off, c_off, 1, 1),
            (W - 1 - c_off, c_off, -1, 1),
            (c_off, H - 1 - c_off, 1, -1),
            (W - 1 - c_off, H - 1 - c_off, -1, -1),
        ]
        for cx, cy, sx, sy in corners:
            d.line([(cx, cy + sy * arm), (cx, cy), (cx + sx * arm, cy)], fill=col_g, width=lw)
            d.ellipse([cx + sx * 6 * SS - 3 * SS, cy + sy * 6 * SS - 3 * SS,
                       cx + sx * 6 * SS + 3 * SS, cy + sy * 6 * SS + 3 * SS], fill=(248, 218, 134, 240))
        im = Image.alpha_composite(im, ov)

    return save_down(im, name, w, h)


def build_ribbon_banner(name: str, w: int, h: int):
    """Imperial Three Kingdoms folded swallowtail ribbon title banner (border L=156, R=156)."""
    W, H = w * SS, h * SS
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    # Left & Right folded crimson-bronze swallowtail wings (inside 0..140 and w-140..w)
    wing_top = 26 * SS
    wing_bot = H - 14 * SS
    wing_mid = (wing_top + wing_bot) // 2
    l_poly = [(18 * SS, wing_top), (138 * SS, wing_top), (138 * SS, wing_bot), (18 * SS, wing_bot), (52 * SS, wing_mid)]
    r_poly = [(W - 18 * SS, wing_top), (W - 138 * SS, wing_top), (W - 138 * SS, wing_bot), (W - 18 * SS, wing_bot), (W - 52 * SS, wing_mid)]
    d.polygon(l_poly, fill=(138, 42, 30, 255), outline=(44, 16, 12, 255))
    d.polygon(r_poly, fill=(138, 42, 30, 255), outline=(44, 16, 12, 255))

    # Inner gold trim on wings
    d.line([(34 * SS, wing_top + 10 * SS), (126 * SS, wing_top + 10 * SS)], fill=(230, 186, 92, 210), width=3 * SS)
    d.line([(34 * SS, wing_bot - 10 * SS), (126 * SS, wing_bot - 10 * SS)], fill=(230, 186, 92, 210), width=3 * SS)
    d.line([(W - 34 * SS, wing_top + 10 * SS), (W - 126 * SS, wing_top + 10 * SS)], fill=(230, 186, 92, 210), width=3 * SS)
    d.line([(W - 34 * SS, wing_bot - 10 * SS), (W - 126 * SS, wing_bot - 10 * SS)], fill=(230, 186, 92, 210), width=3 * SS)

    # Dark fold triangles under center plaque
    d.polygon([(112 * SS, H - 22 * SS), (144 * SS, H - 22 * SS), (144 * SS, H - 8 * SS)], fill=(58, 18, 12, 255))
    d.polygon([(W - 112 * SS, H - 22 * SS), (W - 144 * SS, H - 22 * SS), (W - 144 * SS, H - 8 * SS)], fill=(58, 18, 12, 255))

    # Central imperial plaque (x = 96 .. W-96, y = 8 .. H-20)
    px0, py0, px1, py1 = 96 * SS, 8 * SS, W - 96 * SS, H - 22 * SS
    im = composite_grad(im, (px0, py0, px1, py1), 24 * SS, [(0.0, (42, 22, 12, 255)), (1.0, (24, 12, 8, 255))])
    im = composite_grad(im, (px0 + 4 * SS, py0 + 4 * SS, px1 - 4 * SS, py1 - 4 * SS), 20 * SS,
                        [(0.0, (248, 216, 124, 255)), (0.5, (206, 158, 66, 255)), (1.0, (144, 102, 36, 255))])
    im = composite_grad(im, (px0 + 10 * SS, py0 + 10 * SS, px1 - 10 * SS, py1 - 10 * SS), 16 * SS,
                        [(0.0, (112, 52, 32, 255)), (0.45, (74, 34, 22, 255)), (1.0, (46, 22, 16, 255))])
    # Horizontal top sheen
    im = composite_grad(im, (px0 + 14 * SS, py0 + 12 * SS, px1 - 14 * SS, py0 + 44 * SS), 12 * SS,
                        [(0.0, (255, 232, 178, 52)), (1.0, (255, 232, 178, 0))])

    # Shoulder gold pearl rivets (strictly inside L/R slice margins!)
    ov = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    od = ImageDraw.Draw(ov)
    my = (py0 + py1) // 2
    for rx in (px0 + 26 * SS, px1 - 26 * SS):
        od.ellipse([rx - 8 * SS, my - 8 * SS, rx + 8 * SS, my + 8 * SS], fill=(246, 210, 114, 255), outline=(72, 42, 14, 255), width=2 * SS)
        od.ellipse([rx - 4 * SS, my - 5 * SS, rx, my - 1 * SS], fill=(255, 250, 226, 230))
    im = Image.alpha_composite(im, ov)
    return save_down(im, name, w, h)


def build_ult_medallion(name: str, size: int, ready: bool):
    """Sculpted circular bronze/gold scalloped Fire Ship ultimate medallion."""
    S = size * SS
    cx, cy = S // 2, S // 2
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # Drop shadow
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([12 * SS, 14 * SS, S - 12 * SS, S - 10 * SS], fill=(8, 10, 10, 150))
    sh = sh.filter(ImageFilter.GaussianBlur(2.4 * SS))
    im = Image.alpha_composite(im, sh)

    # Scalloped bronze/gold lotus gear rim (16 notches)
    rim = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim)
    r_out = int(S * 0.455)
    r_in = int(S * 0.422)
    pts = []
    for i in range(64):
        ang = i * (2 * math.pi / 64)
        rad = r_out if (i % 4 in (0, 1)) else r_in
        pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    ring_col = (242, 194, 72, 255) if ready else (152, 128, 86, 255)
    rd.polygon(pts, fill=ring_col, outline=(42, 22, 12, 255))
    im = Image.alpha_composite(im, rim)

    # Inner metallic bezel ring
    b1 = int(S * 0.415)
    im = composite_grad(im, (cx - b1, cy - b1, cx + b1, cy + b1), b1,
                        [(0.0, (255, 232, 148, 255) if ready else (196, 174, 130, 255)),
                         (0.5, (214, 152, 48, 255) if ready else (126, 106, 76, 255)),
                         (1.0, (132, 74, 20, 255) if ready else (74, 60, 44, 255))])

    # Core enamel medallion face
    b2 = int(S * 0.362)
    face = [(0.0, (238, 108, 42, 255)), (0.55, (192, 54, 24, 255)), (1.0, (124, 26, 14, 255))] if ready \
        else [(0.0, (62, 46, 38, 255)), (0.55, (42, 32, 28, 255)), (1.0, (26, 20, 18, 255))]
    im = composite_grad(im, (cx - b2, cy - b2, cx + b2, cy + b2), b2, face)

    # Top glass dome sheen
    b3 = int(S * 0.30)
    im = composite_grad(im, (cx - b3, cy - b2 + 6 * SS, cx + b3, cy - 2 * SS), b3,
                        [(0.0, (255, 244, 206, 98 if ready else 42)), (1.0, (255, 244, 206, 0))])

    # Fine inner gold ring
    ov = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(ov).ellipse([cx - b2 + 4 * SS, cy - b2 + 4 * SS, cx + b2 - 4 * SS, cy + b2 - 4 * SS],
                               outline=(252, 218, 120, 230 if ready else 120), width=3 * SS)
    im = Image.alpha_composite(im, ov)
    return save_down(im, name, size, size)


def build_close_btn(name: str, size: int):
    S = size * SS
    im = build_ult_medallion(name, size, ready=True)
    # Re-render cleaner crimson ceramic close button with crisp white/gold X
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cx, cy = S // 2, S // 2
    r = int(S * 0.44)
    im = composite_grad(im, (cx - r, cy - r, cx + r, cy + r), r, [(0.0, (54, 18, 14, 255)), (1.0, (34, 10, 8, 255))])
    r2 = int(S * 0.40)
    im = composite_grad(im, (cx - r2, cy - r2, cx + r2, cy + r2), r2, [(0.0, (242, 202, 110, 255)), (1.0, (152, 104, 38, 255))])
    r3 = int(S * 0.34)
    im = composite_grad(im, (cx - r3, cy - r3, cx + r3, cy + r3), r3, [(0.0, (218, 72, 54, 255)), (1.0, (148, 34, 24, 255))])
    d = ImageDraw.Draw(im)
    arm = int(S * 0.16)
    d.line([(cx - arm, cy - arm), (cx + arm, cy + arm)], fill=(255, 246, 224, 255), width=10 * SS)
    d.line([(cx + arm, cy - arm), (cx - arm, cy + arm)], fill=(255, 246, 224, 255), width=10 * SS)
    return save_down(im, name, size, size)


def build_prod_ring(name: str, size: int):
    """Crisp circular white ring for Radial360 production progress indicator around buildings."""
    S = size * SS
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pad = 8 * SS
    d.ellipse([pad, pad, S - pad - 1, S - pad - 1], outline=(255, 255, 255, 255), width=14 * SS)
    return save_down(im, name, size, size)


def build_badge_ring(name: str, size: int):
    """Circular ceramic medallion frame with dark inner well & thick white-tinted rim (tintable by rarity color)."""
    S = size * SS
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cx, cy = S // 2, S // 2
    r_out = int(S * 0.48)
    r_rim = int(S * 0.44)
    r_in = int(S * 0.36)
    im = composite_grad(im, (cx - r_out, cy - r_out, cx + r_out, cy + r_out), r_out,
                        [(0.0, (14, 18, 18, 255)), (1.0, (8, 10, 12, 255))])
    im = composite_grad(im, (cx - r_rim, cy - r_rim, cx + r_rim, cy + r_rim), r_rim,
                        [(0.0, (255, 255, 255, 255)), (0.55, (232, 232, 236, 255)), (1.0, (186, 186, 194, 255))])
    im = composite_grad(im, (cx - r_in, cy - r_in, cx + r_in, cy + r_in), r_in,
                        [(0.0, (36, 48, 46, 248)), (1.0, (18, 26, 26, 252))])
    return save_down(im, name, size, size)


def build_radial_ring_thick(name: str, size: int):
    """Thick high-contrast circular donut ring (white core with subtle bevel, tintable to emerald/gold)."""
    S = size * SS
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pad = 10 * SS
    d.ellipse([pad, pad, S - pad - 1, S - pad - 1], outline=(255, 255, 255, 255), width=20 * SS)
    pad2 = 16 * SS
    d.ellipse([pad2, pad2, S - pad2 - 1, S - pad2 - 1], outline=(255, 255, 255, 255), width=8 * SS)
    return save_down(im, name, size, size)


def build_arrow_nav(name: str, size: int):
    """Carved circular jade-gold arena switcher button with crisp right-pointing chevron (flip X for left)."""
    S = size * SS
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    cx, cy = S // 2, S // 2
    r0 = int(S * 0.46)
    r1 = int(S * 0.42)
    r2 = int(S * 0.35)
    im = composite_grad(im, (cx - r0, cy - r0, cx + r0, cy + r0), r0, [(0.0, (42, 24, 12, 255)), (1.0, (24, 14, 8, 255))])
    im = composite_grad(im, (cx - r1, cy - r1, cx + r1, cy + r1), r1, [(0.0, (252, 222, 126, 255)), (1.0, (176, 122, 38, 255))])
    im = composite_grad(im, (cx - r2, cy - r2, cx + r2, cy + r2), r2, [(0.0, (54, 138, 108, 255)), (1.0, (28, 78, 64, 255))])
    d = ImageDraw.Draw(im)
    pts = [(cx - int(S * 0.08), cy - int(S * 0.16)),
           (cx + int(S * 0.12), cy),
           (cx - int(S * 0.08), cy + int(S * 0.16))]
    d.polygon(pts, fill=(255, 244, 198, 255))
    return save_down(im, name, size, size)


def build_cutin_slash(name: str, w: int, h: int):
    """Dramatic imperial crimson-gold horizontal hero arrival splash ribbon."""
    W, H = w * SS, h * SS
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    # Outer golden slash bars + deep imperial jade-crimson core
    im = composite_grad(im, (0, int(H * 0.10), W, int(H * 0.90)), 0,
                        [(0.0, (186, 46, 30, 246)), (0.48, (132, 28, 24, 250)), (1.0, (78, 16, 18, 246))])
    d = ImageDraw.Draw(im)
    # Top and bottom bright gold trim lines
    d.rectangle([0, int(H * 0.06), W, int(H * 0.14)], fill=(252, 214, 102, 255))
    d.rectangle([0, int(H * 0.86), W, int(H * 0.94)], fill=(246, 192, 74, 255))
    # Subtle diagonal speed lines
    for k in range(0, W, 64 * SS):
        d.polygon([(k, int(H * 0.14)), (k + 26 * SS, int(H * 0.14)), (k - 20 * SS, int(H * 0.86)), (k - 46 * SS, int(H * 0.86))],
                  fill=(255, 224, 130, 28))
    return save_down(im, name, w, h)


def main():
    items = []

    # 1. v0.6.0 皇家翡翠描金琉璃窗格（告别沉闷深褐木板，通透琉璃青碧+亮金包边，对标头部国风商业手游！）
    items.append(("ui_panel_modal", build_panel_modal(
        "ui_panel_modal", 384, 448, 34,
        outer_top=(36, 98, 92, 252), outer_bot=(18, 56, 58, 254),
        inner_top=(24, 62, 66, 250), inner_bot=(14, 38, 44, 252),
        gold_hi=(255, 224, 134, 255), gold_lo=(208, 158, 62, 255), draw_corners=True
    )))
    items.append(("ui_panel_lobby_dock", build_panel_modal(
        "ui_panel_lobby_dock", 448, 256, 30,
        outer_top=(34, 88, 84, 250), outer_bot=(16, 48, 52, 254),
        inner_top=(22, 56, 60, 246), inner_bot=(14, 34, 40, 250),
        gold_hi=(255, 222, 130, 255), gold_lo=(196, 148, 58, 255), draw_corners=True
    )))
    items.append(("ui_hud_topbar", build_panel_modal(
        "ui_hud_topbar", 512, 128, 22,
        outer_top=(32, 84, 82, 248), outer_bot=(16, 46, 50, 252),
        inner_top=(20, 54, 58, 244), inner_bot=(12, 34, 40, 248),
        gold_hi=(255, 224, 132, 255), gold_lo=(198, 150, 58, 255), draw_corners=False
    )))
    items.append(("ui_banner_ribbon", build_ribbon_banner("ui_banner_ribbon", 640, 144)))

    # 2. 4 Tactile 3D Jewel Porcelain Glazed Buttons (brighter specular glass sheen & jewel saturation!)
    items.append(("ui_btn_jade", build_bevel_button(
        "ui_btn_jade", 280, 116, 24,
        outline_col=(10, 52, 38, 255), lip_top=(22, 128, 86, 255), lip_bot=(14, 88, 58, 255),
        face_stops=[(0.0, (82, 234, 162, 255)), (0.48, (42, 186, 124, 255)), (1.0, (24, 142, 94, 255))],
        inner_rim_col=(214, 255, 236, 215), gloss_alpha=102
    )))
    items.append(("ui_btn_gold", build_bevel_button(
        "ui_btn_gold", 280, 116, 24,
        outline_col=(68, 34, 8, 255), lip_top=(196, 118, 20, 255), lip_bot=(138, 76, 10, 255),
        face_stops=[(0.0, (255, 230, 112, 255)), (0.50, (246, 178, 42, 255)), (1.0, (206, 132, 22, 255))],
        inner_rim_col=(255, 250, 208, 230), gloss_alpha=110
    )))
    items.append(("ui_btn_slate", build_bevel_button(
        "ui_btn_slate", 240, 104, 20,
        outline_col=(12, 38, 42, 255), lip_top=(24, 78, 84, 255), lip_bot=(14, 52, 58, 255),
        face_stops=[(0.0, (66, 148, 152, 255)), (0.52, (42, 108, 114, 255)), (1.0, (26, 76, 84, 255))],
        inner_rim_col=(186, 242, 240, 185), gloss_alpha=78
    )))
    items.append(("ui_btn_crimson", build_bevel_button(
        "ui_btn_crimson", 240, 104, 20,
        outline_col=(58, 12, 14, 255), lip_top=(154, 36, 28, 255), lip_bot=(104, 22, 18, 255),
        face_stops=[(0.0, (244, 96, 68, 255)), (0.52, (206, 58, 40, 255)), (1.0, (158, 36, 26, 255))],
        inner_rim_col=(255, 210, 188, 200), gloss_alpha=92
    )))

    # 3. 4 Tactile Cards (Luminous Jade / Royal Teal / Radiant Gold / Crimson)
    def add_ornate_filigree(im: Image.Image, gold_col, corner_size=26, double_frame=False, jewel_glow=False) -> Image.Image:
        """v1.0.7 为高阶品质卡片/卡匣叠加手绘鎏金云纹包角、金属铆钉与内衬星芒质感（告别纯色渐变块！）。"""
        w, h = im.size
        ov = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(ov)
        if jewel_glow:
            # 顶部柔和星芒光晕与斜向光泽带
            cx, cy = w // 2, int(h * 0.28)
            for rad in range(min(w, h) // 2, 8, -10):
                a = int(14 * (1.0 - rad / (min(w, h) * 0.52)))
                if a > 0:
                    d.ellipse([cx - rad, cy - rad, cx + rad, cy + rad], fill=(gold_col[0], gold_col[1], gold_col[2], a))
        m = 10
        if double_frame:
            d.rounded_rectangle([m, m, w - 1 - m, h - 1 - m], radius=16, outline=(gold_col[0], gold_col[1], gold_col[2], 215), width=3)
            d.rounded_rectangle([m + 5, m + 5, w - 6 - m, h - 6 - m], radius=12, outline=(gold_col[0], gold_col[1], gold_col[2], 125), width=1)
        # 四角雕花包角与铆钉
        c = corner_size
        corners = [
            (m + 2, m + 2, 1, 1),
            (w - 1 - m - 2, m + 2, -1, 1),
            (m + 2, h - 1 - m - 2, 1, -1),
            (w - 1 - m - 2, h - 1 - m - 2, -1, -1),
        ]
        for x0, y0, sx, sy in corners:
            d.line([(x0, y0 + sy * c), (x0, y0), (x0 + sx * c, y0)], fill=gold_col, width=4)
            d.line([(x0 + sx * 6, y0 + sy * (c - 6)), (x0 + sx * 6, y0 + sy * 6), (x0 + sx * (c - 6), y0 + sy * 6)],
                   fill=(gold_col[0], gold_col[1], gold_col[2], 185), width=2)
            # 角落鎏金铆钉珠
            rx, ry = x0 + sx * 8, y0 + sy * 8
            d.ellipse([rx - 3, ry - 3, rx + 3, ry + 3], fill=(255, 248, 212, 245), outline=(92, 54, 14, 220))
        # 顶边中点小菱形纹章
        mx = w // 2
        d.polygon([(mx, m - 2), (mx + 7, m + 4), (mx, m + 10), (mx - 7, m + 4)], fill=(255, 242, 180, 235), outline=(88, 50, 12, 220))
        return Image.alpha_composite(im, ov)

    items.append(("ui_card_jade", add_ornate_filigree(build_bevel_button(
        "ui_card_jade", 288, 168, 22,
        outline_col=(12, 52, 42, 255), lip_top=(22, 86, 70, 255), lip_bot=(14, 60, 48, 255),
        face_stops=[(0.0, (54, 142, 118, 250)), (0.55, (36, 104, 88, 250)), (1.0, (24, 76, 66, 252))],
        inner_rim_col=(166, 248, 212, 220), gloss_alpha=56
    ), (162, 238, 204, 200), corner_size=18, double_frame=False, jewel_glow=False)))
    items.append(("ui_card_mahogany", build_bevel_button(
        "ui_card_mahogany", 288, 168, 22,
        outline_col=(14, 34, 40, 255), lip_top=(26, 58, 66, 255), lip_bot=(18, 40, 46, 255),
        face_stops=[(0.0, (44, 88, 96, 250)), (0.55, (30, 64, 72, 250)), (1.0, (20, 46, 54, 252))],
        inner_rim_col=(172, 226, 224, 185), gloss_alpha=46
    )))
    items.append(("ui_card_gold", add_ornate_filigree(build_bevel_button(
        "ui_card_gold", 288, 168, 22,
        outline_col=(56, 30, 8, 255), lip_top=(128, 78, 22, 255), lip_bot=(88, 50, 14, 255),
        face_stops=[(0.0, (164, 108, 38, 252)), (0.55, (118, 72, 24, 252)), (1.0, (82, 48, 16, 254))],
        inner_rim_col=(255, 228, 132, 240), gloss_alpha=68
    ), (255, 226, 132, 240), corner_size=24, double_frame=True, jewel_glow=True)))
    items.append(("ui_card_crimson", build_bevel_button(
        "ui_card_crimson", 288, 168, 22,
        outline_col=(54, 14, 14, 255), lip_top=(92, 26, 22, 255), lip_bot=(62, 16, 14, 255),
        face_stops=[(0.0, (142, 48, 38, 252)), (0.55, (106, 34, 28, 252)), (1.0, (76, 24, 20, 254))],
        inner_rim_col=(252, 148, 122, 220), gloss_alpha=54
    )))

    # 4. Gold Purse Pill, Status Tag Pill & Recessed Progress Bars
    items.append(("ui_pill_gold", build_bevel_button(
        "ui_pill_gold", 280, 108, 22,
        outline_col=(16, 42, 42, 255), lip_top=(34, 86, 84, 255), lip_bot=(20, 56, 58, 255),
        face_stops=[(0.0, (44, 96, 94, 252)), (0.55, (28, 66, 68, 252)), (1.0, (18, 46, 50, 254))],
        inner_rim_col=(255, 224, 124, 245), gloss_alpha=62
    )))
    items.append(("ui_pill_tag", build_bevel_button(
        "ui_pill_tag", 220, 68, 28,
        outline_col=(14, 34, 32, 255), lip_top=(22, 54, 50, 255), lip_bot=(14, 38, 36, 255),
        face_stops=[(0.0, (42, 86, 78, 240)), (1.0, (24, 56, 52, 244))],
        inner_rim_col=(168, 220, 202, 175), gloss_alpha=36
    )))
    items.append(("ui_bar_track", build_bevel_button(
        "ui_bar_track", 256, 36, 16,
        outline_col=(18, 14, 12, 255), lip_top=(28, 22, 18, 255), lip_bot=(24, 18, 14, 255),
        face_stops=[(0.0, (26, 20, 16, 255)), (1.0, (44, 34, 26, 255))],
        inner_rim_col=(136, 108, 66, 140), gloss_alpha=0
    )))
    items.append(("ui_bar_fill_jade", build_bevel_button(
        "ui_bar_fill_jade", 256, 32, 14,
        outline_col=(16, 64, 44, 255), lip_top=(26, 122, 80, 255), lip_bot=(20, 92, 60, 255),
        face_stops=[(0.0, (98, 236, 168, 255)), (0.5, (48, 192, 124, 255)), (1.0, (32, 148, 94, 255))],
        inner_rim_col=(214, 255, 234, 180), gloss_alpha=90
    )))
    items.append(("ui_bar_fill_crimson", build_bevel_button(
        "ui_bar_fill_crimson", 256, 32, 14,
        outline_col=(68, 18, 14, 255), lip_top=(148, 42, 30, 255), lip_bot=(108, 26, 18, 255),
        face_stops=[(0.0, (246, 114, 82, 255)), (0.5, (214, 68, 48, 255)), (1.0, (166, 42, 30, 255))],
        inner_rim_col=(255, 206, 186, 175), gloss_alpha=82
    )))

    # 5. Medallions, Close Button & Circular Production Ring
    items.append(("ui_ult_medallion", build_ult_medallion("ui_ult_medallion", 224, ready=False)))
    items.append(("ui_ult_medallion_ready", build_ult_medallion("ui_ult_medallion_ready", 224, ready=True)))
    items.append(("ui_btn_close", build_close_btn("ui_btn_close", 112)))
    items.append(("ui_prod_ring", build_prod_ring("ui_prod_ring", 128)))

    # 6. v1.0.7 Flagship Ornate Rarity Cards (雕花包角 + 品质星芒 + 贵气阶梯拉满！)
    items.append(("ui_card_rare", add_ornate_filigree(build_bevel_button(
        "ui_card_rare", 288, 168, 22,
        outline_col=(14, 34, 62, 255), lip_top=(24, 72, 128, 255), lip_bot=(16, 48, 92, 255),
        face_stops=[(0.0, (54, 134, 198, 252)), (0.55, (32, 86, 146, 252)), (1.0, (20, 56, 104, 254))],
        inner_rim_col=(148, 228, 255, 230), gloss_alpha=58
    ), (166, 232, 255, 220), corner_size=20, double_frame=False, jewel_glow=True)))
    items.append(("ui_card_epic", add_ornate_filigree(build_bevel_button(
        "ui_card_epic", 288, 168, 22,
        outline_col=(44, 14, 68, 255), lip_top=(106, 38, 152, 255), lip_bot=(66, 22, 102, 255),
        face_stops=[(0.0, (138, 60, 194, 252)), (0.55, (88, 34, 134, 252)), (1.0, (54, 18, 88, 254))],
        inner_rim_col=(244, 186, 255, 238), gloss_alpha=68
    ), (244, 194, 255, 240), corner_size=24, double_frame=True, jewel_glow=True)))
    items.append(("ui_card_legend", add_ornate_filigree(build_bevel_button(
        "ui_card_legend", 288, 168, 22,
        outline_col=(72, 32, 6, 255), lip_top=(196, 114, 20, 255), lip_bot=(132, 68, 12, 255),
        face_stops=[(0.0, (252, 192, 62, 254)), (0.52, (202, 124, 26, 254)), (1.0, (134, 72, 14, 254))],
        inner_rim_col=(255, 248, 194, 250), gloss_alpha=84
    ), (255, 242, 168, 255), corner_size=28, double_frame=True, jewel_glow=True)))
    items.append(("ui_tab_bar", build_panel_modal(
        "ui_tab_bar", 512, 144, 20,
        outer_top=(32, 82, 82, 252), outer_bot=(16, 44, 48, 255),
        inner_top=(20, 52, 56, 250), inner_bot=(12, 32, 38, 254),
        gold_hi=(255, 224, 130, 255), gold_lo=(196, 148, 58, 255), draw_corners=False
    )))
    items.append(("ui_tab_active", build_bevel_button(
        "ui_tab_active", 220, 148, 24,
        outline_col=(18, 52, 40, 255), lip_top=(32, 126, 86, 255), lip_bot=(20, 82, 56, 255),
        face_stops=[(0.0, (82, 214, 152, 255)), (0.55, (42, 154, 106, 255)), (1.0, (26, 104, 72, 255))],
        inner_rim_col=(252, 224, 132, 235), gloss_alpha=68
    )))
    items.append(("ui_badge_ring", build_badge_ring("ui_badge_ring", 128)))
    items.append(("ui_radial_ring", build_radial_ring_thick("ui_radial_ring", 128)))
    items.append(("ui_arrow_nav", build_arrow_nav("ui_arrow_nav", 112)))
    items.append(("ui_cutin_slash", build_cutin_slash("ui_cutin_slash", 512, 128)))

    # 7. v0.7.0 Sunlit Warm-Ivory Parchment Inner Showcase Panels & Sculpted HUD Icon Button Chrome!
    items.append(("ui_panel_parchment_inner", build_panel_modal(
        "ui_panel_parchment_inner", 384, 320, 26,
        outer_top=(232, 198, 126, 255), outer_bot=(188, 146, 76, 255),
        inner_top=(252, 246, 232, 255), inner_bot=(239, 228, 202, 255),
        gold_hi=(255, 238, 178, 255), gold_lo=(196, 152, 74, 255), draw_corners=False
    )))
    items.append(("ui_card_stat_ivory", build_bevel_button(
        "ui_card_stat_ivory", 288, 96, 18,
        outline_col=(156, 124, 72, 235), lip_top=(220, 204, 170, 255), lip_bot=(196, 176, 138, 255),
        face_stops=[(0.0, (255, 252, 244, 255)), (0.65, (246, 238, 218, 255)), (1.0, (234, 222, 194, 255))],
        inner_rim_col=(255, 255, 250, 225), gloss_alpha=32
    )))
    items.append(("ui_btn_hud_circle", build_bevel_button(
        "ui_btn_hud_circle", 112, 112, 28,
        outline_col=(14, 38, 42, 255), lip_top=(186, 142, 56, 255), lip_bot=(124, 88, 30, 255),
        face_stops=[(0.0, (54, 126, 124, 252)), (0.52, (30, 82, 86, 252)), (1.0, (18, 54, 60, 254))],
        inner_rim_col=(252, 222, 128, 235), gloss_alpha=86
    )))

    # Ceremonial Jade-Gold Power Surge Crest Ribbon (replaces button-reused PowerSurgeBanner!)
    def build_power_surge_ribbon(name: str, w: int, h: int):
        W, H = w * SS, h * SS
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        # Tapered imperial swallowtail ends on left & right (inside 96px margins)
        cy = H // 2
        l_tail = [(8 * SS, 18 * SS), (82 * SS, 18 * SS), (82 * SS, H - 18 * SS), (8 * SS, H - 18 * SS), (32 * SS, cy)]
        r_tail = [(W - 8 * SS, 18 * SS), (W - 82 * SS, 18 * SS), (W - 82 * SS, H - 18 * SS), (W - 8 * SS, H - 18 * SS), (W - 32 * SS, cy)]
        d.polygon(l_tail, fill=(196, 134, 34, 255), outline=(66, 36, 10, 255))
        d.polygon(r_tail, fill=(196, 134, 34, 255), outline=(66, 36, 10, 255))
        # Central dark emerald-obsidian plaque framed in luminous royal gold
        px0, py0, px1, py1 = 56 * SS, 6 * SS, W - 56 * SS, H - 6 * SS
        im = composite_grad(im, (px0, py0, px1, py1), 22 * SS, [(0.0, (54, 28, 8, 255)), (1.0, (32, 16, 6, 255))])
        im = composite_grad(im, (px0 + 4 * SS, py0 + 4 * SS, px1 - 4 * SS, py1 - 4 * SS), 18 * SS,
                            [(0.0, (255, 234, 146, 255)), (0.5, (222, 166, 56, 255)), (1.0, (156, 104, 26, 255))])
        im = composite_grad(im, (px0 + 9 * SS, py0 + 9 * SS, px1 - 9 * SS, py1 - 9 * SS), 14 * SS,
                            [(0.0, (32, 92, 82, 252)), (0.52, (18, 60, 58, 254)), (1.0, (12, 40, 42, 255))])
        im = composite_grad(im, (px0 + 12 * SS, py0 + 10 * SS, px1 - 12 * SS, cy), 10 * SS,
                            [(0.0, (255, 244, 198, 56)), (1.0, (255, 244, 198, 0))])
        # Diamond gold flourishes inside left/right 96px slice margins
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        od = ImageDraw.Draw(ov)
        for dx_c in (px0 + 24 * SS, px1 - 24 * SS):
            od.polygon([(dx_c, cy - 10 * SS), (dx_c + 10 * SS, cy), (dx_c, cy + 10 * SS), (dx_c - 10 * SS, cy)],
                       fill=(255, 224, 120, 255), outline=(88, 50, 12, 255))
        im = Image.alpha_composite(im, ov)
        return save_down(im, name, w, h)

    # Bright Glowing Crimson Notification Gem (fixes dim dark bottom nav dots!)
    def build_notif_dot(name: str, size: int):
        S = size * SS
        cx, cy = S // 2, S // 2
        im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        r0, r1, r2 = int(S * 0.46), int(S * 0.40), int(S * 0.34)
        im = composite_grad(im, (cx - r0, cy - r0, cx + r0, cy + r0), r0, [(0.0, (82, 12, 12, 255)), (1.0, (48, 6, 8, 255))])
        im = composite_grad(im, (cx - r1, cy - r1, cx + r1, cy + r1), r1, [(0.0, (255, 226, 152, 255)), (1.0, (216, 146, 56, 255))])
        im = composite_grad(im, (cx - r2, cy - r2, cx + r2, cy + r2), r2, [(0.0, (255, 108, 86, 255)), (0.55, (238, 46, 36, 255)), (1.0, (176, 22, 20, 255))])
        return save_down(im, name, size, size)

    items.append(("ui_banner_power_surge", build_power_surge_ribbon("ui_banner_power_surge", 512, 92)))
    items.append(("ui_notif_dot", build_notif_dot("ui_notif_dot", 48)))

    # Refresh Lobby Hex Backdrop with luminous imperial celadon radial glow behind Arena Island!
    lw, lh = 1080, 1920
    lbg = Image.new("RGBA", (lw, lh), (16, 46, 48, 255))
    import numpy as np
    yy, xx = np.mgrid[0:lh, 0:lw].astype(np.float32)
    dx = (xx - lw * 0.5) / (lw * 0.62)
    dy = (yy - lh * 0.41) / (lh * 0.34)
    dist = np.sqrt(dx * dx + dy * dy)
    glow = np.clip(1.0 - dist, 0.0, 1.0) ** 1.65
    vgrad = yy / lh
    r = np.clip(14 + 36 * glow + 18 * (1 - vgrad) + 28 * (glow ** 2.6), 0, 255)
    g = np.clip(48 + 92 * glow + 26 * (1 - vgrad) + 34 * (glow ** 2.2), 0, 255)
    b = np.clip(52 + 78 * glow + 22 * (1 - vgrad) + 12 * (glow ** 2.2), 0, 255)
    arr = np.stack([r, g, b, np.full_like(r, 255)], axis=-1).astype(np.uint8)
    lbg = Image.fromarray(arr, "RGBA")
    # Subtle royal porcelain hexagonal lattice lines
    hex_ov = Image.new("RGBA", (lw, lh), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hex_ov)
    rad = 58
    dx_h = rad * math.sqrt(3)
    dy_h = rad * 1.5
    for row in range(-1, int(lh / dy_h) + 2):
        for col in range(-1, int(lw / dx_h) + 2):
            cx = col * dx_h + (dx_h * 0.5 if row % 2 else 0)
            cy = row * dy_h
            pts = [(cx + rad * math.sin(math.pi / 3 * k), cy + rad * math.cos(math.pi / 3 * k)) for k in range(6)]
            hd.polygon(pts, outline=(196, 236, 214, 30))
    lbg = Image.alpha_composite(lbg, hex_ov).convert("RGB")
    lbg.save(UI_DIR / "ui_lobby_hex_bg.png", optimize=True)

    # Build QA contact sheet
    total_kb = sum((UI_DIR / f"{n}.png").stat().st_size for n, _ in items) // 1024
    cols = 4
    cw, ch = 320, 185
    rows = math.ceil(len(items) / cols)
    qa = Image.new("RGB", (cols * cw + 24, rows * ch + 56), (26, 40, 38))
    dr = ImageDraw.Draw(qa)
    dr.text((16, 14), f"Style A 9-Slice Commercial UI Kit ({len(items)} pcs, {total_kb} KB total)", fill=(246, 212, 112))
    for i, (n, im) in enumerate(items):
        r, c = divmod(i, cols)
        x0, y0 = 12 + c * cw, 48 + r * ch
        bg = (42, 62, 58) if (r + c) % 2 == 0 else (124, 154, 142)
        dr.rectangle([x0 + 4, y0 + 4, x0 + cw - 8, y0 + ch - 28], fill=bg)
        sc = min((cw - 24) / im.width, (ch - 44) / im.height, 1.0)
        nw, nh = max(1, int(im.width * sc)), max(1, int(im.height * sc))
        sm = im.resize((nw, nh), Image.Resampling.LANCZOS)
        qa.paste(sm, (x0 + (cw - nw) // 2, y0 + 8 + (ch - 40 - nh) // 2), sm)
        dr.text((x0 + 8, y0 + ch - 24), f"{n} ({im.width}x{im.height})", fill=(235, 240, 232))
    qa.save("/tmp/zcds_ui_kit_qa.jpg", quality=92)
    print(f"[DONE] Built {len(items)} Style A 9-slice UI assets ({total_kb} KB) -> {UI_DIR}")


if __name__ == "__main__":
    main()
