#!/usr/bin/env python3
"""《三国占城令》v0.6.0 业界顶级 8 方向丝滑动画管线（对标 Clash Royale / Hex Warriors）：
产出：全 8 兵种 2048×1024 (8 cols × 4 rows) 脚底+身高双锁零白边多视角精灵图集：
  - Row 0 (Unity UV y=0.75..1.00): 8 帧向上冲锋/背身 3/4 行走/奔马 (NE, FlipX -> NW)
  - Row 1 (Unity UV y=0.50..0.75): 8 帧向下冲锋/正身 3/4 行走/奔马 (SE, FlipX -> SW)
  - Row 2 (Unity UV y=0.25..0.50): 8 帧横向侧身突进/奔马 (E, FlipX -> W)
  - Row 3 (Unity UV y=0.00..0.25): 8 帧 Veo 3.1 真视频高冲击连贯攻击（起手蓄力 -> 爆发劈斩/突刺 -> 跟随余韵 -> 收势！）

用法：
  --stage wei_base : 先将剩余 3 个魏军旧 Q 版大头兵升级为同水准 3.2 头身英雄比例
  --stage refs     : 用 gemini-3-pro-image 锁定原图生成全 8 兵种 Back-3/4（向上）+ Side（侧向）参考图并输出 QA 拼图
  --stage videos   : 稳健调用 veo-3.1-fast-generate-001 批量生成多视角走路+爆发攻击真视频（断点缓存续跑）
  --stage pack     : 24fps 周期闭环抽帧 + 攻击峰值动态抽帧 + BiRefNet CPU 零白边抠图 + 脚底对齐拼装 2048x1024 图集与 QA 联系表
"""
from __future__ import annotations
import argparse
import concurrent.futures
import os
import pathlib
import subprocess
import time
import numpy as np
from PIL import Image, ImageDraw, ImageFont

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
UNITS_DIR = ROOT / "Assets/Resources/Art/Units"
WORK = pathlib.Path("/tmp/zcds_v06_anims")
WORK.mkdir(parents=True, exist_ok=True)
ART_DIR = pathlib.Path("/Users/huyi/.gemini/antigravity/brain/9086acc5-bb88-472c-8f43-ab9d28ccde9a")
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

STYLE_HERO = (
    "Top-tier stylized 3D mobile strategy game hero figurine (Clash Royale / Honor of Kings sculpted 3D miniature quality), "
    "HEROIC ATHLETIC 3.2-head stylized proportions (broad shoulders, sharp sculpted warrior face — strictly NO baby-doll big bobblehead, NO dot eyes!), "
    "dynamic 3/4 front-right combat stance, rich metallic PBR armor and flowing cloth, crisp readable silhouette at 60px, "
    "centered full-body character with generous margin on pure solid flat white #FFFFFF background, ZERO shadow, ZERO base, NO text."
)

WEI_UPGRADES = [
    ("unit_wei_soldier",
     "Fierce Wei Obsidian-Iron Shield Infantryman (魏军黑铁刀盾兵): athletic 3-head stylized Three Kingdoms foot soldier in dark gunmetal obsidian plate armor with vivid crimson trim, "
     "horned dark-iron war helmet, wielding a sharp curved crimson-steel Dao broadsword and a heavy spiked dark-iron tower shield with glowing red tiger crest! " + STYLE_HERO),
    ("unit_wei_archer",
     "Fierce Wei Crimson-Plume War Archer (魏军赤翎弓手): athletic 3-head stylized Three Kingdoms marksman in dark charcoal lamellar armor with vivid scarlet shoulder scarf and tall red-plumed iron helmet, "
     "drawing a recurve dark-iron composite war bow with a glowing fiery crimson arrow! " + STYLE_HERO),
    ("unit_wei_cavalry",
     "Elite Wei Tiger-Leopard Heavy Cavalry (魏军虎豹铁骑) MOUNTED ON A CHARGING BLACK ARMORED WARHORSE: imposing dark-iron & crimson armored cavalry general riding a muscular black warhorse with spiked scarlet barding, "
     "wielding a long crimson-tasseled iron war lance charging forward-right! Matching White-Horse Zhao Yun cavalry scale and quality! " + STYLE_HERO),
]

