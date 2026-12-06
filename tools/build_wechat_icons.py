#!/usr/bin/env python3
"""
《奶油泡泡屋》(code_5) 微信小游戏官方注册图标生成器（Style B1 真实实机高精资产合成）
输出位置: /Users/huyi/dk_proj/code_5/docs/storefront/
  - icon_A_squishy_cat_512.png        (方案A 推荐：清透薄荷底 × 闪粉捏捏猫 + 彩色泡泡)
  - icon_B_macaron_cat_512.png        (方案B 甜品屋主标：蜜桃奶油射线底 × 马卡龙闪粉猫)
  - icon_C_unicorn_bubble_512.png     (方案C 核心玩法：星梦紫蓝底 × 独角兽泡泡机 × 泡泡小奶猫)
  - icon_wechat_preview_sheet.png     (微信真实尺寸对比板：512px 原图 / 120px 圆角方 / 64px 圆形 / 48px 最近使用)
全部严格遵守微信小游戏图标规格：1:1 满画幅（无内嵌圆角白边）、无文字/无水印、<= 2MB、小图 48px 强辨识度。
"""
from __future__ import annotations

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

ROOT = Path("/Users/huyi/dk_proj/code_5")
ART = ROOT / "public" / "art"
OUT = ROOT / "docs" / "storefront"
OUT.mkdir(parents=True, exist_ok=True)


def make_radial_sunburst(
    size: int,
    inner_rgb: tuple[int, int, int],
    outer_rgb: tuple[int, int, int],
    ray_rgb: tuple[int, int, int],
    ray_count: int = 16,
    ray_alpha: float = 0.24,
    center: tuple[float, float] = (0.5, 0.48),
) -> Image.Image:
    """Smooth radial gradient + soft patisserie sunburst rays + subtle corner vignette."""
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / float(size)
    dx = x - center[0]
    dy = y - center[1]
    r = np.sqrt(dx * dx + dy * dy)
    t = np.clip(r / 0.78, 0.0, 1.0)
    t_smooth = t * t * (3.0 - 2.0 * t)

    base = np.zeros((size, size, 3), dtype=np.float32)
    for c in range(3):
        base[:, :, c] = inner_rgb[c] * (1.0 - t_smooth) + outer_rgb[c] * t_smooth

    # Soft sinusoidal candy sunburst rays
    angle = np.arctan2(dy, dx)
    rays = 0.5 + 0.5 * np.cos(angle * ray_count)
    rays = np.power(rays, 2.2) * np.clip(1.0 - r * 0.55, 0.25, 1.0) * ray_alpha
    for c in range(3):
        base[:, :, c] = base[:, :, c] * (1.0 - rays) + ray_rgb[c] * rays

    # Soft central luminous bloom
    bloom = np.exp(-(r * r) / (2.0 * 0.28 * 0.28)) * 0.32
    base = np.clip(base + bloom[:, :, None] * 255.0, 0, 255)

    # Very subtle rim depth so icon pops even on pure white WeChat feed
    edge = np.clip((np.maximum(np.abs(x - 0.5), np.abs(y - 0.5)) - 0.36) / 0.14, 0.0, 1.0)
    edge_darken = 1.0 - edge * edge * 0.12
    base = np.clip(base * edge_darken[:, :, None], 0, 255)

    rgb = Image.fromarray(base.astype(np.uint8), mode="RGB").convert("RGBA")
    return rgb


def draw_bokeh(canvas: Image.Image, dots: list[tuple[float, float, float, tuple[int, int, int, int]]]) -> None:
    s = canvas.width
    layer = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for cx, cy, rad, col in dots:
        x0, y0 = (cx - rad) * s, (cy - rad) * s
        x1, y1 = (cx + rad) * s, (cy + rad) * s
        d.ellipse([x0, y0, x1, y1], fill=col)
    layer = layer.filter(ImageFilter.GaussianBlur(radius=s * 0.008))
    canvas.alpha_composite(layer)


