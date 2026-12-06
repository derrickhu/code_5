#!/usr/bin/env python3
"""
《奶油泡泡屋》(code_5) 商业级 4x 超采样 9-Slice UI 美术皮肤套件生成器
对标 Dream Games《Royal Match》/《永远的蔚蓝星球》/ 日式法式法甜手游顶级 UI 质感：
彻底告别代码画扁平圆角白框与 AI 廉价塑料感！

输出至 public/art/ui/（总包体仅 ~240 KB，全量 4x 超采样 SDF + 暖瓷微纹理 + 焦糖金边 + 9-Slice 安全区保护）：
- ui_panel_modal.png    (384x448, 9-slice 72,72,72,72) 双层草莓焦糖瓷外框 + 暖奶油羊皮内页 + 四角雕花暖金细框与菱珠
- ui_banner_rose.png    (640x144, 9-slice 158,0,158,0) 立体双折耳燕尾草莓焦糖缎带牌匾（带金边与折角暖影）
- ui_banner_gold.png    (640x144, 9-slice 158,0,158,0) 皇室蜂蜜鎏金立体双折耳燕尾缎带牌匾（通关/首页招牌）
- ui_card_cream.png     (288x160, 9-slice 48,48,48,52) 精致奶油饼干质感卡片（温润焦糖描边+立体厚唇+顶沿釉光+内细金线）
- ui_card_active.png    (288x160, 9-slice 48,48,48,52) 选中/高光态草莓鎏金卡片
- ui_card_gold.png      (288x160, 9-slice 48,48,48,52) 典藏/奖励暖香槟金质感卡片
- ui_well_inset.png     (256x256, 9-slice 44,44,44,44) 温润杏仁奶霜微凹内槽底板（用于数据/奖励区，零脏黑）
- ui_pill_hud.png       (260x88,  9-slice 44,0,44,0)   顶栏陶瓷金边立体资源胶囊
- ui_dock_bar.png       (512x164, 9-slice 72,56,72,24) 底部甜品柜台立体护栏托盘（带顶部暖金滚边与奶霜雕线）
- ui_hero_crest.png     (176x176)                      底部中央突出甜品屋扇贝鎏金花边圆勋章
- ui_widget_badge.png   (144x144, 9-slice 36,36,36,40) 首页左右活动挂件立体陶瓷方章（四角带暖金小珠）
- ui_btn_rose.png       (240x112, 9-slice 44,42,44,48) 主 CTA 草莓焦糖釉面 3D 按钮
- ui_btn_gold.png       (240x112, 9-slice 44,42,44,48) 蜂蜜鎏金釉面 3D 按钮
- ui_btn_mint.png       (240x112, 9-slice 44,42,44,48) 翡翠薄荷釉面 3D 按钮
- ui_btn_sky.png        (240x112, 9-slice 44,42,44,48) 海盐苏打釉面 3D 按钮
- ui_btn_purple.png     (240x112, 9-slice 44,42,44,48) 香芋紫釉面 3D 按钮
- ui_btn_cream.png      (240x112, 9-slice 44,42,44,48) 奶油白瓷釉面 3D 次按钮
- ui_btn_grey.png       (240x112, 9-slice 44,42,44,48) 温润灰釉禁用 3D 按钮
- ui_btn_close.png      (112x112)                      珊瑚草莓圆润八角陶瓷关闭按钮 + 立体白 X
- ui_bar_bg.png         (256x40,  9-slice 20,0,20,0)   立体可可边内凹进度槽
- ui_bar_rose.png       (256x32,  9-slice 16,0,16,0)   饱满草莓琉璃亮泽进度条
- ui_bar_gold.png       (256x32,  9-slice 16,0,16,0)   饱满蜂蜜鎏金亮泽进度条
- ui_bar_mint.png       (256x32,  9-slice 16,0,16,0)   饱满薄荷奶冻亮泽进度条
"""
from __future__ import annotations

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path("/Users/huyi/dk_proj/code_5")
OUT = ROOT / "public" / "art" / "ui"
OUT.mkdir(parents=True, exist_ok=True)
SS = 4


