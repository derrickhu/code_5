using System.Collections.Generic;
using SanGuo.Platform;
using SanGuo.Sim;
using UnityEngine;

namespace SanGuo.Game
{
    public enum BgmMode { Lobby = 0, Battle = 1, Fever = 2 }

    /// <summary>
    /// 《三国占城令》v1.0.0 22 轨商业声学音频管理器：
    /// - 加载全 22 轨母带精调资产（3 首 BGM：主大厅古筝曲/战斗主题曲/最后60s决战狂潮变奏 + 19 条高瞬态短 SFX）；
    /// - 传奇抽卡 / 2★3★合营 / 6宝物大招 / Boss登场 / 胜利结算自动触发 BGM Ducking 闪避；
    /// - 连点翻格与连续升卡支持 PlayCombo 递增升调；
    /// - 完整挂接微信来电中断、切后台/前台（WX.OnAudioInterruptionBegin/End + OnApplicationPause/Focus）与激励视频播放静音保护。
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        AudioSource _bgm;
        AudioSource _bgmFadeOut;
        AudioSource _sfx;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        float _bgmBaseVol = 0.42f;
        float _bgmCrossfadeT = 1f;
        float _duckTimer;
        float _duckFactor = 1f;
        float _lastFlipTime;
        int _flipCombo;
        float _lastClashTime;
        float _lastUpgradeTime;
        int _upgradeCombo;
        float _lastVoiceTime = -10f;
        bool _bgmMuted;
        bool _sfxMuted;
        bool _pausedByLifecycle;
        BgmMode _currentBgmMode = BgmMode.Lobby;

        public bool BgmMuted => _bgmMuted;
        public bool SfxMuted => _sfxMuted;

        public static AudioManager Create(Transform parent, bool bgmMuted, bool sfxMuted)
        {
            var go = new GameObject("AudioManager");
            go.transform.SetParent(parent, false);
            var mgr = go.AddComponent<AudioManager>();
            mgr.Init(bgmMuted, sfxMuted);
            return mgr;
        }

        void Init(bool bgmMuted, bool sfxMuted)
        {
            Instance = this;
            _bgmMuted = bgmMuted;
            _sfxMuted = sfxMuted;

            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.loop = true;
            _bgm.playOnAwake = false;

            _bgmFadeOut = gameObject.AddComponent<AudioSource>();
            _bgmFadeOut.loop = true;
            _bgmFadeOut.playOnAwake = false;
            _bgmFadeOut.volume = 0f;

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.loop = false;
            _sfx.playOnAwake = false;

            string[] names =
            {
                "bgm_lobby", "bgm_battle", "bgm_fever",
                "sfx_click", "sfx_build_snap", "sfx_tile_flip",
                "sfx_coin", "sfx_mystery_pop", "sfx_epic_pull", "sfx_merge_star",
                "sfx_arrow", "sfx_clash", "sfx_ultimate_fire", "sfx_stratagem",
                "sfx_victory", "sfx_defeat",
                "sfx_gacha_charge", "sfx_gacha_gold_flip", "sfx_chest_open",
                "sfx_territory_unlock", "sfx_boss_horn", "sfx_unlock_ceremony",
                "vo_guanyu", "vo_zhaoyun", "vo_lvbu", "vo_zhouyu",
                "vo_zhangfei", "vo_simayi", "vo_diaochan", "vo_zhangjiao",
                "vo_dianwei", "vo_ult_chibi", "vo_ult_seal", "vo_victory"
            };
            for (int i = 0; i < names.Length; i++)
            {
                var c = Resources.Load<AudioClip>("Sfx/" + names[i]);
                if (c != null) _clips[names[i]] = c;
            }

            SetBgmMode(BgmMode.Lobby);
            PlatformService.AudioShouldPause += OnPauseAudio;
            PlatformService.AudioShouldResume += OnResumeAudio;
        }

