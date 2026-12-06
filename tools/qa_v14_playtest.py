#!/usr/bin/env python3
"""
《奶油捏捏消》(code_5) v2.0.0 顶级 2D 箭向疏通棋盘 × 5大主题 × 零文字UI × 3分辨率 实机 Playwright 验收脚本
"""
from __future__ import annotations

import json
import time
from pathlib import Path
import numpy as np
from PIL import Image
from playwright.sync_api import sync_playwright

URL = "http://127.0.0.1:5175/"
OUT_DIR = Path("/Users/huyi/dk_proj/code_5/tools/qa_v14")
OUT_DIR.mkdir(parents=True, exist_ok=True)
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def check_full_bleed_edges(img_path: Path) -> dict:
    im = Image.open(img_path).convert("RGB")
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    top_strip = arr[: max(8, int(h * 0.04)), :, :]
    bot_strip = arr[h - max(8, int(h * 0.04)) :, :, :]
    top_std = float(np.std(top_strip))
    bot_std = float(np.std(bot_strip))
    return {
        "size": [w, h],
        "topStd": round(top_std, 2),
        "botStd": round(bot_std, 2),
        "fullBleedOk": top_std > 2.5 and bot_std > 1.2,
    }


def stage_to_css(canvas_box: dict, vp: dict, sx: float, sy: float) -> tuple[float, float]:
    cx = canvas_box["x"] + (sx / float(vp["logicW"])) * canvas_box["width"]
    cy = canvas_box["y"] + (sy / float(vp["logicH"])) * canvas_box["height"]
    return cx, cy


def tap_stage(page, box: dict, vp: dict, sx: float, sy: float, wait_ms: int = 240) -> None:
    cx, cy = stage_to_css(box, vp, sx, sy)
    page.mouse.move(cx, cy)
    page.mouse.down()
    page.wait_for_timeout(45)
    page.mouse.up()
    if wait_ms > 0:
        page.wait_for_timeout(wait_ms)


def play_l1_via_real_grid_taps(page, box: dict, vp: dict) -> dict:
    page.evaluate("window.__CODE5_QA__.enterBattle(1)")
    page.wait_for_timeout(450)
    page.screenshot(path=str(OUT_DIR / "02_L1_start_finger_195x9.png"))
    page.evaluate("window.__CODE5_QA__.resetFrameStats()")

    center_oy = float(vp["centerOffsetY"])
    t_start = time.perf_counter()
    taps = 0
    merge_captured = False

    while time.perf_counter() - t_start < 55.0:
        tel = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
        if tel["phase"] in ("won", "crisis"):
            break

        # Dismiss 3-in-1 merge tutorial modal cleanly if shown on first ever merge
        modal = page.evaluate("window.__CODE5_QA__.getModal()")
        if modal == "merge_guide":
            page.evaluate("window.__CODE5_QA__.save.markGuideSeen('battle_merge_lv2'); window.__CODE5_QA__.ui.closeModal();")
            page.wait_for_timeout(200)
            if not merge_captured:
                page.screenshot(path=str(OUT_DIR / "03_L1_3in1_crown_active.png"))
                merge_captured = True
            continue

        if not merge_captured and tel["merges"] >= 1:
            page.wait_for_timeout(320)
            page.screenshot(path=str(OUT_DIR / "03_L1_3in1_crown_active.png"))
            merge_captured = True

        grid = page.evaluate("window.__CODE5_QA__.getGridSummary()")
        ready = [c for c in grid["cannons"] if c["canDeploy"]]
        if not ready:
            page.wait_for_timeout(200)
            continue

        lead_color = tel["leadColor"]
        vis_colors = set(tel.get("visibleColors") or ([lead_color] if lead_color else []))
        slots = tel.get("slots") or []
        lv1_counts: dict[str, int] = {}
        for s in slots:
            if s and s["level"] == 1:
                lv1_counts[s["color"]] = lv1_counts.get(s["color"], 0) + 1

        # Pick highest priority unblocked grid cannon (Row 0 Pink 3-in-1 first on L1!)
        best = None
        best_sc = -999
        for c in ready:
            sc = 0
            if lv1_counts.get(c["color"], 0) >= 2:
                sc += 300
            if c["color"] == lead_color:
                sc += 120
            elif c["color"] in vis_colors:
                sc += 70
            if c["row"] == 0 and c["color"] == "pink":
                sc += 90
            if sc > best_sc:
                best_sc = sc
                best = c

        if best and (tel["activeSlots"] < tel["maxSlots"] or lv1_counts.get(best["color"], 0) >= 2):
            tap_stage(page, box, vp, float(best["x"]), center_oy + float(best["y"]), wait_ms=260)
            taps += 1
        else:
            page.wait_for_timeout(220)

    page.wait_for_timeout(650)
    page.screenshot(path=str(OUT_DIR / "04_L1_victory_win.png"))
    final_tel = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
    fps = page.evaluate("window.__CODE5_QA__.getFrameStats()")
    return {
        "phase": final_tel["phase"],
        "taps": taps,
        "merges": final_tel["merges"],
        "elapsedSimSec": final_tel["elapsed"],
        "wallSec": round(time.perf_counter() - t_start, 2),
        "popped": final_tel["popped"],
        "total": final_tel["total"],
        "fps": fps,
    }