def rgb(hex_str: str) -> np.ndarray:
    return np.array([int(hex_str[i : i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)


def blend(dst: np.ndarray, col: np.ndarray, mask: np.ndarray) -> np.ndarray:
    m = np.clip(mask, 0.0, 1.0)[:, :, None]
    return dst * (1.0 - m) + col * m


def downsample(rgba: np.ndarray, bw: int, bh: int) -> Image.Image:
    im = Image.fromarray(np.clip(np.round(rgba), 0, 255).astype(np.uint8), "RGBA")
    return im.resize((bw, bh), Image.Resampling.LANCZOS)


def sdf_rrect(x: np.ndarray, y: np.ndarray, cx: float, cy: float, hw: float, hh: float, r: float) -> np.ndarray:
    dx = np.abs(x - cx) - (hw - r)
    dy = np.abs(y - cy) - (hh - r)
    outside = np.hypot(np.maximum(dx, 0.0), np.maximum(dy, 0.0))
    inside = np.minimum(np.maximum(dx, dy), 0.0)
    return outside + inside - r


def sdf_segment(x: np.ndarray, y: np.ndarray, ax: float, ay: float, bx: float, by: float) -> np.ndarray:
    vx, vy = bx - ax, by - ay
    l2 = vx * vx + vy * vy + 1e-6
    t = np.clip(((x - ax) * vx + (y - ay) * vy) / l2, 0.0, 1.0)
    return np.hypot(x - (ax + t * vx), y - (ay + t * vy))


def sdf_diamond(x: np.ndarray, y: np.ndarray, cx: float, cy: float, rx: float, ry: float) -> np.ndarray:
    return (np.abs(x - cx) / max(1e-4, rx) + np.abs(y - cy) / max(1e-4, ry) - 1.0) * min(rx, ry)


def soft_shadow_from_alpha(alpha01: np.ndarray, dx: int, dy: int, blur_r: float, opacity: float, shadow_col: np.ndarray) -> np.ndarray:
    h, w = alpha01.shape
    sh = Image.fromarray(np.clip(alpha01 * 255.0, 0, 255).astype(np.uint8), "L")
    shifted = Image.new("L", (w, h), 0)
    shifted.paste(sh, (dx, dy))
    blurred = shifted.filter(ImageFilter.GaussianBlur(radius=blur_r))
    ba = (np.array(blurred, dtype=np.float32) / 255.0) * opacity
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[:, :, :3] = shadow_col[None, None, :]
    out[:, :, 3] = ba * 255.0
    return out


def composite_over(bg: np.ndarray, fg: np.ndarray) -> np.ndarray:
    fa = fg[:, :, 3:4] / 255.0
    ba = bg[:, :, 3:4] / 255.0
    oa = fa + ba * (1.0 - fa)
    safe_oa = np.maximum(oa, 1e-5)
    oc = (fg[:, :, :3] * fa + bg[:, :, :3] * ba * (1.0 - fa)) / safe_oa
    out = np.zeros_like(bg)
    out[:, :, :3] = oc
    out[:, :, 3:4] = oa * 255.0
    return out


def add_subtle_paper_grain(arr_rgb: np.ndarray, strength: float = 0.0, seed: int = 7) -> np.ndarray:
    _ = (strength, seed)
    return arr_rgb


# ==================== 1. DOUBLE-LAYER SCULPTED MODAL PANEL ====================
def make_modal_panel() -> Image.Image:
    bw, bh = 384, 448
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 4.0 * SS

    hw, hh, r_out = (bw * 0.5 - 8.0) * SS, (bh * 0.5 - 12.0) * SS, 38.0 * SS
    d_lip = sdf_rrect(x, y, cx, cy + 7.0 * SS, hw, hh, r_out)
    d_body = sdf_rrect(x, y, cx, cy, hw, hh, r_out)
    d_all = np.minimum(d_lip, d_body)
    a_all = np.clip(0.5 - d_all, 0.0, 1.0)

    sh_layer = soft_shadow_from_alpha(a_all, 0, int(6 * SS), 6.0 * SS, 0.28, rgb("521F34"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    yn = y / max(1, h - 1)

    # Crisp dark cocoa-strawberry outer contour
    c_stroke = rgb("6C2942")
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_all * 255.0

    # 3D bottom lip (deep rose-caramel)
    lip_in = np.clip(0.5 - (d_lip + 3.2 * SS), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("B85478"), lip_in)

    # Sculpted outer ceramic strawberry-bisque frame (top warm peach-pink -> bottom rose-caramel)
    frame_in = np.clip(0.5 - (d_body + 3.2 * SS), 0.0, 1.0)
    frame_grad = rgb("F7B4C9")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("DD7B9E")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], frame_grad, frame_in)

    # Top frame ceramic rim specular highlight
    frame_rim_up = sdf_rrect(x, y, cx, cy + 3.0 * SS, hw - 3.2 * SS, hh - 3.2 * SS, r_out - 3.2 * SS)
    top_bevel = frame_in * np.clip(frame_rim_up + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 3.0, 0.0, 1.0) * 0.72
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFF5FA"), top_bevel)

    # Recessed golden bezel ring around inner parchment
    pad_in = 15.0 * SS
    d_gold_ring = sdf_rrect(x, y, cx, cy + 1.0 * SS, hw - pad_in, hh - pad_in, r_out - pad_in)
    gold_ring = np.clip(0.5 - d_gold_ring, 0.0, 1.0)
    gold_grad = rgb("FFE7A0")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("D4953A")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], gold_grad, gold_ring)

    # Inner warm buttercream porcelain parchment (60% calm canvas!)
    d_parch = d_gold_ring + 3.0 * SS
    parch_m = np.clip(0.5 - d_parch, 0.0, 1.0)
    parch_grad = rgb("FFFBF4")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("F6EBDC")[None, None, :] * yn[:, :, None]
    parch_grad = add_subtle_paper_grain(parch_grad, 1.1, seed=11)
    fg[:, :, :3] = blend(fg[:, :, :3], parch_grad, parch_m)

    # Subtle inner top recessed shadow along inner paper edge
    d_parch_down = sdf_rrect(x, y, cx, cy + 5.0 * SS, hw - pad_in - 3.0 * SS, hh - pad_in - 3.0 * SS, r_out - pad_in - 3.0 * SS)
    inner_sh = parch_m * np.clip(d_parch_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.5, 0.0, 1.0) * 0.22
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("BA8872"), inner_sh)

    # Delicate fine golden inner decorative hairline + 4 corner diamond jewels (strictly inside 72px 9-slice corners!)
    d_fil = sdf_rrect(x, y, cx, cy + 1.0 * SS, hw - 26.0 * SS, hh - 26.0 * SS, r_out - 22.0 * SS)
    fil_line = np.clip(1.2 * SS - np.abs(d_fil), 0.0, 1.0) * 0.55 * parch_m
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("DFB164"), fil_line)

    corner_dx = hw - 36.0 * SS
    corner_dy = hh - 36.0 * SS
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            dd = sdf_diamond(x, y, cx + sx * corner_dx, cy + 1.0 * SS + sy * corner_dy, 6.5 * SS, 6.5 * SS)
            dm = np.clip(0.5 - dd, 0.0, 1.0)
            fg[:, :, :3] = blend(fg[:, :, :3], rgb("E8B866"), dm * 0.88)
            dd_in = sdf_diamond(x, y, cx + sx * corner_dx, cy + 1.0 * SS + sy * corner_dy, 3.0 * SS, 3.0 * SS)
            fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFF7D6"), np.clip(0.5 - dd_in, 0.0, 1.0) * 0.9)

    return downsample(composite_over(sh_layer, fg), bw, bh)


