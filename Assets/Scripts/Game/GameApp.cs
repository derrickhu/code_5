using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Gp.PublishSdk;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》v1.0.0 完整商业版运行时总控：
    /// - 串联 11/11 基础体验套件（CloudBackend / SaveManager / CloudSync / LiveOpsClient / RewardGate / Gm）；
    /// - 驱动纯 C# GameSession 局外全系统（24卡96符文 / 6宝物 / 60关战役 / 60格九州领地 / 坊市抽卡 / 每日7日成就 / 24档奖杯 / 战败破壁）；
    /// - 支持 -audit-shots <dir> [-capsule] 自动化双分辨率 19 态实机 GPU 截图验收。
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp I { get; private set; }
#if STUDIO_TEST_HARNESS
        public GameSession AuditSession => _session;
        public BattleSim AuditSim => _sim;
        public DioramaHudView AuditHud => _hud;
        public DioramaBoardView AuditBoard => _board;

        public void AuditShowSplash(float progress = 0.78f)
        {
            _isAuditMode = true;
            _state = ScreenState.Splash;
            _hud.HideAllForBoot();
            _hud.HideAllV10Modals();
            _hud.HideAllMetaModals();
            _hud.HideProfileModal();
            _hud.HideAllPvpModals();
            EnsureLoadingScreen(boot: true);
            _loading.SetProgressForInspect(progress, "正在同步云端军政存档...");
        }

        public void AuditEnterLobbyState(GameSession customSession, bool arenaMode = false)
        {
            _isAuditMode = true;
            DismissLoadingImmediate();
            _state = ScreenState.Title;
            _isArenaMode = arenaMode;
            _session = customSession;
            _progress = customSession.Progress;
            _hud.HideAllV10Modals();
            _hud.HideAllMetaModals();
            _hud.HideProfileModal();
            _hud.HideAllPvpModals();
            _sim = BuildLobbyShowcaseSim(0);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(true);
            _hud.ShowTitle(_progress, 0, true);
            _hud.RefreshTitleStateV10(customSession, true, arenaMode);
            _board.SyncVisuals(0.016f);
        }

        public void AuditEnterBattleState(GameSession customSession, int stageNum1Based, bool midgameAction)
        {
            _isAuditMode = true;
            DismissLoadingImmediate();
            _state = ScreenState.Battle;
            _isArenaMode = false;
            _session = customSession;
            _progress = customSession.Progress;
            _activeCampaignStageNum = stageNum1Based;
            _hud.HideAllV10Modals();
            _hud.HideAllMetaModals();
            _hud.HideProfileModal();
            _hud.HideAllPvpModals();
            var stageDef = MasterCatalog.GetCampaignStage(stageNum1Based);
            _sim = BattleSim.CreateForCampaign(stageDef, _progress, 5100 + stageNum1Based, false);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, midgameAction ? 42 : 28);
            if (midgameAction)
            {
                bool upgradedOne = false;
                for (int step = 0; step < 440 && !_sim.IsFinished; step++)
                {
                    if (step < 425) _sim.Events.Clear();
                    if (!upgradedOne && step >= 200 && _sim.PlayerGold >= 80f)
                    {
                        for (int bi = 0; bi < _sim.Buildings.Count; bi++)
                        {
                            var bb = _sim.Buildings[bi];
                            if (bb.Faction == Faction.Player && bb.Kind == BuildingKind.Barracks && bb.StarLevel == 1)
                            {
                                if (_sim.TryUpgradeBuilding(bb.Coord, out _)) { upgradedOne = true; break; }
                            }
                        }
                    }
                    if (step % 8 == 2) AuditSmartBuild(preferAdjacentMerge: true, doAutoMerge: false);
                    _sim.Step(0.1f);
                    if (step >= 300 && upgradedOne && _sim.MergePairs.Count >= 1) break;
                }
                FlushSimEvents();
            }
            else
            {
                _sim.Step(0.15f);
            }
            _hud.ClearCardReveals();
            _hud.ClearFlyingOrbs();
            _hud.HideToastBanner();
            _hud.HideBuildingInspector();
            _board.SyncVisuals(0.04f);
            _hud.SyncBattleHud(_sim, midgameAction ? 1.5f : 1f, false, false);
        }

        public void AuditStepBattleFrame(float dt = 0.05f)
        {
            if (_sim == null || _board == null) return;
            _sim.Step(dt);
            _board.SyncVisuals(dt);
            _hud.SyncBattleHud(_sim, 1.5f, false, false);
        }
