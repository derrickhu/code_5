#!/usr/bin/env node
/**
 * Self-closing TDD Dual-Resolution Unity UI & Layout Audit runner for sanguozc.
 *
 * 1. Incrementally syncs Unity project into a persistent shadow clone (/tmp/sanguozc_audit_shadow)
 *    so it NEVER touches your working Library (WeChat/Douyin/Android) or an open Tuanjie/Unity GUI.
 * 2. Builds a clean non-Development macOS Standalone Audit Player with STUDIO_TEST_HARNESS define.
 * 3. Runs dual real-GPU portrait profiles (std_9x16 720x1280 + tall_195_wx 585x1266 capsule=1).
 * 4. Runs render_audit_report.py:
 *      - Binary TTF/OTF cmap glyph verification (catches subset tofu boxes missed on macOS)
 *      - Red/orange bounding-box screenshots + contact sheets
 *      - Deduplicated root-cause issue_ledger.json
 *      - Optional --baseline <before_dir> side-by-side Before/After closure report
 *      - Optional --ux-review <ux.json> --min-ux-score 25 L4 6-dim UX critic gate
 *      - TDD Gate exit code (--gate none|p0|p1|aesthetic|all; non-zero on RED, 0 on GREEN)
 */
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const unitySrc = path.resolve(__dirname, '..');
const repoRoot = path.basename(unitySrc).toLowerCase() === 'unity' ? path.resolve(unitySrc, '..') : unitySrc;
const shadowRoot = '/tmp/sanguozc_audit_shadow';
const appOut = path.join(shadowRoot, 'Builds', 'StudioAudit.app');
const outRoot = path.join(repoRoot, 'tmp', 'ui_audit');

function getFlagValue(flag, fallback = '') {
  const idx = process.argv.indexOf(flag);
  return idx >= 0 && idx + 1 < process.argv.length ? process.argv[idx + 1] : fallback;
}

const skipBuild = process.argv.includes('--skip-build');
const gate = getFlagValue('--gate', 'none');
const baseline = getFlagValue('--baseline', '');
const uxReview = getFlagValue('--ux-review', '');
const minUxScore = getFlagValue('--min-ux-score', '');
const explicitBin = getFlagValue('--tuanjie-bin', process.env.UNITY_BIN || process.env.TUANJIE_BIN || '');

function resolveUnityBinary() {
  if (explicitBin && fs.existsSync(explicitBin)) return explicitBin;
  const candidates = [
    '/Applications/Tuanjie/Tuanjie.app/Contents/MacOS/Tuanjie',
    '/Applications/Unity/Hub/Editor',
  ];
  if (fs.existsSync(candidates[0])) return candidates[0];
  if (fs.existsSync(candidates[1])) {
    const dirs = fs.readdirSync(candidates[1]).sort().reverse();
    for (const d of dirs) {
      const bin = path.join(candidates[1], d, 'Unity.app', 'Contents', 'MacOS', 'Unity');
      if (fs.existsSync(bin)) return bin;
    }
  }
  return '';
}

const unityBin = resolveUnityBinary();
if (!unityBin) {
  console.error('[audit] 未找到 Tuanjie / Unity 可执行文件，请通过 --tuanjie-bin 或 UNITY_BIN 指定');
  process.exit(1);
}

function run(cmd, args, opts = {}) {
  console.log(`\n$ ${cmd} ${args.join(' ')}`);
  return execFileSync(cmd, args, { stdio: 'inherit', ...opts });
}

fs.mkdirSync(shadowRoot, { recursive: true });
fs.rmSync(outRoot, { recursive: true, force: true });
fs.mkdirSync(outRoot, { recursive: true });

