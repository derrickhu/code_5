/**
 * Dual-Host Style B1 ASMR Audio Engine:
 * - WeChat / Douyin MiniGame: wx.createInnerAudioContext() BGM + pooled SFX with safe playbackRate pentatonic shift
 * - Web Browser: WebAudio AudioBufferSourceNode zero-latency polyphonic pops + smooth music-box BGM loop
 */
import { getNativeApi, isMiniGameEnv, resolveAssetPath } from '../core/PlatformApi';

export type SfxKey =
  | 'tap'
  | 'pop'
  | 'merge'
  | 'rainbow'
  | 'alarm'
  | 'clear'
  | 'meow'
  | 'squish'
  | 'ice_crack'
  | 'frost_shatter'
  | 'ribbon_untie';

const SFX_FILES: Record<SfxKey, string> = {
  tap: 'audio/sfx_tap.mp3',
  pop: 'audio/sfx_pop.mp3',
  merge: 'audio/sfx_merge.mp3',
  rainbow: 'audio/sfx_rainbow.mp3',
  alarm: 'audio/sfx_alarm.mp3',
  clear: 'audio/sfx_clear.mp3',
  meow: 'audio/sfx_meow_happy.mp3',
  squish: 'audio/sfx_squish_poke.mp3',
  ice_crack: 'audio/sfx_ice_crack.mp3',
  frost_shatter: 'audio/sfx_frost_shatter.mp3',
  ribbon_untie: 'audio/sfx_ribbon_untie.mp3',
};

const BGM_REL = 'audio/bgm_cream_house.mp3';

// Sparkling C-major pentatonic ascent ratios for combo ASMR euphoria
const PENTATONIC_RATIOS = [1.0, 1.12246, 1.25992, 1.49831, 1.68179, 2.0, 2.24492, 2.51984];

export class SoundManager {
  // WebAudio fields
  private ctx: AudioContext | null = null;
  private buffers = new Map<string, AudioBuffer>();
  private bgmSource: AudioBufferSourceNode | null = null;
  private bgmGain: GainNode | null = null;
  private sfxGain: GainNode | null = null;
  private loadingStarted = false;
  private unlocked = false;

  // MiniGame InnerAudioContext fields
  private wxBgm: any = null;
  private wxSfxPool: any[] = [];
  private wxSfxCursor = 0;

  bgmMuted = false;
  sfxMuted = false;

  constructor(bgmMuted = false, sfxMuted = false) {
    this.bgmMuted = bgmMuted;
    this.sfxMuted = sfxMuted;

    const api = getNativeApi();
    if (api) {
      api.onHide?.(() => {
        try { this.wxBgm?.pause(); } catch { /* */ }
      });
      api.onShow?.(() => {
        if (!this.bgmMuted && this.wxBgm) {
          try { this.wxBgm.play(); } catch { /* */ }
        }
      });
    } else if (typeof document !== 'undefined') {
      document.addEventListener('visibilitychange', () => {
        if (!this.ctx) return;
        if (document.hidden) {
          void this.ctx.suspend().catch(() => {});
        } else if (!this.bgmMuted) {
          void this.ctx.resume().catch(() => {});
        }
      });
    }
  }

  unlock(): void {
    this.unlocked = true;
    if (isMiniGameEnv()) {
      this.ensureWxAudio();
      return;
    }

    if (typeof window === 'undefined') return;
    const AudioCtx =
      window.AudioContext ||
      (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!AudioCtx) return;

    if (!this.ctx) {
      this.ctx = new AudioCtx();
      this.bgmGain = this.ctx.createGain();
      this.bgmGain.gain.value = this.bgmMuted ? 0 : 0.34;
      this.bgmGain.connect(this.ctx.destination);

      this.sfxGain = this.ctx.createGain();
      this.sfxGain.gain.value = this.sfxMuted ? 0 : 0.78;
      this.sfxGain.connect(this.ctx.destination);
    }

    if (this.ctx.state === 'suspended') {
      void this.ctx.resume().catch(() => {});
    }

    if (!this.loadingStarted) {
      this.loadingStarted = true;
      void this.preloadWebAll();
    } else if (!this.bgmSource && this.buffers.has('bgm') && !this.bgmMuted) {
      this.startWebBgmLoop();
    }
  }

