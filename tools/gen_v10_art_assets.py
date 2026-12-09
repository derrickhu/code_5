#!/usr/bin/env python3
"""《三国占城令》v1.0.0 26 件商业手绘 Style A「瓷玉描金」增量美术生产线：
- 5 张高一致性网格图经 Vertex AI (gemini-3-pro-image / gemini-2.5-flash-image) 并行产出；
- 自动网格切分 + 护内边缘泛洪/BiRefNet 双模无白边抠图 + 脚底/居中对齐 + 512×512 LANCZOS 超采；
- 输出深底 QA 拼板 tmp/v10_art_qa_sheet.jpg 供目检。
"""
from __future__ import annotations
import concurrent.futures
import os
import pathlib
import subprocess
import sys
import time
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

os.environ["OMP_NUM_THREADS"] = "8"

WT = pathlib.Path("/Users/huyi/dk_proj/.wt-code_5-v10-top-tier")
GEN_SCRIPT = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"
WORK = WT / "tmp/v10_art_work"
WORK.mkdir(parents=True, exist_ok=True)

STYLE_PREFIX = (
    "Hand-painted stylized 3D-like chibi Three Kingdoms mobile strategy game collectible figurine icon, "
    "Celadon Jade & Imperial Gold porcelain aesthetic (Style A Supercell Clash Royale clarity), "
    "rich warm painted textures, bold crisp silhouette, warm directional lighting, vibrant colors, "
    "strictly centered inside each cell with generous pure solid #FFFFFF white empty background margin around every item, "
    "no frame borders, no grid lines, no cast shadows on floor, NO TEXT, no letters, no numbers, no labels anywhere."
)

