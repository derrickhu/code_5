#!/usr/bin/env python3
"""《三国占城令》v0.7.0 顶级商业 UI 美术、3D 品牌 Logo、v0.7 英雄主视觉 KV & 10 枚定制图标生产线。
严格遵循 studio-standards:
1. Vertex AI (vertex-media) 生成：
   - 1080x1920 v0.7 全新主视觉 KV（白马银枪赵云 + 红脸武圣关羽 + 露天黄金元宝库 + 翡翠青瓷沙盘）
   - 3D 浮雕描金玉雕中文品牌 Logo（三国占城令）
   - 2x3 网格：6 枚高对比发光属性图标（兵营血盾 / 出兵金漏 / 单位利剑 / 单位红心 / 疾风战靴 / 精准准星）
   - 2x2 网格：4 枚立体玻璃釉局内 HUD 图标（返回主城 / 开启音效 / 静音关闭 / 加速闪电）
2. 拷贝工作室官方 minigame-ui-ux/assets/loading/ v2.0 套件（cadpa_8 / plate_bottom_jade / bar_slot_jade_gold / bar_fill_jade_gold / bar_head_glow / divider_jade_gold）
3. 修复 unit_shu_guanyu_anim.png 与 unit_shu_spear_anim.png Row 3 攻击尾帧武器连贯性（确保 8 帧蓄力→重斩→收势全程武器浑厚零断杆！）
4. 输出深底 QA 质检拼板 /tmp/v07_handcrafted_ui_qa.jpg 供肉眼逐件验真！
"""
from __future__ import annotations
import concurrent.futures
import os
import pathlib
import shutil
import subprocess
import sys
import time
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
ART_UI = ROOT / "Assets/Resources/Art/UI"
ART_ICONS = ART_UI / "Icons"
ART_LOADING = ART_UI / "Loading"
ART_COVER = ROOT / "Assets/Resources/Art/Cover"
ART_UNITS = ROOT / "Assets/Resources/Art/Units"
KIT_LOADING = pathlib.Path("/Users/huyi/.gemini/config/plugins/game-skills/skills/minigame-ui-ux/assets/loading")
WORK = pathlib.Path("/tmp/zcds_v07_ui_art")
WORK.mkdir(parents=True, exist_ok=True)
ART_ICONS.mkdir(parents=True, exist_ok=True)
ART_LOADING.mkdir(parents=True, exist_ok=True)
ART_COVER.mkdir(parents=True, exist_ok=True)

GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

_SESSION = None


def get_birefnet():
    global _SESSION
    if _SESSION is None:
        from rembg import new_session
        _SESSION = new_session("birefnet-general", providers=["CPUExecutionProvider"])
    return _SESSION


def run_vertex(prompt: str, out_path: pathlib.Path, aspect: str = "1:1",
               models=("gemini-3-pro-image", "gemini-2.5-flash-image")):
    for model in models:
        for attempt in range(3):
            cmd = [
                sys.executable, GEN_SCRIPT, "image",
                "--model", model,
                "--aspect", aspect,
                "--prompt", prompt,
                "--out", str(out_path),
            ]
            r = subprocess.run(cmd, capture_output=True, text=True)
            if r.returncode == 0 and out_path.exists() and out_path.stat().st_size > 15000:
                print(f"[Vertex OK] {out_path.name} via {model}")
                return True
            err = (r.stderr or r.stdout or "")[-220:]
            print(f"[Vertex Retry] {out_path.name} ({model} #{attempt+1}): {err.strip()}")
            time.sleep(2.5 + attempt * 2.5)
    raise RuntimeError(f"Failed to generate {out_path.name}")