# ==================== 2. SCULPTED FOLDED-EAR SWALLOWTAIL TITLE BANNER ====================
def make_ribbon_banner(theme: str) -> Image.Image:
    bw, bh = 640, 144
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 4.0 * SS

    if theme == "gold":
        c_top, c_mid, c_bot = rgb("FFF0A6"), rgb("F8BE3D"), rgb("D48414")
        c_ear, c_ear_sh = rgb("C77610"), rgb("8C4C06")
        c_stroke, c_trim = rgb("643404"), rgb("FFF6CC")
    else:  # strawberry-rose patisserie ribbon
        c_top, c_mid, c_bot = rgb("FF9FC0"), rgb("EE5D92"), rgb("C4376D")
        c_ear, c_ear_sh = rgb("B53064"), rgb("7D1B43")
        c_stroke, c_trim = rgb("5C1B36"), rgb("FFE9A8")

    # Left & right swallowtail ribbon tails (strictly inside 158px left/right 9-slice margins!)
    tail_cy = cy + 16.0 * SS
    tail_hh = 30.0 * SS
    tail_outer_x = 24.0 * SS
    tail_inner_x = 128.0 * SS
    notch_x = 50.0 * SS

    def tail_mask(lx_arr: np.ndarray, ly_arr: np.ndarray) -> np.ndarray:
        in_y = np.abs(ly_arr - tail_cy) - tail_hh
        in_x_right = lx_arr - tail_inner_x
        in_x_left = tail_outer_x - lx_arr
        # V-notch cut on outer edge
        notch_edge = (notch_x - np.abs(ly_arr - tail_cy) * 0.85) - lx_arr
        return np.maximum(np.maximum(in_y, in_x_right), np.maximum(in_x_left, notch_edge))

    d_left_tail = tail_mask(x, y)
    d_right_tail = tail_mask((w - 1) - x, y)
    d_tails = np.minimum(d_left_tail, d_right_tail)

    # Central sculpted plaque
    hw_main, hh_main, r_main = (bw * 0.5 - 78.0) * SS, 42.0 * SS, 26.0 * SS
    d_main_lip = sdf_rrect(x, y, cx, cy + 6.0 * SS, hw_main, hh_main, r_main)
    d_main = sdf_rrect(x, y, cx, cy, hw_main, hh_main, r_main)

    d_union = np.minimum(d_tails, np.minimum(d_main_lip, d_main))
    a_union = np.clip(0.5 - d_union, 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_union, 0, int(6 * SS), 5.0 * SS, 0.26, rgb("4F1B30"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_union * 255.0

    # Paint swallowtail ears
    ear_in = np.clip(0.5 - (d_tails + 3.0 * SS), 0.0, 1.0)
    ear_grad = c_ear[None, None, :] * 0.9 + c_top[None, None, :] * 0.1
    fg[:, :, :3] = blend(fg[:, :, :3], ear_grad, ear_in)
    # Dark fold triangle tucked under main plaque edges
    fold_m = ear_in * np.clip((np.abs(x - cx) - (hw_main - 42.0 * SS)) / (20.0 * SS), 0.0, 1.0) * np.clip(((hw_main + 6.0 * SS) - np.abs(x - cx)) / (14.0 * SS), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_ear_sh, fold_m * 0.85)

    # Main plaque lip + stroke
    main_all = np.clip(0.5 - np.minimum(d_main_lip, d_main), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_stroke, main_all)
    lip_in = np.clip(0.5 - (d_main_lip + 3.2 * SS), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_ear, lip_in)

    # Main plaque rich 3-stop vertical glaze
    main_in = np.clip(0.5 - (d_main + 3.2 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - hh_main)) / (2.0 * hh_main), 0.0, 1.0)
    t1 = np.clip(yn / 0.48, 0.0, 1.0)[:, :, None]
    t2 = np.clip((yn - 0.48) / 0.52, 0.0, 1.0)[:, :, None]
    grad = np.where(yn[:, :, None] <= 0.48, c_top * (1.0 - t1) + c_mid * t1, c_mid * (1.0 - t2) + c_bot * t2)
    fg[:, :, :3] = blend(fg[:, :, :3], grad, main_in)

    # Golden stitched inner hairline trim + upper varnish sheen
    d_trim = sdf_rrect(x, y, cx, cy, hw_main - 10.0 * SS, hh_main - 10.0 * SS, max(8.0 * SS, r_main - 9.0 * SS))
    trim_m = np.clip(1.4 * SS - np.abs(d_trim), 0.0, 1.0) * main_in * 0.78
    fg[:, :, :3] = blend(fg[:, :, :3], c_trim, trim_m)

    gloss = main_in * np.clip((0.44 - yn) * 8.0, 0.0, 1.0) * (0.24 * (1.0 - yn))
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), gloss)

    # Decorative pearl studs on left & right shoulders (inside 9-slice edges!)
    for sx in (-1.0, 1.0):
        px = cx + sx * (hw_main - 28.0 * SS)
        dd = np.hypot(x - px, y - cy) - 6.0 * SS
        fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFF7DC"), np.clip(0.5 - dd, 0.0, 1.0) * 0.92)

    return downsample(composite_over(sh, fg), bw, bh)


# ==================== 3. 4x SUPERSAMPLED 3D GLAZED BUTTONS ====================
BUTTON_THEMES = {
    "rose":   ("FFA6C8", "F55B94", "CE326D", "9C1E4F", "5A1533"),
    "gold":   ("FFF2A2", "FFBE3B", "DF8B14", "AD6108", "5E3104"),
    "mint":   ("9AF5D4", "3EC898", "1E9B70", "137050", "0C4230"),
    "sky":    ("A4E3FF", "4BAEF2", "2581C8", "185C96", "10365A"),
    "purple": ("DFB8FF", "9E62F0", "7338C8", "512199", "321262"),
    "cream":  ("FFFFFF", "FFF7EE", "EEDBC9", "CEB09A", "7C4C5B"),
    "grey":   ("EAE4E8", "CFC4CA", "B3A5AD", "8C7D86", "5A4D55"),
}


def make_glazed_button(name: str) -> Image.Image:
    bw, bh = 240, 112
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 6.0 * SS
    hw, hh, r = (bw * 0.5 - 8.0) * SS, (bh * 0.5 - 14.0) * SS, 36.0 * SS

    c_top, c_mid, c_bot, c_lip, c_stroke = [rgb(hex_c) for hex_c in BUTTON_THEMES[name]]
    d_lip = sdf_rrect(x, y, cx, cy + 8.5 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    d_all = np.minimum(d_lip, d_face)
    a_all = np.clip(0.5 - d_all, 0.0, 1.0)

    sh = soft_shadow_from_alpha(a_all, 0, int(5.5 * SS), 4.5 * SS, 0.24, rgb("4D1D32"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_all * 255.0

    # Lip interior
    lip_in = np.clip(0.5 - (d_lip + 3.0 * SS), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_lip, lip_in)

    # Face stroke divider & interior
    face_outer = np.clip(0.5 - d_face, 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_stroke, face_outer * 0.55)
    face_in = np.clip(0.5 - (d_face + 2.8 * SS), 0.0, 1.0)

    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    t1 = np.clip(yn / 0.48, 0.0, 1.0)[:, :, None]
    t2 = np.clip((yn - 0.48) / 0.52, 0.0, 1.0)[:, :, None]
    grad = np.where(yn[:, :, None] <= 0.48, c_top * (1.0 - t1) + c_mid * t1, c_mid * (1.0 - t2) + c_bot * t2)
    fg[:, :, :3] = blend(fg[:, :, :3], grad, face_in)

    # Smooth horizontal-uniform upper ceramic varnish band (9-slice stretches seamlessly!)
    varnish = face_in * np.clip((0.46 - yn) * 10.0, 0.0, 1.0) * (0.14 + 0.14 * (1.0 - yn / 0.46))
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), varnish)

    # Crisp top inner crescent rim highlight
    d_down = sdf_rrect(x, y, cx, cy + 3.0 * SS, hw - 2.8 * SS, hh - 2.8 * SS, r - 2.8 * SS)
    top_rim = face_in * np.clip(d_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.5, 0.0, 1.0) * 0.80
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), top_rim)

    # Bottom subtle warm reflected bounce light
    d_up = sdf_rrect(x, y, cx, cy - 2.8 * SS, hw - 2.8 * SS, hh - 2.8 * SS, r - 2.8 * SS)
    bot_rim = face_in * np.clip(d_up + 0.5, 0.0, 1.0) * np.clip((yn - 0.65) * 3.0, 0.0, 1.0) * 0.35
    fg[:, :, :3] = blend(fg[:, :, :3], c_top, bot_rim)

    # Signature top-left glossy jelly capsule + pearl dot (strictly inside 44px left corner!)
    g1 = sdf_segment(x, y, 22.0 * SS, 20.0 * SS, 33.0 * SS, 18.0 * SS) - 3.6 * SS
    g2 = np.hypot(x - 16.0 * SS, y - 27.0 * SS) - 2.8 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(0.6 - g1, 0.0, 1.0) * 0.72 * face_in)
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(0.6 - g2, 0.0, 1.0) * 0.62 * face_in)

    return downsample(composite_over(sh, fg), bw, bh)