def draw_iridescent_bubble(canvas: Image.Image, cx_f: float, cy_f: float, r_f: float) -> None:
    """Hand-crafted optical glossy rainbow soap bubble with specular highlights."""
    s = canvas.width
    r = max(12, int(round(r_f * s)))
    cx = int(round(cx_f * s))
    cy = int(round(cy_f * s))
    pad = int(r * 1.4)
    sz = pad * 2
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) - pad
    dist = np.sqrt(xx * xx + yy * yy) / float(r)
    ang = np.arctan2(yy, xx)

    rgba = np.zeros((sz, sz, 4), dtype=np.float32)
    inside = dist <= 1.0
    # Iridescent Fresnel rim
    fresnel = np.where(inside, np.power(np.clip(dist, 0.0, 1.0), 2.4), 0.0)
    rim_ring = np.where(inside, np.exp(-np.power((dist - 0.91) / 0.09, 2.0)), 0.0)

    # Pastel rainbow hue around circumference
    r_col = 200.0 + 55.0 * np.cos(ang + 0.5)
    g_col = 205.0 + 50.0 * np.cos(ang - 1.6)
    b_col = 220.0 + 35.0 * np.cos(ang + 2.6)

    # Subtle translucent milky-rainbow interior
    rgba[:, :, 0] = np.where(inside, 255.0 * (1.0 - fresnel * 0.35) + r_col * fresnel * 0.35, 0)
    rgba[:, :, 1] = np.where(inside, 255.0 * (1.0 - fresnel * 0.35) + g_col * fresnel * 0.35, 0)
    rgba[:, :, 2] = np.where(inside, 255.0 * (1.0 - fresnel * 0.35) + b_col * fresnel * 0.35, 0)
    alpha = np.where(inside, 36.0 + fresnel * 118.0 + rim_ring * 105.0, 0.0)

    # Crisp specular highlight top-left
    hx1 = (xx + r * 0.36) / (r * 0.26)
    hy1 = (yy + r * 0.38) / (r * 0.16)
    # Rotate highlight 35 deg
    ca, sa = math.cos(0.6), math.sin(0.6)
    rx1 = hx1 * ca - hy1 * sa
    ry1 = hx1 * sa + hy1 * ca
    spec1 = np.exp(-(rx1 * rx1 + ry1 * ry1) * 1.4) * np.where(inside, 1.0, 0.0)

    # Small secondary specular dot
    hx2 = (xx + r * 0.12) / (r * 0.11)
    hy2 = (yy + r * 0.56) / (r * 0.11)
    spec2 = np.exp(-(hx2 * hx2 + hy2 * hy2) * 1.8) * np.where(inside, 1.0, 0.0)

    # Warm bounce glow bottom-right
    bx = (xx - r * 0.34) / (r * 0.35)
    by = (yy - r * 0.36) / (r * 0.25)
    bounce = np.exp(-(bx * bx + by * by) * 1.3) * np.where(inside, 0.55, 0.0)

    spec = np.clip(spec1 * 0.95 + spec2 * 0.85, 0.0, 1.0)
    rgba[:, :, 0] = np.clip(rgba[:, :, 0] * (1.0 - spec) + 255.0 * spec + bounce * 60.0, 0, 255)
    rgba[:, :, 1] = np.clip(rgba[:, :, 1] * (1.0 - spec) + 255.0 * spec + bounce * 40.0, 0, 255)
    rgba[:, :, 2] = np.clip(rgba[:, :, 2] * (1.0 - spec) + 255.0 * spec + bounce * 70.0, 0, 255)
    alpha = np.clip(alpha + spec * 230.0 + bounce * 80.0, 0, 255)
    # Smooth anti-aliased outer edge
    aa = np.clip((1.015 - dist) / 0.035, 0.0, 1.0)
    rgba[:, :, 3] = alpha * aa

    bub = Image.fromarray(rgba.astype(np.uint8), mode="RGBA")
    canvas.alpha_composite(bub, (cx - pad, cy - pad))


def draw_sparkle(canvas: Image.Image, cx_f: float, cy_f: float, r_f: float, color=(255, 248, 210)) -> None:
    """Crisp 4-point diamond star sparkle with golden glow."""
    s = canvas.width
    cx, cy = cx_f * s, cy_f * s
    r = r_f * s
    glow = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    dg = ImageDraw.Draw(glow)
    dg.ellipse([cx - r * 0.65, cy - r * 0.65, cx + r * 0.65, cy + r * 0.65], fill=(*color, 130))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=max(2.0, r * 0.35)))
    canvas.alpha_composite(glow)

    star = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ds = ImageDraw.Draw(star)
    w = r * 0.24
    pts = [
        (cx, cy - r),
        (cx + w, cy - w),
        (cx + r, cy),
        (cx + w, cy + w),
        (cx, cy + r),
        (cx - w, cy + w),
        (cx - r, cy),
        (cx - w, cy - w),
    ]
    ds.polygon(pts, fill=(255, 255, 255, 250))
    ds.ellipse([cx - w * 0.7, cy - w * 0.7, cx + w * 0.7, cy + w * 0.7], fill=(255, 255, 255, 255))
    canvas.alpha_composite(star)


