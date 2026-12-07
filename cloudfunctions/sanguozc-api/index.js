'use strict';

const crypto = require('node:crypto');
const tcb = require('@cloudbase/node-sdk');

const GAME_KEY = (process.env.GAME_KEY || 'sanguozc').trim();
const COL_ROOMS = `${GAME_KEY}_pvp_rooms`;
const COL_PROFILES = `${GAME_KEY}_pvp_profiles`;
const COL_GHOSTS = `${GAME_KEY}_pvp_ghosts`;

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
  const method = String(event.httpMethod || event.requestContext?.http?.method || 'GET').toUpperCase();
  const path = normalizePath(event.path || event.rawPath || '/');
  let body = {};
  if (event.body) {
    try {
      const raw = event.isBase64Encoded ? Buffer.from(event.body, 'base64').toString('utf8') : String(event.body);
      body = raw ? JSON.parse(raw) : {};
    } catch (_) {
      body = {};
    }
  }
  return { method, path, body };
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
  return { ok: true, game: GAME_KEY, service: 'pvp-online-v1', serverUtcMs: Date.now(), waitingRooms };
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
  const { method, path, body } = parseEvent(event);
  if (method === 'OPTIONS') return respond(204, '');
  try {
    if (path === '/' || path === '/health') return respond(200, await handleHealth());
    if (method === 'POST' && path === '/pvp/profile') return respond(200, await handleProfile(body));
    if (method === 'POST' && path === '/pvp/matchmake') return respond(200, await handleMatchmake(body));
    if (method === 'POST' && path === '/pvp/matchmake/poll') return respond(200, await handleMatchmakePoll(body));
    if (method === 'POST' && path === '/pvp/room/sync') return respond(200, await handleRoomSync(body));
    if (method === 'POST' && path === '/pvp/result') return respond(200, await handleResult(body));
    return respond(404, { ok: false, error: 'not_found', path });
  } catch (err) {
    console.error('[sanguozc-api] error:', err);
    return respond(500, { ok: false, error: 'internal_error', message: String(err && err.message ? err.message : err) });
  }
};