# ==================== 4. GLAZED PASTRY CARDS & WELLS ====================
def make_pastry_card(kind: str) -> Image.Image:
    bw, bh = 288, 160
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 4.0 * SS
    hw, hh, r = (bw * 0.5 - 7.0) * SS, (bh * 0.5 - 11.0) * SS, 28.0 * SS

    if kind == "active":
        c_top, c_bot, c_lip, c_stroke, c_in = rgb("FFF7FA"), rgb("FFE5F0"), rgb("DF6E98"), rgb("A33262"), rgb("F5A2C2")
    elif kind == "gold":
        c_top, c_bot, c_lip, c_stroke, c_in = rgb("FFFBF0"), rgb("FCECD0"), rgb("DBA048"), rgb("8F5514"), rgb("EDC472")
    else:  # warm cream porcelain
        c_top, c_bot, c_lip, c_stroke, c_in = rgb("FFFDF9"), rgb("F7ECE0"), rgb("D7B39F"), rgb("8C5562"), rgb("ECCBB8")

    d_lip = sdf_rrect(x, y, cx, cy + 6.0 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    d_all = np.minimum(d_lip, d_face)
    a_all = np.clip(0.5 - d_all, 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(4.5 * SS), 4.0 * SS, 0.18, rgb("5C283B"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_all * 255.0

    lip_in = np.clip(0.5 - (d_lip + 2.6 * SS), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_lip, lip_in)

    face_in = np.clip(0.5 - (d_face + 2.6 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    grad = c_top[None, None, :] * (1.0 - yn[:, :, None]) + c_bot[None, None, :] * yn[:, :, None]
    grad = add_subtle_paper_grain(grad, 0.9, seed=17)
    fg[:, :, :3] = blend(fg[:, :, :3], grad, face_in)

    # Top ceramic highlight & delicate inner decorative rule
    d_down = sdf_rrect(x, y, cx, cy + 2.5 * SS, hw - 2.6 * SS, hh - 2.6 * SS, r - 2.6 * SS)
    top_rim = face_in * np.clip(d_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.8, 0.0, 1.0) * 0.85
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), top_rim)

    d_rule = sdf_rrect(x, y, cx, cy, hw - 9.0 * SS, hh - 9.0 * SS, max(10.0 * SS, r - 8.0 * SS))
    fg[:, :, :3] = blend(fg[:, :, :3], c_in, np.clip(1.1 * SS - np.abs(d_rule), 0.0, 1.0) * 0.58 * face_in)

    return downsample(composite_over(sh, fg), bw, bh)


def make_inset_well() -> Image.Image:
    bw, bh = 256, 256
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    hw, hh, r = (bw * 0.5 - 4.0) * SS, (bh * 0.5 - 4.0) * SS, 26.0 * SS
    d = sdf_rrect(x, y, cx, cy, hw, hh, r)
    a = np.clip(0.5 - d, 0.0, 1.0)

    fg = np.zeros((h, w, 4), dtype=np.float32)
    yn = y / max(1, h - 1)
    fg[:, :, :3] = rgb("DEC0B2")
    fg[:, :, 3] = a * 255.0

    inner = np.clip(0.5 - (d + 2.2 * SS), 0.0, 1.0)
    grad = rgb("F2E3D7")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("FAF0E8")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], grad, inner)

    # Subtle recessed top shadow
    d_down = sdf_rrect(x, y, cx, cy + 4.0 * SS, hw - 2.2 * SS, hh - 2.2 * SS, r - 2.2 * SS)
    sh_top = inner * np.clip(d_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.5, 0.0, 1.0) * 0.30
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("B89282"), sh_top)
    return downsample(fg, bw, bh)


# ==================== 5. HUD RESOURCE PILL, DOCK BAR, HERO CREST, WIDGET BADGE, CLOSE ====================
def make_hud_pill() -> Image.Image:
    bw, bh = 260, 88
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 3.0 * SS
    hw, hh, r = (bw * 0.5 - 6.0) * SS, (bh * 0.5 - 9.0) * SS, 35.0 * SS

    d_lip = sdf_rrect(x, y, cx, cy + 5.0 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    a_all = np.clip(0.5 - np.minimum(d_lip, d_face), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(4 * SS), 3.5 * SS, 0.22, rgb("521F34"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("7A3A50")
    fg[:, :, 3] = a_all * 255.0

    fg[:, :, :3] = blend(fg[:, :, :3], rgb("DFB89A"), np.clip(0.5 - (d_lip + 2.4 * SS), 0.0, 1.0))
    face_in = np.clip(0.5 - (d_face + 2.4 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    grad = rgb("FFFDF9")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("F7E9DB")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], grad, face_in)

    # Golden upper inner hairline
    d_gold = sdf_rrect(x, y, cx, cy, hw - 6.0 * SS, hh - 6.0 * SS, max(10.0 * SS, r - 6.0 * SS))
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("EAC17A"), np.clip(1.2 * SS - np.abs(d_gold), 0.0, 1.0) * 0.65 * face_in)
    return downsample(composite_over(sh, fg), bw, bh)


def make_dock_bar() -> Image.Image:
    """Full-bleed patisserie sculpted cream-rosewood bottom navigation counter bar (edge-to-edge full width!)."""
    bw, bh = 512, 168
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    # Full-width edge-to-edge counter with flat bottom so it blends seamlessly behind Home Indicator!
    top_y = 14.0 * SS
    d_top = top_y - y  # < 0 below top edge
    a = np.clip(0.5 - d_top, 0.0, 1.0)
    sh = soft_shadow_from_alpha(a, 0, int(-6 * SS), 6.0 * SS, 0.28, rgb("4D1B30"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("6C2740")
    fg[:, :, 3] = a * 255.0

    # Top sculpted strawberry-rosewood counter molding (y: 17..35)
    m_mold = np.clip((y - 17.5 * SS) * 0.8, 0.0, 1.0) * np.clip((35.0 * SS - y) * 0.8, 0.0, 1.0)
    yn_m = np.clip((y - 17.5 * SS) / (17.5 * SS), 0.0, 1.0)
    mold_col = rgb("FFA8C6")[None, None, :] * (1.0 - yn_m[:, :, None]) + rgb("DC6A92")[None, None, :] * yn_m[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], mold_col, m_mold)
    # Specular sheen along top molding
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFF5FA"), m_mold * np.clip(1.0 - yn_m * 3.2, 0.0, 1.0) * 0.68)

    # Gleaming warm antique-brass gold piping trim strip (y: 35..43)
    m_gold = np.clip((y - 34.5 * SS) * 0.8, 0.0, 1.0) * np.clip((43.0 * SS - y) * 0.8, 0.0, 1.0)
    yn_g = np.clip((y - 34.5 * SS) / (8.5 * SS), 0.0, 1.0)
    gold_col = rgb("FFF1A8")[None, None, :] * (1.0 - yn_g[:, :, None]) + rgb("D48A24")[None, None, :] * yn_g[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], gold_col, m_gold)

    # Warm porcelain-cream patisserie deck body (y: 43..bottom)
    m_deck = np.clip((y - 42.5 * SS) * 0.8, 0.0, 1.0)
    yn_d = np.clip((y - 42.5 * SS) / (h - 42.5 * SS), 0.0, 1.0)
    deck_col = rgb("FFFBF4")[None, None, :] * (1.0 - yn_d[:, :, None]) + rgb("F1DEC9")[None, None, :] * yn_d[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], deck_col, m_deck)
    # Soft recessed cast shadow right below the brass rail
    under_sh = m_deck * np.clip(1.0 - (y - 42.5 * SS) / (12.0 * SS), 0.0, 1.0) * 0.22
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("A86E58"), under_sh)

    return downsample(composite_over(sh, fg), bw, bh)