def load_sprite(name: str, target_max: int, rotate_deg: float = 0.0, sat: float = 1.08, sharp: float = 1.15) -> Image.Image:
    im = Image.open(ART / name).convert("RGBA")
    bbox = im.getbbox()
    if bbox:
        im = im.crop(bbox)
    w, h = im.size
    scale = target_max / float(max(w, h))
    nw, nh = max(1, int(round(w * scale))), max(1, int(round(h * scale)))
    im = im.resize((nw, nh), Image.Resampling.LANCZOS)
    if sat != 1.0:
        rgb = ImageEnhance.Color(im.convert("RGB")).enhance(sat)
        rgb = ImageEnhance.Contrast(rgb).enhance(1.04)
        im = Image.merge("RGBA", (*rgb.split(), im.split()[3]))
    if sharp > 1.0:
        rgb = im.convert("RGB").filter(ImageFilter.UnsharpMask(radius=1.4, percent=int((sharp - 1.0) * 180), threshold=3))
        im = Image.merge("RGBA", (*rgb.split(), im.split()[3]))
    if abs(rotate_deg) > 0.1:
        im = im.rotate(rotate_deg, resample=Image.Resampling.BICUBIC, expand=True)
    return im


def paste_with_sticker_shadow(
    canvas: Image.Image,
    sprite: Image.Image,
    cx_f: float,
    cy_f: float,
    shadow_color=(96, 36, 68, 125),
    shadow_offset=(0, 14),
    shadow_blur=18,
    rim_glow_color: tuple[int, int, int, int] | None = (255, 255, 255, 195),
    rim_radius: int = 10,
) -> None:
    s = canvas.width
    cx = int(round(cx_f * s))
    cy = int(round(cy_f * s))
    x0 = cx - sprite.width // 2
    y0 = cy - sprite.height // 2
    alpha = sprite.split()[3]

    # 1. Soft colored drop shadow
    sh = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    sh_fill = Image.new("RGBA", sprite.size, shadow_color)
    sh.paste(sh_fill, (x0 + shadow_offset[0], y0 + shadow_offset[1]), alpha)
    sh = sh.filter(ImageFilter.GaussianBlur(radius=shadow_blur))
    canvas.alpha_composite(sh)

    # 2. Optional crisp white/cream luminous rim glow (commercial mobile game sticker pop!)
    if rim_glow_color is not None and rim_radius > 0:
        rim = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        dilated = alpha.filter(ImageFilter.MaxFilter(rim_radius * 2 + 1))
        rim_fill = Image.new("RGBA", sprite.size, rim_glow_color)
        rim.paste(rim_fill, (x0, y0), dilated)
        rim = rim.filter(ImageFilter.GaussianBlur(radius=max(2, rim_radius * 0.45)))
        canvas.alpha_composite(rim)

    # 3. Foreground crisp sprite
    canvas.alpha_composite(sprite, (x0, y0))