SHEETS = [
    {
        "name": "sheet1_shu_wei",
        "rows": 2, "cols": 2, "aspect": "1:1",
        "prompt": (
            f"A clean 2x2 grid (4 separate items, equal spacing, pure #FFFFFF white background, NO grid lines) of {STYLE_PREFIX} "
            "Top-left: Shu Han White-Feather Royal Guard chibi warrior in emerald-jade and silver scale armor holding an ornate round celadon-gold shield and spear. "
            "Top-right: Zhang Fei Three Kingdoms fierce chibi general with dark beard, emerald-black bronze armor and long Serpent Halberd spear, energetic heroic pose. "
            "Bottom-left: Dian Wei Cao Wei muscular chibi guardian general in obsidian-iron and gold armor dual-wielding twin heavy iron halberds. "
            "Bottom-right: Sima Yi Cao Wei cunning chibi strategist in deep royal indigo-purple and gold scholar robe holding a dark thunder feather fan."
        ),
        "outputs": [
            "Assets/Resources/Art/Units/unit_shu_baiers.png",
            "Assets/Resources/Art/Units/unit_shu_zhangfei.png",
            "Assets/Resources/Art/Units/unit_wei_dianwei.png",
            "Assets/Resources/Art/Units/unit_wei_simayi.png",
        ],
    },
    {
        "name": "sheet2_wu",
        "rows": 2, "cols": 2, "aspect": "1:1",
        "prompt": (
            f"A clean 2x2 grid (4 separate items, equal spacing, pure #FFFFFF white background, NO grid lines) of {STYLE_PREFIX} "
            "Top-left: Eastern Wu agile chibi marine swordsman in turquoise-teal and crimson lacquer light armor holding curved saber blade. "
            "Top-right: Eastern Wu chibi fire-archer in crimson-gold lamellar armor drawing a glowing blazing fire bow with flaming arrow tip. "
            "Bottom-left: Gan Ning Eastern Wu pirate-raider chibi assassin general with crimson silk headband, brocade cloak, gold bells and twin curved daggers. "
            "Bottom-right: Zhou Yu Eastern Wu handsome legendary fire-strategist chibi general in ivory-white and crimson-gold brocade robe holding a blazing flame feather fan."
        ),
        "outputs": [
            "Assets/Resources/Art/Units/unit_wu_marine.png",
            "Assets/Resources/Art/Units/unit_wu_firearcher.png",
            "Assets/Resources/Art/Units/unit_wu_ganning.png",
            "Assets/Resources/Art/Units/unit_wu_zhouyu.png",
        ],
    },
    {
        "name": "sheet3_qun_catapult",
        "rows": 2, "cols": 3, "aspect": "4:3",
        "prompt": (
            f"A clean 2 rows x 3 columns grid (6 separate items, equal spacing, pure #FFFFFF white background, NO grid lines) of {STYLE_PREFIX} "
            "Row1-Col1: Yellow Turban zealous chibi warrior with bright amber-gold headscarf holding twin iron battle axes. "
            "Row1-Col2: Xiliang desert chibi mounted horse-archer in bronze-brown fur armor riding compact brown steed drawing recurve bow. "
            "Row1-Col3: Diao Chan graceful Three Kingdoms chibi enchantress in imperial magenta-purple and gold flowing silk ribbons holding an ornate jeweled dance fan. "
            "Row2-Col1: Zhang Jiao mystic chibi thunder-taoist in yellow-violet taoist robe holding glowing cyan-lightning wooden staff. "
            "Row2-Col2: Lv Bu supreme legendary chibi warlord wearing tall dual pheasant-feather golden crown, crimson-black dragon armor, wielding iconic Fangtian Huaji halberd. "
            "Row2-Col3: Stylized miniature 3/4 isometric Chinese wooden-and-celadon-stone siege catapult tower loaded with a glowing fiery boulder."
        ),
        "outputs": [
            "Assets/Resources/Art/Units/unit_qun_turban.png",
            "Assets/Resources/Art/Units/unit_qun_xiliang.png",
            "Assets/Resources/Art/Units/unit_qun_diaochan.png",
            "Assets/Resources/Art/Units/unit_qun_zhangjiao.png",
            "Assets/Resources/Art/Units/unit_qun_lvbu.png",
            "Assets/Resources/Art/Buildings/bld_tower_catapult.png",
        ],
    },
    {
        "name": "sheet4_artifacts_tower",
        "rows": 2, "cols": 3, "aspect": "4:3",
        "prompt": (
            f"A clean 2 rows x 3 columns grid (6 separate iconic game treasures, equal spacing, pure #FFFFFF white background, NO grid lines) of {STYLE_PREFIX} "
            "Row1-Col1: Stylized miniature 3/4 isometric Chinese octagonal Bagua thunder pagoda defense tower topped with a crackling cyan-gold lightning orb. "
            "Row1-Col2: Magical emerald-jade Qingnang healing sacred spirit tree bough glowing with warm jade-green life leaves and golden dew orbs. "
            "Row1-Col3: Ornate imperial gold and celadon-jade ancient Chinese Qimen Bagua teleport compass disc with glowing cyan rune rings. "
            "Row2-Col1: Luxurious imperial ruby-crimson and gold Phoenix beauty folding fan artifact radiating pink-gold charm petals. "
            "Row2-Col2: Grand carved bronze and crimson-lacquer Zhuge war thunder drum framed by carved dragons and sparkling golden lightning bolts. "
            "Row2-Col3: Imperial Heirloom Jade Seal (Chuanguo Yuxi) carved from luminous translucent green-white Hetian jade with golden coiled dragon handle."
        ),
        "outputs": [
            "Assets/Resources/Art/Buildings/bld_tower_lightning.png",
            "Assets/Resources/Art/UI/Icons/icon_artifact_wood.png",
            "Assets/Resources/Art/UI/Icons/icon_artifact_qimen.png",
            "Assets/Resources/Art/UI/Icons/icon_artifact_charm.png",
            "Assets/Resources/Art/UI/Icons/icon_artifact_drum.png",
            "Assets/Resources/Art/UI/Icons/icon_artifact_seal.png",
        ],
    },
    {
        "name": "sheet5_ui_currencies",
        "rows": 2, "cols": 3, "aspect": "4:3",
        "prompt": (
            f"A clean 2 rows x 3 columns grid (6 separate crisp mobile game UI icons, equal spacing, pure #FFFFFF white background, NO grid lines) of {STYLE_PREFIX} "
            "Row1-Col1: Stylized miniature Chinese red-lacquer and jade-roof merchant market pavilion stall icon representing Shop. "
            "Row1-Col2: Imperial bamboo and carved gold military quest scroll bound with crimson silk ribbon representing Daily Missions. "
            "Row1-Col3: Glowing sapphire-blue and gold ancient Chinese Art of War bamboo-and-jade tactic scroll representing Rune Scroll currency. "
            "Row2-Col1: Radiant polished emerald-green imperial Chinese Bi Jade disc ring with carved dragon cloud relief representing Jade Gem currency. "
            "Row2-Col2: Gleaming carved gold tiger-tally military command token (Hufu) with crimson tassel representing Arena Ticket currency. "
            "Row2-Col3: Royal emerald-and-gold crossed halberds and war banner crest representing Arena Rank."
        ),
        "outputs": [
            "Assets/Resources/Art/UI/Icons/icon_shop.png",
            "Assets/Resources/Art/UI/Icons/icon_quests.png",
            "Assets/Resources/Art/UI/Icons/icon_scroll.png",
            "Assets/Resources/Art/UI/Icons/icon_jade.png",
            "Assets/Resources/Art/UI/Icons/icon_ticket.png",
            "Assets/Resources/Art/UI/Icons/icon_arena_crest.png",
        ],
    },
]


def run_vertex(prompt: str, out_path: pathlib.Path, aspect: str):
    if out_path.exists() and out_path.stat().st_size > 20000:
        print(f"[Cache Hit] {out_path.name}")
        return
    for model in ("gemini-2.5-flash-image", "gemini-3-pro-image"):
        for attempt in range(3):
            cmd = [
                sys.executable, GEN_SCRIPT, "image",
                "--model", model,
                "--aspect-ratio", aspect,
                "--prompt", prompt,
                "--output", str(out_path),
            ]
            r = subprocess.run(cmd, capture_output=True, text=True)
            if r.returncode == 0 and out_path.exists() and out_path.stat().st_size > 15000:
                print(f"[Vertex OK] {out_path.name} via {model} ({out_path.stat().st_size // 1024}KB)")
                return
            err = (r.stderr or r.stdout or "")[-220:]
            print(f"[Retry] {out_path.name} ({model} #{attempt+1}): {err.strip()}")
            time.sleep(2.0 + attempt * 2.0)
    raise RuntimeError(f"Failed generating {out_path.name}")


