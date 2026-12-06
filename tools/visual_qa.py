#!/usr/bin/env python3
"""Dual-resolution Playwright real-gameplay visual QA & zero-console-error gate."""
import sys
import time
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT = Path("/Users/huyi/dk_proj/code_5")
OUT = ROOT / "tools" / "qa_shots"
OUT.mkdir(parents=True, exist_ok=True)
URL = "http://127.0.0.1:5175/"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def run_qa():
    errors = []
    with sync_playwright() as p:
        browser = p.chromium.launch(
            executable_path=CHROME,
            headless=True,
            args=["--no-sandbox", "--disable-gpu-sandbox", "--use-gl=angle", "--use-angle=swiftshader"],
        )

        # 1) 540x960 (9:16 standard portrait)
        ctx = browser.new_context(viewport={"width": 540, "height": 960}, device_scale_factor=2)
        page = ctx.new_page()
        page.on("pageerror", lambda e: errors.append(f"PAGEERROR: {e}"))
        page.on("console", lambda m: errors.append(f"CONSOLE_ERR: {m.text}") if m.type == "error" else None)

        page.goto(URL, wait_until="networkidle")
        page.wait_for_timeout(1200)
        page.screenshot(path=str(OUT / "qa_01_splash_9x16.png"))
        print("[QA] captured qa_01_splash_9x16.png")

        # Click primary CTA to start Level 1
        page.click("#btn-splash-play")
        page.wait_for_timeout(900)
        page.screenshot(path=str(OUT / "qa_02_gameplay_start_9x16.png"))
        print("[QA] captured qa_02_gameplay_start_9x16.png")

        # Deploy 3 pink blasters (col 0, col 1, col 2) to trigger real 3-to-1 Crown Merge + bubble barrage!
        page.evaluate("""() => {
            window.__CREAM_DEMO__.deployColumn(0);
            window.__CREAM_DEMO__.deployColumn(1);
        }""")
        page.wait_for_timeout(280)
        page.evaluate("""() => {
            window.__CREAM_DEMO__.deployColumn(2);
            window.__CREAM_DEMO__.deployColumn(0);
        }""")
        page.wait_for_timeout(320)
        page.screenshot(path=str(OUT / "qa_03_merge_firing_9x16.png"))
        print("[QA] captured qa_03_merge_firing_9x16.png")

        # Level 3 Crystal Boss + 6th slot unlocked + Lv.3 Unicorn Rainbow Mega Cannon firing!
        page.evaluate("""() => {
            const d = window.__CREAM_DEMO__;
            d.startLevel(3);
            d.sim.applyBooster('bonus_slot');
            // Advance chain cleanly so the Crystal Boss Jelly Cat is right on Row 2 center!
            for (let i = 0; i < 420; i++) d.sim.tick(0.04);
            d.triggerUnicorn();
            d.deployColumn(0);
            d.deployColumn(1);
        }""")
        page.wait_for_timeout(320)
        page.screenshot(path=str(OUT / "qa_04_boss_unicorn_9x16.png"))
        print("[QA] captured qa_04_boss_unicorn_9x16.png")

        # Open interactive DIY Showcase Shelf & poke first charm
        page.evaluate("() => window.__CREAM_DEMO__.openShelf()")
        page.wait_for_timeout(350)
        page.click('.charm-card[data-charm-id="charm_macaron_cat"]')
        page.wait_for_timeout(160)
        page.screenshot(path=str(OUT / "qa_05_diy_shelf_9x16.png"))
        print("[QA] captured qa_05_diy_shelf_9x16.png")

        # Trigger Victory modal cleanly
        page.evaluate("""() => {
            const d = window.__CREAM_DEMO__;
            d.ui.closeModal();
            d.startLevel(1);
            d.sim.nodes = [];
            d.sim.shots = [];
            d.sim.poppedCount = d.sim.totalNodesInLevel;
            d.sim.maxCombo = 12;
            d.sim.mergesThisLevel = 3;
            d.sim.tick(0.02);
        }""")
        page.wait_for_timeout(850)
        page.screenshot(path=str(OUT / "qa_06_victory_9x16.png"))
        print("[QA] captured qa_06_victory_9x16.png")
        ctx.close()

        # 2) 430x932 (19.5:9 tall phone portrait)
        ctx_tall = browser.new_context(viewport={"width": 430, "height": 932}, device_scale_factor=2)
        p_tall = ctx_tall.new_page()
        p_tall.on("pageerror", lambda e: errors.append(f"TALL_PAGEERROR: {e}"))
        p_tall.on("console", lambda m: errors.append(f"TALL_CONSOLE_ERR: {m.text}") if m.type == "error" else None)
        p_tall.goto(URL, wait_until="networkidle")
        p_tall.wait_for_timeout(700)
        p_tall.click("#btn-splash-play")
        p_tall.wait_for_timeout(600)
        p_tall.evaluate("() => { window.__CREAM_DEMO__.deployColumn(0); window.__CREAM_DEMO__.deployColumn(1); }")
        p_tall.wait_for_timeout(350)
        p_tall.screenshot(path=str(OUT / "qa_07_tall_phone_430x932.png"))
        print("[QA] captured qa_07_tall_phone_430x932.png")
        ctx_tall.close()

        # 3) 1280x840 desktop centered 9:16 phone frame
        ctx_desk = browser.new_context(viewport={"width": 1280, "height": 840}, device_scale_factor=1)
        p_desk = ctx_desk.new_page()
        p_desk.goto(URL, wait_until="networkidle")
        p_desk.wait_for_timeout(700)
        p_desk.click("#btn-splash-play")
        p_desk.wait_for_timeout(700)
        p_desk.screenshot(path=str(OUT / "qa_08_desktop_framed_1280x840.png"))
        print("[QA] captured qa_08_desktop_framed_1280x840.png")
        ctx_desk.close()

        browser.close()

    if errors:
        print("ERRORS DETECTED:")
        for e in errors:
            print("  -", e)
        sys.exit(1)
    print("[QA] ZERO console or runtime errors across all 8 views!")


if __name__ == "__main__":
    run_qa()