def build_icon_a(size: int = 1024) -> Image.Image:
    """方案 A（强烈推荐）：清透薄荷马卡龙底 × 超大闪粉捏捏猫主角 + 彩虹肥皂泡"""
    bg = make_radial_sunburst(
        size,
        inner_rgb=(240, 255, 250),
        outer_rgb=(98, 212, 198),
        ray_rgb=(255, 255, 255),
        ray_count=16,
        ray_alpha=0.28,
        center=(0.5, 0.48),
    )
    draw_bokeh(
        bg,
        [
            (0.16, 0.18, 0.08, (255, 240, 246, 120)),
            (0.84, 0.22, 0.09, (255, 248, 212, 125)),
            (0.22, 0.80, 0.11, (255, 255, 255, 110)),
            (0.82, 0.78, 0.10, (255, 224, 240, 120)),
        ],
    )

    # Subtle cream pedestal puff at bottom so cat feels nested in a patisserie tray
    puff = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    dp = ImageDraw.Draw(puff)
    dp.ellipse([size * 0.08, size * 0.72, size * 0.92, size * 1.12], fill=(255, 247, 236, 235))
    dp.ellipse([size * 0.12, size * 0.75, size * 0.88, size * 1.09], fill=(255, 232, 218, 210))
    puff = puff.filter(ImageFilter.GaussianBlur(radius=size * 0.014))
    bg.alpha_composite(puff)

    # Peeking buddy squishies left/right behind hero — position so BOTH faces/ears peek cleanly!
    bunny = load_sprite("pet_blue_bunny.png", int(size * 0.34), rotate_deg=18, sat=1.14)
    duck = load_sprite("pet_gold_duck.png", int(size * 0.33), rotate_deg=-14, sat=1.14)
    paste_with_sticker_shadow(bg, bunny, 0.16, 0.76, shadow_color=(42, 102, 118, 95), shadow_offset=(0, 8), shadow_blur=12, rim_radius=7)
    paste_with_sticker_shadow(bg, duck, 0.83, 0.76, shadow_color=(122, 86, 28, 95), shadow_offset=(0, 8), shadow_blur=12, rim_radius=7)

    # OVERSIZED Hero Squishy Cat (74% width — unmistakable at 48x48px!)
    cat = load_sprite("pet_pink_cat.png", int(size * 0.74), rotate_deg=-3, sat=1.18, sharp=1.20)
    paste_with_sticker_shadow(
        bg,
        cat,
        0.50,
        0.48,
        shadow_color=(124, 34, 72, 128),
        shadow_offset=(0, 18),
        shadow_blur=22,
        rim_glow_color=(255, 252, 248, 230),
        rim_radius=12,
    )

    # Glossy iridescent bubbles & golden sparkles (cleanly placed around silhouette)
    draw_iridescent_bubble(bg, 0.16, 0.21, 0.102)
    draw_iridescent_bubble(bg, 0.85, 0.20, 0.088)
    draw_iridescent_bubble(bg, 0.87, 0.45, 0.050)
    draw_iridescent_bubble(bg, 0.13, 0.44, 0.046)

    draw_sparkle(bg, 0.30, 0.12, 0.052)
    draw_sparkle(bg, 0.75, 0.12, 0.046)
    draw_sparkle(bg, 0.11, 0.56, 0.036)
    draw_sparkle(bg, 0.90, 0.57, 0.042)
    return bg.convert("RGB")


def build_icon_b(size: int = 1024) -> Image.Image:
    """方案 B（甜品屋旗舰）：蜜桃奶油射线底 × 招牌马卡龙闪粉猫立像 + 彩虹泡泡"""
    bg = make_radial_sunburst(
        size,
        inner_rgb=(255, 248, 236),
        outer_rgb=(255, 162, 194),
        ray_rgb=(255, 252, 242),
        ray_count=16,
        ray_alpha=0.32,
        center=(0.5, 0.48),
    )

    # Soft sky-mint medallion halo behind the pink macaron cat for crisp warm-vs-cool separation!
    halo = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    dh = ImageDraw.Draw(halo)
    dh.ellipse([size * 0.11, size * 0.11, size * 0.89, size * 0.89], fill=(176, 240, 230, 210))
    halo = halo.filter(ImageFilter.GaussianBlur(radius=size * 0.028))
    bg.alpha_composite(halo)

    # Iconic Macaron Glitter Cat (tall, centered, 86% height!)
    macaron_cat = load_sprite("charm_macaron_cat.png", int(size * 0.86), rotate_deg=0, sat=1.18, sharp=1.22)
    paste_with_sticker_shadow(
        bg,
        macaron_cat,
        0.50,
        0.52,
        shadow_color=(142, 46, 86, 128),
        shadow_offset=(0, 18),
        shadow_blur=22,
        rim_glow_color=(255, 254, 248, 238),
        rim_radius=12,
    )

    draw_iridescent_bubble(bg, 0.16, 0.24, 0.105)
    draw_iridescent_bubble(bg, 0.84, 0.24, 0.095)
    draw_iridescent_bubble(bg, 0.18, 0.72, 0.068)
    draw_iridescent_bubble(bg, 0.83, 0.72, 0.072)

    draw_sparkle(bg, 0.26, 0.12, 0.050)
    draw_sparkle(bg, 0.76, 0.14, 0.048)
    draw_sparkle(bg, 0.88, 0.48, 0.042)
    draw_sparkle(bg, 0.12, 0.48, 0.040)
    return bg.convert("RGB")


