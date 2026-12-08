#!/usr/bin/env python3
"""《三国占城令》v0.4.0 Style A 旗舰美术补全（Vertex AI + BiRefNet CPU 零白边去底）：
1. 2 枚高区分度兵营槽位徽章：tok_barracks_100（银蓝精营盔）、tok_barracks_250（御龙金冠盔）
2. 1 件赤壁火船大招真·烈焰战船：vfx_fireship_warship
3. 9 枚旗舰大厅/局内瓷玉鎏金 UI 图标：牌库、木匣、金匣、九州城、指南兵书、镜头指南针、战术气泡、蜀将头像、魏将头像
"""
from __future__ import annotations
import os
import pathlib
import subprocess
import time
from PIL import Image, ImageDraw

os.environ["OMP_NUM_THREADS"] = "8"

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
RAW_DIR = pathlib.Path("/tmp/zcds_v04_art_raw")
RAW_DIR.mkdir(parents=True, exist_ok=True)
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"

ASSETS = [
    # (rel_out_path, size, desc)
    ("Assets/Resources/Art/Tokens/tok_barracks_100.png", 384,
     "gleaming polished silver-steel and sapphire-blue Three Kingdoms elite general helmet with twin bright azure ceramic plumes resting neatly on a small beveled celadon hex pedestal, crisp miniature tabletop figurine style, warm studio rim lighting"),
    ("Assets/Resources/Art/Tokens/tok_barracks_250.png", 384,
     "ornate imperial gleaming pure gold Three Kingdoms legendary dragon-crown helmet with vibrant crimson phoenix plume and ruby crest resting neatly on a small gilded jade hex pedestal, radiant heroic museum miniature style"),
    ("Assets/Resources/Art/Vfx/vfx_fireship_warship.png", 384,
     "stylized 3/4 top-down painted miniature ancient Chinese Three Kingdoms wooden war galley ship charging straight upward with prow at top, roaring golden-orange stylized flames bursting from its wooden hull and sails, trailing fiery embers behind stern, bold crisp silhouette"),
    ("Assets/Resources/Art/UI/Icons/icon_deck.png", 256,
     "neat fan of three miniature ancient Chinese Three Kingdoms enameled hero cards in jade green, sapphire blue, and gleaming imperial gold frames with subtle golden dragon border, crisp tabletop game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_chest_wood.png", 256,
     "carved dark mahogany lacquered ancient Chinese military supply treasure chest reinforced with gleaming antique brass corner clasps and a jade lock seal, cute miniature 3/4 game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_chest_gold.png", 256,
     "luxurious imperial golden Three Kingdoms royal treasure chest inlaid with emerald jade gems and embossed golden dragon lock, slightly glowing lid seam, crisp 3/4 miniature game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_territory.png", 256,
     "charming miniature celadon-jade ancient Chinese watchtower pagoda standing atop a single gleaming beveled jade hexagonal island tile with golden eaves, crisp tabletop game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_guide.png", 256,
     "unrolled ancient Chinese cream silk tactical military scroll with wooden gold-capped rollers and a bright cinnabar red wax seal stamp in the center, crisp game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_camera_reset.png", 256,
     "ornate antique Chinese bronze-and-jade Fengshui compass medallion with a gleaming golden pointer needle pointing straight north, crisp miniature game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_chat_emote.png", 256,
     "carved cream porcelain and antique gold rounded speech bubble emblem containing three neat jade dots inside, warm museum lighting, crisp game UI icon"),
    ("Assets/Resources/Art/UI/Icons/icon_avatar_shu.png", 256,
     "cute heroic Q-style porcelain figurine bust portrait of a handsome Shu Han Three Kingdoms general wearing emerald jade-and-gold armor and green plumed helmet, warm confident expression, facing slightly right, crisp collectible figurine icon"),
    ("Assets/Resources/Art/UI/Icons/icon_avatar_wei.png", 256,
     "cute fierce Q-style porcelain figurine bust portrait of a formidable Wei Three Kingdoms armored warlord wearing dark iron-obsidian and crimson-gold horned helmet, stern determined eyes, facing slightly left, crisp collectible figurine icon"),
]


def main():
    for rel, _, desc in ASSETS:
        name = pathlib.Path(rel).stem
        raw = RAW_DIR / f"{name}.png"
        if raw.exists() and raw.stat().st_size > 15000:
            print(f"  [skip raw] {name}")
            continue
        pf = RAW_DIR / f"{name}.txt"
        pf.write_text(
            f"Single centered game asset icon: {desc}. "
            f"Isolated directly on pure solid flat white (#FFFFFF) background with generous clean white margin, "
            f"zero floor shadow, zero drop shadow, crisp clean silhouette readable at small mobile scale, "
            f"NO TEXT, no letters, no numbers, no watermark, no frame border.",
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
            if res.returncode == 0 and raw.exists() and raw.stat().st_size > 15000:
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

    cols = 4
    rows = (len(ASSETS) + cols - 1) // cols
    cw, ch = 220, 240
    qa = Image.new("RGB", (cols * cw + 20, rows * ch + 44), (24, 38, 36))
    dr = ImageDraw.Draw(qa)
    dr.text((14, 12), f"Style A v0.4.0 New Bespoke Assets QA ({len(ASSETS)} pcs, BiRefNet CPU)", fill=(250, 218, 120))

    for i, (rel, target_sz, _) in enumerate(ASSETS):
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
                if a < 16 or (a < 105 and r > 232 and g > 232 and b > 232):
                    px[x, y] = (0, 0, 0, 0)
        bbox = rgba.getbbox()
        if bbox:
            crop = rgba.crop(bbox)
            cw0, ch0 = crop.size
            inner = int(target_sz * 0.88)
            scale = inner / max(cw0, ch0)
            nw, nh = max(1, int(round(cw0 * scale))), max(1, int(round(ch0 * scale)))
            resized = crop.resize((nw, nh), Image.Resampling.LANCZOS)
            out = Image.new("RGBA", (target_sz, target_sz), (0, 0, 0, 0))
            out.paste(resized, ((target_sz - nw) // 2, (target_sz - nh) // 2), resized)
        else:
            out = rgba.resize((target_sz, target_sz), Image.Resampling.LANCZOS)
        out.save(out_path, optimize=True)

        r_idx, c_idx = divmod(i, cols)
        x0 = 10 + c_idx * cw
        y0 = 40 + r_idx * ch
        bg = (42, 62, 58) if (r_idx + c_idx) % 2 == 0 else (128, 156, 144)
        dr.rectangle([x0 + 6, y0 + 6, x0 + cw - 6, y0 + ch - 34], fill=bg)
        thumb = out.resize((184, 184), Image.Resampling.LANCZOS)
        qa.paste(thumb, (x0 + (cw - 184) // 2, y0 + 14), thumb)
        dr.text((x0 + 10, y0 + ch - 28), f"{name} ({out_path.stat().st_size // 1024}KB)", fill=(238, 242, 234))
        print(f"  [saved] {rel} ({out_path.stat().st_size // 1024} KB)")

    qa.save("/tmp/zcds_v04_assets_qa.jpg", quality=92)
    print("[DONE] All 12 v0.4.0 bespoke assets saved -> /tmp/zcds_v04_assets_qa.jpg")


if __name__ == "__main__":
    main()
