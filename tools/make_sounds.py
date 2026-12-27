#!/usr/bin/env python3
"""Makes every sound and music loop of the game. Nothing is recorded or downloaded.

    uv run --with numpy tools/make_sounds.py            writes Assets/Audio/**.wav and checks them
    uv run --with numpy tools/make_sounds.py --check    only checks the files that are there

The same script always gives the same files. Loudness between sounds is set in
Assets/Data/Settings/AudioLibrary.asset, not here: here every sound only gets a sane level.
Loops have no seam because everything that rings past the end is written over the start.
"""

from __future__ import annotations

import sys
import wave
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "Assets/Audio"
SFX_RATE = 44100
MUSIC_RATE = 24000
PEAK = 10 ** (-3 / 20)
SFX_LOUDNESS = 10 ** (-14 / 20)  # loudest 50 ms, RMS
MUSIC_LOUDNESS = 10 ** (-21 / 20)  # whole loop, RMS

rng = np.random.default_rng(7)


# --- Building blocks -------------------------------------------------------


def seconds(length: float, rate: int = SFX_RATE) -> np.ndarray:
    return np.arange(round(length * rate)) / rate


def fade(x: np.ndarray, attack: float, release: float, rate: int = SFX_RATE) -> np.ndarray:
    """Ramps so that a sound neither starts nor ends with a click."""
    x = x.copy()
    a, r = max(1, int(attack * rate)), max(1, int(release * rate))
    x[:a] *= np.linspace(0, 1, a)
    x[-r:] *= np.linspace(1, 0, r)
    return x


def noise(length: float, low: float, high: float, rate: int = SFX_RATE) -> np.ndarray:
    """Noise between two frequencies, RMS 1. It repeats without a seam because it is made of whole waves."""
    n = round(length * rate)
    f = np.fft.rfftfreq(n, 1 / rate)
    band = np.exp(-((np.log2(np.maximum(f, 1) / np.sqrt(low * high)) / (0.5 * np.log2(high / low))) ** 4))
    x = np.fft.irfft(band * np.exp(2j * np.pi * rng.random(f.size)), n)
    return x / np.sqrt(np.mean(x**2))


def sweep(length: float, start: float, end: float, speed: float = 1.0) -> np.ndarray:
    """A sine that glides from one pitch to another. Higher speed gets there earlier."""
    t = seconds(length)
    f = end + (start - end) * np.exp(-speed * 5 * t / length)
    return np.sin(2 * np.pi * np.cumsum(f) / SFX_RATE)


def bell(freq: float, length: float, partials=((1, 1, 1), (2.76, 0.45, 1.8), (5.4, 0.2, 3))) -> np.ndarray:
    t = seconds(length)
    x = sum(a * np.sin(2 * np.pi * freq * r * t) * np.exp(-t * d * 4 / length) for r, a, d in partials)
    return fade(x, 0.002, 0.03)


def pluck(freq: float, length: float, rate: int, bright: float = 1.0, ring: float = 0.5) -> np.ndarray:
    """A mandolin: two strings a hair apart, high harmonics die first."""
    t = seconds(length, rate)
    x = np.zeros_like(t)
    for string in (0.9993, 1.0007):
        for k in range(1, 15):
            f = freq * string * k * np.sqrt(1 + 0.00012 * k * k)
            if f > rate * 0.42:
                break
            level = abs(np.sin(np.pi * k * 0.17)) / k ** (2 - 0.7 * bright)
            x += level * np.sin(2 * np.pi * f * t + k) * np.exp(-t * (1 + 0.55 * k) / ring)
    return fade(x, 0.002, 0.02, rate)


def reed(freq: float, length: float, rate: int) -> np.ndarray:
    """A soft accordion."""
    t = seconds(length, rate)
    x = sum(np.sin(2 * np.pi * freq * d * k * t + k) / k**1.8 for d in (1, 1.004) for k in range(1, 7) if freq * k < 5000)
    return fade(x, min(0.08, length / 3), min(0.12, length / 3), rate)


