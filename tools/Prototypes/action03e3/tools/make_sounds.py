#!/usr/bin/env python3
"""Writes the ACTION-03/E3 presentation sounds of the floor fights (docs/review/action-03-e3) into ../assets/audio.

Every sound is synthesised here from nothing (oscillators, noise and resonant filters, fixed seeds), with the E2
helpers: no recording, no sample, nothing taken from an existing game. Placeholders, CC0 like the rest.
Standard library only. Run from anywhere: python3 tools/Prototypes/action03e3/tools/make_sounds.py

  a03e3_hit_light_1..3   short slap and thud (a light blow, a push)
  a03e3_hit_heavy_1..3   deep body blow (a heavy blow, a counter that lands hard)
  a03e3_fall_1..3        a body landing on the floor: low thump, rattle of the boards, cloth
  a03e3_knees_1..2       two knees hitting the floor, one after the other
  a03e3_leg_1..2         dull knock on a leg (no crack: nothing graphic)
  a03e3_whoosh_1..2      a body thrown through the air
  a03e3_roll_1..2        two bodies rolling over on the floor (scuff and cloth)
  a03e3_oof_1..3         the wind knocked out (voice)
  a03e3_grunt_1..4       effort of the one on top (voice, short)
  a03e3_strain_1..4      effort of the one underneath (voice, strangled)
  a03e3_breath_1..3      a breath taken while struggling
  a03e3_scuffle_1..4     soft cloth and grip noises of a struggle
  a03e3_heart_1..3       a heartbeat heard from inside (low "lub-dub"), for the player's stress
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(HERE, "..", "..", "action03e2", "tools"))
import make_sounds as e2  # noqa: E402  (the E2 helpers: same format, 22050 Hz mono 16-bit)

e2.OUT = os.path.join(HERE, "..", "assets", "audio")
RATE = e2.RATE


def decaying_sine(pitch, drop, decay, length, phase=0.0):
    out = []
    for i in range(int(length * RATE)):
        t = i / RATE
        f = pitch * (drop + (1 - drop) * math.exp(-t * 28))
        phase += 2 * math.pi * f / RATE
        out.append(math.sin(phase) * math.exp(-t * decay))
    return out


def hit_light(seed, pitch):
    rng = random.Random(seed)
    slap = e2.envelope(e2.resonator(e2.noise(0.05, rng), 1800, 2200), 0.0005, 0.003, 0.035)
    body = decaying_sine(pitch, 0.6, 34, 0.16)
    out = e2.mix(body, slap, 0, 0.7)
    return e2.normalize(out, 0.75)


def hit_heavy(seed, pitch):
    rng = random.Random(seed)
    body = decaying_sine(pitch, 0.5, 16, 0.42)
    burst = e2.envelope(e2.lowpass(e2.noise(0.12, rng), 700), 0.001, 0.006, 0.09)
    cloth = e2.envelope(e2.resonator(e2.noise(0.2, rng), 2400, 1600), 0.004, 0.02, 0.15)
    out = e2.mix(body, burst, 0, 1.0)
    out = e2.mix(out, cloth, 0.012, 0.15)
    return e2.normalize(out, 0.9)


def fall(seed, pitch):
    rng = random.Random(seed)
    thump = decaying_sine(pitch, 0.45, 12, 0.55)
    boards = e2.envelope(e2.resonator(e2.noise(0.3, rng), 320, 160), 0.001, 0.01, 0.22)
    rattle = e2.envelope(e2.resonator(e2.noise(0.25, rng), 1300, 600), 0.002, 0.01, 0.18)
    cloth = e2.envelope(e2.resonator(e2.noise(0.3, rng), 2600, 1800), 0.01, 0.03, 0.2)
    out = e2.mix(thump, boards, 0, 0.6)
    out = e2.mix(out, rattle, 0.015, 0.18)
    out = e2.mix(out, cloth, 0.0, 0.12)
    # A small second bounce of the body.
    out = e2.mix(out, decaying_sine(pitch * 1.3, 0.6, 30, 0.15), 0.09, 0.35)
    return e2.normalize(out, 0.9)


def knees(seed, pitch):
    a = hit_light(seed, pitch)
    b = hit_light(seed + 1, pitch * 0.9)
    return e2.normalize(e2.mix(e2.mix([], a, 0, 0.9), b, 0.075, 0.8), 0.7)


def leg(seed, pitch):
    rng = random.Random(seed)
    knock = decaying_sine(pitch, 0.7, 26, 0.25)
    wood = e2.envelope(e2.resonator(e2.noise(0.06, rng), 900, 300), 0.0005, 0.004, 0.05)
    return e2.normalize(e2.mix(knock, wood, 0, 0.45), 0.8)


def whoosh(seed, length, centre):
    rng = random.Random(seed)
    air = e2.resonator(e2.noise(length, rng), lambda t: centre * (0.6 + 0.8 * t / length), 1400)
    shaped = []
    for i, v in enumerate(air):
        u = i / max(1, len(air) - 1)
        shaped.append(v * math.sin(math.pi * u) ** 1.5)
    return e2.normalize(shaped, 0.55)


def roll(seed):
    rng = random.Random(seed)
    scuff = e2.resonator(e2.noise(0.28, rng), lambda t: 900 + 500 * math.sin(t * 30), 900)
    shaped = [v * math.sin(math.pi * min(1.0, i / (0.28 * RATE))) for i, v in enumerate(scuff)]
    out = e2.mix(e2.normalize(shaped, 0.5), decaying_sine(85, 0.5, 18, 0.3), 0.12, 0.6)
    return e2.normalize(out, 0.75)


def scuffle(seed):
    rng = random.Random(seed)
    grip = e2.envelope(e2.resonator(e2.noise(0.12, rng), rng.uniform(1600, 2800), 1500), 0.003, 0.02, 0.08)
    return e2.normalize(grip, 0.35)


def heart(seed, pitch, gap):
    rng = random.Random(seed)
    lub = decaying_sine(pitch, 0.55, 22, 0.22)
    dub = decaying_sine(pitch * 1.2, 0.6, 28, 0.16)
    thump = e2.envelope(e2.lowpass(e2.noise(0.05, rng), 160), 0.002, 0.004, 0.04)
    out = e2.mix(lub, thump, 0, 0.5)
    out = e2.mix(out, dub, gap, 0.7)
    return e2.normalize(e2.lowpass(out, 220), 0.85)


def breath(seed, length, centre):
    return e2.normalize(e2.breath_out(seed, length, centre), 0.35)


if __name__ == "__main__":
    for i, p in enumerate((120, 105, 135), 1):
        e2.save(f"a03e3_hit_light_{i}", hit_light(3600 + i, p))
    for i, p in enumerate((62, 55, 70), 1):
        e2.save(f"a03e3_hit_heavy_{i}", hit_heavy(3610 + i, p))
    for i, p in enumerate((48, 42, 54), 1):
        e2.save(f"a03e3_fall_{i}", fall(3620 + i, p))
    for i, p in enumerate((140, 125), 1):
        e2.save(f"a03e3_knees_{i}", knees(3630 + i * 2, p))
    for i, p in enumerate((95, 82), 1):
        e2.save(f"a03e3_leg_{i}", leg(3640 + i, p))
    for i, (l, c) in enumerate(((0.26, 700), (0.3, 560)), 1):
        e2.save(f"a03e3_whoosh_{i}", whoosh(3650 + i, l, c))
    for i in (1, 2):
        e2.save(f"a03e3_roll_{i}", roll(3660 + i))
    oofs = [(150, [(600, 120), (1000, 150), (2400, 260)]), (135, [(520, 110), (900, 140), (2300, 260)]),
            (165, [(650, 130), (1100, 150), (2550, 280)])]
    for i, (f0, formants) in enumerate(oofs, 1):
        e2.save(f"a03e3_oof_{i}", e2.voice(3670 + i, f0, lambda u: 1.2 - 0.5 * u, formants, 0.24, breath=0.35, creak=0.05, lead=0.0))
    for i, f0 in enumerate((125, 112, 138, 118), 1):
        e2.save(f"a03e3_grunt_{i}", e2.voice(3680 + i, f0, lambda u: 1.0 + 0.1 * math.sin(math.pi * u), [(480, 110), (1050, 150), (2450, 280)],
                                             0.17, breath=0.3, creak=0.1, lead=0.0))
    for i, f0 in enumerate((160, 148, 172, 155), 1):
        e2.save(f"a03e3_strain_{i}", e2.voice(3690 + i, f0, lambda u: 1.05 + 0.08 * u, [(330, 90), (1150, 160), (2350, 300)],
                                              0.22, breath=0.35, creak=0.15, lead=0.0))
    for i, (l, c) in enumerate(((0.3, 1200), (0.36, 1050), (0.27, 1400)), 1):
        e2.save(f"a03e3_breath_{i}", breath(3700 + i, l, c))
    for i in range(1, 5):
        e2.save(f"a03e3_scuffle_{i}", scuffle(3710 + i))
    for i, (p, g) in enumerate(((52, 0.24), (48, 0.26), (56, 0.22)), 1):
        e2.save(f"a03e3_heart_{i}", heart(3720 + i, p, g))
