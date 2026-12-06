'use strict';

const crypto = require('node:crypto');
const tcb = require('@cloudbase/node-sdk');

const GAME_KEY = (process.env.GAME_KEY || 'naiyou').trim();
const COLLECTION_NAME = `${GAME_KEY}_playerData`;
const MAX_BYTES = Number(process.env.SAVE_MAX_BYTES) || 262144;
const PUBLISH_VERIFY_URL = (
  process.env.PUBLISH_VERIFY_URL ||
  'https://rosa-env-d7grf78r5dbd37323.service.tcloudbase.com/publish-auth/v1/auth/verify'
).trim();

const CORS_HEADERS = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
  'Access-Control-Allow-Headers': 'Content-Type,Authorization',
  'Access-Control-Max-Age': '86400',
};

let dbApp = null;
const verifyCache = new Map(); // sha256(token) -> { user, expMs }

function getDb() {
  if (!dbApp) {
    dbApp = tcb.init({ env: process.env.TCB_ENV || tcb.SYMBOL_CURRENT_ENV });
  }
  return dbApp.database();
}

function getCollection() {
  return getDb().collection(COLLECTION_NAME);
}

function respond(statusCode, body) {
  return {
    statusCode,
    headers: { 'Content-Type': 'application/json; charset=utf-8', ...CORS_HEADERS },
    body: typeof body === 'string' ? body : JSON.stringify(body),
    isBase64Encoded: false,
  };
}

function httpError(status, code, message, data) {
  const err = new Error(message || code);
  err.status = status;
  err.code = code;
  if (data !== undefined) err.data = data;
  return err;
}

function normalizePath(p) {
  let out = String(p || '/');
  if (!out.startsWith('/')) out = `/${out}`;
  const prefix = `${GAME_KEY}-api`;
  const esc = prefix.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  out = out.replace(new RegExp(`^/(?:${esc})(?=/|$)`), '');
  if (!out) out = '/';
  if (out.length > 1 && out.endsWith('/')) out = out.slice(0, -1);
  return out;
}

function parseEvent(event) {
  event = event || {};
  const headers = {};
  for (const k of Object.keys(event.headers || {})) headers[k.toLowerCase()] = event.headers[k];
  if (event.httpMethod) {
    let raw = event.body || '';
    if (event.isBase64Encoded && raw) {
      try { raw = Buffer.from(raw, 'base64').toString('utf8'); } catch (_) {}
    }
    let body = {};
    if (raw) {
      try { body = JSON.parse(raw); } catch (_) { body = {}; }
    }
    return {
      method: String(event.httpMethod).toUpperCase(),
      path: normalizePath(event.path || '/'),
      body,
      headers,
    };
  }
  const action = String(event.action || '').replace(/^\/+/, '');
  return { method: 'POST', path: action ? `/${action}` : '/', body: event.body || {}, headers };
}

function verifyLocalHs256(token, secret) {
  const parts = token.split('.');
  if (parts.length !== 3) throw httpError(401, 'BAD_TOKEN', 'token 格式非法');
  const [hSeg, pSeg, sSeg] = parts;
  const expected = crypto.createHmac('sha256', secret).update(`${hSeg}.${pSeg}`).digest('base64')
    .replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  const a = Buffer.from(sSeg, 'utf8');
  const b = Buffer.from(expected, 'utf8');
  if (a.length !== b.length || !crypto.timingSafeEqual(a, b)) {
    throw httpError(401, 'BAD_TOKEN', 'token 签名无效');
  }
  const pad = (s) => s.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - (s.length % 4)) % 4);
  const payload = JSON.parse(Buffer.from(pad(pSeg), 'base64').toString('utf8'));
  const nowSec = Math.floor(Date.now() / 1000);
  if (typeof payload.exp === 'number' && payload.exp <= nowSec) {
    throw httpError(401, 'TOKEN_EXPIRED', 'token 已过期');
  }
  if (payload.game_key && payload.game_key !== GAME_KEY) {
    throw httpError(401, 'BAD_GAME_KEY', `game_key 不匹配: ${payload.game_key}`);
  }
  const userId = payload.sub || payload.user_id || '';
  if (!userId || !userId.includes(':')) throw httpError(401, 'BAD_TOKEN', 'token 缺少 userId');
  return { userId, platform: payload.platform || userId.split(':')[0] };
}