def bass(freq: float, length: float, rate: int, ring: float = 0.35) -> np.ndarray:
    t = seconds(length, rate)
    x = sum(np.sin(2 * np.pi * freq * k * t) / k**1.6 * np.exp(-t * (0.6 + 0.4 * k) / ring) for k in range(1, 7))
    return fade(x, 0.006, 0.03, rate)


def mix(length: float, *parts: tuple[float, np.ndarray, float]) -> np.ndarray:
    """parts: (start in seconds, sound, level)"""
    x = np.zeros(int(length * SFX_RATE))
    for start, sound, level in parts:
        i = int(start * SFX_RATE)
        n = min(sound.size, x.size - i)
        x[i : i + n] += sound[:n] * level
    return fade(x, 0.001, 0.015)


def burst(length: float, low: float, high: float, decay: float) -> np.ndarray:
    """A hit of noise that dies away."""
    return fade(noise(length, low, high) * np.exp(-seconds(length) * decay), 0.001, length * 0.2) * 0.4


def pitch(name: str) -> float:
    step = {"C": -9, "D": -7, "E": -5, "F": -4, "G": -2, "A": 0, "B": 2}[name[0]]
    return 440 * 2 ** ((step + name.count("#")) / 12 + int(name[-1]) - 4)


def tune(notes: str, step: float, length: float, ring: float = 0.5) -> np.ndarray:
    """A short jingle: 'C5:1 E5:1 G5:2', one unit is `step` seconds."""
    parts, at = [], 0.0
    for note in notes.split():
        names, units = note.split(":")
        for name in names.split("+"):
            if name != "r":
                parts.append((at, pluck(pitch(name), min(1.6, length - at), SFX_RATE, ring=ring), 1.0))
        at += float(units) * step
    return mix(length, *parts)


# --- Sound effects ---------------------------------------------------------


def cooking() -> np.ndarray:
    """Sizzling fat: hiss with small crackles. A loop."""
    n = 2068 * 64  # about 3 s; Unity's ADPCM packs 64 samples and would fill the rest with silence, a gap in the loop
    length = n / SFX_RATE
    x = noise(length, 2500, 9000) * (0.8 + 0.2 * noise(length, 2, 6)) * 0.12
    for _ in range(140):
        pop = burst(0.02 + 0.02 * rng.random(), 1500 + 2500 * rng.random(), 9000, 180)
        x[(rng.integers(n) + np.arange(pop.size)) % n] += pop * rng.uniform(0.3, 1.4)
    return x


def footstep(low: float) -> np.ndarray:
    return mix(0.16, (0, burst(0.12, low, low * 5, 45), 1.0), (0, sweep(0.08, 130, 60) * np.exp(-seconds(0.08) * 50), 0.6),
               (0.035, burst(0.08, 900, 3000, 70), 0.25))


def angry() -> np.ndarray:
    """A grumpy 'hmpf-hmm' going down."""
    def grunt(start: float, end: float, length: float) -> np.ndarray:
        t = seconds(length)
        f = np.linspace(start, end, t.size) * (1 + 0.03 * np.sin(2 * np.pi * 23 * t))
        phase = 2 * np.pi * np.cumsum(f) / SFX_RATE
        x = sum(np.sin(k * phase) / k * np.exp(-((k * start - 620) / 500) ** 2) for k in range(1, 12))
        return fade(x, 0.02, length * 0.4)
    return mix(0.62, (0, grunt(230, 190, 0.2), 1.0), (0.24, grunt(200, 120, 0.36), 1.1))


def shot() -> np.ndarray:
    """A comic pop gun rather than a real pistol: people hear it hundreds of times."""
    return mix(0.34, (0, burst(0.05, 1500, 8000, 60), 0.9), (0, burst(0.3, 250, 1800, 18), 1.0),
               (0, sweep(0.2, 420, 65, 2) * np.exp(-seconds(0.2) * 16), 1.1))


def reload() -> np.ndarray:
    click = mix(0.09, (0, burst(0.03, 1800, 7000, 150), 1.0), (0, bell(1350, 0.08), 0.12))
    clack = mix(0.12, (0, burst(0.06, 600, 4000, 90), 1.2), (0, bell(820, 0.1), 0.15))
    return mix(0.75, (0.02, click, 0.8), (0.3, burst(0.18, 1500, 5000, 14), 0.18), (0.52, clack, 1.0))


