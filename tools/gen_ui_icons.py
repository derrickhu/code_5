#!/usr/bin/env python3
"""《三国占城令》v0.3.0 Style A 定制 UI 徽章图标批量生成（Vertex AI + BiRefNet CPU 去底）。
产出 6 枚零白边高质感瓷玉/鎏金图标：Assets/Resources/Art/UI/Icons/icon_*.png
"""
from __future__ import annotations
import os
import pathlib
import subprocess
import time
from PIL import Image, ImageDraw

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
OUT_DIR = ROOT / "Assets" / "Resources" / "Art" / "UI" / "Icons"
OUT_DIR.mkdir(parents=True, exist_ok=True)
RAW_DIR = pathlib.Path("/tmp/zcds_ui_icons_raw")
RAW_DIR.mkdir(parents=True, exist_ok=True)
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

ICONS = [
    ("icon_coin",      "gleaming stack of three ancient Chinese Three Kingdoms golden square-hole bronze coins with delicate embossed rim, warm museum studio lighting, Style A miniature ceramic-gold game UI icon"),
    ("icon_trophy",    "ornate imperial Three Kingdoms golden jade chalice trophy with dragon handles and emerald jewel centerpiece, crisp silhouette, Style A glossy miniature ceramic-gold game UI icon"),
    ("icon_fireship",  "stylized miniature Three Kingdoms Red Cliff wooden warship engulfed in vibrant golden-orange stylized flames with emerald sail crest, crisp game skill medallion icon"),
    ("icon_wood",      "neat bundle of warm cedar timber logs tied with antique brass band and tiny jade leaf, Style A painted tabletop miniature game resource icon"),
    ("icon_swords_vs", "crossed ancient Chinese jade-hilted Jian sword and gilded bronze halberd forming an iconic clash crest with subtle warm spark, Style A game UI PvP icon"),
    ("icon_friends",   "pair of gleaming antique gold and celadon-jade Chinese tiger tally tokens (Hufu) side by side tied with red silk cord, Style A miniature game UI icon"),
]


def main():
    for name, desc in ICONS:
        raw = RAW_DIR / f"{name}.png"
        if raw.exists() and raw.stat().st_size > 15000:
            print(f"  [skip raw] {name}")
            continue
        pf = RAW_DIR / f"{name}.txt"
        pf.write_text(
            f"Single centered game UI icon: {desc}. "
            f"Isolated directly on pure solid flat white (#FFFFFF) background with generous whitespace margin, "
            f"zero floor shadow, zero drop shadow, crisp clean silhouette readable at 64px, "
            f"NO TEXT, no letters, no numbers, no borders, no boxes.",
            encoding="utf-8",
        )
        for attempt in range(1, 4):
            cmd = [
                "/usr/bin/python3", GEN_SCRIPT, "image",
                "--prompt-file", str(pf),
                "--output", str(raw),
                "--model", "gemini-2.5-flash-image",
                "--aspect-ratio", "1:1",
            ]
            res = subprocess.run(cmd, capture_output=True, text=True)
            if res.returncode == 0 and raw.exists() and raw.stat().st_size > 15000:
                print(f"  [ok raw] {name} ({raw.stat().st_size // 1024} KB)")
                break
            time.sleep(10 * attempt)
        time.sleep(1.5)

    from rembg import new_session, remove
    session = new_session("birefnet-general", providers=["CPUExecutionProvider"])
    qa = Image.new("RGB", (6 * 160 + 20, 200), (30, 44, 40))
    dr = ImageDraw.Draw(qa)
    for i, (name, _) in enumerate(ICONS):
        im = Image.open(RAW_DIR / f"{name}.png").convert("RGBA")
        rgba = remove(im, session=session)
        px = rgba.load()
        w, h = rgba.size
        for y in range(h):
            for x in range(w):
                r, g, b, a = px[x, y]
                if a < 14 or (a < 90 and r > 235 and g > 235 and b > 235):
                    px[x, y] = (0, 0, 0, 0)
        bbox = rgba.getbbox()
        if bbox:
            crop = rgba.crop(bbox)
            cw, ch = crop.size
            scale = 224.0 / max(cw, ch)
            nw, nh = max(1, int(round(cw * scale))), max(1, int(round(ch * scale)))
            resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
            out = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
            out.paste(resized, ((256 - nw) // 2, (256 - nh) // 2), resized)
        else:
            out = rgba.resize((256, 256), Image.Resampling.LANCZOS)
        out.save(OUT_DIR / f"{name}.png", optimize=True)
        bg = (48, 68, 62) if i % 2 == 0 else (126, 152, 140)
        x0 = 10 + i * 160
        dr.rectangle([x0, 20, x0 + 150, 170], fill=bg)
        qa.paste(out.resize((136, 136), Image.Resampling.LANCZOS), (x0 + 7, 27), out.resize((136, 136), Image.Resampling.LANCZOS))
        dr.text((x0 + 8, 176), name, fill=(240, 240, 232))
        print(f"  [icon] {name}.png ({(OUT_DIR / f'{name}.png').stat().st_size // 1024} KB)")
    qa.save("/tmp/zcds_ui_icons_qa.jpg", quality=92)
    print("[DONE] 6 Style A UI icons saved -> /tmp/zcds_ui_icons_qa.jpg")


if __name__ == "__main__":
    main()
