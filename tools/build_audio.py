#!/usr/bin/env python3
"""Prepare Style B1 audio pack: copy mastered ElevenLabs SFX, generate squish poke SFX, and synthesize pastel music-box BGM."""
import math
import shutil
import subprocess
from pathlib import Path
import numpy as np

ROOT = Path("/Users/huyi/dk_proj/code_5")
SRC_SFX = ROOT / "demos" / "audio"
OUT_AUDIO = ROOT / "public" / "audio"
OUT_AUDIO.mkdir(parents=True, exist_ok=True)
GEN_SFX_SCRIPT = Path("/Users/huyi/.cursor/skills/game-sfx-gen/scripts/gen_sfx.py")
MASTER_SCRIPT = Path("/Users/huyi/.cursor/skills/game-sfx-gen/scripts/master_audio.py")


def copy_existing_sfx():
    mapping = {
        "a_tap.mp3": "sfx_tap.mp3",
        "t_bubble_pop.mp3": "sfx_pop.mp3",
        "a_merge_boom.mp3": "sfx_merge.mp3",
        "t_bubble_stream.mp3": "sfx_rainbow.mp3",
        "a_alarm.mp3": "sfx_alarm.mp3",
        "a_victory.mp3": "sfx_clear.mp3",
        "t_cat_happy_chomp.mp3": "sfx_meow_happy.mp3",
    }
    for src_name, dst_name in mapping.items():
        s = SRC_SFX / src_name
        d = OUT_AUDIO / dst_name
        if s.exists():
            shutil.copy2(s, d)
            print(f"[AUDIO] copied {src_name} -> {dst_name} ({d.stat().st_size // 1024} KB)")


