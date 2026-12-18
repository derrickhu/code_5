'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const tcb = require('@cloudbase/node-sdk');

const GAME_KEY = (process.env.GAME_KEY || 'sanguozc').trim();
const COL_ROOMS = `${GAME_KEY}_pvp_rooms`;
const COL_PROFILES = `${GAME_KEY}_pvp_profiles`;
const COL_GHOSTS = `${GAME_KEY}_pvp_ghosts`;
const COL_SAVES = `${GAME_KEY}_playerData`;
const COL_SAVE_HISTORY = `${GAME_KEY}_playerData_history`;
const COL_LIVEOPS = `${GAME_KEY}_liveopsConfig`;
const SNAPSHOT_INTERVAL_MS = 6 * 3600 * 1000;
const MAX_SAVE_BYTES = Number(process.env.SAVE_MAX_BYTES) || 262144;
const PUBLISH_VERIFY_URL = (
  process.env.PUBLISH_VERIFY_URL ||
  'https://rosa-env-d7grf78r5dbd37323.service.tcloudbase.com/publish-auth/v1/auth/verify'
).trim();
const DEFAULT_LIVEOPS = (() => {
  try {
    return JSON.parse(fs.readFileSync(path.join(__dirname, 'liveops_default.json'), 'utf8'));
  } catch (_) {
    return { schemaVersion: 1, configVersion: 'fallback', timezone: 'Asia/Shanghai', killSwitch: false, iapEnabled: false, events: [] };
  }
})();
let liveopsCache = { data: null, expMs: 0 };
const verifyCache = new Map();

const CORS_HEADERS = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
  'Access-Control-Allow-Headers': 'Content-Type,Authorization',
  'Access-Control-Max-Age': '86400',
};

const CURATED_RIVALS = [
  { uid: 'ladder_caoren', nickName: '征南曹仁', trophies: 960, power: 1420, wins: 14, losses: 9, avatarId: 0 },
  { uid: 'ladder_zhangliao', nickName: '逍遥张辽', trophies: 1050, power: 1680, wins: 22, losses: 11, avatarId: 1 },
  { uid: 'ladder_xiahoudun', nickName: '独目夏侯', trophies: 1140, power: 1890, wins: 29, losses: 15, avatarId: 2 },
  { uid: 'ladder_zhouyu', nickName: '江东公瑾', trophies: 1260, power: 2150, wins: 38, losses: 14, avatarId: 3 },
  { uid: 'ladder_simayi', nickName: '冢虎仲达', trophies: 1410, power: 2480, wins: 51, losses: 19, avatarId: 4 },
  { uid: 'ladder_lvbu', nickName: '飞将奉先', trophies: 1620, power: 2960, wins: 67, losses: 21, avatarId: 5 },
];

let dbApp = null;
function getDb() {
  if (!dbApp) {
    dbApp = tcb.init({ env: process.env.TCB_ENV || tcb.SYMBOL_CURRENT_ENV });
  }
  return dbApp.database();
}

function rankNameFor(trophies) {
  const t = Number(trophies) || 0;
  if (t >= 2200) return '无双王者';
  if (t >= 1700) return '钻石都护';
  if (t >= 1350) return '铂金大将';
  if (t >= 1120) return '黄金都督';
  if (t >= 980) return '白银校尉';
  return '青铜军侯';
}

function respond(statusCode, body) {
  return {
    statusCode,
    headers: { 'Content-Type': 'application/json; charset=utf-8', ...CORS_HEADERS },
    body: typeof body === 'string' ? body : JSON.stringify(body),
    isBase64Encoded: false,
  };
}

function normalizePath(p) {
  let s = String(p || '/');
  if (!s.startsWith('/')) s = `/${s}`;
  const prefix = `${GAME_KEY}-api`;
  const esc = prefix.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  s = s.replace(new RegExp(`^/(?:${esc})(?=/|$)`), '');
  if (!s) s = '/';
  if (s.length > 1 && s.endsWith('/')) s = s.slice(0, -1);
  return s;
}

function parseEvent(event) {
  event = event || {};
  const headers = {};
  for (const k of Object.keys(event.headers || {})) headers[k.toLowerCase()] = event.headers[k];
  const method = String(event.httpMethod || event.requestContext?.http?.method || 'GET').toUpperCase();
  const p = normalizePath(event.path || event.rawPath || '/');
  let body = {};
  if (event.body) {
    try {
      const raw = event.isBase64Encoded ? Buffer.from(event.body, 'base64').toString('utf8') : String(event.body);
      body = raw ? JSON.parse(raw) : {};
    } catch (_) {
      body = {};
    }
  }
  return { method, path: p, body, headers };
}