def make_hero_crest() -> Image.Image:
    """Scalloped caramel-gold & strawberry glazed circular crest for the center Home tab."""
    bw, bh = 176, 176
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 3.0 * SS
    dx, dy = x - cx, y - cy
    ang = np.arctan2(dy, dx)
    rad = np.hypot(dx, dy)
    # 16-petal delicate scalloped porcelain-gold outer rim!
    scallop_r = 72.0 * SS + np.cos(ang * 16.0) * 3.2 * SS
    d_lip = np.hypot(dx, dy - 6.0 * SS) - scallop_r
    d_outer = rad - scallop_r
    a_all = np.clip(0.5 - np.minimum(d_lip, d_outer), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(6 * SS), 5.0 * SS, 0.26, rgb("521A32"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("6C2740")
    fg[:, :, 3] = a_all * 255.0

    # Gold scallop lip & body
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("C78020"), np.clip(0.5 - (d_lip + 3.0 * SS), 0.0, 1.0))
    yn = np.clip((y - (cy - 76 * SS)) / (152 * SS), 0.0, 1.0)
    gold_grad = rgb("FFF2B2")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("E8A534")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], gold_grad, np.clip(0.5 - (d_outer + 3.0 * SS), 0.0, 1.0))

    # Inner strawberry jewel dome
    d_dome = rad - 59.0 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(0.5 - (d_dome - 3.0 * SS), 0.0, 1.0) * 0.92)
    dome_in = np.clip(0.5 - d_dome, 0.0, 1.0)
    dome_grad = rgb("FFA8C8")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("DF4580")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], dome_grad, dome_in)

    # Top curved glass dome sheen
    d_gloss = np.hypot(dx / (38.0 * SS), (dy + 26.0 * SS) / (18.0 * SS)) - 1.0
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(-d_gloss * 4.0, 0.0, 1.0) * 0.36 * dome_in)

    return downsample(composite_over(sh, fg), bw, bh)


def make_widget_badge() -> Image.Image:
    bw, bh = 144, 144
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 3.0 * SS
    hw, hh, r = 61.0 * SS, 60.0 * SS, 28.0 * SS

    d_lip = sdf_rrect(x, y, cx, cy + 5.5 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    a_all = np.clip(0.5 - np.minimum(d_lip, d_face), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(4.5 * SS), 4.0 * SS, 0.22, rgb("521F34"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("7A354E")
    fg[:, :, 3] = a_all * 255.0

    fg[:, :, :3] = blend(fg[:, :, :3], rgb("DFA0B6"), np.clip(0.5 - (d_lip + 2.6 * SS), 0.0, 1.0))
    face_in = np.clip(0.5 - (d_face + 2.6 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    grad = rgb("FFFDF9")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("FCECE2")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], grad, face_in)

    d_trim = sdf_rrect(x, y, cx, cy, hw - 7.5 * SS, hh - 7.5 * SS, r - 6.5 * SS)
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("ECC17B"), np.clip(1.2 * SS - np.abs(d_trim), 0.0, 1.0) * 0.72 * face_in)

    return downsample(composite_over(sh, fg), bw, bh)


def make_close_button() -> Image.Image:
    bw, bh = 112, 112
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 2.0 * SS
    # Rounded octagon SDF
    def oct_sdf(px, py):
        ax, ay = np.abs(px - cx), np.abs(py - cy)
        ri = 43.0 * SS - 10.0 * SS
        d1 = ax - ri
        d2 = ay - ri
        d3 = (ax + ay) * 0.70710678 - ri
        m = np.maximum(np.maximum(d1, d2), d3)
        p1, p2, p3 = np.maximum(d1, 0.0), np.maximum(d2, 0.0), np.maximum(d3, 0.0)
        return np.where(m <= 0.0, m, np.maximum(np.hypot(p1, p2) * 0.55 + p3 * 0.45, m)) - 10.0 * SS

    d_lip = oct_sdf(x, y - 5.0 * SS)
    d_face = oct_sdf(x, y)
    a_all = np.clip(0.5 - np.minimum(d_lip, d_face), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(4 * SS), 3.5 * SS, 0.25, rgb("4D1628"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("5C1830")
    fg[:, :, 3] = a_all * 255.0

    fg[:, :, :3] = blend(fg[:, :, :3], rgb("AE2A58"), np.clip(0.5 - (d_lip + 2.6 * SS), 0.0, 1.0))
    face_in = np.clip(0.5 - (d_face + 2.6 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - 44 * SS)) / (88 * SS), 0.0, 1.0)
    grad = rgb("FF95B6")[None, None, :] * (1.0 - yn[:, :, None]) + rgb("DF3E73")[None, None, :] * yn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], grad, face_in)

    # Thick crisp white rounded X
    s = 16.0 * SS
    d_x1 = sdf_segment(x, y, cx - s, cy - s, cx + s, cy + s) - 5.8 * SS
    d_x2 = sdf_segment(x, y, cx + s, cy - s, cx - s, cy + s) - 5.8 * SS
    d_x = np.minimum(d_x1, d_x2)
    d_x_sh = np.minimum(
        sdf_segment(x, y, cx - s, cy - s + 3 * SS, cx + s, cy + s + 3 * SS),
        sdf_segment(x, y, cx + s, cy - s + 3 * SS, cx - s, cy + s + 3 * SS),
    ) - 5.8 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("8F1E46"), np.clip(0.5 - d_x_sh, 0.0, 1.0) * 0.7)
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(0.5 - d_x, 0.0, 1.0))
    return downsample(composite_over(sh, fg), bw, bh)


