#!/usr/bin/env python3
"""Writes the ACTION-03/E2 feedback sounds of the low blow (docs/review/action-03-e2) into ../assets/audio.

Every sound is synthesised here from nothing (oscillators, noise and resonant filters, fixed seeds): no recording,
no sample, nothing taken from an existing game. Placeholders, CC0 like the rest of the generated assets.
Standard library only. Run from anywhere: python3 tools/Prototypes/action03e2/tools/make_sounds.py

  a03e2_lowblow_1..3   dull hit of the low blow (body thud and cloth), at the counter-attack
  a03e2_pain_1..3      strangled pained voice, short and distinct, at the counter-attack (60 ms after the hit)
  a03e2_recover_1..2   breath let out and a small grunt, when it gets back up
"""
import math
import os
import random
import struct
import wave

RATE = 22050
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "assets", "audio")


def silence(seconds):
    return [0.0] * int(seconds * RATE)


def mix(base, other, at=0.0, gain=1.0):
    start = int(at * RATE)
    if len(base) < start + len(other):
        base = base + [0.0] * (start + len(other) - len(base))
    for i, v in enumerate(other):
        base[start + i] += v * gain
    return base


def envelope(samples, attack, hold, release):
    n = len(samples)
    out = []
    for i in range(n):
        t = i / RATE
        if t < attack:
            g = t / attack
        elif t < attack + hold:
            g = 1.0
        else:
            g = max(0.0, 1.0 - (t - attack - hold) / release) ** 2
        out.append(samples[i] * g)
    return out


def noise(seconds, rng):
    return [rng.uniform(-1.0, 1.0) for _ in range(int(seconds * RATE))]


def lowpass(samples, cutoff):
    a = math.exp(-2.0 * math.pi * cutoff / RATE)
    y, out = 0.0, []
    for x in samples:
        y = (1 - a) * x + a * y
        out.append(y)
    return out


def resonator(samples, freq, bandwidth):
    """Two-pole resonant filter (a formant). freq may be a function of time."""
    r = math.exp(-math.pi * bandwidth / RATE)
    y1 = y2 = 0.0
    out = []
    for i, x in enumerate(samples):
        f = freq(i / RATE) if callable(freq) else freq
        b1 = 2 * r * math.cos(2 * math.pi * f / RATE)
        y = (1 - r) * x + b1 * y1 - r * r * y2
        y2, y1 = y1, y
        out.append(y)
    return out


def normalize(samples, peak):
    top = max(1e-9, max(abs(v) for v in samples))
    return [v * peak / top for v in samples]


def thud(seed, pitch, length):
    """The low blow: a dull body thud (falling sine), a short muffled noise burst, a rustle of cloth."""
    rng = random.Random(seed)
    n = int(length * RATE)
    body, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = pitch * (0.55 + 0.45 * math.exp(-t * 30))
        phase += 2 * math.pi * f / RATE
        body.append(math.sin(phase) * math.exp(-t * 22))
    burst = envelope(lowpass(noise(0.08, rng), 900), 0.001, 0.004, 0.06)
    cloth = envelope(resonator(noise(0.16, rng), 2600, 1800), 0.004, 0.02, 0.12)
    out = mix(body, burst, 0, 0.9)
    out = mix(out, cloth, 0.01, 0.18)
    return normalize(out, 0.85)


def voice(seed, f0, contour, formants, length, breath=0.25, creak=0.0, lead=0.06):
    """A pained vocal sound: a glottal pulse train (jittered pitch along a contour) through vowel formants, with breath."""
    rng = random.Random(seed)
    n = int(length * RATE)
    src, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        u = t / length
        f = f0 * contour(u) * (1 + 0.012 * math.sin(2 * math.pi * 7.5 * t)) * (1 + rng.uniform(-0.02, 0.02))
        phase += f / RATE
        if phase >= 1.0:
            phase -= 1.0
        # Glottal pulse: a skewed rising ramp and a sharp closure, rough when strained.
        pulse = (phase / 0.7 if phase < 0.7 else (1 - phase) / 0.3) - 0.5
        if creak and rng.random() < creak:
            pulse *= rng.uniform(0.2, 1.0)
        src.append(pulse + breath * rng.uniform(-1, 1))
    out = src
    for freq, bandwidth in formants:
        out = resonator(out, freq, bandwidth)
    shape = []
    for i, v in enumerate(out):
        u = i / max(1, n - 1)
        g = min(1.0, u / 0.08) * (1.0 - max(0.0, (u - 0.55) / 0.45)) ** 1.5
        shape.append(v * g)
    return normalize(silence(lead) + shape, 0.8)


def breath_out(seed, length, centre):
    rng = random.Random(seed)
    air = resonator(noise(length, rng), centre, 900)
    shaped = []
    for i, v in enumerate(air):
        u = i / max(1, len(air) - 1)
        shaped.append(v * min(1.0, u / 0.15) * (1 - u) ** 1.2)
    return shaped


def recover(seed, grunt_f0, length):
    rng_seed = seed * 7 + 1
    air = breath_out(rng_seed, length, 1300)
    grunt = voice(seed, grunt_f0, lambda u: 1.05 - 0.2 * u, [(450, 120), (1000, 160), (2500, 300)], 0.16, breath=0.3, lead=0.0)
    out = mix(normalize(air, 0.5), grunt, length * 0.55, 0.55)
    return normalize(out, 0.6)


def save(name, samples):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(RATE)
        handle.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767)) for v in samples))
    print("wrote", os.path.relpath(path), f"{len(samples) / RATE:.2f} s")


if __name__ == "__main__":
    save("a03e2_lowblow_1", thud(3501, 78, 0.32))
    save("a03e2_lowblow_2", thud(3502, 66, 0.36))
    save("a03e2_lowblow_3", thud(3503, 90, 0.28))
    # "Oof", cut short: rises then collapses.
    save("a03e2_pain_1", voice(3511, 150, lambda u: 1.0 + 0.25 * math.sin(math.pi * min(1, u * 1.6)) - 0.35 * u,
                               [(560, 110), (950, 140), (2450, 260)], 0.42, breath=0.22, creak=0.04))
    # "Hnnngh", strangled and nasal, held.
    save("a03e2_pain_2", voice(3512, 175, lambda u: 1.1 - 0.3 * u, [(320, 90), (1050, 150), (2300, 300)], 0.58, breath=0.3, creak=0.12))
    # Low "aagh", breaking down.
    save("a03e2_pain_3", voice(3513, 130, lambda u: 1.15 - 0.45 * u * u, [(700, 130), (1150, 160), (2500, 280)], 0.5, breath=0.2, creak=0.08))
    save("a03e2_recover_1", recover(3521, 120, 0.5))
    save("a03e2_recover_2", recover(3522, 105, 0.6))