async function requireUser(req) {
  const authHeader = (req.headers && req.headers.authorization) || '';
  const m = /^Bearer\s+(.+)$/i.exec(authHeader);
  if (!m) throw httpError(401, 'NO_TOKEN', '缺少 Authorization: Bearer <token>');
  const token = m[1].trim();

  const localSecret = (process.env.PUBLISH_JWT_SECRET || '').trim();
  if (localSecret) {
    return verifyLocalHs256(token, localSecret);
  }

  const cacheKey = crypto.createHash('sha256').update(token).digest('hex');
  const cached = verifyCache.get(cacheKey);
  const now = Date.now();
  if (cached && cached.expMs > now) return cached.user;

  const res = await fetch(PUBLISH_VERIFY_URL, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify({ token, game_key: GAME_KEY }),
  });
  let data = null;
  try { data = await res.json(); } catch (_) { data = null; }
  if (!res.ok || !data || !data.ok) {
    throw httpError(401, 'BAD_TOKEN', (data && data.error) || `publish-auth verify HTTP ${res.status}`);
  }
  const p = data.claims || data.payload || data;
  const gk = p.game_key || data.game_key || '';
  if (gk && gk !== GAME_KEY) {
    throw httpError(401, 'BAD_GAME_KEY', `game_key=${gk} 与 ${GAME_KEY} 不匹配`);
  }
  const userId = p.sub || p.user_id || data.user_id || '';
  if (!userId || !userId.includes(':')) {
    throw httpError(401, 'BAD_TOKEN', 'verify 未返回合法 user_id');
  }
  const user = { userId, platform: p.platform || data.platform || userId.split(':')[0] };
  const tokenExpMs = typeof p.exp === 'number' ? p.exp * 1000 : now + 300000;
  verifyCache.set(cacheKey, { user, expMs: Math.min(tokenExpMs, now + 300000) });
  if (verifyCache.size > 500) verifyCache.clear();
  return user;
}

async function handlePull(req) {
  const { userId, platform } = await requireUser(req);
  const col = getCollection();
  const res = await col.where({ userId }).limit(1).get();
  const doc = (res && Array.isArray(res.data) && res.data[0]) || null;
  if (!doc) {
    return { ok: true, userId, platform, exists: false, schemaVersion: 0, updatedAt: 0, payload: null };
  }
  return {
    ok: true,
    userId,
    platform,
    exists: true,
    schemaVersion: doc.schemaVersion || 0,
    updatedAt: doc.updatedAt || 0,
    payload: doc.payload || {},
  };
}