# ==================== 6. PROGRESS BAR TRACK & LUMINOUS GLAZED FILLS ====================
def make_bar_bg() -> Image.Image:
    bw, bh = 256, 40
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    d = sdf_rrect(x, y, cx, cy, (bw * 0.5 - 2) * SS, (bh * 0.5 - 2) * SS, 18 * SS)
    a = np.clip(0.5 - d, 0.0, 1.0)
    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("8B4C62")
    fg[:, :, 3] = a * 255.0
    inn = np.clip(0.5 - (d + 2.4 * SS), 0.0, 1.0)
    yn = y / max(1, h - 1)
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("DCC0CE") * (1.0 - yn[:, :, None]) + rgb("F1E1EA") * yn[:, :, None], inn)
    return downsample(fg, bw, bh)


def make_bar_fill(top_hex: str, bot_hex: str) -> Image.Image:
    bw, bh = 256, 32
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    d = sdf_rrect(x, y, cx, cy, (bw * 0.5 - 1) * SS, (bh * 0.5 - 1) * SS, 15 * SS)
    a = np.clip(0.5 - d, 0.0, 1.0)
    fg = np.zeros((h, w, 4), dtype=np.float32)
    yn = y / max(1, h - 1)
    fg[:, :, :3] = rgb(top_hex) * (1.0 - yn[:, :, None]) + rgb(bot_hex) * yn[:, :, None]
    gloss = np.clip((0.46 - yn) * 10.0, 0.0, 1.0) * 0.44
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), gloss)
    fg[:, :, 3] = a * 255.0
    return downsample(fg, bw, bh)


