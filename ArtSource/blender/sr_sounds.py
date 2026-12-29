"""Sounds of Speed Runner: every sound cue and the three music loops, synthesised from nothing but the numbers in this file.

    PY=/Applications/Blender.app/Contents/Resources/5.3/python/bin/python3.13
    $PY -I -B sr_sounds.py --out <staging folder> [--install]

Writes <id>.wav, 44.1 kHz, 16 bit: cues in mono, music in stereo. It needs numpy, which ships inside Blender; Blender itself does not
run. There are no samples, no recordings and no input files. The only random source is numpy's PCG64 with a fixed seed for every
sound, so a second run gives the same bytes (same machine, same numpy) and a change of one sound leaves the others alone.

How the parts fit together:
- Everything is in F major. Cues use only F G A C D, five notes that rub against none of the chords in the music.
- A runner makes exactly 3 steps a second (StepClock.TicksPerStep). The run music has 180 beats a minute, the hall music 90, so
  steps and music never drift against each other.
- All loops have the same length and the same chords at the same moment. A cross-fade between two of them fits at every place, when the
  second one starts at the timeSamples of the first. mus-chase is no piece of its own but a faster layer that is faded in over mus-run.
- The files carry the mix: a level in CUES is the loudness at volume 1. Steps are quietest, a stomp is loudest.
- A loop is written on a ring: a tail that runs over the end goes on at the start. The seam is an ordinary place of the sound.
"""
import hashlib
import sys
import wave
from pathlib import Path

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

RATE = 44100
SEED = 20261227
PEAK_DBFS = -3.5                    # nothing is written louder; the design allows -3
TAU = 2 * np.pi

NOTE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def hz(name):
    """Frequency of a note: "A4" is 440 Hz, "Bb3" a B flat."""
    midi = NOTE[name[0]] + (-1 if "b" in name[1:] else 0) + 12 * (int(name[-1]) + 1)
    return 440.0 * 2 ** ((midi - 69) / 12)


# ---------------------------------------------------------------- building blocks

def samples(seconds):
    return int(round(seconds * RATE))


def times(n):
    return np.arange(n) / RATE


def dice(name):
    """A random source of its own for every sound."""
    return np.random.default_rng([SEED, int(hashlib.sha256(name.encode()).hexdigest()[:8], 16)])


def fall(n, tau, attack=0.002):
    """Rises on a half cosine within attack, then falls with the time constant tau."""
    t = times(n)
    rise = 0.5 - 0.5 * np.cos(np.pi * np.clip(t / attack, 0, 1))
    return rise * np.exp(-np.maximum(t - attack, 0) / tau)


def curve(n, *points):
    """A line through (second, value) points, with soft corners."""
    at, values = zip(*points)
    line = np.interp(times(n), at, values)
    soft = np.hanning(samples(0.006) | 1)
    k = len(soft) // 2
    return np.convolve(np.pad(line, k, mode="edge"), soft / soft.sum(), mode="valid")


def shaped(x, gain_of, ring=False):
    """Filters x with a gain for every frequency. The curves here are smooth and wide, so nothing rings."""
    n = len(x) if ring else 2 * len(x)
    return np.fft.irfft(np.fft.rfft(x, n) * gain_of(np.fft.rfftfreq(n, 1 / RATE)), n)[: len(x)]


def bell_curve(middle, octaves):
    """Gain with a hump: 1 at the middle, down to 0.6 at the given distance in octaves."""
    return lambda f: np.exp(-0.5 * (np.log2(np.maximum(f, 1.0) / middle) / octaves) ** 2)


def dull(above, order=2):
    return lambda f: 1 / (1 + (f / above) ** (2 * order))


def hiss(n, rng, middle, octaves, ring=False):
    """Noise around a frequency, at a mean level of 1."""
    x = shaped(rng.standard_normal(n), bell_curve(middle, octaves), ring)
    return x / np.sqrt(np.mean(x ** 2))


def moving_hiss(n, rng, path, octaves):
    """Noise whose middle frequency follows path (Hz for every sample): fixed bands that fade into each other."""
    low, high = np.log2(path.min()) - 1, np.log2(path.max()) + 1
    bands = np.arange(low, high, 0.5)
    out = np.zeros(n)
    for band in bands:
        out += hiss(n, rng, 2 ** band, 0.35) * np.exp(-0.5 * ((np.log2(path) - band) / octaves) ** 2)
    return out / np.sqrt(len(bands))


def glide(n, path, partials=((1, 1.0),)):
    """A tone whose frequency follows path; partials are (multiple, level)."""
    phase = TAU * np.cumsum(np.broadcast_to(path, n)) / RATE
    return sum(level * np.sin(k * phase) for k, level in partials)


def closed(x):
    """x with its last 6 ms faded out, so that a note that is cut off does not click."""
    m = min(samples(0.006), len(x) // 4)
    return np.concatenate((x[:-m], x[-m:] * (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, m)))))


def struck(n, f, partials, attack=0.002):
    """Something that was hit: partials are (multiple, level, time constant). High ones are held back."""
    out = np.zeros(n)
    for k, level, tau in partials:
        if k * f < 9000:
            out += level / (1 + (k * f / 5200) ** 4) * np.sin(TAU * k * f * times(n)) * fall(n, tau, attack)
    return closed(out)


def put(target, at, x, level=1.0):
    """Adds x to target from a second on; what runs over the end is cut."""
    i = samples(at)
    if i >= len(target):
        raise ValueError(f"a part begins {at} s after the start, behind the end of its sound")
    m = min(len(x), len(target) - i)
    target[i:i + m] += level * closed(x)[:m]


# Three toys that play the notes of the cues.

def marimba(f, seconds, ring=1.0):
    tau = ring * 0.16 * (440 / f) ** 0.5
    return struck(samples(seconds), f, ((1, 1.0, tau), (3.93, 0.16, tau / 4), (9.4, 0.03, tau / 10)), 0.003)


def celesta(f, seconds, ring=1.0):
    tau = ring * 0.30 * (880 / f) ** 0.5
    return struck(samples(seconds), f, ((1, 1.0, tau), (2, 0.18, tau / 2), (2.76, 0.10, tau / 4), (4.1, 0.05, tau / 7)), 0.002)


def coin(f, seconds):
    return struck(samples(seconds), f, ((1, 1.0, 0.13), (1.503, 0.42, 0.09), (2.74, 0.10, 0.03)), 0.002)


def grains(n, rng, count, middle, density, length=0.004):
    """Snow under pressure: many tiny breaks. density gives the likelihood over time, 0 to 1."""
    out = np.zeros(n)
    chance = density / density.sum()
    m = samples(3 * length)
    for _ in range(count):
        i = int(rng.choice(n, p=chance))
        size = rng.uniform(0.3, 1.0) ** 2
        grain = hiss(m, rng, middle * 2 ** rng.uniform(-0.7, 0.7), 0.6) * fall(m, length * rng.uniform(0.5, 1.2), 0.0008)
        put(out, i / RATE, grain, size)
    return out


def padded(x, push):
    """Rounds off the tops, like a blow through a thick mat: more body at the same peak."""
    return np.tanh(push * x / np.abs(x).max())


# ---------------------------------------------------------------- cues: feet and snow

def spark_step(n, rng):
    """A soft tick: a small round piece of wood, damped at once. It must bear three times a second for minutes, so no two of the four
    variants are struck in quite the same place. The note itself stays: the game raises it with the rim of the Speedo."""
    ring, bright, place = rng.uniform(0.85, 1.15), rng.uniform(0.6, 1.4), rng.uniform(2.3, 2.6)
    tick = struck(n, hz("F5"), ((1, 1.0, 0.016 * ring), (place, 0.16 * bright, 0.006)), 0.0022)
    return tick + 0.05 * hiss(n, rng, 1700, 0.5) * fall(n, 0.006, 0.0015)


def snow_step(n, rng):
    """Boot on packed snow: grains that come thick at first, over a dull press. Another rng gives another variant."""
    density = curve(n, (0, 1), (0.015, 0.9), (0.05, 0.35), (0.085, 0))
    crunch = grains(n, rng, 38, 2300, np.maximum(density, 0))
    press = hiss(n, rng, 420, 0.6) * fall(n, 0.022, 0.004)
    return shaped(crunch + 0.30 * press, dull(6000, 1))


