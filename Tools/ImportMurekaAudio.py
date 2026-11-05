"""Prepare the five previously generated Mureka recordings for the game.

Asset preparation only: this does not launch, build or test Unity.
Requires the already installed numpy, soundfile and imageio_ffmpeg packages.
Original downloads are read only. Run with --source-dir pointing to the MP3s.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

import imageio_ffmpeg
import numpy as np
import soundfile as sf


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets/RailwayAnimals/Resources/Audio/Mureka"
TRACKS = (
    ("ForestJourney", "기찻길 동물들 01 _ 숲속 철도 여행.mp3", "일반 플레이"),
    ("AnimalFriends", "기찻길 동물들 02 _ 통통 움직이는 동물 친구들.mp3", "스테이지 선택"),
    ("StarlightBridge", "기찻길 동물들 03 _ 별빛 다리를 건너서.mp3", "타이틀·결과"),
    ("LittleWorkshop", "기찻길 동물들 04 _ 동물들의 작은 정비소.mp3", "정비소"),
    ("KeepBuilding", "기찻길 동물들 05 _ 조금만 더_ 철길을 이어_.mp3", "긴장 구간"),
)
OVERLAP_SECONDS = 1.5
TARGET_RMS_DB = -18.0
PEAK_CEILING_DB = -2.0


def prepare(path):
    data, rate = sf.read(str(path), dtype="float32", always_2d=True)
    original_frames = len(data)
    # Keep a 100 ms guard around the audible region; do not remove internal rests.
    window = max(1, round(rate * 0.1))
    levels = np.array([
        np.sqrt(np.mean(data[i:i + window] ** 2))
        for i in range(0, len(data), window)
    ])
    audible = np.flatnonzero(levels > 10 ** (-48 / 20))
    if not len(audible):
        raise ValueError(f"No audible content: {path.name}")
    start = max(0, (int(audible[0]) - 1) * window)
    end = min(len(data), (int(audible[-1]) + 2) * window)
    data = data[start:end]
    overlap = round(rate * OVERLAP_SECONDS)
    if len(data) <= overlap * 2:
        raise ValueError(f"Track is too short for a music loop: {path.name}")

    # Tail -> head overlap. The next sample after wrapping is the original sample
    # immediately following this head, avoiding a hard waveform discontinuity.
    fade = (0.5 - 0.5 * np.cos(np.linspace(0, np.pi, overlap))).astype("float32")[:, None]
    seam = data[-overlap:] * (1 - fade) + data[:overlap] * fade
    loop = np.concatenate((data[overlap:-overlap], seam))
    rms = float(np.sqrt(np.mean(loop ** 2)))
    peak = float(np.max(np.abs(loop)))
    gain = min(1.0, 10 ** (TARGET_RMS_DB / 20) / rms, 10 ** (PEAK_CEILING_DB / 20) / peak)
    loop *= gain
    details = {
        "source_file": path.name,
        "source_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        "source_seconds": round(original_frames / rate, 3),
        "trim_start_seconds": round(start / rate, 3),
        "trim_end_seconds": round((original_frames - end) / rate, 3),
        "loop_seconds": round(len(loop) / rate, 3),
        "sample_rate": rate,
        "channels": loop.shape[1],
        "gain_db": round(float(20 * np.log10(gain)), 3),
    }
    return loop, rate, details


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-dir", type=Path, required=True)
    args = parser.parse_args()
    # Resolve all five inputs before writing any asset.
    inputs = [(name, (args.source_dir / filename).resolve(strict=True), use)
              for name, filename, use in TRACKS]
    OUTPUT.mkdir(parents=True, exist_ok=True)
    tracks = []
    for name, path, use in inputs:
        audio, rate, details = prepare(path)
        destination = OUTPUT / f"{name}.ogg"
        # Use the installed FFmpeg encoder; libsndfile's Windows Vorbis writer can
        # terminate the process while encoding these long stereo recordings.
        encoded = subprocess.run([
            imageio_ffmpeg.get_ffmpeg_exe(), "-hide_banner", "-loglevel", "error", "-y",
            "-f", "f32le", "-ar", str(rate), "-ac", str(audio.shape[1]), "-i", "pipe:0",
            "-c:a", "libvorbis", "-q:a", "5", str(destination),
        ], input=audio.astype("<f4", copy=False).tobytes(), capture_output=True)
        if encoded.returncode:
            raise RuntimeError(encoded.stderr.decode("utf-8", errors="replace"))
        details.update({
            "asset": destination.relative_to(ROOT).as_posix(),
            "use": use,
            "asset_bytes": destination.stat().st_size,
            "asset_sha256": hashlib.sha256(destination.read_bytes()).hexdigest(),
        })
        tracks.append(details)
        print(f"Prepared {name}: {details['loop_seconds']:.2f}s, {details['asset_bytes']} bytes")
    manifest = {
        "provider": "Mureka",
        "source_page": "https://www.mureka.ai/",
        "generation_date": "2026-11-02",
        "download_date": "2026-11-04",
        "selection": "First displayed version of each of the five Railway Animals themes; other versions remain in Mureka.",
        "processing": {"overlap_seconds": OVERLAP_SECONDS, "target_rms_db": TARGET_RMS_DB,
                       "peak_ceiling_db": PEAK_CEILING_DB, "pitch_or_tempo_change": False},
        "tracks": tracks,
    }
    (ROOT / "Docs/MurekaAudioSources.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