# ==================== 7. BATTLE TRAY HIGH-CONTRAST CANNON BAYS & SLOT PEDESTALS ====================
def make_slot_pedestal(tight: bool = False) -> Image.Image:
    """Rich sculpted warm-ceramic battle shelf slot pedestal (replaces faded pale ghost boxes!)."""
    bw, bh = 136, 152
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 2.0 * SS
    hw, hh, r = 56.0 * SS, 64.0 * SS, 28.0 * SS

    d_lip = sdf_rrect(x, y, cx, cy + 5.0 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    a_all = np.clip(0.5 - np.minimum(d_lip, d_face), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(4 * SS), 3.5 * SS, 0.20, rgb("662B42"))

    if tight:
        c_stroke, c_lip, c_top, c_bot, c_in_rim = rgb("B53064"), rgb("F08CB2"), rgb("FFF2F7"), rgb("FFE0EC"), rgb("FF8CB6")
    else:
        c_stroke, c_lip, c_top, c_bot, c_in_rim = rgb("A06578"), rgb("E5C0B0"), rgb("FFFBF5"), rgb("F7E7DA"), rgb("EBC8B6")

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_all * 255.0
    fg[:, :, :3] = blend(fg[:, :, :3], c_lip, np.clip(0.5 - (d_lip + 2.6 * SS), 0.0, 1.0))

    face_in = np.clip(0.5 - (d_face + 2.6 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_top[None, None, :] * (1.0 - yn[:, :, None]) + c_bot[None, None, :] * yn[:, :, None], face_in)

    # Recessed soft porcelain dish inner ring
    d_dish = sdf_rrect(x, y, cx, cy + 1.0 * SS, hw - 10.0 * SS, hh - 10.0 * SS, r - 8.0 * SS)
    dish_m = np.clip(0.5 - d_dish, 0.0, 1.0) * face_in
    fg[:, :, :3] = blend(fg[:, :, :3], c_in_rim, np.clip(1.6 * SS - np.abs(d_dish), 0.0, 1.0) * 0.72 * face_in)
    # Subtle warm top recessed crescent shadow inside dish
    d_dish_down = sdf_rrect(x, y, cx, cy + 5.0 * SS, hw - 10.0 * SS, hh - 10.0 * SS, r - 8.0 * SS)
    fg[:, :, :3] = blend(fg[:, :, :3], c_lip, dish_m * np.clip(d_dish_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.5, 0.0, 1.0) * 0.32)

    return downsample(composite_over(sh, fg), bw, bh)


def make_queue_bay(kind: str) -> Image.Image:
    """High-contrast 3D glazed ceramic cannon selection bay (replaces washed-out milky white code-drawn boxes!)."""
    bw, bh = 240, 216
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 4.0 * SS
    hw, hh, r = (bw * 0.5 - 8.0) * SS, (bh * 0.5 - 12.0) * SS, 32.0 * SS

    if kind == "merge":
        c_stroke, c_lip, c_top, c_bot, c_trim = rgb("7A1A42"), rgb("E04682"), rgb("FFF5F9"), rgb("FFD4E5"), rgb("FF82B2")
    elif kind == "match":
        c_stroke, c_lip, c_top, c_bot, c_trim = rgb("7C4204"), rgb("E89A22"), rgb("FFFDF2"), rgb("FFE9B2"), rgb("F5B838")
    else:  # warm tactile patisserie ceramic bay (vivid & inviting, ZERO faded white!)
        c_stroke, c_lip, c_top, c_bot, c_trim = rgb("7F465C"), rgb("D9A598"), rgb("FFFDF9"), rgb("F8E7DA"), rgb("EAC3AE")

    d_lip = sdf_rrect(x, y, cx, cy + 7.5 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    a_all = np.clip(0.5 - np.minimum(d_lip, d_face), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(5.5 * SS), 4.5 * SS, 0.24, rgb("422034"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_all * 255.0

    fg[:, :, :3] = blend(fg[:, :, :3], c_lip, np.clip(0.5 - (d_lip + 3.0 * SS), 0.0, 1.0))
    face_in = np.clip(0.5 - (d_face + 3.0 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_top[None, None, :] * (1.0 - yn[:, :, None]) + c_bot[None, None, :] * yn[:, :, None], face_in)

    # Crisp top gloss highlight + decorative inner frame rim
    d_down = sdf_rrect(x, y, cx, cy + 3.0 * SS, hw - 3.0 * SS, hh - 3.0 * SS, r - 3.0 * SS)
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), face_in * np.clip(d_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.5, 0.0, 1.0) * 0.88)
    d_trim = sdf_rrect(x, y, cx, cy, hw - 10.0 * SS, hh - 10.0 * SS, r - 8.0 * SS)
    fg[:, :, :3] = blend(fg[:, :, :3], c_trim, np.clip(1.4 * SS - np.abs(d_trim), 0.0, 1.0) * 0.78 * face_in)

    return downsample(composite_over(sh, fg), bw, bh)


def sdf_triangle_right(x: np.ndarray, y: np.ndarray, ax: float, ay: float, bx: float, by: float, cx: float, cy: float) -> np.ndarray:
    e0 = sdf_segment(x, y, ax, ay, bx, by)
    e1 = sdf_segment(x, y, bx, by, cx, cy)
    e2 = sdf_segment(x, y, cx, cy, ax, ay)
    d = np.minimum(np.minimum(e0, e1), e2)
    s0 = (bx - ax) * (y - ay) - (by - ay) * (x - ax)
    s1 = (cx - bx) * (y - by) - (cy - by) * (x - bx)
    s2 = (ax - cx) * (y - cy) - (ay - cy) * (x - cx)
    inside = ((s0 >= 0) & (s1 >= 0) & (s2 >= 0)) | ((s0 <= 0) & (s1 <= 0) & (s2 <= 0))
    return np.where(inside, -d, d)


def make_play_jewel() -> Image.Image:
    """
    4x supersampled Honey-Gold & Ivory-Cream circular Play Medallion (128x128).
    Replaces flat Unicode ▶ on the Home Hero Play CTA & Pause Resume buttons!
    """
    bw, bh = 128, 128
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 2.0 * SS
    dx, dy = x - cx, y - cy
    rad = np.hypot(dx, dy)

    R = 50.0 * SS
    d_lip = np.hypot(dx, dy - 5.2 * SS) - R
    d_face = rad - R
    a_all = np.clip(0.5 - np.minimum(d_lip, d_face), 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(5.0 * SS), 5.0 * SS, 0.32, rgb("52142D"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = rgb("8C4508")  # warm refined caramel outline
    fg[:, :, 3] = a_all * 255.0

    # 3D honey-caramel bottom lip
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("D47E14"), np.clip(0.5 - (d_lip + 2.4 * SS), 0.0, 1.0))

    # Outer glossy golden candy medallion body
    face_in = np.clip(0.5 - (d_face + 2.4 * SS), 0.0, 1.0)
    yn = np.clip((y - (cy - R)) / (2.0 * R), 0.0, 1.0)
    t1 = np.clip(yn / 0.48, 0.0, 1.0)[:, :, None]
    t2 = np.clip((yn - 0.48) / 0.52, 0.0, 1.0)[:, :, None]
    gold_grad = np.where(
        yn[:, :, None] <= 0.48,
        rgb("FFF6B8") * (1.0 - t1) + rgb("FFC63A") * t1,
        rgb("FFC63A") * (1.0 - t2) + rgb("E88D10") * t2,
    )
    fg[:, :, :3] = blend(fg[:, :, :3], gold_grad, face_in)

    # Delicate creamy-white inner bezel ring
    d_ring = np.abs(rad - 41.5 * SS) - 2.4 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFBE6"), np.clip(0.5 - d_ring, 0.0, 1.0) * 0.78 * face_in)

    # Top domed glass specular crescent + bottom bounce glow
    d_gloss = np.hypot(dx / (32.0 * SS), (dy + 22.0 * SS) / (15.0 * SS)) - 1.0
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(-d_gloss * 2.8, 0.0, 1.0) * 0.36 * face_in)
    bot_bounce = face_in * np.clip((rad - 34.0 * SS) / (12.0 * SS), 0.0, 1.0) * np.clip((yn - 0.65) * 3.0, 0.0, 1.0) * 0.40
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFF3B0"), bot_bounce)

    # Plump softly-rounded Ivory-White jewel Play arrow centered optically (+3px right)
    px_c = cx + 3.5 * SS
    py_c = cy + 0.5 * SS
    d_tri = sdf_triangle_right(
        x, y,
        px_c - 15.0 * SS, py_c - 17.5 * SS,
        px_c + 18.0 * SS, py_c,
        px_c - 15.0 * SS, py_c + 17.5 * SS,
    ) - 5.2 * SS
    d_tri_sh = sdf_triangle_right(
        x, y - 3.6 * SS,
        px_c - 15.0 * SS, py_c - 17.5 * SS,
        px_c + 18.0 * SS, py_c,
        px_c - 15.0 * SS, py_c + 17.5 * SS,
    ) - 5.2 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("AE5506"), np.clip(1.4 - d_tri_sh / (2.2 * SS), 0.0, 1.0) * 0.42 * face_in)

    tri_in = np.clip(0.5 - d_tri, 0.0, 1.0) * face_in
    tyn = np.clip((y - (py_c - 21.0 * SS)) / (42.0 * SS), 0.0, 1.0)
    tri_col = rgb("FFFFFF")[None, None, :] * (1.0 - tyn[:, :, None]) + rgb("FFF3D6")[None, None, :] * tyn[:, :, None]
    fg[:, :, :3] = blend(fg[:, :, :3], tri_col, tri_in)

    # Cute top-left specular candy pearl glint
    g1 = np.hypot(x - (cx - 24.0 * SS), y - (cy - 26.0 * SS)) - 4.2 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(0.5 - g1, 0.0, 1.0) * 0.85 * face_in)

    return downsample(composite_over(sh, fg), bw, bh)


def make_booster_pad(kind: str) -> Image.Image:
    """
    4x supersampled 3D Candy-Ceramic Battle Booster Pad (240x128, 9-slice 40,38,40,46).
    Distinct binary visual affordance:
      - stock:  glazed buttercream-porcelain 3D tile (pairs with emerald xN badge)
      - ad:     vibrant emerald-jade 3D video-ad tile (pairs with white cinema-clapper icon)
      - urgent: radiant rose-gold 3D tile (Frost Hammer when Frost Slot is active)
    """
    bw, bh = 240, 128
    w, h = bw * SS, bh * SS
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5 - 5.5 * SS
    hw, hh, r = (bw * 0.5 - 8.0) * SS, (bh * 0.5 - 13.5) * SS, 32.0 * SS

    if kind == "ad":
        c_top, c_mid, c_bot = rgb("79F2BD"), rgb("26BF82"), rgb("118F5D")
        c_lip, c_stroke, c_trim = rgb("0A6844"), rgb("093E2A"), rgb("D4FFE9")
    elif kind == "urgent":
        c_top, c_mid, c_bot = rgb("FFE39C"), rgb("FF7A88"), rgb("DB3B6C")
        c_lip, c_stroke, c_trim = rgb("9E1D49"), rgb("5C102B"), rgb("FFF2BA")
    else:  # stock: warm sculpted porcelain-cream candy ceramic
        c_top, c_mid, c_bot = rgb("FFFFFF"), rgb("FFF6EB"), rgb("F4DFCE")
        c_lip, c_stroke, c_trim = rgb("D29B8C"), rgb("753A50"), rgb("E8BA94")

    d_lip = sdf_rrect(x, y, cx, cy + 8.5 * SS, hw, hh, r)
    d_face = sdf_rrect(x, y, cx, cy, hw, hh, r)
    d_all = np.minimum(d_lip, d_face)
    a_all = np.clip(0.5 - d_all, 0.0, 1.0)
    sh = soft_shadow_from_alpha(a_all, 0, int(5.5 * SS), 4.8 * SS, 0.28, rgb("42162A"))

    fg = np.zeros((h, w, 4), dtype=np.float32)
    fg[:, :, :3] = c_stroke
    fg[:, :, 3] = a_all * 255.0

    # Deep sculpted 3D bottom lip
    lip_in = np.clip(0.5 - (d_lip + 2.8 * SS), 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_lip, lip_in)

    # Face contour & 3-stop porcelain/candy glaze
    face_outer = np.clip(0.5 - d_face, 0.0, 1.0)
    fg[:, :, :3] = blend(fg[:, :, :3], c_stroke, face_outer * 0.55)
    face_in = np.clip(0.5 - (d_face + 2.8 * SS), 0.0, 1.0)

    yn = np.clip((y - (cy - hh)) / (2.0 * hh), 0.0, 1.0)
    t1 = np.clip(yn / 0.48, 0.0, 1.0)[:, :, None]
    t2 = np.clip((yn - 0.48) / 0.52, 0.0, 1.0)[:, :, None]
    grad = np.where(
        yn[:, :, None] <= 0.48,
        c_top * (1.0 - t1) + c_mid * t1,
        c_mid * (1.0 - t2) + c_bot * t2,
    )
    fg[:, :, :3] = blend(fg[:, :, :3], grad, face_in)

    # Upper ceramic glass sheen (uniform horizontally for crisp 9-slice scaling!)
    gloss_strength = 0.24 if kind != "stock" else 0.36
    varnish = face_in * np.clip((0.44 - yn) * 10.0, 0.0, 1.0) * gloss_strength * (0.45 + 0.55 * (1.0 - yn / 0.44))
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), varnish)

    # Crisp top crescent rim highlight
    d_down = sdf_rrect(x, y, cx, cy + 3.0 * SS, hw - 2.8 * SS, hh - 2.8 * SS, r - 2.8 * SS)
    top_rim = face_in * np.clip(d_down + 0.5, 0.0, 1.0) * np.clip(1.0 - yn * 2.6, 0.0, 1.0) * 0.85
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), top_rim)

    # Fine decorative inner hairline frame
    d_trim = sdf_rrect(x, y, cx, cy, hw - 9.0 * SS, hh - 9.0 * SS, max(10.0 * SS, r - 8.0 * SS))
    fg[:, :, :3] = blend(fg[:, :, :3], c_trim, np.clip(1.3 * SS - np.abs(d_trim), 0.0, 1.0) * 0.72 * face_in)

    # Top-left glossy pearl capsule highlight inside 40px 9-slice corner
    g1 = sdf_segment(x, y, 21.0 * SS, 19.0 * SS, 31.0 * SS, 17.5 * SS) - 3.2 * SS
    fg[:, :, :3] = blend(fg[:, :, :3], rgb("FFFFFF"), np.clip(0.6 - g1, 0.0, 1.0) * 0.68 * face_in)

    return downsample(composite_over(sh, fg), bw, bh)


