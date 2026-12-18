#!/usr/bin/env python3
"""
生成给美术团队直接审阅的《三国占城令 · 美术生产标准参考图板》：
  - docs/art-standard-board.png （高清一图流规范展板：官方色板 + 21将4.5头身统一基准 + 建筑3阶剪影 + 4x2序列帧规范 + 纯黑光学VFX + 品质卡框/奢华卡匣）
  - docs/art-standard-showcase.html （美术团队浏览器交互式检视页）
"""
from __future__ import annotations

import base64
import io
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

PROJ = Path("/Users/huyi/dk_proj/code_5")
ART = PROJ / "Assets" / "Resources" / "Art"
DOCS = PROJ / "docs"

FONT_CANDIDATES = [
    PROJ / "Assets" / "Resources" / "Fonts" / "SanGuoHeavy.ttf",
    Path("/System/Library/Fonts/PingFang.ttc"),
    Path("/System/Library/Fonts/STHeiti Medium.ttc"),
]


def load_font(size: int) -> ImageFont.FreeTypeFont:
    for p in FONT_CANDIDATES:
        if p.exists():
            try:
                return ImageFont.truetype(str(p), size)
            except Exception:
                pass
    return ImageFont.load_default()


def paste_fit(canvas: Image.Image, img_path: Path, box: tuple[int, int, int, int], pad: int = 6):
    if not img_path.exists():
        return
    with Image.open(img_path) as raw:
        im = raw.convert("RGBA")
        x0, y0, x1, y1 = box
        tw = max(1, (x1 - x0) - pad * 2)
        th = max(1, (y1 - y0) - pad * 2)
        scale = min(tw / im.width, th / im.height)
        nw = max(1, int(round(im.width * scale)))
        nh = max(1, int(round(im.height * scale)))
        res = im.resize((nw, nh), Image.Resampling.LANCZOS)
        ox = x0 + (x1 - x0 - nw) // 2
        oy = y0 + (y1 - y0 - nh) // 2
        canvas.alpha_composite(res, (ox, oy))


def img_to_data_uri(path: Path, max_w: int = 360) -> str:
    if not path.exists():
        return ""
    with Image.open(path) as im:
        im = im.convert("RGBA")
        if im.width > max_w:
            r = max_w / im.width
            im = im.resize((max_w, max(1, int(im.height * r))), Image.Resampling.LANCZOS)
        buf = io.BytesIO()
        im.save(buf, format="PNG", optimize=True)
        return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode("ascii")


