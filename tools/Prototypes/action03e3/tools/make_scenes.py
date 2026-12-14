#!/usr/bin/env python3
"""Writes the ACTION-03/E3 test scene (docs/review/action-03-e3) into ../levels.

E3 changes no rule and reuses the E2 scenes (duo, low blow, reversal by the player and by the AI, corner, weapons,
third party); the projection is the E2 reversal scene with --ground-reversal off, the leg the low-blow scene with the
preset e3-jambe. The one scene added here shows interruptions: a rival armed with a pistol, of another side, shoots
into the floor fight. Same helpers and format as E1/E2.
Run from anywhere: python3 tools/Prototypes/action03e3/tools/make_scenes.py
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(HERE, "..", "..", "action03e1", "tools"))
from make_scenes import actor, level, room  # noqa: E402

PACK = os.path.join(HERE, "..")


def save(folder, name, data):
    path = os.path.join(PACK, folder, name + ".json")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(data, handle, indent=1, ensure_ascii=False)
        handle.write("\n")
    print("wrote", os.path.relpath(path))


def interruptions():
    # Two thugs and, at the far end, a rival (another side) with a pistol, asleep: K to fall, press; J wakes the rival
    # (it is floored and the thugs go for it) or let the shots come: a shot, a death, a release cut the sequences at once.
    rows = room(24, 12)
    actors = [actor("premier", "thug", 12, 5), actor("second", "thug", 12, 7),
              actor("tireur", "a03e2_rival", 21, 6, behavior="guard", weapon="pistol")]
    return level("a03e3_interruptions", rows, (6, 6), actors)


if __name__ == "__main__":
    data = interruptions()
    save("levels", data["id"], data)