function httpError(status, code, message, data) {
  const err = new Error(message || code);
  err.status = status;
  err.code = code;
  if (data !== undefined) err.data = data;
  return err;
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
  if (localSecret) return verifyLocalHs256(token, localSecret);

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
  if (gk && gk !== GAME_KEY) throw httpError(401, 'BAD_GAME_KEY', `game_key=${gk} 与 ${GAME_KEY} 不匹配`);
  const userId = p.sub || p.user_id || data.user_id || '';
  if (!userId || !userId.includes(':')) throw httpError(401, 'BAD_TOKEN', 'verify 未返回合法 user_id');
  const user = { userId, platform: p.platform || data.platform || userId.split(':')[0] };
  const tokenExpMs = typeof p.exp === 'number' ? p.exp * 1000 : now + 300000;
  verifyCache.set(cacheKey, { user, expMs: Math.min(tokenExpMs, now + 300000) });
  if (verifyCache.size > 500) verifyCache.clear();
  return user;
}

async function handleLiveOpsConfig() {
  const now = Date.now();
  if (liveopsCache.data && liveopsCache.expMs > now) {
    return { ...liveopsCache.data, serverUtcSec: Math.floor(now / 1000) };
  }
  let cfg = DEFAULT_LIVEOPS;
  let source = 'bundled_default';
  try {
    const res = await getDb().collection(COL_LIVEOPS).where({ key: 'active' }).limit(1).get();
    const doc = (res && Array.isArray(res.data) && res.data[0]) || null;
    if (doc && doc.config && typeof doc.config === 'object') {
      cfg = doc.config;
      source = 'cloudbase_db';
    }
  } catch (_) {}
  const payload = { ...cfg, source };
  liveopsCache = { data: payload, expMs: now + 60000 };
  return { ...payload, serverUtcSec: Math.floor(now / 1000) };
}

function parseSaveSnapshot(rawSave) {
  if (typeof rawSave !== 'string' || !rawSave) return null;
  try {
    const s = JSON.parse(rawSave);
    if (!s || typeof s !== 'object') return null;
    const owned = Array.isArray(s.OwnedCards) ? s.OwnedCards : [];
    let unlockedCards = 0;
    let sumCardLevels = 0;
    for (const c of owned) {
      if (c && c.Unlocked) {
        unlockedCards++;
        sumCardLevels += Math.max(1, Number(c.Level || 1));
      }
    }
    return {
      stage: Math.max(0, Number(s.HighestCampaignStage || 0)),
      endlessFloor: Math.max(0, Number(s.EndlessFloor || 0)),
      tiles: Math.max(0, Number(s.TerritoryTilesUnlocked || 0)),
      royalRank: Math.max(0, Number(s.RoyalExpansionRank || 0)),
      militaryRank: Math.max(0, Number(s.MilitaryRank || 0)),
      matchesWon: Math.max(0, Number(s.MatchesWon || 0)),
      totalBattles: Math.max(0, Number(s.TotalBattles || 0)),
      loginDays: Math.max(1, Number(s.LoginDays || 1)),
      gachaPulls: Math.max(0, Number(s.GachaPullCount || 0)),
      seasonPassExp: Math.max(0, Number(s.SeasonPassExp || 0)),
      unlockedCards,
      sumCardLevels,
    };
  } catch (_) {
    return null;
  }
}

function detectProgressRegression(existingPayload, incomingPayload) {
  const prev = parseSaveSnapshot(existingPayload && existingPayload.save);
  const next = parseSaveSnapshot(incomingPayload && incomingPayload.save);
  if (!prev || !next) return null;

  const hasSubstantialPrev =
    prev.stage >= 2 ||
    prev.tiles >= 2 ||
    prev.totalBattles >= 2 ||
    prev.militaryRank >= 1 ||
    prev.sumCardLevels >= 12;
  if (!hasSubstantialPrev) return null;

  if (next.stage < prev.stage) {
    return `HighestCampaignStage 回退(${prev.stage} -> ${next.stage})`;
  }
  if (next.tiles < prev.tiles) {
    return `TerritoryTilesUnlocked 回退(${prev.tiles} -> ${next.tiles})`;
  }
  if (next.militaryRank < prev.militaryRank) {
    return `MilitaryRank 回退(${prev.militaryRank} -> ${next.militaryRank})`;
  }
  if (next.royalRank < prev.royalRank) {
    return `RoyalExpansionRank 回退(${prev.royalRank} -> ${next.royalRank})`;
  }
  if (next.totalBattles + 1 < prev.totalBattles) {
    return `TotalBattles 回退(${prev.totalBattles} -> ${next.totalBattles})`;
  }
  if (next.sumCardLevels + 2 < prev.sumCardLevels) {
    return `CardLevels 总和回退(${prev.sumCardLevels} -> ${next.sumCardLevels})`;
  }
  return null;
}

