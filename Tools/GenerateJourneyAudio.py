"""Author original seamless PCM loops. Asset creation only; does not run Unity.

No recordings or third-party music are used. The fixed seeds affect sound only.
Run from any directory with Python's standard library.
"""
from array import array
import argparse
import math
from pathlib import Path
import random
import sys
import wave

RATE = 22050
TAU = math.tau
OUTPUT = Path(__file__).resolve().parents[1] / "Assets/RailwayAnimals/Resources/Audio"


def note(buffer, start, duration, midi, level, soft=False):
    frequency = 440 * 2 ** ((midi - 69) / 12)
    offset = round(start * RATE)
    length = round(duration * RATE)
    for i in range(length):
        t = i / RATE
        if soft:
            envelope = math.sin(math.pi * i / length) ** 2
            tone = math.sin(TAU * frequency * t) + 0.12 * math.sin(TAU * frequency * 2 * t)
        else:
            envelope = min(1, t / 0.012) * math.exp(-t * 2.3) * min(1, (duration - t) / 0.18)
            tone = math.sin(TAU * frequency * t) + 0.20 * math.sin(TAU * frequency * 2 * t) + 0.04 * math.sin(TAU * frequency * 3 * t)
        buffer[(offset + i) % len(buffer)] += level * envelope * tone


def save(name, buffer):
    # Mix headroom is authored here, not a runtime volume limiter.
    pcm = array("h", (round(max(-0.95, min(0.95, value)) * 32767) for value in buffer))
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(OUTPUT / (name + ".wav")), "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(RATE)
        handle.writeframes(pcm.tobytes())
    print(f"Created {name}.wav ({len(buffer) / RATE:g} seconds)")


def music():
    # Sixteen bars, 80 bpm. A warm plucked figure over soft, overlapping chords.
    buffer = [0.0] * (RATE * 48)
    chords = [(48, 55, 64), (45, 52, 60), (41, 48, 57), (43, 50, 62)]
    melody = [(76, 79, 74), (72, 76, 69), (69, 72, 76), (74, 71, 67),
              (79, 81, 76), (76, 72, 69), (72, 69, 65), (71, 74, 72)]
    for bar in range(16):
        start = bar * 3.0
        chord = chords[bar % 4]
        for pitch in chord:
            note(buffer, start - 0.35, 3.7, pitch, 0.032, soft=True)
        for beat, pitch in enumerate((chord[0] + 12, chord[1] + 12, chord[2], chord[1] + 12)):
            note(buffer, start + beat * 0.75, 2.2, pitch, 0.053)
        for beat, pitch in zip((0, 1.5, 2.25), melody[bar % 8]):
            note(buffer, start + beat, 2.6, pitch, 0.075 if bar < 8 else 0.065)
    return buffer


def forest():
    seconds = 16
    count = RATE * seconds
    fade = round(RATE * 0.12)
    buffer = [0.0] * (count + fade)
    rng = random.Random(102903)
    air = 0.0
    for i in range(count + fade):
        t = i / RATE
        air += (rng.uniform(-1, 1) - air) * 0.014
        breeze = 0.60 + 0.25 * math.sin(TAU * t / seconds)
        crickets = math.sin(TAU * 3100 * t) * (max(0, math.sin(TAU * 2 * t)) ** 12)
        buffer[i] = air * breeze * 0.45 + crickets * 0.012 * (0.5 + 0.5 * math.sin(TAU * t / 8))
    # Quiet occasional birds; this is ambience, never an incident cue.
    for start in (2.8, 9.2, 12.6):
        for j in range(round(RATE * 0.36)):
            t = j / RATE
            envelope = math.sin(math.pi * t / 0.36) ** 2
            phase = TAU * (1700 * t + 700 * t * t)
            buffer[round(start * RATE) + j] += 0.04 * envelope * math.sin(phase)
    # A circular crossfade makes the colored-noise seam continuous.
    for i in range(fade):
        amount = i / fade
        buffer[i] = buffer[count + i] * (1 - amount) + buffer[i] * amount
    return buffer[:count]


def railway():
    count = RATE * 4
    buffer = [0.0] * count
    rng = random.Random(102904)
    air = 0.0
    for i in range(count):
        t = i / RATE
        phase = t % 0.5
        puff = (1 - math.exp(-phase * 90)) * math.exp(-phase * 18)
        air += (rng.uniform(-1, 1) - air) * 0.20
        rattle = math.sin(TAU * 100 * t) * math.exp(-phase * 55)
        rumble = 0.012 * math.sin(TAU * 44 * t)
        buffer[i] = air * puff * 0.42 + rattle * 0.055 + rumble
    # Fade both ends of the short noise component, preserving the periodic rumble.
    edge = round(RATE * 0.015)
    for i in range(edge):
        buffer[i] *= i / edge
        buffer[-1 - i] *= i / edge
    return buffer


def tension_rhythm(dense=False):
    # Two bars at the existing score's 80 bpm. Unpitched percussion fits every
    # chord; greater subdivision creates urgency without changing train/music speed.
    buffer = [0.0] * (RATE * 6)
    rng = random.Random(102906 if dense else 102905)
    step = 0.375 if dense else 0.75
    for beat in range(16 if dense else 8):
        start = round(beat * step * RATE)
        duration = 0.19 if dense else 0.36
        base, sweep = (125, 95) if dense else (52, 46)
        level = (0.12 if beat % 2 == 0 else 0.065) if dense else (0.23 if beat % 4 == 0 else 0.16)
        noise = 0.0
        for i in range(round(duration * RATE)):
            t = i / RATE
            noise += (rng.uniform(-1, 1) - noise) * (0.65 if dense else 0.10)
            envelope = min(1, t / 0.006) * math.exp(-t * (24 if dense else 13)) * min(1, (duration - t) / 0.025)
            phase = TAU * (base * t + sweep * 0.028 * (1 - math.exp(-t / 0.028)))
            tone = math.sin(phase) + noise * (0.65 if dense else 0.18)
            buffer[(start + i) % len(buffer)] += level * envelope * tone
    return buffer


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tension-only", action="store_true", help="Author only the two adaptive percussion stems.")
    options = parser.parse_args()
    OUTPUT.mkdir(parents=True, exist_ok=True)
    if not options.tension_only:
        save("StarlightJourney", music())
        save("ForestEvening", forest())
        save("TrainRunning", railway())
    save("JourneyPulse", tension_rhythm())
    save("JourneyUrgency", tension_rhythm(dense=True))
