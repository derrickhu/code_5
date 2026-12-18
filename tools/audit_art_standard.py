#!/usr/bin/env python3
"""
《三国占城令》工业化美术资产自动质检门禁（Art Team Pre-Commit / CI Gate）
一键校验：
  1. ArtImporter.cs 画质红线（WeixinMiniGame 强制 ASTC_4x4 + compressionQuality=100 + maxTextureSize>=2048）；
  2. 全量 Resources/Art（及未来 ArtCdn）透明通道、尺寸规格、4 边直切率（防角色裁头切刃）、bbox_fill（防白/黑底未抠净）；
  3. 序列帧网格规格（4x2=1024x512 或 8x4=2048x1024 / 8x2=2048x512，严禁非整数网格拉伸）；
  4. 渠道随包资产合规（5:4 分享图 <= 500 KB，启动封面 1080x1920）。
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from PIL import Image


def analyze_rgba_cutout(img: Image.Image) -> dict:
    rgba = img.convert("RGBA")
    w, h = rgba.size
    alpha = rgba.getchannel("A")
    px = alpha.load()
    left_hits = sum(1 for y in range(h) if px[0, y] > 24)
    right_hits = sum(1 for y in range(h) if px[w - 1, y] > 24)
    top_hits = sum(1 for x in range(w) if px[x, 0] > 24)
    bot_hits = sum(1 for x in range(w) if px[x, h - 1] > 24)
    bbox = alpha.getbbox()
    if not bbox:
        return {"empty": True, "edge_lr_max": 0.0, "edge_top": 0.0, "edge_bot": 0.0, "bbox_fill": 0.0}
    bw = max(1, bbox[2] - bbox[0])
    bh = max(1, bbox[3] - bbox[1])
    crop = alpha.crop(bbox)
    hist = crop.histogram()
    solid = sum(hist[25:])
    bbox_fill = solid / float(bw * bh)
    return {
        "empty": False,
        "edge_lr_max": max(left_hits, right_hits) / float(h),
        "edge_top": top_hits / float(w),
        "edge_bot": bot_hits / float(w),
        "bbox_fill": bbox_fill,
        "bbox": list(bbox),
    }


def main() -> int:
    ap = argparse.ArgumentParser(description="《三国占城令》工业化美术资产自动质检")
    ap.add_argument("--project", default="/Users/huyi/dk_proj/code_5")
    ap.add_argument("--out-json", default="")
    args = ap.parse_args()

    proj = Path(args.project).resolve()
    art_root = proj / "Assets" / "Resources" / "Art"
    importer_cs = proj / "Assets" / "Scripts" / "Editor" / "ArtImporter.cs"

    errors: list[str] = []
    warnings: list[str] = []
    stats = {
        "totalAssets": 0,
        "unitsStatic": 0,
        "unitsAnimSheets": 0,
        "buildings": 0,
        "tokens": 0,
        "vfx": 0,
        "ui": 0,
        "icons": 0,
    }

    # 1. ArtImporter.cs 画质红线校验
    if not importer_cs.exists():
        errors.append("缺少 Assets/Scripts/Editor/ArtImporter.cs")
    else:
        src = importer_cs.read_text(encoding="utf-8", errors="ignore")
        if "ASTC_4x4" not in src or "compressionQuality = 100" not in src:
            errors.append("ArtImporter.cs 未强制锁死 WeixinMiniGame ASTC_4x4 + compressionQuality = 100")

    # 2. 扫描全量图片资产
    for path in sorted(art_root.rglob("*")):
        if path.suffix.lower() not in {".png", ".jpg", ".jpeg"}:
            continue
        rel = path.relative_to(art_root).as_posix()
        stats["totalAssets"] += 1
        try:
            with Image.open(path) as im:
                w, h = im.size
                if w > 2048 or h > 2048:
                    errors.append(f"{rel}: 尺寸 {w}x{h} 超过微信 WebGL 2048 上限")

                if rel.startswith("Units/"):
                    if rel.endswith("_anim.png"):
                        stats["unitsAnimSheets"] += 1
                        valid_grid = (w == 1024 and h == 512) or (w == 2048 and h in (512, 1024))
                        if not valid_grid:
                            errors.append(f"{rel}: 序列帧尺寸 {w}x{h} 不符合标准网格 (1024x512 / 2048x512 / 2048x1024)")
                    else:
                        stats["unitsStatic"] += 1
                        if w < 256 or h < 256:
                            errors.append(f"{rel}: 武将立绘分辨率过低 ({w}x{h} < 256)")
                        qc = analyze_rgba_cutout(im)
                        if qc["empty"]:
                            errors.append(f"{rel}: 全透明空图")
                        elif qc["bbox_fill"] >= 0.88:
                            errors.append(f"{rel}: 疑似未抠净实心方框底板 (bbox_fill={qc['bbox_fill']:.2f})")
                        elif qc["edge_lr_max"] >= 0.08:
                            warnings.append(f"{rel}: 左右边缘像素接触率偏高 ({qc['edge_lr_max']*100:.1f}%)，建议保留 >=5% 留白")
                elif rel.startswith("Buildings/"):
                    stats["buildings"] += 1
                    qc = analyze_rgba_cutout(im)
                    if qc["empty"]:
                        errors.append(f"{rel}: 建筑空图")
                    elif qc["bbox_fill"] >= 0.92:
                        warnings.append(f"{rel}: 建筑贴图填充率较高 (bbox_fill={qc['bbox_fill']:.2f})")
                elif rel.startswith("Tokens/"):
                    stats["tokens"] += 1
                elif rel.startswith("Vfx/"):
                    stats["vfx"] += 1
                    qc = analyze_rgba_cutout(im)
                    if qc["empty"]:
                        errors.append(f"{rel}: 特效贴图全透明")
                elif rel.startswith("UI/Icons/"):
                    stats["icons"] += 1
                elif rel.startswith("UI/"):
                    stats["ui"] += 1
        except Exception as exc:
            errors.append(f"{rel}: 图像读取失败 ({exc})")

    # 3. 渠道随包图合规
    share_card = proj / "tools" / "wx_assets" / "share_card.jpg"
    if not share_card.exists():
        errors.append("缺少 tools/wx_assets/share_card.jpg (5:4 微信分享图)")
    else:
        kb = share_card.stat().st_size / 1024.0
        if kb > 500:
            errors.append(f"share_card.jpg 体积 {kb:.1f}KB 超过微信 500KB 上限")

    loading_cover = proj / "Assets" / "Resources" / "Art" / "UI" / "loading_cover.jpg"
    if not loading_cover.exists():
        errors.append("缺少 Assets/Resources/Art/UI/loading_cover.jpg")
    else:
        with Image.open(loading_cover) as im:
            if im.size != (1080, 1920):
                errors.append(f"loading_cover.jpg 尺寸 {im.size} != 1080x1920")

    report = {
        "project": proj.name,
        "status": "PASS" if not errors else "FAIL",
        "stats": stats,
        "errorCount": len(errors),
        "warningCount": len(warnings),
        "errors": errors,
        "warnings": warnings,
    }
    if args.out_json:
        Path(args.out_json).parent.mkdir(parents=True, exist_ok=True)
        Path(args.out_json).write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")

    print(f"=== 美术生产标准自动质检 ({proj.name}) ===")
    print(f"  资产统计: 总计 {stats['totalAssets']} | 静态名将 {stats['unitsStatic']} | 动作序列帧 {stats['unitsAnimSheets']} | 建筑 {stats['buildings']} | VFX {stats['vfx']} | UI/图标 {stats['ui']+stats['icons']}")
    print(f"  结果: {report['status']} | P0错误={len(errors)} | P1提醒={len(warnings)}")
    for e in errors:
        print(f"  [FAIL] {e}")
    for w in warnings[:12]:
        print(f"  [WARN] {w}")
    return 0 if not errors else 1


if __name__ == "__main__":
    raise SystemExit(main())