def build_board():
    W, H = 2200, 1680
    bg = Image.new("RGBA", (W, H), (22, 28, 30, 255))
    draw = ImageDraw.Draw(bg)

    f_title = load_font(44)
    f_sub = load_font(22)
    f_sec = load_font(26)
    f_lbl = load_font(17)
    f_sm = load_font(15)

    # Top Header Bar
    draw.rectangle([0, 0, W, 118], fill=(16, 44, 42, 255))
    draw.rectangle([0, 114, W, 118], fill=(232, 184, 78, 255))
    draw.text((42, 20), "《三国占城令》Style A「瓷玉微缩沙盘」美术生产标准参考图板 v2.0", font=f_title, fill=(246, 224, 158, 255))
    draw.text((44, 76), "视觉北极星：60-30-10 日间通透 · 左上45°统一暖阳主光 · 4.5头身博物馆战棋微缩手办 · ASTC 4×4 Q100 零降质 · BiRefNet 零白边", font=f_sub, fill=(218, 232, 224, 255))

    # ==================== SECTION 1: Official Color Palette ====================
    y = 140
    draw.text((42, y), "一、官方主色板与冷暖层次规范（60% 舒缓冷青沙盘地台 / 30% 阵营中景建筑 / 10% 鎏金高光与技能焦距）", font=f_sec, fill=(238, 198, 102, 255))
    swatches = [
        ("青瓷水域", "#4C8C8A", (76, 140, 138)),
        ("温玉台基", "#B7CEBE", (183, 206, 190)),
        ("羊皮卷底", "#F3E8D0", (243, 232, 208)),
        ("蜀汉翠玉", "#2E9A66", (46, 154, 102)),
        ("曹魏玄蓝", "#3A6EA5", (58, 110, 165)),
        ("东吴朱赤", "#C94436", (201, 68, 54)),
        ("群雄紫金", "#7C459C", (124, 69, 156)),
        ("鎏金主焦", "#E8B84E", (232, 184, 78)),
        ("暗墨描边", "#1C2426", (28, 36, 38)),
        ("敌军绯红", "#C4343B", (196, 52, 59)),
    ]
    sx = 42
    sy = y + 40
    for name, hx, rgb in swatches:
        draw.rounded_rectangle([sx, sy, sx + 196, sy + 72], radius=10, fill=(*rgb, 255), outline=(232, 184, 78, 190), width=2)
        lum = 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]
        tc = (24, 28, 30, 255) if lum > 155 else (248, 244, 234, 255)
        draw.text((sx + 12, sy + 12), name, font=f_lbl, fill=tc)
        draw.text((sx + 12, sy + 40), hx, font=f_sm, fill=tc)
        sx += 212

    # ==================== SECTION 2: 21 Unified Miniature Heroes ====================
    y = 278
    draw.text((42, y), "二、全阵营 4.5 头身手办名将立绘基准（512×512 PNG · 四边留白 ≥5% · 脚底锚定 8% · 禁 Q 版大头混搭）", font=f_sec, fill=(238, 198, 102, 255))
    sample_units = [
        ("蜀·关羽", "Units/unit_shu_guanyu.png"),
        ("蜀·赵云", "Units/unit_shu_zhaoyun.png"),
        ("蜀·张飞", "Units/unit_shu_zhangfei.png"),
        ("蜀·白毦", "Units/unit_shu_baiers.png"),
        ("魏·司马懿", "Units/unit_wei_simayi.png"),
        ("魏·典韦", "Units/unit_wei_dianwei.png"),
        ("魏·虎豹骑", "Units/unit_wei_cavalry.png"),
        ("吴·周瑜", "Units/unit_wu_zhouyu.png"),
        ("吴·甘宁", "Units/unit_wu_ganning.png"),
        ("吴·火弓", "Units/unit_wu_firearcher.png"),
        ("群·吕布", "Units/unit_qun_lvbu.png"),
        ("群·貂蝉", "Units/unit_qun_diaochan.png"),
        ("群·张角", "Units/unit_qun_zhangjiao.png"),
        ("群·西凉骑", "Units/unit_qun_xiliang.png"),
    ]
    ux, uy = 42, y + 40
    cw, ch = 144, 178
    for idx, (lbl, rel) in enumerate(sample_units):
        x0 = ux + idx * (cw + 8)
        draw.rounded_rectangle([x0, uy, x0 + cw, uy + ch], radius=10, fill=(38, 48, 52, 255), outline=(92, 118, 114, 255), width=2)
        # Footline guide
        foot_y = uy + ch - 34
        draw.line([(x0 + 8, foot_y), (x0 + cw - 8, foot_y)], fill=(232, 184, 78, 110), width=1)
        paste_fit(bg, ART / rel, (x0 + 4, uy + 4, x0 + cw - 4, uy + ch - 28), pad=4)
        draw.text((x0 + 10, uy + ch - 24), lbl, font=f_sm, fill=(242, 236, 222, 255))

    # ==================== SECTION 3: Buildings & Architecture Archetypes ====================
    y = 524
    draw.text((42, y), "三、沙盘等距微缩建筑基准（28°-32° 俯视 · 坐实六边形石基 · 6 大兵种轮廓一眼可辨 · 敌军红黑区分）", font=f_sec, fill=(238, 198, 102, 255))
    buildings = [
        ("粮仓(经济)", "Buildings/bld_granary.png"),
        ("步兵营", "Buildings/bld_barracks_shu.png"),
        ("神射靶场", "Buildings/bld_bar_archer.png"),
        ("铁骑马厩", "Buildings/bld_bar_cavalry.png"),
        ("谋士星坛", "Buildings/bld_bar_mage.png"),
        ("无双霸主殿", "Buildings/bld_bar_warlord.png"),
        ("连弩箭塔", "Buildings/bld_tower_pagoda.png"),
        ("霹雳投石台", "Buildings/bld_tower_catapult.png"),
        ("八卦雷塔", "Buildings/bld_tower_lightning.png"),
        ("敌军箭营", "Buildings/bld_enemy_archery.png"),
        ("敌军主城", "Buildings/bld_enemy_citadel.png"),
    ]
    bx, by = 42, y + 40
    bw, bh = 186, 176
    for idx, (lbl, rel) in enumerate(buildings):
        x0 = bx + idx * (bw + 8)
        draw.rounded_rectangle([x0, by, x0 + bw, by + bh], radius=10, fill=(48, 66, 60, 255), outline=(126, 166, 148, 255), width=2)
        paste_fit(bg, ART / rel, (x0 + 6, by + 6, x0 + bw - 6, by + bh - 28), pad=4)
        draw.text((x0 + 12, by + bh - 24), lbl, font=f_sm, fill=(246, 240, 226, 255))

    # ==================== SECTION 4: 4x2 Animation Sheet Spec ====================
    y = 768
    draw.text((42, y), "四、名将 4×2 动作序列帧硬规格（1024×512 PNG · 上排4帧行军 / 下排4帧攻击 · 脚底居中对齐误差 ≤4px · 零跨格残丝）", font=f_sec, fill=(238, 198, 102, 255))
    anim_samples = [
        ("吕布 4×2 (1024×512)", "Units/unit_qun_lvbu_anim.png"),
        ("周瑜 4×2 (1024×512)", "Units/unit_wu_zhouyu_anim.png"),
        ("貂蝉 4×2 (1024×512)", "Units/unit_qun_diaochan_anim.png"),
    ]
    ax, ay = 42, y + 40
    aw, ah = 690, 345
    for idx, (lbl, rel) in enumerate(anim_samples):
        x0 = ax + idx * (aw + 22)
        draw.rounded_rectangle([x0, ay, x0 + aw, ay + ah], radius=10, fill=(32, 40, 44, 255), outline=(232, 184, 78, 180), width=2)
        # Draw 4x2 grid overlay
        gx0, gy0, gx1, gy1 = x0 + 10, ay + 34, x0 + aw - 10, ay + ah - 10
        paste_fit(bg, ART / rel, (gx0, gy0, gx1, gy1), pad=2)
        cell_w = (gx1 - gx0) / 4.0
        cell_h = (gy1 - gy0) / 2.0
        for c in range(1, 4):
            cx = int(gx0 + c * cell_w)
            draw.line([(cx, gy0), (cx, gy1)], fill=(232, 184, 78, 95), width=1)
        draw.line([(gx0, int(gy0 + cell_h)), (gx1, int(gy0 + cell_h))], fill=(232, 184, 78, 95), width=1)
        draw.text((x0 + 14, ay + 8), f"{lbl}   |   Row1: Walk 0-3   ·   Row2: Attack 0-3", font=f_lbl, fill=(246, 224, 158, 255))

    # ==================== SECTION 5: Pure-Black Optical VFX + Luxury UI Frames & Chests ====================
    y = 1180
    draw.text((42, y), "五、手绘光学双 Pass VFX（纯黑底反预乘提取 · 零黑晕）", font=f_sec, fill=(238, 198, 102, 255))
    draw.text((1040, y), "六、2× Retina UI 品质框（9-Slice PPU=200）与 2.5D 奢华卡匣", font=f_sec, fill=(238, 198, 102, 255))

    vfxs = [
        ("赤壁火雨", "Vfx/fx_skill_firestorm.png"),
        ("玄冰雷狱", "Vfx/fx_skill_frostnova.png"),
        ("无双血斩", "Vfx/fx_skill_crimson_cleave.png"),
        ("玉盾固阵", "Vfx/fx_skill_shield_sanctuary.png"),
    ]
    vx, vy = 42, y + 40
    for idx, (lbl, rel) in enumerate(vfxs):
        x0 = vx + idx * 240
        # Sunlit sand/grass background to prove 0 black halo!
        draw.rounded_rectangle([x0, vy, x0 + 226, vy + 240], radius=12, fill=(170, 194, 148, 255), outline=(232, 184, 78, 180), width=2)
        paste_fit(bg, ART / rel, (x0 + 6, vy + 6, x0 + 220, vy + 206), pad=4)
        draw.rectangle([x0, vy + 208, x0 + 226, vy + 240], fill=(24, 34, 34, 220))
        draw.text((x0 + 14, vy + 214), f"{lbl}（亮地零黑边）", font=f_sm, fill=(248, 240, 220, 255))

    ui_items = [
        ("稀有蓝框", "UI/ui_card_rare.png"),
        ("史诗紫框", "UI/ui_card_epic.png"),
        ("传奇鎏金框", "UI/ui_card_legend.png"),
        ("鎏金名将匣", "UI/Icons/icon_gacha_hero_pack.png"),
        ("青玉传国匣", "UI/Icons/icon_gacha_artifact_pack.png"),
    ]
    ix, iy = 1040, y + 40
    for idx, (lbl, rel) in enumerate(ui_items):
        x0 = ix + idx * 224
        draw.rounded_rectangle([x0, iy, x0 + 212, iy + 240], radius=12, fill=(32, 42, 44, 255), outline=(140, 152, 146, 255), width=2)
        paste_fit(bg, ART / rel, (x0 + 10, iy + 10, x0 + 202, iy + 204), pad=4)
        draw.text((x0 + 14, iy + 212), lbl, font=f_lbl, fill=(246, 224, 158, 255))

    # Footer Checklist Bar
    draw.rectangle([0, H - 140, W, H], fill=(16, 36, 36, 255))
    draw.rectangle([0, H - 140, W, H - 136], fill=(232, 184, 78, 255))
    draw.text((42, H - 122), "交稿与入库硬门禁（美术提交后统一执行 python3 tools/audit_art_standard.py 秒级验收）：", font=f_sec, fill=(246, 224, 158, 255))
    draw.text((42, H - 82), "1) 贴图画质：WeixinMiniGame 一律 ASTC 4×4 原尺寸质量 100（禁降 6×6/8×8）  2) 抠图红线：默认 BiRefNet 透明通道，禁白边/黑晕/方框残底 (bbox_fill < 0.88)", font=f_sub, fill=(224, 236, 230, 255))
    draw.text((42, H - 46), "3) 资产分层：核心24将/首章入 Assets/Resources/Art/；S2+新名将/皮肤/大地图入 Assets/ArtCdn/<pack>/ 走统一 CDN  4) UI 2× Retina + WCAG ≥4.5:1 + 56px 触控", font=f_sub, fill=(224, 236, 230, 255))

    out_png = DOCS / "art-standard-board.png"
    bg.convert("RGB").save(out_png, format="PNG", optimize=True)
    print(f"[OK] Visual Art Standard Board -> {out_png} ({out_png.stat().st_size // 1024} KB)")

    # Generate lightweight self-contained HTML viewer for the Art Team
    board_uri = img_to_data_uri(out_png, max_w=1600)
    html = f"""<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>《三国占城令》美术生产标准与视觉验收展板 v2.0</title>
<style>
  body {{ margin:0; background:#12191b; color:#f2ead8; font-family:-apple-system,BlinkMacSystemFont,"PingFang SC","Microsoft YaHei",sans-serif; }}
  .wrap {{ max-width:1440px; margin:0 auto; padding:28px 24px 60px; }}
  h1 {{ color:#f4d482; margin:0 0 8px; font-size:28px; }}
  .sub {{ color:#a9c4bc; margin:0 0 22px; font-size:15px; }}
  .card {{ background:#1b2628; border:1px solid #35504d; border-radius:14px; padding:18px; margin-bottom:20px; }}
  .board {{ width:100%; border-radius:10px; border:1px solid #d5ab4e; display:block; }}
  table {{ width:100%; border-collapse:collapse; font-size:14px; margin-top:8px; }}
  th, td {{ border:1px solid #2e4544; padding:10px 12px; text-align:left; }}
  th {{ background:#143130; color:#f4d482; }}
  .tag {{ display:inline-block; padding:2px 8px; border-radius:6px; background:#235748; color:#bff5dc; font-size:12px; }}
  code {{ background:#101a1c; padding:2px 6px; border-radius:4px; color:#f4d482; }}
</style>
</head>
<body>
<div class="wrap">
  <h1>《三国占城令》Style A「瓷玉微缩沙盘」美术生产标准展板 v2.0</h1>
  <p class="sub">面向内部与外包美术团队的唯一生产规范真源 · 配套文档：<code>docs/09-美术生产标准与视觉验收规范.md</code> · 自动质检脚本：<code>tools/audit_art_standard.py</code></p>
  <div class="card">
    <img class="board" src="{board_uri}" alt="Art Standard Board" />
  </div>
  <div class="card">
    <h2 style="margin-top:0;color:#f4d482;">六大品类美术交稿规格速查表</h2>
    <table>
      <tr><th>资产类别</th><th>存放目录</th><th>画布规格</th><th>视角/构图规范</th><th>格式与导入红线</th></tr>
      <tr><td>武将/士兵立绘</td><td><code>Resources/Art/Units/</code> 或 <code>ArtCdn/&lt;season&gt;/</code></td><td><code>512×512</code> 透明 PNG</td><td>4.5 头身微缩手办 · 四边留白 ≥5% · 脚底锚定 6%-10%</td><td>BiRefNet 抠图零白边 · ASTC 4×4 Q100 · Mipmap Kaiser</td></tr>
      <tr><td>武将战斗序列帧</td><td><code>Resources/Art/Units/*_anim.png</code></td><td><code>1024×512</code>（4×2 网格）</td><td>上排 4 帧行军、下排 4 帧攻击 · 脚底居中误差 ≤4px</td><td>无跨格残丝 · mipmapEnabled=false · ASTC 4×4 Q100</td></tr>
      <tr><td>沙盘微缩建筑</td><td><code>Resources/Art/Buildings/</code></td><td><code>512×512</code> 透明 PNG</td><td>28°-32° 等距俯视 · 坐实六边形石台基 · 6 兵种强轮廓</td><td>敌军统一红黑暗铜 · Mipmap Trilinear 4× Aniso</td></tr>
      <tr><td>技能手绘 VFX</td><td><code>Resources/Art/Vfx/</code></td><td><code>512×512</code> 透明 PNG</td><td>纯黑 <code>#000000</code> 画布生成 → 光学反预乘提取</td><td>亮地零黑晕 · 禁扁平贴纸 · 亮底双 Pass 混合</td></tr>
      <tr><td>UI 商业皮肤</td><td><code>Resources/Art/UI/</code></td><td>2× Retina (<code>PPU=200</code>)</td><td>固定左上 45° 暖阳高光 · 雕花包角/铆钉 · 清晰 9-Slice</td><td><code>ArtImporter.UiBorders</code> 精确切边 · WCAG ≥4.5:1</td></tr>
      <tr><td>渠道随包资产</td><td><code>tools/wx_assets/</code> &amp; <code>loading-cover.json</code></td><td>封面 <code>1080×1920</code> · 分享图 5:4</td><td>含书法国潮主标 · 8+ 适龄标 · 48 字忠告</td><td>分享图 <code>≤500KB</code> · 封面自动合入四端动态版本号</td></tr>
    </table>
  </div>
</div>
</body>
</html>
"""
    out_html = DOCS / "art-standard-showcase.html"
    out_html.write_text(html, encoding="utf-8")
    print(f"[OK] Art Standard Interactive Page -> {out_html} ({out_html.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    build_board()