def build_icon_c(size: int = 1024) -> Image.Image:
    """方案 C（玩法直给 · 救出泡泡奶猫）：星梦天空紫底 × 独角兽三联泡泡机 × 彩虹泡泡小橘猫"""
    bg = make_radial_sunburst(
        size,
        inner_rgb=(240, 248, 255),
        outer_rgb=(126, 170, 248),
        ray_rgb=(255, 238, 252),
        ray_count=16,
        ray_alpha=0.30,
        center=(0.56, 0.42),
    )

    # Diagonal golden-rainbow bubble stream arc from bottom-left blaster to upper-right bubble kitten
    stream = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ds = ImageDraw.Draw(stream)
    ds.line([(size * 0.26, size * 0.74), (size * 0.56, size * 0.44)], fill=(255, 245, 200, 175), width=int(size * 0.048))
    stream = stream.filter(ImageFilter.GaussianBlur(radius=size * 0.020))
    bg.alpha_composite(stream)

    # Upper-right hero: Sleeping Orange Kitten inside Rainbow Bubble (100% clear face!)
    kitten = load_sprite("pet_kitten_bubble.png", int(size * 0.62), rotate_deg=-4, sat=1.14, sharp=1.18)
    paste_with_sticker_shadow(
        bg,
        kitten,
        0.63,
        0.38,
        shadow_color=(56, 62, 138, 125),
        shadow_offset=(0, 16),
        shadow_blur=20,
        rim_glow_color=(255, 255, 255, 232),
        rim_radius=11,
    )

    # Cute pink squishy cat peeking bottom-right
    pink = load_sprite("pet_pink_cat.png", int(size * 0.34), rotate_deg=10, sat=1.16)
    paste_with_sticker_shadow(bg, pink, 0.80, 0.80, shadow_color=(88, 38, 92, 110), shadow_offset=(0, 10), shadow_blur=14, rim_radius=8)

    # Bottom-left foreground: Pearlescent Unicorn 3-Barrel Blaster tilted toward kitten without touching face!
    blaster = load_sprite("blaster_lv3_unicorn.png", int(size * 0.51), rotate_deg=-34, sat=1.18, sharp=1.2)
    paste_with_sticker_shadow(
        bg,
        blaster,
        0.24,
        0.74,
        shadow_color=(52, 46, 118, 138),
        shadow_offset=(0, 14),
        shadow_blur=18,
        rim_glow_color=(255, 252, 240, 232),
        rim_radius=10,
    )

    # Fired bubbles flying cleanly in open gap between blaster & kitten
    draw_iridescent_bubble(bg, 0.40, 0.58, 0.058)
    draw_iridescent_bubble(bg, 0.16, 0.25, 0.085)
    draw_iridescent_bubble(bg, 0.87, 0.17, 0.062)

    draw_sparkle(bg, 0.35, 0.18, 0.050)
    draw_sparkle(bg, 0.88, 0.55, 0.044)
    draw_sparkle(bg, 0.53, 0.78, 0.046)
    draw_sparkle(bg, 0.14, 0.45, 0.036)
    return bg.convert("RGB")


def round_mask(sz: int, radius: int) -> Image.Image:
    m = Image.new("L", (sz, sz), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, sz - 1, sz - 1], radius=radius, fill=255)
    return m


def circle_mask(sz: int) -> Image.Image:
    m = Image.new("L", (sz, sz), 0)
    ImageDraw.Draw(m).ellipse([0, 0, sz - 1, sz - 1], fill=255)
    return m


def load_cn_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for p in [
        "/System/Library/Fonts/PingFang.ttc",
        "/System/Library/Fonts/STHeiti Medium.ttc",
        "/System/Library/Fonts/Hiragino Sans GB.ttc",
    ]:
        if Path(p).exists():
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                continue
    return ImageFont.load_default()


