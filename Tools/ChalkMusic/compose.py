"""Composes the music of every land: a calm layer, and a combat layer of exactly the same length on the same beat.

    python compose.py <folder of Assets/ChalkEngine/Audio>          everything (about twenty seconds)
    python compose.py <folder of Assets/ChalkEngine/Audio> Swamp    just this land

Needs numpy, scipy and ffmpeg. The calm layer of the forest is Music.ogg, which was not made here; only its combat layer is.
Every note rings on across the seam, so the loops have none.
"""
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from scipy.signal import butter, lfilter, sosfilt

SR = 44100
NAMES = {n: i for i, n in enumerate("C C# D D# E F F# G G# A A# B".split())}


def hz(note):
    """'F#3' or a midi number."""
    if isinstance(note, str):
        note = NAMES[note[:-1]] + 12 * (int(note[-1]) + 1)
    return 440 * 2 ** ((note - 69) / 12)


def times(seconds):
    return np.arange(int(seconds * SR)) / SR


def low(x, f, order=2):
    return sosfilt(butter(order, min(f, SR * 0.45), "low", fs=SR, output="sos"), x)


def high(x, f, order=2):
    return sosfilt(butter(order, f, "high", fs=SR, output="sos"), x)


def band(x, a, b):
    return sosfilt(butter(2, (a, b), "band", fs=SR, output="sos"), x)


# ------------------------------------------------------------------ instruments. All return mono, peak about 1

RNG = np.random.default_rng(7)


def pluck(f, seconds=2.5, bright=0.5, damp=0.996):
    """Karplus-Strong string, retuned by reading it a little faster or slower."""
    n = max(2, int(round(SR / f - 0.5)))
    count = int(seconds * SR * 1.05)
    burst = np.zeros(count)
    noise = low(RNG.uniform(-1, 1, n), 800 + 9000 * bright, 1)
    burst[:n] = noise - noise.mean()
    a = np.zeros(n + 2)
    a[0], a[n], a[n + 1] = 1, -damp * 0.5, -damp * 0.5
    y = lfilter([1], a, burst)
    y = np.interp(np.arange(int(seconds * SR)) * f * (n + 0.5) / SR, np.arange(count), y, right=0)
    y *= np.minimum(1, (len(y) - np.arange(len(y))) / (0.1 * SR))
    return y / (abs(y).max() + 1e-9)


def mallet(f, seconds=1.4, partials=((1, 1, 1), (3.93, 0.25, 0.25), (9.6, 0.08, 0.08))):
    t = times(seconds)
    y = sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t / (seconds * 0.24 * d)) for r, a, d in partials if f * r < 16000)
    return y * np.minimum(1, t / 0.002)


def bell(f, seconds=4.0):
    return mallet(f, seconds, ((1, 1, 1.0), (2.0, 0.45, 0.8), (3.01, 0.22, 0.6), (4.23, 0.16, 0.4), (6.1, 0.08, 0.25))) * 0.7


def saws(f, seconds, voices=5, spread=0.006):
    t = times(seconds)
    y = np.zeros(len(t))
    for k in range(voices):
        g = f * (1 + spread * (k / max(1, voices - 1) - 0.5) * 2)
        y += 2 * ((g * t + RNG.random()) % 1) - 1
    return y / voices


def swell(n, attack, release):
    t = np.arange(n) / SR
    return np.clip(t / attack, 0, 1) ** 1.3 * np.clip((n / SR - t) / release, 0, 1)


def pad(f, seconds, dark=900):
    y = low(saws(f, seconds + 1.2), dark, 2)
    return y * swell(len(y), 0.9, 1.2) * 1.6


def flute(f, seconds, breath=0.10):
    t = times(seconds + 0.12)
    vibrato = 0.004 * np.sin(2 * np.pi * 5 * t) * np.clip((t - 0.25) * 3, 0, 1)
    phase = 2 * np.pi * np.cumsum(f * (1 + vibrato)) / SR
    y = np.sin(phase) + 0.22 * np.sin(2 * phase) + 0.08 * np.sin(3 * phase) + breath * band(RNG.standard_normal(len(t)), f * 0.8, min(f * 3, 15000))
    return y * swell(len(t), 0.06, 0.14) * 0.8