if (!skipBuild) {
  console.log(`[audit] 增量同步工程至影子目录: ${shadowRoot}`);
  for (const sub of ['Assets', 'Packages', 'ProjectSettings']) {
    const srcSub = path.join(unitySrc, sub);
    if (!fs.existsSync(srcSub)) continue;
    run('rsync', [
      '-a', '--delete',
      '--exclude', '.git',
      '--exclude', '.DS_Store',
      srcSub + '/',
      path.join(shadowRoot, sub) + '/',
    ]);
  }

  // 将影子工程 Packages/manifest.json 里的相对 file:.. UPM 依赖改写为绝对路径，避免影子目录解析失败
  const shadowManifestPath = path.join(shadowRoot, 'Packages', 'manifest.json');
  if (fs.existsSync(shadowManifestPath)) {
    const mf = JSON.parse(fs.readFileSync(shadowManifestPath, 'utf8'));
    let changed = false;
    if (mf.dependencies && typeof mf.dependencies === 'object') {
      for (const [k, v] of Object.entries(mf.dependencies)) {
        if (typeof v === 'string' && v.startsWith('file:.')) {
          const absPkg = path.resolve(unitySrc, 'Packages', v.slice('file:'.length));
          mf.dependencies[k] = `file:${absPkg}`;
          changed = true;
        }
      }
    }
    if (changed) {
      fs.writeFileSync(shadowManifestPath, JSON.stringify(mf, null, 2) + '\n', 'utf8');
    }
  }

  const buildLog = path.join(outRoot, 'tuanjie_audit_build.log');
  console.log(`[audit] 构建 Mac Audit Player -> ${appOut} (log: ${buildLog})`);
  try {
    run(unityBin, [
      '-batchmode',
      '-nographics',
      '-quit',
      '-buildTarget', 'OSXUniversal',
      '-projectPath', shadowRoot,
      '-executeMethod', 'Studio.TestHarness.Editor.AuditBuildAndRunEditor.BuildMacAuditPlayer',
      '-audit-build-out', appOut,
      '-logFile', buildLog,
    ]);
  } catch {
    console.error(`[audit] 构建失败，打印最后 80 行日志 (${buildLog}):`);
    if (fs.existsSync(buildLog)) {
      const lines = fs.readFileSync(buildLog, 'utf8').split('\n');
      console.error(lines.slice(-80).join('\n'));
    }
    process.exit(1);
  }
}

const macOsDir = path.join(appOut, 'Contents', 'MacOS');
if (!fs.existsSync(macOsDir)) {
  console.error(`[audit] 未找到构建产物: ${macOsDir}`);
  process.exit(1);
}
const bins = fs.readdirSync(macOsDir).filter((f) => !f.startsWith('.'));
if (bins.length === 0) {
  console.error(`[audit] ${macOsDir} 下无可执行文件`);
  process.exit(1);
}
const appBin = path.join(macOsDir, bins[0]);

const profiles = [
  { name: 'std_9x16', width: 720, height: 1280, capsule: 0 },
  { name: 'tall_195_wx', width: 585, height: 1266, capsule: 1 },
];

for (const p of profiles) {
  const profOut = path.join(outRoot, p.name);
  fs.mkdirSync(profOut, { recursive: true });
  const playerLog = path.join(profOut, 'player.log');
  console.log(`\n[audit] 运行实机巡检档位 ${p.name} (${p.width}x${p.height}, capsule=${p.capsule})...`);
  run(appBin, [
    '-screen-fullscreen', '0',
    '-screen-width', String(p.width),
    '-screen-height', String(p.height),
    '-studio-audit', profOut,
    '-audit-profile', p.name,
    '-audit-capsule', String(p.capsule),
    '-audit-artcdn-parent', path.join(unitySrc, 'Assets'),
    '-logFile', playerLog,
  ], { timeout: 120_000 });
}

function resolvePythonWithPil() {
  const candidates = [
    process.env.STUDIO_AUDIT_PYTHON,
    'python3',
    '/usr/bin/python3',
    '/opt/homebrew/bin/python3',
    path.join(process.env.HOME || '', '.venv-html-to-docx/bin/python3'),
  ].filter(Boolean);
  for (const py of candidates) {
    try {
      execFileSync(py, ['-c', 'import PIL'], { stdio: 'ignore' });
      return { cmd: py, prefix: [] };
    } catch {
      // try next
    }
  }
  const uvCandidates = [
    path.join(process.env.HOME || '', '.local/bin/uv'),
    'uv',
  ];
  for (const uv of uvCandidates) {
    try {
      execFileSync(uv, ['--version'], { stdio: 'ignore' });
      return { cmd: uv, prefix: ['run', '--with', 'pillow', 'python3'] };
    } catch {
      // try next
    }
  }
  return { cmd: 'python3', prefix: [] };
}

const pyScript = path.join(unitySrc, 'Packages/com.studio.test-harness/Tools/render_audit_report.py');
const pyExec = resolvePythonWithPil();
const pyArgs = [
  ...pyExec.prefix,
  pyScript,
  '--audit-root', outRoot,
  '--unity-assets', path.join(unitySrc, 'Assets'),
  '--gate', gate,
];
if (baseline) {
  pyArgs.push('--baseline', baseline);
}
if (uxReview) {
  pyArgs.push('--ux-review', uxReview);
}
if (minUxScore) {
  pyArgs.push('--min-ux-score', minUxScore);
}
try {
  run(pyExec.cmd, pyArgs);
} catch (err) {
  process.exit(err.status || 2);
}

console.log(`\n[audit] 全部完成！体检报告: ${path.join(outRoot, 'AUDIT_REPORT.md')}`);
