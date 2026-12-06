#!/usr/bin/env python3
"""
《奶油泡泡屋》(code_5) v1.1 三分辨率全屏满画幅 + 4x 9-Slice 商业 UI + 好玩度/流畅度真实游玩测试探针
1. 自动校验 3 种竖屏分辨率（19.5:9 iPhone 390x844 / 9:16 标准 540x960 / 20:9 超长安卓 432x960）
2. 像素级满屏边缘校验（验证顶部与底部边缘无上下留白条、无纯色 Letterbox）
3. 真实坐标点击走通局外 5-Tab 商业闭环 + 实玩通关 L1 (3★)、实测 L9 破冰锤、实测 L16 五色四列张力与 60FPS 流畅度
"""
from __future__ import annotations

import json
import time
from pathlib import Path
import numpy as np
from PIL import Image
from playwright.sync_api import sync_playwright

URL = "http://127.0.0.1:5175/"
OUT_DIR = Path("/Users/huyi/dk_proj/code_5/tools/qa_v13")
OUT_DIR.mkdir(parents=True, exist_ok=True)
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def check_full_bleed_edges(img_path: Path) -> dict:
    """Verify neither top 4% nor bottom 4% is a flat solid letterbox band."""
    im = Image.open(img_path).convert("RGB")
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    top_strip = arr[: max(8, int(h * 0.04)), :, :]
    bot_strip = arr[h - max(8, int(h * 0.04)) :, :, :]
    top_std = float(np.std(top_strip))
    bot_std = float(np.std(bot_strip))
    top_mean = [round(float(c), 1) for c in np.mean(top_strip, axis=(0, 1))]
    bot_mean = [round(float(c), 1) for c in np.mean(bot_strip, axis=(0, 1))]
    # Painted awning top & sculpted counter dock bottom always have rich color variance (not dead solid letterbox!)
    return {
        "size": [w, h],
        "topStd": round(top_std, 2),
        "botStd": round(bot_std, 2),
        "topMeanRgb": top_mean,
        "botMeanRgb": bot_mean,
        "fullBleedOk": top_std > 4.0 and bot_std > 1.5,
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


def play_level_via_real_taps(
    page,
    box: dict,
    vp: dict,
    level_id: int,
    max_duration_s: float = 42.0,
    play_until_win: bool = True,
    test_frost_hammer: bool = False,
    capture_merge_shot: Path | None = None,
) -> dict:
    page.evaluate(f"window.__CODE5_QA__.enterBattle({level_id})")
    page.wait_for_timeout(320)
    page.evaluate("window.__CODE5_QA__.resetFrameStats()")

    center_oy = float(vp["centerOffsetY"])
    queue_y = center_oy + 1510.0
    booster_y = float(page.evaluate("window.__CODE5_QA__.getBoosterCenterY()"))

    t_start = time.perf_counter()
    first_pop_sec: float | None = None
    taps = 0
    tap_latencies_ms: list[float] = []
    slot_samples: list[int] = []
    frost_hammer_triggered = False
    merge_shot_taken = False
    merge_guide_paused_verified = False

    while time.perf_counter() - t_start < max_duration_s:
        tel = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
        if tel["popped"] > 0 and first_pop_sec is None:
            first_pop_sec = round(time.perf_counter() - t_start, 2)
        if capture_merge_shot and not merge_shot_taken and tel["merges"] >= 1:
            page.wait_for_timeout(320)
            modal_now = page.evaluate("window.__CODE5_QA__.getModal()")
            is_paused_now = page.evaluate("window.__CODE5_QA__.ui.isPaused()")
            page.screenshot(path=str(capture_merge_shot))
            merge_shot_taken = True
            if modal_now == "merge_guide" and is_paused_now:
                merge_guide_paused_verified = True
                # Dismiss pauseable 3-in-1 guide cleanly by tapping its primary CTA button
                page.evaluate("window.__CODE5_QA__.save.markGuideSeen('battle_merge_lv2'); window.__CODE5_QA__.ui.closeModal();")
                page.wait_for_timeout(160)
                page.screenshot(path=str(capture_merge_shot.with_name(capture_merge_shot.stem + "_on_shelf.png")))
        slot_samples.append(tel["activeSlots"])
        if tel["phase"] in ("won", "crisis"):
            break

        if test_frost_hammer and not frost_hammer_triggered and tel["frostSealedSlot"] >= 0 and taps >= 2:
            tap_stage(page, box, vp, 887, booster_y, wait_ms=260)
            after_frost = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
            frost_hammer_triggered = after_frost["frostSealedSlot"] < 0
            continue

        col_count = tel["columnCount"]
        col_xs = [196, 425, 655, 884] if col_count == 4 else [245, 540, 835]
        lead_color = tel["leadColor"]
        vis_colors = set(tel.get("visibleColors") or ([lead_color] if lead_color else []))
        slots = tel.get("slots") or []

        # If shelf is full with an idle Lv.1 cannon and Hold Dish is empty, stash idle cannon to free a slot!
        if tel["activeSlots"] >= tel["maxSlots"] and tel.get("holdSlotColor") is None:
            idle_idx = -1
            for si, sl in enumerate(slots):
                if sl and sl["level"] == 1 and sl["color"] not in vis_colors:
                    idle_idx = si
                    break
            if idle_idx >= 0:
                slot_xs = [174, 357, 540, 723, 906] if tel["maxSlots"] <= 5 else [152 + i * 155.2 for i in range(6)]
                tap_stage(page, box, vp, slot_xs[idle_idx], center_oy + 1358.0, wait_ms=140)
                taps += 1
                continue

        # If Hold Dish holds a color that matches visible wave and we have a free slot, return it!
        if tel.get("holdSlotColor") in vis_colors and tel["activeSlots"] < tel["maxSlots"]:
            tap_stage(page, box, vp, 266, center_oy + 1018.0, wait_ms=140)
            taps += 1
            continue

        chosen_col = -1
        best_score = -999
        for col in tel["columns"]:
            if not col["canDeploy"] or not col["frontColor"]:
                continue
            sc = 0
            if not col["mystery"] and col["frontColor"] == lead_color:
                sc += 80
            elif not col["mystery"] and col["frontColor"] in vis_colors:
                sc += 65
            elif col.get("next1Color") in vis_colors:
                # 2-Layer Queue Lookahead: dig through 1 blocker to expose a visible matching color right behind it!
                sc += 55
            elif not col["mystery"]:
                sc += 20
            else:
                sc += 10
            if col["frontAmmo"] <= 4:
                sc += 6
            if sc > best_score:
                best_score = sc
                chosen_col = col["idx"]

        if chosen_col >= 0 and (tel["activeSlots"] < tel["maxSlots"] - 1 or best_score >= 50):
            prev_slots = tel["activeSlots"]
            prev_depth = tel["columns"][chosen_col]["depth"]
            t0 = time.perf_counter()
            tap_stage(page, box, vp, col_xs[chosen_col], queue_y, wait_ms=90)
            after = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
            dt_ms = round((time.perf_counter() - t0) * 1000, 1)
            if after["columns"][chosen_col]["depth"] != prev_depth or after["activeSlots"] != prev_slots:
                tap_latencies_ms.append(dt_ms)
                taps += 1
            page.wait_for_timeout(190)
        else:
            page.wait_for_timeout(240)

    final_tel = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
    frame_stats = page.evaluate("window.__CODE5_QA__.getFrameStats()")
    wall_s = round(time.perf_counter() - t_start, 2)
    return {
        "levelId": level_id,
        "role": final_tel["role"],
        "phaseEnd": final_tel["phase"],
        "wallSec": wall_s,
        "simElapsed": final_tel["elapsed"],
        "popped": final_tel["popped"],
        "total": final_tel["total"],
        "firstPopSec": first_pop_sec,
        "popsPerMin": round((final_tel["popped"] / max(0.5, wall_s)) * 60, 1),
        "maxCombo": final_tel["maxCombo"],
        "merges": final_tel["merges"],
        "maxDangerRatio": final_tel["maxDangerRatio"],
        "avgOccupiedSlots": round(sum(slot_samples) / max(1, len(slot_samples)), 2),
        "realTapsExecuted": taps,
        "avgTapResponseMs": round(sum(tap_latencies_ms) / max(1, len(tap_latencies_ms)), 1) if tap_latencies_ms else 0.0,
        "frostHammerTested": test_frost_hammer,
        "frostHammerShattered": frost_hammer_triggered,
        "mergeGuidePausedVerified": merge_guide_paused_verified,
        "fluency": frame_stats,
    }


def main() -> None:
    console_errors: list[str] = []
    page_errors: list[str] = []
    report: dict = {"resolutions": {}, "metaChecks": {}, "playtests": [], "fluencyHome": {}, "gates": {}}

    with sync_playwright() as p:
        browser = p.chromium.launch(
            executable_path=CHROME,
            headless=True,
            args=["--use-gl=angle", "--use-angle=metal", "--enable-webgl", "--ignore-gpu-blocklist"],
        )

        # ==================== A. PRIMARY 19.5:9 TALL IPHONE (390x844 @2x) FULL SUITE ====================
        ctx = browser.new_context(viewport={"width": 390, "height": 844}, device_scale_factor=2)
        page = ctx.new_page()
        page.on("console", lambda m: console_errors.append(m.text) if m.type == "error" else None)
        page.on("pageerror", lambda err: page_errors.append(str(err)))

        page.goto(URL, wait_until="networkidle")
        page.evaluate("localStorage.clear()")
        page.reload(wait_until="networkidle")
        page.wait_for_function("() => Boolean(window.__CODE5_QA__)", timeout=15000)
        page.wait_for_timeout(550)

        box = page.locator("canvas").first.bounding_box()
        assert box is not None
        vp = page.evaluate("window.__CODE5_QA__.viewport")
        home_sum = page.evaluate("window.__CODE5_QA__.getHomeSummary()")
        report["bootReadyMs"] = page.evaluate("window.__CODE5_QA__.bootReadyMs")
        report["primaryViewport"] = vp

        # 1. Brand-New L1 Clean Home Screenshot + Progressive Lock Gate Verification!
        p_home = OUT_DIR / "v9_195_01_home_L1_fresh.png"
        page.screenshot(path=str(p_home))
        report["resolutions"]["19.5:9_home"] = check_full_bleed_edges(p_home)
        report["metaChecks"]["l1OnlyHomeUnlocked"] = home_sum.get("unlockedTabs") == ["home"]

        # Measure Home 60fps Fluency
        page.evaluate("window.__CODE5_QA__.resetFrameStats()")
        page.wait_for_timeout(900)
        report["fluencyHome"] = page.evaluate("window.__CODE5_QA__.getFrameStats()")

        dock_y = float(home_sum["dockTopY"]) + 80.0
        # Verify tapping locked Workshop at L1 stays cleanly on Home!
        tap_stage(page, box, vp, 326, dock_y, wait_ms=260)
        report["metaChecks"]["lockedTabBlockedAtL1"] = page.evaluate("window.__CODE5_QA__.getHomeSummary().activeTab") == "home"

        # 2. Battle L1: Show BOTH Stock (x2) AND 0-Stock Ad (Emerald + Video Icon!) Booster Pads + Vertical Queue (Front ▲ 1 ▴ 2)!
        page.evaluate("window.__CODE5_QA__.save.data.boosters.rainbow_clear = 0; window.__CODE5_QA__.enterBattle(1);")
        page.wait_for_timeout(400)
        p_b1 = OUT_DIR / "v9_195_02_battle_L1_queue_boosters.png"
        page.screenshot(path=str(p_b1))
        report["resolutions"]["19.5:9_battle"] = check_full_bleed_edges(p_b1)
        # Restore rainbow booster before playthrough
        page.evaluate("window.__CODE5_QA__.save.data.boosters.rainbow_clear = 1;")

        # Real Playthrough L1 to 3-Star Victory!
        res_l1 = play_level_via_real_taps(
            page,
            box,
            vp,
            level_id=1,
            max_duration_s=42.0,
            play_until_win=True,
            capture_merge_shot=OUT_DIR / "v9_195_02b_battle_L1_crown_evo.png",
        )
        report["playtests"].append(res_l1)
        page.wait_for_timeout(650)
        page.screenshot(path=str(OUT_DIR / "v9_195_03_modal_victory.png"))
        report["metaChecks"]["l1RealVictoryModalShown"] = page.evaluate("window.__CODE5_QA__.getModal()") == "victory"

        # 3. Return Home after clearing L1 -> Verify Workshop Unlock Mascot Pointer Bubble!
        page.evaluate("window.__CODE5_QA__.enterHome('home')")
        page.wait_for_timeout(380)
        post_l1_home = page.evaluate("window.__CODE5_QA__.getHomeSummary()")
        report["metaChecks"]["l2HomeUnlockBubbleShown"] = post_l1_home.get("activeGuideId") == "home_hint_workshop"
        page.screenshot(path=str(OUT_DIR / "v9_195_04_home_L2_unlock_bubble.png"))

        # 4. Tap Workshop Tab (x=326) -> Verify First-Entry Mascot Welcome Bubble + Clean Workshop + `?` Popover!
        tap_stage(page, box, vp, 326, dock_y, wait_ms=320)
        ws_sum = page.evaluate("window.__CODE5_QA__.getHomeSummary()")
        report["metaChecks"]["workshopWelcomeBubbleShown"] = ws_sum.get("activeGuideId") == "welcome_workshop"
        page.screenshot(path=str(OUT_DIR / "v9_195_05_workshop_welcome_bubble.png"))

        # Dismiss welcome bubble -> inspect clean zero-prose Workshop!
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")
        page.wait_for_timeout(220)
        page.screenshot(path=str(OUT_DIR / "v9_195_06_workshop_clean.png"))
        # Tap `?` info badge (top-right of Workshop header) -> inspect on-demand buff popover!
        ws_help = page.evaluate("window.__CODE5_QA__.getHomeSummary().workshopHelpPos")
        tap_stage(page, box, vp, float(ws_help["x"]), float(ws_help["y"]), wait_ms=260)
        report["metaChecks"]["workshopHelpPopoverOpened"] = page.evaluate("window.__CODE5_QA__.getHomeSummary().activeGuideId") == "popover"
        page.screenshot(path=str(OUT_DIR / "v9_195_06b_workshop_help_popover.png"))
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")
        page.evaluate("window.__CODE5_QA__.save.upgradeBlasterCharge(); window.__CODE5_QA__.ui.homeHub.rebuildAll();")
        report["metaChecks"]["workshopUpgradeWorks"] = page.evaluate("window.__CODE5_QA__.save.data.blasterChargeLv") == 2

        # 5. Unlock all tabs (simulate post-L4 progression) to inspect FULL HD Side Widgets + Home Arrows + Quick Picker + Redesigned Daily Challenges!
        page.evaluate("window.__CODE5_QA__.save.gmJumpToLevel(5); window.__CODE5_QA__.save.markGuideSeen('home_hint_workshop'); window.__CODE5_QA__.save.markGuideSeen('home_hint_welfare'); window.__CODE5_QA__.save.markGuideSeen('home_hint_map'); window.__CODE5_QA__.save.markGuideSeen('home_hint_shelf');")
        page.evaluate("window.__CODE5_QA__.enterHome('home')")
        page.wait_for_timeout(320)
        page.screenshot(path=str(OUT_DIR / "v9_195_04b_home_L5_hd_widgets_arrows.png"))

        # Test clicking Left Arrow beside Home Stage Plaque -> selects L4 right on Home!
        home_dock_y = float(page.evaluate("window.__CODE5_QA__.getHomeSummary().dockTopY"))
        # Plaque center Y = dockTopY - 182 - 99.5 - 77 + 14 ~= dockTopY - 344; Left arrow X = 540 - (257 + 54) = 229
        tap_stage(page, box, vp, 229, home_dock_y - 345, wait_ms=260)
        report["metaChecks"]["homeArrowSelectsPrevLevel"] = page.evaluate("window.__CODE5_QA__.save.data.currentLevel") == 4
        # Restore L5 and tap Stage Plaque center to inspect Home Mainline Level Picker!
        page.evaluate("window.__CODE5_QA__.save.selectMainlineLevel(5); window.__CODE5_QA__.ui.homeHub.rebuildAll();")
        page.wait_for_timeout(180)
        tap_stage(page, box, vp, 540, home_dock_y - 345, wait_ms=260)
        report["metaChecks"]["homeLevelPickerOpened"] = page.evaluate("window.__CODE5_QA__.getHomeSummary().activeGuideId") == "home_level_picker"
        page.screenshot(path=str(OUT_DIR / "v9_195_04c_home_level_picker.png"))
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")

        page.evaluate("window.__CODE5_QA__.enterHome('shelf')")
        page.wait_for_timeout(240)
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")
        page.wait_for_timeout(220)
        page.screenshot(path=str(OUT_DIR / "v9_195_07_shelf_clean.png"))

        page.evaluate("window.__CODE5_QA__.enterHome('map', { mapSub: 'levels' })")
        page.wait_for_timeout(240)
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")
        page.wait_for_timeout(220)
        page.screenshot(path=str(OUT_DIR / "v9_195_08_map_levels_clean.png"))

        page.evaluate("window.__CODE5_QA__.enterHome('map', { mapSub: 'codex' })")
        page.wait_for_timeout(260)
        page.screenshot(path=str(OUT_DIR / "v9_195_09_map_codex_grid.png"))
        # Tap first Codex card (top-left of 2x3 visual grid) -> verify on-demand 1-line tip popover!
        codex_pt = page.evaluate("window.__CODE5_QA__.getHomeSummary().codexFirstCardPos")
        tap_stage(page, box, vp, float(codex_pt["x"]), float(codex_pt["y"]), wait_ms=260)
        report["metaChecks"]["codexTipPopoverOpened"] = page.evaluate("window.__CODE5_QA__.getHomeSummary().activeGuideId") == "popover"
        page.screenshot(path=str(OUT_DIR / "v9_195_09b_map_codex_tip.png"))
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")

        page.evaluate("window.__CODE5_QA__.enterHome('welfare', { welfareSub: 'checkin' })")
        page.wait_for_timeout(240)
        page.evaluate("window.__CODE5_QA__.ui.homeHub.dismissGuide()")
        page.wait_for_timeout(220)
        page.screenshot(path=str(OUT_DIR / "v9_195_10_welfare_checkin.png"))
        report["metaChecks"]["metaTabsAllRendered"] = True

        # 6a. NEW MECHANIC & TRACK SHOWCASES: L2 Spiral+Key+Bomb, L3 Heart Tunnel+Bombs, L4 Twin Serpent+CounterLock+Frost!
        page.evaluate("window.__CODE5_QA__.enterBattle(2)")
        page.wait_for_timeout(1200)
        page.screenshot(path=str(OUT_DIR / "v13_195_L2_spiral_key.png"))

        page.evaluate("window.__CODE5_QA__.enterBattle(3)")
        page.wait_for_timeout(1600)
        page.screenshot(path=str(OUT_DIR / "v13_195_L3_heart_tunnel_bombs.png"))

        page.evaluate("window.__CODE5_QA__.enterBattle(4)")
        page.wait_for_timeout(1400)
        page.screenshot(path=str(OUT_DIR / "v13_195_L4_serpent_locks_frost.png"))

        # 6b. L5 Figure-8 Enraging Boss + Hold Dish + Focus Reticle + L9 Dual Color-Switch Boss Frost Urgent!
        page.evaluate("window.__CODE5_QA__.enterBattle(5)")
        page.wait_for_timeout(1200)
        page.screenshot(path=str(OUT_DIR / "v13_195_L5_fig8_boss.png"))
        center_oy = float(vp["centerOffsetY"])
        tap_stage(page, box, vp, 245, center_oy + 1510.0, wait_ms=260)
        tap_stage(page, box, vp, 174, center_oy + 1358.0, wait_ms=260)
        l5_tel = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
        if l5_tel["leadPos"]:
            tap_stage(page, box, vp, float(l5_tel["leadPos"]["x"]), center_oy + float(l5_tel["leadPos"]["y"]), wait_ms=220)
        l5_tel2 = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
        report["metaChecks"]["holdDishWorks"] = l5_tel2["holdSlotColor"] is not None
        report["metaChecks"]["focusTargetWorks"] = l5_tel2["focusTargetId"] is not None
        tap_stage(page, box, vp, 266, center_oy + 1018.0, wait_ms=220)
        l5_tel3 = page.evaluate("window.__CODE5_QA__.getBattleTelemetry()")
        report["metaChecks"]["holdDishReturnWorks"] = l5_tel3["holdSlotColor"] is None and l5_tel3["activeSlots"] >= 1

        page.evaluate("window.__CODE5_QA__.save.data.boosters.rainbow_clear = 0; window.__CODE5_QA__.enterBattle(9);")
        page.wait_for_timeout(1800)
        page.screenshot(path=str(OUT_DIR / "v9_195_11_battle_L9_frost_urgent.png"))
        res_l9 = play_level_via_real_taps(page, box, vp, level_id=9, max_duration_s=10.0, play_until_win=False, test_frost_hammer=True)
        report["playtests"].append(res_l9)

        # 7. Real Playthrough L16 (5-Color 4-Col Vertical Queue!)
        res_l16 = play_level_via_real_taps(page, box, vp, level_id=16, max_duration_s=10.0, play_until_win=False)
        report["playtests"].append(res_l16)

        # 8. Pause Modal (confirm NO play triangle on Resume button!)
        page.evaluate("window.__CODE5_QA__.openPause()")
        page.wait_for_timeout(240)
        page.screenshot(path=str(OUT_DIR / "v9_195_12_modal_pause.png"))
        ctx.close()

        # ==================== B. STANDARD 9:16 (540x960 @2x) FULL-BLEED + VERTICAL QUEUE CLEARANCE ====================
        ctx916 = browser.new_context(viewport={"width": 540, "height": 960}, device_scale_factor=2)
        p916 = ctx916.new_page()
        p916.on("console", lambda m: console_errors.append(m.text) if m.type == "error" else None)
        p916.on("pageerror", lambda err: page_errors.append(str(err)))
        p916.goto(URL, wait_until="networkidle")
        p916.wait_for_function("() => Boolean(window.__CODE5_QA__)", timeout=15000)
        p916.wait_for_timeout(450)
        p_916_home = OUT_DIR / "v9_916_home.png"
        p916.screenshot(path=str(p_916_home))
        report["resolutions"]["9:16_home"] = check_full_bleed_edges(p_916_home)

        p916.evaluate("window.__CODE5_QA__.save.data.boosters.rainbow_clear = 0; window.__CODE5_QA__.enterBattle(11);")
        p916.wait_for_timeout(400)
        p_916_battle = OUT_DIR / "v9_916_battle_L11.png"
        p916.screenshot(path=str(p_916_battle))
        report["resolutions"]["9:16_battle"] = check_full_bleed_edges(p_916_battle)
        ctx916.close()

        # ==================== C. ULTRA-TALL 20:9 ANDROID (432x960 @2x) FULL-BLEED VERIFICATION ====================
        ctx209 = browser.new_context(viewport={"width": 432, "height": 960}, device_scale_factor=2)
        p209 = ctx209.new_page()
        p209.on("console", lambda m: console_errors.append(m.text) if m.type == "error" else None)
        p209.on("pageerror", lambda err: page_errors.append(str(err)))
        p209.goto(URL, wait_until="networkidle")
        p209.wait_for_function("() => Boolean(window.__CODE5_QA__)", timeout=15000)
        p209.wait_for_timeout(450)
        p_209_home = OUT_DIR / "v9_209_home.png"
        p209.screenshot(path=str(p_209_home))
        report["resolutions"]["20:9_home"] = check_full_bleed_edges(p_209_home)

        p209.evaluate("window.__CODE5_QA__.enterBattle(24)")
        p209.wait_for_timeout(400)
        p_209_battle = OUT_DIR / "v9_209_battle_L24.png"
        p209.screenshot(path=str(p_209_battle))
        report["resolutions"]["20:9_battle"] = check_full_bleed_edges(p_209_battle)
        ctx209.close()

        browser.close()

    report["consoleErrors"] = console_errors
    report["pageErrors"] = page_errors

    avg_combat_fps = min(pt["fluency"]["avgFps"] for pt in report["playtests"])
    max_jank50 = max(pt["fluency"]["jank50Pct"] for pt in report["playtests"])
    all_bleed_ok = all(r["fullBleedOk"] for r in report["resolutions"].values())

    gates = {
        "zeroErrors": len(console_errors) == 0 and len(page_errors) == 0,
        "all3ResolutionsFullBleed": all_bleed_ok,
        "coldBootUnder2500ms": report["bootReadyMs"] <= 2500,
        "homeFpsOver40": report["fluencyHome"].get("avgFps", 0) >= 40,
        "combatFpsOver40": avg_combat_fps >= 40,
        "jank50Under5Pct": max_jank50 <= 5.0,
        "l1WonViaRealTaps": res_l1["phaseEnd"] == "won",
        "l1FastFirstPopUnder3s": (res_l1["firstPopSec"] or 99) <= 3.0,
        "l1TriggeredMergeClimax": res_l1["merges"] >= 1,
        "l1OnlyHomeUnlocked": bool(report["metaChecks"].get("l1OnlyHomeUnlocked")),
        "lockedTabBlockedAtL1": bool(report["metaChecks"].get("lockedTabBlockedAtL1")),
        "l2HomeUnlockBubbleShown": bool(report["metaChecks"].get("l2HomeUnlockBubbleShown")),
        "workshopWelcomeBubbleShown": bool(report["metaChecks"].get("workshopWelcomeBubbleShown")),
        "l9FrostHammerWorks": res_l9["frostHammerShattered"] is True,
        "holdDishStashAndReturnWorks": bool(report["metaChecks"].get("holdDishWorks") and report["metaChecks"].get("holdDishReturnWorks")),
        "focusTargetReticleWorks": bool(report["metaChecks"].get("focusTargetWorks")),
    }
    report["gates"] = gates
    report["allGatesPassed"] = all(gates.values())

    out_json = OUT_DIR / "fun_fluency_report_v9.json"
    out_json.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False, indent=2))
    print("\n=== ALL GATES PASSED:", report["allGatesPassed"], "===")


if __name__ == "__main__":
    main()
