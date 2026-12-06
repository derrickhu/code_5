#!/usr/bin/env python3
"""
End-to-end Playwright verification for @gp/publish-sdk + GM Panel + Mandatory One-Click Save Wipe
"""
from __future__ import annotations

import json
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright

URL = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5175/"
OUT = Path(sys.argv[2] if len(sys.argv) > 2 else "/Users/huyi/dk_proj/code_5/tools/qa_v6")
OUT.mkdir(parents=True, exist_ok=True)


def main() -> int:
    console_errors: list[str] = []
    page_errors: list[str] = []
    identity_logs: list[str] = []

    with sync_playwright() as p:
        browser = p.chromium.launch(
            headless=True,
            executable_path="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
            args=["--use-gl=angle", "--use-angle=metal", "--enable-webgl", "--ignore-gpu-blocklist"],
        )
        context = browser.new_context(viewport={"width": 390, "height": 844}, device_scale_factor=2)
        page = context.new_page()

        page.on("console", lambda m: (
            console_errors.append(m.text) if m.type == "error" else None,
            identity_logs.append(m.text) if "[Identity]" in m.text else None,
        ))
        page.on("pageerror", lambda e: page_errors.append(str(e)))

        page.goto(URL, wait_until="networkidle")
        page.wait_for_function("() => window.__CODE5_QA__ !== undefined", timeout=15000)
        page.wait_for_timeout(1200)

        # 1. Home with floating GM badge
        page.screenshot(path=str(OUT / "pubsdk_01_home_gm_badge.png"))

        # 2. Settings modal (Cloud sync + Neutral ID + Version + GM entry)
        page.evaluate("() => window.__CODE5_QA__.openSettings()")
        page.wait_for_timeout(350)
        page.screenshot(path=str(OUT / "pubsdk_02_settings.png"))

        # 3. Account Diagnostic modal (6-digit claim code + OpenID/UnionID + version)
        page.evaluate("() => window.__CODE5_QA__.openDiagnostics()")
        page.wait_for_timeout(1200)
        page.screenshot(path=str(OUT / "pubsdk_03_diagnostics.png"))

        # 4. GM Console modal
        page.evaluate("() => window.__CODE5_QA__.openGm()")
        page.wait_for_timeout(350)
        page.screenshot(path=str(OUT / "pubsdk_04_gm_panel.png"))

        # 5. GM Wipe Confirmation modal
        page.evaluate("() => window.__CODE5_QA__.openGmWipeConfirm()")
        page.wait_for_timeout(350)
        page.screenshot(path=str(OUT / "pubsdk_05_gm_wipe_confirm.png"))

        # 6. Functional test: mutate save via GM -> execute gmWipeSave() -> reload page -> assert Level 1 fresh save
        before_wipe = page.evaluate("""async () => {
            const qa = window.__CODE5_QA__;
            qa.save.gmJumpToLevel(15);
            qa.save.gmGrantResources(5000, 10);
            qa.save.gmMaxWorkshop();
            qa.save.gmUnlockAllCharms();
            return {
                gmAllowed: qa.publish.isGmAllowed(),
                unlocked: qa.save.data.unlockedLevel,
                current: qa.save.data.currentLevel,
                coins: qa.save.data.coins,
                workshopLv: qa.save.data.blasterChargeLv,
                charms: qa.save.data.unlockedCharms.length,
            };
        }""")

        wipe_res = page.evaluate("""async () => {
            const qa = window.__CODE5_QA__;
            const r = await qa.publish.gmWipeSave();
            qa.enterHome('home', true);
            return {
                res: r,
                unlocked: qa.save.data.unlockedLevel,
                current: qa.save.data.currentLevel,
                coins: qa.save.data.coins,
                workshopLv: qa.save.data.blasterChargeLv,
                charms: qa.save.data.unlockedCharms.length,
                diag: qa.publish.getDiagnosticSnapshot(),
            };
        }""")
        page.wait_for_timeout(400)
        page.screenshot(path=str(OUT / "pubsdk_06_after_wipe_home.png"))

        # Reload page to confirm wipe truly cleared dual slots and persisted across cold boot!
        page.reload(wait_until="networkidle")
        page.wait_for_function("() => window.__CODE5_QA__ !== undefined", timeout=15000)
        page.wait_for_timeout(800)
        after_reload = page.evaluate("""() => {
            const qa = window.__CODE5_QA__;
            return {
                unlocked: qa.save.data.unlockedLevel,
                current: qa.save.data.currentLevel,
                coins: qa.save.data.coins,
                workshopLv: qa.save.data.blasterChargeLv,
                charms: qa.save.data.unlockedCharms.length,
                version: qa.publish.getVersionSnapshot().display,
            };
        }""")

        browser.close()

    report = {
        "before_wipe": before_wipe,
        "wipe_res": wipe_res,
        "after_reload": after_reload,
        "identity_logs": identity_logs,
        "console_errors": console_errors,
        "page_errors": page_errors,
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))

    ok = (
        before_wipe["gmAllowed"] is True
        and before_wipe["unlocked"] == 15
        and before_wipe["coins"] >= 5000
        and wipe_res["res"]["ok"] is True
        and wipe_res["unlocked"] == 1
        and wipe_res["current"] == 1
        and wipe_res["coins"] == 180
        and wipe_res["workshopLv"] == 1
        and wipe_res["charms"] == 1
        and after_reload["unlocked"] == 1
        and after_reload["coins"] == 180
        and after_reload["workshopLv"] == 1
        and len(page_errors) == 0
    )
    print(f"PUBSDK_GM_QA_PASS={ok}")
    return 0 if ok else 2


if __name__ == "__main__":
    raise SystemExit(main())