async function maybeWriteSnapshot(userId, platform, existingDoc, reason, forceSnapshot = false) {
  if (!existingDoc || existingDoc.wiped || !existingDoc.payload || !existingDoc.payload.save) return false;
  const now = Date.now();
  const lastSnap = Number(existingDoc.lastSnapshotAt || 0);
  if (!forceSnapshot && lastSnap > 0 && now - lastSnap < SNAPSHOT_INTERVAL_MS) return false;
  try {
    const snap = parseSaveSnapshot(existingDoc.payload.save);
    await getDb().collection(COL_SAVE_HISTORY).add({
      userId,
      platform: existingDoc.platform || platform,
      reason: String(reason || 'rolling_6h'),
      schemaVersion: existingDoc.schemaVersion || 0,
      updatedAt: Number(existingDoc.updatedAt || 0),
      wipeEpoch: Number(existingDoc.wipeEpoch || 0),
      summary: snap || {},
      payload: existingDoc.payload,
      createdAt: now,
    });
    return true;
  } catch (err) {
    console.warn(`[${GAME_KEY}-api] snapshot skipped (${reason}):`, err && err.message ? err.message : err);
    return false;
  }
}

function validateSaveAntiCheat(rawSave) {
  if (typeof rawSave !== 'string' || !rawSave) return;
  try {
    const s = JSON.parse(rawSave);
    if (!s || typeof s !== 'object') return;
    if (Number(s.Coins || 0) > 200000000 || Number(s.Wood || 0) > 50000000 || Number(s.Jade || 0) > 5000000) {
      throw httpError(400, 'SANITY_BOUNDS', '存档资源超出服务端合法上限');
    }
  } catch (e) {
    if (e && e.status) throw e;
  }
}

async function handleSavePull(req) {
  const { userId, platform } = await requireUser(req);
  const col = getDb().collection(COL_SAVES);
  const res = await col.where({ userId }).limit(1).get();
  const doc = (res && Array.isArray(res.data) && res.data[0]) || null;
  if (!doc) {
    return { userId, platform, exists: false, wiped: false, wipeEpoch: 0, schemaVersion: 0, updatedAt: 0, payload: {}, payloadKeys: [] };
  }
  const wipeEpoch = Number(doc.wipeEpoch || 0);
  const wiped = Boolean(doc.wiped);
  const payload = doc.payload || {};
  const payloadKeys = Array.isArray(doc.payloadKeys) ? doc.payloadKeys : Object.keys(payload);
  const hasPayload = !wiped && payloadKeys.length > 0 && Boolean(payload.save);
  return {
    userId,
    platform,
    exists: hasPayload,
    wiped,
    wipeEpoch,
    wipedAt: Number(doc.wipedAt || 0),
    schemaVersion: doc.schemaVersion || 0,
    updatedAt: doc.updatedAt || 0,
    payload: hasPayload ? payload : {},
    payloadKeys: hasPayload ? payloadKeys : [],
    clientFingerprint: doc.clientFingerprint || '',
  };
}