def drum(f0, f1, seconds, snap=0.3, tone=2500):
    t = times(seconds)
    f = f1 + (f0 - f1) * np.exp(-t / 0.035)
    y = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / (seconds * 0.26))
    return y + snap * low(RNG.standard_normal(len(t)), tone) * np.exp(-t / 0.018)


def shaker(seconds=0.09, f=6000):
    t = times(seconds)
    return high(RNG.standard_normal(len(t)), f) * np.minimum(1, t / 0.012) * np.exp(-t / 0.025) * 0.5


def block(f=900):
    t = times(0.18)
    return (np.sin(2 * np.pi * f * t) + 0.5 * np.sin(2 * np.pi * f * 1.51 * t)) * np.exp(-t / 0.022)


def chug(f, seconds=0.2, dark=1700):
    """Low strings, short and rough."""
    y = low(saws(f, seconds, 4, 0.008), dark) + 0.5 * low(saws(f * 2, seconds, 3, 0.008), dark * 1.3)
    return np.tanh(y * 2.2) * swell(len(y), 0.008, seconds * 0.7) * 0.8


def brass(f, seconds):
    y = saws(f, seconds, 5, 0.005)
    n = len(y)
    dark, light = low(y, 500), low(y, 2200)
    open_ = np.clip(np.arange(n) / SR / 0.12, 0, 1) * np.exp(-np.arange(n) / SR / (seconds * 0.7))
    return np.tanh((dark * (1 - open_) + light * open_) * 2) * swell(n, 0.03, 0.2) * 0.8


# ------------------------------------------------------------------ the tape

class Tape:
    def __init__(self, bpm, bars, beats=4, samples=None, offset=0.0):
        self.beat = 60 / bpm
        self.beats = beats
        self.n = samples or int(round(bars * beats * self.beat * SR))
        self.dry, self.wet = np.zeros((self.n, 2)), np.zeros((self.n, 2))
        self.offset = offset

    def add(self, sound, bar, beat, volume=0.5, pan=0.0, space=0.3, loose=0.006):
        start = int((self.offset + (bar * self.beats + beat) * self.beat + RNG.uniform(0, loose)) * SR)
        at = (start + np.arange(len(sound))) % self.n
        sides = np.array([np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)]) * volume * RNG.uniform(0.92, 1.05)
        both = sound[:, None] * sides
        np.add.at(self.dry, at, both * (1 - space * 0.4))
        np.add.at(self.wet, at, both * space)

    def finish(self, loudness, room=2.2):
        n = min(self.n, int(room * 1.6 * SR))
        t = np.arange(n) / SR
        out = self.dry.copy()
        for side in range(2):
            echo = low(np.random.default_rng(90 + side).standard_normal(n), 4200, 1) * np.exp(-t / (room * 0.30)) * np.minimum(1, t / 0.012)
            echo /= np.sqrt((echo ** 2).sum())
            # Multiplying spectra wraps around, which is what a loop wants.
            out[:, side] += np.fft.irfft(np.fft.rfft(self.wet[:, side]) * np.fft.rfft(echo, self.n), self.n) * 1.3
        spectrum = np.fft.rfft(out, axis=0)
        spectrum[: int(32 * self.n / SR)] = 0
        out = np.fft.irfft(spectrum, self.n, axis=0)
        out *= loudness / np.sqrt((out ** 2).mean())
        return np.tanh(out * 1.1) / 1.1


def chord(root, kind="min"):
    steps = dict(min=(0, 3, 7), maj=(0, 4, 7), sus=(0, 5, 7), five=(0, 7, 12), min7=(0, 3, 7, 10), maj7=(0, 4, 7, 11), dom=(0, 4, 7, 10))[kind]
    base = NAMES[root[:-1]] + 12 * (int(root[-1]) + 1)
    return [base + s for s in steps]