def jump(n, rng):
    puff = moving_hiss(n, rng, curve(n, (0, 620), (0.10, 1900), (0.15, 1900)), 0.65) * curve(n, (0, 0), (0.02, 1), (0.06, 0.5), (0.15, 0))
    hop = glide(n, curve(n, (0, 300), (0.09, 540), (0.15, 560)), ((1, 1), (2, 0.15))) * curve(n, (0, 0), (0.012, 1), (0.07, 0.6), (0.15, 0))
    return 0.75 * puff + 0.45 * hop


def land(n, rng):
    """A soft thud. The wood in it (F and its second partial) is what a phone can play of it."""
    thud = glide(n, curve(n, (0, 230), (0.05, 135), (0.2, 105)), ((1, 0.8), (2, 0.5), (3, 0.25))) * fall(n, 0.045, 0.003)
    wood = struck(n, hz("F4"), ((1, 0.7, 0.035), (2.4, 0.4, 0.018)), 0.003)
    return padded(thud + wood + 0.40 * hiss(n, rng, 520, 0.7) * fall(n, 0.025, 0.003), 1.5)


def snow_land(n, rng):
    """One low, soft whumpf."""
    body = moving_hiss(n, rng, curve(n, (0, 700), (0.05, 330), (0.18, 220)), 0.5) * fall(n, 0.055, 0.010)
    flour = grains(n, rng, 26, 2000, np.maximum(curve(n, (0, 0.4), (0.03, 1), (0.14, 0)), 0))
    return body + 0.34 * shaped(flour, dull(5000, 1))


def snow_fall(n, rng):
    """A muffled drop into powder, and the powder that comes down after it."""
    body = moving_hiss(n, rng, curve(n, (0, 900), (0.08, 480), (0.4, 260)), 0.55) * curve(n, (0, 0), (0.018, 1), (0.12, 0.45), (0.4, 0))
    drop = glide(n, curve(n, (0, 190), (0.10, 95), (0.4, 80)), ((1, 1), (2, 0.4))) * fall(n, 0.06, 0.008)
    powder = hiss(n, rng, 2600, 0.8) * curve(n, (0, 0), (0.05, 0.10), (0.16, 0.16), (0.4, 0))
    return body + 0.8 * drop + powder


def respawn(n, rng):
    """Feet first into the drift: a soft thud with a wooden toy in it, then a puff."""
    thud = glide(n, curve(n, (0, 200), (0.06, 118), (0.5, 100)), ((1, 1), (2, 0.4))) * fall(n, 0.06, 0.004)
    puff = moving_hiss(n, rng, curve(n, (0, 500), (0.09, 700), (0.2, 1500), (0.5, 900)), 0.5) * curve(n, (0, 0), (0.06, 0.05), (0.13, 0.7), (0.24, 0.3), (0.5, 0))
    toy = np.zeros(n)
    put(toy, 0.004, marimba(hz("F4"), 0.4), 0.45)
    return thud + 0.6 * puff + toy


def knock_out(n, rng):
    """A cushion, then four notes that tumble down and sag a little each."""
    cushion = glide(n, curve(n, (0, 240), (0.07, 105), (0.6, 85)), ((1, 1), (2, 0.4), (3, 0.12))) * fall(n, 0.06, 0.004)
    cushion += 0.55 * moving_hiss(n, rng, curve(n, (0, 900), (0.08, 350), (0.6, 250)), 0.5) * fall(n, 0.045, 0.005)
    out = 1.1 * padded(cushion, 1.8)
    for i, name in enumerate(("F5", "D5", "C5", "A4")):
        m = samples(0.24)
        sag = hz(name) * curve(m, (0, 1.03), (0.05, 1.0), (0.24, 0.94))
        put(out, 0.11 + 0.105 * i, glide(m, sag, ((1, 1), (2, 0.22), (3, 0.10))) * fall(m, 0.065, 0.006), 0.55 - 0.05 * i)
    return out


# ---------------------------------------------------------------- cues: progress

def level(n, rng):
    """Two rising notes, C and F. "Overdrive ready" is the same chime by the design."""
    out = np.zeros(n)
    for at, name, size in ((0, "C6", 0.8), (0.12, "F6", 1.0)):
        put(out, at, celesta(hz(name), 0.6, 0.55), size)
        put(out, at, marimba(hz(name) / 2, 0.6, 0.9), 0.55 * size)
    return out


def bank(n, rng):
    """A ladder of coins and a small chord on top."""
    out = np.zeros(n)
    for i, name in enumerate(("F5", "G5", "A5", "C6", "D6", "F6")):
        put(out, 0.095 * i, coin(hz(name), 0.4), 0.6 + 0.05 * i)
    for i, name in enumerate(("F5", "C6", "F6", "A6")):
        put(out, 0.60 + 0.012 * i, celesta(hz(name), 0.6, 0.75), (0.5, 0.45, 0.6, 0.35)[i])
    return out


def horn(f, seconds, rng):
    """A small toy horn: harmonics that open up and close again."""
    n = samples(seconds)
    t = times(n)
    shape = curve(n, (0, 0), (0.022, 1), (0.09, 0.8), (max(0.1, seconds - 0.12), 0.5), (seconds, 0))
    path = f * (1 + 0.004 * np.sin(TAU * 5.5 * t) * np.clip((t - 0.12) / 0.1, 0, 1))
    out = np.zeros(n)
    for k in range(1, 9):
        if k * f < 7000:
            out += glide(n, k * path) * shape ** (1 + 0.35 * k) / k ** 1.25 / (1 + (k * f / 3600) ** 4)
    return out


def zone_cleared(n, rng):
    """Short fanfare that comes home: F A C, and F with its chord."""
    out = np.zeros(n)
    for at, name, seconds in ((0, "F5", 0.13), (0.10, "A5", 0.13), (0.20, "C6", 0.15)):
        put(out, at, horn(hz(name), seconds, rng), 0.75)
        put(out, at, celesta(hz(name), 0.3, 0.5), 0.35)
    for name, size in (("F5", 0.45), ("A5", 0.45), ("C6", 0.5), ("F6", 0.45)):
        put(out, 0.32, horn(hz(name), 0.48, rng), size)
    put(out, 0.32, celesta(hz("F6"), 0.48, 0.8), 0.5)
    return out


def go(n, rng):
    """The short relative of the fanfare that stays open: C, G and C above a rush of air. The run goes on."""
    out = 0.32 * moving_hiss(n, rng, curve(n, (0, 450), (0.35, 1900), (0.7, 1500)), 0.45) * curve(n, (0, 0), (0.05, 0.2), (0.3, 1), (0.7, 0))
    for at, name, seconds, size in ((0, "C5", 0.12, 0.7), (0.09, "G5", 0.12, 0.7), (0.18, "C6", 0.40, 0.85)):
        put(out, at, horn(hz(name), seconds, rng), size)
    put(out, 0.18, horn(hz("G5"), 0.40, rng), 0.45)
    return out


def equip(n, rng):
    """A buckle of wood, then sparkle."""
    out = np.zeros(n)
    put(out, 0, struck(samples(0.15), 620, ((1, 1, 0.022), (1.62, 0.5, 0.014), (2.9, 0.15, 0.006)), 0.0025), 0.9)
    put(out, 0.055, struck(samples(0.15), 820, ((1, 1, 0.026), (1.62, 0.4, 0.014)), 0.0025), 0.8)
    for i, name in enumerate(("C6", "F6", "G6", "A6", "C7", "F6")):
        put(out, 0.13 + 0.062 * i + rng.uniform(0, 0.008), celesta(hz(name), 0.42, 0.45), 0.42 - 0.03 * i)
    return out


def overdrive(n, rng):
    """The district lights up: the chord grows note by note, stands at 1.6 s with the stamp of the multiplier, and rings out."""
    out = np.zeros(n)
    t = times(n)
    for i, name in enumerate(("F3", "C4", "F4", "A4", "C5", "F5", "A5")):
        at = 0.245 * i
        f, m = hz(name), n - samples(at)
        swell = curve(m, (0, 0), (0.12, 0.5), (1.6 - at, 1), (1.75 - at, 0.8), (3.0 - at, 0))
        tone = sum(glide(m, f * (1 + d) * k) / k ** 1.7 for d in (-0.002, 0.0017) for k in (1, 2, 3, 4) if k * f < 4500)
        put(out, at, tone * swell, 0.20)
        put(out, at, marimba(2 * f if f < 300 else f, 0.7, 1.2), 0.55)
    rush = moving_hiss(n, rng, curve(n, (0, 260), (1.55, 1700), (3, 700)), 0.45) * curve(n, (0, 0), (0.8, 0.12), (1.55, 0.6), (1.75, 0.15), (3, 0))
    stamp = glide(n - samples(1.6), curve(n - samples(1.6), (0, 180), (0.08, 88), (1.4, 80)), ((1, 1), (2, 0.4))) * fall(n - samples(1.6), 0.11, 0.004)
    put(out, 1.6, stamp, 1.1)
    for i, name in enumerate(("F5", "C6", "F6", "A6")):
        put(out, 1.6 + 0.03 * i, celesta(hz(name), 1.35, 1.6), 0.55)
    return out + 0.6 * rush