def coins(count: int, gap: float, length: float) -> np.ndarray:
    parts = [(i * gap * rng.uniform(0.8, 1.2), bell(rng.choice([2093, 2349, 2637, 2794]), 0.3), rng.uniform(0.5, 1)) for i in range(count)]
    return mix(length, *parts)


def effects() -> dict[str, np.ndarray]:
    t = seconds(0.9)
    wobble = np.sin(2 * np.pi * np.cumsum(520 * np.exp(-t * 1.7) * (1 + 0.05 * np.sin(2 * np.pi * 9 * t))) / SFX_RATE)
    return {
        "CookingLoop": cooking(),
        "DishReady": mix(0.9, (0, bell(1568, 0.5), 0.8), (0.13, bell(2093, 0.75), 1.0)),
        "Burned": mix(0.8, (0, burst(0.75, 1200, 6000, 5), 0.8), (0, sweep(0.5, 300, 110) * np.exp(-seconds(0.5) * 6), 0.7)),
        "Take": mix(0.16, (0, sweep(0.12, 330, 620, 0.6) * np.exp(-seconds(0.12) * 18), 0.9), (0, burst(0.05, 1500, 5000, 70), 0.3)),
        "Put": mix(0.2, (0, sweep(0.14, 380, 170) * np.exp(-seconds(0.14) * 26), 1.0), (0, bell(1900, 0.18), 0.18),
                   (0, burst(0.05, 500, 3000, 70), 0.5)),
        "Served": tune("C5:1 E5:1 G5:2", 0.07, 0.8, 0.35),
        "Money": mix(0.62, (0, burst(0.05, 1500, 6000, 80), 0.7), (0.07, bell(1976, 0.3), 0.8), (0.14, bell(2637, 0.46), 1.0)),
        "CustomerAngry": angry(),
        "OrderArrived": mix(0.75, (0, bell(1319, 0.7), 1.0), (0, burst(0.02, 2000, 7000, 200), 0.3)),
        "Shot": shot(),
        "Reload": reload(),
        "Hit": mix(0.24, (0, sweep(0.2, 260, 80, 1.5) * np.exp(-seconds(0.2) * 18), 1.0), (0, burst(0.08, 400, 2500, 50), 0.9)),
        "HitConfirmed": mix(0.1, (0, bell(1760, 0.09), 1.0), (0, burst(0.02, 2500, 8000, 200), 0.4)),
        "Death": mix(0.95, (0, fade(wobble * np.exp(-t * 2.2), 0.005, 0.2), 0.9), (0.62, burst(0.25, 90, 700, 16), 1.1)),
        "Respawn": tune("G4:1 C5:1 E5:1 G5:3", 0.075, 0.9, 0.4),
        "MoneyGrab": mix(0.6, (0, burst(0.2, 700, 4000, 16), 0.6), (0.03, coins(7, 0.045, 0.55), 0.8)),
        "Footstep1": footstep(150),
        "Footstep2": footstep(170),
        "Footstep3": footstep(135),
        "Footstep4": footstep(190),
        "PhaseNight": mix(2.2, (0, tune("A4+E4:2 G#4+D4:2 G4+C#4:2 D3+A3+F4:6", 0.17, 2.1, 0.9), 1.0),
                          (0, burst(1.9, 200, 900, 2), 0.12)),
        "PhaseDay": tune("G4:1 B4:1 D5:1 G5+D5+B4:4", 0.13, 1.7, 0.8),
        "Tick": mix(0.07, (0, bell(1150, 0.06), 0.9), (0, burst(0.02, 1500, 5000, 200), 0.5)),
        "Click": mix(0.06, (0, sweep(0.05, 900, 600) * np.exp(-seconds(0.05) * 70), 1.0), (0, burst(0.015, 2000, 6000, 250), 0.4)),
        "Win": tune("G4:1 C5:1 E5:1 G5+C5:2 E5:1 G5+E5+C5:5", 0.13, 2.6, 0.9),
        "Lose": tune("E4+C5:2 D#4+B4:2 D4+A#4:2 C#4+A4:5", 0.24, 2.7, 0.9),
    }


