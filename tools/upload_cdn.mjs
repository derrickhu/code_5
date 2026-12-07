#!/usr/bin/env node
/**
 * 《三国占城令》（sanguozc / code_5）全渠道唯一共享 CDN 增量上传脚本（One Game = One CDN）。
 * 自动同步首包（.webgl.data.unityweb.bin.{txt,br}）与 StreamingAssets 至 CloudBase COS CDN。
 *
 *   node tools/upload_cdn.mjs --dry-run   仅预览变更清单
 *   node tools/upload_cdn.mjs             增量上传
 *   node tools/upload_cdn.mjs --force     全量重传
 */
import fs from 'fs';
import path from 'path';
import https from 'https';
import crypto from 'crypto';
import { fileURLToPath } from 'url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const WEBGL = path.join(ROOT, 'wechat-minigame', 'webgl');
const LOCAL = path.join(WEBGL, 'StreamingAssets');
const BUCKET = '726f-rosa-env-d7grf78r5dbd37323-1414200063';
const BASE_URL = `https://${BUCKET}.tcb.qcloud.la`;
const DATA_PREFIX = 'sanguozc';
const PREFIX = `${DATA_PREFIX}/StreamingAssets`;
const FORCE = process.argv.includes('--force');
const DRY_RUN = process.argv.includes('--dry-run');
const CONCURRENCY = Number(process.env.CDN_UPLOAD_CONCURRENCY || 5);

function readEnvFile(file) {
  const out = {};
  if (!fs.existsSync(file)) return out;
  for (const line of fs.readFileSync(file, 'utf-8').split('\n')) {
    const m = line.match(/^\s*([A-Z0-9_]+)\s*=\s*(.+?)\s*$/);
    if (m) out[m[1]] = m[2].replace(/^['"]|['"]$/g, '').trim();
  }
  return out;
}

function loadSecret() {
  const candidates = [
    path.join(ROOT, 'tools', '.cdn_secret'),
    path.join(ROOT, '..', 'code_4', 'tools', '.cdn_secret'),
    path.join(ROOT, '..', 'code_2', 'tools', '.cdn_secret'),
    path.join(ROOT, '..', 'xiaochu2', 'scripts', '.cdn_secret'),
  ];
  const file = candidates.find((p) => fs.existsSync(p)) || candidates[0];
  const env = { ...readEnvFile(file), ...process.env };
  return { id: env.TENCENTCLOUD_SECRET_ID || '', key: env.TENCENTCLOUD_SECRET_KEY || '', region: env.TENCENTCLOUD_REGION || '', file };
}

const secret = loadSecret();
let REGION = secret.region;
const sha1Hex = (s) => crypto.createHash('sha1').update(s).digest('hex');
const hmacSha1Hex = (k, s) => crypto.createHmac('sha1', k).update(s).digest('hex');
const encodePathname = (p) => p.split('/').map(encodeURIComponent).join('/');
const mb = (b) => `${(b / 1048576).toFixed(2)} MB`;

function request({ method = 'GET', hostname, path: reqPath = '/', headers = {}, body = null, timeoutMs = 60000 }) {
  return new Promise((resolve, reject) => {
    const data = body == null ? null : Buffer.isBuffer(body) ? body : Buffer.from(String(body));
    const req = https.request({ hostname, path: reqPath, method, headers: { ...headers, ...(data ? { 'Content-Length': data.length } : {}) } }, (res) => {
      const chunks = [];
      res.on('data', (c) => chunks.push(c));
      res.on('end', () => resolve({ statusCode: res.statusCode || 0, body: Buffer.concat(chunks) }));
    });
    req.on('error', reject);
    req.setTimeout(timeoutMs, () => req.destroy(new Error(`timeout ${hostname}${reqPath}`)));
    if (data) req.write(data);
    req.end();
  });
}

function cosAuth(method, host, uri) {
  const now = Math.floor(Date.now() / 1000);
  const keyTime = `${now - 60};${now + 3600}`;
  const signKey = hmacSha1Hex(secret.key, keyTime);
  const httpString = `${method.toLowerCase()}\n${uri}\n\nhost=${host}\n`;
  const signature = hmacSha1Hex(signKey, `sha1\n${keyTime}\n${sha1Hex(httpString)}\n`);
  return ['q-sign-algorithm=sha1', `q-ak=${secret.id}`, `q-sign-time=${keyTime}`, `q-key-time=${keyTime}`,
    'q-header-list=host', 'q-url-param-list=', `q-signature=${signature}`].join('&');
}

async function inferRegion() {
  if (REGION) return REGION;
  const host = 'service.cos.myqcloud.com';
  const res = await request({ hostname: host, path: '/', headers: { Host: host, Authorization: cosAuth('GET', host, '/') } });
  const text = res.body.toString('utf-8');
  const m = text.match(new RegExp(`<Name>${BUCKET}</Name>[\\s\\S]*?<Location>([^<]+)</Location>`));
  if (!m) throw new Error(`查不到 bucket 地域，COS 返回 ${res.statusCode}`);
  return (REGION = m[1].trim());
}

async function cos(method, objectPath, body = null, headers = {}, timeoutMs = 120000) {
  const host = `${BUCKET}.cos.${REGION}.myqcloud.com`;
  const uri = `/${encodePathname(objectPath)}`;
  let lastErr;
  for (let attempt = 1; attempt <= 4; attempt++) {
    try {
      const res = await request({ method, hostname: host, path: uri, headers: { Host: host, Authorization: cosAuth(method, host, uri), ...headers }, body, timeoutMs });
      if (res.statusCode < 200 || res.statusCode >= 300)
        throw new Error(`${method} ${objectPath} -> ${res.statusCode}: ${res.body.toString('utf-8').slice(0, 200)}`);
      return;
    } catch (e) {
      lastErr = e;
      if (attempt < 4) await new Promise((r) => setTimeout(r, attempt * 1200));
    }
  }
  throw lastErr;
}

function scanStreamingAssets() {
  const files = {};
  if (!fs.existsSync(LOCAL)) return files;
  const walk = (dir) => {
    for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, e.name);
      if (e.isDirectory()) walk(full);
      else if (!e.name.startsWith('.') && !e.name.endsWith('.meta') && !e.name.endsWith('.manifest')) {
        const buf = fs.readFileSync(full);
        files[path.relative(LOCAL, full).split(path.sep).join('/')] = { hash: sha1Hex(buf), size: buf.length, local: full };
      }
    }
  };
  walk(LOCAL);
  return files;
}