def ui_click(n, rng):
    """A drop, not a switch: a short round pop that goes up."""
    return glide(n, curve(n, (0, 560), (0.03, 900), (0.08, 930)), ((1, 1), (2, 0.12))) * fall(n, 0.014, 0.003)


# ---------------------------------------------------------------- cues: dangers, ring and crew

def klonk_key(n, rng):
    """Danger 1, first part: the key in Klonk's back winds up. Tin teeth that come quicker and climb, 0.35 s until the ring lies still."""
    out = np.zeros(n)
    at = 0.0
    for i in range(8):
        f = 520 * 2 ** (i / 9)
        tooth = struck(samples(0.09), f, ((1, 1, 0.020), (2.32, 0.45, 0.010), (3.7, 0.12, 0.005)), 0.0018)
        put(out, at, tooth, 0.65 + 0.05 * i)
        at += 0.062 - 0.0035 * i
    spring = glide(n, curve(n, (0, 160), (0.35, 330), (0.42, 330)), ((1, 1), (2, 0.5), (3, 0.3))) * curve(n, (0, 0), (0.05, 0.3), (0.33, 1), (0.42, 0))
    return out + 0.28 * spring


def klonk_lift(n, rng):
    """Danger 1, second part, 0.9 s from the lock to the boot: a hollow knock, then a spring that is stretched quicker and quicker."""
    out = np.zeros(n)
    for f, size in ((hz("C4"), 1.0), (hz("F4"), 0.7)):
        put(out, 0, struck(samples(0.25), f, ((1, 1, 0.055), (2.7, 0.4, 0.022), (4.9, 0.1, 0.01)), 0.002), 0.8 * size)
    path = curve(n, (0, 170), (0.12, 185), (0.86, 560), (0.9, 575))
    beat = curve(n, (0, 5), (0.3, 7), (0.9, 17))
    wobble = np.sin(TAU * np.cumsum(beat) / RATE)
    spring = glide(n, path * (1 + 0.035 * wobble), ((1, 1), (2, 0.55), (3, 0.32), (4, 0.16), (5, 0.07)))
    spring *= (0.62 + 0.38 * wobble) * curve(n, (0, 0), (0.08, 0.25), (0.5, 0.6), (0.84, 1), (0.9, 0))
    air = moving_hiss(n, rng, curve(n, (0, 300), (0.9, 1300)), 0.4) * curve(n, (0, 0), (0.3, 0.1), (0.8, 0.35), (0.9, 0))
    return out + 0.62 * spring + 0.5 * air


def klonk_stomp(n, rng):
    """The boot: a deep, padded blow, the hollow "klonk" that gave the name, and snow that flies up and comes down."""
    deep = glide(n, curve(n, (0, 150), (0.09, 62), (0.7, 48)), ((1, 1), (2, 0.55), (3, 0.22))) * fall(n, 0.13, 0.004)
    hollow = struck(n, hz("F3"), ((1, 0.8, 0.085), (2.18, 1.0, 0.060), (3.4, 0.55, 0.036), (5.3, 0.20, 0.018)), 0.0025)
    burst = moving_hiss(n, rng, curve(n, (0, 1900), (0.10, 900), (0.7, 500)), 0.8) * curve(n, (0, 0), (0.008, 1), (0.09, 0.42), (0.3, 0.12), (0.7, 0))
    flakes = grains(n, rng, 60, 2300, np.maximum(curve(n, (0, 0), (0.12, 0.6), (0.25, 1), (0.62, 0)), 0))
    return padded(deep + 0.95 * hollow + 0.55 * burst, 2.2) + 0.12 * shaped(flakes, dull(5500, 1))


def rolling(n, rng, turn, ring):
    """A big soft tyre: its tread beats on the keys. turn is the number of beats up to each sample."""
    beat = 0.5 + 0.5 * np.cos(TAU * turn)
    knob = beat ** 5
    rubber = sum(size * np.sin(TAU * 26 * k * turn) for k, size in ((1, 0.7), (2, 0.9), (3, 0.6), (4, 0.3)))     # 250 Hz and up: a phone plays it
    rumble = hiss(n, rng, 190, 0.6, ring)
    snow = hiss(n, rng, 1500, 0.8, ring)
    return rubber * (0.12 + 0.88 * knob) + 0.5 * rumble * (0.5 + 0.5 * beat) + 0.22 * snow * (0.25 + 0.75 * beat ** 2)


def tyre_roll(n, rng):
    """Danger 2: a row of tyres comes. It is heard at once, is nearest after 1.2 s, when a running Tavi meets it, and goes by."""
    pace = curve(n, (0, 9.4), (1.05, 9.8), (1.45, 8.2), (2, 7.9))
    near = curve(n, (0, 0), (0.03, 0.42), (0.5, 0.55), (1.2, 1), (1.45, 0.7), (2, 0))
    out = rolling(n, rng, np.cumsum(pace) / RATE, False) * near
    put(out, 0, glide(samples(0.2), curve(samples(0.2), (0, 260), (0.06, 170), (0.2, 160)), ((1, 1), (2, 0.4))) * fall(samples(0.2), 0.05, 0.003), 0.8)
    return out


def tyre_roll_loop(n, rng):
    """The same roll without coming and going, 19 beats on a ring. It starts between two beats, where little happens."""
    return rolling(n, rng, 0.46 + 19 * np.arange(n) / n, True)


def fan_spin(n, rng):
    """Danger 3 warns: a toy motor winds up from a purr to a hum in 0.6 s, and its four petals beat the air faster and faster."""
    whirr = glide(n, curve(n, (0, hz("F3")), (0.45, hz("C5")), (0.6, hz("C5"))), ((1, 1), (2, 0.45), (3, 0.2)))
    petals = 0.5 + 0.5 * np.cos(TAU * np.cumsum(curve(n, (0, 9), (0.6, 27))) / RATE)
    air = moving_hiss(n, rng, curve(n, (0, 350), (0.6, 1300)), 0.5)
    swell = curve(n, (0, 0), (0.04, 0.35), (0.5, 1), (0.57, 0.9), (0.6, 0))
    return (0.8 * whirr * (0.45 + 0.55 * petals) + 0.8 * air * (0.3 + 0.7 * petals ** 2)) * swell


def wind_gust(n, rng):
    """Danger 3 acts: a soft push of air that stands for 1.2 s, with a thin whistle on top. It breaks off as the fans do."""
    push = moving_hiss(n, rng, curve(n, (0, 300), (0.09, 1000), (0.5, 760), (0.95, 900), (1.2, 350)), 0.6)
    low = hiss(n, rng, 260, 0.6) * (0.75 + 0.25 * np.sin(TAU * 7 * times(n)))
    whistle = glide(n, hz("C6") * curve(n, (0, 0.8), (0.12, 1.0), (0.5, 0.94), (0.8, 1.02), (1.2, 0.75)), ((1, 1), (2, 0.15)))
    swell = curve(n, (0, 0), (0.07, 1), (0.3, 0.8), (0.95, 0.85), (1.1, 0.4), (1.2, 0))
    return (push + 0.45 * low + 0.10 * whistle) * swell


def press_shake(n, rng):
    """Danger 5 warns: a big padded head rattles in its gantry for 0.5 s, twelve swings a second, and strains more and more."""
    swing = np.sin(TAU * 12 * times(n))
    knock = np.zeros(n)
    for i in range(12):
        f = hz("D4") if i % 2 == 0 else hz("G3")
        put(knock, i / 24, struck(samples(0.09), f, ((1, 1, 0.030), (2.6, 0.45, 0.014), (5.1, 0.12, 0.007)), 0.0015), 0.45 + 0.05 * i)
    strain = glide(n, curve(n, (0, 210), (0.5, 330)) * (1 + 0.03 * swing), ((1, 1), (2, 0.6), (3, 0.3), (4, 0.12)))
    return 0.9 * knock + 0.3 * strain * (0.6 + 0.4 * swing) * curve(n, (0, 0), (0.05, 0.4), (0.44, 1), (0.5, 0))