# --- Music -----------------------------------------------------------------


class Loop:
    """Bars are written with notes such as 'A4:1 r:2': pitch and length in units, '+' for more notes at once."""

    def __init__(self, bars: int, units: int, unit: float, swing: float = 0.0):
        self.units, self.unit, self.swing = units, unit, swing
        self.x = np.zeros(round(bars * units * unit * MUSIC_RATE))

    def add(self, bar: int, at: float, sound: np.ndarray, level: float) -> None:
        late = self.swing * self.unit if at % 2 == 1 else 0
        i = round(((bar * self.units + at) * self.unit + late) * MUSIC_RATE)
        np.add.at(self.x, (i + np.arange(sound.size)) % self.x.size, sound * level)

    def play(self, first_bar: int, bars: list[str], instrument, level: float) -> None:
        for bar, notes in enumerate(bars, first_bar):
            at = 0.0
            for note in notes.split():
                names, units = note.split(":")
                for name in names.split("+"):
                    if name != "r":
                        accent = 1.0 if at == 0 else 0.85
                        self.add(bar, at, instrument(pitch(name), float(units) * self.unit), level * accent * rng.uniform(0.93, 1.07))
                at += float(units)
            assert at == self.units, f"bar {bar}: {notes} is {at} units long"


CHORDS = {
    "Am": "A2 E2 A3+C4+E4", "Dm": "D3 A2 A3+D4+F4", "E7": "E3 B2 G#3+D4+E4", "C": "C3 G2 G3+C4+E4", "G": "G2 D3 G3+B3+D4",
    "F": "F2 C3 A3+C4+F4", "D7": "D3 A2 F#3+C4+D4",
}


def strum(low_bar: Loop, bar: int, at: float, notes: str, level: float) -> None:
    for i, name in enumerate(notes.split("+")):
        low_bar.add(bar, at + i * 0.04, pluck(pitch(name), 0.45, MUSIC_RATE, 0.5, 0.18), level)


def day() -> np.ndarray:
    """A light tarantella, 6/8 in A minor: tune, tune with an octave below, middle part, tune."""
    unit = 60 / 114 / 3
    loop = Loop(32, 6, unit)
    tune_a = ["A4:1 C5:1 E5:1 E5:1 D5:1 C5:1", "D5:1 F5:1 D5:1 A4:3", "G#4:1 B4:1 D5:1 D5:1 C5:1 B4:1", "C5:1 E5:1 C5:1 A4:3",
              "A4:1 C5:1 E5:1 A5:1 G5:1 E5:1", "F5:1 E5:1 F5:1 D5:3", "E5:1 D5:1 B4:1 G#4:1 B4:1 D5:1", "C5:2 B4:1 A4:3"]
    tune_b = ["G5:2 E5:1 G5:2 E5:1", "F5:1 E5:1 D5:1 B4:3", "D5:1 E5:1 F5:1 F5:1 E5:1 D5:1", "E5:1 D5:1 C5:1 G4:3",
              "G5:2 E5:1 G5:1 E5:1 C5:1", "A5:1 G5:1 F5:1 C5:3", "E5:1 F5:1 E5:1 D5:1 C5:1 B4:1", "C5:2 B4:1 A4:3"]
    chords_a = "Am Dm E7 Am Am Dm E7 Am".split()
    chords_b = "C G G C C F E7 Am".split()

    def lead(freq, length):
        return pluck(freq, max(0.5, length * 1.6), MUSIC_RATE, 0.9, 0.3)

    for start, part in ((0, tune_a), (8, tune_a), (16, tune_b), (24, tune_a)):
        loop.play(start, part, lead, 0.8)
    loop.play(8, [bar.replace("5", "x").replace("4", "3").replace("x", "4") for bar in tune_a], lead, 0.35)
    for bar, chord in enumerate(chords_a + chords_a + chords_b + chords_a):
        root, fifth, notes = CHORDS[chord].split()
        loop.add(bar, 0, bass(pitch(root), 0.5, MUSIC_RATE), 0.75)
        loop.add(bar, 3, bass(pitch(fifth), 0.5, MUSIC_RATE), 0.6)
        for at in (2, 5):
            strum(loop, bar, at, notes, 0.22)
        for at in range(6):  # tambourine
            loop.add(bar, at, fade(noise(0.06, 4500, 9500, MUSIC_RATE) * np.exp(-seconds(0.06, MUSIC_RATE) * 70), 0.002, 0.01, MUSIC_RATE),
                     0.07 if at % 3 == 0 else 0.03)
    return loop.x


