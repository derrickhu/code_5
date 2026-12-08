#!/usr/bin/env python3
"""《三国占城令》v0.3.0 8 兵种 8 帧 Veo 3.1 真视频丝滑步态提取 + 一致性修复管线。
产出：每兵种 1 张 2048×512 (8×2) 零白边脚底对齐精灵图集 Assets/Resources/Art/Units/<unit>_anim.png
  - Row 0 (上排 y=0..255, Col 0..7): 8 帧 Veo 3.1 图生视频周期抽帧丝滑走路/奔马循环（100% 锁定造型与材质！）
  - Row 1 (下排 y=256..511, Col 0..3): 4 帧高张力攻击关键帧（同步用 gemini-3-pro-image 修复 shu_archer 兜帽一致性）
同步输出 8×12 深浅双底质检联系表 /tmp/zcds_veo_anims/qa_veo_walk_and_atk.jpg。
"""
from __future__ import annotations
import collections
import os
import pathlib
import subprocess
import time
import numpy as np
from PIL import Image, ImageDraw, ImageFont

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
UNITS_DIR = ROOT / "Assets" / "Resources" / "Art" / "Units"
WORK = pathlib.Path("/tmp/zcds_veo_anims")
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

UNITS = [
    ("unit_shu_spear",   False, "celadon-green porcelain armor spearman holding wooden spear with jade tip, red helmet tassel swaying"),
    ("unit_shu_archer",  False, "jade-green cloth crossbowman wearing brown leather hood holding wooden Zhuge repeating crossbow"),
    ("unit_shu_guanyu",  False, "emerald-robed hero Guan Yu with long black beard, flowing green cape, holding upright Green Dragon Crescent Blade halberd"),
    ("unit_shu_zhaoyun", False, "silver-white and jade dragon-armored hero Zhao Yun with flowing white cloak and silver dragon lance"),
    ("unit_wei_soldier", False, "dark obsidian-iron armored Wei infantryman with crimson trim holding bronze round shield and iron sword"),
    ("unit_wei_archer",  False, "dark charcoal armored Wei archer with vermilion plume helmet holding wooden recurve war bow ready in both hands"),
    ("unit_wei_cavalry", True,  "armored dark-iron Wei cavalryman riding a black warhorse with crimson barding and iron cavalry spear"),
    ("unit_wei_boss",    False, "fierce crimson-and-gold armored warlord boss with tall dual pheasant-tail crown feathers and massive golden halberd"),
]


def walk_video_prompt(desc: str, is_horse: bool) -> str:
    if is_horse:
        motion = (
            "gallops briskly in place on a treadmill facing 3/4 to the right: all four black hooves lifting and cycling smoothly "
            "in an energetic rhythmic horse gallop, crimson barding and rider cape bouncing naturally with every stride"
        )
    else:
        motion = (
            "marches briskly in place facing 3/4 front-right toward camera (keep torso and face strictly locked in 3/4 view, "
            "do NOT rotate to full side profile): knees lifting clearly, left and right boots alternating forward and back in crisp "
            "rhythmic footsteps, arms, weapon, and cape/tassel swaying naturally with each step"
        )
    return (
        f"Locked static camera, pure solid flat white #FFFFFF studio background with ZERO floor shadow, ZERO ground line, and ZERO camera movement. "
        f"The exact cute chibi Three Kingdoms painted ceramic miniature figurine from the image ({desc}) {motion}. "
        f"Keep the figurine strictly centered at constant scale, preserving 100% identical face, helmet/hood, armor colors, weapon, "
        f"proportions, and warm museum porcelain studio lighting throughout the entire clip."
    )