def press_land(n, rng):
    """The head lands: a wide, soft blow on many keys at once, the clack of the piston, and snow that is pressed out at its sides."""
    deep = glide(n, curve(n, (0, 170), (0.07, 74), (0.5, 58)), ((1, 1), (2, 0.6), (3, 0.28))) * fall(n, 0.10, 0.003)
    keys = np.zeros(n)
    for i, name in enumerate(("G3", "C4", "D4", "A3")):
        put(keys, 0.004 * i, struck(samples(0.12), hz(name), ((1, 0.8, 0.045), (2.4, 0.5, 0.022), (4.6, 0.15, 0.010)), 0.002), 0.5)
    push = moving_hiss(n, rng, curve(n, (0, 1500), (0.08, 2400), (0.5, 700)), 0.8) * curve(n, (0, 0), (0.012, 1), (0.12, 0.4), (0.34, 0.1), (0.5, 0))
    return padded(deep + 0.7 * keys + 0.5 * push, 2.0)


def press_lift(n, rng):
    """The way opens: a breath of air and two rising notes while the head goes up in 0.45 s."""
    air = moving_hiss(n, rng, curve(n, (0, 500), (0.45, 2600)), 0.6) * curve(n, (0, 0), (0.03, 0.8), (0.3, 0.5), (0.45, 0))
    rise = glide(n, curve(n, (0, 240), (0.36, 520), (0.45, 530)), ((1, 1), (2, 0.4), (3, 0.15))) * curve(n, (0, 0), (0.04, 0.6), (0.34, 0.8), (0.45, 0))
    notes = np.zeros(n)
    put(notes, 0.02, marimba(hz("G4"), 0.30), 0.7)
    put(notes, 0.13, marimba(hz("C5"), 0.32), 0.9)
    return 0.45 * air + 0.35 * rise + notes[:n]


def belt_tick(n, rng):
    """The lamp over the belt that helps next blinks twice in 0.6 s: a small wooden tick each time it lights up, the second one higher."""
    out = np.zeros(n)
    for at, name, level in ((0.0, "G4", 0.8), (0.4, "C5", 1.0)):
        put(out, at, marimba(hz(name), 0.19), level)
        put(out, at, struck(samples(0.05), hz(name) * 2, ((1, 0.5, 0.008), (2.7, 0.25, 0.004)), 0.001), level)
    return out


def belt_roller(n, rng):
    """The roller catches a foot and throws him back: seven slats that come quicker and climb, and a round "boing" of rubber."""
    out = np.zeros(n)
    at = 0.0
    for i in range(7):
        f = hz("G3") * 2 ** (i * 2 / 12)
        put(out, at, struck(samples(0.08), f, ((1, 1, 0.022), (2.7, 0.4, 0.010), (5.0, 0.12, 0.005)), 0.0015), 0.5 + 0.06 * i)
        at += 0.038 * 0.88 ** i
    m = samples(0.30)
    throw = glide(m, curve(m, (0, 190), (0.09, 430), (0.30, 330)) * (1 + 0.05 * np.sin(TAU * 17 * times(m))), ((1, 1), (2, 0.4), (3, 0.15)))
    put(out, 0.16, throw * fall(m, 0.10, 0.008), 0.9)
    return out + 0.35 * moving_hiss(n, rng, curve(n, (0, 700), (0.16, 1600), (0.5, 500)), 0.7) * curve(n, (0, 0), (0.02, 0.6), (0.18, 1), (0.42, 0), (0.5, 0))


def fade_crackle(n, rng):
    """Danger 7: four rows of keys give way one after the other, eight in a second. Each one snaps out, and its note slides down as it falls."""
    out = np.zeros(n)
    for i, name in enumerate(("A5", "F5", "G5", "D5")):
        at = 0.125 * i
        put(out, at, struck(samples(0.07), hz(name) / 2, ((1, 0.8, 0.014), (2.6, 0.5, 0.007), (5.2, 0.15, 0.004)), 0.001), 0.8)
        k = samples(0.32)
        chime = glide(k, hz(name) * curve(k, (0, 1.0), (0.05, 0.99), (0.32, 0.62)), ((1, 1), (2, 0.18), (2.76, 0.10))) * fall(k, 0.10, 0.004)
        put(out, at + 0.01, chime, 0.5 - 0.06 * i)
    crunch = grains(n, rng, 60, 2600, np.maximum(curve(n, (0, 1), (0.45, 0.8), (0.6, 0.1), (0.7, 0)), 0))
    return out + 0.35 * crunch


def fade_tick(n, rng):
    """The fall has come 5 m nearer: two soft low knocks, like a heart."""
    out = np.zeros(n)
    for at, level in ((0.0, 1.0), (0.11, 0.7)):
        put(out, at, glide(samples(0.10), curve(samples(0.10), (0, 210), (0.04, 140), (0.10, 120)), ((1, 1), (2, 0.5), (3, 0.25))) * fall(samples(0.10), 0.028, 0.003), level)
    return padded(out, 1.4)


def belt_hum_loop(n, rng):
    """The belts of a block run: a round drone, the rubber on its table, and the rollers, four soft turns a second."""
    t = np.arange(n) / n
    whole = lambda f: round(f * n / RATE)
    turn = 0.5 + 0.5 * np.cos(TAU * 8 * t)
    drone = sum(size * np.sin(TAU * whole(f) * t + i) for i, (f, size) in enumerate(
        ((hz("F2"), 0.9), (hz("F2") + 1.0, 0.5), (hz("C3"), 0.45), (hz("F3"), 0.30), (hz("C4"), 0.14))))
    out = drone * (0.80 + 0.20 * turn) + 0.30 * hiss(n, rng, 520, 0.7, True) * (0.55 + 0.45 * turn)
    for i in range(8):
        put(out, 0.02 + i / 8 * n / RATE, struck(samples(0.10), hz("C3") if i % 2 else hz("F3"), ((1, 1, 0.028), (2.7, 0.3, 0.012)), 0.004), 0.5)
    return out


def swing_pass(n, rng):
    """Danger 8: a row of big soft pads swings across the road in 0.6 s. A low round whoosh, fullest as they hang lowest, with the hum of the ropes."""
    middle = curve(n, (0, 180), (0.30, 520), (0.7, 170))
    air = moving_hiss(n, rng, middle, 0.6)
    low = hiss(n, rng, 150, 0.6)
    ropes = glide(n, curve(n, (0, 98), (0.30, 131), (0.7, 92)), ((1, 1), (2, 0.35), (3, 0.12)))
    swell = curve(n, (0, 0), (0.12, 0.25), (0.28, 1), (0.36, 0.9), (0.55, 0.22), (0.7, 0))
    return (air + 0.55 * low + 0.35 * ropes) * swell


def beacon(n, rng):
    """A beacon lights up: air is drawn in, the big lamp catches with a warm chord, and two bells answer. The game may raise it a little from beacon to beacon."""
    draw = moving_hiss(n, rng, curve(n, (0, 380), (0.20, 1500), (0.34, 700), (1.2, 420)), 0.5) * curve(n, (0, 0), (0.17, 0.8), (0.24, 0.5), (0.5, 0.08), (1.2, 0))
    out = 0.45 * draw
    m = n - samples(0.18)
    for i, name in enumerate(("F3", "C4", "F4", "A4", "C5")):
        f = hz(name)
        glow = sum(glide(m, f * (1 + d) * k) / k ** 1.8 for d in (-0.002, 0.0017) for k in (1, 2, 3) if k * f < 4500)
        put(out, 0.18, glow * curve(m, (0, 0), (0.03, 1), (0.25, 0.7), (1.02, 0)), 0.17)
        put(out, 0.18 + 0.008 * i, marimba(2 * f if f < 300 else f, 0.7, 1.2), 0.35)
    put(out, 0.30, celesta(hz("C6"), 0.9, 1.0), 0.42)
    put(out, 0.42, celesta(hz("F6"), 0.78, 1.1), 0.50)
    return out


