using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.Networking;

namespace SanGuo.Platform
{
    [Serializable]
    public sealed class PvpProfileDto
    {
        public string uid = "";
        public string nickName = "蜀汉主公";
        public int trophies = 1000;
        public string rankName = "白银校尉";
        public int wins;
        public int losses;
        public int power = 1200;
    }

    [Serializable]
    public sealed class PvpLeaderboardEntry
    {
        public string uid = "";
        public string nickName = "";
        public int trophies;
        public string rankName = "";
        public int wins;
        public int losses;
    }

    [Serializable]
    public sealed class PvpProfileResp
    {
        public bool ok;
        public PvpProfileDto profile;
        public PvpLeaderboardEntry[] leaderboard;
    }

    [Serializable]
    public sealed class PvpMatchResp
    {
        public bool ok;
        public bool matched;
        public bool isLivePeer;
        public string roomId = "";
        public string roomCode = "";
        public string role = "host";
        public int seed = 20261207;
        public int mapVariant;
        public string error = "";
        public string message = "";
        public PvpOpponentInfo opponent;
        public PvpNetAction[] ghostActions;
    }

    [Serializable]
    public sealed class PvpSyncReq
    {
        public string roomId = "";
        public string uid = "";
        public string role = "host";
        public int lastPeerSeq;
        public PvpNetAction[] newActions;
    }

    [Serializable]
    public sealed class PvpSyncResp
    {
        public bool ok;
        public string status = "";
        public bool isLivePeer;
        public bool peerConnected;
        public PvpNetAction[] peerActions;
    }

    [Serializable]
    public sealed class PvpResultReq
    {
        public string roomId = "";
        public string uid = "";
        public string nickName = "";
        public bool won;
        public int mapVariant;
        public int playerTiles;
        public int enemyTiles;
        public int merges;
        public float durationSec;
        public PvpNetAction[] recordedActions;
    }

    [Serializable]
    public sealed class PvpResultResp
    {
        public bool ok;
        public int trophyDelta;
        public PvpProfileDto profile;
        public PvpLeaderboardEntry[] leaderboard;
    }

    /// <summary>
    /// 《三国占城令》CloudBase 联机对战网络客户端（兼容微信小游戏 WASM + macOS 桌面）：
    /// 直连已部署的 CloudBase 云函数 /sanguozc-api，实现真实联机匹配、好友房约战、实时帧指令中继与天梯战榜。
    /// </summary>
    public sealed class PvpNetworkClient : MonoBehaviour
    {
        public bool IsOnline { get; private set; }
        public int LastPingMs { get; private set; }
        public PvpProfileDto CachedProfile { get; private set; } = new PvpProfileDto();
        public List<PvpLeaderboardEntry> Leaderboard { get; } = new List<PvpLeaderboardEntry>();

        string PrimaryApi => CloudConfig.BaseUrl.TrimEnd('/') + CloudConfig.SavePrefix;
        string FallbackApi => CloudConfig.AltUrl.TrimEnd('/') + CloudConfig.SavePrefix;

        public void FetchProfile(string uid, string nickName, Action<bool> onDone = null)
        {
            string payload = $"{{\"uid\":\"{Esc(uid)}\",\"nickName\":\"{Esc(nickName)}\"}}";
            StartCoroutine(PostJson("/pvp/profile", payload, (ok, raw, ms) =>
            {
                if (ok && !string.IsNullOrEmpty(raw))
                {
                    var resp = JsonUtility.FromJson<PvpProfileResp>(raw);
                    if (resp != null && resp.ok)
                    {
                        IsOnline = true;
                        LastPingMs = ms;
                        if (resp.profile != null) CachedProfile = resp.profile;
                        if (resp.leaderboard != null)
                        {
                            Leaderboard.Clear();
                            Leaderboard.AddRange(resp.leaderboard);
                        }
                        onDone?.Invoke(true);
                        return;
                    }
                }
                EnsureFallbackLeaderboard();
                onDone?.Invoke(false);
            }));
        }

        public void StartMatchmake(string uid, string nickName, int mapVariant, string mode, string roomCode, Action<PvpMatchResp> onDone)
        {
            string payload = $"{{\"uid\":\"{Esc(uid)}\",\"nickName\":\"{Esc(nickName)}\",\"mapVariant\":{mapVariant},\"mode\":\"{Esc(mode)}\",\"roomCode\":\"{Esc(roomCode)}\"}}";
            StartCoroutine(PostJson("/pvp/matchmake", payload, (ok, raw, ms) =>
            {
                if (ok && !string.IsNullOrEmpty(raw))
                {
                    var resp = JsonUtility.FromJson<PvpMatchResp>(raw);
                    if (resp != null)
                    {
                        IsOnline = true;
                        LastPingMs = ms;
                        onDone?.Invoke(resp);
                        return;
                    }
                }
                // 网络异常时兜底离线中等难度天梯镜像，绝不卡死
                onDone?.Invoke(MakeOfflineFallbackMatch(mapVariant));
            }));
        }

        public void PollMatchmake(string roomId, string uid, bool forceFallback, Action<PvpMatchResp> onDone)
        {
            string payload = $"{{\"roomId\":\"{Esc(roomId)}\",\"uid\":\"{Esc(uid)}\",\"forceFallback\":{(forceFallback ? "true" : "false")}}}";
            StartCoroutine(PostJson("/pvp/matchmake/poll", payload, (ok, raw, ms) =>
            {
                if (ok && !string.IsNullOrEmpty(raw))
                {
                    var resp = JsonUtility.FromJson<PvpMatchResp>(raw);
                    if (resp != null && resp.ok)
                    {
                        IsOnline = true;
                        LastPingMs = ms;
                        onDone?.Invoke(resp);
                        return;
                    }
                }
                onDone?.Invoke(forceFallback ? MakeOfflineFallbackMatch(0) : new PvpMatchResp { ok = false, matched = false });
            }));
        }