# All 8 units metadata: (name, is_horse, desc_short, atk_prompt)
ALL_UNITS = [
    ("unit_shu_zhaoyun", True,
     "silver-and-cyan armored hero Zhao Yun riding a snow-white armored warhorse with flowing cyan-white cape and radiant silver-cyan dragon spear",
     "the muscular snow-white warhorse rears up dynamically and lunges forward-right as hero Zhao Yun coils back and unleashes a blazing powerful forward spear-thrust strike with his long silver-cyan dragon spear, cape whipping dramatically, then smoothly recovers into combat poise"),
    ("unit_shu_guanyu", False,
     "emerald-robed red-faced martial god Guan Yu with long black beard, gilded dragon pauldrons, flowing green cape, and massive emerald-gold Green Dragon Crescent Blade",
     "coils broad shoulders back raising his massive emerald-gold Green Dragon Crescent Blade high overhead with both hands, then unleashes a devastating full-body horizontal sweeping cleave slash forward to the right with cape billowing furiously, then smoothly settles back into commanding stance"),
    ("unit_shu_spear", False,
     "celadon-emerald armored Shu vanguard spearman with red-tasseled bronze helmet, buckler shield, and gleaming long spear",
     "shifts weight onto back foot drawing his long spear back, then explodes forward-right in a crisp forceful two-handed spear thrust lunge with shield raised and red helmet tassel whipping, then smoothly pulls back to guard stance"),
    ("unit_shu_archer", False,
     "dark-emerald hooded Shu Zhuge crossbowman holding chunky wooden-bronze repeating crossbow",
     "raises his Zhuge repeating crossbow firmly toward the right, snaps off two rapid crisp crossbow shots with lively shoulder recoil and jade energy kickback, then reloads smoothly back to ready aim"),
    ("unit_wei_soldier", False,
     "dark obsidian-iron armored Wei swordsman with crimson trim, horned helmet, spiked tower shield, and curved broadsword",
     "raises his dark-iron shield and draws his curved crimson broadsword back, then delivers a heavy forceful downward diagonal slash strike forward-right with athletic body twist, then returns cleanly to guard stance"),
    ("unit_wei_archer", False,
     "dark charcoal armored Wei archer with tall scarlet helmet plume holding recurve war bow",
     "pulls his dark-iron war bowstring all the way back to full draw leaning slightly back, snaps-releases a powerful arrow forward-right with crisp bow recoil, then smoothly reaches to nock next arrow"),
    ("unit_wei_cavalry", True,
     "dark-iron and scarlet armored Wei heavy cavalryman riding a black armored warhorse with spiked crimson barding and long iron war lance",
     "the muscular black warhorse rears slightly and charges forward-right as the crimson-armored rider thrusts his heavy iron war lance forward in a fierce jousting strike, cape flying back, then smoothly settles into saddle"),
    ("unit_wei_boss", False,
     "towering crimson-gold armored warlord with long twin red pheasant-tail crown feathers, billowing red cape, and massive crimson-gold Sky Piercer halberd",
     "sweeps his massive crimson-gold crescent halberd high behind his head with twin red crown plumes whipping wildly, then brings it crashing forward-right in a thunderous wide warlord cleave slam, then rises smoothly back into imposing stance"),
]

_SESSION = None