function scanDataPacks() {
  if (!fs.existsSync(WEBGL)) return [];
  return fs.readdirSync(WEBGL)
    .filter((name) => /\.webgl\.data\.unityweb\.bin\.(txt|br)$/.test(name))
    .map((name) => {
      const local = path.join(WEBGL, name);
      const buf = fs.readFileSync(local);
      return { name, local, hash: sha1Hex(buf), size: buf.length };
    });
}

async function fetchManifest(urlStr) {
  const url = new URL(`${urlStr}?t=${Date.now()}`);
  try {
    const res = await request({ hostname: url.hostname, path: url.pathname + url.search });
    if (res.statusCode !== 200) return null;
    const m = JSON.parse(res.body.toString('utf-8'));
    return m && m.files ? m : null;
  } catch (_) {
    return null;
  }
}

async function main() {
  if (!fs.existsSync(WEBGL)) throw new Error(`没有 ${WEBGL}，请先执行微信小游戏导出`);
  const packs = scanDataPacks();
  if (packs.length === 0) throw new Error(`没有 ${WEBGL}/*.webgl.data.unityweb.bin.txt`);
  const packRemote = FORCE ? null : await fetchManifest(`${BASE_URL}/${DATA_PREFIX}/datapack-manifest.json`);
  const packOld = packRemote?.files || {};
  const packUp = packs.filter((f) => FORCE || packOld[f.name]?.hash !== f.hash);
  console.log(`首包 ${packs.length} 个，需上传 ${packUp.length} 个 → ${BASE_URL}/${DATA_PREFIX}/`);
  for (const f of packs) console.log(`  ${packUp.includes(f) ? '+' : '='} ${f.name} (${mb(f.size)})`);

  const localSa = scanStreamingAssets();
  const saRemote = FORCE ? null : await fetchManifest(`${BASE_URL}/${PREFIX}/manifest.json`);
  const saOld = saRemote?.files || {};
  const saUp = Object.keys(localSa).filter((rp) => FORCE || saOld[rp]?.hash !== localSa[rp].hash).sort();
  console.log(`StreamingAssets ${Object.keys(localSa).length} 个，需上传 ${saUp.length} 个`);

  if (DRY_RUN) return console.log('dry-run：未上传任何文件。');
  if (!secret.id || !secret.key) throw new Error(`缺 TENCENTCLOUD_SECRET_ID / KEY（检查 ${secret.file}）`);
  if (packUp.length === 0 && saUp.length === 0) return console.log('CDN 已是最新。');

  console.log('region:', await inferRegion());

  for (const f of packUp) {
    await cos('PUT', `${DATA_PREFIX}/${f.name}`, fs.readFileSync(f.local), {
      'Content-Type': 'application/octet-stream',
      'Cache-Control': 'public, max-age=31536000',
    }, 300000);
    console.log(`  [+] ${f.name}`);
  }
  if (packUp.length) {
    const files = { ...packOld };
    for (const f of packs) files[f.name] = { hash: f.hash, size: f.size };
    await cos('PUT', `${DATA_PREFIX}/datapack-manifest.json`, JSON.stringify({
      version: Number(packRemote?.version || 0) + 1, updated: new Date().toISOString(), files,
    }, null, 1), { 'Content-Type': 'application/json', 'Cache-Control': 'no-cache, max-age=0, must-revalidate' });
  }

  for (let i = 0; i < saUp.length; i += CONCURRENCY) {
    await Promise.all(saUp.slice(i, i + CONCURRENCY).map(async (rp) => {
      await cos('PUT', `${PREFIX}/${rp}`, fs.readFileSync(localSa[rp].local), { 'Content-Type': 'application/octet-stream' });
      console.log(`  [+] StreamingAssets/${rp}`);
    }));
  }
  if (saUp.length) {
    const files = { ...saOld };
    for (const [rp, f] of Object.entries(localSa)) files[rp] = { hash: f.hash, size: f.size };
    await cos('PUT', `${PREFIX}/manifest.json`, JSON.stringify({
      version: Number(saRemote?.version || 0) + 1, updated: new Date().toISOString(), files,
    }, null, 1), { 'Content-Type': 'application/json', 'Cache-Control': 'no-cache, max-age=0, must-revalidate' });
  }
  for (const f of packs) console.log(`首包地址 ${BASE_URL}/${DATA_PREFIX}/${f.name}`);
}

main().catch((e) => {
  console.error('CDN 上传失败:', e.message || e);
  process.exit(1);
});
