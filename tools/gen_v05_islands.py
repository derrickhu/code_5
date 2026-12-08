#!/usr/bin/env python3
"""《三国占城令》v0.5.0 旗舰主界面悬浮 3D 六边形竞技场微缩岛（3 座）+ 黄金 MVP 桂冠 + 皇家青瓷六边形大厅底纹。
对标《占城大师》/ Hex Warriors 主界面核心悬浮岛视觉冲击力，全面贯彻 Style A「瓷玉描金 · 微缩手办沙盘」质感！
"""
from __future__ import annotations
import math
import os
import pathlib
import subprocess
import time
from PIL import Image, ImageDraw, ImageFilter

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
RAW_DIR = pathlib.Path("/tmp/zcds_v05_islands_raw")
RAW_DIR.mkdir(parents=True, exist_ok=True)
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

ISLANDS = [
    ("Assets/Resources/Art/UI/arena_island_1.png", 640,
     "Iconic floating 3D miniature tabletop diorama island resting on a single thick beveled jade-and-gold hexagonal pedestal base, showcasing an ancient Chinese Three Kingdoms Central Plains royal fortress citadel with celadon-emerald tiled pagoda roofs, white carved stone crenellated walls, golden ginkgo trees, warm glowing amber paper lanterns, and fluttering emerald silk war banners, vibrant sunlit studio toy-collectible lighting, Clash Royale / Hex Warriors lobby arena centerpiece aesthetic"),
    ("Assets/Resources/Art/UI/arena_island_2.png", 640,
     "Iconic floating 3D miniature tabletop diorama island resting on a single thick beveled jade-and-gold hexagonal pedestal base, showcasing dramatic twin ancient Chinese misty emerald mountain cliffs joined by an ornate carved stone arch bridge with miniature wooden watchtowers, crimson-and-jade war banners, pine trees, and a glowing turquoise stream below, vibrant museum miniature figurine lighting, Hex Warriors lobby arena showcase centerpiece"),
    ("Assets/Resources/Art/UI/arena_island_3.png", 640,
     "Iconic floating 3D miniature tabletop diorama island resting on a single thick beveled jade-and-gold hexagonal pedestal base, showcasing the legendary Three Kingdoms Battle of Red Cliffs: a jagged terracotta cliffside river fortress with golden eaves overlooking turquoise waves and two miniature wooden war galleys with vibrant stylized golden-orange flaming sails, dramatic heroic sunlit collectible figurine lighting, Hex Warriors lobby arena showcase centerpiece"),
    ("Assets/Resources/Art/UI/ui_mvp_laurel.png", 512,
     "Ornate gleaming imperial golden Three Kingdoms winged laurel crest and sunburst emblem with emerald jade centerpiece ribbon for a victory MVP showcase badge, crisp symmetrical flat-front metallic gold emblem"),
]


def build_royal_hex_backdrop():
    """Generate a rich, clean royal deep-celadon & antique-gold hexagonal patterned Lobby backdrop (1080x1920 -> 540x960 crisp tiled art)."""
    W, H = 540, 960
    im = Image.new("RGBA", (W, H), (16, 42, 40, 255))
    px = im.load()
    # Radial studio vignette: luminous imperial celadon glow at center-mid (behind floating arena island!) -> deep teal-jade edges
    cx, cy = W * 0.50, H * 0.41
    for y in range(H):
        for x in range(W):
            dx = (x - cx) / (W * 0.62)
            dy = (y - cy) / (H * 0.42)
            d = math.sqrt(dx * dx + dy * dy)
            glow = max(0.0, 1.0 - d) ** 1.45
            # Top warm-jade -> center luminous turquoise-celadon -> bottom deep royal pine
            v_grad = y / float(H)
            r = int(16 + glow * 34 + (1.0 - v_grad) * 8)
            g = int(42 + glow * 64 + (1.0 - v_grad) * 14)
            b = int(42 + glow * 54 + (1.0 - v_grad) * 14)
            px[x, y] = (min(255, r), min(255, g), min(255, b), 255)

    # Crisp subtle beveled hex lattice overlay (matching Hex Warriors / 占城大师 lobby hex background!)
    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    dr = ImageDraw.Draw(overlay)
    rad = 38.0
    dx_step = rad * math.sqrt(3.0)
    dy_step = rad * 1.5
    for row in range(-1, int(H / dy_step) + 3):
        for col in range(-1, int(W / dx_step) + 3):
            hx = col * dx_step + (dx_step * 0.5 if row % 2 else 0.0)
            hy = row * dy_step
            pts = []
            for k in range(6):
                a = math.radians(60 * k + 30)
                pts.append((hx + math.cos(a) * (rad - 2.2), hy + math.sin(a) * (rad - 2.2)))
            # Subtle alternate facet shading
            shade = ((row * 7 + col * 13) % 5)
            if shade == 0:
                dr.polygon(pts, fill=(110, 210, 185, 16))
            elif shade == 1:
                dr.polygon(pts, fill=(8, 22, 22, 22))
            dr.polygon(pts, outline=(120, 205, 185, 34))

    im = Image.alpha_composite(im, overlay)
    # Soft golden halo behind floating island center
    halo = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hd = ImageDraw.Draw(halo)
    hd.ellipse([int(cx - 190), int(cy - 150), int(cx + 190), int(cy + 150)], fill=(248, 214, 118, 42))
    hd.ellipse([int(cx - 120), int(cy - 95), int(cx + 120), int(cy + 95)], fill=(140, 245, 205, 48))
    halo = halo.filter(ImageFilter.GaussianBlur(42))
    im = Image.alpha_composite(im, halo)

    out_p = ROOT / "Assets/Resources/Art/UI/ui_lobby_hex_bg.png"
    out_p.parent.mkdir(parents=True, exist_ok=True)
    im.convert("RGB").save(out_p, optimize=True)
    print(f"  [saved] ui_lobby_hex_bg.png ({out_p.stat().st_size // 1024} KB)")