def main() -> None:
    assets: dict[str, Image.Image] = {
        "ui_panel_modal": make_modal_panel(),
        "ui_banner_rose": make_ribbon_banner("rose"),
        "ui_banner_gold": make_ribbon_banner("gold"),
        "ui_card_cream": make_pastry_card("cream"),
        "ui_card_active": make_pastry_card("active"),
        "ui_card_gold": make_pastry_card("gold"),
        "ui_well_inset": make_inset_well(),
        "ui_pill_hud": make_hud_pill(),
        "ui_dock_bar": make_dock_bar(),
        "ui_hero_crest": make_hero_crest(),
        "ui_widget_badge": make_widget_badge(),
        "ui_btn_close": make_close_button(),
        "ui_bar_bg": make_bar_bg(),
        "ui_bar_rose": make_bar_fill("FF9DC0", "E63E7A"),
        "ui_bar_gold": make_bar_fill("FFE882", "E69314"),
        "ui_bar_mint": make_bar_fill("8EF2CE", "22A87A"),
        "ui_slot_pedestal": make_slot_pedestal(False),
        "ui_slot_pedestal_tight": make_slot_pedestal(True),
        "ui_queue_bay": make_queue_bay("normal"),
        "ui_queue_bay_match": make_queue_bay("match"),
        "ui_queue_bay_merge": make_queue_bay("merge"),
        "ui_booster_pad_stock": make_booster_pad("stock"),
        "ui_booster_pad_ad": make_booster_pad("ad"),
        "ui_booster_pad_urgent": make_booster_pad("urgent"),
        "icon_play_jewel": make_play_jewel(),
    }
    for bname in BUTTON_THEMES:
        assets[f"ui_btn_{bname}"] = make_glazed_button(bname)

    total_bytes = 0
    for name, im in assets.items():
        p = OUT / f"{name}.png"
        im.save(p, format="PNG", optimize=True)
        sz = p.stat().st_size
        total_bytes += sz
        print(f"Saved {name}.png ({im.size[0]}x{im.size[1]}): {sz} bytes")

    print(f"\nTotal 4x 9-Slice UI Kit: {len(assets)} files, {total_bytes / 1024:.1f} KB")

    # Build a dark-slate QA contact sheet so we inspect every single UI piece visually!
    sheet = Image.new("RGB", (1100, 960), (42, 34, 44))
    placements = [
        ("ui_panel_modal", (20, 20), (260, 300)),
        ("ui_banner_rose", (300, 20), (380, 86)),
        ("ui_banner_gold", (700, 20), (380, 86)),
        ("ui_card_cream", (300, 126), (240, 134)),
        ("ui_card_active", (560, 126), (240, 134)),
        ("ui_card_gold", (820, 126), (240, 134)),
        ("ui_dock_bar", (20, 340), (480, 152)),
        ("ui_hero_crest", (520, 340), (150, 150)),
        ("ui_widget_badge", (690, 340), (136, 136)),
        ("ui_btn_close", (848, 352), (104, 104)),
        ("ui_pill_hud", (20, 514), (260, 88)),
        ("ui_well_inset", (300, 514), (160, 160)),
        ("ui_bar_bg", (484, 514), (256, 40)),
        ("ui_bar_rose", (484, 566), (256, 32)),
        ("ui_bar_gold", (484, 610), (256, 32)),
        ("ui_bar_mint", (484, 654), (256, 32)),
    ]
    for name, pos, sz in placements:
        t = assets[name].resize(sz, Image.Resampling.LANCZOS)
        sheet.paste(t, pos, t)
    for i, bname in enumerate(["rose", "gold", "mint", "sky", "purple", "cream", "grey"]):
        row, col = divmod(i, 4)
        t = assets[f"ui_btn_{bname}"].resize((240, 112), Image.Resampling.LANCZOS)
        sheet.paste(t, (20 + col * 265, 710 + row * 122), t)

    qa_path = ROOT / "tools" / "_qa_ui_kit_9slice.png"
    sheet.save(qa_path)
    print(f"Saved QA contact sheet: {qa_path}")


if __name__ == "__main__":
    main()