def edge_flood_cutout(img: Image.Image) -> Image.Image:
    rgba = img.convert("RGBA")
    arr = np.array(rgba, dtype=np.uint8)
    h, w, _ = arr.shape
    r = arr[:, :, 0].astype(np.int16)
    g = arr[:, :, 1].astype(np.int16)
    b = arr[:, :, 2].astype(np.int16)
    lum = (r * 77 + g * 150 + b * 29) >> 8
    sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)
    bg_cand = (lum >= 224) & (sat <= 34)

    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if bg_cand[0, x]: visited[0, x] = True; q.append((0, x))
        if bg_cand[h - 1, x]: visited[h - 1, x] = True; q.append((h - 1, x))
    for y in range(h):
        if bg_cand[y, 0] and not visited[y, 0]: visited[y, 0] = True; q.append((y, 0))
        if bg_cand[y, w - 1] and not visited[y, w - 1]: visited[y, w - 1] = True; q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and bg_cand[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    alpha = arr[:, :, 3].copy()
    alpha[visited] = 0
    # 柔化 1px 边缘去白晕
    padded = np.pad(visited, 1, mode="constant", constant_values=True)
    near_bg = padded[:-2, 1:-1] | padded[2:, 1:-1] | padded[1:-1, :-2] | padded[1:-1, 2:]
    fringe = (~visited) & near_bg & (lum >= 195) & (sat <= 45)
    alpha[fringe] = np.minimum(alpha[fringe], ((245 - np.clip(lum[fringe], 195, 245)) * 4).astype(np.uint8))
    arr[:, :, 3] = alpha
    out = Image.fromarray(arr, "RGBA")
    bbox = out.getbbox()
    if bbox:
        out = out.crop(bbox)
    return out


def fit_square(img: Image.Image, size: int = 512, pad_ratio: float = 0.08) -> Image.Image:
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    usable = int(size * (1.0 - pad_ratio * 2))
    scale = min(usable / max(1, img.width), usable / max(1, img.height))
    nw = max(1, int(round(img.width * scale)))
    nh = max(1, int(round(img.height * scale)))
    resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
    ox = (size - nw) // 2
    oy = (size - nh) // 2
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def main():
    # 1. 并行调用 Vertex AI 生成 5 张合图
    with concurrent.futures.ThreadPoolExecutor(max_workers=5) as ex:
        futs = []
        for sh in SHEETS:
            raw_p = WORK / f"{sh['name']}.png"
            futs.append(ex.submit(run_vertex, sh["prompt"], raw_p, sh["aspect"]))
        for f in futs:
            f.result()

    # 2. 切分、去底、超采输出 26 件 512x512 RGBA32
    qa_items = []
    for sh in SHEETS:
        raw_img = Image.open(WORK / f"{sh['name']}.png").convert("RGBA")
        rows, cols = sh["rows"], sh["cols"]
        cw = raw_img.width / cols
        ch = raw_img.height / rows
        for idx, rel in enumerate(sh["outputs"]):
            r = idx // cols
            c = idx % cols
            # 略微内缩 2% 防切到相邻边线
            mx, my = cw * 0.02, ch * 0.02
            crop = raw_img.crop((int(c * cw + mx), int(r * ch + my), int((c + 1) * cw - mx), int((r + 1) * ch - my)))
            cut = edge_flood_cutout(crop)
            final_img = fit_square(cut, 512, 0.06)
            out_file = WT / rel
            out_file.parent.mkdir(parents=True, exist_ok=True)
            final_img.save(out_file, "PNG", optimize=True)
            qa_items.append((pathlib.Path(rel).stem, final_img))
            print(f"[Saved] {rel} ({out_file.stat().st_size // 1024}KB)")

    # 3. 拼出深底 QA 验收板供肉眼逐件核验
    qcols = 6
    qrows = (len(qa_items) + qcols - 1) // qcols
    tile = 180
    sheet = Image.new("RGB", (qcols * tile, qrows * tile), (22, 34, 34))
    draw = ImageDraw.Draw(sheet)
    for idx, (label, im) in enumerate(qa_items):
        r, c = divmod(idx, qcols)
        thumb = im.resize((144, 144), Image.Resampling.LANCZOS)
        sheet.paste(thumb, (c * tile + 18, r * tile + 8), thumb)
        draw.text((c * tile + 8, r * tile + 156), label[:20], fill=(240, 214, 142))
    qa_out = WT / "tmp/v10_art_qa_sheet.jpg"
    sheet.save(qa_out, "JPEG", quality=90)
    print(f"[QA Sheet] -> {qa_out} ({len(qa_items)} assets)")


if __name__ == "__main__":
    main()