def battle(tape, bars, roots, style="taiko", fill=4):
    """The combat layer: drums, a pulse of low strings on the chords of the calm layer, stabs at the ends of phrases."""
    big = drum(115, 52, 0.9, 0.45, 1800)
    mid = drum(190, 98, 0.5, 0.5, 2600)
    small = drum(290, 165, 0.3, 0.6, 4000)
    steps = tape.beats * 2
    for bar in range(bars):
        root = roots[bar % len(roots)]
        root = NAMES[root[:-1]] + 12 * (int(root[-1]) + 1)
        last = bar % fill == fill - 1
        for s in range(steps):
            strong = s % 2 == 0
            accent = {"taiko": s in (0, 3, 6), "gallop": s % 4 != 1, "tribal": s in (0, 1, 3, 6), "march": strong}[style]
            tape.add(chug(hz(root + (12 if s in (3, 7) else 7 if s == 5 else 0)), tape.beat * 0.42), bar, s / 2, 0.75 if accent else 0.45, -0.25 + 0.5 * (s % 2), 0.2)
            if accent:
                tape.add(big, bar, s / 2, 0.55 if s == 0 else 0.36, 0, 0.35)
            if s % 4 == 2:
                tape.add(mid, bar, s / 2, 0.6, 0.3, 0.4)
            for q in (0, 0.25):
                tape.add(shaker(), bar, s / 2 + q, 0.45 if q == 0 else 0.26, 0.4 if q else -0.4, 0.15)
        if last:
            for k in range(8):
                tape.add(small if k < 5 else mid, bar, tape.beats - 2 + k / 4, 0.28 + 0.05 * k, -0.6 + 0.17 * k, 0.35)
        if bar % fill == 0:
            for step in (0, 7, 12):
                tape.add(brass(hz(root + 12 + step), tape.beat * 2.4), bar, 0, 0.36, (step - 6) / 20, 0.6)
        if last:
            for step in (0, 7):
                tape.add(brass(hz(root + 12 + step), tape.beat * 0.9), bar, tape.beats - 3, 0.24, (step - 4) / 16, 0.6)


def sing(tape, voice, melody, first, volume, pan=0.0, space=0.5, shift=0):
    """melody: one string per bar, 'beat:note:length' separated by blanks."""
    for i, bar in enumerate(melody):
        for word in bar.split():
            beat, note, length = word.split(":")
            tape.add(voice(hz(note) * 2 ** shift, float(length) * tape.beat), first + i, float(beat), volume, pan, space, 0.012)


# ------------------------------------------------------------------ the lands

def forest():
    """Only the combat layer. Music.ogg: 100 beats a minute in D over an A, its beats fall 0.29 s after the start."""
    tape = Tape(100, 24, samples=2540373, offset=0.29)
    battle(tape, 24, ["D2", "D2", "A1", "D2"], "taiko")
    return None, tape.finish(0.12, 1.5)


def desert():
    """D phrygian with a major third. An oud, a flute, one drum and a lot of space."""
    roots = ["D2", "D2", "D#2", "D2", "G2", "D#2", "C2", "D2"]
    tape = Tape(92, 24)
    low_, high_ = drum(150, 78, 0.6, 0.25, 1500), drum(330, 240, 0.16, 0.7, 5000)
    riff = ["0:D3:1 .75:F#3:1 1.5:G3:1 2:F#3:1 2.5:D#3:1 3:D3:1", "0:D3:1 1:A3:1 1.5:G3:1 2:F#3:1 3:D#3:1 3.5:D3:1",
            "0:D#3:1 .75:G3:1 1.5:A#3:1 2.5:A3:1 3:G3:1", "0:F#3:1 1:D#3:1 1.5:D3:1 2.5:C3:1 3:D3:1"]
    air = ["0:A4:2.5 2.5:A#4:.5 3:A4:1", "0:G4:1 1:F#4:3", "0:G4:1.5 1.5:A4:.5 2:A#4:2", "0:A4:.5 .5:G4:.5 1:F#4:3",
           "0:D5:2.5 2.5:C5:.5 3:A#4:1", "0:A#4:1 1:A4:1 2:G4:2", "0:G4:1 1:A4:.5 1.5:G4:.5 2:D#4:2", "0:D4:4"]
    for bar in range(24):
        root = roots[bar % 8]
        f = hz(root)
        tape.add(pad(f * 2, 4 * tape.beat, 420), bar, 0, 0.30, -0.3, 0.6)
        tape.add(pad(f * 3, 4 * tape.beat, 520), bar, 0, 0.16, 0.3, 0.6)
        for beat, sound, v in ((0, low_, 0.5), (1.5, high_, 0.16), (2.0, low_, 0.28), (2.5, high_, 0.12), (3.0, high_, 0.2), (3.5, high_, 0.1)):
            tape.add(sound, bar, beat, v, 0.15, 0.45)
    for bar in range(0, 24, 4):
        sing(tape, lambda f, s: pluck(f, 1.6, 0.75, 0.993), riff, bar, 0.36, -0.25, 0.35)
    for bar in (8, 16):
        sing(tape, flute, air, bar, 0.20 if bar == 8 else 0.23, 0.25, 0.8)
    fight = Tape(92, 24)
    battle(fight, 24, roots, "tribal")
    return tape.finish(0.12, 3.0), fight.finish(0.12, 1.6)


