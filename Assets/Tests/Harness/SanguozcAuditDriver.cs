#if STUDIO_TEST_HARNESS
using System;
using System.Collections;
using System.Collections.Generic;
using SanGuo.Game;
using SanGuo.Sim;
using Studio.TestHarness;
using UnityEngine;

namespace Sanguozc.TestHarness
{
    /// <summary>
    /// 《三国占城令》（code_5）v2.5 行业顶级 4 层双分辨率实机审美 + 长线系统巡检驱动（22 场景 × 双分辨率 = 44 屏）：
    /// - 仅在编译宏 STUDIO_TEST_HARNESS 与命令行 -studio-audit 触发，生产包与微信小游戏包 0 字节侵入；
    /// - 全覆盖启动页、FTUE、大厅、坊市/十连抽、24卡/符文/宝物、60格领地/军衔、军务4子页签（含S1赛季战令）、
    ///   60关战役、奖杯之路、个人中心、赤壁双桥实战（0.35s 动效活力）、升星视察、胜负结算、首战引导与开箱仪式。
    /// </summary>
    public sealed class SanguozcAuditDriver : IAestheticAuditDriver
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachIfAuditMode()
        {
            if (!DualResAuditRunner.HasCliAuditFlag(out string outDir, out string profile, out bool capsule))
                return;
            DualResAuditRunner.StartAudit(new SanguozcAuditDriver(), outDir, profile, capsule);
        }

        public string ProjectName => "三国占城令 (code_5)";
        public float DesignWidth => PortraitViewport.DesignW;
        public float DesignHeight => PortraitViewport.DesignH;

        public ArtStyleProfile GetArtStyleProfile() => new ArtStyleProfile
        {
            styleName = "porcelain_jade_miniature_diorama",
            description = "Style A 瓷玉微缩沙盘国潮三国：60% 舒缓青玉台基与水域、30% 阵营中景建筑、10% 鎏金高亮焦距，严禁大面积刺眼纯白或霓虹过曝。",
            maxPureWhiteRatio = 0.22f,
            maxNeonGlareRatio = 0.12f,
            minStageLuminanceSpan = 0.30f,
            minStageFigureGroundSep = 0.04f,
            enforceTextContrast = true,
            minReadableFontDesignPx = 22f,
        };

        private long _fixedNow;
        private GameSession _freshSess;
        private GameSession _richSess;

        public IEnumerator WaitUntilGameReady()
        {
            int guard = 0;
            while ((GameApp.I == null || GameApp.I.AuditHud == null || PortraitViewport.PhoneRoot == null) && guard < 180)
            {
                guard++;
                yield return null;
            }
            for (int i = 0; i < 6; i++) yield return null;

            _fixedNow = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeSeconds();
            BuildAuditSessions();
        }

        public RectTransform ResolvePhoneRoot() => PortraitViewport.PhoneRoot;

        public void ConfigureResolutionProfile(string profileName, bool simulateCapsule, float simulatedCapsuleBottomPx)
        {
            float bottomSafePx = simulateCapsule ? Screen.height * 0.028f : 0f;
            PortraitViewport.SetSimulatedSafeInsets(simulateCapsule ? simulatedCapsuleBottomPx : 0f, bottomSafePx);
        }

        private void BuildAuditSessions()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();

            _freshSess = new GameSession(SaveMigrator.CreateFreshProgress(_fixedNow), 2026, cfg);
            _freshSess.NowUtcSecProvider = () => _fixedNow;
            _freshSess.Progress.TimedChests[0].UnlockAtUtcSec = _fixedNow + 600L;