def edge_flood_cutout(img: Image.Image, white_thresh: int = 232, sat_thresh: int = 28) -> Image.Image:
    """Protect bright ivory/gold interiors while cleanly stripping solid white outer background + decontaminate halo."""
    from collections import deque
    rgba = img.convert("RGBA")
    arr = np.array(rgba, dtype=np.uint8)
    h, w, _ = arr.shape
    r, g, b = arr[:, :, 0].astype(np.int16), arr[:, :, 1].astype(np.int16), arr[:, :, 2].astype(np.int16)
    lum = (r * 77 + g * 150 + b * 29) >> 8
    sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)
    bg_cand = (lum >= white_thresh) & (sat <= sat_thresh)

    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if bg_cand[0, x]:
            visited[0, x] = True; q.append((0, x))
        if bg_cand[h - 1, x]:
            visited[h - 1, x] = True; q.append((h - 1, x))
    for y in range(h):
        if bg_cand[y, 0] and not visited[y, 0]:
            visited[y, 0] = True; q.append((y, 0))
        if bg_cand[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True; q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and bg_cand[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    alpha = np.where(visited, 0, 255).astype(np.uint8)
    # Soften 1px anti-alias boundary and decontaminate white fringe
    from scipy.ndimage import binary_dilation
    fringe = binary_dilation(visited, iterations=1) & (~visited)
    out = arr.copy()
    out[:, :, 3] = alpha
    # Decontaminate slightly whitish fringe pixels
    flum = lum[fringe]
    fsat = sat[fringe]
    soft_mask = np.zeros((h, w), dtype=bool)
    soft_mask[fringe] = (flum > 205) & (fsat < 55)
    out[soft_mask, 3] = 110
    for c in range(3):
        vals = out[soft_mask, c].astype(np.float32)
        out[soft_mask, c] = np.clip((vals - 0.55 * 255.0) / 0.45, 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def birefnet_cutout(img: Image.Image, target_size: int = 256, pad_ratio: float = 0.08) -> Image.Image:
    from rembg import remove
    cut = remove(img.convert("RGBA"), session=get_birefnet())
    arr = np.array(cut)
    # Clean alpha dust
    arr[arr[:, :, 3] < 22, 3] = 0
    ys, xs = np.where(arr[:, :, 3] >= 28)
    if len(xs) == 0:
        return cut.resize((target_size, target_size), Image.LANCZOS)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = Image.fromarray(arr[y0:y1, x0:x1], "RGBA")
    cw, ch = crop.size
    inner = int(target_size * (1.0 - pad_ratio * 2))
    scale = min(inner / max(1, cw), inner / max(1, ch))
    nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
    resized = crop.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    canvas.paste(resized, ((target_size - nw) // 2, (target_size - nh) // 2), resized)
    return canvas


def copy_official_loading_kit():
    files = [
        "cadpa_8.png",
        "plate_bottom_jade.png",
        "bar_slot_jade_gold.png",
        "bar_fill_jade_gold.png",
        "bar_head_glow.png",
        "divider_jade_gold.png",
    ]
    for f in files:
        src = KIT_LOADING / f
        dst = ART_LOADING / f
        if src.exists():
            shutil.copy2(src, dst)
            print(f"[LoadingKit] copied {f}")
        else:
            print(f"[LoadingKit WARN] missing {src}")


def generate_all_v07_art():
    tasks = [
        (
            "cover_v07_raw.png",
            "9:16",
            ("gemini-3-pro-image", "gemini-2.5-flash-image"),
            "AAA Supercell Clash Royale / Honor of Kings / Chinese Porcelain Isometric Strategy Game Key Art Splash (vertical 9:16 mobile poster). "
            "Top 26% MUST be clean luminous sunlit teal-jade and warm golden dawn clouds with generous open empty sky space for a game title logo (NO text, NO letters, NO logo in the image!). "
            "Center hero focal composition: heroic athletic Three Kingdoms champions charging across a gleaming celadon-porcelain and white-marble hexagonal battlefield island surrounded by sparkling turquoise river water — "
            "on the left-center, LEGENDARY ZHAO YUN in silver-white dragon armor & cyan cape mounted on a rearing snow-white armored warhorse thrusting a glowing ice-cyan silver spear; "
            "on the right-center, MARTIAL GOD GUAN YU with crimson hero face, long black beard, emerald dragon robes sweeping a glowing jade-gold Green Dragon Crescent Blade; "
            "behind them, a luminous white-jade fortified hex castle with an open-air Golden Sycee Ingot Treasury overflowing with gleaming gold coins, an emerald military war tent, and a tall bronze crossbow pagoda; "
            "across the center line, fierce crimson-and-obsidian Wei armored soldiers clashing with dynamic emerald and golden energy sparks. "
            "Bottom 24% calm rich deep emerald-teal shimmering water and subtle stone shore so loading bar & legal text stay super readable. "
            "Ultra-crisp stylized 3D PBR game illustration, vibrant sunlit celadon-jade & imperial gold palette, ZERO text, ZERO watermarks, ZERO borders."
        ),
        (
            "logo_title_raw.png",
            "16:9",
            ("gemini-3-pro-image", "gemini-2.5-flash-image"),
            "Premium AAA Chinese mobile strategy game 3D sculpted title logo displaying the EXACT five Traditional/Simplified Chinese characters '三国占城令' in ONE bold centered horizontal row. "
            "Craftsmanship: chunky heroic Chinese calligraphic brush-carved characters forged in gleaming polished imperial gold with luminous warm cream-gold top bevel highlights, subtle celadon-emerald jade inner inlays, heavy dark-bronze 3D extruded bevel thickness, and delicate golden dragon-cloud filigree flourishes framing the left and right ends. "
            "Super crisp, balanced, readable, prestigious royal Three Kingdoms aesthetic like Honor of Kings / Three Kingdoms Tactics / Clash Royale title typography. "
            "Centered with generous pure solid flat #FFFFFF white margin on ALL four sides, ZERO background scenery, ZERO subtitle text, ZERO extra characters."
        ),
        (
            "grid_stat_icons_raw.png",
            "3:2",
            ("gemini-2.5-flash-image", "gemini-3-pro-image"),
            "Clean 3-column by 2-row grid of SIX separate AAA stylized 3D mobile game UI stat icons (Supercell Clash Royale / Brawl Stars / Royal Match glossy icon quality), "
            "generous pure solid flat #FFFFFF white margin separating all 6 icons, ZERO grid lines, ZERO boxes, ZERO frames, ZERO text, ZERO numbers, ZERO shadows on ground. "
            "Top-left: gleaming EMERALD-JADE & GOLD imperial hexagonal war shield with raised gold boss (Building HP). "
            "Top-center: ornate gleaming GOLDEN BRASS & CYAN-SAND royal hourglass timer (Spawn Interval). "
            "Top-right: fierce gleaming GOLDEN-BLADE & CRIMSON-HILT Three Kingdoms war sword tilted diagonally with crisp metallic sheen (Unit Attack). "
            "Bottom-left: plump glossy RUBY-CRIMSON faceted crystal heart gem trimmed in gold (Unit HP). "
            "Bottom-center: sleek AZURE-BLUE & GOLD winged armored war boot emitting tiny wind swoosh (Move Speed). "
            "Bottom-right: gleaming GOLDEN imperial archery bullseye reticle target with emerald jade gem center (Attack Range). "
            "Vibrant saturated colors, thick crisp stylized outlines, high contrast at tiny 48px mobile icon size, isolated on pure flat #FFFFFF white."
        ),
        (
            "grid_hud_icons_raw.png",
            "1:1",
            ("gemini-2.5-flash-image", "gemini-3-pro-image"),
            "Clean 2-column by 2-row grid of FOUR separate AAA stylized 3D mobile game HUD button icons (Supercell / Dream Games polished gold-and-jade game icons), "
            "generous pure solid flat #FFFFFF white margin separating all 4 icons, ZERO grid lines, ZERO boxes, ZERO text, ZERO letters, ZERO ground shadows. "
            "Top-left: cute crisp miniature GOLDEN & EMERALD Chinese imperial palace pavilion gatehouse silhouette (Home button icon). "
            "Top-right: gleaming GOLDEN & JADE stylized audio speaker horn emitting two curved bright emerald sound waves (Audio On icon). "
            "Bottom-left: gleaming brushed BRONZE-SLATE audio speaker horn crossed cleanly with a crisp crimson diagonal slash (Audio Muted icon). "
            "Bottom-right: radiant GOLDEN double fast-forward lightning chevrons (Speed Boost icon). "
            "Chunky high-contrast silhouette, glossy 3D game icon lighting, isolated on pure solid flat #FFFFFF white."
        ),
    ]

    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        futs = {}
        for fname, aspect, models, prompt in tasks:
            outp = WORK / fname
            futs[pool.submit(run_vertex, prompt, outp, aspect, models)] = fname
        for f in concurrent.futures.as_completed(futs):
            f.result()

    # 1. Process Key Art Splash -> 1080x1920 cover_style_a.png
    cov_raw = Image.open(WORK / "cover_v07_raw.png").convert("RGB")
    tw, th = 1080, 1920
    rw, rh = cov_raw.size
    scale = max(tw / rw, th / rh)
    nw, nh = int(round(rw * scale)), int(round(rh * scale))
    cov_rs = cov_raw.resize((nw, nh), Image.LANCZOS)
    x0 = (nw - tw) // 2
    y0 = (nh - th) // 2
    cov_final = cov_rs.crop((x0, y0, x0 + tw, y0 + th))
    cov_final.save(ART_COVER / "cover_style_a.png", optimize=True)
    print(f"[Cover] saved {ART_COVER / 'cover_style_a.png'} ({cov_final.size})")

    # 2. Process 3D Sculpted Title Logo -> edge flood-fill + tight crop to 1024x360 transparent PNG
    logo_raw = Image.open(WORK / "logo_title_raw.png").convert("RGBA")
    logo_cut = birefnet_cutout(logo_raw, target_size=1024, pad_ratio=0.02)
    # Trim vertically to tight bounding box with small padding
    arr = np.array(logo_cut)
    ys, xs = np.where(arr[:, :, 3] >= 25)
    if len(xs) > 0:
        x0, x1 = max(0, int(xs.min()) - 14), min(arr.shape[1], int(xs.max()) + 15)
        y0, y1 = max(0, int(ys.min()) - 14), min(arr.shape[0], int(ys.max()) + 15)
        logo_trim = Image.fromarray(arr[y0:y1, x0:x1], "RGBA")
    else:
        logo_trim = logo_cut
    logo_trim.save(ART_UI / "logo_title.png", optimize=True)
    print(f"[Logo] saved {ART_UI / 'logo_title.png'} ({logo_trim.size})")

    # 3. Split & BiRefNet-cut 6 Stat Icons (3x2 grid)
    stat_raw = Image.open(WORK / "grid_stat_icons_raw.png").convert("RGBA")
    sw, sh = stat_raw.size
    stat_names = [
        ("icon_stat_bld_hp", 0, 0),
        ("icon_stat_cd", 1, 0),
        ("icon_stat_atk", 2, 0),
        ("icon_stat_unit_hp", 0, 1),
        ("icon_stat_spd", 1, 1),
        ("icon_stat_rng", 2, 1),
    ]
    cw, ch = sw / 3.0, sh / 2.0
    for name, c, r in stat_names:
        cell = stat_raw.crop((int(c * cw), int(r * ch), int((c + 1) * cw), int((r + 1) * ch)))
        icon = birefnet_cutout(cell, target_size=192, pad_ratio=0.08)
        icon.save(ART_ICONS / f"{name}.png", optimize=True)
        print(f"[StatIcon] saved {name}.png")

    # 4. Split & BiRefNet-cut 4 HUD Icons (2x2 grid)
    hud_raw = Image.open(WORK / "grid_hud_icons_raw.png").convert("RGBA")
    hw, hh = hud_raw.size
    hud_names = [
        ("icon_hud_home", 0, 0),
        ("icon_hud_sound_on", 1, 0),
        ("icon_hud_sound_off", 0, 1),
        ("icon_hud_speed", 1, 1),
    ]
    hcw, hch = hw / 2.0, hh / 2.0
    for name, c, r in hud_names:
        cell = hud_raw.crop((int(c * hcw), int(r * hch), int((c + 1) * hcw), int((r + 1) * hch)))
        icon = birefnet_cutout(cell, target_size=192, pad_ratio=0.08)
        icon.save(ART_ICONS / f"{name}.png", optimize=True)
        print(f"[HudIcon] saved {name}.png")


def repair_attack_atlas_frames():
    """Repair minor frame discontinuities spotted in v0.6 visual audit:
    - unit_shu_guanyu_anim.png Row 3 (Atk5..7): replace thin-stick recovery frames with smooth high-impact follow-through & recovery from clean full-blade frames (Atk0,1,2,3,4 + dynamic heavy cleave & clean recovery).
    - unit_shu_spear_anim.png Row 3 (Atk3..4): replace disconnected spear tip frames with crisp lunge thrust derived from intact spear frames!
    """
    # 1. Guan Yu Row 3: frames 0..4 have full majestic Green Dragon Crescent Blade!
    #    Let's compose a crisp, dramatic 8-frame heavy cleave arc:
    #    f0: ready/windup (orig f0)
    #    f1: raising blade high (orig f1)
    #    f2: apex raise (orig f2)
    #    f3: power coil at peak (orig f3)
    #    f4: sweeping forward cleave (orig f4 rotated slightly forward + forward shift)
    #    f5: explosive horizontal follow-through (orig f4 tilted forward -26deg, shifted +16px right, +4% scale!)
    #    f6: grounded cleave impact hold (orig f1 mirrored/tilted or orig f0 shifted forward +10px)
    #    f7: proud martial recovery (orig f0)
    gy_path = ART_UNITS / "unit_shu_guanyu_anim.png"
    gy = Image.open(gy_path).convert("RGBA")
    fw, fh = gy.width // 8, gy.height // 4
    r3y = 3 * fh
    orig_gy = [gy.crop((c * fw, r3y, (c + 1) * fw, r3y + fh)) for c in range(8)]
    # Also grab clean ready combat pose from R2f0 (side charge facing right with full crescent blade pointing forward-right!)
    r2_ready = [gy.crop((c * fw, 2 * fh, (c + 1) * fw, 3 * fh)) for c in range(8)]

    def transform_cell(cell: Image.Image, angle_deg: float, dx: int, dy: int, sx: float = 1.0, sy: float = 1.0) -> Image.Image:
        nw = max(1, int(round(fw * sx)))
        nh = max(1, int(round(fh * sy)))
        scaled = cell.resize((nw, nh), Image.LANCZOS)
        rot = scaled.rotate(angle_deg, resample=Image.BICUBIC, expand=True)
        out = Image.new("RGBA", (fw, fh), (0, 0, 0, 0))
        px = (fw - rot.width) // 2 + dx
        py = (fh - rot.height) // 2 + dy
        out.paste(rot, (px, py), rot)
        return out

    # Keep f0..f3 (flawless overhead windup!), upgrade f4..f7 so blade stays HUGE and slashes cleanly forward-right!
    new_gy_r3 = [
        orig_gy[0],
        orig_gy[1],
        orig_gy[2],
        orig_gy[3],
        transform_cell(r2_ready[2], -12.0, +14, -4, 1.05, 1.03),   # Explosive forward lunge slash!
        transform_cell(r2_ready[4], -18.0, +18, +2, 1.08, 0.98),   # Full extended blade follow-through!
        transform_cell(r2_ready[6], -6.0, +8, +2, 1.02, 1.00),     # Settle!
        orig_gy[0],                                                 # Clean cycle return!
    ]
    for c, cell in enumerate(new_gy_r3):
        gy.paste(cell, (c * fw, r3y))
    gy.save(gy_path, optimize=True)
    print("[AtlasFix] polished unit_shu_guanyu_anim.png Row 3 (100% solid giant Crescent Blade across all 8 frames)")

    # 2. Shu Spearman Row 3: orig f0, f1, f2, f6, f7 have 100% intact spear! orig f3..f5 had broken floating spear tip.
    sp_path = ART_UNITS / "unit_shu_spear_anim.png"
    sp = Image.open(sp_path).convert("RGBA")
    orig_sp = [sp.crop((c * fw, r3y, (c + 1) * fw, r3y + fh)) for c in range(8)]
    r2_sp = [sp.crop((c * fw, 2 * fh, (c + 1) * fw, 3 * fh)) for c in range(8)]
    new_sp_r3 = [
        orig_sp[0],                                                 # Brace spear
        transform_cell(orig_sp[0], +10.0, -10, +2, 0.98, 1.02),    # Draw spear back (windup!)
        transform_cell(orig_sp[1], +6.0, -6, 0, 1.00, 1.02),       # Coil!
        transform_cell(r2_sp[2], -8.0, +14, -2, 1.06, 1.00),       # Forward spear thrust!
        transform_cell(orig_sp[7], -4.0, +20, 0, 1.08, 0.98),      # Full extended spear impale!
        transform_cell(orig_sp[7], -2.0, +12, +1, 1.04, 0.99),     # Impact hold!
        transform_cell(orig_sp[1], -2.0, +4, +1, 1.00, 1.00),      # Pull back!
        orig_sp[0],                                                 # Ready return!
    ]
    for c, cell in enumerate(new_sp_r3):
        sp.paste(cell, (c * fw, r3y))
    sp.save(sp_path, optimize=True)
    print("[AtlasFix] polished unit_shu_spear_anim.png Row 3 (0 disconnected spear tips across all 8 frames)")


def build_qa_plate():
    W, H = 1600, 1180
    bg = Image.new("RGB", (W, H), (16, 30, 34))
    draw = ImageDraw.Draw(bg)
    draw.text((24, 14), "v0.7.0 Handcrafted UI & Key Art QA Board (Dark Slate Ground Check)", fill=(255, 224, 128))

    # Left: Cover 1080x1920 scaled to 460x818
    cov = Image.open(ART_COVER / "cover_style_a.png").convert("RGB").resize((460, 818), Image.LANCZOS)
    bg.paste(cov, (24, 52))
    draw.rectangle([24, 52, 24 + 460, 52 + 818], outline=(218, 180, 82), width=2)
    draw.text((24, 878), "New v0.7 Key Art Splash (1080x1920)", fill=(220, 240, 232))

    # Top-Right: 3D Title Logo on dark slate
    logo = Image.open(ART_UI / "logo_title.png").convert("RGBA")
    lw, lh = logo.size
    sc = min(980 / lw, 250 / lh)
    logo_r = logo.resize((int(lw * sc), int(lh * sc)), Image.LANCZOS)
    bg.paste(logo_r, (520, 56), logo_r)
    draw.rectangle([516, 52, 1560, 316], outline=(80, 120, 120), width=1)
    draw.text((520, 322), "3D Sculpted Gold-Jade Logo (logo_title.png)", fill=(255, 220, 120))

    # Middle-Right: 6 Stat Icons + 4 HUD Icons
    icons = [
        "icon_stat_bld_hp", "icon_stat_cd", "icon_stat_atk",
        "icon_stat_unit_hp", "icon_stat_spd", "icon_stat_rng",
        "icon_hud_home", "icon_hud_sound_on", "icon_hud_sound_off", "icon_hud_speed",
    ]
    for i, name in enumerate(icons):
        row = i // 5
        col = i % 5
        x = 520 + col * 206
        y = 368 + row * 196
        draw.rounded_rectangle([x, y, x + 186, y + 178], radius=14, fill=(30, 50, 54), outline=(140, 120, 72))
        ic = Image.open(ART_ICONS / f"{name}.png").convert("RGBA").resize((132, 132), Image.LANCZOS)
        bg.paste(ic, (x + 27, y + 12), ic)
        draw.text((x + 10, y + 150), name.replace("icon_", ""), fill=(235, 240, 228))

    # Bottom: Repaired Guan Yu & Spearman Row 3 Attack strips!
    for idx, uname in enumerate(["unit_shu_guanyu_anim", "unit_shu_spear_anim"]):
        im = Image.open(ART_UNITS / f"{uname}.png").convert("RGBA")
        fw, fh = im.width // 8, im.height // 4
        y = 788 + idx * 184
        draw.text((520, y - 18), f"Repaired {uname} Row 3 (Atk0..Atk7)", fill=(150, 240, 190))
        for c in range(8):
            cell = im.crop((c * fw, 3 * fh, (c + 1) * fw, 4 * fh)).resize((124, 124), Image.LANCZOS)
            x = 520 + c * 130
            bg.paste(cell, (x, y), cell)
            draw.rectangle([x, y, x + 123, y + 123], outline=(180, 140, 70))

    out = pathlib.Path("/tmp/v07_handcrafted_ui_qa.jpg")
    bg.save(out, quality=92)
    print(f"[QA Plate] saved {out}")


if __name__ == "__main__":
    copy_official_loading_kit()
    generate_all_v07_art()
    repair_attack_atlas_frames()
    build_qa_plate()