def swamp():
    """E minor, slow and a little crooked: bass, marimba, wood and frogs."""
    roots = ["E2", "E2", "G2", "A2", "E2", "C2", "B1", "E2"]
    kinds = ["min7", "min7", "maj7", "min7", "min7", "maj7", "dom", "min7"]
    tape = Tape(80, 24)
    for bar in range(24):
        root, kind = roots[bar % 8], kinds[bar % 8]
        notes = chord(root, kind)
        for beat, step, v in ((0, 0, 0.6), (1.66, 0, 0.35), (2, 2, 0.42), (3.33, 3, 0.35)):
            tape.add(low(pluck(hz(notes[step]), 1.6, 0.25, 0.992), 700) * 1.5, bar, beat, v, 0, 0.15)
        pattern = [2, 3, 1, 2, 3, 0, 1, 3]
        for i, k in enumerate(pattern):
            if (bar * 5 + i * 3) % 7 == 0:
                continue
            tape.add(mallet(hz(notes[k] + 24), 0.9), bar, i / 2 + (0.16 if i % 2 else 0), 0.20, 0.45 if i % 2 else -0.45, 0.45)
        tape.add(block(620), bar, 1, 0.16, 0.5, 0.5)
        tape.add(block(820), bar, 3, 0.13, 0.5, 0.5)
        tape.add(block(700), bar, 3.66, 0.08, 0.5, 0.5)
        for step in notes[1:]:
            tape.add(pad(hz(step + 12), 4 * tape.beat, 600), bar, 0, 0.10, (step % 5 - 2) / 4, 0.6)
        if bar % 3 == 1:  # a frog, and its neighbour
            for k, (f, pan) in enumerate(((165, -0.8), (140, 0.8))):
                t = times(0.22)
                croak = band(np.sign(np.sin(2 * np.pi * f * t)) * (0.5 + 0.5 * np.sin(2 * np.pi * 34 * t)), 300, 1200) * swell(len(t), 0.02, 0.08)
                tape.add(croak, bar, 2.5 + k * 0.75, 0.10, pan, 0.6)
    tune = ["0:B3:1 1.16:D4:.8 2:E4:1.6", "0:G4:.6 .66:E4:.6 1.5:D4:1 2.66:B3:1.2", "0:D4:1 1.16:B3:.8 2:A3:.6 2.66:G3:1.3", "0:A3:1 1:C4:1 2:B3:2",
            "0:E4:1 1.16:G4:.8 2:A4:1.6", "0:G4:1 1:E4:1 2:C4:1.8", "0:D#4:1.4 1.66:F#4:.6 2.5:A4:1", "0:G4:.6 .66:F#4:.6 1.33:E4:2.4"]
    def reed(f, s):
        y = flute(f, s, 0.05)
        return np.tanh(y * 2.5) * 0.7
    sing(tape, reed, tune, 8, 0.17, -0.1, 0.7)
    sing(tape, reed, tune, 16, 0.17, -0.1, 0.7)
    fight = Tape(80, 24)
    battle(fight, 24, roots, "gallop")
    return tape.finish(0.12, 2.4), fight.finish(0.12, 1.6)