async function handleSavePush(req) {
  const { userId, platform } = await requireUser(req);
  const body = req.body || {};
  const schemaVersion = Number(body.schemaVersion);
  const updatedAt = Number(body.updatedAt);
  const baseRemoteUpdatedAt = Number(body.baseRemoteUpdatedAt || 0);
  const clientWipeEpoch = Number(body.wipeEpoch || 0);
  const payload = body.payload;
  const clientFingerprint = String(body.clientFingerprint || '').slice(0, 200);

  if (!Number.isFinite(schemaVersion) || schemaVersion <= 0) throw httpError(400, 'BAD_SCHEMA', 'schemaVersion 非法');
  if (!Number.isFinite(updatedAt) || updatedAt <= 0) throw httpError(400, 'BAD_UPDATED_AT', 'updatedAt 非法');
  if (!payload || typeof payload !== 'object' || Array.isArray(payload)) throw httpError(400, 'BAD_PAYLOAD', 'payload 必须是 object');

  const size = Buffer.byteLength(JSON.stringify(payload), 'utf8');
  if (size > MAX_SAVE_BYTES) throw httpError(413, 'PAYLOAD_TOO_LARGE', `payload 超限: ${size}B`);
  if (payload.save) validateSaveAntiCheat(payload.save);

  const col = getDb().collection(COL_SAVES);
  const existingRes = await col.where({ userId }).limit(1).get();
  const existing = (existingRes && Array.isArray(existingRes.data) && existingRes.data[0]) || null;
  const forceOverwrite = Boolean(body.forceOverwrite || body.forceWipe);
  const serverWipeEpoch = existing ? Number(existing.wipeEpoch || 0) : 0;

  if (existing && !forceOverwrite && clientWipeEpoch < serverWipeEpoch) {
    const remotePayload = existing.wiped ? {} : (existing.payload || {});
    throw httpError(409, 'WIPED_BY_OTHER_CLIENT', `跨端清档拦截(server=${serverWipeEpoch} > client=${clientWipeEpoch})`, {
      wipeEpoch: serverWipeEpoch,
      wiped: Boolean(existing.wiped),
      wipedAt: Number(existing.wipedAt || 0),
      remote: {
        schemaVersion: existing.schemaVersion || 0,
        updatedAt: Number(existing.updatedAt || 0),
        wipeEpoch: serverWipeEpoch,
        wiped: Boolean(existing.wiped),
        payload: remotePayload,
        payloadKeys: Object.keys(remotePayload),
      },
    });
  }

  if (existing && !forceOverwrite) {
    const prevUpdatedAt = Number(existing.updatedAt) || 0;
    if (!existing.wiped && (updatedAt < prevUpdatedAt || baseRemoteUpdatedAt < prevUpdatedAt)) {
      throw httpError(409, 'STALE_UPDATE', `服务端已有更新版本 remote=${prevUpdatedAt} > local=${updatedAt}`, {
        reason: 'TIMESTAMP_STALE',
        wipeEpoch: serverWipeEpoch,
        remote: {
          schemaVersion: existing.schemaVersion || 0,
          updatedAt: prevUpdatedAt,
          wipeEpoch: serverWipeEpoch,
          wiped: false,
          payload: existing.payload || {},
          payloadKeys: Array.isArray(existing.payloadKeys) ? existing.payloadKeys : Object.keys(existing.payload || {}),
        },
      });
    }
    // 四层防回档铁律 #3：服务端单调进度防回退熔断（复用 409 STALE_UPDATE + reason:'PROGRESS_REGRESSION' 让线上旧端亦可自动自愈）
    if (!existing.wiped) {
      const regression = detectProgressRegression(existing.payload, payload);
      if (regression) {
        throw httpError(409, 'STALE_UPDATE', `拒绝异常进度回退覆写: ${regression}`, {
          reason: 'PROGRESS_REGRESSION',
          detail: regression,
          wipeEpoch: serverWipeEpoch,
          remote: {
            schemaVersion: existing.schemaVersion || 0,
            updatedAt: prevUpdatedAt,
            wipeEpoch: serverWipeEpoch,
            wiped: false,
            payload: existing.payload || {},
            payloadKeys: Array.isArray(existing.payloadKeys) ? existing.payloadKeys : Object.keys(existing.payload || {}),
          },
        });
      }
    }
  }

  const nextWipeEpoch = forceOverwrite ? Math.max(serverWipeEpoch + 1, clientWipeEpoch) : Math.max(serverWipeEpoch, clientWipeEpoch);
  const mergedPayload = (forceOverwrite || (existing && existing.wiped))
    ? { ...payload }
    : { ...(existing && existing.payload ? existing.payload : {}), ...payload };
  const now = Date.now();
  const prevSnap = existing ? parseSaveSnapshot(existing.payload && existing.payload.save) : null;
  const nextSnap = parseSaveSnapshot(mergedPayload && mergedPayload.save);
  const isMilestoneJump = Boolean(
    prevSnap && nextSnap && (
      nextSnap.stage - prevSnap.stage >= 5 ||
      nextSnap.tiles - prevSnap.tiles >= 10 ||
      nextSnap.militaryRank - prevSnap.militaryRank >= 3
    )
  );
  const snapWritten = existing
    ? await maybeWriteSnapshot(
        userId,
        platform,
        existing,
        forceOverwrite ? 'pre_force_overwrite' : isMilestoneJump ? 'milestone' : 'rolling_6h',
        forceOverwrite || isMilestoneJump
      )
    : false;
  const docData = {
    userId,
    platform,
    schemaVersion,
    updatedAt,
    baseRemoteUpdatedAt,
    wipeEpoch: nextWipeEpoch,
    wiped: false,
    clientFingerprint,
    payload: mergedPayload,
    payloadKeys: Object.keys(mergedPayload),
    lastSnapshotAt: snapWritten ? now : Number((existing && existing.lastSnapshotAt) || 0),
    lastWriteAt: now,
  };
  if (existing && existing._id) {
    await col.doc(existing._id).update(docData);
    return { userId, updatedAt, wipeEpoch: nextWipeEpoch, savedAt: now, mode: 'update', sizeBytes: size, snapshotWritten: snapWritten };
  }
  const addRes = await col.add(docData);
  return { userId, updatedAt, wipeEpoch: nextWipeEpoch, savedAt: now, mode: 'insert', sizeBytes: size, _id: addRes && (addRes.id || addRes._id) };
}