            _richSess = new GameSession(SaveMigrator.CreateFreshProgress(_fixedNow), 2026, cfg);
            _richSess.NowUtcSecProvider = () => _fixedNow;
            _richSess.ExecuteGmCommand("unlock_all_ftue", 1);
            _richSess.ExecuteGmCommand("unlock_all_cards", 1);
            _richSess.ExecuteGmCommand("unlock_all_artifacts", 1);
            var p = _richSess.Progress;
            p.HighestCampaignStage = 22;
            p.WinStreak = 3;
            p.BestWinStreak = 5;
            p.Trophies = 1480;
            p.Coins = 6850;
            p.Wood = 2460;
            p.Jade = 1680;
            p.Scrolls = 420;
            p.TerritoryTilesUnlocked = 26;
            p.MilitaryRank = 5;
            p.WeeklyEndlessScore = 460;
            p.SeasonPassExp = 360; // S1 赛季战令第 3 阶
            p.SeasonPassAdvUnlocked = true;
            p.LastIdleClaimUtcSec = _fixedNow - 18000L;
            p.LoginDays = 5;
            p.DailyAdWatchCount = 4;
            p.DailyActivePoints = 65;
            p.DailyQuestProgress[0] = 3;
            p.DailyQuestProgress[1] = 2;
            p.DailyQuestProgress[2] = 2;
            p.TimedChests[0] = new ChestSlotData { Tier = 3, DurationSec = 10800, UnlockAtUtcSec = _fixedNow - 10 };
            p.TimedChests[1] = new ChestSlotData { Tier = 2, DurationSec = 3600, UnlockAtUtcSec = _fixedNow + 1425 };
            p.TimedChests[2] = new ChestSlotData { Tier = 1, DurationSec = 900, UnlockAtUtcSec = 0 };
            p.TimedChests[3] = new ChestSlotData();
            p.OwnedCards[4].Level = 8;
            p.OwnedCards[4].RuneLevels[0] = 3;
            p.OwnedCards[4].RuneLevels[1] = 2;
            p.ActiveDeck.CardIds[0] = 11;
            p.ActiveDeck.CardIds[1] = 17;
            p.ActiveDeck.CardIds[2] = 0;
            p.ActiveDeck.CardIds[3] = 2;
            p.ActiveDeck.CardIds[4] = 5;
            p.ActiveDeck.CardIds[5] = 4;
            p.ActiveDeck.CardIds[6] = 15;
            p.ActiveDeck.CardIds[7] = 22;
            _richSess.CommitMutation(MutationFlags.All);
        }

        private DioramaHudView Hud => GameApp.I.AuditHud;

        public IReadOnlyList<AuditScenario> BuildScenarios() => new List<AuditScenario>
        {
            new AuditScenario
            {
                Id = "00_loading_screen",
                Label = "启动加载封面（唯一合规封面）",
                IsLoadingScreen = true,
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditShowSplash(0.78f); return Empty(); },
            },
            new AuditScenario
            {
                Id = "00_ftue_start",
                Label = "新手首屏（渐进解锁0红点泄漏）",
                IsGameplayStage = false,
                IsFtueStart = true,
                CheckMotionVitality = false,
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_freshSess, false); return Empty(); },
            },
            new AuditScenario
            {
                Id = "01_title_lobby",
                Label = "旗舰主大厅（5底栏+4槽军匣）",
                IsGameplayStage = false,
                CheckMotionVitality = false,
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); return Empty(); },
            },
            new AuditScenario
            {
                Id = "02_shop_gacha",
                Label = "军需坊市（奢华双卡匣+观影阶梯）",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowShopModal(_richSess); return Empty(); },
            },
            new AuditScenario
            {
                Id = "03_gacha_ceremony",
                Label = "五幕名将十连抽仪式",
                SettleFrames = 6,
                EnterRoutine = () =>
                {
                    GameApp.I.AuditEnterLobbyState(_richSess, false);
                    _richSess.TryGachaPull(false, 10, out var items, out _);
                    if (items != null && items.Count > 0) items[0].FakeOutReversal = true;
                    Hud.ShowGachaCeremony(items, false, true);
                    return Empty();
                },
            },
            new AuditScenario
            {
                Id = "04_deck24_roster",
                Label = "24将阵容牌库与羁绊条",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowDeckV10Modal(_richSess, false); return Empty(); },
            },
            new AuditScenario
            {
                Id = "05_card_detail_runes",
                Label = "名将6维与4档符文详情",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowDeckV10Modal(_richSess, false); Hud.ShowCardDetailV10(_richSess, 4); return Empty(); },
            },
            new AuditScenario
            {
                Id = "06_artifact_hall",
                Label = "6件主公宝物馆",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowDeckV10Modal(_richSess, true); return Empty(); },
            },
            new AuditScenario
            {
                Id = "07_territory_60hex",
                Label = "60格九州领地与军衔殿堂",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowTerritoryV10Modal(_richSess); return Empty(); },
            },
            new AuditScenario
            {
                Id = "08_quest_daily",
                Label = "军务·每日活跃5宝箱与8任务",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowQuestHubV10Modal(_richSess, 0); return Empty(); },
            },
            new AuditScenario
            {
                Id = "09_quest_7day",
                Label = "军务·开国七日盛典",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowQuestHubV10Modal(_richSess, 1); return Empty(); },
            },
            new AuditScenario
            {
                Id = "10_quest_achieve",
                Label = "军务·千秋成就与密令兑换",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowQuestHubV10Modal(_richSess, 2); return Empty(); },
            },
            new AuditScenario
            {
                Id = "11_season_pass",
                Label = "长线·S1赤壁14日纯IAA战令",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowQuestHubV10Modal(_richSess, 3); return Empty(); },
            },
            new AuditScenario
            {
                Id = "12_campaign_60stage",
                Label = "6章60关九州战役与Boss情报",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowCampaignV10Modal(_richSess, 25); return Empty(); },
            },
            new AuditScenario
            {
                Id = "13_trophy_road",
                Label = "演武24档奖杯之路与20人周末赛",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowTrophyRoadModal(_richSess); return Empty(); },
            },
            new AuditScenario
            {
                Id = "14_profile_hub",
                Label = "纯净主公个人中心与合规设置",
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterLobbyState(_richSess, false); Hud.ShowProfileHub(_richSess.Progress); return Empty(); },
            },
            new AuditScenario
            {
                Id = "15_battle_chibi_mid",
                Label = "实战·赤壁双3D石桥与8大名将技",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 8,
                ExtraWaitSec = 0.25f,
                EnterRoutine = () => EnterLiveBattleAndTick(),
            },
            new AuditScenario
            {
                Id = "16_building_upgrade_bar",
                Label = "实战·兵营升星与拆迁视察栏",
                IsGameplayStage = true,
                SettleFrames = 6,
                EnterRoutine = () =>
                {
                    GameApp.I.AuditEnterBattleState(_richSess, 25, true);
                    var sim = GameApp.I.AuditSim;
                    for (int bi = 0; bi < sim.Buildings.Count; bi++)
                    {
                        var bb = sim.Buildings[bi];
                        if (bb.Faction == Faction.Player && bb.Kind == BuildingKind.Barracks && bb.StarLevel >= 2)
                        {
                            Hud.ShowBuildingInspector(bb, _richSess.Progress, sim);
                            break;
                        }
                    }
                    return Empty();
                },
            },
            new AuditScenario
            {
                Id = "17_result_victory",
                Label = "结算·攻城大捷与微信晒战报",
                SettleFrames = 6,
                EnterRoutine = () =>
                {
                    GameApp.I.AuditEnterBattleState(_richSess, 25, true);
                    var sim = GameApp.I.AuditSim;
                    if (!sim.IsFinished) sim.ResolveByScoreNow();
                    Hud.ShowResultModal(sim, _richSess.Progress);
                    return Empty();
                },
            },
            new AuditScenario
            {
                Id = "18_defeat_rescue",
                Label = "结算·战败Top-2破壁诊断",
                SettleFrames = 6,
                EnterRoutine = () =>
                {
                    GameApp.I.AuditEnterBattleState(_richSess, 25, true);
                    var sim = GameApp.I.AuditSim;
                    var list = _richSess.DiagnoseDefeatRescue(25);
                    Hud.ShowDefeatRescueModal(sim, _richSess, list);
                    return Empty();
                },
            },
            new AuditScenario
            {
                Id = "19_first_battle_guide",
                Label = "新手首战3步无阻塞引导",
                IsGameplayStage = true,
                SettleFrames = 6,
                EnterRoutine = () => { GameApp.I.AuditEnterBattleState(_freshSess, 1, false); return Empty(); },
            },
            new AuditScenario
            {
                Id = "20_chest_unbox_2x",
                Label = "4槽军匣开箱仪式与双倍激励",
                SettleFrames = 6,
                EnterRoutine = () =>
                {
                    GameApp.I.AuditEnterLobbyState(_richSess, false);
                    var rew = new RewardBundle
                    {
                        Coins = 680, Wood = 240, Scrolls = 25, CardId = 22, CardFragments = 12,
                        Summary = "鎏金军匣：吕布×12 + 铜钱680 + 木材240"
                    };
                    Hud.ShowTimedChestUnboxV10(rew, 3, true);
                    return Empty();
                },
            },
        };

        private IEnumerator EnterLiveBattleAndTick()
        {
            GameApp.I.AuditEnterBattleState(_richSess, 25, true);
            yield return null;
            // 实时驱动 3 帧让 0.35s 动效活力探针捕获真实沙盘行军与波纹动画
            GameApp.I.AuditStepBattleFrame(0.05f);
        }

        private static IEnumerator Empty() { yield break; }
    }
}
#endif