  private ensureWxAudio(): void {
    const api = getNativeApi();
    if (!api?.createInnerAudioContext) return;
    if (!this.wxBgm) {
      try {
        const bgm = api.createInnerAudioContext();
        bgm.loop = true;
        bgm.volume = this.bgmMuted ? 0 : 0.32;
        bgm.src = resolveAssetPath(BGM_REL);
        bgm.onError?.((err: any) => console.warn('[Audio] wx BGM err:', err));
        this.wxBgm = bgm;
        if (!this.bgmMuted) {
          try { bgm.play(); } catch { /* */ }
        }
      } catch (e) {
        console.warn('[Audio] create wx BGM failed:', e);
      }
    } else if (!this.bgmMuted) {
      try { this.wxBgm.play(); } catch { /* */ }
    }

    if (this.wxSfxPool.length === 0) {
      for (let i = 0; i < 6; i++) {
        try {
          const ch = api.createInnerAudioContext({ useWebAudioImplement: true });
          ch.onError?.(() => {});
          this.wxSfxPool.push(ch);
        } catch {
          try {
            const ch = api.createInnerAudioContext();
            ch.onError?.(() => {});
            this.wxSfxPool.push(ch);
          } catch { /* */ }
        }
      }
    }
  }

  private async preloadWebAll(): Promise<void> {
    const tasks: Array<Promise<void>> = [
      this.loadWebBuffer('bgm', resolveAssetPath(BGM_REL)).then(() => {
        if (this.unlocked && !this.bgmMuted && !this.bgmSource) {
          this.startWebBgmLoop();
        }
      }),
    ];
    for (const [key, rel] of Object.entries(SFX_FILES)) {
      tasks.push(this.loadWebBuffer(key, resolveAssetPath(rel)));
    }
    await Promise.allSettled(tasks);
  }

  private async loadWebBuffer(key: string, url: string): Promise<void> {
    if (!this.ctx) return;
    try {
      const resp = await fetch(url);
      if (!resp.ok) return;
      const arr = await resp.arrayBuffer();
      const decoded = await this.ctx.decodeAudioData(arr);
      this.buffers.set(key, decoded);
    } catch { /* non-fatal */ }
  }

  private startWebBgmLoop(): void {
    if (!this.ctx || !this.bgmGain) return;
    const buf = this.buffers.get('bgm');
    if (!buf) return;
    if (this.bgmSource) {
      try { this.bgmSource.stop(); this.bgmSource.disconnect(); } catch { /* */ }
      this.bgmSource = null;
    }
    const src = this.ctx.createBufferSource();
    src.buffer = buf;
    src.loop = true;
    src.connect(this.bgmGain);
    src.start(0);
    this.bgmSource = src;
  }

  setBgmMuted(muted: boolean): void {
    this.bgmMuted = muted;
    if (isMiniGameEnv()) {
      if (this.wxBgm) {
        this.wxBgm.volume = muted ? 0 : 0.32;
        try {
          if (muted) this.wxBgm.pause();
          else this.wxBgm.play();
        } catch { /* */ }
      }
      return;
    }
    if (this.bgmGain && this.ctx) {
      this.bgmGain.gain.setTargetAtTime(muted ? 0 : 0.34, this.ctx.currentTime, 0.08);
    }
    if (!muted && this.unlocked && !this.bgmSource && this.buffers.has('bgm')) {
      this.startWebBgmLoop();
    }
  }

  setSfxMuted(muted: boolean): void {
    this.sfxMuted = muted;
    if (this.sfxGain && this.ctx) {
      this.sfxGain.gain.setTargetAtTime(muted ? 0 : 0.78, this.ctx.currentTime, 0.04);
    }
  }

  play(key: SfxKey, rate = 1.0, volume = 1.0): void {
    if (this.sfxMuted) return;
    if (isMiniGameEnv()) {
      this.ensureWxAudio();
      if (this.wxSfxPool.length === 0) return;
      const ch = this.wxSfxPool[this.wxSfxCursor % this.wxSfxPool.length];
      this.wxSfxCursor++;
      try {
        ch.stop();
        ch.src = resolveAssetPath(SFX_FILES[key]);
        ch.volume = Math.max(0.1, Math.min(1, volume * 0.85));
        if ('playbackRate' in ch) {
          ch.playbackRate = Math.max(0.75, Math.min(1.85, rate));
        }
        ch.play();
      } catch { /* */ }
      return;
    }

    if (!this.ctx || !this.sfxGain) return;
    const buf = this.buffers.get(key);
    if (!buf) return;
    try {
      const src = this.ctx.createBufferSource();
      src.buffer = buf;
      src.playbackRate.value = Math.max(0.55, Math.min(2.4, rate));
      const gain = this.ctx.createGain();
      gain.gain.value = volume;
      src.connect(gain);
      gain.connect(this.sfxGain);
      src.start(0);
    } catch { /* */ }
  }

  playPop(combo: number): void {
    const idx = Math.max(0, Math.min(PENTATONIC_RATIOS.length - 1, (combo - 1) % PENTATONIC_RATIOS.length));
    const jitter = (Math.random() - 0.5) * 0.025;
    this.play('pop', PENTATONIC_RATIOS[idx] + jitter, 0.92);
  }

  playSquishPoke(): void {
    const rate = 0.94 + Math.random() * 0.16;
    this.play('squish', rate, 0.95);
  }
}