async function handleSaveWipe(req) {
  const { userId, platform } = await requireUser(req);
  const body = req.body || {};
  const freshSave = typeof body.freshSave === 'string' && body.freshSave.length > 0 ? body.freshSave : '';
  const schemaVersion = Number(body.schemaVersion) > 0 ? Number(body.schemaVersion) : 4;
  const clientFingerprint = String(body.clientFingerprint || '').slice(0, 200);

  const col = getDb().collection(COL_SAVES);
  const existingRes = await col.where({ userId }).limit(10).get();
  const docs = (existingRes && Array.isArray(existingRes.data)) ? existingRes.data : [];
  if (docs[0]) {
    await maybeWriteSnapshot(userId, platform, docs[0], 'pre_wipe', true);
  }
  let maxEpoch = 0;
  for (const d of docs) {
    const ep = Number(d.wipeEpoch || 0);
    if (ep > maxEpoch) maxEpoch = ep;
  }
  const nextEpoch = maxEpoch + 1;
  const now = Date.now();
  const hasFresh = Boolean(freshSave);
  const freshPayload = hasFresh ? { save: freshSave } : {};

  if (docs.length > 1) {
    for (let i = 1; i < docs.length; i++) {
      if (docs[i] && docs[i]._id) await col.doc(docs[i]._id).remove();
    }
  }
  const tombstone = {
    userId,
    platform,
    schemaVersion,
    updatedAt: now,
    baseRemoteUpdatedAt: now,
    wipeEpoch: nextEpoch,
    wiped: !hasFresh,
    wipedAt: now,
    clientFingerprint,
    payload: freshPayload,
    payloadKeys: hasFresh ? ['save'] : [],
    lastWriteAt: now,
  };
  if (docs[0] && docs[0]._id) await col.doc(docs[0]._id).set(tombstone);
  else await col.add(tombstone);

  // 同步清理 pvp profile 防止旧段位残留
  try {
    const pRes = await getDb().collection(COL_PROFILES).where({ uid: userId }).limit(5).get();
    if (pRes && Array.isArray(pRes.data)) {
      for (const pd of pRes.data) {
        if (pd && pd._id) await getDb().collection(COL_PROFILES).doc(pd._id).remove();
      }
    }
  } catch (_) {}

  return { userId, platform, wiped: true, wipeEpoch: nextEpoch, updatedAt: now, deletedCount: docs.length, wipedAt: now };
}

function sanitizeNick(nick, uid) {
  const s = String(nick || '').trim().slice(0, 14);
  if (s) return s;
  const tail = String(uid || '0000').slice(-4).toUpperCase();
  return `主公${tail}`;
}

async function getOrCreateProfile(uid, nickName) {
  const db = getDb();
  const col = db.collection(COL_PROFILES);
  const res = await col.where({ uid }).limit(1).get();
  const existing = res.data && res.data[0];
  if (existing) {
    if (nickName && nickName.trim() && existing.nickName !== nickName.trim()) {
      await col.doc(existing._id).update({ nickName: sanitizeNick(nickName, uid), updatedAt: Date.now() });
      existing.nickName = sanitizeNick(nickName, uid);
    }
    return {
      uid: existing.uid,
      nickName: existing.nickName,
      trophies: Number(existing.trophies || 1000),
      rankName: rankNameFor(existing.trophies || 1000),
      wins: Number(existing.wins || 0),
      losses: Number(existing.losses || 0),
      power: Number(existing.power || 1200),
    };
  }
  const fresh = {
    uid,
    nickName: sanitizeNick(nickName, uid),
    trophies: 1000,
    wins: 0,
    losses: 0,
    power: 1200,
    createdAt: Date.now(),
    updatedAt: Date.now(),
  };
  await col.add(fresh);
  return { ...fresh, rankName: rankNameFor(fresh.trophies) };
}

async function fetchLeaderboard() {
  const db = getDb();
  let rows = [];
  try {
    const res = await db.collection(COL_PROFILES).orderBy('trophies', 'desc').limit(15).get();
    rows = (res.data || []).map((d) => ({
      uid: d.uid,
      nickName: d.nickName,
      trophies: Number(d.trophies || 1000),
      rankName: rankNameFor(d.trophies || 1000),
      wins: Number(d.wins || 0),
      losses: Number(d.losses || 0),
    }));
  } catch (_) {}

  const seen = new Set(rows.map((r) => r.uid));
  for (const r of CURATED_RIVALS) {
    if (!seen.has(r.uid)) {
      rows.push({
        uid: r.uid,
        nickName: r.nickName,
        trophies: r.trophies,
        rankName: rankNameFor(r.trophies),
        wins: r.wins,
        losses: r.losses,
      });
    }
  }
  rows.sort((a, b) => b.trophies - a.trophies);
  return rows.slice(0, 12);
}

async function pickOpponentForFallback(uid, trophies, mapVariant) {
  const db = getDb();
  try {
    const gRes = await db.collection(COL_GHOSTS).where({ mapVariant }).orderBy('createdAt', 'desc').limit(8).get();
    const candidates = (gRes.data || []).filter((g) => g.uid !== uid && Array.isArray(g.actions) && g.actions.length >= 3);
    if (candidates.length > 0) {
      const pick = candidates[Math.floor(Math.random() * candidates.length)];
      return {
        opponent: {
          uid: pick.uid,
          nickName: pick.nickName || '天梯高手',
          trophies: Number(pick.trophies || Math.max(920, trophies + Math.floor(Math.random() * 60 - 30))),
          rankName: rankNameFor(pick.trophies || trophies),
          power: Number(pick.power || 1520),
          isGhost: true,
        },
        ghostActions: pick.actions.slice(0, 40),
      };
    }
  } catch (_) {}

  // 按玩家杯数挑最接近的中等难度天梯对手
  let best = CURATED_RIVALS[0];
  let bestDiff = 999999;
  for (const r of CURATED_RIVALS) {
    const d = Math.abs(r.trophies - trophies) + Math.random() * 140;
    if (d < bestDiff) {
      bestDiff = d;
      best = r;
    }
  }
  return {
    opponent: {
      uid: best.uid,
      nickName: best.nickName,
      trophies: best.trophies,
      rankName: rankNameFor(best.trophies),
      power: best.power,
      isGhost: false,
    },
    ghostActions: [],
  };
}