def bar_lost(n, rng):
    """A bar of the battery goes out: a short fizz, and a tone that sinks from D to A and dies like a toy that runs down."""
    path = hz("D5") * curve(n, (0, 1), (0.10, 1), (0.34, 0.749), (0.7, 0.70))
    flutter = 1 - curve(n, (0, 0), (0.12, 0.1), (0.55, 0.6), (0.7, 0.6)) * (0.5 + 0.5 * np.sin(TAU * np.cumsum(curve(n, (0, 26), (0.7, 11))) / RATE))
    tone = glide(n, path, ((1, 1), (2, 0.35), (3, 0.16))) * flutter * curve(n, (0, 0), (0.012, 1), (0.3, 0.7), (0.7, 0))
    fizz = hiss(n, rng, 3000, 0.5) * fall(n, 0.045, 0.002)
    out = 0.8 * tone + 0.30 * fizz
    put(out, 0, marimba(hz("D4"), 0.4), 0.55)
    return out


def snowball_throw(n, rng):
    """A ball of 2.6 m leaves the mitt: the arm swings, then a round, heavy rush that comes nearer and sinks. The burst follows by itself."""
    swing = moving_hiss(n, rng, curve(n, (0, 260), (0.10, 1100), (0.22, 500), (0.6, 400)), 0.5) * curve(n, (0, 0), (0.09, 1), (0.2, 0.2), (0.6, 0))
    rush = moving_hiss(n, rng, curve(n, (0, 420), (0.25, 760), (0.6, 300)), 0.5) * curve(n, (0, 0), (0.12, 0.15), (0.45, 1), (0.6, 0))
    low = glide(n, curve(n, (0, 210), (0.2, 260), (0.6, 120)), ((1, 1), (2, 0.4), (3, 0.15))) * curve(n, (0, 0), (0.1, 0.3), (0.45, 0.8), (0.6, 0))
    return 0.7 * swing + rush + 0.45 * low


def snowball_burst(n, rng):
    """It breaks into powder: a soft, wide thump, a puff that opens, and flakes that rain on the keys."""
    deep = glide(n, curve(n, (0, 175), (0.08, 80), (0.8, 62)), ((1, 1), (2, 0.6), (3, 0.25))) * fall(n, 0.085, 0.003)
    puff = moving_hiss(n, rng, curve(n, (0, 700), (0.06, 1700), (0.3, 1000), (0.8, 600)), 0.8) * curve(n, (0, 0), (0.012, 1), (0.10, 0.6), (0.35, 0.18), (0.8, 0))
    lumps = grains(n, rng, 30, 900, np.maximum(curve(n, (0, 0.2), (0.05, 1), (0.25, 0.4), (0.5, 0)), 0), 0.009)
    flakes = grains(n, rng, 90, 2600, np.maximum(curve(n, (0, 0), (0.08, 0.5), (0.25, 1), (0.75, 0)), 0))
    return padded(deep + 0.8 * puff, 1.8) + 0.30 * lumps + 0.16 * shaped(flakes, dull(5500, 1))


def klonk_run(n, rng):
    """One stride of Klonk on the run, eight frames of his clip: the padded boot, a short hollow klonk, and the tin of his key."""
    deep = glide(n, curve(n, (0, 160), (0.05, 76), (0.26, 60)), ((1, 1), (2, 0.6), (3, 0.3))) * fall(n, 0.055, 0.003)
    hollow = struck(n, hz("F3"), ((1, 0.7, 0.045), (2.18, 0.9, 0.034), (3.4, 0.4, 0.020)), 0.0025)
    snow = moving_hiss(n, rng, curve(n, (0, 1500), (0.06, 800), (0.26, 500)), 0.7) * fall(n, 0.030, 0.004)
    out = padded(deep + 0.8 * hollow + 0.35 * snow, 1.8)
    put(out, 0.075, struck(samples(0.12), 1180, ((1, 1, 0.018), (2.32, 0.4, 0.009)), 0.002), 0.10)
    return out


def finish(n, rng):
    """The Crown is reached. The fanfare of the cleared zone grows up: F A C twice, a step over it, and the whole chord with drum and bells."""
    out = np.zeros(n)
    for at, name, seconds in ((0, "F4", 0.15), (0.14, "A4", 0.15), (0.28, "C5", 0.15), (0.42, "F5", 0.30), (0.74, "D5", 0.15), (0.88, "F5", 0.15), (1.02, "G5", 0.32)):
        put(out, at, horn(hz(name), seconds, rng), 0.75)
        put(out, at, horn(hz(name) / 2, seconds, rng), 0.35)
        put(out, at, celesta(2 * hz(name), 0.4, 0.5), 0.25)
    for name, size in (("F3", 0.35), ("C4", 0.35), ("F4", 0.45), ("A4", 0.45), ("C5", 0.50), ("F5", 0.45), ("A5", 0.50)):
        put(out, 1.40, horn(hz(name), 1.5, rng), size)
    for at, size in ((0, 0.8), (0.42, 0.8), (1.02, 0.6), (1.21, 0.7), (1.40, 1.5)):                          # a big soft drum
        m = samples(0.6)
        put(out, at, glide(m, curve(m, (0, 170), (0.08, 88), (0.6, 78)), ((1, 1), (2, 0.5), (3, 0.2))) * fall(m, 0.12, 0.004), size)
    for i, name in enumerate(("F5", "A5", "C6", "F6", "A6", "C7", "A6", "C7", "F6", "A6", "C7")):
        put(out, 1.42 + 0.085 * i, celesta(hz(name), 1.2, 1.1), 0.34 - 0.012 * i)
    glitter = hiss(n, rng, 5200, 0.4) * curve(n, (0, 0), (1.38, 0), (1.45, 0.14), (2.2, 0.05), (3.4, 0))
    return out + glitter


def humming(n):
    """The Spin Ring turns: F, C and F, low and round, with a slow beat. Every wave closes after n samples."""
    t = np.arange(n) / n
    whole = lambda f: round(f * n / RATE)
    out = sum(size * np.sin(TAU * whole(f) * t + i) for i, (f, size) in enumerate(
        ((hz("F3"), 0.8), (hz("F3") + 1.0, 0.5), (hz("C4"), 0.45), (hz("F4"), 0.40), (hz("F4") - 1.0, 0.25), (hz("C5"), 0.28), (hz("F5"), 0.18))))
    return out * (0.80 + 0.20 * np.sin(TAU * 12 * t))


def ring_loop(n, rng):
    return humming(n) + 0.10 * hiss(n, rng, 900, 0.5, True) * (0.6 + 0.4 * np.sin(TAU * 12 * np.arange(n) / n))


def spin_ring(n, rng):
    """Zip: the hoop unfolds in 0.5 s. It ends in the first breath of the hum that sfx-spin-ring-loop carries on."""
    zip_path = curve(n, (0, 260), (0.24, 1050), (0.34, 1050), (0.5, 698), (0.7, 698))
    zip_tone = glide(n, zip_path, ((1, 1), (2, 0.3), (3, 0.12))) * curve(n, (0, 0), (0.02, 0.5), (0.22, 1), (0.36, 0.25), (0.5, 0), (0.7, 0))
    swish = moving_hiss(n, rng, curve(n, (0, 500), (0.26, 2100), (0.5, 1200), (0.7, 900)), 0.4) * curve(n, (0, 0), (0.05, 0.4), (0.25, 1), (0.5, 0), (0.7, 0))
    return zip_tone + 0.7 * swish + 0.20 * humming(n) * curve(n, (0, 0), (0.25, 0), (0.45, 0.8), (0.7, 0))


def voice(seconds, rng, pitch, mouth, size):
    """A toy voice: harmonics of a gliding pitch under three moving resonances. No consonants, so no words.

    pitch: (second, Hz) points; mouth: (second, first, second resonance) points; size: 1 is a grown-up, more is a smaller head.
    """
    n = samples(seconds)
    t = times(n)
    f0 = curve(n, *pitch) * (1 + 0.012 * np.sin(TAU * 7 * t + 1))
    first = size * curve(n, *((s, a) for s, a, _ in mouth))
    second = size * curve(n, *((s, b) for s, _, b in mouth))
    phase = TAU * np.cumsum(f0) / RATE
    out = np.zeros(n)
    for k in range(1, 15):
        f = k * f0
        resonance = 1.0 / (1 + ((f - first) / 130) ** 2) + 0.55 / (1 + ((f - second) / 190) ** 2) + 0.12 / (1 + ((f - 2900 * size) / 260) ** 2)
        out += (resonance + 0.03) / k ** 0.6 * np.sin(k * phase) / (1 + (f / 4600) ** 6)
    breath = 0.05 * hiss(n, rng, 1900, 0.5)
    return (out + breath) * curve(n, (0, 0), (0.035, 0.8), (0.45 * seconds, 1), (0.7 * seconds, 0.7), (seconds, 0))


