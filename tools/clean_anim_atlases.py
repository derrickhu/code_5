#!/usr/bin/env python3
"""Post-cleanup for 4x2 (1024x512) unit animation atlases:
Removes tiny disconnected neighbor-bleed fragments touching the outer left/right/top/bottom
cell edge (e.g. a neighbor cell's spear tip crossing the 2x2 split seam), while preserving
all intentional projectiles (archer arrows/bolts) that are detached from the cell boundary.
Also rebuilds the 64-frame dual-backdrop QA contact sheet.
"""
from __future__ import annotations
import collections
import pathlib
from PIL import Image, ImageDraw

ROOT = pathlib.Path("/Users/huyi/dk_proj/code_5")
UNITS_DIR = ROOT / "Assets" / "Resources" / "Art" / "Units"
QA_OUT = pathlib.Path("/tmp/zcds_anims/qa_all_64frames.jpg")

UNIT_NAMES = [
    "unit_shu_spear",
    "unit_shu_archer",
    "unit_shu_guanyu",
    "unit_shu_zhaoyun",
    "unit_wei_soldier",
    "unit_wei_archer",
    "unit_wei_cavalry",
    "unit_wei_boss",
]


def clean_cell_edge_bleed(cell: Image.Image) -> tuple[Image.Image, int]:
    w, h = cell.size
    px = cell.load()
    visited = [[False] * w for _ in range(h)]
    removed_px = 0
    comps = []

    for y in range(h):
        for x in range(w):
            if visited[y][x] or px[x, y][3] <= 12:
                continue
            q = collections.deque([(x, y)])
            visited[y][x] = True
            pts = []
            touches_edge = False
            while q:
                cx, cy = q.popleft()
                pts.append((cx, cy))
                if cx <= 3 or cx >= w - 4 or cy <= 3 or cy >= h - 4:
                    touches_edge = True
                for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
                    if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx] and px[nx, ny][3] > 12:
                        visited[ny][nx] = True
                        q.append((nx, ny))
            comps.append((pts, touches_edge))

    if not comps:
        return cell, 0

    main_size = max(len(c[0]) for c in comps)
    for pts, touches_edge in comps:
        # Only strip small fragments (< 4% of main character) that touch the outer cell border
        # (stray neighbor bleed from 2x2 splitting) OR tiny stray dust (< 25 px).
        if (touches_edge and len(pts) < main_size * 0.04) or len(pts) < 25:
            for cx, cy in pts:
                px[cx, cy] = (0, 0, 0, 0)
            removed_px += len(pts)
    return cell, removed_px


def main():
    qa_rows = []
    total_removed = 0
    for name in UNIT_NAMES:
        p = UNITS_DIR / f"{name}_anim.png"
        im = Image.open(p).convert("RGBA")
        out = Image.new("RGBA", (1024, 512), (0, 0, 0, 0))
        frames = []
        unit_rm = 0
        for row in range(2):
            for col in range(4):
                cell = im.crop((col * 256, row * 256, (col + 1) * 256, (row + 1) * 256))
                cleaned, rm = clean_cell_edge_bleed(cell)
                unit_rm += rm
                out.paste(cleaned, (col * 256, row * 256))
                frames.append(cleaned)
        if unit_rm > 0:
            out.save(p, optimize=True)
        total_removed += unit_rm
        print(f"  [clean] {p.name}: removed {unit_rm} stray edge-bleed px")
        qa_rows.append((name, frames))

    cell_s = 144
    W = 180 + cell_s * 8
    H = 56 + cell_s * len(qa_rows)
    qa = Image.new("RGB", (W, H), (24, 38, 36))
    draw = ImageDraw.Draw(qa)
    draw.text((16, 16), "Style A 64-Frame Unit Animation QA (Col 0-3: Walk | Col 4-7: Attack)", fill=(246, 208, 96))
    for r, (name, frames) in enumerate(qa_rows):
        y = 56 + r * cell_s
        draw.text((12, y + 58), name.replace("unit_", ""), fill=(235, 240, 232))
        for c, f in enumerate(frames):
            x = 180 + c * cell_s
            bg = (40, 58, 54) if c < 4 else (58, 38, 36)
            if (r + c) % 2 == 1:
                bg = (118, 152, 138) if c < 4 else (142, 92, 78)
            draw.rectangle([x, y, x + cell_s - 2, y + cell_s - 2], fill=bg)
            sm = f.resize((cell_s - 4, cell_s - 4), Image.Resampling.LANCZOS)
            qa.paste(sm, (x + 2, y + 2), sm)
            fy = y + int(cell_s * 240 / 256)
            draw.line([x + 4, fy, x + cell_s - 6, fy], fill=(255, 220, 90), width=1)
    QA_OUT.parent.mkdir(parents=True, exist_ok=True)
    qa.save(QA_OUT, quality=92)
    print(f"[DONE] total removed={total_removed}px, QA -> {QA_OUT}")


if __name__ == "__main__":
    main()