async function handleHealth() {
  const db = getDb();
  let waitingRooms = 0;
  try {
    const now = Date.now();
    const res = await db.collection(COL_ROOMS).where({ status: 'waiting' }).limit(20).get();
    waitingRooms = (res.data || []).filter((r) => now - Number(r.createdAt || 0) < 30000).length;
  } catch (_) {}
  return {
    ok: true,
    game: GAME_KEY,
    service: 'sanguozc-liveops-v2',
    apiVersion: '2.0.0',
    features: ['save', 'save-anti-regression', 'save-history', 'liveops-v2', 'pvp', 'season-leaderboard'],
    serverUtcMs: Date.now(),
    waitingRooms,
  };
}

async function handleSeasonLeaderboard(body) {
  const rows = await fetchLeaderboard();
  const cfg = await handleLiveOpsConfig();
  const season = cfg.season || { seasonId: 'S1_CHIBI_2026', title: 'S1 · 赤壁烽火' };
  const limit = Math.max(1, Math.min(20, Number((body && body.limit) || 20)));
  return {
    ok: true,
    seasonId: season.seasonId || 'S1_CHIBI_2026',
    seasonTitle: season.title || 'S1 · 赤壁烽火',
    bracketSize: 20,
    rows: rows.slice(0, limit),
    serverUtcSec: Math.floor(Date.now() / 1000),
  };
}

async function handleProfile(body) {
  const uid = String(body.uid || '').trim();
  if (!uid) return { ok: false, error: 'missing_uid' };
  const profile = await getOrCreateProfile(uid, body.nickName);
  const leaderboard = await fetchLeaderboard();
  return { ok: true, profile, leaderboard, serverUtcMs: Date.now() };
}

async function handleMatchmake(body) {
  const db = getDb();
  const uid = String(body.uid || '').trim();
  if (!uid) return { ok: false, error: 'missing_uid' };
  const profile = await getOrCreateProfile(uid, body.nickName);
  const mode = body.mode === 'friend' ? 'friend' : 'quick';
  const roomCodeReq = String(body.roomCode || '').trim().toUpperCase();
  const mapVariant = Number.isInteger(body.mapVariant) ? Math.max(0, Math.min(2, body.mapVariant)) : 0;
  const now = Date.now();
  const rooms = db.collection(COL_ROOMS);

  if (mode === 'friend' && roomCodeReq) {
    const foundRes = await rooms.where({ status: 'waiting', mode: 'friend', roomCode: roomCodeReq }).limit(1).get();
    const open = foundRes.data && foundRes.data[0];
    if (!open || now - Number(open.createdAt || 0) > 180000) {
      return { ok: false, error: 'room_not_found', message: '未找到该好友房间号或已过期' };
    }
    if (open.hostUid === uid) {
      return { ok: true, matched: false, roomId: open.roomId, roomCode: open.roomCode, role: 'host', mapVariant: open.mapVariant };
    }
    await rooms.doc(open._id).update({
      status: 'playing',
      isLivePeer: true,
      guestUid: uid,
      guestNick: profile.nickName,
      guestTrophies: profile.trophies,
      guestPower: profile.power,
      startedAt: now,
      guestHeartbeatMs: now,
    });
    return {
      ok: true,
      matched: true,
      isLivePeer: true,
      roomId: open.roomId,
      roomCode: open.roomCode,
      role: 'guest',
      seed: open.seed,
      mapVariant: open.mapVariant,
      opponent: {
        uid: open.hostUid,
        nickName: open.hostNick,
        trophies: open.hostTrophies,
        rankName: rankNameFor(open.hostTrophies),
        power: open.hostPower,
        isGhost: false,
      },
      ghostActions: [],
    };
  }

  if (mode === 'quick') {
    const qRes = await rooms.where({ status: 'waiting', mode: 'quick' }).orderBy('createdAt', 'desc').limit(10).get();
    const fresh = (qRes.data || []).find((r) => r.hostUid !== uid && now - Number(r.createdAt || 0) < 12000);
    if (fresh) {
      await rooms.doc(fresh._id).update({
        status: 'playing',
        isLivePeer: true,
        guestUid: uid,
        guestNick: profile.nickName,
        guestTrophies: profile.trophies,
        guestPower: profile.power,
        startedAt: now,
        guestHeartbeatMs: now,
      });
      return {
        ok: true,
        matched: true,
        isLivePeer: true,
        roomId: fresh.roomId,
        roomCode: '',
        role: 'guest',
        seed: fresh.seed,
        mapVariant: fresh.mapVariant,
        opponent: {
          uid: fresh.hostUid,
          nickName: fresh.hostNick,
          trophies: fresh.hostTrophies,
          rankName: rankNameFor(fresh.hostTrophies),
          power: fresh.hostPower,
          isGhost: false,
        },
        ghostActions: [],
      };
    }
  }

  const roomId = `rm_${crypto.randomBytes(6).toString('hex')}`;
  const roomCode = mode === 'friend' ? String(1000 + Math.floor(Math.random() * 9000)) : '';
  const seed = Math.floor(100000 + Math.random() * 899999);
  await rooms.add({
    roomId,
    roomCode,
    mode,
    status: 'waiting',
    isLivePeer: false,
    seed,
    mapVariant,
    hostUid: uid,
    hostNick: profile.nickName,
    hostTrophies: profile.trophies,
    hostPower: profile.power,
    guestUid: '',
    guestNick: '',
    guestTrophies: 0,
    guestPower: 0,
    hostActions: [],
    guestActions: [],
    hostHeartbeatMs: now,
    guestHeartbeatMs: 0,
    createdAt: now,
    startedAt: 0,
  });

  return {
    ok: true,
    matched: false,
    roomId,
    roomCode,
    role: 'host',
    seed,
    mapVariant,
    waitMs: mode === 'friend' ? 120000 : 3200,
  };
}

