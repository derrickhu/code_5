#!/usr/bin/env python3
"""
Build compact, ultra-crisp subsetted rounded Chinese display & UI fonts for 《奶油捏捏消》 (code_5).
Sources (100% open-source SIL OFL):
  - ZCOOLKuaiLe-Regular.ttf (站酷快乐体 -> NaiyouDisplay.ttf: bubbly playful display titles & Hero CTA!)
  - ResourceHanRoundedCN-Heavy.ttf (资源圆体 Heavy -> NaiyouRound.ttf: plump crisp rounded UI & battle HUD!)

Outputs directly into public/art/ui/fonts/ (bundled in WeChat art_ui subpackage = 0 KB Main package cost!)
and writes a quick visual specimen PNG so we verify every key glyph before shipping.
"""
from __future__ import annotations

import re
from pathlib import Path
from fontTools.subset import Subsetter, Options
from fontTools.ttLib import TTFont
from PIL import Image, ImageDraw, ImageFont

ROOT = Path("/Users/huyi/dk_proj/code_5")
OUT_DIR = ROOT / "public" / "art" / "ui" / "fonts"
OUT_DIR.mkdir(parents=True, exist_ok=True)

SRC_DISPLAY = Path("/Users/huyi/dk_proj/xiaochu2/fonts_tmp/qcute/ZCOOLKuaiLe-Regular.ttf")
SRC_ROUND = Path("/Users/huyi/dk_proj/xiaochu2/fonts_tmp/qcute/rhr/ResourceHanRoundedCN-Heavy.ttf")


def collect_project_chars() -> str:
    chars: set[str] = set()
    # Full printable ASCII + common math/UI punctuation + CJK symbols
    for cp in range(0x20, 0x7F):
        chars.add(chr(cp))
    extra = (
        "×÷·—…！？，。：；（）【】「」『』《》〈〉、·•★☆✦♥❤👑🎁🎯💡🔥✓✔✕✖▲▴▼►▶◀←→↑↓＋－"
        "奶油捏捏消甜品屋工坊橱窗冒险福利开始第关章节大王重玩挑战未解锁"
        "设置音乐音效云存档立即同步玩家复制版本体验版开发版诊断信息"
        "欢迎来到泡泡火力离线罐领取双倍看视频免费点击使用已满级升级"
        "洗牌重排彩虹定消增位破冰锤暂存碟集火锁定皇冠独角兽合体腾槽"
        "马卡龙猫星光云朵奶霜兔焦糖布丁小黄鸭极光皇冠独角兽猫"
        "签到每日任务幸运扭蛋明日再来今日可领已领待解锁前往"
        "暂停继续重新返回主城清档确认取消我知道啦点看小妙招"
        "轻重弹匣晶糖冰壳糖霜盲盒双连丝带香芋葡萄猫冰封变色"
        "抵制不良游戏拒绝盗版注意自我保护谨防受骗上当适度益脑沉迷伤身合理安排时间享受健康生活"
        "深圳幸运呱科技有限公司著作权人适龄提示岁以上"
        "零一二三四五六七八九十百千万亿第个只颗发次天分秒时"
    )
    chars.update(extra)

    # Scan every .ts and .json file under src/ and loading-cover.json so ZERO game glyphs are ever missed!
    scan_paths = list((ROOT / "src").rglob("*.ts")) + [ROOT / "loading-cover.json", ROOT / "index.html"]
    for p in scan_paths:
        if not p.exists():
            continue
        txt = p.read_text(encoding="utf-8", errors="ignore")
        # Extract all CJK, fullwidth punctuation, and non-ASCII symbols
        for ch in txt:
            o = ord(ch)
            if 0x20 <= o <= 0x7E or 0x2000 <= o <= 0x27BF or 0x3000 <= o <= 0x303F or 0x4E00 <= o <= 0x9FFF or 0xFF00 <= o <= 0xFFEF:
                chars.add(ch)

    return "".join(sorted(chars))


def subset_font(src: Path, dst: Path, text: str, family_name: str) -> int:
    font = TTFont(str(src))
    opts = Options()
    opts.layout_features = ["*"]
    opts.name_IDs = ["*"]
    opts.notdef_outline = True
    opts.drop_tables += ["DSIG"]
    subsetter = Subsetter(options=opts)
    subsetter.populate(text=text)
    subsetter.subset(font)

    # Stamp clean ASCII family name so both CSS @font-face and WeChat wx.loadFont resolve unambiguously!
    name_tbl = font["name"]
    for rec in name_tbl.names:
        if rec.nameID in (1, 4, 6, 16):
            rec.string = family_name.encode(rec.getEncoding())

    font.save(str(dst))
    font.close()
    return dst.stat().st_size


def main() -> None:
    chars = collect_project_chars()
    print(f"Collected {len(chars)} unique glyphs from codebase + UI buffer.")

    out_disp = OUT_DIR / "NaiyouDisplay.ttf"
    out_round = OUT_DIR / "NaiyouRound.ttf"

    sz_disp = subset_font(SRC_DISPLAY, out_disp, chars, "NaiyouDisplay")
    sz_round = subset_font(SRC_ROUND, out_round, chars, "NaiyouRound")
    print(f"Saved {out_disp.name}: {sz_disp / 1024:.1f} KB")
    print(f"Saved {out_round.name}: {sz_round / 1024:.1f} KB")
    print(f"Total bundled custom rounded fonts (art_ui subpkg): {(sz_disp + sz_round) / 1024:.1f} KB")

    # Render quick specimen PNG to inspect visual warmth & crispness!
    im = Image.new("RGB", (920, 320), (255, 248, 240))
    dr = ImageDraw.Draw(im)
    f_disp = ImageFont.truetype(str(out_disp), 56)
    f_round = ImageFont.truetype(str(out_round), 36)
    dr.text((40, 36), "开始第 1 关 · 奶油捏捏消", font=f_disp, fill=(208, 42, 104))
    dr.text((40, 128), "泡泡工坊  甜品橱窗  冒险地图  福利中心", font=f_disp, fill=(112, 46, 72))
    dr.text((40, 214), "第 5 关 · 草莓甜点大王   ×12   可清 · 8只   看视频免费", font=f_round, fill=(92, 36, 58))
    spec_path = ROOT / "tools" / "_qa_fonts_specimen.png"
    im.save(spec_path)
    print(f"Saved font specimen: {spec_path}")


if __name__ == "__main__":
    main()
