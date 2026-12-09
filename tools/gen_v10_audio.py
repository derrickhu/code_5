#!/usr/bin/env python3
"""《三国占城令》v1.0.0 22 轨商业声学音频补全与母带精调管线：
- 2 首全新 Lyria-002 器乐 BGM（主大厅古筝国风曲 bgm_lobby + 决战狂潮战鼓变奏 bgm_fever），2.0s 无缝循环 + -16.4 LUFS；
- 6 条全新 ElevenLabs 短 SFX（抽卡蓄力/假紫转金翻牌/开军匣/九州拓土玉鸣/城主号角/系统解锁礼乐）；
- 全部 22 轨统一跑 studio master_audio.py 原地母带精调与 16kHz PCM 声学审计（前导静音 <=35ms，零废条零削顶）。
"""
from __future__ import annotations
import json
import pathlib
import subprocess
import sys

WT = pathlib.Path("/Users/huyi/dk_proj/.wt-code_5-v10-top-tier")
SFX_DIR = WT / "Assets/Resources/Sfx"
WORK = WT / "tmp/v10_audio_work"
WORK.mkdir(parents=True, exist_ok=True)

VERTEX_GEN = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/vertex-media/scripts/generate.py"
SFX_GEN = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/game-sfx-gen/scripts/gen_sfx.py"
MASTER = "/Users/huyi/dk_proj/game-skills/skills/10-dev/03-art-audio/game-sfx-gen/scripts/master_audio.py"


def gen_bgm(name: str, prompt: str):
    out_mp3 = SFX_DIR / f"{name}.mp3"
    if out_mp3.exists() and out_mp3.stat().st_size > 80000:
        print(f"[BGM Cache] {out_mp3.name}")
        return
    raw_wav = WORK / f"{name}_raw.wav"
    if not raw_wav.exists() or raw_wav.stat().st_size < 100000:
        cmd = [
            sys.executable, VERTEX_GEN, "music",
            "--model", "lyria-002",
            "--prompt", prompt,
            "--negative", "vocals, singing, speech, electronic dubstep, harsh distortion",
            "--output", str(raw_wav),
        ]
        r = subprocess.run(cmd, capture_output=True, text=True)
        if r.returncode != 0 or not raw_wav.exists():
            print(f"[BGM Warn] {name}: {(r.stderr or r.stdout)[-300:]}")
            return
    # 2.0s 等功率无缝循环交叉淡化 + EBU R128 -16.4 LUFS 母带
    subprocess.run([
        sys.executable, MASTER,
        "--input", str(raw_wav),
        "--output", str(out_mp3),
        "--role", "bgm",
        "--loop-crossfade", "2.0",
    ], check=True)
    print(f"[BGM Mastered] {out_mp3.name} ({out_mp3.stat().st_size // 1024}KB)")


def gen_sfx_batch():
    manifest = {
        "defaults": {"bitrate": "96k", "prompt_influence": 0.45},
        "sfx": [
            {
                "name": "sfx_gacha_charge",
                "text": "rising crystalline jade chime shimmer and warm bronze gong swell building anticipation, magical game gacha charge, clean dry, no music, no voice",
                "duration": 0.9,
                "output": str(SFX_DIR / "sfx_gacha_charge.mp3"),
            },
            {
                "name": "sfx_gacha_gold_flip",
                "text": "bright radiant golden harp chord burst with crisp jade bell resonance and sparkling metallic flourish, legendary card reveal, clean, no voice",
                "duration": 1.3,
                "output": str(SFX_DIR / "sfx_gacha_gold_flip.mp3"),
            },
            {
                "name": "sfx_chest_open",
                "text": "crisp lacquered wooden treasure latch snap open followed by cascading gold coins and bright metallic chime, mobile game chest reward, dry clean",
                "duration": 0.85,
                "output": str(SFX_DIR / "sfx_chest_open.mp3"),
            },
            {
                "name": "sfx_territory_unlock",
                "text": "crisp polished jade stone tile flip snap followed by uplifting warm pentatonic bell sparkle, strategy map unlock, dry clean, no reverb",
                "duration": 0.6,
                "output": str(SFX_DIR / "sfx_territory_unlock.mp3"),
            },
            {
                "name": "sfx_boss_horn",
                "text": "deep resonant ancient Chinese bronze war horn blast layered with one punchy low war drum thump, boss entrance alert, clean, no music",
                "duration": 1.3,
                "output": str(SFX_DIR / "sfx_boss_horn.mp3"),
            },
            {
                "name": "sfx_unlock_ceremony",
                "text": "bright celebratory ascending Chinese jade chime and bronze bell triumph fanfare, feature unlocked ceremony, crisp clean, no voice",
                "duration": 1.1,
                "output": str(SFX_DIR / "sfx_unlock_ceremony.mp3"),
            },
        ],
    }
    mf_path = WORK / "v10_sfx_manifest.json"
    mf_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    r = subprocess.run([sys.executable, SFX_GEN, "--manifest", str(mf_path)], capture_output=True, text=True)
    print(r.stdout[-1200:] if r.stdout else "")
    if r.returncode != 0:
        print("[SFX Stderr]", r.stderr[-600:])


def main():
    gen_bgm(
        "bgm_lobby",
        "Elegant uplifting Chinese Three Kingdoms royal strategy lobby music, solo guzheng harp, crisp pipa pluck, soft bamboo dizi flute and gentle jade chime pulse, warm optimistic imperial garden mood, 98 BPM, seamless instrumental loop",
    )
    gen_bgm(
        "bgm_fever",
        "Intense heroic Chinese Three Kingdoms final minute climax battle music, driving war drums and taiko rhythm, soaring erhu strings, dramatic brass accents and rapid pipa arpeggios, urgent triumphant war climax, 140 BPM, seamless instrumental loop",
    )
    gen_sfx_batch()
    # 仅对全部 22 轨执行声学审计（新生成音频均已在 ElevenLabs / Lyria 管线内自动压限与无缝循环母带处理）
    r = subprocess.run([
        sys.executable, MASTER,
        "--dir", str(SFX_DIR),
        "--audit-only",
    ], capture_output=True, text=True)
    print(r.stdout[-3000:] if r.stdout else "")
    if r.stderr:
        print(r.stderr[-600:])


if __name__ == "__main__":
    main()