async function handlePush(req) {
  const { userId, platform } = await requireUser(req);
  const body = req.body || {};
  const schemaVersion = Number(body.schemaVersion);
  const updatedAt = Number(body.updatedAt);
  const baseRemoteUpdatedAt = Number(body.baseRemoteUpdatedAt || 0);
  const forceWipe = body.forceWipe === true;
  const reason = String(body.reason || 'sync').slice(0, 64);
  const payload = body.payload;

  if (!Number.isFinite(schemaVersion) || schemaVersion <= 0) throw httpError(400, 'BAD_SCHEMA', 'schemaVersion 非法');
  if (!Number.isFinite(updatedAt) || updatedAt <= 0) throw httpError(400, 'BAD_UPDATED_AT', 'updatedAt 非法');
  if (!Number.isFinite(baseRemoteUpdatedAt) || baseRemoteUpdatedAt < 0) throw httpError(400, 'BAD_BASE_REMOTE', 'baseRemoteUpdatedAt 非法');
  if (!payload || typeof payload !== 'object' || Array.isArray(payload)) throw httpError(400, 'BAD_PAYLOAD', 'payload 必须是 object');

  const size = Buffer.byteLength(JSON.stringify(payload), 'utf8');
  if (size > MAX_BYTES) throw httpError(413, 'PAYLOAD_TOO_LARGE', `payload 超限: ${size}B > ${MAX_BYTES}B`);

  const col = getCollection();
  const existingRes = await col.where({ userId }).limit(1).get();
  const existing = (existingRes && Array.isArray(existingRes.data) && existingRes.data[0]) || null;

  if (existing && !forceWipe) {
    const prevUpdatedAt = Number(existing.updatedAt) || 0;
    if (updatedAt < prevUpdatedAt || baseRemoteUpdatedAt < prevUpdatedAt) {
      throw httpError(
        409,
        'STALE_UPDATE',
        `服务端已有更新版本 remote=${prevUpdatedAt} > local=${updatedAt}, base=${baseRemoteUpdatedAt}`,
        {
          remote: {
            schemaVersion: existing.schemaVersion || 0,
            updatedAt: prevUpdatedAt,
            payload: existing.payload || {},
          },
        },
      );
    }
  }

  const now = Date.now();
  const finalUpdatedAt = forceWipe ? Math.max(now, updatedAt) : updatedAt;
  const docData = {
    userId,
    platform,
    schemaVersion,
    updatedAt: finalUpdatedAt,
    baseRemoteUpdatedAt: forceWipe ? 0 : baseRemoteUpdatedAt,
    reason,
    payload,
    lastWriteAt: now,
  };

  if (existing && existing._id) {
    await col.doc(existing._id).set(docData);
    return { ok: true, userId, updatedAt: finalUpdatedAt, savedAt: now, mode: forceWipe ? 'wipe' : 'update', sizeBytes: size };
  }
  const addRes = await col.add(docData);
  return { ok: true, userId, updatedAt: finalUpdatedAt, savedAt: now, mode: 'insert', sizeBytes: size, _id: addRes && (addRes.id || addRes._id) };
}

async function handleWipe(req) {
  const { userId, platform } = await requireUser(req);
  const col = getCollection();
  let deleted = 0;
  try {
    const rmRes = await col.where({ userId }).remove();
    deleted = Number((rmRes && (rmRes.deleted || (rmRes.stats && rmRes.stats.removed))) || 0);
  } catch (err) {
    // Fallback: delete individually if multi-remove unsupported
    const found = await col.where({ userId }).limit(20).get();
    const docs = (found && Array.isArray(found.data) && found.data) || [];
    for (const d of docs) {
      if (d && d._id) {
        await col.doc(d._id).remove();
        deleted++;
      }
    }
  }
  return { ok: true, userId, platform, wiped: true, deleted, ts: Date.now() };
}

const ROUTES = {
  'GET /': async () => ({ ok: true, service: `${GAME_KEY}-api`, collection: COLLECTION_NAME, ts: Date.now() }),
  'GET /health': async () => ({ ok: true, service: `${GAME_KEY}-api`, collection: COLLECTION_NAME, ts: Date.now() }),
  'POST /health': async () => ({ ok: true, service: `${GAME_KEY}-api`, collection: COLLECTION_NAME, ts: Date.now() }),
  'POST /save/pull': handlePull,
  'POST /save/push': handlePush,
  'POST /save/wipe': handleWipe,
};

exports.main = async (event) => {
  try {
    if (event && String(event.httpMethod || '').toUpperCase() === 'OPTIONS') {
      return { statusCode: 204, headers: { ...CORS_HEADERS }, body: '', isBase64Encoded: false };
    }
    const req = parseEvent(event);
    const key = `${req.method} ${req.path}`;
    const handler = ROUTES[key];
    if (!handler) return respond(404, { ok: false, code: 'NOT_FOUND', error: `no route: ${key}` });
    const data = await handler(req);
    return respond(200, { ok: true, ...data, data });
  } catch (error) {
    const status = Number(error && error.status) || 500;
    const code = (error && error.code) || 'INTERNAL';
    const message = (error && error.message) || String(error);
    if (status >= 500) console.error(`[${GAME_KEY}-api] error:`, code, message);
    const out = { ok: false, code, error: message };
    if (error && error.data !== undefined) out.data = error.data;
    return respond(status, out);
  }
};