#endif

        enum ScreenState { Splash, Title, Matchmaking, Battle }

        ScreenState _state = ScreenState.Splash;
        GameSession _session;
        PlayerProgress _progress;
        BattleSim _sim;
        DioramaBoardView _board;
        DioramaHudView _hud;
        LoadingScreen _loading;
        AudioManager _audio;
        PvpNetworkClient _net;

        int _selectedStage;
        int _activeCampaignStageNum = 1;
        bool _isArenaMode;
        float _speedMult = 1f;
        bool _isAuditMode;
        bool _isStudioHarnessMode;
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

        // 最近开启的 4 槽军匣（供旗舰开箱仪式“观礼双倍 2×”按钮精准追加双倍战利品）
        RewardBundle _lastChestReward;
        int _lastChestTier;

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
            I = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            LoadingScreen.SuppressAutoHide();

            string auditDir = GetArgValue("-audit-shots");
            bool isStudioHarness = !string.IsNullOrEmpty(GetArgValue("-studio-audit"));
            bool isAutomated = !string.IsNullOrEmpty(auditDir) || isStudioHarness;
            SaveManager.Volatile = isAutomated;
            SaveManager.Enabled = !isAutomated;

            if (!isAutomated)
                PlatformService.Boot();

            var loaded = isAutomated ? null : SaveManager.Load();
            _session = new GameSession(loaded, 0, LiveOpsClient.Current);
            _progress = _session.Progress;
            _session.OnSaveRequested = p =>
            {
                SaveManager.Save(p);
                if (!_isAuditMode) CloudSync.Touch();
            };
            if (!isAutomated)
                SaveManager.LiveSnapshotProvider = () => _session?.Progress;

            _net = gameObject.AddComponent<PvpNetworkClient>();
            PlatformService.HapticEnabled = _progress.HapticEnabled;
            Camera cam = PortraitViewport.Init(transform, 6.20f);
            _audio = AudioManager.Create(transform, _progress.BgmMuted, _progress.SfxMuted);
            _audio.SetBgmMode(BgmMode.Lobby);

            var boardGo = new GameObject("DioramaBoardView");
            boardGo.transform.SetParent(transform, false);
            _board = boardGo.AddComponent<DioramaBoardView>();
            _board.Init(cam);

            var hudGo = new GameObject("DioramaHudView");
            hudGo.transform.SetParent(transform, false);
            _hud = hudGo.AddComponent<DioramaHudView>();
            _hud.Init(PortraitViewport.PhoneRoot, PortraitViewport.FloatLayer);
            BindSessionAndHudEvents();

            _selectedStage = 0;
            _activeCampaignStageNum = Mathf.Clamp(_progress.HighestCampaignStage + 1, 1, 60);
            _sim = BuildLobbyShowcaseSim(_selectedStage);
            _board.BindSim(_sim);

            if (!string.IsNullOrEmpty(auditDir))
            {
                _isAuditMode = true;
                if (HasArg("-capsule"))
                    PortraitViewport.SetSimulatedSafeInsets(74f, 38f);
                StartCoroutine(RunAuditCaptureRoutine(auditDir));
            }
            else if (isStudioHarness)
            {
                _isAuditMode = true;
                _isStudioHarnessMode = true;
                _state = ScreenState.Title;
                _board.SetLobbyPresentation(true);
                _hud.ShowTitle(_progress, _selectedStage, true);
                RefreshLobbyUi();
            }
            else
            {
                _state = ScreenState.Splash;
                _hud.HideAllForBoot();
                EnsureLoadingScreen(boot: true);
                StartCoroutine(RunStudioMainBootRoutine());
            }
        }

        void EnsureLoadingScreen(bool boot)
        {
            if (_loading != null) return;
            _loading = LoadingScreen.Open(transform, PortraitViewport.PhoneRoot, boot);
        }

        void DismissLoadingImmediate()
        {
            if (_loading != null)
            {
                _loading.HideImmediate();
                _loading = null;
            }
        }

        /// <summary>
        /// 工作室标准主启动主线（100% 接入 PublishLoadingView + PublishAuthClient 统一登录 + CloudSync 双向云档 + LiveOps v2 + GameManage 版本门控 + 延后微信隐私门）：
        /// - 微信真机端从 86% 无缝接管原生封面，首帧落屏后才调 WxLoadingPage.Hide()，0 黑闪、0 两次加载感；
        /// - 严格完成身份认证（OpenID / UnionID / JWT）与首帧云档合入后再平滑淡出进主大厅，杜绝未登录游客空档闪屏！
        /// </summary>
        IEnumerator RunStudioMainBootRoutine()
        {
            bool isWx = CloudBackend.IsWechatRuntime;
            PlatformService.BootMilestone("first_frame");

            CloudSync.Imported += OnCloudProgressImported;
            CloudSync.WipedRemotely += OnCloudWipedRemotely;
            LiveOpsClient.Updated += OnLiveOpsUpdated;
            GameManage.ReleaseControlChanged += OnReleaseControlChanged;

            // Stage 1: 等待微信 SDK 回调并完成统一登录（PublishAuthClient.Login -> [Identity] 日志 + UnionID + JWT）
            _loading?.SetFill(isWx ? 0.88f : 0.24f, "正在验证主公身份...");
            float wxWait = 0f;
            while (!PlatformService.WxSdkReady && wxWait < 2.0f)
            {
                wxWait += Time.unscaledDeltaTime;
                yield return null;
            }

            bool authDone = false;
            string authErr = null;
            StartCoroutine(CloudBackend.EnsureToken(err =>
            {
                authErr = err;
                authDone = true;
            }));
            float authElapsed = 0f;
            while (!authDone && authElapsed < 4.5f)
            {
                authElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            PlatformService.BindAnalyticsUser(CloudBackend.UserId);
            PlatformService.BootMilestone("login_ready", new Dictionary<string, object>
            {
                { "auth_ok", authDone && string.IsNullOrEmpty(authErr) && !string.IsNullOrEmpty(CloudBackend.UserId) },
                { "union_ready", CloudBackend.UnionReady },
                { "elapsed_ms", Mathf.RoundToInt(authElapsed * 1000f) }
            });

            // Stage 2: 并行拉取云端存档（双向合并）+ LiveOps v2 热更配置
            _loading?.SetFill(isWx ? 0.93f : 0.62f, "正在同步云端军政存档...");
            bool cloudDone = false;
            CloudSync.Startup(() => cloudDone = true);
            LiveOpsClient.FetchAsync(this);

            float cloudElapsed = 0f;
            float maxCloudWait = Math.Min(CloudConfig.StartupTimeout, 4.5f);
            while (!cloudDone && cloudElapsed < maxCloudWait)
            {
                cloudElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            // 将云端拉回的最新存档原子加载进内存 Session（确保玩家一进主界面就看到真实云端战绩！）
            if (CloudSync.LastStartupWiped)
            {
                _session.ReplaceProgress(null, true);
                _progress = _session.Progress;
                _activeCampaignStageNum = 1;
            }
            else
            {
                var synced = SaveManager.Load();
                if (synced != null)
                {
                    _session.ReplaceProgress(synced, false);
                    _progress = _session.Progress;
                    _activeCampaignStageNum = Mathf.Clamp(_progress.HighestCampaignStage + 1, 1, 60);
                }
            }

            if (LiveOpsClient.Current != null)
            {
                _session.ApplyLiveOpsConfig(LiveOpsClient.Current);
                PlatformService.SetConfigVersion(LiveOpsClient.Current.configVersion);
            }

            // 使用真实已认证 UserId 拉取演武档案与战榜
            _net.FetchProfile(PlatformService.LocalUid, _progress.NickName, ok =>
            {
                if (ok && _net.CachedProfile != null)
                {
                    _progress.Trophies = Mathf.Max(_progress.Trophies, _net.CachedProfile.trophies);
                    _progress.MatchesWon = Mathf.Max(_progress.MatchesWon, _net.CachedProfile.wins);
                    _session.CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                    if (_state == ScreenState.Title) RefreshLobbyUi();
                }
            });

            // Stage 3: 在 Loading 封面背后完成旗舰主大厅装配，随后等待最短展示时长并平滑淡出
            _loading?.SetFill(0.98f, "点兵出征");
            _state = ScreenState.Title;
            _audio.SetBgmMode(BgmMode.Lobby);
            _board.SetLobbyPresentation(true);
            _hud.ShowTitle(_progress, _selectedStage, _net != null && _net.IsOnline);
            RefreshLobbyUi();
            _loading?.BringToFront();

            if (_loading != null)
            {
                yield return _loading.WaitMin();
                _loading.SetFill(1f, "点兵出征");
                yield return _loading.FadeOut();
                _loading = null;
            }

            PlatformService.BootMilestone("hud_interactive");
            CheckVersionGateAndNotice();

            // 微信隐私保护授权与转发菜单严格延后至 Loading 退场后触发，零打断首屏加载体验
            yield return null;
            CloudBackend.InitShareMenu();
            PlatformService.OpenPrivacyContract(this, null);
        }

        void OnReleaseControlChanged(ReleaseControlInfo info)
        {
            CheckVersionGateAndNotice();
        }

        void CheckVersionGateAndNotice()
        {
            var gate = GameManage.EvaluateVersionGate();
            if (!gate.Allowed && _hud != null)
            {
                string msg = !string.IsNullOrEmpty(gate.Notice) ? gate.Notice : "检测到新版本，请重启小游戏更新体验！";
                _hud.ShowToastBanner(msg, 4.5f);
            }
        }

        void OnDestroy()
        {
            CloudSync.Imported -= OnCloudProgressImported;
            CloudSync.WipedRemotely -= OnCloudWipedRemotely;
            LiveOpsClient.Updated -= OnLiveOpsUpdated;
            GameManage.ReleaseControlChanged -= OnReleaseControlChanged;
            SaveManager.LiveSnapshotProvider = null;
        }

        void OnLiveOpsUpdated(LiveOpsConfigPayload cfg)
        {
            if (_session != null && cfg != null)
            {
                _session.ApplyLiveOpsConfig(cfg);
                if (_state == ScreenState.Title) RefreshLobbyUi();
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !_isAuditMode)
                CloudSync.FlushNow("app_pause");
        }

        void OnCloudProgressImported()
        {
            if (_session == null) return;
            var latest = SaveManager.Load();
            _session.ReplaceProgress(latest, false);
            _progress = _session.Progress;
            if (_state == ScreenState.Title) RefreshLobbyUi();
        }

        void OnCloudWipedRemotely()
        {
            if (_session == null) return;
            _session.ReplaceProgress(null, true);
            _progress = _session.Progress;
            _activeCampaignStageNum = 1;
            _isArenaMode = false;
            if (_state == ScreenState.Title)
            {
                _hud.ShowTitle(_progress, 0, _net.IsOnline);
                RefreshLobbyUi();
            }
        }

        void RefreshLobbyUi()
        {
            if (_hud == null || _session == null) return;
            _progress = _session.Progress;
            _hud.RefreshTitleStateV10(_session, _net != null && _net.IsOnline, _isArenaMode);
        }

        bool EnsureFeatureOrToast(FeatureId fid)
        {
            if (_session.IsFeatureUnlocked(fid)) return true;
            var d = FeatureRegistry.Get(fid);
            _audio.Play("sfx_click", 0.5f);
            _hud.ShowToastBanner($"尚未解锁【{d.Name}】：{d.UnlockHint}");
            return false;
        }

        void RouteToFeature(FeatureId fid, int subTabOrEntityId)
        {
            if (!EnsureFeatureOrToast(fid)) return;
            if (_state != ScreenState.Title)
            {
                _activeRoomId = "";
                _state = ScreenState.Title;
                _audio.SetBgmMode(BgmMode.Lobby);
                _sim = BuildLobbyShowcaseSim(_selectedStage);
                _board.BindSim(_sim);
                _board.SetLobbyPresentation(true);
                _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
                RefreshLobbyUi();
            }
            switch (fid)
            {
                case FeatureId.Shop:
                    _hud.ShowShopModal(_session);
                    break;
                case FeatureId.Deck:
                    _hud.ShowDeckV10Modal(_session, false);
                    if (subTabOrEntityId >= 0 && subTabOrEntityId < MasterCatalog.Cards.Length)
                        _hud.ShowCardDetailV10(_session, subTabOrEntityId);
                    break;
                case FeatureId.ArtifactHall:
                    _hud.ShowDeckV10Modal(_session, true);
                    break;
                case FeatureId.Territory:
                case FeatureId.RoyalExpansion:
                    _hud.ShowTerritoryV10Modal(_session);
                    break;
                case FeatureId.QuestHub:
                    _hud.ShowQuestHubV10Modal(_session, Mathf.Clamp(subTabOrEntityId, 0, 2));
                    break;
                case FeatureId.Arena:
                    _isArenaMode = true;
                    RefreshLobbyUi();
                    if (subTabOrEntityId == 1) _hud.ShowTrophyRoadModal(_session);
                    break;
                case FeatureId.Campaign:
                case FeatureId.EndlessConquest:
                default:
                    _hud.ShowCampaignV10Modal(_session);
                    break;
            }
        }

        void BindSessionAndHudEvents()
        {
            _session.Events.PowerChanged += (from, to) =>
            {
                if (to > from && !_isAuditMode) _hud.ShowPowerSurge(from, to);
            };
            _session.Events.FeatureUnlocked += fid =>
            {
                if (!_isAuditMode)
                {
                    _audio.Play("sfx_unlock_ceremony", 0.90f);
                    _hud.ShowFeatureUnlockCeremony(fid);
                }
            };

            // ==================== 1. 大厅模式切换 / 出征 / 战役选关 / 奖杯之路 ====================
            _hud.OnToggleBattleMode += arena =>
            {
                _audio.Play("sfx_click", 0.7f);
                if (arena && !EnsureFeatureOrToast(FeatureId.Arena)) return;
                _isArenaMode = arena;
                RefreshLobbyUi();
            };

            _hud.OnStartStage += idx =>
            {
                if (idx < 0)
                {
                    int previewIdx = -idx - 1;
                    _selectedStage = Mathf.Clamp(previewIdx, 0, GameDefs.Stages.Length - 1);
                    _sim = BuildLobbyShowcaseSim(_selectedStage);
                    _board.BindSim(_sim);
                    _board.SetLobbyPresentation(true);
                    RefreshLobbyUi();
                    return;
                }
                if (!_isArenaMode)
                {
                    int nextStage = Mathf.Clamp(_progress.HighestCampaignStage + 1, 1, 60);
                    StartCampaignBattle(nextStage, false);
                }
                else
                {
                    if (!_session.TryConsumeArenaTicket(out string tMsg))
                    {
                        _audio.Play("sfx_click", 0.5f);
                        _hud.ShowToastBanner(tMsg);
                        return;
                    }
                    RefreshLobbyUi();
                    BeginOnlineMatchmake(idx, "quick", "");
                }
            };

            _hud.OnOpenCampaign += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowCampaignV10Modal(_session);
            };

            _hud.OnStartCampaignStage += stageNum =>
            {
                _audio.Play("sfx_click", 0.8f);
                StartCampaignBattle(stageNum, false);
            };

            _hud.OnSweepCampaignStage += stageNum =>
            {
                if (_session.TrySweepCampaignStage(stageNum, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.88f);
                    PlatformService.VibrateLight();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnApplyBossCounterDeck += stageNum =>
            {
                var st = MasterCatalog.GetCampaignStage(stageNum);
                string msg = _session.ApplyRecommendedCounterDeck(st);
                _audio.PlayUpgradeChime();
                RefreshLobbyUi();
                _hud.ShowToastBanner(msg);
            };

            _hud.OnOpenTrophyRoad += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowTrophyRoadModal(_session);
            };

            _hud.OnClaimTrophyMilestone += idx =>
            {
                if (_session.TryClaimTrophyMilestone(idx, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.90f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnRefillArenaTicketsAd += () =>
            {
                PlatformService.ShowRewardedAd("arena_ticket_refill", () =>
                {
                    if (_session.TryRefillArenaTicketsViaAd(out var msg))
                    {
                        _audio.Play("sfx_coin", 0.88f);
                        RefreshLobbyUi();
                        _hud.ShowToastBanner(msg);
                    }
                    else
                    {
                        _hud.ShowToastBanner(msg);
                    }
                });
            };

            // ==================== 2. 4 槽真实倒计时军匣 ====================
            _hud.OnClickTimedChest += slotIdx =>
            {
                if (slotIdx < 0 || slotIdx >= _progress.TimedChests.Length) return;
                var slot = _progress.TimedChests[slotIdx];
                if (slot.IsEmpty)
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("空军匣槽 · 赢得战役或演武即可自动掉落！");
                    return;
                }
                if (slot.IsReady(_session.NowUtcSec))
                {
                    int tier = slot.Tier;
                    if (_session.TryOpenTimedChest(slotIdx, false, out var rew, out var msg))
                    {
                        _lastChestReward = rew;
                        _lastChestTier = tier;
                        _audio.Play("sfx_chest_open", 0.92f);
                        PlatformService.VibrateMedium();
                        RefreshLobbyUi();
                        _hud.ShowTimedChestUnboxV10(rew, tier, _progress.DailyDoubleChestCount < 3);
                    }
                }
                else if (slot.IsCounting)
                {
                    PlatformService.ShowRewardedAd("chest_speedup", () =>
                    {
                        if (_session.TrySpeedupChestViaAd(slotIdx, out var msg))
                        {
                            _audio.Play("sfx_epic_pull", 0.85f);
                            RefreshLobbyUi();
                            _hud.ShowToastBanner(msg);
                        }
                    });
                }
                else
                {
                    if (_session.TryStartChestUnlock(slotIdx, out var msg))
                    {
                        _audio.Play("sfx_build_snap", 0.8f);
                        RefreshLobbyUi();
                        _hud.ShowToastBanner(msg);
                    }
                    else
                    {
                        PlatformService.ShowRewardedAd("chest_speedup", () =>
                        {
                            if (_session.TrySpeedupChestViaAd(slotIdx, out var sMsg))
                            {
                                _audio.Play("sfx_epic_pull", 0.85f);
                                RefreshLobbyUi();
                                _hud.ShowToastBanner(sMsg);
                            }
                        });
                    }
                }
            };

            _hud.OnDoubleLastChestAd += () =>
            {
                if (_lastChestReward == null || _progress.DailyDoubleChestCount >= 3)
                {
                    _hud.ShowToastBanner("今日军匣双倍次数已用完（3/3）");
                    return;
                }
                PlatformService.ShowRewardedAd("chest_double", () =>
                {
                    if (_lastChestReward == null || _progress.DailyDoubleChestCount >= 3) return;
                    _progress.DailyDoubleChestCount++;
                    _session.RecordAdWatched("chest_double");
                    _session.GrantReward(RewardSource.TimedChest, _lastChestReward);
                    _audio.Play("sfx_gacha_gold_flip", 0.92f);
                    PlatformService.VibrateMedium();
                    _hud.MarkTimedChestDoubledV10(_lastChestReward);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner("★ 军匣战利品已双倍入库！");
                });
            };

            _hud.OnClaimEmergencyAirdropAd += () =>
            {
                if (_sim == null || _sim.IsFinished || _sim.EmergencyAirdropClaimed) return;
                PlatformService.ShowRewardedAd("emergency_airdrop", () =>
                {
                    if (_sim != null && _sim.TryClaimEmergencyAirdropViaAd())
                    {
                        _session.RecordAdWatched("emergency_airdrop");
                        _audio.Play("sfx_epic_pull", 0.94f);
                        PlatformService.VibrateMedium();
                        _hud.ShowToastBanner("★ 紧急军饷空投到位：+120军饷 · 倍兵12秒！");
                        FlushSimEvents();
                    }
                });
            };

            // ==================== 3. 坊市商城 / 招贤 5 幕抽卡 / 每日观影阶梯 ====================
            _hud.OnOpenShop += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.Shop)) return;
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowShopModal(_session);
            };

            _hud.OnBuyShopSlot += slotIdx =>
            {
                if (_session.TryBuyShopSlot(slotIdx, out var msg))
                {
                    _audio.Play("sfx_coin", 0.85f);
                    PlatformService.VibrateLight();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnRefreshShopAd += () =>
            {
                PlatformService.ShowRewardedAd("shop_refresh", () =>
                {
                    if (_session.TryRefreshShopViaAd(out var msg))
                    {
                        _audio.Play("sfx_stratagem", 0.85f);
                        RefreshLobbyUi();
                        _hud.ShowToastBanner(msg);
                    }
                    else _hud.ShowToastBanner(msg);
                });
            };

            _hud.OnGachaPull += (isArtifact, count) =>
            {
                if (_session.TryGachaPull(isArtifact, count, out var items, out var msg))
                {
                    _audio.Play("sfx_gacha_charge", 0.88f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowGachaCeremony(items, isArtifact, false);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnClaimAdMilestone += tierIdx =>
            {
                if (_session.TryClaimDailyAdMilestone(tierIdx, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.92f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            // ==================== 4. 24 卡牌库 / 96 符文 / 6 宝物馆 ====================
            _hud.OnOpenDeck += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.Deck)) return;
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowDeckV10Modal(_session, false);
            };

            _hud.OnSelectDeckPreset += presetIdx =>
            {
                if (_session.TrySelectDeckPreset(presetIdx))
                {
                    _audio.Play("sfx_click", 0.75f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner($"已切换至阵容预设 #{presetIdx + 1}！");
                }
            };

            _hud.OnSetDeckSlot += (slotIdx, cardId) =>
            {
                if (_session.TrySetDeckSlot(slotIdx, cardId, out var msg))
                {
                    _audio.Play("sfx_build_snap", 0.85f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnUpgradeCardV10 += cardId =>
            {
                if (_session.TryUpgradeCard(cardId, out var msg))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnUpgradeRuneV10 += (cardId, runeSlot) =>
            {
                if (_session.TryUpgradeRune(cardId, runeSlot, out var msg))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateLight();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnEquipArtifact += artId =>
            {
                if (_session.TryEquipArtifact(artId, out var msg))
                {
                    _audio.Play("sfx_build_snap", 0.88f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnUpgradeArtifact += artId =>
            {
                if (_session.TryUpgradeArtifact(artId, out var msg))
                {
                    _audio.PlayUpgradeChime();
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            // ==================== 5. 60 格九州领地 / 挂机征收 / 王城扩建 / 军务枢纽 ====================
            _hud.OnOpenTerritory += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.Territory)) return;
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowTerritoryV10Modal(_session);
            };

            _hud.OnUnlockTerritoryV10 += () =>
            {
                if (_session.TryUnlockNextTerritoryTile(out var mystery, out var msg))
                {
                    _audio.Play("sfx_territory_unlock", 0.92f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnRoyalExpansionV10 += () =>
            {
                if (_session.TryRoyalExpansion(out var rew, out var msg))
                {
                    _audio.Play("sfx_territory_unlock", 0.95f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnClaimIdleTerritory += doubled =>
            {
                if (doubled)
                {
                    PlatformService.ShowRewardedAd("offline_territory_2x", () =>
                    {
                        if (_session.TryClaimIdleTerritory(true, out var rew, out var msg))
                        {
                            _audio.Play("sfx_chest_open", 0.90f);
                            RefreshLobbyUi();
                            _hud.ShowToastBanner(msg);
                        }
                        else _hud.ShowToastBanner(msg);
                    });
                }
                else if (_session.TryClaimIdleTerritory(false, out var rew, out var msg))
                {
                    _audio.Play("sfx_coin", 0.88f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else _hud.ShowToastBanner(msg);
            };

            _hud.OnPromoteMilitaryRank += () =>
            {
                if (_session.TryPromoteMilitaryRank(out var msg))
                {
                    _audio.Play("sfx_unlock_ceremony", 0.94f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnShareBattleReport += () =>
            {
                _audio.Play("sfx_epic_pull", 0.90f);
                PlatformService.ShareToFriend();
                if (_session.TryClaimDailyBattleReportShare(out var msg))
                {
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else _hud.ShowToastBanner(msg);
            };

            _hud.OnActivateFriendAssist += () =>
            {
                if (_session.TryActivateFriendAssist("微信盟友", out var msg))
                {
                    _audio.Play("sfx_unlock_ceremony", 0.88f);
                    PlatformService.VibrateLight();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.55f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnOpenQuestHub += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.QuestHub)) return;
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowQuestHubV10Modal(_session, 0);
            };

            _hud.OnOpenSevenDay += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.QuestHub)) return;
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowQuestHubV10Modal(_session, 1);
            };

            _hud.OnOpenSeasonPass += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.QuestHub)) return;
                _audio.Play("sfx_click", 0.75f);
                _hud.ShowQuestHubV10Modal(_session, 3);
            };

            _hud.OnOpenArtifacts += () =>
            {
                if (!EnsureFeatureOrToast(FeatureId.ArtifactHall)) return;
                _audio.Play("sfx_click", 0.7f);
                _hud.ShowDeckV10Modal(_session, true);
            };

            _hud.OnClaimDailyQuest += idx =>
            {
                if (_session.TryClaimDailyQuest(idx, out var rew, out var msg))
                {
                    _audio.Play("sfx_coin", 0.88f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else _hud.ShowToastBanner(msg);
            };

            _hud.OnClaimDailyActiveChest += idx =>
            {
                if (_session.TryClaimDailyActiveChest(idx, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.92f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else _hud.ShowToastBanner(msg);
            };

            _hud.OnClaimSevenDayTask += idx =>
            {
                if (_session.TryClaimSevenDayTask(idx, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.94f);
                    PlatformService.VibrateMedium();
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else _hud.ShowToastBanner(msg);
            };

            _hud.OnClaimAchievement += idx =>
            {
                if (_session.TryClaimAchievement(idx, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.90f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else _hud.ShowToastBanner(msg);
            };

            _hud.OnRedeemGiftCode += code =>
            {
                if (_session.TryRedeemGiftCode(code, out var msg))
                {
                    _audio.Play("sfx_gacha_gold_flip", 0.90f);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnUnlockSeasonPassAd += () =>
            {
                PlatformService.ShowRewardedAd("season_pass_unlock", () =>
                {
                    if (_session.TryUnlockSeasonPassAdvanceViaAd(out var msg))
                    {
                        _audio.Play("sfx_unlock_ceremony", 0.94f);
                        PlatformService.VibrateMedium();
                        RefreshLobbyUi();
                        _hud.RefreshQuestHubV10Modal(_session);
                        _hud.ShowToastBanner(msg);
                    }
                    else _hud.ShowToastBanner(msg);
                });
            };

            _hud.OnClaimSeasonPassTier += (tierNum, advanced) =>
            {
                if (_session.TryClaimSeasonPassTier(tierNum, advanced, out var rew, out var msg))
                {
                    _audio.Play("sfx_chest_open", 0.92f);
                    PlatformService.VibrateLight();
                    RefreshLobbyUi();
                    _hud.RefreshQuestHubV10Modal(_session);
                    _hud.ShowToastBanner(msg);
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner(msg);
                }
            };

            _hud.OnQuestJumpToFeature += (fid, subTab) =>
            {
                _audio.Play("sfx_click", 0.7f);
                RouteToFeature(fid, subTab);
            };

            // ==================== 6. 个人中心 / 战榜 / 好友房 / GM 调试与物理清档 ====================
            _hud.OnOpenProfile += () =>
            {
                _audio.Play("sfx_click", 0.7f);
                PlatformService.VibrateLight();
                _hud.ShowProfileHub(_progress);
            };

            _hud.OnNickUpdated += cleanNick =>
            {
                if (string.IsNullOrWhiteSpace(cleanNick)) return;
                _progress.NickName = cleanNick;
                _session.CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                RefreshLobbyUi();
            };

            _hud.OnGmCommand += (cmd, arg) =>
            {
                if (!Gm.Allowed) return;
                string msg = _session.ExecuteGmCommand(cmd, arg);
                _audio.PlayUpgradeChime();
                RefreshLobbyUi();
                _hud.ShowToastBanner(msg);
            };

            _hud.OnGmWipeSave += () =>
            {
                if (!Gm.Allowed || !Gm.HasPermission("wipe")) return;
                string freshJson = JsonUtility.ToJson(SaveMigrator.CreateFreshProgress(_session.NowUtcSec));
                CloudSync.WipeRemoteAndLocal(freshJson, (ok, msg) =>
                {
                    _session.ReplaceProgress(null, true);
                    _progress = _session.Progress;
                    _activeCampaignStageNum = 1;
                    _isArenaMode = false;
                    _hud.ShowTitle(_progress, 0, _net.IsOnline);
                    RefreshLobbyUi();
                    _hud.ShowToastBanner(ok ? "★ 本地双槽与云端已物理清空，重置回第 1 关！" : $"本地已清零（{msg}）");
                });
            };

            _hud.OnToggleBgm += () =>
            {
                bool next = !_audio.BgmMuted;
                _audio.SetBgmMuted(next);
                _progress.BgmMuted = next;
                _session.CommitMutation(MutationFlags.Save);
                _audio.Play("sfx_click", 0.65f);
                _hud.RefreshProfileHub(_progress);
            };

            _hud.OnToggleSfx += () =>
            {
                bool next = !_audio.SfxMuted;
                _audio.SetSfxMuted(next);
                _progress.SfxMuted = next;
                _session.CommitMutation(MutationFlags.Save);
                if (!next) _audio.Play("sfx_click", 0.75f);
                _hud.RefreshProfileHub(_progress);
            };

            _hud.OnToggleHaptic += () =>
            {
                _progress.HapticEnabled = !_progress.HapticEnabled;
                PlatformService.HapticEnabled = _progress.HapticEnabled;
                _session.CommitMutation(MutationFlags.Save);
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
                PlatformService.OpenPrivacyContract(this, () => _hud.ShowToastBanner("隐私保护协议已确认生效！"));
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
                if (!EnsureFeatureOrToast(FeatureId.FriendRoom)) return;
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
                _audio.SetBgmMode(BgmMode.Lobby);
                _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
                RefreshLobbyUi();
            };

            // ==================== 7. 局内操作 / 升星 / 拆迁 / 当日倍速 / 战败破壁 ====================
            _hud.OnUpgradeBuilding += coord =>
            {
                if (_sim == null || !_sim.Grid.TryGetValue(coord, out var cell) || cell.Building == null) return;
                int need = _sim.GetBuildingUpgradeCost(cell.Building);
                if (need <= 0)
                {
                    _hud.ShowToastBanner("该建筑已达 3★ 满阶！");
                    return;
                }
                if (_sim.TryUpgradeBuilding(coord, out int spent))
                {
                    _hud.SpawnGoldPurseDelta(-spent);
                    _hud.ShowBuildingInspector(cell.Building, _progress, _sim);
                    FlushSimEvents();
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    PlatformService.VibrateLight();
                    int diff = Mathf.Max(1, need - Mathf.FloorToInt(_sim.PlayerGold));
                    coord.ToWorldXZ(out float bx, out float bz);
                    _hud.SpawnFloatText(new Vector3(bx, 1.0f, bz), $"升星差 {diff} 金", new Color(1f, 0.46f, 0.36f, 1f), 25);
                }
            };

            _hud.OnDemolishBuilding += coord =>
            {
                if (_sim != null && _sim.TryDemolishBuilding(coord, out int refund))
                {
                    _audio.Play("sfx_coin", 0.86f);
                    PlatformService.VibrateLight();
                    _hud.HideBuildingInspector();
                    _hud.ShowToastBanner($"已拆迁并返还 +{refund} 军饷，前线战略格已腾出！");
                    FlushSimEvents();
                }
                else
                {
                    _audio.Play("sfx_click", 0.45f);
                    _hud.ShowToastBanner("主城或最后一座建筑不可拆迁");
                }
            };

            _hud.OnRerollStratagemGold += () =>
            {
                if (_sim == null || !_sim.IsPausedForStratagem) return;
                PlatformService.ShowRewardedAd("stratagem_reroll_gold", () =>
                {
                    if (_sim.RerollStratagemsForGoldViaAd())
                    {
                        _session.RecordAdWatched("stratagem_reroll_gold");
                        _audio.Play("sfx_gacha_gold_flip", 0.90f);
                        _hud.ShowStratagemModal(_sim.PendingStratagems);
                        _hud.ShowToastBanner("★ 观礼重抽成功：必出双金传说锦囊！");
                    }
                });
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
                PlatformService.ShowRewardedAd("victory_double_wood", () =>
                {
                    int baseW = _sim != null ? Math.Max(45, _sim.Stage.RewardWood) : 100;
                    if (_session.TryClaimVictoryDoubleWoodViaAd(baseW, out int bonusW, out var msg))
                    {
                        _audio.Play("sfx_epic_pull", 0.92f);
                        _hud.MarkDoubleRewardClaimed();
                        _hud.ShowToastBanner(msg);
                    }
                    else _hud.ShowToastBanner(msg);
                });
            };

            _hud.OnToggleSpeed += () =>
            {
                if (_sim != null && _sim.IsLivePeerPvp)
                {
                    _hud.ShowToastBanner("双人实时联机锁定 1.0× 同步节奏！");
                    return;
                }
                if (_speedMult > 1.2f)
                {
                    _speedMult = 1f;
                    _audio.Play("sfx_click", 0.7f);
                    return;
                }
                if (_progress.IsSpeedPrivilegeActive(_session.NowUtcSec, _session.TodayDayKey))
                {
                    _speedMult = 1.5f;
                    _audio.Play("sfx_click", 0.75f);
                }
                else
                {
                    PlatformService.ShowRewardedAd("battle_speed_daily", () =>
                    {
                        string msg = _session.ActivateDailySpeedPrivilegeViaAd();
                        _speedMult = 1.5f;
                        _audio.Play("sfx_epic_pull", 0.85f);
                        _hud.ShowToastBanner(msg);
                    });
                }
            };

            _hud.OnToggleAudio += () =>
            {
                bool nextMute = !_audio.BgmMuted;
                _audio.SetBgmMuted(nextMute);
                _audio.SetSfxMuted(nextMute);
                _progress.BgmMuted = nextMute;
                _progress.SfxMuted = nextMute;
                _session.CommitMutation(MutationFlags.Save);
            };

            _hud.OnCastUltimate += () =>
            {
                if (_sim != null && _sim.TryCastUltimate())
                    FlushSimEvents();
            };

            _hud.OnClickMerge += (a, b) =>
            {
                if (_sim != null && _sim.TryMergeBarracks(a, b))
                    FlushSimEvents();
            };

            _hud.OnChooseStratagem += (idx, takeAll) =>
            {
                if (takeAll)
                {
                    PlatformService.ShowRewardedAd("stratagem_take_all", () =>
                    {
                        if (_sim.ChooseStratagem(0, true))
                        {
                            _session.RecordAdWatched("stratagem_take_all");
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
                _audio.SetBgmMode(BgmMode.Lobby);
                _sim = BuildLobbyShowcaseSim(_selectedStage);
                _board.BindSim(_sim);
                _board.SetLobbyPresentation(true);
                _hud.ShowTitle(_progress, _selectedStage, _net.IsOnline);
                RefreshLobbyUi();
            };

            _hud.OnReplayOrNext += revenge =>
            {
                _audio.Play("sfx_click", 0.8f);
                if (revenge)
                {
                    PlatformService.ShowRewardedAd("defeat_revenge", () =>
                    {
                        _session.RecordAdWatched("defeat_revenge");
                        if (!_isArenaMode) StartCampaignBattle(_activeCampaignStageNum, true);
                        else StartBattle(_selectedStage, true, "", "host", Environment.TickCount, false, _sim?.Opponent, null);
                    });
                }
                else if (!_isArenaMode)
                {
                    int nextStage = Mathf.Clamp(_progress.HighestCampaignStage + 1, 1, 60);
                    StartCampaignBattle(nextStage, false);
                }
                else
                {
                    BeginOnlineMatchmake(_selectedStage, "quick", "");
                }
            };

            _hud.OnRescueJump += (fid, entityId) =>
            {
                _audio.Play("sfx_click", 0.75f);
                RouteToFeature(fid, entityId);
            };

            _hud.OnRescueRevengeAd += () =>
            {
                PlatformService.ShowRewardedAd("defeat_revenge", () =>
                {
                    _session.RecordAdWatched("defeat_revenge");
                    if (!_isArenaMode) StartCampaignBattle(_activeCampaignStageNum, true);
                    else StartBattle(_selectedStage, true, "", "host", Environment.TickCount, false, _sim?.Opponent, null);
                });
            };
        }

        BattleSim BuildLobbyShowcaseSim(int stageIdx)
        {
            var s = new BattleSim(GameDefs.Stages[Mathf.Clamp(stageIdx, 0, GameDefs.Stages.Length - 1)], _progress, 4242);
            for (int k = 0; k < 110; k++) { s.Step(0.1f); s.Events.Clear(); }
            return s;
        }

        void StartCampaignBattle(int stageNum1Based, bool revengeBoost)
        {
            _isArenaMode = false;
            _activeCampaignStageNum = Math.Max(1, stageNum1Based);
            _activeRoomId = "";
            _lastPeerSeq = 0;
            _syncInFlight = false;
            _syncTimer = 0f;
            _speedMult = _progress.IsSpeedPrivilegeActive(_session.NowUtcSec, _session.TodayDayKey) ? 1.5f : 1f;

            var cDef = MasterCatalog.GetCampaignStage(_activeCampaignStageNum);
            _selectedStage = cDef.MapVariant % GameDefs.Stages.Length;
            _state = ScreenState.Battle;
            _sim = BattleSim.CreateForCampaign(cDef, _progress, Environment.TickCount ^ (_activeCampaignStageNum * 997), revengeBoost);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, 36);
            _audio.SetBgmMode(BgmMode.Battle);
            if (cDef.IsBossStage) _audio.Play("sfx_boss_horn", 0.92f);
            else _audio.Play("sfx_build_snap", 0.85f);
            PlatformService.TrackLevelStart(_activeCampaignStageNum, cDef.Title);

            if (revengeBoost)
                _hud.ShowToastBanner("★ 天命复仇！开局满怒宝物 +60 军饷！");
            else if (cDef.IsBossStage)
                _hud.ShowToastBanner($"⚠ 城主 Boss【{cDef.BossName}】坐镇！{cDef.BossHint}", 3.4f);
            else if (_sim.WinStreakGoldBonus > 0)
                _hud.ShowToastBanner($"★ {_progress.WinStreak}连胜气势！开局额外 +{_sim.WinStreakGoldBonus} 军饷 · 抢先建粮仓合营！", 3.0f);
            else
                _hud.ShowToastBanner($"第 {cDef.StageNumber} 关【{cDef.Title}】· 抢先合营2★争夺中立据点！");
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
            _hud.ShowMatchmakingSearching(mode == "friend" ? "正在连接好友联机房…" : "正在连接云端公平演武寻敌…", roomCode);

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
                RefreshLobbyUi();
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
                    RefreshLobbyUi();
                    _hud.ShowToastBanner("等待超时，已关闭好友房");
                    yield break;
                }
            }

            int mapIdx = Mathf.Clamp(matched.mapVariant, 0, GameDefs.Stages.Length - 1);
            var opp = matched.opponent ?? new PvpOpponentInfo { nickName = "逍遥张辽", trophies = 1040, rankName = "白银校尉", power = _session.CurrentPower };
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
            _speedMult = isLivePeer ? 1f : (_progress.IsSpeedPrivilegeActive(_session.NowUtcSec, _session.TodayDayKey) ? 1.5f : 1f);

            _state = ScreenState.Battle;
            _sim = BattleSim.CreateForFairArena(_selectedStage, _progress, opponent, seed, isLivePeer, ghosts, false);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, _net.LastPingMs > 0 ? _net.LastPingMs : 48);
            _audio.SetBgmMode(BgmMode.Battle);
            _audio.Play("sfx_build_snap", 0.85f);
            PlatformService.TrackLevelStart(_selectedStage, _sim.Stage.Title);

            if (revengeBoost)
                _hud.ShowToastBanner("天命复仇！开局满怒宝物 +60 军饷！");
            else if (isLivePeer)
                _hud.ShowToastBanner($"实时联机开战！对手：{opponent.nickName}（战力已启用公平封印！）");
            else
                _hud.ShowToastBanner("公平演武开战！先抢粮仓滚军饷 · 合营2★控中立据点！");
        }

        void Update()
        {
            PortraitViewport.TickFit();
            if (_isAuditMode)
            {
                if (_isStudioHarnessMode)
                {
                    if (_state == ScreenState.Title)
                        _hud?.TickLobbyIdle(Time.unscaledDeltaTime);
                    else if (_state == ScreenState.Battle && _sim != null && !_sim.IsFinished)
                    {
                        float dtAudit = Mathf.Min(0.05f, Time.unscaledDeltaTime);
                        _sim.Step(dtAudit);
                        FlushSimEvents();
                        _board?.SyncVisuals(dtAudit);
                        _hud?.SyncBattleHud(_sim, 1.5f, false, false);
                    }
                }
                return;
            }

            if (_state == ScreenState.Splash)
            {
                return;
            }

            if (_state == ScreenState.Title || _state == ScreenState.Matchmaking)
            {
                _hud.TickLobbyIdle(Time.unscaledDeltaTime);
                return;
            }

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
                    int offerCost = (_sim.Grid.TryGetValue(coord, out var preCell) && preCell.PlayerOffer != SlotOfferKind.None)
                        ? GameDefs.OfferCost(preCell.PlayerOffer) : 0;
                    if (_sim.TryBuildAt(coord))
                    {
                        _hud.HideBuildingInspector();
                        if (offerCost > 0) _hud.SpawnGoldPurseDelta(-offerCost);
                        FlushSimEvents();
                    }
                    else if (_sim.Grid.TryGetValue(coord, out var cell))
                    {
                        if (cell.Building != null && cell.Building.Faction == Faction.Player)
                        {
                            _board.TriggerHexTapRipple(coord, 0.55f);
                            _audio.Play("sfx_click", 0.6f);
                            _hud.ShowBuildingInspector(cell.Building, _progress, _sim);
                        }
                        else if (cell.PlayerOffer != SlotOfferKind.None)
                        {
                            int need = GameDefs.OfferCost(cell.PlayerOffer);
                            if (_sim.PlayerGold < need)
                            {
                                _board.TriggerTokenDenyShake(coord);
                                _audio.Play("sfx_click", 0.52f);
                                PlatformService.VibrateLight();
                                coord.ToWorldXZ(out float x, out float z);
                                int shortBy = Mathf.Max(1, need - Mathf.FloorToInt(_sim.PlayerGold));
                                _hud.SpawnFloatText(new Vector3(x, 0.85f, z), $"差 {shortBy} 金", new Color(1f, 0.46f, 0.36f, 1f), 25);
                            }
                        }
                        else
                        {
                            _board.TriggerHexTapRipple(coord, 0.32f);
                            _hud.HideBuildingInspector();
                        }
                    }
                }
                else
                {
                    _hud.HideBuildingInspector();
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
                                _audio.PlayHeroVoiceForCard(ev.CardId, ev.UnitKind);
                                PlatformService.VibrateMedium();
                                _hud.ShowToastBanner($"★ 欧气爆棚！建出【{ev.Label}】！");
                            }
                            else
                            {
                                _audio.Play("sfx_build_snap", 0.82f);
                                PlatformService.VibrateLight();
                            }
                            if (ev.BuildingKind == BuildingKind.Barracks && ev.Rarity >= Rarity.Rare)
                                _hud.SpawnCardRevealPopup(new Vector3(ev.X, 0.6f, ev.Z), ev.UnitKind, ev.Rarity, ev.StarLevel, ev.CardId);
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
                            _hud.SpawnFlyingCoinArc(new Vector3(ev.X, 0.5f, ev.Z), 3, ev.Value);
                        }
                        break;
                    case SimEventKind.Merged2Star:
                        if (ev.Faction == Faction.Player)
                        {
                            _audio.PlayMergeStar(ev.StarLevel);
                            PlatformService.VibrateMedium();
                            bool isDirectGoldUpgrade = ev.Value > 0;
                            string mergeBanner = isDirectGoldUpgrade
                                ? (ev.StarLevel >= 3 ? $"★ 无双满阶！{ev.Label} 攻血暴涨！" : $"★ 原地升阶！{ev.Label} 攻血暴涨！")
                                : (ev.StarLevel >= 3 ? $"★ 无双觉醒！{ev.Label} 暴击破阵 · 腾出1格！" : $"★ 合营升星！{ev.Label} 攻血暴涨 · 腾出1格！");
                            _hud.ShowToastBanner(mergeBanner);
                            _hud.SpawnCardRevealPopup(new Vector3(ev.X, 0.7f, ev.Z), ev.UnitKind, Rarity.Legendary, ev.StarLevel, ev.CardId);
                        }
                        break;
                    case SimEventKind.LegendaryWaveArrived:
                        _audio.DuckBgm(1.6f, 0.28f);
                        _audio.Play("sfx_epic_pull", 0.96f);
                        PlatformService.VibrateMedium();
                        _hud.ShowHeroCutIn("传奇名将 常山赵云", "神营传奇暴率28% · 前线空降神营250！", UnitKind.ShuZhaoYun, 2.6f);
                        break;
                    case SimEventKind.FeverClimaxStarted:
                        _audio.SetBgmMode(BgmMode.Fever);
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
                    case SimEventKind.HeroSkillCast:
                        _audio.PlayHeroStrike(ev.UnitKind);
                        if (ev.Faction == Faction.Player)
                        {
                            _audio.PlayHeroVoiceForCard(ev.CardId, ev.UnitKind);
                            if (!string.IsNullOrEmpty(ev.Label))
                                _hud.SpawnCounterPopup(new Vector3(ev.X, 1.05f, ev.Z), $"★{ev.Label}!", true);
                        }
                        break;
                    case SimEventKind.CounterHit:
                        if (!string.IsNullOrEmpty(ev.Label))
                            _hud.SpawnCounterPopup(new Vector3(ev.TargetX, 1.02f, ev.TargetZ), ev.Label, false);
                        break;
                    case SimEventKind.UltimateCast:
                        if (ev.Faction == Faction.Player)
                        {
                            _audio.PlayArtifactUltimate(ev.ArtifactId);
                            _audio.PlayHeroVoice(ev.ArtifactId == ArtifactId.ImperialSeal ? "vo_ult_seal" : "vo_ult_chibi", true);
                            PlatformService.VibrateMedium();
                            _hud.ClearCardReveals();
                        }
                        else
                        {
                            _audio.Play("sfx_boss_horn", 0.85f);
                        }
                        string ultMsg = !string.IsNullOrEmpty(ev.Label) ? $"★ 主公宝物【{ev.Label}】威震沙场！" : "★ 主公大招【赤壁火船】烈焰焚江！";
                        _hud.ShowToastBanner(ev.Faction == Faction.Player ? ultMsg : $"⚠ {ev.Label}");
                        break;
                    case SimEventKind.LandmarkCaptured:
                        _audio.PlayLandmarkCaptured(ev.Faction == Faction.Player);
                        if (ev.Faction == Faction.Player) PlatformService.VibrateMedium();
                        if (!string.IsNullOrEmpty(ev.Label)) _hud.ShowToastBanner(ev.Label, 2.6f);
                        break;
                    case SimEventKind.EmergencyAirdropReady:
                        _audio.Play("sfx_stratagem", 0.72f);
                        _hud.ShowToastBanner("★ 战局吃紧！左下角【紧急空投】已就绪，可随时观礼翻盘！", 2.8f);
                        break;
                    case SimEventKind.StratagemOpened:
                        _audio.Play("sfx_stratagem", 0.85f);
                        _hud.ShowStratagemModal(_sim.PendingStratagems);
                        break;
                    case SimEventKind.StratagemApplied:
                        _hud.ShowToastBanner(ev.Faction == Faction.Enemy ? ev.Label : $"锦囊生效：【{ev.Label}】");
                        break;
                    case SimEventKind.MatchEnded:
                        bool won = ev.Faction == Faction.Player;
                        if (!_isAuditMode)
                        {
                            _session.RecordBattleOutcome(_sim.IsFairArenaMode, _activeCampaignStageNum, won, _sim.MergeCountInMatch, _sim.UltimateCastCountInMatch, _sim.IsWeekendFairMode);
                            PlatformService.TrackLevelEnd(_sim.IsFairArenaMode ? _selectedStage : _activeCampaignStageNum, won, _sim.ElapsedTime, _sim.MergeCountInMatch);
                            if (_net != null && _sim.IsFairArenaMode)
                            {
                                _net.ReportResult(_activeRoomId, PlatformService.LocalUid, _progress.NickName, _sim, resp =>
                                {
                                    if (resp != null && resp.ok && resp.profile != null)
                                    {
                                        _progress.Trophies = Mathf.Max(_progress.Trophies, resp.profile.trophies);
                                        _session.CommitMutation(MutationFlags.Save);
                                    }
                                });
                            }
                            CloudSync.FlushNow("match_ended");
                        }
                        _audio.DuckBgm(2.2f, 0.22f);
                        _audio.Play(won ? "sfx_victory" : "sfx_defeat", 0.95f);
                        if (won) _audio.PlayHeroVoice("vo_victory", true);
                        if (won)
                        {
                            _hud.ShowResultModal(_sim, _progress);
                        }
                        else
                        {
                            var rescue = _session.DiagnoseDefeatRescue(_activeCampaignStageNum);
                            _hud.ShowDefeatRescueModal(_sim, _session, rescue);
                        }
                        break;
                }
            }
            _sim.Events.Clear();
        }

        // ==================== v1.0.0 全覆盖 19 态双分辨率实机 GPU 截图验收流程 ====================

        IEnumerator RunAuditCaptureRoutine(string outDir)
        {
            Directory.CreateDirectory(outDir);
            long fixedNow = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            yield return null;
            PortraitViewport.TickFit();
            yield return new WaitForEndOfFrame();

            // 1. v2.0 工作室统一 PublishLoadingView 合规启动屏
            _hud.HideAllForBoot();
            EnsureLoadingScreen(boot: true);
            _loading.SetProgressForInspect(0.78f, "正在同步云端军政存档...");
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "00_splash.png"));
            DismissLoadingImmediate();

            // 2. 新手第 0 关 FTUE 渐进解锁态（验真：锁标 ≤5 字、0 锁态红点泄漏、非阻塞引导条！）
            var freshSess = new GameSession(SaveMigrator.CreateFreshProgress(fixedNow), 2026);
            freshSess.NowUtcSecProvider = () => fixedNow;
            freshSess.Progress.TimedChests[0].UnlockAtUtcSec = fixedNow + 600L;
            _session = freshSess;
            _progress = freshSess.Progress;
            _sim = BuildLobbyShowcaseSim(0);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(true);
            _hud.ShowTitle(_progress, 0, true);
            _hud.RefreshTitleStateV10(freshSess, true, false);
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "00_ftue_start.png"));

            // 3. 完整成长态（D7 中盘账号：全殿堂解锁、24卡多解、6宝物多解、28格领地、4槽军匣）
            var richSess = new GameSession(SaveMigrator.CreateFreshProgress(fixedNow), 2026);
            richSess.NowUtcSecProvider = () => fixedNow;
            richSess.ExecuteGmCommand("unlock_all_ftue", 1);
            richSess.ExecuteGmCommand("unlock_all_cards", 1);
            richSess.ExecuteGmCommand("unlock_all_artifacts", 1);
            richSess.Progress.HighestCampaignStage = 22;
            richSess.Progress.WinStreak = 3;
            richSess.Progress.BestWinStreak = 5;
            richSess.Progress.Trophies = 1480;
            richSess.Progress.Coins = 6850;
            richSess.Progress.Wood = 2460;
            richSess.Progress.Jade = 1680;
            richSess.Progress.Scrolls = 420;
            richSess.Progress.TerritoryTilesUnlocked = 26;
            richSess.Progress.MilitaryRank = 5;
            richSess.Progress.WeeklyEndlessScore = 460;
            richSess.Progress.LastIdleClaimUtcSec = fixedNow - 18000L;
            richSess.Progress.LoginDays = 5;
            richSess.Progress.DailyAdWatchCount = 4;
            richSess.Progress.DailyActivePoints = 65;
            richSess.Progress.DailyQuestProgress[0] = 3;
            richSess.Progress.DailyQuestProgress[1] = 2;
            richSess.Progress.DailyQuestProgress[2] = 2;
            richSess.Progress.TimedChests[0] = new ChestSlotData { Tier = 3, DurationSec = 10800, UnlockAtUtcSec = fixedNow - 10 };
            richSess.Progress.TimedChests[1] = new ChestSlotData { Tier = 2, DurationSec = 3600, UnlockAtUtcSec = fixedNow + 1425 };
            richSess.Progress.TimedChests[2] = new ChestSlotData { Tier = 1, DurationSec = 900, UnlockAtUtcSec = 0 };
            richSess.Progress.TimedChests[3] = new ChestSlotData();
            richSess.Progress.OwnedCards[4].Level = 8; // 关羽 Lv.8（前2符文解锁）
            richSess.Progress.OwnedCards[4].RuneLevels[0] = 3;
            richSess.Progress.OwnedCards[4].RuneLevels[1] = 2;
            // 编入 6 大兵种原型完整阵容（步盾/连弩/铁骑/重甲/谋士/无双 + 粮仓 + 投石台），直观验真六边形沙盘千营各异的立体辨识度！
            richSess.Progress.ActiveDeck.CardIds[0] = 11; // 屯田粮仓
            richSess.Progress.ActiveDeck.CardIds[1] = 17; // 霹雳投石台
            richSess.Progress.ActiveDeck.CardIds[2] = 0;  // 蜀汉枪兵（步兵营）
            richSess.Progress.ActiveDeck.CardIds[3] = 2;  // 诸葛连弩（神射靶场营）
            richSess.Progress.ActiveDeck.CardIds[4] = 5;  // 常山赵云（战马铁骑厩）
            richSess.Progress.ActiveDeck.CardIds[5] = 4;  // 武圣关羽（虎将武圣殿）
            richSess.Progress.ActiveDeck.CardIds[6] = 15; // 周瑜（奇门谋士坛）
            richSess.Progress.ActiveDeck.CardIds[7] = 22; // 飞将吕布（无双霸主殿）
            richSess.CommitMutation(MutationFlags.All);

            _session = richSess;
            _progress = richSess.Progress;

            // 3A. 5 格旗舰大厅
            _hud.ShowTitle(_progress, 0, true);
            _hud.RefreshTitleStateV10(richSess, true, false);
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "01_title_lobby.png"));

            // 3B. 坊市商城 + 观影阶梯 + 双抽卡匣
            _hud.ShowShopModal(richSess);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "02_shop_gacha.png"));

            // 3C. 5 幕名将十连抽仪式（静态验收开 instantReveal=true 验真全部 10 卡 + 紫变金逆转金标签！）
            richSess.TryGachaPull(false, 10, out var gItems, out _);
            if (gItems != null && gItems.Count > 0) gItems[0].FakeOutReversal = true;
            _hud.ShowGachaCeremony(gItems, false, true);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "03_gacha_ceremony.png"));

            // 3D. 24 卡牌库 + 8 槽自由构筑 + 实时羁绊条
            _hud.ShowDeckV10Modal(richSess, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "04_deck24_roster.png"));

            // 3E. 单卡 6 维 + 4 档真实符文树详情
            _hud.ShowCardDetailV10(richSess, 4);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "05_card_detail_runes.png"));

            // 3F. 6 件主公宝物馆
            _hud.ShowDeckV10Modal(richSess, true);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "06_artifact_hall.png"));

            // 3G. 60 格交互式螺旋六边形九州领地 + 12h 挂机税赋
            _hud.ShowTerritoryV10Modal(richSess);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "07_territory_60hex.png"));

            // 3H. 军务枢纽：每日活跃 5 宝箱 + 8 日常
            _hud.ShowQuestHubV10Modal(richSess, 0);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "08_quest_hub_daily.png"));

            // 3I. 军务枢纽：开国真 7 日
            _hud.ShowQuestHubV10Modal(richSess, 1);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "09_quest_hub_7day.png"));

            // 3J. 九州名城 6 章 60 关战役 + 城主 Boss 情报与克制换阵
            _hud.ShowCampaignV10Modal(richSess, 25);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "10_campaign_60stage.png"));

            // 3K. 24 档奖杯之路
            _hud.ShowTrophyRoadModal(richSess);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "11_trophy_road.png"));

            // 3L. 纯净主公个人中心（零云同步/Debug杂钮！）
            _hud.ShowProfileHub(_progress);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "12_profile_hub.png"));
            _hud.HideProfileModal();

            // 4. 局内实拍（第 3 章赤壁双桥 3D 跨江石桥地形 + 6 大兵种差异化建筑 + 名将主动特技光效 + 2★ 鎏金战旗！）
            var bossStage = MasterCatalog.GetCampaignStage(25);
            _sim = BattleSim.CreateForCampaign(bossStage, _progress, 5150, false);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, 42);
            bool upgradedOne = false;
            for (int step = 0; step < 480 && !_sim.IsFinished; step++)
            {
                if (step < 465) _sim.Events.Clear();
                if (!upgradedOne && step >= 220 && _sim.PlayerGold >= 80f)
                {
                    for (int bi = 0; bi < _sim.Buildings.Count; bi++)
                    {
                        var bb = _sim.Buildings[bi];
                        if (bb.Faction == Faction.Player && bb.Kind == BuildingKind.Barracks && bb.StarLevel == 1)
                        {
                            if (_sim.TryUpgradeBuilding(bb.Coord, out _)) { upgradedOne = true; break; }
                        }
                    }
                }
                if (step % 8 == 2) AuditSmartBuild(preferAdjacentMerge: true, doAutoMerge: false);
                _sim.Step(0.1f);
                if (step >= 320 && upgradedOne && _sim.MergePairs.Count >= 1) break;
            }
            FlushSimEvents();
            _hud.ClearCardReveals();
            _hud.ClearFlyingOrbs();
            _hud.HideToastBanner();
            _hud.HideBuildingInspector();
            _board.SyncVisuals(0.04f);
            _hud.SyncBattleHud(_sim, 1.5f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "13_battle_mid.png"));

            // 4B. 0.35s L3 活体动效像素差帧
            for (int m = 0; m < 7; m++) { _sim.Step(0.05f); _board.SyncVisuals(0.05f); }
            _hud.SyncBattleHud(_sim, 1.5f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "14_battle_motion_delta.png"));

            // 5. 局内建筑原地升星与拆迁视察栏实拍（已彻底取消打断节奏的局内三选一肉鸽暂停弹窗！）
            for (int bi = 0; bi < _sim.Buildings.Count; bi++)
            {
                var bb = _sim.Buildings[bi];
                if (bb.Faction == Faction.Player && bb.Kind == BuildingKind.Barracks && bb.StarLevel >= 2)
                {
                    _hud.ShowBuildingInspector(bb, _progress, _sim);
                    break;
                }
            }
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1.5f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "15_building_upgrade_bar.png"));
            _hud.HideBuildingInspector();

            // 6. MVP 攻城大捷结算弹窗
            if (_sim.IsPausedForStratagem) { _sim.ChooseStratagem(0, true); _hud.HideStratagemModal(); }
            if (!_sim.IsFinished) _sim.ResolveByScoreNow();
            _sim.Events.Clear();
            _hud.ShowResultModal(_sim, _progress);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "16_result_victory.png"));

            // 7. 战败 Top-2 破壁诊断弹窗
            var rescueList = richSess.DiagnoseDefeatRescue(25);
            _hud.ShowDefeatRescueModal(_sim, richSess, rescueList);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "17_defeat_rescue.png"));

            // 8. 新手首战 3 步无阻塞高亮靶环引导（第 1 关 100 军饷开局，验真①点建粮仓！）
            _hud.HideAllV10Modals();
            _hud.HideAllMetaModals();
            var stage1Def = MasterCatalog.GetCampaignStage(1);
            _sim = BattleSim.CreateForCampaign(stage1Def, freshSess.Progress, 1001, false);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(false);
            _hud.ShowBattle(_sim, 28);
            _sim.Step(0.15f);
            _board.SyncVisuals(0.05f);
            _hud.SyncBattleHud(_sim, 1f, false, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "18_first_battle_guide.png"));

            // 9. 旗舰 4 槽军匣开箱庆贺仪式（名将立绘 + 碎片 + 铜钱木材残卷 + 观礼双倍 2× 按钮！）
            _sim = BuildLobbyShowcaseSim(0);
            _board.BindSim(_sim);
            _board.SetLobbyPresentation(true);
            _hud.ShowTitle(richSess.Progress, 0, true);
            _hud.RefreshTitleStateV10(richSess, true, false);
            var sampleChestRew = new RewardBundle
            {
                Coins = 680, Wood = 240, Scrolls = 25, CardId = 22, CardFragments = 12,
                Summary = "鎏金军匣：吕布×12 + 铜钱680 + 木材240 + 残卷25"
            };
            _hud.ShowTimedChestUnboxV10(sampleChestRew, 3, true);
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "19_chest_unbox_2x.png"));

            Debug.Log("[Audit] 21/21 Style A v1.1.0 industry-top screenshots captured -> " + outDir);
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
            }
            HexCoord best = default;
            int bestScore = int.MinValue;
            foreach (var kv in _sim.Grid)
            {
                var off = kv.Value.PlayerOffer;
                if (off == SlotOfferKind.None) continue;
                int cost = GameDefs.OfferCost(off);
                if (_sim.PlayerGold < cost) continue;
                int score = kv.Key.R * 10 + (off == SlotOfferKind.Barracks250 ? 45 : off == SlotOfferKind.Barracks100 ? 30 : off == SlotOfferKind.Barracks50 ? 22 : 10);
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