async function handleMatchmakePoll(body) {
  const db = getDb();
  const roomId = String(body.roomId || '').trim();
  const uid = String(body.uid || '').trim();
  const forceFallback = Boolean(body.forceFallback);
  if (!roomId || !uid) return { ok: false, error: 'missing_params' };

  const rooms = db.collection(COL_ROOMS);
  const res = await rooms.where({ roomId }).limit(1).get();
  const room = res.data && res.data[0];
  if (!room) return { ok: false, error: 'room_not_found' };

  const now = Date.now();
  if (room.status === 'playing' && room.isLivePeer && room.guestUid) {
    return {
      ok: true,
      matched: true,
      isLivePeer: true,
      roomId: room.roomId,
      roomCode: room.roomCode || '',
      role: 'host',
      seed: room.seed,
      mapVariant: room.mapVariant,
      opponent: {
        uid: room.guestUid,
        nickName: room.guestNick,
        trophies: room.guestTrophies,
        rankName: rankNameFor(room.guestTrophies),
        power: room.guestPower,
        isGhost: false,
      },
      ghostActions: [],
    };
  }

  if (forceFallback && room.mode === 'quick') {
    const picked = await pickOpponentForFallback(uid, room.hostTrophies || 1000, room.mapVariant || 0);
    await rooms.doc(room._id).update({
      status: 'playing',
      isLivePeer: false,
      guestUid: picked.opponent.uid,
      guestNick: picked.opponent.nickName,
      guestTrophies: picked.opponent.trophies,
      guestPower: picked.opponent.power,
      startedAt: now,
    });
    return {
      ok: true,
      matched: true,
      isLivePeer: false,
      roomId: room.roomId,
      roomCode: '',
      role: 'host',
      seed: room.seed,
      mapVariant: room.mapVariant,
      opponent: picked.opponent,
      ghostActions: picked.ghostActions,
    };
  }

  await rooms.doc(room._id).update({ hostHeartbeatMs: now });
  return { ok: true, matched: false, roomId: room.roomId, roomCode: room.roomCode || '' };
}

async function handleRoomSync(body) {
  const db = getDb();
  const roomId = String(body.roomId || '').trim();
  const role = body.role === 'guest' ? 'guest' : 'host';
  const lastPeerSeq = Number(body.lastPeerSeq || 0);
  const newActions = Array.isArray(body.newActions) ? body.newActions.slice(0, 20) : [];
  if (!roomId) return { ok: false, error: 'missing_room_id' };

  const rooms = db.collection(COL_ROOMS);
  const res = await rooms.where({ roomId }).limit(1).get();
  const room = res.data && res.data[0];
  if (!room) return { ok: false, error: 'room_not_found' };

  const now = Date.now();
  const myField = role === 'host' ? 'hostActions' : 'guestActions';
  const peerField = role === 'host' ? 'guestActions' : 'hostActions';
  const myHbField = role === 'host' ? 'hostHeartbeatMs' : 'guestHeartbeatMs';
  const peerHbField = role === 'host' ? 'guestHeartbeatMs' : 'hostHeartbeatMs';

  const curMy = Array.isArray(room[myField]) ? room[myField] : [];
  const seenSeq = new Set(curMy.map((a) => Number(a.seq)));
  let appended = false;
  for (const a of newActions) {
    const seq = Number(a.seq || 0);
    if (seq > 0 && !seenSeq.has(seq)) {
      curMy.push({
        seq,
        tick: Number(a.tick || 0),
        kind: String(a.kind || ''),
        q: Number(a.q || 0),
        r: Number(a.r || 0),
        q2: Number(a.q2 || 0),
        r2: Number(a.r2 || 0),
        idx: Number(a.idx || 0),
      });
      seenSeq.add(seq);
      appended = true;
    }
  }

  const updateDoc = { [myHbField]: now };
  if (appended) updateDoc[myField] = curMy.slice(-200);
  await rooms.doc(room._id).update(updateDoc);

  const peerAll = Array.isArray(room[peerField]) ? room[peerField] : [];
  const peerActions = peerAll.filter((a) => Number(a.seq || 0) > lastPeerSeq);
  const peerHb = Number(room[peerHbField] || 0);
  const peerConnected = Boolean(room.isLivePeer) && peerHb > 0 && now - peerHb < 10000;

  return {
    ok: true,
    status: room.status,
    isLivePeer: Boolean(room.isLivePeer),
    peerConnected,
    peerActions,
    serverUtcMs: now,
  };
}