def night() -> np.ndarray:
    """Tiptoeing: plucked bass on every beat, a few short notes above it, 4/4 in D minor."""
    loop = Loop(12, 8, 60 / 98 / 2, swing=0.3)
    loop.play(0, ["D3:2 A2:2 D3:2 F3:2", "D3:2 C#3:2 C3:2 B2:2", "A#2:2 D3:2 G2:2 A#2:2", "A2:2 C#3:2 E3:2 C#3:2",
                  "D3:2 A2:2 D3:2 F3:2", "D3:2 C#3:2 C3:2 B2:2", "A#2:2 D3:2 G2:2 G#2:2", "A2:2 r:2 A2:2 C#3:2",
                  "A#2:2 D3:2 F3:2 D3:2", "A2:2 C#3:2 E3:2 G3:2", "D3:2 F3:2 E3:2 C#3:2", "D3:2 r:2 A2:2 r:2"],
              lambda f, _: bass(f, 0.45, MUSIC_RATE, 0.2), 0.8)
    loop.play(0, ["r:2 D4:1 r:1 F4:1 r:1 D4:1 r:1", "r:4 A4:1 G#4:1 A4:2", "r:2 A#4:1 r:1 A4:1 r:1 G4:1 r:1", "r:4 E4:1 F4:1 E4:1 C#4:1",
                  "r:2 D4:1 r:1 F4:1 r:1 A4:1 r:1", "r:4 D5:1 C#5:1 D5:2", "A#4:1 r:1 A4:1 r:1 G4:1 r:1 F4:1 r:1", "E4:2 C#4:2 r:4",
                  "r:2 D5:1 r:1 C5:1 r:1 A#4:1 r:1", "r:4 A4:1 A#4:1 A4:1 G4:1", "F4:1 r:1 D4:1 r:1 E4:1 r:1 C#4:1 r:1", "D4:2 r:6"],
              lambda f, _: pluck(f, 0.35, MUSIC_RATE, 0.6, 0.16), 0.55)
    pads = ["D4+F4", "D4+F4", "D4+G4", "C#4+G4", "D4+F4", "D4+F4", "D4+G4", "C#4+G4", "D4+F4", "C#4+G4", "D4+F4", "D4+F4"]
    loop.play(0, [f"{p}:8" for p in pads], lambda f, n: reed(f, n, MUSIC_RATE), 0.035)
    for bar in range(12):
        for at in (2, 6):  # brushed off-beat
            loop.add(bar, at, fade(noise(0.09, 2500, 7000, MUSIC_RATE) * np.exp(-seconds(0.09, MUSIC_RATE) * 45), 0.004, 0.02, MUSIC_RATE), 0.035)
    return loop.x


