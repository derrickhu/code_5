using System;
using System.Collections;
using System.IO;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SanGuo.Game
{
    /// <summary>
    /// 《三国占城令》垂直切片 Demo 唯一运行时入口（零场景拖拽、自动挂载，彻底规避 Missing Script）。
    /// 支持两种运行模式：
    /// 1. 正常游玩模式（Mac/Editor/微信小游戏）：合规启动屏 → 活体3D沙盘主页 → 完整可玩三关战役与微创新闭环；
    /// 2. 自动化实机视觉门禁模式（命令行 -audit-shots <dir> [-capsule]）：自动驱动并抓取 6 个核心实机状态 PNG 供双分辨率目检！
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        enum ScreenState { Splash, Title, Battle }

        ScreenState _state = ScreenState.Splash;
        PlayerProgress _progress;
        BattleSim _sim;
        DioramaBoardView _board;
        DioramaHudView _hud;
        AudioManager _audio;

        int _selectedStage;
        float _speedMult = 1f;
        float _splashTimer;
        bool _isAuditMode;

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

            Camera cam = PortraitViewport.Init(transform, 5.45f);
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

            // 预加载第 1 关活体 3D 沙盘作为首页背景，一进游戏就能看见波光青瓷江水与微缩长城！
            _selectedStage = Mathf.Clamp(_progress.UnlockedStage, 0, GameDefs.Stages.Length - 1);
            _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress);
            _board.BindSim(_sim);

            string auditDir = GetArgValue("-audit-shots");
            if (!string.IsNullOrEmpty(auditDir))
            {
                _isAuditMode = true;
                bool simCapsule = HasArg("-capsule");
                if (simCapsule)
                    PortraitViewport.SetSimulatedSafeInsets(74f, 38f);
                StartCoroutine(RunAuditCaptureRoutine(auditDir));
            }
            else
            {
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
                    // 仅切换首页预览章节（刷新活体 3D 地图地形！）
                    int previewIdx = -idx - 1;
                    _selectedStage = Mathf.Clamp(previewIdx, 0, GameDefs.Stages.Length - 1);
                    _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress);
                    _board.BindSim(_sim);
                    _hud.RefreshTitleState(_progress);
                    return;
                }
                if (idx > _progress.UnlockedStage)
                {
                    _hud.ShowToastBanner("请先攻克前一章解锁本关！");
                    return;
                }
                StartBattle(idx, false);
            };

            _hud.OnUnlockTerritory += () =>
            {
                if (_progress.TryUnlockTerritoryTile())
                {
                    _audio.Play("sfx_epic_pull", 0.85f);
                    PlatformService.SaveProgress(_progress);
                    _hud.RefreshTitleState(_progress);
                    _hud.ShowToastBanner($"领地拓土成功！全军攻血+{Mathf.RoundToInt((_progress.TerritoryAtkMultiplier - 1f) * 100f)}%");
                }
                else
                {
                    _audio.Play("sfx_click", 0.5f);
                    _hud.ShowToastBanner("木材不足，打一局即可收获大量木材！");
                }
            };

            _hud.OnToggleSpeed += () =>
            {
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
                _state = ScreenState.Title;
                _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress);
                _board.BindSim(_sim);
                _hud.ShowTitle(_progress, _selectedStage);
            };

            _hud.OnReplayOrNext += revenge =>
            {
                _audio.Play("sfx_click", 0.8f);
                if (revenge)
                {
                    PlatformService.ShowRewardedAd("defeat_revenge", () => StartBattle(_selectedStage, true));
                }
                else
                {
                    int next = (_sim != null && _sim.Winner == Faction.Player && _selectedStage + 1 < GameDefs.Stages.Length)
                        ? _selectedStage + 1 : _selectedStage;
                    _selectedStage = next;
                    StartBattle(next, false);
                }
            };
        }

        void StartBattle(int stageIdx, bool revengeBoost)
        {
            _selectedStage = Mathf.Clamp(stageIdx, 0, GameDefs.Stages.Length - 1);
            _state = ScreenState.Battle;
            _sim = new BattleSim(GameDefs.Stages[_selectedStage], _progress, Environment.TickCount, revengeBoost);
            _board.BindSim(_sim);
            _hud.ShowBattle(_sim);
            _audio.Play("sfx_build_snap", 0.85f);
            PlatformService.TrackLevelStart(_selectedStage, _sim.Stage.Title);
            if (revengeBoost)
                _hud.ShowToastBanner("天命复仇生效！开局满怒火船 +100 军饷！");
            else
                _hud.ShowToastBanner("点击青瓷前沿令牌盲盒建营 · 相邻同营可 2 合 1 升星！");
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
                    _hud.ShowTitle(_progress, _selectedStage);
                }
                return;
            }

            if (_state == ScreenState.Title)
            {
                _board.SyncVisuals(Time.deltaTime);
                return;
            }

            // Battle 主循环
            HandleBoardTap();
            float dt = Time.deltaTime * _speedMult;
            _sim.Step(dt);
            FlushSimEvents();
            _board.SyncVisuals(Time.deltaTime);
            _hud.SyncBattleHud(_sim, _speedMult, _audio.BgmMuted);
        }

        void LateUpdate() => PortraitViewport.TickFit();

        void HandleBoardTap()
        {
            if (_sim == null || _sim.IsFinished || _sim.IsPausedForStratagem) return;
            if (!Input.GetMouseButtonDown(0)) return;

            // 点在 UI 按钮上时不穿透棋盘
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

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
                            _audio.Play("sfx_coin", 0.55f, 0.08f);
                            _hud.SpawnFloatText(new Vector3(ev.X, 1.15f, ev.Z), $"+{ev.Value}金", new Color(1f, 0.88f, 0.34f, 1f));
                        }
                        break;
                    case SimEventKind.Merged2Star:
                        _hud.ShowToastBanner($"★ 合营升星！{ev.Label} 战力+85% 腾出1格");
                        _hud.SpawnFloatText(new Vector3(ev.X, 1.4f, ev.Z), ev.Label, new Color(1f, 0.90f, 0.28f, 1f));
                        break;
                    case SimEventKind.ArrowFired:
                        _audio.PlayClashThrottled(true);
                        break;
                    case SimEventKind.UnitHit:
                        _audio.PlayClashThrottled(false);
                        break;
                    case SimEventKind.UltimateCast:
                        _hud.ShowToastBanner("★ 主公大招【赤壁火船】烈焰焚江！");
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
                        _audio.DuckBgm(2.2f, 0.22f);
                        _audio.Play(ev.Faction == Faction.Player ? "sfx_victory" : "sfx_defeat", 0.95f);
                        _hud.ShowResultModal(_sim, _progress);
                        break;
                }
            }
            _sim.Events.Clear();
        }

        // ==================== 实机 GPU 自动化 6 态双分辨率截图验收流程 ====================

        IEnumerator RunAuditCaptureRoutine(string outDir)
        {
            Directory.CreateDirectory(outDir);
            // 视觉验收永远使用纯净初始档案，确保双分辨率 100% 确定性对齐
            var auditProg = new PlayerProgress { Wood = 160, UnlockedStage = 0 };
            _progress = auditProg;

            yield return null;
            PortraitViewport.TickFit();
            yield return new WaitForEndOfFrame();

            // 态 1：业界标准合规启动屏（00_splash.png）
            _hud.ShowSplash(0.76f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "00_splash.png"));

            // 态 2：首页活体 3D 青瓷沙盘 + 九州领地 + 3 章战役选择（01_title_lobby.png）
            _sim = new BattleSim(GameDefs.Stages[0], auditProg, 4242, false);
            _board.BindSim(_sim);
            _hud.ShowTitle(auditProg, 0);
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "01_title_lobby.png"));

            // 态 3：赤壁双桥实战开局 + 前沿 6 档青瓷令牌 + 迷你长城灯笼 + 「★ 合营 2★」金钮（02_battle_opening.png）
            _hud.ShowBattle(_sim);
            for (int k = 0; k < 110; k++) _sim.Step(0.1f);
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "02_battle_opening.png"));

            // 态 4：中盘高潮 —— 触发 2★ 金龙合营升星 + 扩建前沿营地 + 双方大军跨双桥对撞与踩格翻绿（03_battle_mid_merge.png）
            if (_sim.MergePairs.Count > 0)
                _sim.TryMergeBarracks(_sim.MergePairs[0].Primary, _sim.MergePairs[0].Secondary);
            int builtCount = 0;
            for (int step = 0; step < 190 && !_sim.IsPausedForStratagem && !_sim.IsFinished; step++)
            {
                _sim.Step(0.1f);
                if (step % 55 == 20 && builtCount < 2)
                {
                    foreach (var kv in _sim.Grid)
                    {
                        if (kv.Value.PlayerOffer != SlotOfferKind.None && _sim.PlayerGold >= GameDefs.OfferCost(kv.Value.PlayerOffer))
                        {
                            if (_sim.TryBuildAt(kv.Key)) { builtCount++; break; }
                        }
                    }
                }
            }
            FlushSimEvents();
            _board.SyncVisuals(0.05f);
            _hud.SyncBattleHud(_sim, 1.5f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "03_battle_mid_merge.png"));

            // 态 5：第二章【虎牢单关】一夫当关窄桥激战至 2:00 触发「军师急报」3选1锦囊弹窗（04_stratagem_3pick.png）
            var stage2Sim = new BattleSim(GameDefs.Stages[1], auditProg, 7777, false);
            _sim = stage2Sim;
            _board.BindSim(_sim);
            _hud.ShowBattle(_sim);
            if (_sim.MergePairs.Count > 0)
                _sim.TryMergeBarracks(_sim.MergePairs[0].Primary, _sim.MergePairs[0].Secondary);
            int s2Built = 0;
            for (int k = 0; k < 660 && !_sim.IsPausedForStratagem && !_sim.IsFinished; k++)
            {
                if ((k == 90 || k == 240 || k == 420) && s2Built < 3)
                {
                    foreach (var kv in _sim.Grid)
                    {
                        if (kv.Value.PlayerOffer != SlotOfferKind.None && _sim.PlayerGold >= GameDefs.OfferCost(kv.Value.PlayerOffer))
                        {
                            if (_sim.TryBuildAt(kv.Key)) { s2Built++; break; }
                        }
                    }
                }
                _sim.Step(0.1f);
            }
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            _hud.SyncBattleHud(_sim, 1.5f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "04_stratagem_3pick.png"));

            // 态 6：【虎牢单关】三项全要生效 + 满怒释放【赤壁火船】烈焰焚江 + 前排敌格翡翠翻绿瞬间（05_merge_and_ultimate.png）
            if (_sim.IsPausedForStratagem)
            {
                _sim.ChooseStratagem(0, true);
                _hud.HideStratagemModal();
            }
            for (int k = 0; k < 25 && !_sim.IsFinished; k++)
                _sim.Step(0.1f);
            FlushSimEvents();
            // 演示主公满怒火船大招高光瞬间
            if (!_sim.UltimateReady)
                for (int k = 0; k < 60 && !_sim.UltimateReady && !_sim.IsFinished; k++) _sim.Step(0.1f);
            _sim.TryCastUltimate();
            FlushSimEvents();
            _board.SyncVisuals(0.16f);
            _hud.SyncBattleHud(_sim, 1.5f, false);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "05_merge_and_ultimate.png"));

            // 态 7：回到第一章【赤壁双桥】推进至胜利结算弹窗（06_result_victory.png）
            _sim = new BattleSim(GameDefs.Stages[0], auditProg, 4242, true);
            _board.BindSim(_sim);
            _hud.ShowBattle(_sim);
            if (_sim.MergePairs.Count > 0)
                _sim.TryMergeBarracks(_sim.MergePairs[0].Primary, _sim.MergePairs[0].Secondary);
            _sim.TryCastUltimate();
            for (int k = 0; k < 1200 && !_sim.IsFinished; k++)
            {
                if (_sim.IsPausedForStratagem) { _sim.ChooseStratagem(0, true); _hud.HideStratagemModal(); }
                if (k % 30 == 0)
                {
                    foreach (var kv in _sim.Grid)
                    {
                        if (kv.Value.PlayerOffer != SlotOfferKind.None && _sim.PlayerGold >= GameDefs.OfferCost(kv.Value.PlayerOffer))
                        {
                            if (_sim.TryBuildAt(kv.Key)) break;
                        }
                    }
                }
                _sim.Step(0.1f);
            }
            FlushSimEvents();
            _board.SyncVisuals(0.016f);
            yield return null;
            yield return CaptureFrame(Path.Combine(outDir, "06_result_victory.png"));

            Debug.Log("[Audit] 7/7 Style A screenshots captured -> " + outDir);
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
