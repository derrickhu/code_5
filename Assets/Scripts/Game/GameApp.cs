using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v0.2.0 联机对战 + 真实兵团动画运行时入口：
    /// - 接入 CloudBase 实时联机后端 /sanguozc-api（快速匹配 / 好友房约战 / 实时帧指令中继 / 天梯战榜）；
    /// - 1:1 复刻《占城大师》金币成长曲线与中等难度对战节奏；
    /// - 支持 -audit-shots <dir> [-capsule] 自动化双分辨率 8 态实机 GPU 截图验收。
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        enum ScreenState { Splash, Title, Matchmaking, Battle }

        ScreenState _state = ScreenState.Splash;
        PlayerProgress _progress;
        BattleSim _sim;
        DioramaBoardView _board;
        DioramaHudView _hud;
        AudioManager _audio;
        PvpNetworkClient _net;

        int _selectedStage;
        float _speedMult = 1f;
        float _splashTimer;
        bool _isAuditMode;

        // 实时联机房间状态
        string _activeRoomId = "";
        string _activeRole = "host";
        int _lastPeerSeq;
        bool _syncInFlight;
        float _syncTimer;
        Coroutine _matchmakeCo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (FindObjectOfType<GameApp>() != null) return;
            var go = new GameObject("SanGuoGameApp");
            DontDestroyOnLoad(go);
            go.AddComponent<GameApp>();
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            PlatformService.Boot();
            _progress = PlatformService.LoadProgress();
            if (_progress.SchemaVersion < 2)
            {
                _progress.SchemaVersion = 2;
                _progress.UnlockedStage = 2;
                if (_progress.Trophies <= 0) _progress.Trophies = 1000;
                if (string.IsNullOrEmpty(_progress.NickName)) _progress.NickName = "蜀汉主公";
                PlatformService.SaveProgress(_progress);
            }

            _net = gameObject.AddComponent<PvpNetworkClient>();
            Camera cam = PortraitViewport.Init(transform, 8.15f);
            _audio = AudioManager.Create(transform, _progress.BgmMuted, _progress.SfxMuted);

            var boardGo = new GameObject("DioramaBoardView");
            boardGo.transform.SetParent(transform, false);
            _board = boardGo.AddComponent<DioramaBoardView>();
            _board.Init(cam);

            var hudGo = new GameObject("DioramaHudView");
            hudGo.transform.SetParent(transform, false);
            _hud = hudGo.AddComponent<DioramaHudView>();
            _hud.Init(PortraitViewport.PhoneRoot, PortraitViewport.FloatLayer);
            BindHudEvents();

            _selectedStage = 0;
            _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress);
            _board.BindSim(_sim);

            string auditDir = GetArgValue("-audit-shots");
            if (!string.IsNullOrEmpty(auditDir))
            {
                _isAuditMode = true;
                if (HasArg("-capsule"))
                    PortraitViewport.SetSimulatedSafeInsets(74f, 38f);
                StartCoroutine(RunAuditCaptureRoutine(auditDir));
            }
            else
            {
                // 启动时静默同步云端联机段位与天梯战榜
                _net.FetchProfile(PlatformService.LocalUid, _progress.NickName, ok =>
                {
                    if (ok && _net.CachedProfile != null)
                    {
                        _progress.Trophies = _net.CachedProfile.trophies;
                        _progress.MatchesWon = Mathf.Max(_progress.MatchesWon, _net.CachedProfile.wins);
                        PlatformService.SaveProgress(_progress);
                        if (_state == ScreenState.Title)
                            _hud.RefreshTitleState(_progress, _net.IsOnline);
                    }
                });
                _state = ScreenState.Splash;
                _splashTimer = 0f;
                _hud.ShowSplash(0.15f);
            }
        }

        void BindHudEvents()
        {
            _hud.OnStartStage += idx =>
            {
                if (idx < 0)
                {
                    int previewIdx = -idx - 1;
                    _selectedStage = Mathf.Clamp(previewIdx, 0, GameDefs.Stages.Length - 1);
                    _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress);
                    _board.BindSim(_sim);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    return;
                }
                BeginOnlineMatchmake(idx, "quick", "");
            };

            _hud.OnOpenLeaderboard += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _net.FetchProfile(PlatformService.LocalUid, _progress.NickName, _ =>
                {
                    _hud.ShowLeaderboardModal(_net.Leaderboard, PlatformService.LocalUid);
                });
                _hud.ShowLeaderboardModal(_net.Leaderboard, PlatformService.LocalUid);
            };

            _hud.OnOpenFriendRoom += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowFriendRoomModal();
            };

            _hud.OnFriendRoomAction += code =>
            {
                _audio.Play("sfx_click", 0.75f);
                BeginOnlineMatchmake(_selectedStage, "friend", code ?? "");
            };

            _hud.OnCancelMatchmake += () =>
            {
                _audio.Play("sfx_click", 0.65f);
                if (_matchmakeCo != null) { StopCoroutine(_matchmakeCo); _matchmakeCo = null; }
                _state = ScreenState.Title;
                _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
            };

            _hud.OnUnlockTerritory += () =>
            {
                if (_progress.TryUnlockTerritoryTile())
                {
                    _audio.Play("sfx_epic_pull", 0.85f);
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowToastBanner($"领地拓土成功！全军攻血+{Mathf.RoundToInt((_progress.TerritoryAtkMultiplier - 1f) * 100f)}%");
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("木材不足，参与联机对战即可收获木材！");
                }
            };

            _hud.OnToggleSpeed += () =>
            {
                if (_sim != null && _sim.IsLivePeerPvp)
                {
                    _hud.ShowToastBanner("双人实时联机锁定 1.0× 同步节奏！");
                    return;
                }
                _speedMult = _speedMult > 1.2f ? 1f : 1.5f;
                _audio.Play("sfx_click", 0.7f);
            };

            _hud.OnToggleAudio += () =>
            {
                bool nextMute = !_audio.BgmMuted;
                _audio.SetBgmMuted(nextMute);
                _audio.SetSfxMuted(nextMute);
                _progress.BgmMuted = nextMute;
                _progress.SfxMuted = nextMute;
                PlatformService.SaveProgress(_progress);
            };

            _hud.OnCastUltimate += () =>
            {
                if (_sim != null && _sim.TryCastUltimate())
                {
                    _audio.DuckBgm(1.4f, 0.25f);
                    _audio.Play("sfx_ultimate_fire", 0.95f);
                    FlushSimEvents();
                }
            };

            _hud.OnClickMerge += (a, b) =>
            {
                if (_sim != null && _sim.TryMergeBarracks(a, b))
                {
                    _audio.DuckBgm(1.0f, 0.30f);
                    _audio.Play("sfx_merge_star", 0.95f);
                    FlushSimEvents();
                }
            };

            _hud.OnChooseStratagem += (idx, takeAll) =>
            {
                if (takeAll)
                {
                    PlatformService.ShowRewardedAd("stratagem_take_all", () =>
                    {
                        if (_sim.ChooseStratagem(0, true))
                        {
                            _audio.Play("sfx_epic_pull", 0.9f);
                            _hud.HideStratagemModal();
                            _hud.ShowToastBanner("★ 军师全策齐发，三项锦囊全部生效！");
                            FlushSimEvents();
                        }
                    });
                }
                else if (_sim.ChooseStratagem(idx, false))
                {
                    _audio.Play("sfx_build_snap", 0.85f);
                    _hud.HideStratagemModal();
                    FlushSimEvents();
                }
            };

            _hud.OnBackToTitle += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _activeRoomId = "";
                _state = ScreenState.Title;
                _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress);
                _board.BindSim(_sim);
                _board.SetLobbyPresentation(true);
                _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
            };

            _hud.OnReplayOrNext += revenge =>
            {
                _audio.Play("sfx_click", 0.8f);
                if (revenge)
                {
                    PlatformService.ShowRewardedAd("defeat_revenge", () =>
                        StartBattle(_selectedStage, true, "", "host", Environment.TickCount, false, _sim?.Opponent, null));
                }
                else
                {
                    BeginOnlineMatchmake(_selectedStage, "quick", "");
                }
            };
        }

        void BeginOnlineMatchmake(int stageIdx, string mode, string roomCode)
        {
            _selectedStage = Mathf.Clamp(stageIdx, 0, GameDefs.Stages.Length - 1);
            if (_matchmakeCo != null) StopCoroutine(_matchmakeCo);
            _matchmakeCo = StartCoroutine(RunMatchmakeRoutine(_selectedStage, mode, roomCode));
        }

        IEnumerator RunMatchmakeRoutine(int stageIdx, string mode, string roomCode)
        {
            _state = ScreenState.Matchmaking;
            _audio.Play("sfx_click", 0.8f);
            _hud.ShowMatchmakingSearching(mode == "friend" ? "正在连接好友联机房…" : "正在连接云端天梯寻敌…", roomCode);

            PvpMatchResp firstResp = null;
            bool done = false;
            _net.StartMatchmake(PlatformService.LocalUid, _progress.NickName, stageIdx, mode, roomCode, r =>
            {
                firstResp = r;
                done = true;
            });
            while (!done) yield return null;

            if (firstResp == null || !firstResp.ok)
            {
                string msg = !string.IsNullOrEmpty(firstResp?.message) ? firstResp.message : "房间不存在或已过期";
                _state = ScreenState.Title;
                _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
                _hud.ShowToastBanner(msg);
                yield break;
            }

            PvpMatchResp matched = firstResp.matched ? firstResp : null;
            float waitElapsed = 0f;
            float maxWait = mode == "friend" ? 90f : 3.2f;

            while (matched == null)
            {
                string line = mode == "friend"
                    ? $"好友房已建好！告知好友输入【{firstResp.roomCode}】实时开战 ({Mathf.CeilToInt(waitElapsed)}s)"
                    : $"正在搜寻同段位在线主公… {waitElapsed:F1}s";
                _hud.ShowMatchmakingSearching(line, firstResp.roomCode);

                yield return new WaitForSeconds(0.65f);
                waitElapsed += 0.65f;
                bool forceFallback = mode == "quick" && waitElapsed >= maxWait;

                bool pDone = false;
                PvpMatchResp pollResp = null;
                _net.PollMatchmake(firstResp.roomId, PlatformService.LocalUid, forceFallback, r =>
                {
                    pollResp = r;
                    pDone = true;
                });
                while (!pDone) yield return null;

                if (pollResp != null && pollResp.matched)
                {
                    matched = pollResp;
                    break;
                }
                if (waitElapsed >= maxWait && mode == "friend")
                {
                    _state = ScreenState.Title;
                    _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
                    _hud.ShowToastBanner("等待超时，已关闭好友房");
                    yield break;
                }
            }

            // 展示 VS 对手名片揭示仪式（1.4 秒，1:1 还原《占城大师》匹配爽感！）
            int mapIdx = Mathf.Clamp(matched.mapVariant, 0, GameDefs.Stages.Length - 1);
            var opp = matched.opponent ?? new PvpOpponentInfo { nickName = "逍遥张辽", trophies = 1040, rankName = "白银校尉", power = 1580 };
            opp.isLivePeer = matched.isLivePeer;
            _audio.Play("sfx_stratagem", 0.85f);
            _hud.ShowMatchmakingVs(_progress, opp, GameDefs.Stages[mapIdx]);
            yield return new WaitForSeconds(1.45f);

            var ghosts = matched.ghostActions != null ? new List<PvpNetAction>(matched.ghostActions) : null;
            StartBattle(mapIdx, false, matched.roomId, matched.role, matched.seed, matched.isLivePeer, opp, ghosts);
            _matchmakeCo = null;
        }

        void StartBattle(int stageIdx, bool revengeBoost, string roomId, string role, int seed, bool isLivePeer, PvpOpponentInfo opponent, List<PvpNetAction> ghosts)
        {
            _selectedStage = Mathf.Clamp(stageIdx, 0, GameDefs.Stages.Length - 1);
            _activeRoomId = roomId ?? "";
            _activeRole = string.IsNullOrEmpty(role) ? "host" : role;
            _lastPeerSeq = 0;
            _syncInFlight = false;
            _syncTimer = 0f;
            if (isLivePeer) _speedMult = 1f;

            _state = ScreenState.Battle;
            _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress, seed, revengeBoost, isLivePeer, opponent, ghosts);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, _net.LastPingMs > 0 ? _net.LastPingMs : 48);
            _audio.Play("sfx_build_snap", 0.85f);
            PlatformService.TrackLevelStart(_selectedStage, _sim.Stage.Title);

            if (revengeBoost)
                _hud.ShowToastBanner("天命复仇！开局满怒火船 +60 军饷！");
            else if (isLivePeer)
                _hud.ShowToastBanner($"实时联机开战！对手：{opponent.nickName}（先建粮仓滚军饷！）");
            else
                _hud.ShowToastBanner("开局先抢粮仓滚军饷 · 凑相邻同营点【合营 2★】控桥！");
        }

        void Update()
        {
            PortraitViewport.TickFit();
            if (_isAuditMode) return;

            if (_state == ScreenState.Splash)
            {
                _splashTimer += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(_splashTimer / 1.1f);
                _hud.ShowSplash(p);
                if (p >= 1f)
                {
                    _state = ScreenState.Title;
                    _board.SetLobbyPresentation(true);
                    _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
                }
                return;
            }

            if (_state == ScreenState.Title || _state == ScreenState.Matchmaking)
            {
                _board.SyncVisuals(Time.deltaTime);
                return;
            }

            // Battle 主循环
            HandleBoardTap();
            float dt = Time.deltaTime * (_sim.IsLivePeerPvp ? 1f : _speedMult);
            _sim.Step(dt);
            FlushSimEvents();
            TickLivePvpSync(Time.unscaledDeltaTime);
            _board.SyncVisuals(Time.deltaTime);
            _hud.SyncBattleHud(_sim, _sim.IsLivePeerPvp ? 1f : _speedMult, _audio.BgmMuted);
        }

        void TickLivePvpSync(float dt)
        {
            if (_sim == null || _sim.IsFinished || !_sim.IsLivePeerPvp || string.IsNullOrEmpty(_activeRoomId)) return;
            _syncTimer += dt;
            if (_syncInFlight || (_syncTimer < 0.40f && _sim.OutboundActions.Count == 0)) return;
            _syncTimer = 0f;
            _syncInFlight = true;

            var batch = new List<PvpNetAction>(_sim.OutboundActions);
            _sim.OutboundActions.Clear();
            _net.SyncRoom(_activeRoomId, PlatformService.LocalUid, _activeRole, _lastPeerSeq, batch, resp =>
            {
                _syncInFlight = false;
                if (resp != null && resp.ok && resp.peerActions != null && _sim != null && !_sim.IsFinished)
                {
                    for (int i = 0; i < resp.peerActions.Length; i++)
                    {
                        var pa = resp.peerActions[i];
                        if (pa.seq > _lastPeerSeq)
                        {
                            _lastPeerSeq = pa.seq;
                            _sim.ApplyRemoteAction(pa);
                        }
                    }
                    FlushSimEvents();
                }
            });
        }

        void LateUpdate() => PortraitViewport.TickFit();

        void HandleBoardTap()
        {
            if (_sim == null || _sim.IsFinished || (_sim.IsPausedForStratagem && !_sim.IsLivePeerPvp)) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (_board.TryPickHexAtScreen(Input.mousePosition, out HexCoord coord))
            {
                if (_sim.TryBuildAt(coord))
                {
                    FlushSimEvents();
                }
                else if (_sim.Grid.TryGetValue(coord, out var cell) && cell.PlayerOffer != SlotOfferKind.None)
                {
                    int need = GameDefs.OfferCost(cell.PlayerOffer);
                    if (_sim.PlayerGold < need)
                    {
                        _audio.Play("sfx_click", 0.45f);
                        coord.ToWorldXZ(out float x, out float z);
                        _hud.SpawnFloatText(new Vector3(x, 0.8f, z), $"军饷不足（需{need}）", new Color(1f, 0.56f, 0.44f, 1f));
                    }
                }
            }
        }

        void FlushSimEvents()
        {
            if (_sim == null || _sim.Events.Count == 0) return;
            for (int i = 0; i < _sim.Events.Count; i++)
            {
                var ev = _sim.Events[i];
                _board.ProcessEvent(ev);
                switch (ev.Kind)
                {
                    case SimEventKind.Built:
                        if (ev.Faction == Faction.Player)
                        {
                            if (ev.Rarity >= Rarity.Epic)
                            {
                                _audio.DuckBgm(0.8f, 0.35f);
                                _audio.Play("sfx_epic_pull", 0.9f);
                                _hud.ShowToastBanner($"★ 欧气爆棚！建出【{ev.Label}】！");
                            }
                            else
                            {
                                _audio.Play("sfx_build_snap", 0.82f);
                            }
                            _hud.SpawnFloatText(new Vector3(ev.X, 1.1f, ev.Z), ev.Label,
                                ev.Rarity >= Rarity.Epic ? new Color(1f, 0.86f, 0.30f, 1f) : new Color(0.84f, 0.98f, 0.86f, 1f));
                        }
                        break;
                    case SimEventKind.MysteryEmpty:
                        _audio.Play("sfx_mystery_pop", 0.78f);
                        _hud.SpawnFloatText(new Vector3(ev.X, 1.0f, ev.Z), "空盲盒·再试手气", new Color(0.84f, 0.88f, 0.86f, 1f));
                        break;
                    case SimEventKind.TileFlipped:
                        if (ev.Faction == Faction.Player) _audio.PlayTileFlip();
                        break;
                    case SimEventKind.CoinHarvested:
                        if (ev.Faction == Faction.Player)
                        {
                            _audio.Play("sfx_coin", 0.50f, 0.08f);
                            _hud.SpawnFloatText(new Vector3(ev.X, 1.15f, ev.Z), $"+{ev.Value}金", new Color(1f, 0.88f, 0.34f, 1f));
                        }
                        break;
                    case SimEventKind.Merged2Star:
                        if (ev.Faction == Faction.Player)
                        {
                            _hud.ShowToastBanner($"★ 合营升星！{ev.Label} 战力+85% 腾出1格");
                            _hud.SpawnFloatText(new Vector3(ev.X, 1.4f, ev.Z), ev.Label, new Color(1f, 0.90f, 0.28f, 1f));
                        }
                        break;
                    case SimEventKind.ArrowFired:
                        _audio.PlayClashThrottled(true);
                        break;
                    case SimEventKind.UnitHit:
                        _audio.PlayClashThrottled(false);
                        break;
                    case SimEventKind.UltimateCast:
                        _hud.ShowToastBanner(ev.Faction == Faction.Player ? "★ 主公大招【赤壁火船】烈焰焚江！" : $"⚠ {ev.Label}");
                        break;
                    case SimEventKind.StratagemOpened:
                        _audio.Play("sfx_stratagem", 0.85f);
                        _hud.ShowStratagemModal(_sim.PendingStratagems);
                        break;
                    case SimEventKind.StratagemApplied:
                        _hud.ShowToastBanner($"锦囊生效：【{ev.Label}】");
                        break;
                    case SimEventKind.MatchEnded:
                        PlatformService.SaveProgress(_progress);
                        PlatformService.TrackLevelEnd(_selectedStage, ev.Faction == Faction.Player, _sim.ElapsedTime, _sim.MergeCountInMatch);
                        if (!_isAuditMode && _net != null)
                        {
                            _net.ReportResult(_activeRoomId, PlatformService.LocalUid, _progress.NickName, _sim, resp =>
                            {
                                if (resp != null && resp.ok && resp.profile != null)
                                {
                                    _progress.Trophies = resp.profile.trophies;
                                    PlatformService.SaveProgress(_progress);
                                }
                            });
                        }
                        _audio.DuckBgm(2.2f, 0.22f);
                        _audio.Play(ev.Faction == Faction.Player ? "sfx_victory" : "sfx_defeat", 0.95f);
                        _hud.ShowResultModal(_sim, _progress);
                        break;
                }
            }
            _sim.Events.Clear();
        }

        // ==================== v0.2.0 实机 GPU 自动化 7 态双分辨率截图验收流程 ====================

        IEnumerator RunAuditCaptureRoutine(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var auditProg = new PlayerProgress { Wood = 160, Trophies = 1040, UnlockedStage = 2, NickName = "蜀汉主公" };
            var auditOpp = new PvpOpponentInfo { uid = "ladder_zhangliao", nickName = "逍遥张辽", trophies = 1050, rankName = "白银校尉", power = 1680, isLivePeer = true };
            _progress = auditProg;

            yield return null;
            PortraitViewport.TickFit();
            yield return new WaitForEndOfFrame();

            // 态 1：合规启动屏
            _hud.ShowSplash(0.76f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "00_splash.png"));

            // 态 2：联机大厅首页（活体 3D 沙盘居中全显 + 隐藏建槽图标 + 折耳缎带 + 立体玉金键）
            _sim = new BattleSim(GameDefs.Stages[0], auditProg, 4242, false, false, auditOpp);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(true);
            _hud.ShowTitle(auditProg, 0, true);
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "01_title_lobby.png"));

            // 态 2B / 2C：补全九州天梯战榜 + 好友约战弹窗全覆盖实拍！
            var sampleLb = new List<PvpLeaderboardEntry>
            {
                new PvpLeaderboardEntry { uid = "top1", nickName = "常山赵子龙", rankName = "无双王者", trophies = 2340, wins = 58 },
                new PvpLeaderboardEntry { uid = "top2", nickName = "逍遥张辽", rankName = "钻石都护", trophies = 1860, wins = 41 },
                new PvpLeaderboardEntry { uid = "top3", nickName = "江东周公瑾", rankName = "铂金大将", trophies = 1490, wins = 29 },
                new PvpLeaderboardEntry { uid = "me",   nickName = "蜀汉主公", rankName = "白银校尉", trophies = 1040, wins = 12 },
            };
            _hud.ShowLeaderboardModal(sampleLb, "me");
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "07_leaderboard.png"));

            _hud.ShowFriendRoomModal();
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "08_friend_room.png"));

            // 态 3：联机匹配 VS 对手名片揭示界面（02_pvp_match_vs.png）
            _hud.ShowMatchmakingVs(auditProg, auditOpp, GameDefs.Stages[0]);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "02_pvp_match_vs.png"));

            // 态 4：中原逐鹿 111 格无缝平川开局（t=13s 双方首波兵团正中 (0,0) 硬碰硬正面交锋！03_battle_opening.png）
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, 54);
            for (int k = 0; k < 125; k++) { _sim.Step(0.1f); _sim.Events.Clear(); }
            for (int k = 0; k < 6; k++) _sim.Step(0.1f);
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "03_battle_opening.png"));

            // 态 5：中盘广袤连城扩建（后排 3 粮仓滚至 +8.7/秒 + 前推兵营蛇 + 正面中线多兵种混战！04_battle_mid_anim.png）
            for (int step = 0; step < 440 && !_sim.IsPausedForStratagem && !_sim.IsFinished; step++)
            {
                if (step < 432) _sim.Events.Clear();
                if (step % 28 == 5)
                {
                    bool built = false;
                    if (_sim.PlayerGranaryCount < 3)
                    {
                        foreach (var kv in _sim.Grid)
                            if (kv.Value.PlayerOffer == SlotOfferKind.Granary50 && _sim.TryBuildAt(kv.Key)) { built = true; break; }
                    }
                    if (!built)
                    {
                        // 像真人玩家一样优先挑靠前的槽位向前推线建营！
                        HexCoord best = default;
                        int bestR = -99;
                        foreach (var kv in _sim.Grid)
                        {
                            if (kv.Value.PlayerOffer != SlotOfferKind.None && _sim.PlayerGold >= GameDefs.OfferCost(kv.Value.PlayerOffer))
                            {
                                if (kv.Key.R > bestR) { bestR = kv.Key.R; best = kv.Key; }
                            }
                        }
                        if (bestR > -99) _sim.TryBuildAt(best);
                    }
                }
                if (_sim.MergePairs.Count > 0)
                    _sim.TryMergeBarracks(_sim.MergePairs[0].Primary, _sim.MergePairs[0].Secondary);
                _sim.Step(0.1f);
            }
            FlushSimEvents();
            _board.SyncVisuals(0.04f);
            _hud.SyncBattleHud(_sim, 1f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "04_battle_mid_anim.png"));

            // 态 5B：L3 动态活力 0.35s 双帧像素差验真（验证兵团走路步态与前线交锋持续鲜活运动！）
            for (int m = 0; m < 7; m++) { _sim.Step(0.05f); _board.SyncVisuals(0.05f); }
            _hud.SyncBattleHud(_sim, 1f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "04b_battle_mid_motion_delta.png"));

            // 态 6：2:00 军师急报 3选1锦囊弹窗（05_stratagem_3pick.png）
            for (int k = 0; k < 200 && !_sim.IsPausedForStratagem && !_sim.IsFinished; k++) { _sim.Step(0.1f); if (!_sim.IsPausedForStratagem) _sim.Events.Clear(); }
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "05_stratagem_3pick.png"));

            // 态 7：三项全要 + 满怒【赤壁火船】 + 双方大军实机交锋特写（06_climax_action.png）
            if (_sim.IsPausedForStratagem) { _sim.ChooseStratagem(0, true); _hud.HideStratagemModal(); }
            for (int k = 0; k < 45 && !_sim.IsFinished; k++) { _sim.Step(0.1f); _sim.Events.Clear(); }
            _sim.TryCastUltimate();
            FlushSimEvents();
            _board.SyncVisuals(0.10f);
            _hud.SyncBattleHud(_sim, 1f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "06_climax_action.png"));

            // 态 8：战后结算弹窗实拍（09_result_victory.png）
            _hud.ShowResultModal(_sim, auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "09_result_victory.png"));

            Debug.Log("[Audit] 11/11 Style A v0.3.1 full-coverage screenshots captured -> " + outDir);
            Application.Quit(0);
        }

        IEnumerator CaptureFrame(string path)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
        }

        static string GetArgValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == flag) return args[i + 1];
            return null;
        }

        static bool HasArg(string flag)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == flag) return true;
            return false;
        }
    }
}
