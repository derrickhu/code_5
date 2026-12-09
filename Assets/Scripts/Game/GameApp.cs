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
        bool _isDraggingCam;
        Vector2 _pointerDownPos;
        Vector2 _lastDragPos;
        int _emoteCursor;
        static readonly string[] BattleEmotes = { "全军冲锋！", "妙计破阵！", "稳住阵脚！", "承让了！" };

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
            _progress.EnsureInitialized();
            if (_progress.SchemaVersion < 4)
            {
                _progress.SchemaVersion = 4;
                _progress.UnlockedStage = 2;
                if (_progress.Trophies <= 0) _progress.Trophies = 1000;
                if (_progress.Coins < 160) _progress.Coins = 420;
                if (_progress.Wood < 100) _progress.Wood = 180;
                if (_progress.Runes < 40) _progress.Runes = 60;
                if (_progress.JadeGems < 60) _progress.JadeGems = 120;
                if (_progress.IdleTerritoryClaimableWood <= 0 && _progress.IdleTerritoryClaimableCoins <= 0)
                {
                    _progress.IdleTerritoryClaimableWood = 45;
                    _progress.IdleTerritoryClaimableCoins = 90;
                }
                if (string.IsNullOrEmpty(_progress.NickName)) _progress.NickName = "蜀汉主公";
                _progress.EnsureInitialized();
                PlatformService.SaveProgress(_progress);
            }

            _net = gameObject.AddComponent<PvpNetworkClient>();
            PlatformService.HapticEnabled = _progress.HapticEnabled;
            // v0.6.0 零裁切满屏视宽（6.42f > 6.5×13 最外格边界 6.062f）：保证 9:16 ~ 21:9 任意手机 100% 完整展示全部 ?25 问号与边格！
            Camera cam = PortraitViewport.Init(transform, 6.42f);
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
            _sim = BuildLobbyShowcaseSim(_selectedStage);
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
                    _sim = BuildLobbyShowcaseSim(_selectedStage);
                    _board.BindSim(_sim);
                    _board.SetLobbyPresentation(true);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    return;
                }
                BeginOnlineMatchmake(idx, "quick", "");
            };

            _hud.OnOpenProfile += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                PlatformService.VibrateLight();
                _hud.ShowProfileHub(_progress);
            };

            _hud.OnToggleBgm += () =>
            {
                bool next = !_audio.BgmMuted;
                _audio.SetBgmMuted(next);
                _progress.BgmMuted = next;
                PlatformService.SaveProgress(_progress);
                _audio.Play("sfx_click", 0.65f);
                _hud.RefreshProfileHub(_progress);
            };

            _hud.OnToggleSfx += () =>
            {
                bool next = !_audio.SfxMuted;
                _audio.SetSfxMuted(next);
                _progress.SfxMuted = next;
                PlatformService.SaveProgress(_progress);
                if (!next) _audio.Play("sfx_click", 0.75f);
                _hud.RefreshProfileHub(_progress);
            };

            _hud.OnToggleHaptic += () =>
            {
                _progress.HapticEnabled = !_progress.HapticEnabled;
                PlatformService.HapticEnabled = _progress.HapticEnabled;
                PlatformService.SaveProgress(_progress);
                _audio.Play("sfx_click", 0.7f);
                if (_progress.HapticEnabled) PlatformService.VibrateLight();
                _hud.RefreshProfileHub(_progress);
            };

            _hud.OnShareFriend += () =>
            {
                _audio.Play("sfx_click", 0.75f);
                PlatformService.ShareToFriend();
                _hud.ShowToastBanner("已呼出微信好友战帖分享！");
            };

            _hud.OnOpenPrivacy += () =>
            {
                _audio.Play("sfx_click", 0.65f);
                PlatformService.OpenPrivacyContract(() => _hud.ShowToastBanner("隐私保护协议已确认生效！"));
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

            _hud.OnOpenDeck += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowDeckModal(_progress);
            };

            _hud.OnOpenTerritory += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowTerritoryModal(_progress);
            };

            // v0.8.0 完整《占城大师》5大框架系统事件接线（商店 / 每日军务 / 奖杯之路 / 主公宝物 / 卡牌符文 / 领地挂机箱）
            _hud.OnOpenShop += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowShopModal(_progress);
            };

            _hud.OnOpenQuests += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowDailyQuestModal(_progress);
            };

            _hud.OnOpenTrophyRoad += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowTrophyRoadModal(_progress);
            };

            _hud.OnOpenRelics += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowRelicsModal(_progress);
            };

            _hud.OnBuyShopOffer += offerIdx =>
            {
                if (offerIdx == 3 && !_progress.ShopBoughtToday[3])
                {
                    PlatformService.ShowRewardedAd("shop_daily_bundle", () =>
                    {
                        if (_progress.TryBuyShopOffer(3, out string msg))
                        {
                            _audio.Play("sfx_epic_pull", 0.9f);
                            PlatformService.VibrateMedium();
                            PlatformService.SaveProgress(_progress);
                            _hud.RefreshTitleState(_progress, _net.IsOnline);
                            _hud.ShowToastBanner("★ " + msg);
                        }
                    });
                    return;
                }
                if (_progress.TryBuyShopOffer(offerIdx, out string m))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateLight();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowToastBanner("★ " + m);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(m);
                }
            };

            _hud.OnClaimQuest += qIdx =>
            {
                if (_progress.TryClaimQuest(qIdx))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateLight();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowToastBanner($"★ 军务奖励已入库！今日活跃度 {_progress.DailyActivePoints}/100");
                }
            };

            _hud.OnClaimActiveChest += tierIdx =>
            {
                if (_progress.TryClaimActiveChest(tierIdx, out int c, out int r, out int g))
                {
                    _audio.Play("sfx_victory", 0.88f);
                    PlatformService.VibrateMedium();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowToastBanner($"★ 活跃宝箱开启：金币+{c} · 残卷+{r} · 玉璧+{g}！");
                }
            };

            _hud.OnClaimTrophyMilestone += mIdx =>
            {
                if (_progress.TryClaimTrophyMilestone(mIdx))
                {
                    _audio.Play("sfx_victory", 0.9f);
                    PlatformService.VibrateMedium();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowToastBanner($"★ 奖杯里程碑【{GameDefs.TrophyMilestones[mIdx].Title}】大礼已入库！");
                }
            };

            _hud.OnEquipRelic += rIdx =>
            {
                _progress.EquippedRelic = Mathf.Clamp(rIdx, 0, GameDefs.Relics.Length - 1);
                _audio.Play("sfx_build_snap", 0.85f);
                PlatformService.VibrateLight();
                PlatformService.SaveProgress(_progress);
                _hud.RefreshTitleState(_progress, _net.IsOnline);
                _hud.ShowToastBanner($"★ 已装配主公宝物【{GameDefs.Relics[_progress.EquippedRelic].Name}】！");
            };

            _hud.OnUpgradeRelic += rIdx =>
            {
                int powerBefore = _progress.Power;
                if (_progress.TryUpgradeRelic(rIdx))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateMedium();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowPowerSurge(powerBefore, _progress.Power);
                    _hud.ShowToastBanner($"★ 【{GameDefs.Relics[rIdx].Name}】升至 Lv.{_progress.GetRelicLevel(rIdx)}！");
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("兵法残卷不足，军需商店或每日军务可快速获取！");
                }
            };

            _hud.OnUpgradeCardRune += cardIdx =>
            {
                int powerBefore = _progress.Power;
                if (_progress.TryUpgradeCardRune(cardIdx))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateMedium();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowPowerSurge(powerBefore, _progress.Power);
                    _hud.ShowToastBanner($"★ 兵法符文强化至 Lv.{_progress.GetCardRuneLevel(cardIdx)}！攻血再 +4%");
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("兵法残卷不足，军需商店或每日军务可快速获取！");
                }
            };

            _hud.OnClaimIdleTerritory += doubled =>
            {
                void DoClaim(bool dbl)
                {
                    if (_progress.TryClaimIdleTerritory(dbl, out int wGain, out int cGain))
                    {
                        _audio.Play("sfx_epic_pull", 0.88f);
                        PlatformService.VibrateMedium();
                        PlatformService.SaveProgress(_progress);
                        _hud.RefreshTitleState(_progress, _net.IsOnline);
                        _hud.ShowToastBanner($"★ 领地挂机产出收取：木材+{wGain} · 金币+{cGain}！");
                    }
                }
                if (doubled)
                    PlatformService.ShowRewardedAd("territory_idle_double", () => DoClaim(true));
                else
                    DoClaim(false);
            };

            _hud.OnUpgradeCard += idx =>
            {
                if (idx < 0)
                {
                    _hud.ShowCardDetail(_progress, -idx - 1);
                    return;
                }
                int powerBefore = _progress.Power;
                if (_progress.TryUpgradeCard(idx))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateMedium();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowPowerSurge(powerBefore, _progress.Power);
                    var def = GameDefs.DeckCards[idx];
                    _hud.ShowToastBanner($"★ 【{def.Name}】升至 Lv.{_progress.GetCardLevel(idx)}！全军战力 {_progress.Power}");
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("金币不足，完成对战或开启军匣即可获海量金币！");
                }
            };

            _hud.OnOpenChest += slotIdx =>
            {
                if (_progress.TryOpenChest(slotIdx, out int coins, out int wood, out string cName))
                {
                    _audio.Play("sfx_victory", 0.88f);
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowChestRewardModal(cName, coins, wood, cName != "青铜军匣");
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("空军匣槽 · 赢得联机对战即可自动掉落军匣！");
                }
            };

            _hud.OnResetCamera += () =>
            {
                _audio.Play("sfx_click", 0.65f);
                _board.ResetCameraPan();
            };

            _hud.OnSendEmote += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                string line = BattleEmotes[_emoteCursor++ % BattleEmotes.Length];
                _hud.ShowEmoteCallout(line);
            };

            _hud.OnClaimDoubleReward += () =>
            {
                PlatformService.ShowRewardedAd("victory_double_pack", () =>
                {
                    _progress.Coins += 200;
                    _progress.Wood += 100;
                    PlatformService.SaveProgress(_progress);
                    _audio.Play("sfx_epic_pull", 0.92f);
                    _hud.MarkDoubleRewardClaimed();
                    _hud.ShowToastBanner("★ 观礼双倍军饷包已入库：+200金币 +100木材！");
                });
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
                int powerBefore = _progress.Power;
                if (_progress.TryUnlockTerritoryTile())
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateMedium();
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress, _net.IsOnline);
                    _hud.ShowPowerSurge(powerBefore, _progress.Power);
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
                _sim = BuildLobbyShowcaseSim(_selectedStage);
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

        BattleSim BuildLobbyShowcaseSim(int stageIdx)
        {
            var s = new BattleSim(GameDefs.Stages[Mathf.Clamp(stageIdx, 0, GameDefs.Stages.Length - 1)], _progress, 4242);
            for (int k = 0; k < 110; k++) { s.Step(0.1f); s.Events.Clear(); }
            return s;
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
                _hud.TickLobbyIdle(Time.unscaledDeltaTime);
                return;
            }

            // Battle 主循环
            HandleBoardTap();
            float dt = Time.deltaTime * (_sim.IsLivePeerPvp ? 1f : _speedMult);
            _sim.Step(dt);
            FlushSimEvents();
            TickLivePvpSync(Time.unscaledDeltaTime);
            _board.SyncVisuals(Time.deltaTime);
            _hud.SyncBattleHud(_sim, _sim.IsLivePeerPvp ? 1f : _speedMult, _audio.BgmMuted, _board.IsCameraPanned);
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

            if (Input.GetMouseButtonDown(0))
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    _isDraggingCam = false;
                    return;
                }
                _pointerDownPos = Input.mousePosition;
                _lastDragPos = _pointerDownPos;
                _isDraggingCam = true;
            }
            else if (Input.GetMouseButton(0) && _isDraggingCam)
            {
                Vector2 cur = Input.mousePosition;
                if ((cur - _pointerDownPos).sqrMagnitude > 324f)
                {
                    Vector2 d = cur - _lastDragPos;
                    _board.AddCameraPan(new Vector2(-d.x * 0.012f, -d.y * 0.015f));
                }
                _lastDragPos = cur;
            }
            else if (Input.GetMouseButtonUp(0) && _isDraggingCam)
            {
                _isDraggingCam = false;
                Vector2 upPos = Input.mousePosition;
                if ((upPos - _pointerDownPos).sqrMagnitude > 324f) return;

                if (_board.TryPickHexAtScreen(upPos, out HexCoord coord))
                {
                    if (_sim.TryBuildAt(coord))
                    {
                        FlushSimEvents();
                    }
                    else if (_sim.Grid.TryGetValue(coord, out var cell))
                    {
                        if (cell.Building != null && cell.Building.Faction == Faction.Player)
                        {
                            _audio.Play("sfx_click", 0.6f);
                            _hud.ShowBuildingInspector(cell.Building, _progress);
                        }
                        else if (cell.PlayerOffer != SlotOfferKind.None)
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
                                PlatformService.VibrateMedium();
                                _hud.ShowToastBanner($"★ 欧气爆棚！建出【{ev.Label}】！");
                            }
                            else
                            {
                                _audio.Play("sfx_build_snap", 0.82f);
                                PlatformService.VibrateLight();
                            }
                            if (ev.BuildingKind == BuildingKind.Barracks && ev.Rarity >= Rarity.Rare)
                                _hud.SpawnCardRevealPopup(new Vector3(ev.X, 0.6f, ev.Z), ev.UnitKind, ev.Rarity, ev.StarLevel);
                            else
                                _hud.SpawnFloatText(new Vector3(ev.X, 1.1f, ev.Z), ev.Label, new Color(0.84f, 0.98f, 0.86f, 1f));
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
                            _hud.SpawnFlyingCoinArc(new Vector3(ev.X, 0.5f, ev.Z), 3);
                            _hud.SpawnFloatText(new Vector3(ev.X, 1.15f, ev.Z), $"+{ev.Value}金", new Color(1f, 0.88f, 0.34f, 1f));
                        }
                        break;
                    case SimEventKind.Merged2Star:
                        if (ev.Faction == Faction.Player)
                        {
                            PlatformService.VibrateMedium();
                            _hud.ShowToastBanner($"★ 合营升星！{ev.Label} 攻血+85% · 腾出1格！");
                            _hud.SpawnCardRevealPopup(new Vector3(ev.X, 0.7f, ev.Z), ev.UnitKind, Rarity.Legendary, 2);
                        }
                        break;
                    case SimEventKind.LegendaryWaveArrived:
                        _audio.DuckBgm(1.6f, 0.28f);
                        _audio.Play("sfx_epic_pull", 0.96f);
                        PlatformService.VibrateMedium();
                        _hud.ShowHeroCutIn("传奇名将 常山赵云", "神营传奇暴率28% · 前线空降神营250！", UnitKind.ShuZhaoYun, 2.6f);
                        break;
                    case SimEventKind.FeverClimaxStarted:
                        _audio.Play("sfx_stratagem", 0.90f);
                        _hud.ShowToastBanner("★ 决战时刻 · 最后60秒：双方军饷+40% · 产兵+30%！", 3.2f);
                        break;
                    case SimEventKind.ArrowFired:
                        _audio.PlayClashThrottled(true);
                        break;
                    case SimEventKind.ProjectileHit:
                        if (ev.Faction == Faction.Player && ev.Value >= 18)
                            _hud.SpawnFloatText(new Vector3(ev.TargetX, 1.05f, ev.TargetZ), $"-{ev.Value}", new Color(1f, 0.92f, 0.56f, 1f), 22);
                        break;
                    case SimEventKind.UnitDied:
                        if (ev.Faction == Faction.Enemy)
                            _hud.SpawnFlyingSoulOrb(new Vector3(ev.X, 0.5f, ev.Z));
                        break;
                    case SimEventKind.UnitHit:
                        if (ev.UnitKind == UnitKind.ShuGuanYu || ev.UnitKind == UnitKind.ShuZhaoYun || ev.UnitKind == UnitKind.WeiBoss)
                            _audio.PlayHeroStrike(ev.UnitKind);
                        else
                            _audio.PlayClashThrottled(false);
                        if (ev.Value >= 22)
                            _hud.SpawnFloatText(new Vector3(ev.TargetX, 1.05f, ev.TargetZ), $"-{ev.Value}",
                                ev.Faction == Faction.Player ? new Color(1f, 0.86f, 0.34f, 1f) : new Color(1f, 0.44f, 0.36f, 1f), 23);
                        break;
                    case SimEventKind.UltimateCast:
                        if (ev.Faction == Faction.Player)
                        {
                            PlatformService.VibrateMedium();
                            _hud.ClearCardReveals();
                        }
                        _hud.ShowToastBanner(ev.Faction == Faction.Player ? $"★ {ev.Label}" : $"⚠ {ev.Label}");
                        break;
                    case SimEventKind.StratagemOpened:
                        _audio.Play("sfx_stratagem", 0.85f);
                        _hud.ShowStratagemModal(_sim.PendingStratagems);
                        break;
                    case SimEventKind.StratagemApplied:
                        _hud.ShowToastBanner(ev.Faction == Faction.Enemy ? ev.Label : $"锦囊生效：【{ev.Label}】");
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

        // ==================== v0.4.0 全覆盖 16 态双分辨率实机 GPU 截图验收流程 ====================

        IEnumerator RunAuditCaptureRoutine(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var auditProg = new PlayerProgress { Wood = 180, Coins = 420, Runes = 60, JadeGems = 120, Trophies = 1055, UnlockedStage = 2, TerritoryTilesUnlocked = 5, NickName = "蜀汉主公" };
            auditProg.EnsureInitialized();
            auditProg.ChestSlots = new[] { 3, 2, 1, 0 };
            auditProg.QuestProgress = new[] { 1, 8, 1, 0, 1 };
            auditProg.DailyActivePoints = 40;
            auditProg.IdleTerritoryClaimableWood = 45;
            auditProg.IdleTerritoryClaimableCoins = 90;
            var auditOpp = new PvpOpponentInfo { uid = "ladder_zhangliao", nickName = "逍遥张辽", trophies = 1050, rankName = "白银校尉", power = 1680, isLivePeer = true };
            _progress = auditProg;

            yield return null;
            PortraitViewport.TickFit();
            yield return new WaitForEndOfFrame();

            // 1. 合规启动屏（验证 TopScrim 顶部零接缝 + CADPA + 健康忠告）
            _hud.ShowSplash(0.78f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "00_splash.png"));

            // 2. 旗舰核心主界面 Lobby（活体3D演武沙盘 + 顶部名片资源 + 奖杯之路 + 黄金三角 + 3军匣 + 底部4格导航）
            _sim = BuildLobbyShowcaseSim(0);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(true);
            _hud.ShowTitle(auditProg, 0, true);
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "01_title_lobby.png"));

            // 2B / 2C / 2D / 2E：牌库网格、关羽卡牌升级详情、九州战榜、好友约战全覆盖实拍！
            _hud.ShowDeckModal(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "10_deck_grid.png"));

            _hud.ShowCardDetail(auditProg, 2);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "11_card_detail.png"));

            // 2C-2: v0.7.0 实拍升级关羽 Lv.1 -> Lv.2 瞬间的置顶战力飙升滚字横幅！
            int pBefore = auditProg.Power;
            auditProg.TryUpgradeCard(2);
            _hud.RefreshTitleState(auditProg, true);
            _hud.ShowPowerSurge(pBefore, auditProg.Power);
            _hud.TickLobbyIdle(0.56f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "18_card_upgrade_surge.png"));
            _hud.HidePowerSurge();
            _hud.HideAllMetaModals();

            // 2C-3: v0.7.0 实拍主公个人中心纯净枢纽（头像直达，零云同步/Debug按钮！）
            _hud.ShowProfileHub(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "17_profile_hub.png"));
            _hud.HideProfileModal();

            // 2C-4: v0.8.0 实拍完整《占城大师》5 大局外骨架新界面（军需商店 / 每日军务5宝箱 / 奖杯之路 / 24格九州疆域 / 主公宝物）
            _hud.ShowShopModal(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "19_shop_modal.png"));

            _hud.ShowDailyQuestModal(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "20_daily_quests.png"));

            _hud.ShowTrophyRoadModal(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "21_trophy_road.png"));

            _hud.ShowTerritoryModal(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "22_territory_hex_map.png"));

            _hud.ShowRelicsModal(auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "23_relics_tab.png"));
            _hud.HideAllSkeletonModals();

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

            // 3. 联机匹配 VS 对手名片揭示（蜀将 vs 魏将独立头像徽章！）
            _hud.ShowMatchmakingVs(auditProg, auditOpp, GameDefs.Stages[0]);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "02_pvp_match_vs.png"));

            // 4. 前期开局正面硬碰硬（t=13s，展示 6 档独立槽位盔 + 360° 圆形生产环 + 兵营武将头像圆徽！）
            _sim = new BattleSim(GameDefs.Stages[0], auditProg, 4242, false, false, auditOpp);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, 54);
            for (int k = 0; k < 126; k++) { _sim.Step(0.1f); _sim.Events.Clear(); }
            for (int k = 0; k < 6; k++) _sim.Step(0.1f);
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "03_battle_opening.png"));

            // 5. 中盘实拍：智能开荒并优先在既有 1★ 兵营邻格建营，在进入 2:00 锦囊前捕获【真实激活的合营 2★】（3D双格金环+鎏金光束+带头像合营浮标）！
            for (int step = 0; step < 460 && !_sim.IsPausedForStratagem && !_sim.IsFinished; step++)
            {
                if (step < 440) _sim.Events.Clear();
                if (step % 8 == 2) AuditSmartBuild(preferAdjacentMerge: true, doAutoMerge: false);
                _sim.Step(0.1f);
                if (step >= 220 && _sim.MergePairs.Count >= 1)
                    break;
            }
            FlushSimEvents();
            _hud.ClearCardReveals();
            _board.SyncVisuals(0.04f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "04_battle_mid_anim.png"));

            // 5B. L3 动态活力 0.35s 双帧像素差验真
            for (int m = 0; m < 7; m++) { _sim.Step(0.05f); _board.SyncVisuals(0.05f); }
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "04b_battle_mid_motion_delta.png"));

            // 5C. 局内官方兵书指南弹窗实拍
            _hud.ShowGuideModal();
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "12_battle_guide.png"));
            _hud.HideAllMetaModals();

            // 6. 2:00 军师急报 3选1锦囊弹窗（期间保持正常运营，不挂机送优势！）
            for (int k = 0; k < 280 && !_sim.IsPausedForStratagem && !_sim.IsFinished; k++)
            {
                if (k % 10 == 0) AuditSmartBuild(preferAdjacentMerge: false, doAutoMerge: true);
                _sim.Step(0.1f);
                if (!_sim.IsPausedForStratagem) _sim.Events.Clear();
            }
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "05_stratagem_3pick.png"));

            // 7. 1:25 传奇名将降临斜切英雄横幅 + 2★合营实拍（持续稳健扩建保持前线压制！）
            if (_sim.IsPausedForStratagem) { _sim.ChooseStratagem(0, true); _hud.HideStratagemModal(); }
            for (int k = 0; k < 380 && !_sim.IsLegendaryWaveActive && !_sim.IsFinished; k++)
            {
                if (k % 8 == 0) AuditSmartBuild(preferAdjacentMerge: false, doAutoMerge: true);
                _sim.Step(0.1f);
                if (!_sim.IsLegendaryWaveActive) _sim.Events.Clear();
            }
            FlushSimEvents();
            _board.SyncVisuals(0.04f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "13_legendary_cutin.png"));

            // 8. 后期决战高潮：先收起传奇横幅，再施放 5 艘真·烈焰赤壁火船 V 字编队无遮挡冲锋！
            _hud.HideHeroCutIn();
            for (int k = 0; k < 45 && !_sim.IsFinished; k++)
            {
                if (k % 8 == 0) AuditSmartBuild(preferAdjacentMerge: false, doAutoMerge: true);
                _sim.Step(0.1f);
                _sim.Events.Clear();
            }
            _sim.TryCastUltimate();
            FlushSimEvents();
            _board.SyncVisuals(0.42f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "06_climax_action.png"));

            // 9. 实拍一场真实我方压线推进的【攻城大捷 MVP】结算（完整同步胜局棋盘+顶栏比分，绝不遗漏 MatchEnded！）
            var winProg = new PlayerProgress { Wood = 180, Coins = 380, Trophies = 1040, UnlockedStage = 2, NickName = "蜀汉主公" };
            winProg.EnsureInitialized();
            winProg.CardLevels = new[] { 4, 4, 3, 3, 4, 3 };
            _sim = new BattleSim(GameDefs.Stages[0], winProg, 4242, true, false, auditOpp);
            _board.BindSim(_sim);
            _hud.ShowBattle(_sim, 54);
            for (int k = 0; k < 1100 && !_sim.IsFinished; k++)
            {
                if (_sim.IsPausedForStratagem) { _sim.ChooseStratagem(0, true); _hud.HideStratagemModal(); }
                if (k % 5 == 0) AuditSmartBuild(preferAdjacentMerge: false, doAutoMerge: true);
                if (_sim.UltimateReady) _sim.TryCastUltimate();
                _sim.Step(0.1f);
                _sim.Events.Clear();
                if (k >= 520 && _sim.PlayerTileCount >= _sim.EnemyTileCount + 12) break;
            }
            _board.SyncVisuals(0.02f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            if (!_sim.IsFinished) _sim.ResolveByScoreNow();
            _sim.Events.Clear();
            _hud.ShowResultModal(_sim, auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "09_result_victory.png"));

            // 9B. 实拍战败结算弹窗（验证战败直达强化条：强化武将牌库 ▶ / 九州领地增伤 ▶ 零重叠！）
            var defSim = new BattleSim(GameDefs.Stages[2], new PlayerProgress { MatchesPlayed = 5 }, 7777, false, false, auditOpp);
            for (int k = 0; k < 1400 && !defSim.IsFinished; k++)
            {
                if (defSim.IsPausedForStratagem) defSim.ChooseStratagem(0, false);
                defSim.Step(0.1f);
                defSim.Events.Clear();
            }
            if (!defSim.IsFinished) defSim.ResolveByScoreNow();
            _hud.ShowResultModal(defSim, auditProg);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "24_result_defeat.png"));

            // 10. 竞技场二（长坂双丘）实机验真
            var arena2Sim = BuildLobbyShowcaseSim(1);
            _board.BindSim(arena2Sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(arena2Sim, 42);
            _board.SyncVisuals(0.02f);
            _hud.SyncBattleHud(arena2Sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "14_arena2_changban.png"));

            // 11. v0.7.0 名将全向冲锋、6 帧连拍动作实拍（验证向上背身冲锋丝滑步态 + 第 4 帧刀气/枪芒同步爆发 + 飞币入袋 + 敌兵击退消散聚魂！）
            var heroSim = new BattleSim(GameDefs.Stages[0], auditProg, 4242, false, false, auditOpp);
            heroSim.SpawnUnitDirect(new HexCoord(0, -2), Faction.Player, UnitKind.ShuZhaoYun, 1);  // 向上冲锋背身3/4白马赵云
            heroSim.SpawnUnitDirect(new HexCoord(1, -2), Faction.Player, UnitKind.ShuGuanYu, 1);   // 向上冲锋背身3/4武圣关羽
            heroSim.SpawnUnitDirect(new HexCoord(-1, 0), Faction.Player, UnitKind.ShuZhaoYun, 2);  // 中线交锋赵云（激发龙胆枪芒！）
            heroSim.SpawnUnitDirect(new HexCoord(-1, 1), Faction.Enemy,  UnitKind.WeiCavalry, 1);
            heroSim.SpawnUnitDirect(new HexCoord(1, 0),  Faction.Player, UnitKind.ShuGuanYu, 2);   // 中线交锋关羽（激发青龙偃月刀气！）
            heroSim.SpawnUnitDirect(new HexCoord(1, 1),  Faction.Enemy,  UnitKind.WeiBoss, 1);
            heroSim.SpawnUnitDirect(new HexCoord(0, 2),  Faction.Enemy,  UnitKind.WeiCavalry, 1);  // 向下正身冲锋黑马虎豹骑
            heroSim.SpawnUnitDirect(new HexCoord(-1, -2), Faction.Player, UnitKind.ShuArcher, 1);  // 远程诸葛连弩（验证物理箭矢飞行！）
            _sim = heroSim;
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, 46);
            // 触发一次粮仓飞币弧线，让连拍一并验真飞币入袋动效！
            _hud.SpawnFlyingCoinArc(new Vector3(0f, 0.5f, -5.8f), 3);
            for (int f = 1; f <= 6; f++)
            {
                for (int s = 0; s < 2; s++)
                {
                    _sim.Step(0.055f);
                    FlushSimEvents();
                    _board.SyncVisuals(0.055f);
                    _hud.SyncBattleHud(_sim, 1f, false, false);
                }
                yield return null;
                yield return CaptureFrame(Path.Combine(outDir, $"16_motion_seq_0{f}.png"));
                if (f == 3)
                    yield return CaptureFrame(Path.Combine(outDir, "15_hero_combat_vfx.png"));
            }

            Debug.Log("[Audit] 31/31 Style A v0.8.0 full-skeleton + defeat-diagnostic + 6-frame live motion screenshots captured -> " + outDir);
            Application.Quit(0);
        }

        void AuditSmartBuild(bool preferAdjacentMerge, bool doAutoMerge)
        {
            if (_sim == null || _sim.IsFinished || _sim.IsPausedForStratagem) return;
            if (doAutoMerge && _sim.MergePairs.Count > 0)
            {
                _sim.TryMergeBarracks(_sim.MergePairs[0].Primary, _sim.MergePairs[0].Secondary);
                return;
            }
            int granaryTarget = preferAdjacentMerge ? 2 : 3;
            if (_sim.PlayerGranaryCount < granaryTarget)
            {
                foreach (var kv in _sim.Grid)
                    if (kv.Value.PlayerOffer == SlotOfferKind.Granary50 && _sim.PlayerGold >= 50f && _sim.TryBuildAt(kv.Key))
                        return;
            }
            if (preferAdjacentMerge && _sim.MergePairs.Count == 0)
            {
                // 优先选择与我方 1★ 兵营相邻的 50 金常规兵营（高概率直接凑出真实 2★ 合营对！）
                HexCoord bestAdj = default;
                int bestPriority = -1;
                foreach (var kv in _sim.Grid)
                {
                    var off = kv.Value.PlayerOffer;
                    if (off != SlotOfferKind.Barracks50 && off != SlotOfferKind.Barracks100) continue;
                    if (_sim.PlayerGold < GameDefs.OfferCost(off)) continue;
                    for (int d = 0; d < 6; d++)
                    {
                        if (_sim.Grid.TryGetValue(kv.Key.Neighbor(d), out var nb) && nb.Building != null &&
                            nb.Building.Faction == Faction.Player && nb.Building.Kind == BuildingKind.Barracks && nb.Building.StarLevel == 1)
                        {
                            int pri = (off == SlotOfferKind.Barracks50 ? 30 : 10) + (nb.Building.SpawnUnit == UnitKind.ShuSpear ? 15 : 0);
                            if (pri > bestPriority) { bestPriority = pri; bestAdj = kv.Key; }
                        }
                    }
                }
                if (bestPriority >= 0 && _sim.TryBuildAt(bestAdj)) return;
                // 若尚无相邻兵营槽位，只建 50/100 兵营扩充连片兵营阵，绝不把前期军饷全砸进 250 神营或箭塔！
                HexCoord bestBar = default;
                int bestBarR = int.MinValue;
                foreach (var kv in _sim.Grid)
                {
                    var off = kv.Value.PlayerOffer;
                    if (off != SlotOfferKind.Barracks50 && off != SlotOfferKind.Barracks100) continue;
                    if (_sim.PlayerGold < GameDefs.OfferCost(off)) continue;
                    int sc = kv.Key.R * 10 + (off == SlotOfferKind.Barracks50 ? 25 : 8);
                    if (sc > bestBarR) { bestBarR = sc; bestBar = kv.Key; }
                }
                if (bestBarR > int.MinValue && _sim.TryBuildAt(bestBar)) return;
                // 仅当手头军饷充裕(>=140)且周边无常规兵营槽时再拓展邻格开槽
                if (_sim.PlayerGold < 140f) return;
            }
            HexCoord best = default;
            int bestScore = int.MinValue;
            foreach (var kv in _sim.Grid)
            {
                var off = kv.Value.PlayerOffer;
                if (off == SlotOfferKind.None) continue;
                int cost = GameDefs.OfferCost(off);
                if (_sim.PlayerGold < cost) continue;
                int score = kv.Key.R * 10 + (off == SlotOfferKind.Barracks250 ? 45 : off == SlotOfferKind.Barracks100 ? 30 : off == SlotOfferKind.Barracks50 ? 22 : off == SlotOfferKind.Granary50 && _sim.PlayerGranaryCount < 4 ? 20 : 6);
                if (score > bestScore) { bestScore = score; best = kv.Key; }
            }
            if (bestScore > int.MinValue) _sim.TryBuildAt(best);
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