def prep_ref_169(ref_png: pathlib.Path, out_png: pathlib.Path):
    src = Image.open(ref_png).convert("RGBA")
    canvas = Image.new("RGB", (1280, 720), (255, 255, 255))
    h_target = 490
    w_target = int(round(src.width * (h_target / src.height)))
    if w_target > 760:
        scale = 760 / w_target
        w_target = int(round(w_target * scale))
        h_target = int(round(h_target * scale))
    resized = src.resize((w_target, h_target), Image.Resampling.LANCZOS)
    canvas.paste(resized, ((1280 - w_target) // 2, (720 - h_target) // 2 + 18), resized)
    out_png.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_png)


def gen_walk_video(name: str, desc: str, is_horse: bool) -> pathlib.Path:
    vid_path = WORK / "videos" / f"{name}_walk.mp4"
    if vid_path.exists() and vid_path.stat().st_size > 80000:
        print(f"  [skip cached video] {vid_path.name}")
        return vid_path
    ref_169 = WORK / "refs" / f"{name}_ref169.png"
    prep_ref_169(UNITS_DIR / f"{name}.png", ref_169)
    vid_path.parent.mkdir(parents=True, exist_ok=True)
    prompt = walk_video_prompt(desc, is_horse)

    for attempt in range(1, 4):
        t0 = time.time()
        cmd = [
            "/usr/bin/python3", GEN_SCRIPT, "video",
            "--image", str(ref_169),
            "--prompt", prompt,
            "--output", str(vid_path),
            "--model", "veo-3.1-fast-generate-001",
            "--aspect-ratio", "16:9",
            "--duration", "4",
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and vid_path.exists() and vid_path.stat().st_size > 80000:
            print(f"  [ok video] {vid_path.name} ({vid_path.stat().st_size // 1024} KB, {time.time()-t0:.1f}s)")
            return vid_path
        err = (res.stderr or res.stdout or "").strip()[-240:]
        wait = 20 * attempt
        print(f"  [retry {attempt}/3] {name} video failed ({err}); sleeping {wait}s...")
        time.sleep(wait)
    raise RuntimeError(f"Failed Veo walk video for {name}")


def pick_best_8_cycle_frames(vid_path: pathlib.Path, out_dir: pathlib.Path) -> list[Image.Image]:
    """Extract 24fps frames, auto-detect optimal seamless walk cycle (14..28 frames), return 8 RGB crops."""
    out_dir.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        ["ffmpeg", "-y", "-i", str(vid_path), "-vf", "fps=24", str(out_dir / "f_%03d.png")],
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True,
    )
    files = sorted(out_dir.glob("f_*.png"))
    if len(files) < 32:
        raise RuntimeError(f"Too few frames extracted from {vid_path}: {len(files)}")

    # Center-crop square region (720x720 centered in 1280x720) & compute tiny 64x64 motion fingerprints
    crops = []
    thumbs = []
    for fp in files:
        im = Image.open(fp).convert("RGB")
        w, h = im.size
        side = min(w, h)
        # Keep generous width (side x side centered)
        crop = im.crop(((w - side) // 2, 0, (w + side) // 2, side))
        crops.append(crop)
        thumbs.append(np.asarray(crop.resize((64, 64), Image.Resampling.BILINEAR), dtype=np.float32))

    # Search steady-state window [start_i .. start_i + period] where:
    # - start_i in [10..42] (skip initial 0.4s startup inertia)
    # - period in [16..28] frames (0.67s..1.17s full 2-step cycle at 24fps)
    # - minimize loop-closure L1(a, b) while rewarding real leg-motion energy in lower half!
    best_score = 1e9
    best_pair = (14, 34)
    n = len(thumbs)
    for a in range(10, min(46, n - 20)):
        for p in range(16, 29):
            b = a + p
            if b >= n - 2:
                continue
            closure_diff = float(np.mean(np.abs(thumbs[a] - thumbs[b])))
            # Measure lower-body stride amplitude across the cycle (rows 36..62)
            mid = a + p // 2
            q1 = a + p // 4
            stride_energy = float(
                np.mean(np.abs(thumbs[a][36:62] - thumbs[mid][36:62]))
                + np.mean(np.abs(thumbs[q1][36:62] - thumbs[a + (3 * p) // 4][36:62]))
            ) * 0.5
            # Guard against frozen clips (require genuine motion energy)
            if stride_energy < 1.2:
                continue
            # Also lightly prefer staying closer to frame 0..24 to keep exact 3/4 angle
            drift_pen = float(np.mean(np.abs(thumbs[a][:32] - thumbs[0][:32]))) * 0.12
            score = closure_diff + drift_pen - min(stride_energy, 8.0) * 0.18
            if score < best_score:
                best_score = score
                best_pair = (a, b)

    a, b = best_pair
    idxs = [int(round(a + (b - a) * (k / 8.0))) for k in range(8)]
    print(f"    cycle window [{a}..{b}] (period={b-a}f @24fps), picks={idxs}")
    return [crops[i] for i in idxs]


def strip_stray_dust(rgba: Image.Image) -> Image.Image:
    w, h = rgba.size
    px = rgba.load()
    visited = [[False] * w for _ in range(h)]
    comps = []
    for y in range(h):
        for x in range(w):
            if visited[y][x] or px[x, y][3] <= 14:
                continue
            q = collections.deque([(x, y)])
            visited[y][x] = True
            pts = []
            while q:
                cx, cy = q.popleft()
                pts.append((cx, cy))
                for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
                    if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx] and px[nx, ny][3] > 14:
                        visited[ny][nx] = True
                        q.append((nx, ny))
            comps.append(pts)
    if not comps:
        return rgba
    main_sz = max(len(c) for c in comps)
    for pts in comps:
        if len(pts) < max(45, int(main_sz * 0.015)):
            for cx, cy in pts:
                px[cx, cy] = (0, 0, 0, 0)
    return rgba


def matte_and_lock_scale(frames_rgb: list[Image.Image], session, cell_size=256, foot_y=240, target_h=206, max_w=236) -> list[Image.Image]:
    """Matte all 8 frames with BiRefNet CPU and align to a SINGLE unified scale across all 8 frames
    (zero scale pumping between frames!) anchored on foot_y and median horizontal center-of-mass."""
    from rembg import remove

    matted = []
    heights = []
    widths = []
    for im in frames_rgb:
        rgba = remove(im.convert("RGBA"), session=session)
        px = rgba.load()
        rw, rh = rgba.size
        for y in range(rh):
            for x in range(rw):
                r, g, b, a = px[x, y]
                if a < 14 or (a < 95 and r > 232 and g > 232 and b > 232):
                    px[x, y] = (0, 0, 0, 0)
        rgba = strip_stray_dust(rgba)
        bbox = rgba.getbbox()
        if not bbox:
            matted.append((rgba, (0, 0, 1, 1)))
            continue
        matted.append((rgba, bbox))
        heights.append(bbox[3] - bbox[1])
        widths.append(bbox[2] - bbox[0])

    # Unified constant scale across the entire 8-frame walk cycle -> ZERO size jitter!
    ref_h = float(np.median(heights)) if heights else 200.0
    ref_w = float(np.max(widths)) if widths else 200.0
    unified_scale = min(target_h / max(1.0, ref_h), max_w / max(1.0, ref_w))

    aligned = []
    for rgba, bbox in matted:
        crop = rgba.crop(bbox)
        cw, ch = crop.size
        nw = max(1, min(cell_size - 4, int(round(cw * unified_scale))))
        nh = max(1, min(cell_size - 8, int(round(ch * unified_scale))))
        resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
        # Align horizontal center of opaque mass (prevents spear/cape swing from shifting body X!)
        arr = np.asarray(resized)
        alpha = arr[:, :, 3]
        ys, xs = np.nonzero(alpha > 40)
        if len(xs) > 0:
            # Weight upper-torso/head center (top 65% of sprite) for rock-solid body X anchor
            y_cut = np.percentile(ys, 65)
            body_xs = xs[ys <= y_cut]
            com_x = float(np.median(body_xs)) if len(body_xs) > 0 else nw * 0.5
        else:
            com_x = nw * 0.5
        dx = int(round(cell_size * 0.5 - com_x))
        dx = max(2, min(cell_size - nw - 2, dx))
        dy = max(4, min(cell_size - nh - 2, foot_y - nh))
        out = Image.new("RGBA", (cell_size, cell_size), (0, 0, 0, 0))
        out.paste(resized, (dx, dy), resized)
        aligned.append(out)
    return aligned


def fix_shu_archer_attack_hood(session) -> list[Image.Image]:
    """Regenerate unit_shu_archer attack 2x2 sheet using gemini-3-pro-image keeping the brown leather hood 100% locked."""
    out_raw = WORK / "shu_archer_atk_hood_fixed.png"
    if not (out_raw.exists() and out_raw.stat().st_size > 20000):
        pfile = WORK / "shu_archer_atk_hood_fixed.txt"
        pfile.write_text(
            "2x2 game sprite combat attack animation sheet of the EXACT same character from the reference image: "
            "cute chibi Three Kingdoms Shu Han miniature figurine crossbowman wearing the EXACT SAME brown leather hood "
            "around his head (DO NOT remove the brown leather hood in any cell!), jade-green tunic, holding wooden Zhuge repeating crossbow. "
            "Museum-grade painted ceramic miniature tabletop figurine style (Style A), warm soft top-left studio lighting, "
            "identical face, brown leather hood, jade tunic, proportions, and 3/4 view facing right in all 4 cells. "
            "Arrange 4 crisp combat attack keyframes neatly in a 2x2 grid with generous pure solid white (#FFFFFF) spacing, "
            "pure flat white background, NO floor shadows, NO pedestals, NO text, NO borders. "
            "Top-Left: wind-up aiming crossbow forward. "
            "Top-Right: firing bright crossbow bolt with slight recoil lunge. "
            "Bottom-Left: rapid-fire follow-through volley. "
            "Bottom-Right: crisp recovery reload guard stance.",
            encoding="utf-8",
        )
        cmd = [
            "/usr/bin/python3", GEN_SCRIPT, "image",
            "--prompt-file", str(pfile),
            "--image", str(UNITS_DIR / "unit_shu_archer.png"),
            "--output", str(out_raw),
            "--model", "gemini-3-pro-image",
            "--aspect-ratio", "1:1",
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode != 0 or not out_raw.exists():
            print("  [warn] gemini-3-pro-image fallback to existing shu_archer atk:", res.stderr[-180:])
            return []
        print("  [ok] regenerated shu_archer_atk with brown hood 100% locked (gemini-3-pro-image)")

    im = Image.open(out_raw).convert("RGBA")
    w, h = im.size
    hw, hh = w // 2, h // 2
    mx, my = int(hw * 0.025), int(hh * 0.025)
    cells = [
        im.crop((mx, my, hw - mx, hh - my)),
        im.crop((hw + mx, my, w - mx, hh - my)),
        im.crop((mx, hh + my, hw - mx, h - my)),
        im.crop((hw + mx, hh + my, w - mx, h - my)),
    ]
    return matte_and_lock_scale(cells, session)


def main():
    WORK.mkdir(parents=True, exist_ok=True)
    print("=== Phase 1: Generating 8 Veo 3.1 Smooth Walk Videos (sequential) ===")
    vids = {}
    for name, is_horse, desc in UNITS:
        print(f"[{name}]")
        vids[name] = gen_walk_video(name, desc, is_horse)
        time.sleep(2.0)

    print("\n=== Phase 2: Cycle Detection + BiRefNet CPU Matting + 2048x512 (8x2) Atlas Packing ===")
    from rembg import new_session
    session = new_session("birefnet-general", providers=["CPUExecutionProvider"])

    archer_atk_override = fix_shu_archer_attack_hood(session)

    qa_rows = []
    for ui, (name, _, _) in enumerate(UNITS):
        t0 = time.time()
        walk_rgb = pick_best_8_cycle_frames(vids[name], WORK / "frames" / name)
        walk_frames = matte_and_lock_scale(walk_rgb, session)

        # Load existing verified 4 attack frames from Row 1 of previous atlas (or fixed archer override)
        old_atlas_path = UNITS_DIR / f"{name}_anim.png"
        if name == "unit_shu_archer" and len(archer_atk_override) == 4:
            atk_frames = archer_atk_override
        else:
            old_at = Image.open(old_atlas_path).convert("RGBA")
            atk_frames = [old_at.crop((c * 256, 256, (c + 1) * 256, 512)) for c in range(4)]

        # Pack into 2048x512 (8x2):
        # Row 0 (y=0..255):   Col 0..7 = 8 smooth Veo walk frames
        # Row 1 (y=256..511): Col 0..3 = 4 high-impact attack frames (Cols 4..7 mirror 0..3 for safety)
        atlas = Image.new("RGBA", (2048, 512), (0, 0, 0, 0))
        for c, f in enumerate(walk_frames):
            atlas.paste(f, (c * 256, 0), f)
        for c, f in enumerate(atk_frames):
            atlas.paste(f, (c * 256, 256), f)
            atlas.paste(f, ((c + 4) * 256, 256), f)

        atlas.save(old_atlas_path, optimize=True)
        print(f"  [{ui+1}/8 atlas] {old_atlas_path.name}: 2048x512 ({old_atlas_path.stat().st_size // 1024} KB, {time.time()-t0:.1f}s)")
        qa_rows.append((name, walk_frames, atk_frames))

    # Build comprehensive 12-col QA sheet (8 Walk + 4 Attack) with Hiragino Sans GB labels
    font_path = "/System/Library/Fonts/Hiragino Sans GB.ttc"
    ft = ImageFont.truetype(font_path, 28)
    fs = ImageFont.truetype(font_path, 19)
    cell_s = 132
    W = 190 + cell_s * 12 + 16
    H = 84 + cell_s * len(qa_rows) + 16
    qa = Image.new("RGB", (W, H), (22, 34, 32))
    dr = ImageDraw.Draw(qa)
    dr.text((20, 14), "《三国占城令》v0.3.0 · 8 兵种 Veo 3.1 8帧丝滑走路 + 4帧攻击全量一致性 QA", font=ft, fill=(246, 212, 112))
    dr.text((20, 50), "Col 0-7 (绿底): Veo 3.1 真视频周期抽帧 8 帧步态（同比例脚底+质心双锁）  |  Col 8-11 (红底): 4 帧高冲击攻击循环", font=fs, fill=(198, 224, 212))
    for r, (name, wf, af) in enumerate(qa_rows):
        y = 84 + r * cell_s
        dr.text((14, y + 52), name.replace("unit_", ""), font=fs, fill=(238, 242, 234))
        for c, f in enumerate(wf + af):
            x = 190 + c * cell_s
            is_walk = c < 8
            bg = ((40, 58, 54) if (r + c) % 2 == 0 else (118, 152, 138)) if is_walk else ((58, 38, 36) if (r + c) % 2 == 0 else (142, 92, 78))
            dr.rectangle([x, y, x + cell_s - 2, y + cell_s - 2], fill=bg)
            sm = f.resize((cell_s - 4, cell_s - 4), Image.Resampling.LANCZOS)
            qa.paste(sm, (x + 2, y + 2), sm)
            fy = y + int(cell_s * 240 / 256)
            dr.line([x + 4, fy, x + cell_s - 6, fy], fill=(255, 220, 90), width=1)
    qa_path = WORK / "qa_veo_walk_and_atk.jpg"
    qa.save(qa_path, quality=92)
    print(f"\n[DONE] 96-frame QA contact sheet saved -> {qa_path}")


if __name__ == "__main__":
    main()