        public void SyncRoom(string roomId, string uid, string role, int lastPeerSeq, List<PvpNetAction> newActions, Action<PvpSyncResp> onDone)
        {
            var req = new PvpSyncReq
            {
                roomId = roomId,
                uid = uid,
                role = role,
                lastPeerSeq = lastPeerSeq,
                newActions = newActions != null ? newActions.ToArray() : Array.Empty<PvpNetAction>()
            };
            StartCoroutine(PostJson("/pvp/room/sync", JsonUtility.ToJson(req), (ok, raw, ms) =>
            {
                if (ok && !string.IsNullOrEmpty(raw))
                {
                    LastPingMs = ms;
                    var resp = JsonUtility.FromJson<PvpSyncResp>(raw);
                    if (resp != null && resp.ok) { onDone?.Invoke(resp); return; }
                }
                onDone?.Invoke(null);
            }));
        }

        public void ReportResult(string roomId, string uid, string nickName, BattleSim sim, Action<PvpResultResp> onDone = null)
        {
            if (sim == null) return;
            var req = new PvpResultReq
            {
                roomId = roomId ?? "",
                uid = uid,
                nickName = nickName,
                won = sim.Winner == Faction.Player,
                mapVariant = sim.Stage.MapVariant,
                playerTiles = sim.PlayerTileCount,
                enemyTiles = sim.EnemyTileCount,
                merges = sim.MergeCountInMatch,
                durationSec = sim.ElapsedTime,
                recordedActions = sim.RecordedActions.ToArray()
            };
            StartCoroutine(PostJson("/pvp/result", JsonUtility.ToJson(req), (ok, raw, ms) =>
            {
                if (ok && !string.IsNullOrEmpty(raw))
                {
                    LastPingMs = ms;
                    var resp = JsonUtility.FromJson<PvpResultResp>(raw);
                    if (resp != null && resp.ok)
                    {
                        if (resp.profile != null) CachedProfile = resp.profile;
                        if (resp.leaderboard != null)
                        {
                            Leaderboard.Clear();
                            Leaderboard.AddRange(resp.leaderboard);
                        }
                        onDone?.Invoke(resp);
                        return;
                    }
                }
                onDone?.Invoke(null);
            }));
        }

        IEnumerator PostJson(string path, string jsonBody, Action<bool, string, int> callback)
        {
            string url = PrimaryApi + path;
            float t0 = Time.realtimeSinceStartup;
            using (var req = MakePost(url, jsonBody))
            {
                yield return req.SendWebRequest();
                int ms = Mathf.Clamp(Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f), 12, 999);
                if (req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300)
                {
                    callback?.Invoke(true, req.downloadHandler.text, ms);
                    yield break;
                }
            }
            // 双域容灾自动切备用 CloudBase 域名
            string altUrl = FallbackApi + path;
            float t1 = Time.realtimeSinceStartup;
            using (var req2 = MakePost(altUrl, jsonBody))
            {
                yield return req2.SendWebRequest();
                int ms2 = Mathf.Clamp(Mathf.RoundToInt((Time.realtimeSinceStartup - t1) * 1000f), 12, 999);
                bool ok2 = req2.result == UnityWebRequest.Result.Success && req2.responseCode >= 200 && req2.responseCode < 300;
                callback?.Invoke(ok2, ok2 ? req2.downloadHandler.text : "", ms2);
            }
        }

        static UnityWebRequest MakePost(string url, string json)
        {
            var req = new UnityWebRequest(url, "POST");
            byte[] data = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(data);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 5;
            return req;
        }

        static PvpMatchResp MakeOfflineFallbackMatch(int mapVariant)
        {
            return new PvpMatchResp
            {
                ok = true,
                matched = true,
                isLivePeer = false,
                roomId = "local_" + Environment.TickCount,
                role = "host",
                seed = Environment.TickCount & 0x7FFFF,
                mapVariant = mapVariant,
                opponent = new PvpOpponentInfo
                {
                    uid = "ladder_zhangliao",
                    nickName = "逍遥张辽",
                    trophies = 1045,
                    rankName = "白银校尉",
                    power = 1580,
                    isLivePeer = false,
                },
                ghostActions = Array.Empty<PvpNetAction>()
            };
        }

        void EnsureFallbackLeaderboard()
        {
            if (Leaderboard.Count > 0) return;
            Leaderboard.Add(new PvpLeaderboardEntry { uid = "ladder_lvbu", nickName = "飞将奉先", trophies = 1620, rankName = "铂金大将", wins = 67, losses = 21 });
            Leaderboard.Add(new PvpLeaderboardEntry { uid = "ladder_simayi", nickName = "冢虎仲达", trophies = 1410, rankName = "铂金大将", wins = 51, losses = 19 });
            Leaderboard.Add(new PvpLeaderboardEntry { uid = "ladder_zhouyu", nickName = "江东公瑾", trophies = 1260, rankName = "黄金都督", wins = 38, losses = 14 });
            Leaderboard.Add(new PvpLeaderboardEntry { uid = "ladder_zhangliao", nickName = "逍遥张辽", trophies = 1050, rankName = "白银校尉", wins = 22, losses = 11 });
        }

        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