def crew_cheer(n, rng):
    """Two co-players: "oo-ay" from a small one, "oh-ay" from a bigger one a moment later. They end on C and F."""
    out = np.zeros(n)
    small = voice(0.34, rng, ((0, 400), (0.10, 560), (0.20, 535), (0.34, 500)), ((0, 320, 800), (0.12, 480, 1700), (0.34, 520, 1900)), 1.22)
    big = voice(0.36, rng, ((0, 265), (0.12, 372), (0.22, 356), (0.36, 330)), ((0, 420, 800), (0.14, 600, 1400), (0.36, 480, 1750)), 1.05)
    put(out, 0, small / np.abs(small).max(), 0.8)
    put(out, 0.13, big / np.abs(big).max(), 1.0)
    return out


# ---------------------------------------------------------------- music

BEAT = 14700                        # samples of one beat of the run music: 180 a minute, one step of the foot
BARS = 16                           # of eight such beats; the hall counts four slow beats in the same time
MUSIC = BARS * 8 * BEAT             # 1 881 600 samples, 42.667 s

# Bass note and chord of every bar. The last one leads back to the first.
CHORDS = [("F2", "A3 C4 F4"), ("D2", "A3 D4 F4"), ("Bb1", "Bb3 D4 F4"), ("C2", "G3 C4 E4"),
          ("F2", "A3 C4 F4"), ("A1", "A3 C4 E4"), ("Bb1", "Bb3 D4 F4"), ("C2", "G3 C4 E4"),
          ("Bb1", "Bb3 D4 F4"), ("A1", "A3 C4 F4"), ("G1", "Bb3 D4 G4"), ("C2", "G3 C4 E4"),
          ("D2", "A3 D4 F4"), ("Bb1", "Bb3 D4 F4"), ("G1", "Bb3 D4 F4"), ("C2", "Bb3 C4 E4")]

# Melodies, written for this game: a note and its length in beats, "-" is a rest. A bar of the hall has 4 beats, one of the run 8.
HALL_TUNE = ["A5 .75 C6 .75 G5 .5 F5 2", "F5 .75 G5 .75 A5 .5 D5 2", "D5 .75 F5 .75 G5 .5 Bb5 1 A5 1", "G5 3 - 1",
             "A5 .75 C6 .75 D6 .5 C6 2", "A5 .75 G5 .75 E5 .5 C5 2", "D5 1 F5 1 A5 1 G5 1", "E5 1.5 G5 1.5 - 1",
             "D6 1.5 C6 .5 Bb5 2", "C6 1.5 A5 .5 F5 2", "Bb5 1.5 A5 .5 G5 1 D5 1", "E5 1 G5 1 C5 2",
             "A5 .75 F5 .75 D5 .5 F5 2", "F5 .75 G5 .75 A5 .5 Bb5 1 F5 1", "G5 1.5 F5 .5 D5 1 Bb4 1", "C5 1 E5 1 G5 1 - 1"]
RUN_TUNE = ["A5 1.5 C6 1.5 G5 1 F5 .5 G5 .5 A5 1 F5 1 C5 1", "D5 1.5 F5 1.5 A5 1 G5 .5 F5 .5 D5 1 - 2",
            "D5 1 F5 1 Bb5 1 A5 .5 G5 .5 F5 1 D5 1 F5 2", "G5 1.5 E5 1.5 C5 1 E5 1 G5 1 - 2",
            "A5 1.5 C6 1.5 G5 1 F5 .5 G5 .5 A5 1 F5 1 C5 1", "E5 1.5 G5 1.5 A5 1 C6 1 A5 1 E5 2",
            "D6 1 C6 1 Bb5 1 A5 1 G5 .5 A5 .5 Bb5 1 F5 2", "G5 1 - .5 G5 .5 A5 1 G5 1 E5 1 C5 1 - 2",
            "D6 3 C6 1 Bb5 2 F5 2", "C6 3 A5 1 F5 2 A5 2", "Bb5 3 A5 1 G5 2 D5 2", "E5 1 G5 1 C6 1 E6 1 D6 1 C6 1 - 2",
            "A5 1.5 D6 1.5 C6 1 A5 .5 G5 .5 F5 1 D5 2", "F5 1 G5 .5 A5 .5 Bb5 1.5 D6 1.5 Bb5 1 F5 2",
            "G5 1.5 Bb5 1.5 A5 1 G5 1 F5 1 D5 2", "E5 1 G5 1 Bb5 1 G5 1 E5 1 C5 1 - 2"]


def tune(bars, beats):
    """(bar, beat within the bar, note, beats) of a melody; a bar of a wrong length ends the script."""
    for b, text in enumerate(bars):
        words, at = text.split(), 0.0
        for name, length in zip(words[::2], words[1::2]):
            if name != "-":
                yield b, at, name, float(length)
            at += float(length)
        if at != beats:
            sys.exit(f"bar {b + 1} of a melody has {at} beats instead of {beats}")


class Band:
    """Two channels on a ring, a part that goes into the room as well, and every played note only once in memory."""

    def __init__(self, name):
        self.dry, self.room = np.zeros((2, MUSIC)), np.zeros((2, MUSIC))
        self.rng = dice(name)
        self.known = {}

    def play(self, instrument, at, level, pan=0.0, room=0.3, *args):
        """at in samples; pan -1 to 1. Notes are a hair late or soft, as by hand."""
        key = (instrument, args)
        if key not in self.known:
            self.known[key] = instrument(*args)
        x = self.known[key]
        at = int(at + abs(self.rng.normal(0, 60)))
        level *= 1 + self.rng.uniform(-0.09, 0.09)
        place = np.arange(at, at + len(x)) % MUSIC
        for side, gain in enumerate((np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4))):
            self.dry[side][place] += level * gain * x
            self.room[side][place] += room * level * gain * x

    def mix(self, seconds, above):
        """Adds a small wooden room: noise that dies away, different on both sides, dull at the top and thin at the bottom."""
        n = samples(3 * seconds)
        for side in (0, 1):
            tail = np.zeros(MUSIC)
            tail[:n] = self.rng.standard_normal(n) * np.exp(-times(n) / (seconds / 2.3)) * np.clip(times(n) / 0.012, 0, 1)
            tail /= np.sqrt(np.sum(tail ** 2))
            tail = shaped(tail, lambda f: dull(above, 1)(f) * (1 - dull(220, 1)(f)), True)
            wet = np.fft.irfft(np.fft.rfft(self.room[side]) * np.fft.rfft(tail), MUSIC)
            self.dry[side] = shaped(self.dry[side] + wet, lambda f: dull(10000)(f) * (1 - dull(35)(f)), True)
        return self.dry


def box_note(name, ring):
    return celesta(hz(name), 1.8, ring)


def wood_note(name, ring):
    return marimba(hz(name), 0.7, ring)


def string_note(name, seconds, tau):
    """A plucked gut string."""
    f, n = hz(name), samples(seconds)
    out = np.zeros(n)
    for k in range(1, 11):
        if k * f < 5000:
            out += np.sin(np.pi * k * 0.22) / k ** 1.25 * np.sin(TAU * k * f * times(n)) * fall(n, tau / k ** 0.7, 0.003)
    return out * curve(n, (0, 1), (seconds - 0.05, 1), (seconds, 0))


def bass_note(name, seconds):
    """Round, with enough second and third harmonic to be heard from a phone."""
    f, n = hz(name), samples(seconds)
    out = sum(size * np.sin(TAU * k * f * times(n)) * fall(n, 0.42 / k ** 0.6, 0.006) for k, size in ((1, 0.8), (2, 0.65), (3, 0.38), (4, 0.18), (5, 0.08)))
    return out * curve(n, (0, 1), (seconds - 0.06, 1), (seconds, 0))