def menu() -> np.ndarray:
    """An easy waltz in G: mandolin with trembling long notes over a soft accordion."""
    unit = 60 / 104 / 2
    loop = Loop(16, 6, unit)

    def lead(freq, length):
        if length < 3 * unit:
            return pluck(freq, max(0.6, length * 1.5), MUSIC_RATE, 0.7, 0.4)
        beat = 0.085
        x = np.zeros(int((length + 0.5) * MUSIC_RATE))
        for i in range(int(length / beat)):
            note = pluck(freq, 0.45, MUSIC_RATE, 0.6, 0.22) * (1.0 if i == 0 else 0.42 + 0.1 * np.sin(i * 0.7))
            at = int(i * beat * MUSIC_RATE)
            x[at : at + note.size] += note[: x.size - at]
        return x

    loop.play(0, ["B4:3 D5:1 G5:2", "F#5:2 E5:1 D5:3", "E5:3 C5:1 E5:2", "D5:6", "C5:3 D5:1 E5:2", "D5:2 C5:2 A4:2", "B4:3 A4:1 B4:2", "A4:6",
                  "B4:3 D5:1 G5:2", "F#5:2 E5:1 D5:3", "E5:2 G5:2 E5:2", "D5:4 B4:2", "C5:2 E5:2 C5:2", "C5:2 A4:2 F#4:2", "G4:4 B4:2", "G4:6"],
              lead, 0.6)
    for bar, chord in enumerate("G G C G Am D7 G D7 G G C G Am D7 G G".split()):
        root, _, notes = CHORDS[chord].split()
        loop.add(bar, 0, bass(pitch(root), 0.8, MUSIC_RATE, 0.45), 0.7)
        for at in (2, 4):
            strum(loop, bar, at, notes, 0.2)
        for name in notes.split("+"):
            loop.add(bar, 0, reed(pitch(name), 6 * unit, MUSIC_RATE), 0.05)
    return loop.x


# --- Files and checks ------------------------------------------------------


def loudest(x: np.ndarray, rate: int) -> float:
    n = min(x.size, int(0.05 * rate))
    power = np.convolve(x**2, np.ones(n) / n, "valid")
    return float(np.sqrt(power.max()))


def write(path: Path, x: np.ndarray, rate: int, level: float) -> None:
    x = x - x.mean() if "Loop" in path.stem or "Music" in str(path) else x
    x = x * min(level, PEAK / np.abs(x).max())
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(rate)
        f.writeframes(np.round(x * 32767).astype("<i2").tobytes())


def db(x: float) -> float:
    return 20 * np.log10(max(x, 1e-9))


def check() -> int:
    problems = 0
    print(f"{'file':<16}{'sec':>7}{'peak dB':>9}{'rms dB':>8}{'loudest':>9}{'DC':>9}{'ends':>8}  loop seam")
    for path in sorted(OUT.rglob("*.wav")):
        with wave.open(str(path)) as f:
            rate = f.getframerate()
            x = np.frombuffer(f.readframes(f.getnframes()), "<i2") / 32768
        loops = "Music" in path.parts or "Loop" in path.stem
        faults = []
        if np.abs(x).max() > 0.95:
            faults.append("clips")
        if abs(x.mean()) > 0.005:
            faults.append("DC offset")
        ends = max(abs(x[0]), abs(x[-1]))
        seam = ""
        if loops:
            # The jump from the last sample to the first, compared with the jumps inside
            jumps = np.abs(np.diff(x))
            size, usual = abs(x[0] - x[-1]), np.percentile(jumps, 99)
            seam = f"jump {size:.4f}, 99% inside are below {usual:.4f}"
            if size > usual:
                faults.append("seam")
        elif ends > 0.01:
            faults.append("does not start or end at zero")
        problems += len(faults)
        rms = float(np.sqrt(np.mean(x**2)))
        print(f"{path.stem:<16}{x.size / rate:>7.2f}{db(np.abs(x).max()):>9.1f}{db(rms):>8.1f}{db(loudest(x, rate)):>9.1f}"
              f"{x.mean():>9.4f}{ends:>8.4f}  {seam}{'  <-- ' + ', '.join(faults) if faults else ''}")
    print(f"{problems} problems")
    return problems


def main() -> None:
    if "--check" not in sys.argv:
        for name, x in effects().items():
            write(OUT / "SFX" / f"{name}.wav", x, SFX_RATE, SFX_LOUDNESS / loudest(x, SFX_RATE))
        for name, x in (("Menu", menu()), ("Day", day()), ("Night", night())):
            write(OUT / "Music" / f"{name}.wav", x, MUSIC_RATE, MUSIC_LOUDNESS / np.sqrt(np.mean(x**2)))
    sys.exit(1 if check() else 0)


if __name__ == "__main__":
    main()
