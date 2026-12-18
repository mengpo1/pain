#!/usr/bin/env python3
"""Writes the placeholder sounds of the ACTION-02 prototype (audio/*.wav).

Both are synthesised here and meant to be replaced: only their ids (assets.json) matter to the game.
  aim_ready.wav   a weapon being shouldered and cocked: two dry metallic clicks
  aim_steady.wav  the last tick before the shot

Run from anywhere: python3 tools/Prototypes/action02/tools/make_sounds.py
"""
import math
import os
import random
import struct
import wave

RATE = 44100
HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")


def click(samples, start, length, pitch, noise, gain, rng):
    """A decaying burst: filtered noise for the body of the click, a short ring for the metal."""
    n = int(length * RATE)
    begin = int(start * RATE)
    previous = 0.0
    for i in range(n):
        t = i / RATE
        envelope = math.exp(-t * 7.0 / length)
        raw = rng.uniform(-1.0, 1.0)
        previous = previous * 0.55 + raw * 0.45
        ring = math.sin(2 * math.pi * pitch * t) * math.exp(-t * 4.0 / length)
        samples[begin + i] += gain * envelope * (noise * previous + (1.0 - noise) * ring)


def write(name, samples):
    peak = max(1e-6, max(abs(s) for s in samples))
    with wave.open(os.path.join(HERE, name), "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, s / peak * 0.85)) * 32767)) for s in samples))


def aim_ready():
    rng = random.Random(26)
    samples = [0.0] * int(0.26 * RATE)
    click(samples, 0.000, 0.060, 2100.0, 0.75, 0.8, rng)   # shouldering
    click(samples, 0.105, 0.090, 3300.0, 0.45, 1.0, rng)   # cocking
    click(samples, 0.125, 0.050, 5200.0, 0.20, 0.5, rng)
    write("aim_ready.wav", samples)


def aim_steady():
    rng = random.Random(27)
    samples = [0.0] * int(0.09 * RATE)
    click(samples, 0.000, 0.050, 6400.0, 0.15, 1.0, rng)
    write("aim_steady.wav", samples)


aim_ready()
aim_steady()
print("sounds written to", os.path.normpath(HERE))