def rocky():
    """G mixolydian, a walking song: picked strings, a whistle, a drum for the feet."""
    roots = ["G2", "G2", "F2", "C3", "G2", "D2", "F2", "G2"]
    kinds = ["maj", "maj", "maj", "maj", "maj", "sus", "maj", "maj"]
    tape = Tape(108, 24)
    step_, clap = drum(120, 62, 0.4, 0.2, 1200), block(1300)
    for bar in range(24):
        root, kind = roots[bar % 8], kinds[bar % 8]
        notes = chord(root, kind)
        high_ = [n + 12 for n in notes] + [notes[0] + 24]
        for i, k in enumerate((0, 2, 1, 3, 2, 1, 3, 2)):
            tape.add(pluck(hz(high_[k]), 1.3, 0.8, 0.994), bar, i / 2, 0.30 if i % 4 == 0 else 0.21, -0.35 + 0.1 * k, 0.25)
        tape.add(pluck(hz(notes[0]), 2.0, 0.35, 0.995), bar, 0, 0.5, 0.1, 0.15)
        tape.add(pluck(hz(notes[2]), 1.6, 0.35, 0.995), bar, 2, 0.4, 0.1, 0.15)
        for n in notes:
            tape.add(pad(hz(n + 12), 4 * tape.beat, 700), bar, 0, 0.06, (n % 7 - 3) / 5, 0.6)
        tape.add(step_, bar, 0, 0.42, 0, 0.3)
        tape.add(step_, bar, 2, 0.32, 0, 0.3)
        for beat in (1, 3):
            tape.add(clap, bar, beat, 0.08, 0.35, 0.6)
            tape.add(shaker(), bar, beat, 0.14, -0.4, 0.3)
    tune = ["0:D5:1.5 1.5:E5:.5 2:D5:1 3:B4:1", "0:G4:1 1:A4:1 2:B4:2", "0:C5:1.5 1.5:B4:.5 2:A4:1 3:F4:1", "0:G4:1 1:E4:1 2:G4:2",
            "0:D5:1 1:G5:1.5 2.5:F5:.5 3:D5:1", "0:E5:1 1:D5:1 2:A4:2", "0:C5:1 1:A4:1 2:F4:1 3:A4:1", "0:G4:3.5"]
    def whistle(f, s):
        return flute(f, s, 0.16) * 0.9
    sing(tape, whistle, tune, 8, 0.17, 0.2, 0.8)
    sing(tape, whistle, tune, 16, 0.17, 0.2, 0.8)
    sing(tape, lambda f, s: pluck(f, 1.5, 0.6, 0.995), tune, 16, 0.24, -0.2, 0.4, -1)
    fight = Tape(108, 24)
    battle(fight, 24, ["G1", "G1", "F1", "C2", "G1", "D2", "F1", "G1"], "march")
    return tape.finish(0.12, 2.0), fight.finish(0.12, 1.5)


def ice():
    """A minor with a raised sixth, in three. Bells and cold air."""
    roots = ["A2", "A2", "F2", "C3", "A2", "D3", "E2", "A2"]
    kinds = ["min", "min", "maj7", "maj", "min", "maj", "min7", "sus"]
    tape = Tape(84, 32, 3)
    for bar in range(32):
        root, kind = roots[bar % 8], kinds[bar % 8]
        notes = chord(root, kind)
        for k, n in enumerate(notes):
            tape.add(pad(hz(n + 12), 3 * tape.beat, 1000), bar, 0, 0.15, (k - 1) / 2, 0.8)
        tape.add(low(pad(hz(notes[0]), 3 * tape.beat, 300), 300), bar, 0, 0.4, 0, 0.3)
        up = [notes[0] + 24, notes[2] + 24, notes[1] + 36, notes[2] + 24, notes[0] + 36, notes[1] + 24]
        for i, n in enumerate(up):
            if (bar + i) % 5 == 4:
                continue
            tape.add(bell(hz(n), 2.2), bar, i / 2, 0.13 if i else 0.18, -0.6 + 0.24 * i, 0.8)
        if bar % 4 == 2:
            t = times(3.5)
            breath = band(RNG.standard_normal(len(t)), 700, 2400) * np.sin(np.pi * t / 3.5) ** 2
            tape.add(breath, bar, 0, 0.10, 0.4 if bar % 8 == 2 else -0.4, 0.8)
    tune = ["0:E5:2 2:C5:1", "0:B4:1 1:A4:2", "0:C5:2 2:E5:1", "0:G5:2 2:E5:1", "0:A5:2 2:E5:1", "0:F#5:1 1:D5:2", "0:B4:2 2:D5:1", "0:E5:3"]
    sing(tape, lambda f, s: bell(f, 4.0), tune, 8, 0.26, 0.1, 0.8)
    sing(tape, lambda f, s: flute(f, s, 0.14), tune, 16, 0.12, -0.2, 0.9)
    sing(tape, lambda f, s: bell(f, 4.0), tune, 24, 0.24, 0.1, 0.8)
    sing(tape, lambda f, s: flute(f, s, 0.14), tune, 24, 0.10, -0.2, 0.9, -1)
    fight = Tape(84, 32, 3)
    battle(fight, 32, ["A1", "A1", "F1", "C2", "A1", "D2", "E2", "A1"], "gallop", 8)
    return tape.finish(0.11, 3.6), fight.finish(0.12, 2.0)