def cutout_birefnet(in_im: Image.Image, max_dim: int = 512, square_foot_size: int | None = None) -> Image.Image:
    global _SESSION
    from rembg import remove, new_session
    if _SESSION is None:
        _SESSION = new_session("birefnet-general", providers=["CPUExecutionProvider"])
    cut = remove(in_im.convert("RGBA"), session=_SESSION)
    arr = np.array(cut)
    arr[arr[:, :, 3] < 24, 3] = 0
    alpha = arr[:, :, 3]
    ys, xs = np.where(alpha > 20)
    if len(xs) == 0:
        return Image.new("RGBA", (square_foot_size or max_dim, square_foot_size or max_dim), (0, 0, 0, 0))
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = Image.fromarray(arr[y0:y1, x0:x1])

    if square_foot_size is not None:
        S = square_foot_size
        # Anchor strictly at bottom center (8% bottom margin, max 88% height/width) so feet NEVER float or jump!
        target_h = int(S * 0.86)
        target_w = int(S * 0.88)
        scale = min(target_w / max(1, crop.width), target_h / max(1, crop.height))
        nw = max(1, int(round(crop.width * scale)))
        nh = max(1, int(round(crop.height * scale)))
        rs = crop.resize((nw, nh), Image.Resampling.LANCZOS)
        cell = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        px = (S - nw) // 2
        py = S - int(S * 0.05) - nh
        cell.paste(rs, (px, max(4, py)), rs)
        return cell

    pad = int(max(crop.width, crop.height) * 0.04)
    padded = Image.new("RGBA", (crop.width + pad * 2, crop.height + pad * 2), (0, 0, 0, 0))
    padded.paste(crop, (pad, pad), crop)
    padded.thumbnail((max_dim, max_dim), Image.Resampling.LANCZOS)
    return padded


def gen_img(name: str, prompt: str, out_path: pathlib.Path, ref_img: pathlib.Path | None = None, model: str = "gemini-3.1-flash-image"):
    if out_path.exists() and out_path.stat().st_size > 25000:
        print(f"  [cached img] {out_path.name}")
        return out_path
    out_path.parent.mkdir(parents=True, exist_ok=True)
    pf = WORK / "prompts" / f"{name}.txt"
    pf.parent.mkdir(parents=True, exist_ok=True)
    pf.write_text(prompt, encoding="utf-8")
    fallback_models = [model, "gemini-3.1-flash-image", "gemini-2.5-flash-image", "gemini-3-pro-image"]
    for attempt in range(1, 5):
        m = fallback_models[min(attempt - 1, len(fallback_models) - 1)]
        cmd = [
            "/usr/bin/python3", GEN_SCRIPT, "image",
            "--prompt-file", str(pf),
            "--output", str(out_path),
            "--model", m,
            "--aspect-ratio", "1:1",
        ]
        if ref_img is not None:
            cmd.extend(["--image", str(ref_img)])
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and out_path.exists() and out_path.stat().st_size > 20000:
            print(f"  [ok img] {out_path.name} ({m})")
            return out_path
        print(f"  [retry {attempt}/4 img] {name} ({m}): {(res.stderr or res.stdout)[-150:]}")
        time.sleep(8 * attempt)
    raise RuntimeError(f"Image generation failed: {name}")