def build_preview_sheet(icons: list[tuple[str, str, Image.Image]]) -> Image.Image:
    """Render WeChat white-background multi-size legibility sheet (512 / 120 rounded / 64 circle / 48 recent)."""
    w, h = 1320, 760
    sheet = Image.new("RGB", (w, h), (255, 255, 255))
    draw = ImageDraw.Draw(sheet)
    f_title = load_cn_font(30)
    f_sub = load_cn_font(22)
    f_small = load_cn_font(17)

    draw.text((40, 24), "《奶油泡泡屋》微信小游戏注册图标 3 方案实寸对比（白底真实呈现）", fill=(45, 24, 38), font=f_title)
    draw.line([(40, 72), (w - 40, 72)], fill=(235, 224, 228), width=2)

    col_w = 400
    for idx, (tag, desc, im512) in enumerate(icons):
        x0 = 40 + idx * (col_w + 20)
        # Card background subtle border
        draw.rounded_rectangle([x0, 92, x0 + col_w, h - 30], radius=24, fill=(252, 250, 251), outline=(232, 220, 226), width=2)
        draw.text((x0 + 22, 108), tag, fill=(178, 42, 96), font=f_sub)
        draw.text((x0 + 22, 138), desc, fill=(108, 76, 92), font=f_small)

        # Large 340px square preview
        big = im512.resize((340, 340), Image.Resampling.LANCZOS)
        sheet.paste(big, (x0 + 30, 174))
        draw.rectangle([x0 + 30, 174, x0 + 370, 514], outline=(225, 215, 220), width=1)

        # White WeChat feed preview strip below
        strip_y = 536
        draw.rounded_rectangle([x0 + 20, strip_y, x0 + col_w - 20, strip_y + 172], radius=16, fill=(255, 255, 255), outline=(236, 236, 236), width=1)
        draw.text((x0 + 34, strip_y + 10), "微信真实缩略效果：", fill=(130, 130, 130), font=f_small)

        # 120px WeChat rounded square (Detail card)
        sq120 = im512.resize((104, 104), Image.Resampling.LANCZOS)
        sheet.paste(sq120, (x0 + 34, strip_y + 42), round_mask(104, 22))
        draw.text((x0 + 50, strip_y + 150), "详情页", fill=(120, 120, 120), font=f_small)

        # 64px WeChat circle (Discovery)
        c64 = im512.resize((68, 68), Image.Resampling.LANCZOS)
        sheet.paste(c64, (x0 + 168, strip_y + 60), circle_mask(68))
        draw.text((x0 + 174, strip_y + 150), "发现页", fill=(120, 120, 120), font=f_small)

        # 48px WeChat Recent (hardest readability test!)
        c48 = im512.resize((48, 48), Image.Resampling.LANCZOS)
        sheet.paste(c48, (x0 + 276, strip_y + 70), circle_mask(48))
        draw.text((x0 + 266, strip_y + 150), "最近使用", fill=(120, 120, 120), font=f_small)

    return sheet


def main() -> None:
    specs = [
        ("icon_A_squishy_cat_512.png", "方案 A · 闪粉捏捏猫（首推）", "薄荷撞粉强反差 · 48px 一眼认出", build_icon_a(1024)),
        ("icon_B_macaron_cat_512.png", "方案 B · 马卡龙猫甜品屋", "招牌 DIY 摆件 · 女性向高颜值", build_icon_b(1024)),
        ("icon_C_unicorn_bubble_512.png", "方案 C · 独角兽泡泡救奶猫", "核心玩法即视感 · 买量零理解成本", build_icon_c(1024)),
    ]

    preview_items: list[tuple[str, str, Image.Image]] = []
    for fname, tag, desc, master in specs:
        im512 = master.resize((512, 512), Image.Resampling.LANCZOS)
        out_path = OUT / fname
        im512.save(out_path, format="PNG", optimize=True)
        kb = out_path.stat().st_size / 1024.0
        print(f"Saved {out_path} ({im512.size[0]}x{im512.size[1]}, {kb:.1f} KB)")
        preview_items.append((tag, desc, im512))

    sheet = build_preview_sheet(preview_items)
    sheet_path = OUT / "icon_wechat_preview_sheet.png"
    sheet.save(sheet_path, format="PNG", optimize=True)
    print(f"Saved preview sheet -> {sheet_path}")


if __name__ == "__main__":
    main()