        void OnDestroy()
        {
            PlatformService.AudioShouldPause -= OnPauseAudio;
            PlatformService.AudioShouldResume -= OnResumeAudio;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) OnPauseAudio();
            else OnResumeAudio();
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) OnPauseAudio();
            else OnResumeAudio();
        }

        void OnPauseAudio()
        {
            _pausedByLifecycle = true;
            if (_bgm != null && _bgm.isPlaying) _bgm.Pause();
            if (_bgmFadeOut != null && _bgmFadeOut.isPlaying) _bgmFadeOut.Pause();
        }

        void OnResumeAudio()
        {
            _pausedByLifecycle = false;
            if (RewardGate.IsAdShowing) return;
            if (_bgm != null && !_bgmMuted && _bgm.clip != null && !_bgm.isPlaying)
                _bgm.UnPause();
        }

        public void SetBgmMode(BgmMode mode)
        {
            _currentBgmMode = mode;
            string key = mode == BgmMode.Fever ? "bgm_fever"
                       : mode == BgmMode.Battle ? "bgm_battle"
                       : "bgm_lobby";
            if (!_clips.TryGetValue(key, out var clip) || clip == null)
                _clips.TryGetValue("bgm_battle", out clip);
            if (clip == null || _bgm == null) return;
            if (_bgm.clip == clip && _bgm.isPlaying) return;

            // 双轨 0.65s 丝滑交错淡入淡出（Lobby -> Battle -> Fever 无缝衔接，彻底消除切歌咔哒声！）
            if (_bgm.clip != null && _bgm.isPlaying && _bgmFadeOut != null)
            {
                var tmp = _bgmFadeOut;
                _bgmFadeOut = _bgm;
                _bgm = tmp;
                _bgmCrossfadeT = 0f;
            }
            else
            {
                _bgmCrossfadeT = 1f;
            }

            _bgm.clip = clip;
            _bgm.volume = (_bgmMuted || _bgmCrossfadeT < 1f) ? 0f : _bgmBaseVol * _duckFactor;
            if (!_pausedByLifecycle && !RewardGate.IsAdShowing)
                _bgm.Play();
        }

        public void SetBgmMuted(bool muted)
        {
            _bgmMuted = muted;
            PlayerPrefs.SetInt("sanguozc_bgm_muted", muted ? 1 : 0);
            PlayerPrefs.Save();
            if (_bgm != null) _bgm.volume = muted ? 0f : _bgmBaseVol * _duckFactor;
        }

        public void SetSfxMuted(bool muted)
        {
            _sfxMuted = muted;
            PlayerPrefs.SetInt("sanguozc_sfx_muted", muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void DuckBgm(float duration = 1.2f, float factor = 0.28f)
        {
            _duckTimer = Mathf.Max(_duckTimer, duration);
            _duckFactor = Mathf.Min(_duckFactor, factor);
        }

        public void Play(string key, float volume = 0.85f, float pitchJitter = 0.04f)
        {
            if (_sfxMuted || _sfx == null || RewardGate.IsAdShowing) return;
            if (!_clips.TryGetValue(key, out var clip) || clip == null) return;
            _sfx.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _sfx.PlayOneShot(clip, volume);
        }

        public void PlayTileFlip()
        {
            float now = Time.unscaledTime;
            _flipCombo = (now - _lastFlipTime < 0.85f) ? Mathf.Min(_flipCombo + 1, 7) : 0;
            _lastFlipTime = now;
            if (_sfxMuted || _sfx == null || RewardGate.IsAdShowing || !_clips.TryGetValue("sfx_tile_flip", out var clip)) return;
            _sfx.pitch = 1f + _flipCombo * 0.055f;
            _sfx.PlayOneShot(clip, 0.72f);
        }

        public void PlayClashThrottled(bool isArrow)
        {
            float now = Time.unscaledTime;
            if (now - _lastClashTime < 0.13f) return;
            _lastClashTime = now;
            Play(isArrow ? "sfx_arrow" : "sfx_clash", isArrow ? 0.50f : 0.46f, 0.08f);
        }

        public void PlayHeroStrike(UnitKind kind)
        {
            if (_sfxMuted || _sfx == null || RewardGate.IsAdShowing) return;
            if (!_clips.TryGetValue("sfx_clash", out var clip) || clip == null) return;
            _sfx.pitch = kind == UnitKind.ShuGuanYu ? 0.78f : (kind == UnitKind.ShuZhaoYun ? 1.24f : 0.90f);
            _sfx.PlayOneShot(clip, 0.72f);
        }

        public void PlayUpgradeChime()
        {
            float now = Time.unscaledTime;
            _upgradeCombo = (now - _lastUpgradeTime < 2.2f) ? Mathf.Min(_upgradeCombo + 1, 6) : 0;
            _lastUpgradeTime = now;
            if (_sfxMuted || _sfx == null || RewardGate.IsAdShowing || !_clips.TryGetValue("sfx_epic_pull", out var clip)) return;
            _sfx.pitch = 1.0f + _upgradeCombo * 0.06f;
            _sfx.PlayOneShot(clip, 0.88f);
        }

        /// <summary>6 件主公宝物各自专属分层大招音效（含 BGM 自动闪避 Ducking）！</summary>
        public void PlayArtifactUltimate(ArtifactId aid)
        {
            DuckBgm(1.5f, 0.24f);
            switch (aid)
            {
                case ArtifactId.QingnangWood:
                    Play("sfx_unlock_ceremony", 0.92f, 0.02f);
                    Play("sfx_epic_pull", 0.65f, 0.03f);
                    break;
                case ArtifactId.QimenTeleport:
                    Play("sfx_gacha_charge", 0.90f, 0.02f);
                    Play("sfx_stratagem", 0.80f, 0.03f);
                    break;
                case ArtifactId.CharmScheme:
                    Play("sfx_epic_pull", 0.95f, 0.02f);
                    Play("sfx_unlock_ceremony", 0.65f, 0.03f);
                    break;
                case ArtifactId.ZhugeThunderDrum:
                    Play("sfx_boss_horn", 0.88f, 0.02f);
                    Play("sfx_merge_star", 0.85f, 0.02f);
                    break;
                case ArtifactId.ImperialSeal:
                    Play("sfx_gacha_gold_flip", 0.95f, 0.01f);
                    Play("sfx_ultimate_fire", 0.85f, 0.02f);
                    break;
                default:
                    Play("sfx_ultimate_fire", 0.95f, 0.02f);
                    break;
            }
        }

        public void PlayMergeStar(int starLevel)
        {
            DuckBgm(starLevel >= 3 ? 1.4f : 0.95f, 0.28f);
            Play("sfx_merge_star", 0.95f, 0.02f);
            if (starLevel >= 3) Play("sfx_gacha_gold_flip", 0.90f, 0.01f);
        }

        /// <summary>v1.0.7 12 轨高燃三国名将/大招短语音（内置 4.2s 防重叠冷切 + 自动 BGM Ducking！）。</summary>
        public void PlayHeroVoice(string voKey, bool force = false)
        {
            if (_sfxMuted || _sfx == null || RewardGate.IsAdShowing || string.IsNullOrEmpty(voKey)) return;
            float now = Time.unscaledTime;
            if (!force && now - _lastVoiceTime < 4.2f) return;
            if (!_clips.TryGetValue(voKey, out var clip) || clip == null) return;
            _lastVoiceTime = now;
            DuckBgm(1.6f, 0.26f);
            _sfx.pitch = 1f;
            _sfx.PlayOneShot(clip, 0.96f);
        }

        public void PlayHeroVoiceForCard(int cardId, UnitKind fallbackKind = UnitKind.ShuSpear, bool force = false)
        {
            string key = null;
            switch (cardId)
            {
                case 4:  key = "vo_guanyu"; break;
                case 5:  key = "vo_zhaoyun"; break;
                case 22: key = "vo_lvbu"; break;
                case 15: key = "vo_zhouyu"; break;
                case 3:  key = "vo_zhangfei"; break;
                case 10: key = "vo_simayi"; break;
                case 20: key = "vo_diaochan"; break;
                case 21: key = "vo_zhangjiao"; break;
                case 9:  key = "vo_dianwei"; break;
                default:
                    if (fallbackKind == UnitKind.ShuGuanYu) key = "vo_guanyu";
                    else if (fallbackKind == UnitKind.ShuZhaoYun) key = "vo_zhaoyun";
                    break;
            }
            if (!string.IsNullOrEmpty(key)) PlayHeroVoice(key, force);
        }

        public void PlayLandmarkCaptured(bool byPlayer)
        {
            DuckBgm(0.9f, 0.35f);
            Play(byPlayer ? "sfx_unlock_ceremony" : "sfx_boss_horn", 0.88f, 0.02f);
        }

        public void PlayGachaRevealStep(int stepIdx, Rarity rarity, bool fakeOut)
        {
            if (_sfxMuted || _sfx == null || RewardGate.IsAdShowing) return;
            if (fakeOut || rarity == Rarity.Legendary)
            {
                DuckBgm(1.2f, 0.28f);
                Play("sfx_gacha_gold_flip", 0.95f, 0.01f);
                return;
            }
            string key = rarity == Rarity.Epic ? "sfx_epic_pull" : "sfx_tile_flip";
            if (_clips.TryGetValue(key, out var clip) && clip != null)
            {
                _sfx.pitch = 0.96f + Mathf.Min(stepIdx, 9) * 0.035f;
                _sfx.PlayOneShot(clip, rarity == Rarity.Epic ? 0.88f : 0.68f);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_duckTimer > 0f)
            {
                _duckTimer -= dt;
                if (_duckTimer <= 0f) _duckFactor = 1f;
            }
            if (_bgmCrossfadeT < 1f)
                _bgmCrossfadeT = Mathf.Min(1f, _bgmCrossfadeT + dt / 0.65f);

            float target = (_bgmMuted || RewardGate.IsAdShowing) ? 0f : _bgmBaseVol * _duckFactor;
            if (_bgm != null)
            {
                float curTarget = target * _bgmCrossfadeT;
                _bgm.volume = Mathf.MoveTowards(_bgm.volume, curTarget, dt * 2.4f);
            }
            if (_bgmFadeOut != null && _bgmFadeOut.isPlaying)
            {
                float outVol = target * (1f - _bgmCrossfadeT);
                _bgmFadeOut.volume = outVol;
                if (_bgmCrossfadeT >= 1f || outVol <= 0.002f)
                {
                    _bgmFadeOut.Stop();
                    _bgmFadeOut.volume = 0f;
                }
            }
        }
    }
}