def prep_ref_169(src_path: pathlib.Path, out_path: pathlib.Path):
    src = Image.open(src_path).convert("RGBA")
    canvas = Image.new("RGB", (1280, 720), (255, 255, 255))
    h_target = 510
    w_target = int(round(src.width * (h_target / max(1, src.height))))
    if w_target > 780:
        s = 780 / w_target
        w_target = int(round(w_target * s))
        h_target = int(round(h_target * s))
    rs = src.resize((w_target, h_target), Image.Resampling.LANCZOS)
    canvas.paste(rs, ((1280 - w_target) // 2, (720 - h_target) // 2 + 16), rs)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path)


def gen_video(tag: str, ref_png: pathlib.Path, prompt: str, out_mp4: pathlib.Path):
    if out_mp4.exists() and out_mp4.stat().st_size > 60000:
        print(f"  [cached vid] {out_mp4.name}")
        return out_mp4
    ref169 = WORK / "refs169" / f"{tag}.png"
    prep_ref_169(ref_png, ref169)
    out_mp4.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(1, 5):
        t0 = time.time()
        cmd = [
            "/usr/bin/python3", GEN_SCRIPT, "video",
            "--image", str(ref169),
            "--prompt", prompt,
            "--output", str(out_mp4),
            "--model", "veo-3.1-fast-generate-001",
            "--aspect-ratio", "16:9",
            "--duration", "4",
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and out_mp4.exists() and out_mp4.stat().st_size > 60000:
            print(f"  [ok vid] {out_mp4.name} ({out_mp4.stat().st_size//1024} KB, {time.time()-t0:.1f}s)")
            return out_mp4
        err = (res.stderr or res.stdout or "").strip()[-200:]
        wait = 18 * attempt
        print(f"  [retry {attempt}/4 vid] {tag}: {err} -> sleep {wait}s")
        time.sleep(wait)
    raise RuntimeError(f"Veo video failed: {tag}")


def stage_wei_base():
    print("=== Stage 1: Upgrading 3 Remaining Wei Units to Heroic 3.2-Head Proportions ===")
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as ex:
        futs = [(n, ex.submit(gen_img, n, p, WORK / f"raw_{n}.png")) for n, p in WEI_UPGRADES]
        for n, f in futs:
            raw_p = f.result()
            out = cutout_birefnet(Image.open(raw_p), max_dim=512)
            out.save(UNITS_DIR / f"{n}.png", optimize=True)
            print(f"  [saved hero] {n}.png -> {out.size}")


def stage_refs():
    print("=== Stage 2: Character-Locked Back-3/4 (Upward) + Side-3/4 Turnaround Refs ===")
    ref_dir = WORK / "turnarounds"
    ref_dir.mkdir(parents=True, exist_ok=True)
    jobs = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as ex:
        for name, is_horse, desc, _ in ALL_UNITS:
            base_png = UNITS_DIR / f"{name}.png"
            # Back-3/4 view (walking/galloping UP-RIGHT away from camera!)
            p_back = (
                f"Using the EXACT SAME stylized 3D game character from the reference image ({desc}), "
                f"show this character from a THREE-QUARTER REAR BACK VIEW (seen from behind-left looking toward upper-right away from the camera, showing the back of their helmet/plume, flowing cape, shoulders, back of armor{' and muscular horse hindquarters galloping away-right' if is_horse else ''}, weapon held ready on right side). "
                f"Keep 100% IDENTICAL proportions, armor colors, weapon shape, cape colors, and PBR ceramic-metallic lighting. "
                f"Pure solid flat white #FFFFFF background, ZERO shadow, ZERO base, NO text, full-body centered with generous margin."
            )
            p_side = (
                f"Using the EXACT SAME stylized 3D game character from the reference image ({desc}), "
                f"show this character in a dynamic SIDE-THREE-QUARTER PROFILE facing straight to the RIGHT in an active marching/charging stride. "
                f"Keep 100% IDENTICAL proportions, face, helmet, armor colors, weapon, cape, and PBR lighting. "
                f"Pure solid flat white #FFFFFF background, ZERO shadow, ZERO base, NO text, full-body centered with generous margin."
            )
            jobs.append((name, "back", ex.submit(gen_img, f"{name}_back", p_back, ref_dir / f"{name}_back_raw.png", base_png)))
            jobs.append((name, "side", ex.submit(gen_img, f"{name}_side", p_side, ref_dir / f"{name}_side_raw.png", base_png)))
        for name, view, fut in jobs:
            raw_p = fut.result()
            cut = cutout_birefnet(Image.open(raw_p), max_dim=512)
            cut.save(ref_dir / f"{name}_{view}.png", optimize=True)

    # Visual QA turnaround sheet: 8 rows × 3 cols (Front-3/4 | Back-3/4 Up | Side-3/4)
    f_lbl = ImageFont.truetype("/System/Library/Fonts/Hiragino Sans GB.ttc", 20)
    cw, ch = 220, 220
    qa = Image.new("RGB", (cw * 3 + 220, ch * len(ALL_UNITS) + 46), (22, 34, 38))
    dr = ImageDraw.Draw(qa)
    for ci, title in enumerate(["正身3/4 (向下/待机)", "背身3/4 (向上冲锋)", "侧身3/4 (横向突进)"]):
        dr.text((220 + ci * cw + 14, 12), title, font=f_lbl, fill=(248, 224, 152))
    for ri, (name, _, _, _) in enumerate(ALL_UNITS):
        y = 44 + ri * ch
        dr.text((14, y + 90), name.replace("unit_", ""), font=f_lbl, fill=(140, 240, 190))
        paths = [UNITS_DIR / f"{name}.png", ref_dir / f"{name}_back.png", ref_dir / f"{name}_side.png"]
        for ci, p in enumerate(paths):
            im = Image.open(p).convert("RGBA")
            im.thumbnail((cw - 16, ch - 16), Image.Resampling.LANCZOS)
            qa.paste(im, (220 + ci * cw + (cw - im.width) // 2, y + (ch - im.height) // 2), im)
    qa.save(ART_DIR / "v06_turnarounds_qa.jpg", "JPEG", quality=92)
    print(f"[QA] Saved {ART_DIR / 'v06_turnarounds_qa.jpg'}")


def walk_prompt(desc: str, is_horse: bool, view_label: str) -> str:
    if is_horse:
        move = (
            f"gallops briskly and smoothly in place on an invisible treadmill strictly locked in this exact {view_label} angle: "
            f"all four muscular horse legs lifting and extending in a fluid high-energy cavalry gallop cycle, horse mane/tail and hero cape rippling vividly"
        )
    else:
        move = (
            f"marches energetically and smoothly in place on an invisible treadmill strictly locked in this exact {view_label} angle: "
            f"clear athletic alternating knee-lift strides, broad shoulders twisting naturally with brisk footsteps, flowing cape and weapon swaying rhythmically"
        )
    return (
        f"Locked static camera, pure solid flat white #FFFFFF studio background with ZERO floor shadow, ZERO ground line, ZERO camera pan/zoom. "
        f"The exact stylized 3D Three Kingdoms hero figurine from the image ({desc}) {move}. "
        f"Keep character strictly centered at constant scale, preserving 100% identical face, helmet, armor, boots, weapon, and lighting throughout."
    )


def atk_video_prompt(desc: str, atk_desc: str) -> str:
    return (
        f"Locked static camera, pure solid flat white #FFFFFF studio background with ZERO floor shadow, ZERO ground line, ZERO camera movement. "
        f"The exact stylized 3D Three Kingdoms hero figurine from the image ({desc}) performs ONE crisp, explosive, ultra-fluid martial combat attack right in place: "
        f"{atk_desc}. "
        f"Keep the character strictly centered at constant scale with 100% consistent armor, helmet, boots, and weapon throughout the entire clip."
    )


def stage_videos():
    print("=== Stage 3: Generating Multi-Angle Smooth Veo 3.1 Videos (Back-Up + Front-Down + Side + Attack) ===")
    ref_dir = WORK / "turnarounds"
    vid_dir = WORK / "videos"
    vid_dir.mkdir(parents=True, exist_ok=True)
    tasks = []
    for name, is_horse, desc, atk_desc in ALL_UNITS:
        tasks.append((f"{name}_up",   ref_dir / f"{name}_back.png", walk_prompt(desc, is_horse, "3/4 rear back view moving away to upper-right"), vid_dir / f"{name}_up.mp4"))
        tasks.append((f"{name}_down", UNITS_DIR / f"{name}.png",    walk_prompt(desc, is_horse, "3/4 front-right view advancing toward camera-right"), vid_dir / f"{name}_down.mp4"))
        tasks.append((f"{name}_side", ref_dir / f"{name}_side.png", walk_prompt(desc, is_horse, "side-3/4 right-facing charging profile"), vid_dir / f"{name}_side.mp4"))
        tasks.append((f"{name}_atk",  UNITS_DIR / f"{name}.png",    atk_video_prompt(desc, atk_desc), vid_dir / f"{name}_atk.mp4"))

    # Use 3 concurrent workers (respects Vertex Veo QPM cleanly with automatic retry on 429)
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as ex:
        futs = [ex.submit(gen_video, tag, ref, pr, mp4) for tag, ref, pr, mp4 in tasks]
        for f in futs:
            f.result()
    print(f"=== All {len(tasks)} Veo 3.1 videos ready! ===")


def extract_frames_24fps(mp4_path: pathlib.Path, out_dir: pathlib.Path) -> tuple[list[Image.Image], list[np.ndarray]]:
    out_dir.mkdir(parents=True, exist_ok=True)
    existing = sorted(out_dir.glob("f_*.png"))
    if len(existing) < 30:
        subprocess.run(
            ["ffmpeg", "-y", "-i", str(mp4_path), "-vf", "fps=24", str(out_dir / "f_%03d.png")],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=True,
        )
        existing = sorted(out_dir.glob("f_*.png"))
    crops, thumbs = [], []
    for fp in existing:
        im = Image.open(fp).convert("RGB")
        w, h = im.size
        side = min(w, h)
        crop = im.crop(((w - side) // 2, 0, (w + side) // 2, side))
        crops.append(crop)
        thumbs.append(np.asarray(crop.resize((64, 64), Image.Resampling.BILINEAR), dtype=np.float32))
    return crops, thumbs


def pick_8_walk_cycle(mp4_path: pathlib.Path, work_dir: pathlib.Path) -> list[Image.Image]:
    crops, thumbs = extract_frames_24fps(mp4_path, work_dir)
    n = len(thumbs)
    best_score, best_pair = 1e9, (12, min(32, n - 2))
    for a in range(8, min(46, n - 18)):
        for p in range(14, 29):
            b = a + p
            if b >= n - 2:
                continue
            closure = float(np.mean(np.abs(thumbs[a] - thumbs[b])))
            mid = a + p // 2
            q1 = a + p // 4
            energy = float(
                np.mean(np.abs(thumbs[a][32:62] - thumbs[mid][32:62]))
                + np.mean(np.abs(thumbs[q1][32:62] - thumbs[a + (3 * p) // 4][32:62]))
            ) * 0.5
            if energy < 1.1:
                continue
            drift = float(np.mean(np.abs(thumbs[a][:30] - thumbs[0][:30]))) * 0.10
            sc = closure + drift - min(energy, 9.0) * 0.20
            if sc < best_score:
                best_score, best_pair = sc, (a, b)
    a, b = best_pair
    idxs = [int(round(a + (b - a) * (k / 8.0))) for k in range(8)]
    return [crops[i] for i in idxs]


def pick_8_attack_arc(mp4_path: pathlib.Path, work_dir: pathlib.Path) -> list[Image.Image]:
    """Find the most explosive ~1.1s (26 frames) attack arc in the 4s video and sample 8 crisp frames."""
    crops, thumbs = extract_frames_24fps(mp4_path, work_dir)
    n = len(thumbs)
    # Compute frame-to-frame motion velocity across entire clip
    vel = [0.0] + [float(np.mean(np.abs(thumbs[i] - thumbs[i - 1]))) for i in range(1, n)]
    # Find peak motion window of length 24 frames (1.0s) starting after frame 4
    win = 24
    best_a, best_sum = 4, -1.0
    for a in range(4, max(5, n - win - 2)):
        s = sum(vel[a:a + win])
        if s > best_sum:
            best_sum, best_a = s, a
    b = min(n - 1, best_a + win)
    idxs = [int(round(best_a + (b - best_a) * (k / 7.0))) for k in range(8)]
    return [crops[i] for i in idxs]


def _pack_single_unit_worker(args):
    os.environ["OMP_NUM_THREADS"] = "3"
    name, vid_dir_str, work_str, units_dir_str = args
    vid_dir = pathlib.Path(vid_dir_str)
    work = pathlib.Path(work_str)
    units_dir = pathlib.Path(units_dir_str)
    t0 = time.time()
    f_up   = pick_8_walk_cycle(vid_dir / f"{name}_up.mp4",   work / "frames" / f"{name}_up")
    f_down = pick_8_walk_cycle(vid_dir / f"{name}_down.mp4", work / "frames" / f"{name}_down")
    f_side = pick_8_walk_cycle(vid_dir / f"{name}_side.mp4", work / "frames" / f"{name}_side")
    f_atk  = pick_8_attack_arc(vid_dir / f"{name}_atk.mp4",  work / "frames" / f"{name}_atk")

    atlas = Image.new("RGBA", (2048, 1024), (0, 0, 0, 0))
    rows = [f_up, f_down, f_side, f_atk]
    for r_idx, flist in enumerate(rows):
        for c_idx, frame_rgb in enumerate(flist):
            # Resize to 512x512 before BiRefNet (2.2x faster, crisp 256x256 foot-locked final cell!)
            cell = cutout_birefnet(frame_rgb.resize((512, 512), Image.Resampling.LANCZOS), square_foot_size=256)
            atlas.paste(cell, (c_idx * 256, r_idx * 256), cell)

    out_atlas = units_dir / f"{name}_anim.png"
    atlas.save(out_atlas, optimize=True)
    return f"[atlas ok] {out_atlas.name} (2048x1024 8x4, {time.time()-t0:.1f}s)"


def stage_pack():
    print("=== Stage 4: Parallel Extracting & Packing Full 2048×1024 (8×4) Multi-Angle Foot-Locked Atlases ===")
    vid_dir = WORK / "videos"
    job_args = [(name, str(vid_dir), str(WORK), str(UNITS_DIR)) for name, _, _, _ in ALL_UNITS]
    with concurrent.futures.ProcessPoolExecutor(max_workers=4) as ex:
        for msg in ex.map(_pack_single_unit_worker, job_args):
            print(" ", msg)

    # Save flagship Hero multi-angle contact QA (Zhao Yun + Guan Yu full 8x4 atlases!)
    f_lbl = ImageFont.truetype("/System/Library/Fonts/Hiragino Sans GB.ttc", 22)
    hero_qa = Image.new("RGB", (1024 + 140, 512 * 2 + 90), (20, 32, 36))
    dr = ImageDraw.Draw(hero_qa)
    for idx, hname in enumerate(["unit_shu_zhaoyun", "unit_shu_guanyu"]):
        at = Image.open(UNITS_DIR / f"{hname}_anim.png").convert("RGBA").resize((1024, 512), Image.Resampling.LANCZOS)
        y0 = 36 + idx * 544
        dr.text((14, y0 - 26), f"{hname} — 8×4 全向丝滑图集 (Row0 向上背身 | Row1 向下正身 | Row2 侧身 | Row3 8帧爆发攻击)", font=f_lbl, fill=(248, 224, 152))
        hero_qa.paste(at, (132, y0), at)
        for r_i, rl in enumerate(["向上走", "向下走", "侧向走", "8帧攻击"]):
            dr.text((14, y0 + r_i * 128 + 52), rl, font=f_lbl, fill=(136, 244, 186))
    hero_qa.save(ART_DIR / "v06_hero_multidir_anims_qa.jpg", "JPEG", quality=92)
    print(f"[QA] Saved {ART_DIR / 'v06_hero_multidir_anims_qa.jpg'}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", choices=["wei_base", "refs", "videos", "pack", "all"], required=True)
    args = ap.parse_args()
    if args.stage in ("wei_base", "all"): stage_wei_base()
    if args.stage in ("refs", "all"):     stage_refs()
    if args.stage in ("videos", "all"):   stage_videos()
    if args.stage in ("pack", "all"):     stage_pack()


if __name__ == "__main__":
    main()