def main() -> None:
    report: dict = {"errors": [], "shots": {}}
    with sync_playwright() as p:
        browser = p.chromium.launch(
            executable_path=CHROME,
            headless=True,
            args=["--use-gl=angle", "--use-angle=metal", "--enable-webgl", "--ignore-gpu-blocklist"],
        )

        # ===== 1. Primary 19.5:9 iPhone 15 Viewport (390x844 @2x) =====
        ctx = browser.new_context(viewport={"width": 390, "height": 844}, device_scale_factor=2)
        page = ctx.new_page()
        page.on("pageerror", lambda err: report["errors"].append(f"pageerror: {err}"))
        page.on("console", lambda msg: report["errors"].append(f"console.error: {msg.text}") if msg.type == "error" else None)

        page.goto(URL, wait_until="networkidle")
        page.wait_for_function("() => Boolean(window.__CODE5_QA__ && window.__CODE5_QA__.getScene() === 'home')", timeout=15000)
        page.wait_for_timeout(600)

        vp = page.evaluate("window.__CODE5_QA__.viewport")
        box = page.locator("canvas").first.bounding_box()
        assert box is not None

        shot_home = OUT_DIR / "01_home_195x9.png"
        page.screenshot(path=str(shot_home))
        report["shots"]["home_195x9"] = check_full_bleed_edges(shot_home)

        # Play L1 to victory via REAL 2D Grid Taps!
        report["l1Playtest"] = play_l1_via_real_grid_taps(page, box, vp)

        # Inspect L3 One-Time Spotlight Onboarding (2-Cell Heavy Cannon!) + Clean L3 Board
        page.evaluate("window.__CODE5_QA__.enterBattle(3)")
        page.wait_for_timeout(650)
        l3_spot = page.evaluate("window.__CODE5_QA__.isSpotlightVisible()")
        report["l3SpotlightTriggered"] = l3_spot
        page.screenshot(path=str(OUT_DIR / "05_L3_spotlight_heavy2cell.png"))
        # Tap to dismiss one-time spotlight cleanly!
        tap_stage(page, box, vp, 540, 500, wait_ms=300)
        report["l3SpotlightDismissed"] = not page.evaluate("window.__CODE5_QA__.isSpotlightVisible()")
        page.screenshot(path=str(OUT_DIR / "06_L3_heavy2cell_clean.png"))

        # Verify L3 spotlight NEVER nags again on re-entry!
        page.evaluate("window.__CODE5_QA__.enterBattle(3)")
        page.wait_for_timeout(500)
        report["l3SpotlightNoNagOnReentry"] = not page.evaluate("window.__CODE5_QA__.isSpotlightVisible()")

        # Capture showcase stages for EVERY signature mechanic & ALL 5 Scenic Themes!
        # Pre-mark remaining spotlights right after checking L5 so screenshots are crisp & unobstructed
        showcases = [
            (5, "07_L5_mystery_boss_strawberry.png", True),
            (7, "08_L7_icecount_sakura_theme.png", False),
            (9, "09_L9_energylinks_dualboss.png", False),
            (11, "10_L11_garage_seasalt_beach.png", False),
            (13, "11_L13_key_padlock_chains.png", False),
            (16, "12_L16_snow_pudding_7x6.png", False),
            (21, "13_L21_aurora_starlight_7x7.png", False),
        ]
        # Unlock all boosters & levels in QA session so we visually verify unlocked L4/L7/L10 boosters too!
        page.evaluate("window.__CODE5_QA__.save.gmUnlockAllLevels()")
        for lv, fname, dismiss_spot in showcases:
            if not dismiss_spot:
                page.evaluate("""
                    for (const k of ['guide_grid_heavy','guide_grid_mystery','guide_grid_ice','guide_grid_link','guide_grid_garage','guide_grid_padlock']) {
                        window.__CODE5_QA__.save.markGuideSeen(k);
                    }
                """)
            page.evaluate(f"window.__CODE5_QA__.enterBattle({lv})")
            page.wait_for_timeout(650)
            if dismiss_spot and page.evaluate("window.__CODE5_QA__.isSpotlightVisible()"):
                page.evaluate("window.__CODE5_QA__.dismissSpotlight()")
                page.wait_for_timeout(200)
            # Test VIP Airlift visual glow on L5 briefly? No, keep L5 pure & clean; check grid telemetry!
            shot_path = OUT_DIR / fname
            page.screenshot(path=str(shot_path))
            grid_sum = page.evaluate("window.__CODE5_QA__.getGridSummary()")
            tel = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
            report["shots"][fname] = {
                "themeId": tel["themeId"],
                "rows": grid_sum["rows"],
                "cols": grid_sum["cols"],
                "cannons": len(grid_sum["cannons"]),
                "garages": len(grid_sum["garages"]),
                "fullBleed": check_full_bleed_edges(shot_path)["fullBleedOk"],
            }

        ctx.close()

        # ===== 2. 9:16 Standard Portrait (540x960 @2x) =====
        ctx9 = browser.new_context(viewport={"width": 540, "height": 960}, device_scale_factor=2)
        p9 = ctx9.new_page()
        p9.goto(URL, wait_until="networkidle")
        p9.wait_for_function("() => Boolean(window.__CODE5_QA__ && window.__CODE5_QA__.getScene() === 'home')", timeout=15000)
        p9.evaluate("window.__CODE5_QA__.enterBattle(1)")
        p9.wait_for_timeout(550)
        s9 = OUT_DIR / "14_L1_battle_9x16.png"
        p9.screenshot(path=str(s9))
        report["shots"]["L1_9x16"] = check_full_bleed_edges(s9)
        ctx9.close()

        # ===== 3. 20:9 Tall Android (432x960 @2x) =====
        ctx20 = browser.new_context(viewport={"width": 432, "height": 960}, device_scale_factor=2)
        p20 = ctx20.new_page()
        p20.goto(URL, wait_until="networkidle")
        p20.wait_for_function("() => Boolean(window.__CODE5_QA__ && window.__CODE5_QA__.getScene() === 'home')", timeout=15000)
        p20.evaluate("""
            for (const k of ['guide_grid_heavy','guide_grid_mystery','guide_grid_ice','guide_grid_link','guide_grid_garage','guide_grid_padlock']) {
                window.__CODE5_QA__.save.markGuideSeen(k);
            }
            window.__CODE5_QA__.save.gmUnlockAllLevels();
            window.__CODE5_QA__.enterBattle(9);
        """)
        p20.wait_for_timeout(550)
        s20 = OUT_DIR / "15_L9_battle_20x9.png"
        p20.screenshot(path=str(s20))
        report["shots"]["L9_20x9"] = check_full_bleed_edges(s20)
        ctx20.close()

        browser.close()

    (OUT_DIR / "report.json").write_text(json.dumps(report, indent=2, ensure_ascii=False))
    print(json.dumps(report, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