def pad_note(name, seconds, side):
    """Soft strings: three players that are not quite together. side gives another set of players."""
    f, n = hz(name), samples(seconds)
    rng = dice("pad" + name + str(side))
    out = np.zeros(n)
    for cents in (-6, 1, 7):
        start = rng.uniform(0, TAU, 7)
        for k in range(1, 8):
            out += np.sin(TAU * k * f * 2 ** ((cents + rng.uniform(-1, 1)) / 1200) * times(n) + start[k - 1]) / k ** 1.9
    return out * curve(n, (0, 0), (0.5, 0.8), (seconds - 0.9, 1), (seconds, 0))


def whistle_note(name, seconds):
    """Somebody whistles: nearly a sine, a slow shake on long notes, a little air."""
    f, n = hz(name), samples(seconds)
    t = times(n)
    path = f * (1 - 0.03 * np.exp(-t / 0.02)) * (1 + 0.006 * np.sin(TAU * 5.6 * t) * np.clip((t - 0.2) / 0.2, 0, 1))
    air = hiss(n, dice("air" + name), f, 0.12)
    return (glide(n, path, ((1, 1), (2, 0.07), (3, 0.03))) + 0.05 * air) * curve(n, (0, 0), (0.045, 1), (seconds - 0.07, 0.85), (seconds, 0))


def drum(kind, variant):
    rng = dice(kind + str(variant))
    if kind == "kick":
        n = samples(0.28)
        return glide(n, curve(n, (0, 150), (0.05, 72), (0.28, 58)), ((1, 1), (2, 0.35), (3, 0.1))) * fall(n, 0.07, 0.004)
    if kind == "brush":
        n = samples(0.16)
        return hiss(n, rng, 2400, 0.9) * fall(n, 0.035, 0.005) + 0.5 * glide(n, 230) * fall(n, 0.03, 0.003)
    if kind == "snow":                                          # a shaker filled with snow
        n = samples(0.08)
        return hiss(n, rng, 4200, 0.6) * curve(n, (0, 0), (0.018, 1), (0.08, 0))
    n = samples(0.32)                                           # sleigh bells
    out = np.zeros(n)
    for at, size in ((0, 1.0), (0.028, 0.55)):
        put(out, at, sum(rng.uniform(0.4, 1) * np.sin(TAU * f * times(n) + rng.uniform(0, TAU)) for f in rng.uniform(3000, 7000, 11)) * fall(n, 0.055, 0.003), size)
    return out / 3


def hall_music():
    """Calm, for the hall and the menus: strings, a music box with the tune, a plucked figure, bells far away."""
    band = Band("mus-hall")
    slow = 2 * BEAT
    for b, (bass, chord) in enumerate(CHORDS):
        start = 4 * b * slow
        notes = chord.split()
        for i, name in enumerate(notes):
            for side in (-1, 1):
                band.play(pad_note, start, 0.050, 0.75 * side, 0.5, name, 4 * slow / RATE + 0.7, side)
        band.play(bass_note, start, 0.30, 0, 0.1, bass, 1.6)
        band.play(bass_note, start + 2.5 * slow, 0.20, 0, 0.1, bass, 1.0)
        up = notes + [notes[1][:-1] + str(int(notes[1][-1]) + 1)]
        for i, k in enumerate((0, 1, 2, 3, 2, 1, 2, 1)):        # the figure, a little softer off the beat
            band.play(string_note, start + 0.5 * i * slow, 0.15 if i % 2 == 0 else 0.10, -0.45, 0.4, up[k], 0.9, 0.30)
        for i in (1, 3):
            band.play(drum, start + i * slow, 0.05, 0.5, 0.5, "bells", b % 3)
        for i in range(8):
            band.play(drum, start + 0.5 * i * slow, 0.022 if i % 2 else 0.012, 0.35, 0.2, "snow", i % 4)
    for b, at, name, beats in tune(HALL_TUNE, 4):
        where = (4 * b + at) * slow
        band.play(box_note, where, 0.24, 0.15, 0.55, name, 1.2)
        if 8 <= b < 12:                                         # the middle part: the whistle joins an octave below
            band.play(whistle_note, where, 0.10, -0.2, 0.6, name[:-1] + str(int(name[-1]) - 1), beats * slow / RATE)
    return band.mix(1.5, 3200)


def run_music():
    """For the zones: a winter band on the run. Bass and strings take turns, wood and whistle carry the tune, brushes and bells drive."""
    band = Band("mus-run")
    for b, (bass, chord) in enumerate(CHORDS):
        start = 8 * b * BEAT
        middle = 8 <= b < 12                                    # lighter in the middle, so that the last part comes back fresh
        notes = chord.split()
        fifth = {"F2": "C2", "D2": "A1", "Bb1": "F2", "C2": "G1", "A1": "E2", "G1": "D2"}[bass]
        for i, name in enumerate((bass, fifth, bass, fifth)):
            band.play(bass_note, start + 2 * i * BEAT, 0.28, 0, 0.08, name, 0.55)
        for i in (1, 3, 5, 7):
            for k, name in enumerate(notes):
                band.play(string_note, start + i * BEAT + 260 * k, 0.17, -0.4 + 0.15 * k, 0.3, name, 0.30, 0.10)
        for i in range(8):
            if i % 2 == 0 and not (middle and i % 4):
                band.play(drum, start + i * BEAT, 0.27, 0, 0.05, "kick", 0)
            if i % 2 == 1:
                band.play(drum, start + i * BEAT, 0.045 if middle else 0.085, 0.12, 0.3, "brush", i % 4)
                band.play(drum, start + i * BEAT, 0.055, 0.45, 0.3, "bells", i % 3)
        for i in range(16):
            band.play(drum, start + 0.5 * i * BEAT, 0.034 if i % 2 else 0.020, -0.5, 0.15, "snow", i % 4)
        if b % 4 == 3:                                          # a small roll leads into the next part
            for i in range(4):
                band.play(drum, start + (6 + 0.5 * i) * BEAT, 0.05 + 0.015 * i, 0.12, 0.3, "brush", i)
        if middle:                                              # wood runs around the long notes of the whistle
            up = notes + [notes[1][:-1] + str(int(notes[1][-1]) + 1)]
            for i, k in enumerate((0, 2, 1, 3, 2, 1, 3, 2, 0, 2, 1, 3, 2, 3, 2, 1)):
                band.play(wood_note, start + 0.5 * i * BEAT, 0.12 if i % 2 == 0 else 0.085, 0.35, 0.3, up[k][:-1] + str(int(up[k][-1]) + 1), 0.7)
        elif b >= 4:
            for name in notes:
                for side in (-1, 1):
                    band.play(pad_note, start, 0.022, 0.8 * side, 0.4, name, 8 * BEAT / RATE + 0.5, side)
    for b, at, name, beats in tune(RUN_TUNE, 8):
        where = (8 * b + at) * BEAT
        if not 8 <= b < 12:
            band.play(wood_note, where, 0.34, 0.12, 0.3, name, 1.0)
            band.play(box_note, where, 0.075, 0.2, 0.4, name, 0.6)
        if b >= 4:
            band.play(whistle_note, where, 0.15 if b < 12 else 0.11, -0.15, 0.45, name, max(0.16, beats * BEAT / RATE - 0.02))
    return band.mix(0.9, 3600)


def chase_music():
    """The last chase, played on top of mus-run from the same sample on: twice as many strokes to the same chords. Strings run in quarter beats, the drum is on every
    beat, bells on the half ones, and short low horns push into every second bar. No tune: the one of mus-run stays in front."""
    band = Band("mus-chase")
    for b, (bass, chord) in enumerate(CHORDS):
        start = 8 * b * BEAT
        notes = chord.split()
        up = notes + [notes[1][:-1] + str(int(notes[1][-1]) + 1)]
        for i in range(32):
            k = (0, 2, 1, 2, 3, 2, 1, 2)[i % 8]
            band.play(string_note, start + 0.25 * i * BEAT, (0.20, 0.09, 0.13, 0.09)[i % 4], 0.45 if i % 8 < 4 else -0.45, 0.2, up[k], 0.22, 0.07)
        for i in range(8):
            band.play(drum, start + i * BEAT, 0.24 if i % 2 else 0.14, 0, 0.05, "kick", 1)
            band.play(drum, start + (i + 0.5) * BEAT, 0.075, -0.4, 0.3, "bells", i % 3)
            band.play(bass_note, start + (i + 0.5) * BEAT, 0.17, 0, 0.08, bass, 0.22)
        if b % 2:                                               # the way into the next bar
            for i in range(4):
                band.play(drum, start + (7 + 0.25 * i) * BEAT, 0.06 + 0.02 * i, 0.15, 0.3, "brush", i)
        for at in (0, 3) if b % 2 == 0 else (0, 3, 6, 7):
            for name in (notes[0], notes[2]):
                band.play(horn_note, start + at * BEAT, 0.075, -0.25, 0.4, name[:-1] + str(int(name[-1]) - 1), 0.24)
    return band.mix(0.8, 3600)