def generate_squish_poke_sfx():
    raw_mp3 = OUT_AUDIO / "_raw_squish_poke.mp3"
    final_mp3 = OUT_AUDIO / "sfx_squish_poke.mp3"
    if GEN_SFX_SCRIPT.exists():
        cmd = [
            "/usr/bin/python3",
            str(GEN_SFX_SCRIPT),
            "--prompt",
            "Cute soft glossy silicone jelly squishy toy poke puji pop ASMR sound effect, bouncy sweet tactile, clean short 0.5 second game UI sound, no voice, no background noise",
            "--duration",
            "0.6",
            "--out",
            str(raw_mp3),
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode == 0 and raw_mp3.exists():
            # Master cleanly
            m = subprocess.run(
                [
                    "ffmpeg", "-y", "-i", str(raw_mp3),
                    "-af", "silenceremove=start_periods=1:start_threshold=-42dB:detection=peak,afade=t=out:st=0.45:d=0.12,loudnorm=I=-15:TP=-1.5:LRA=5",
                    "-ar", "44100", "-ac", "1", "-b:a", "96k", str(final_mp3),
                ],
                capture_output=True, text=True,
            )
            raw_mp3.unlink(missing_ok=True)
            if m.returncode == 0:
                print(f"[AUDIO] generated ElevenLabs {final_mp3.name} ({final_mp3.stat().st_size // 1024} KB)")
                return
        print(f"[AUDIO] ElevenLabs squish poke fallback triggered: {res.stderr.strip()}")
    # Fallback physical squishy-boing synthesis if API unavailable
    sr = 44100
    dur = 0.36
    t = np.linspace(0, dur, int(sr * dur), endpoint=False)
    f0 = 260 + 240 * np.exp(-t * 14) + 120 * np.sin(2 * np.pi * 18 * t) * np.exp(-t * 10)
    phase = 2 * np.pi * np.cumsum(f0) / sr
    sig = (0.7 * np.sin(phase) + 0.25 * np.sin(2 * phase)) * np.exp(-t * 9.5) * (1 - np.exp(-t * 120))
    pcm = np.int16(np.clip(sig, -1, 1) * 28000)
    p = subprocess.Popen(
        ["ffmpeg", "-y", "-f", "s16le", "-ar", str(sr), "-ac", "1", "-i", "pipe:0", "-b:a", "96k", str(final_mp3)],
        stdin=subprocess.PIPE, stderr=subprocess.PIPE,
    )
    p.stdin.write(pcm.tobytes())
    p.stdin.close()
    p.stderr.read()
    p.wait()
    print(f"[AUDIO] synthesized {final_mp3.name}")


def midi_to_hz(m: float) -> float:
    return 440.0 * (2.0 ** ((m - 69.0) / 12.0))


def synth_music_box_bgm():
    """Synthesize a soothing 24-second seamless pastel music-box + kalimba + soft pad BGM."""
    sr = 44100
    bpm = 96.0
    beat = 60.0 / bpm  # 0.625s
    total_beats = 32  # 8 bars in 4/4 = 20.0s exact seamless loop!
    dur = total_beats * beat
    n = int(round(sr * dur))
    buf_l = np.zeros(n, dtype=np.float64)
    buf_r = np.zeros(n, dtype=np.float64)

    def add_note(start_beat: float, midi: float, vel: float, decay: float, pan: float = 0.0, tone: str = "box"):
        i0 = int(round(start_beat * beat * sr)) % n
        note_len = min(int(sr * 2.2), n)
        t = np.arange(note_len, dtype=np.float64) / sr
        f = midi_to_hz(midi)
        if tone == "box":
            # Sparkling celesta / music-box tine with soft attack and bell-like 2nd/3rd harmonics
            env = (1.0 - np.exp(-t * 140.0)) * np.exp(-t * decay)
            w = (
                0.70 * np.sin(2 * np.pi * f * t)
                + 0.20 * np.sin(2 * np.pi * 2.0 * f * t) * np.exp(-t * 2.5)
                + 0.08 * np.sin(2 * np.pi * 3.01 * f * t) * np.exp(-t * 6.0)
                + 0.03 * np.sin(2 * np.pi * 5.0 * f * t) * np.exp(-t * 12.0)
            ) * env * vel
        elif tone == "kalimba":
            # Warm wooden thumb-piano pluck
            env = (1.0 - np.exp(-t * 220.0)) * np.exp(-t * decay)
            w = (
                0.82 * np.sin(2 * np.pi * f * t)
                + 0.14 * np.sin(2 * np.pi * 2.0 * f * t) * np.exp(-t * 4.0)
                + 0.04 * np.sin(2 * np.pi * 2.9 * f * t) * np.exp(-t * 16.0)
            ) * env * vel
        else:
            # Silky warm pastel chord pad
            env = np.sin(np.pi * np.clip(t / 2.2, 0.0, 1.0)) ** 1.4
            w = (
                0.78 * np.sin(2 * np.pi * f * t)
                + 0.22 * np.sin(2 * np.pi * (f * 1.003) * t)
            ) * env * vel
        gl = math.cos((pan + 1.0) * math.pi * 0.25)
        gr = math.sin((pan + 1.0) * math.pi * 0.25)
        # Wrap around end of loop so tails seamlessly stitch into bar 1!
        idx = (i0 + np.arange(note_len)) % n
        buf_l[idx] += w * gl
        buf_r[idx] += w * gr

    # Gentle warm pastel progression (F major / D minor dreamy café lullaby):
    # Bar 0: Fmaj7, Bar 1: G6, Bar 2: Em7, Bar 3: Am7
    # Bar 4: Dm7,   Bar 5: G9, Bar 6: Cmaj7, Bar 7: Cmaj7 -> G7sus4
    chords = [
        [53, 57, 60, 64],  # Fmaj7
        [55, 59, 62, 64],  # G6
        [52, 55, 59, 62],  # Em7
        [57, 60, 64, 67],  # Am7
        [50, 53, 57, 60],  # Dm7
        [55, 59, 62, 65],  # G7
        [48, 52, 55, 59],  # Cmaj7
        [55, 60, 62, 67],  # Gsus4 -> gentle lift back to Fmaj7
    ]

    for bar, ch in enumerate(chords):
        b0 = bar * 4.0
        # Soft floating pad
        for idx_n, m in enumerate(ch):
            add_note(b0, m, 0.055, 1.0, pan=(-0.35 + idx_n * 0.22), tone="pad")
        # Kalimba bouncy eighth-note cradle arpeggio
        arp = [ch[0], ch[1], ch[2], ch[3], ch[2], ch[1], ch[3], ch[2]]
        for step, m in enumerate(arp):
            add_note(b0 + step * 0.5, m + 12, 0.11 if step % 2 == 0 else 0.08, 2.8, pan=(-0.25 if step % 2 == 0 else 0.25), tone="kalimba")

    # Sweet memorable music-box topline melody (pentatonic pastel sparkles)
    melody = [
        # Bar 0-1
        (0.0, 76, 0.18), (0.75, 79, 0.16), (1.5, 81, 0.19), (2.5, 79, 0.15), (3.0, 76, 0.16),
        (4.0, 74, 0.18), (5.0, 76, 0.17), (5.5, 79, 0.18), (6.5, 83, 0.17), (7.5, 79, 0.14),
        # Bar 2-3
        (8.0, 79, 0.19), (9.0, 76, 0.16), (9.5, 74, 0.15), (10.5, 76, 0.17), (11.5, 79, 0.15),
        (12.0, 81, 0.19), (13.0, 79, 0.16), (13.5, 76, 0.16), (14.5, 72, 0.17),
        # Bar 4-5
        (16.0, 74, 0.18), (16.75, 77, 0.17), (17.5, 81, 0.19), (18.5, 79, 0.16), (19.5, 77, 0.15),
        (20.0, 79, 0.18), (21.0, 81, 0.17), (21.5, 83, 0.19), (22.5, 86, 0.18), (23.5, 83, 0.15),
        # Bar 6-7
        (24.0, 84, 0.20), (25.5, 81, 0.16), (26.5, 79, 0.17), (27.5, 76, 0.15),
        (28.0, 79, 0.18), (29.0, 81, 0.17), (30.0, 79, 0.16), (31.0, 74, 0.15),
    ]
    for bt, m, v in melody:
        add_note(bt, m, v, 2.2, pan=0.12 * math.sin(bt), tone="box")

    # Subtle airy shimmer stereo chorus (gentle lowpass warmth)
    stereo = np.stack([buf_l, buf_r], axis=1)
    peak = np.max(np.abs(stereo)) + 1e-9
    stereo = stereo / peak * 0.78
    pcm = np.int16(np.clip(stereo, -1.0, 1.0) * 32767)

    out_mp3 = OUT_AUDIO / "bgm_cream_house.mp3"
    p = subprocess.Popen(
        [
            "ffmpeg", "-y", "-f", "s16le", "-ar", str(sr), "-ac", "2", "-i", "pipe:0",
            "-af", "lowpass=f=7200,loudnorm=I=-17.0:TP=-2.0:LRA=6",
            "-ar", "44100", "-ac", "2", "-b:a", "128k", str(out_mp3),
        ],
        stdin=subprocess.PIPE, stderr=subprocess.PIPE,
    )
    p.stdin.write(pcm.tobytes())
    p.stdin.close()
    err = p.stderr.read().decode("utf-8", errors="ignore")
    rc = p.wait()
    if rc != 0:
        raise RuntimeError(f"ffmpeg BGM failed: {err}")
    print(f"[AUDIO] synthesized pastel music-box BGM -> {out_mp3.name} ({out_mp3.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    copy_existing_sfx()
    generate_squish_poke_sfx()
    synth_music_box_bgm()