async function handleResult(body) {
  const db = getDb();
  const uid = String(body.uid || '').trim();
  const won = Boolean(body.won);
  if (!uid) return { ok: false, error: 'missing_uid' };

  const col = db.collection(COL_PROFILES);
  const profile = await getOrCreateProfile(uid, body.nickName);
  const delta = won ? 28 : profile.trophies <= 860 ? -6 : -16;
  const nextTrophies = Math.max(0, profile.trophies + delta);
  const nextWins = profile.wins + (won ? 1 : 0);
  const nextLosses = profile.losses + (won ? 0 : 1);
  const nextPower = Math.max(profile.power, 1200 + nextWins * 35);

  const pRes = await col.where({ uid }).limit(1).get();
  if (pRes.data && pRes.data[0]) {
    await col.doc(pRes.data[0]._id).update({
      trophies: nextTrophies,
      wins: nextWins,
      losses: nextLosses,
      power: nextPower,
      updatedAt: Date.now(),
    });
  }

  if (body.roomId) {
    try {
      const rRes = await db.collection(COL_ROOMS).where({ roomId: String(body.roomId) }).limit(1).get();
      if (rRes.data && rRes.data[0]) {
        await db.collection(COL_ROOMS).doc(rRes.data[0]._id).update({ status: 'finished', finishedAt: Date.now() });
      }
    } catch (_) {}
  }

  // 将真实玩家获胜对局操作序列写入镜像池，让后续天梯对手具备真实人类策略运营！
  if (won && Array.isArray(body.recordedActions) && body.recordedActions.length >= 4) {
    try {
      await db.collection(COL_GHOSTS).add({
        uid,
        nickName: profile.nickName,
        trophies: nextTrophies,
        power: nextPower,
        mapVariant: Number(body.mapVariant || 0),
        actions: body.recordedActions.slice(0, 40),
        createdAt: Date.now(),
      });
    } catch (_) {}
  }

  const leaderboard = await fetchLeaderboard();
  return {
    ok: true,
    trophyDelta: delta,
    profile: {
      uid,
      nickName: profile.nickName,
      trophies: nextTrophies,
      rankName: rankNameFor(nextTrophies),
      wins: nextWins,
      losses: nextLosses,
      power: nextPower,
    },
    leaderboard,
  };
}

exports.main = async (event) => {
  const req = parseEvent(event);
  const { method, path: reqPath, body } = req;
  if (method === 'OPTIONS') return respond(204, '');
  try {
    if (reqPath === '/' || reqPath === '/health') return respond(200, await handleHealth());
    if ((method === 'GET' || method === 'POST') && reqPath === '/liveops/config') return respond(200, { ok: true, data: await handleLiveOpsConfig() });
    if ((method === 'GET' || method === 'POST') && reqPath === '/leaderboard/season') return respond(200, { ok: true, data: await handleSeasonLeaderboard(body) });
    if (method === 'POST' && reqPath === '/save/pull') return respond(200, { ok: true, data: await handleSavePull(req) });
    if (method === 'POST' && reqPath === '/save/push') return respond(200, { ok: true, data: await handleSavePush(req) });
    if (method === 'POST' && reqPath === '/save/wipe') return respond(200, { ok: true, data: await handleSaveWipe(req) });
    if (method === 'POST' && reqPath === '/pvp/profile') return respond(200, await handleProfile(body));
    if (method === 'POST' && reqPath === '/pvp/matchmake') return respond(200, await handleMatchmake(body));
    if (method === 'POST' && reqPath === '/pvp/matchmake/poll') return respond(200, await handleMatchmakePoll(body));
    if (method === 'POST' && reqPath === '/pvp/room/sync') return respond(200, await handleRoomSync(body));
    if (method === 'POST' && reqPath === '/pvp/result') return respond(200, await handleResult(body));
    return respond(404, { ok: false, code: 'NOT_FOUND', error: 'not_found', path: reqPath });
  } catch (err) {
    const status = Number(err && err.status) || 500;
    const code = (err && err.code) || 'INTERNAL';
    const message = (err && err.message) || String(err);
    if (status >= 500) console.error('[sanguozc-api] error:', code, message);
    const out = { ok: false, code, error: message };
    if (err && err.data !== undefined) out.data = err.data;
    return respond(status, out);
  }
};