LANDS = dict(Forest=forest, Desert=desert, Swamp=swamp, RockyMountains=rocky, IceMountains=ice)


# ------------------------------------------------------------------ voices of the new enemies

def caw():
    out = []
    for f, s in ((620, 0.20), (560, 0.24)):
        t = times(s)
        p = np.cumsum(f * (1 + 0.18 * np.sin(np.pi * t / s) - 0.1 * t / s)) / SR
        rasp = (2 * (p % 1) - 1) * (0.55 + 0.45 * np.sign(np.sin(2 * np.pi * 95 * t))) + 0.35 * RNG.standard_normal(len(t))
        out += [band(rasp, 800, 3400) * swell(len(t), 0.02, 0.07), np.zeros(int(0.07 * SR))]
    return np.concatenate(out)


def screech():
    t = times(1.0)
    f = 2500 - 900 * t ** 0.7 + 130 * np.sin(2 * np.pi * 27 * t)
    p = 2 * np.pi * np.cumsum(f) / SR
    y = np.sin(p) + 0.5 * np.sin(2 * p) + 0.45 * band(RNG.standard_normal(len(t)), 1800, 6000)
    return y * swell(len(t), 0.03, 0.6)


def rattle():
    n = int(0.75 * SR)
    y = np.zeros(n + 2000)
    at = 0.0
    while at < 0.72:
        tick = high(RNG.standard_normal(420), 3800) * np.exp(-np.arange(420) / 70)
        i = int(at * SR)
        y[i:i + 420] += tick * RNG.uniform(0.6, 1)
        at += RNG.uniform(0.014, 0.021)
    return y * swell(len(y), 0.12, 0.2)


def snake_strike():
    """A sharp hiss that shoots forward, and the snap of the jaws."""
    t = times(0.42)
    air = band(RNG.standard_normal(len(t)), 3200, 9500) * np.minimum(1, t / 0.05) ** 2 * np.exp(-np.maximum(0, t - 0.09) * 13)
    snap = np.zeros(len(t))
    i = int(0.10 * SR)
    n = np.arange(900)
    snap[i:i + 900] = (np.sin(2 * np.pi * 1500 * n / SR) + 0.8 * RNG.standard_normal(900)) * np.exp(-n / 110)
    return air / abs(air).max() + 0.9 * snap / abs(snap).max()


def snake_death():
    """The hiss runs out of breath, while the rattle slows down and stops."""
    t = times(1.25)
    air = band(RNG.standard_normal(len(t)), 2200, 7000) * (0.75 + 0.25 * np.sin(2 * np.pi * (15 * t - 5 * t ** 2)))
    y = air / abs(air).max() * np.minimum(1, t / 0.03) * np.exp(-2.6 * t)
    at, gap = 0.08, 0.022
    while at < 1.15:
        tick = high(RNG.standard_normal(420), 3500) * np.exp(-np.arange(420) / 75)
        i = int(at * SR)
        y[i:i + 420] += 0.6 * tick / abs(tick).max() * (1 - at / 1.4)
        at += gap
        gap *= 1.17
    return y * swell(len(y), 0.005, 0.15)


def write(path, sound, codec):
    data = np.asarray(sound, np.float32)
    channels = 1 if data.ndim == 1 else 2
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", str(channels), "-i", "-", *codec, path], input=data.tobytes(), check=True)


def produce(folder, name):
    calm, fight = LANDS[name]()
    if calm is not None:
        assert len(calm) == len(fight)
        write(f"{folder}/Music_{name}.ogg", calm, ["-c:a", "libvorbis", "-q:a", "4"])
    write(f"{folder}/Combat_{name}.ogg", fight, ["-c:a", "libvorbis", "-q:a", "4"])
    return f"{name}: {len(fight) / SR:.1f} s"


if __name__ == "__main__":
    folder, only = sys.argv[1], sys.argv[2:]
    names = only or list(LANDS)
    with ProcessPoolExecutor(5) as pool:
        print(*pool.map(produce, [folder] * len(names), names), sep="\n")
    if not only:
        for name, voice in (("Caw", caw), ("Screech", screech), ("Rattle", rattle),
                            ("SnakeStrike", snake_strike), ("SnakeDeath", snake_death)):
            y = voice()
            write(f"{folder}/{name}.wav", y / abs(y).max() * 0.8, ["-c:a", "pcm_s16le"])
