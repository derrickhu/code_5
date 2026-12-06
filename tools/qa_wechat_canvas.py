#!/usr/bin/env python3
"""Visual QA harness for the EXACT WeChat MiniGame ES2017 IIFE bundle (build/wechat/game-bundle.js) in headless Chrome."""
import http.server
import socketserver
import threading
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT = Path("/Users/huyi/dk_proj/code_5")
WX_DIR = ROOT / "build" / "wechat"
OUT = ROOT / "tools" / "qa_wx_shots"
OUT.mkdir(parents=True, exist_ok=True)
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"

HARNESS_HTML = """<!doctype html>
<html>
<head>
<meta charset="utf-8" />
<style>html,body{margin:0;padding:0;width:100%;height:100%;overflow:hidden;background:#e6f8f5;}canvas{display:block;width:100%;height:100%;}</style>
</head>
<body>
<canvas id="wx-canvas"></canvas>
<script>
const mainCanvas = document.getElementById('wx-canvas');
const store = {};
window.GameGlobal = window;
window.GameGlobal.canvas = mainCanvas;
window.wx = {
  getSystemInfoSync: () => ({
    screenWidth: window.innerWidth,
    screenHeight: window.innerHeight,
    pixelRatio: window.devicePixelRatio || 2,
    platform: 'devtools',
    statusBarHeight: 44,
    safeArea: { top: 44, bottom: window.innerHeight - 20, left: 0, right: window.innerWidth, width: window.innerWidth, height: window.innerHeight - 64 },
  }),
  getMenuButtonBoundingClientRect: () => ({
    top: 48, bottom: 80, left: window.innerWidth - 96, right: window.innerWidth - 10, width: 86, height: 32
  }),
  createCanvas: () => document.createElement('canvas'),
  createImage: () => new Image(),
  createInnerAudioContext: () => ({
    loop: false, volume: 1, src: '', playbackRate: 1,
    play(){}, pause(){}, stop(){}, destroy(){}, onError(){},
  }),
  getStorageSync: (k) => store[k] || '',
  setStorageSync: (k, v) => { store[k] = String(v); },
  removeStorageSync: (k) => { delete store[k]; },
  onShow: () => {},
  onHide: () => {},
  nextTick: (cb) => setTimeout(cb, 0),
  vibrateShort: () => {},
  showShareMenu: () => {},
  onShareAppMessage: () => {},
  onShareTimeline: () => {},
  hideLoadingPage: () => {},
  getAccountInfoSync: () => ({ miniProgram: { appId: 'wx4afec790790030e8', envVersion: 'trial', version: '1.0.1' } }),
};
window.__code5Diag = (m) => { window.__diagLog = (window.__diagLog || []).concat([m]); };
</script>
<script src="/game-bundle.js"></script>
</body>
</html>
"""


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(WX_DIR), **kwargs)

    def do_GET(self):
        if self.path == "/favicon.ico":
            self.send_response(204)
            self.end_headers()
            return
        if self.path == "/" or self.path == "/__harness.html":
            data = HARNESS_HTML.encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return
        super().do_GET()

    def log_message(self, fmt, *args):
        pass


def main():
    httpd = socketserver.TCPServer(("127.0.0.1", 0), Handler)
    port = httpd.server_address[1]
    t = threading.Thread(target=httpd.serve_forever, daemon=True)
    t.start()

    errors = []
    with sync_playwright() as p:
        browser = p.chromium.launch(
            executable_path=CHROME,
            headless=True,
            args=["--no-sandbox", "--disable-gpu-sandbox", "--use-gl=angle", "--use-angle=swiftshader"],
        )
        # Simulate iPhone 14/15 Pro (390x844, 19.5:9 tall screen — exact real WeChat phone dimensions!)
        ctx = browser.new_context(viewport={"width": 390, "height": 844}, device_scale_factor=2)
        page = ctx.new_page()
        page.on("pageerror", lambda e: errors.append(f"PAGEERROR: {e}"))
        page.on("console", lambda m: errors.append(f"CONSOLE_ERR: {m.text}") if m.type == "error" else None)

        page.goto(f"http://127.0.0.1:{port}/", wait_until="networkidle")
        page.wait_for_timeout(1400)
        diag = page.evaluate("() => window.__diagLog || []")
        print("[WX-QA] Boot diag:", " -> ".join(diag))
        page.screenshot(path=str(OUT / "wx_01_splash_iphone.png"))

        # Click "开始解压" primary button (stage y=1418/1920 -> roughly 74% down the fitted stage)
        page.mouse.click(195, 636)
        page.wait_for_timeout(900)
        page.screenshot(path=str(OUT / "wx_02_gameplay_iphone.png"))

        # Click all 3 bottom queue columns to trigger 3-to-1 Crown Merge!
        page.mouse.click(88, 718)
        page.wait_for_timeout(260)
        page.mouse.click(195, 718)
        page.wait_for_timeout(260)
        page.mouse.click(302, 718)
        page.wait_for_timeout(320)
        page.screenshot(path=str(OUT / "wx_03_merge_iphone.png"))

        # Open DIY Showcase Shelf button (pink cabinet circle top-right area inside below-capsule stage)
        page.mouse.click(286, 132)
        page.wait_for_timeout(450)
        page.screenshot(path=str(OUT / "wx_04_shelf_iphone.png"))

        ctx.close()
        browser.close()

    httpd.shutdown()
    if errors:
        print("WX-QA ERRORS:", errors)
        sys.exit(1)
    if "boot-ok" not in diag:
        print("WX-QA FAILED: missing boot-ok in diag!")
        sys.exit(1)
    print("[WX-QA] ALL 4 WeChat pure-Canvas screenshots captured with ZERO errors & boot-ok!")


if __name__ == "__main__":
    main()
