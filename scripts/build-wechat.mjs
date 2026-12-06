#!/usr/bin/env node
/**
 * 组装 《奶油捏捏消》(code_5 / wxea7d98de649f5f58) 微信小游戏成品包 -> build/wechat/
 */
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const outDir = path.join(root, 'build', 'wechat');

// 0. 构建前自动按 loading-cover.json 同步最新版本号与专业化启动封面（零手绘）
const coverCfg = path.join(root, 'loading-cover.json');
const composeScript = '/Users/huyi/dk_proj/game-skills/skills/10-dev/02-engine/minigame-ui-ux/scripts/compose_loading_cover.py';
if (fs.existsSync(coverCfg) && fs.existsSync(composeScript)) {
  try {
    execFileSync('/usr/bin/python3', [composeScript, '--config', coverCfg, '--skip-game-js'], {
      cwd: root,
      stdio: 'pipe',
    });
  } catch (err) {
    console.warn('[build-wechat] compose_loading_cover warn:', err instanceof Error ? err.message : err);
  }
}

function copyRecursive(src, dst) {
  const st = fs.statSync(src);
  if (st.isDirectory()) {
    fs.mkdirSync(dst, { recursive: true });
    for (const entry of fs.readdirSync(src)) {
      if (entry === '.DS_Store') continue;
      copyRecursive(path.join(src, entry), path.join(dst, entry));
    }
  } else {
    fs.mkdirSync(path.dirname(dst), { recursive: true });
    fs.copyFileSync(src, dst);
  }
}

function measureDir(dir) {
  let bytes = 0;
  let files = 0;
  const walk = (d) => {
    for (const e of fs.readdirSync(d, { withFileTypes: true })) {
      const full = path.join(d, e.name);
      if (e.isDirectory()) walk(full);
      else {
        bytes += fs.statSync(full).size;
        files++;
      }
    }
  };
  walk(dir);
  return { bytes, files };
}

// 1. Clean output dir contents in-place (preserve directory inode so WeChat DevTools watcher never corrupts ReactiveProject!)
fs.mkdirSync(outDir, { recursive: true });
for (const entry of fs.readdirSync(outDir)) {
  fs.rmSync(path.join(outDir, entry), { recursive: true, force: true });
}

// 2. Copy WeChat runtime (game.js, runtime.js, share-bootstrap.js, pixi-adapter/)
copyRecursive(path.join(root, 'runtime'), outDir);

// 3. Copy ES2017 IIFE bundle
const bundleSrc = path.join(root, '.bundle', 'game-bundle.js');
if (!fs.existsSync(bundleSrc)) {
  throw new Error('Missing .bundle/game-bundle.js — run vite build --config vite.wechat.config.ts first');
}
fs.copyFileSync(bundleSrc, path.join(outDir, 'game-bundle.js'));

// 4. Copy WeChat platform config (official AppID wxea7d98de649f5f58)
copyRecursive(path.join(root, 'platform', 'wechat'), outDir);

// 5. Copy Style B1 art (excluding legacy unused files) & native WeChat local subpackages (0 quality loss!)
copyRecursive(path.join(root, 'public', 'art'), path.join(outDir, 'art'));
for (const obsolete of [
  'splash_b1_hero.jpg',
  'bg_cream_tray.jpg',
  'icon_checkin.png',
  'icon_cream_jar.png',
  'icon_quest.png',
  'icon_gacha.png',
  'icon_settings_gear.png',
]) {
  const f = path.join(outDir, 'art', obsolete);
  if (fs.existsSync(f)) fs.rmSync(f);
}

const audioSubDir = path.join(outDir, 'audio');
copyRecursive(path.join(root, 'public', 'audio'), audioSubDir);
fs.writeFileSync(path.join(audioSubDir, 'game.js'), '// WeChat local audio subpackage\n', 'utf-8');

const artUiSubDir = path.join(outDir, 'art', 'ui');
fs.writeFileSync(path.join(artUiSubDir, 'game.js'), '// WeChat local 9-slice UI subpackage\n', 'utf-8');

const artStageSubDir = path.join(outDir, 'art', 'stage');
fs.mkdirSync(artStageSubDir, { recursive: true });
fs.writeFileSync(path.join(artStageSubDir, 'game.js'), '// WeChat local stage/charm art subpackage\n', 'utf-8');

const total = measureDir(outDir);
const audioSub = measureDir(audioSubDir);
const artUiSub = measureDir(artUiSubDir);
const artStageSub = measureDir(artStageSubDir);
const mainBytes = total.bytes - audioSub.bytes - artUiSub.bytes - artStageSub.bytes;
const mainFiles = total.files - audioSub.files - artUiSub.files - artStageSub.files;
console.log(`[build-wechat] Assembled -> ${outDir}`);
console.log(
  `[build-wechat] Main: ${(mainBytes / 1048576).toFixed(2)} MB (${mainFiles} files) + art_ui: ${(artUiSub.bytes / 1048576).toFixed(2)} MB + art_stage: ${(artStageSub.bytes / 1048576).toFixed(2)} MB + audio: ${(audioSub.bytes / 1048576).toFixed(2)} MB | Total: ${(total.bytes / 1048576).toFixed(2)} MB (WeChat 4.00 MB main limit: ${mainBytes < 4 * 1024 * 1024 ? 'OK!' : 'OVER LIMIT'})`,
);