def main():
    build_royal_hex_backdrop()

    for rel, _, desc in ISLANDS:
        name = pathlib.Path(rel).stem
        raw = RAW_DIR / f"{name}.png"
        if raw.exists() and raw.stat().st_size > 20000:
            print(f"  [skip raw] {name}")
            continue
        pf = RAW_DIR / f"{name}.txt"
        pf.write_text(
            f"Single centered mobile game centerpiece illustration: {desc}. "
            f"Isolated cleanly on pure solid flat white (#FFFFFF) background with generous clean white margin on all sides, "
            f"zero floor cast shadow, crisp edge silhouette, NO TEXT, no letters, no numbers, no watermark, no UI frame.",
            encoding="utf-8",
        )
        ok = False
        for attempt in range(1, 4):
            cmd = [
                "/usr/bin/python3", GEN_SCRIPT, "image",
                "--prompt-file", str(pf),
                "--output", str(raw),
                "--model", "gemini-2.5-flash-image",
                "--aspect-ratio", "1:1",
            ]
            res = subprocess.run(cmd, capture_output=True, text=True)
            if res.returncode == 0 and raw.exists() and raw.stat().st_size > 20000:
                print(f"  [ok raw] {name} ({raw.stat().st_size // 1024} KB)")
                ok = True
                break
            print(f"  [retry {attempt}] {name}: {res.stderr[-180:]}")
            time.sleep(8 * attempt)
        if not ok:
            raise RuntimeError(f"Failed to generate {name}")
        time.sleep(1.0)

    from rembg import new_session, remove
    session = new_session("birefnet-general", providers=["CPUExecutionProvider"])

    qa = Image.new("RGB", (4 * 320 + 20, 380), (20, 44, 42))
    dr = ImageDraw.Draw(qa)
    dr.text((14, 12), "Style A v0.5.0 Floating 3D Hex Arena Islands & MVP Laurel QA (BiRefNet CPU)", fill=(252, 220, 120))

    for i, (rel, target_sz, _) in enumerate(ISLANDS):
        name = pathlib.Path(rel).stem
        out_path = ROOT / rel
        out_path.parent.mkdir(parents=True, exist_ok=True)
        im = Image.open(RAW_DIR / f"{name}.png").convert("RGBA")
        rgba = remove(im, session=session)
        px = rgba.load()
        w, h = rgba.size
        for y in range(h):
            for x in range(w):
                r, g, b, a = px[x, y]
                if a < 16 or (a < 105 and r > 234 and g > 234 and b > 234):
                    px[x, y] = (0, 0, 0, 0)
        bbox = rgba.getbbox()
        if bbox:
            crop = rgba.crop(bbox)
            cw0, ch0 = crop.size
            inner = int(target_sz * 0.92)
            scale = inner / max(cw0, ch0)
            nw, nh = max(1, int(round(cw0 * scale))), max(1, int(round(ch0 * scale)))
            resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
            out = Image.new("RGBA", (target_sz, target_sz), (0, 0, 0, 0))
            out.paste(resized, ((target_sz - nw) // 2, (target_sz - nh) // 2), resized)
        else:
            out = rgba.resize((target_sz, target_sz), Image.Resampling.LANCZOS)
        out.save(out_path, optimize=True)

        x0 = 10 + i * 320
        bg = (28, 62, 58) if i % 2 == 0 else (46, 84, 78)
        dr.rectangle([x0 + 6, 46, x0 + 312, 342], fill=bg)
        thumb = out.resize((286, 286), Image.Resampling.LANCZOS)
        qa.paste(thumb, (x0 + 16, 52), thumb)
        dr.text((x0 + 12, 348), f"{name} ({out_path.stat().st_size // 1024}KB)", fill=(240, 242, 234))
        print(f"  [saved] {rel} ({out_path.stat().st_size // 1024} KB)")

    qa.save("/tmp/zcds_v05_islands_qa.jpg", quality=92)
    print("[DONE] v0.5.0 islands + backdrop ready -> /tmp/zcds_v05_islands_qa.jpg")


if __name__ == "__main__":
    main()