def horn_note(name, seconds):
    return horn(hz(name), seconds, dice("horn" + name))


# ---------------------------------------------------------------- loudness and files

def k_weight(f):
    """Gain of the K filter of ITU-R BS.1770 at 44.1 kHz: what an ear makes of the energy of a sound."""
    z = np.exp(-1j * TAU * f / RATE)
    k, q, high = np.tan(np.pi * 1681.974450955533 / RATE), 0.7071752369554196, 10 ** (3.999843853973347 / 20)
    mid = high ** 0.4996667741545416
    shelf = ((high + mid * k / q + k * k) + 2 * (k * k - high) * z + (high - mid * k / q + k * k) * z * z) / ((1 + k / q + k * k) + 2 * (k * k - 1) * z + (1 - k / q + k * k) * z * z)
    k, q = np.tan(np.pi * 38.13547087602444 / RATE), 0.5003270373238773
    cut = (1 - 2 * z + z * z) / ((1 + k / q + k * k) + 2 * (k * k - 1) * z + (1 - k / q + k * k) * z * z)
    return np.abs(shelf * cut)


def loudness(x, whole):
    """LUFS of a whole loop, or of the loudest 0.4 s of a cue. x has the shape (channels, samples)."""
    window = samples(0.4)
    if not whole:
        x = np.pad(x, ((0, 0), (window, window)))
    n = x.shape[1]
    power = sum(np.fft.irfft(np.fft.rfft(row) * k_weight(np.fft.rfftfreq(n, 1 / RATE)), n) ** 2 for row in x)
    if whole:
        return -0.691 + 10 * np.log10(power.mean())
    total = np.cumsum(power)
    return -0.691 + 10 * np.log10((total[window:] - total[:-window]).max() / window)


def finished(x, lufs, loop):
    """Takes out the direct current, closes both ends of a cue, and sets the level without passing the peak."""
    x = np.atleast_2d(x).astype(float)
    if loop:
        x = x - x.mean(axis=1, keepdims=True)
    else:
        n = x.shape[1]
        x = np.stack([shaped(row, lambda f: 1 - dull(28, 1)(f)) for row in x])
        ends = np.ones(n)
        first, last = samples(0.0008), samples(min(0.03, 0.2 * n / RATE))
        ends[:first] = np.linspace(0, 1, first)
        ends[-last:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, last))
        x = (x - (x * ends).sum() / ends.sum()) * ends
    x *= 10 ** ((lufs - loudness(x, loop)) / 20)
    over = np.abs(x).max() / 10 ** (PEAK_DBFS / 20)
    return x / max(1.0, over), 20 * np.log10(max(1.0, over))


def write(path, x):
    data = np.round(x.T * 32767).astype("<i2").tobytes()
    with wave.open(str(path), "wb") as file:
        file.setnchannels(x.shape[0])
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(data)
    return hashlib.sha256(path.read_bytes()).hexdigest()


RING = 88192                        # samples of a machine loop, 2.0 s: whole blocks of 64 for ADPCM
VARIANTS = ("", "-2", "-3", "-4")   # of the two sounds of a step

# id: (maker, seconds or samples, loudness in LUFS at volume 1, loop). The game plays both step cues at 0.35, so they are 9.1 dB
# quieter there than here; the snow lies 9 dB under the tick (SURFACE_AND_CREW.md 4.8).
CUES = {
    **{"sfx-spark-step" + end: (spark_step, 0.120, -26.0, False) for end in VARIANTS},
    **{"sfx-snow-step" + end: (snow_step, 0.090, -35.0, False) for end in VARIANTS},
    "sfx-jump": (jump, 0.150, -26.0, False),
    "sfx-land": (land, 0.200, -25.0, False),
    "sfx-snow-land": (snow_land, 0.180, -28.0, False),
    "sfx-snow-fall": (snow_fall, 0.400, -24.0, False),
    "sfx-respawn": (respawn, 0.500, -23.0, False),
    "sfx-knockout": (knock_out, 0.600, -20.0, False),
    "sfx-level": (level, 0.600, -22.0, False),
    "sfx-bank": (bank, 1.200, -21.0, False),
    "sfx-zone-cleared": (zone_cleared, 0.800, -20.0, False),
    "sfx-go": (go, 0.700, -22.0, False),
    "sfx-equip": (equip, 0.800, -23.0, False),
    "sfx-overdrive": (overdrive, 3.000, -19.5, False),
    "sfx-ui-click": (ui_click, 0.080, -28.0, False),
    "sfx-klonk-key": (klonk_key, 0.420, -21.0, False),
    "sfx-klonk-lift": (klonk_lift, 0.900, -21.0, False),
    "sfx-klonk-stomp": (klonk_stomp, 0.700, -18.0, False),
    "sfx-machines": (tyre_roll, 2.000, -21.0, False),
    "sfx-tyre-roll-loop": (tyre_roll_loop, RING, -23.0, True),
    "sfx-fan-spin": (fan_spin, 0.600, -24.0, False),
    "sfx-wind-gust": (wind_gust, 1.200, -21.0, False),
    "sfx-press-shake": (press_shake, 0.500, -23.0, False),
    "sfx-press-land": (press_land, 0.500, -20.0, False),
    "sfx-press-lift": (press_lift, 0.450, -24.0, False),
    "sfx-belt-tick": (belt_tick, 0.600, -24.0, False),
    "sfx-belt-roller": (belt_roller, 0.500, -22.0, False),
    "sfx-belt-hum-loop": (belt_hum_loop, RING, -25.0, True),
    "sfx-fade-crackle": (fade_crackle, 0.700, -21.0, False),
    "sfx-fade-tick": (fade_tick, 0.240, -24.0, False),
    "sfx-swing-pass": (swing_pass, 0.700, -23.0, False),
    "sfx-beacon": (beacon, 1.200, -20.5, False),
    "sfx-bar-lost": (bar_lost, 0.700, -21.0, False),
    "sfx-snowball-throw": (snowball_throw, 0.600, -23.0, False),
    "sfx-snowball-burst": (snowball_burst, 0.800, -19.5, False),
    "sfx-klonk-run": (klonk_run, 0.260, -23.0, False),
    "sfx-finish": (finish, 3.400, -18.5, False),
    "sfx-spin-ring": (spin_ring, 0.700, -25.0, False),
    "sfx-spin-ring-loop": (ring_loop, RING, -28.0, True),
    "sfx-crew-cheer": (crew_cheer, 0.500, -24.0, False),
}
LOOPS = {"mus-hall": (hall_music, -20.0), "mus-run": (run_music, -20.0), "mus-chase": (chase_music, -23.0)}          # mus-chase is a layer: it lies on mus-run


def main():
    out, put, _ = C.options()
    made = [(name, *finished(maker(length if loop else samples(length), dice(name)), lufs, loop))
            for name, (maker, length, lufs, loop) in CUES.items()]
    made += [(name, *finished(maker(), lufs, True)) for name, (maker, lufs) in LOOPS.items()]
    bad = []
    for name, x, missing in made:
        digest = write(out / (name + ".wav"), x)
        print(f"{name:22} {x.shape[1] / RATE:7.3f} s  {digest[:16]}" + (f"  {missing:.1f} dB below its level, held by the peak" if missing > 0 else ""))
        if not np.isfinite(x).all() or np.abs(x).max() > 10 ** (PEAK_DBFS / 20) + 1e-6 or np.abs(x).max() < 0.01:
            bad.append(f"{name} is broken, too loud or silent")
    if len({x.shape for name, x, _ in made if name in LOOPS}) != 1:
        bad.append("the pieces of music are not equally long")
    if not bad and put:
        for name, x, _ in made:
            target = C.ART / "Audio" / (name + ".wav")
            C.install(out / (name + ".wav"), target)
            C.record(name, target, __file__, [], "music" if name in LOOPS else "sound", note=f"{x.shape[1] / RATE:.2f} s, {'stereo' if len(x) == 2 else 'mono'}")
    C.finish(bad, "sr_sounds")


if __name__ == "__main__":
    main()
