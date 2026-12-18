#!/usr/bin/env python3
"""《三国占城令》(code_5) 专用中文字体子集构建与 cmap 零缺字校验脚本。
用法：uv run --with fonttools python3 tools/build_font.py
"""
from __future__ import annotations
import pathlib
import re
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC = ROOT.parent / "game_assets" / "code_2" / "fonts"
OUT = ROOT / "Assets" / "Resources" / "Fonts"

EXTRA = (
    "，。！？、：；「」『』（）【】《》—…·★☆◆◇▲▼◀▶↑↓←→"
    "×÷＋－±％‰✓!?+-:/%."
    "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"
    "三国占城令青瓷微缩沙盘赤壁双桥虎牢单关官渡三路合营军师急报"
    "抵制不良游戏拒绝盗版游戏注意自我保护谨防受骗上当适度游戏益脑沉迷游戏伤身合理安排时间享受健康生活"
    "著作权人深圳幸运呱科技有限公司软著登记号审批文号出版服务单位适龄提示"
    "讨逆中郎将骠骑大将军九锡汉中王赛季战令赤壁烽火晒战报观礼激活进阶"
)


def collect_chars() -> str:
    chars = set(chr(c) for c in range(0x20, 0x7F))
    chars.update(EXTRA)
    scan_paths = [
        ROOT / "Assets" / "Scripts",
        ROOT / "cloudfunctions" / "sanguozc-api",
        ROOT.parent / "publish_sdk" / "packages" / "sdk-unity" / "Runtime",
    ]
    for base in scan_paths:
        if not base.exists():
            continue
        for pat in ("*.cs", "*.json"):
            for p in base.rglob(pat):
                txt = p.read_text(encoding="utf-8", errors="ignore")
                for ch in re.findall(r"[^\x00-\x7F]", txt):
                    chars.add(ch)
    return "".join(sorted(chars))


def build_subset(src_ttf: pathlib.Path, dst_ttf: pathlib.Path, text: str, weight: int | None = None):
    font = TTFont(str(src_ttf))
    if weight is not None and "fvar" in font:
        font = instancer.instantiateVariableFont(font, {"wght": weight}, inplace=True)
    opt = subset.Options()
    opt.layout_features = ["*"]
    opt.notdef_outline = True
    sub = subset.Subsetter(options=opt)
    sub.populate(text=text)
    sub.subset(font)
    dst_ttf.parent.mkdir(parents=True, exist_ok=True)
    font.save(str(dst_ttf))

    # 二进制 cmap 零缺字校验
    check = TTFont(str(dst_ttf))
    cmap = check.getBestCmap() or {}
    missing = [ch for ch in text if ord(ch) > 127 and ord(ch) not in cmap]
    print(f"[Font] {dst_ttf.name}: {dst_ttf.stat().st_size/1024:.1f} KB | chars={len(text)} | missing={missing[:10]}")
    return missing


def main():
    chars = collect_chars()
    var_sans = next(SRC.glob("SourceHanSans*.ttf"), None) or next(SRC.glob("*Sans*.ttf"))
    build_subset(var_sans, OUT / "Heavy.ttf", chars, weight=700)
    build_subset(var_sans, OUT / "Bold.ttf", chars, weight=500)

    brush = SRC / "MaShanZheng-Regular.ttf"
    if brush.exists():
        build_subset(brush, OUT / "Brush.ttf", chars)

    num = SRC / "LilitaOne-Regular.ttf"
    if num.exists():
        build_subset(num, OUT / "Number.ttf", "".join(chr(c) for c in range(0x20, 0x7F)) + "×")


if __name__ == "__main__":
    main()
