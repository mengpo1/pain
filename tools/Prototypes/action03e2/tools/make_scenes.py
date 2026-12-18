#!/usr/bin/env python3
"""Writes the ACTION-03/E2 test scenes (docs/review/action-03-e2) into ../levels, and the fast rival into ../enemies.

Small rooms, one situation each. Positions are in tiles: (x, y) is the centre of tile (x, y). The position each scene
prefers (struggle.preferByLevel) and its reversal mode (counters.reversal.modeByLevel) are in ../ground.json.
Run from anywhere: python3 tools/Prototypes/action03e2/tools/make_scenes.py
"""
import copy
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(HERE, "..", "..", "action03e1", "tools"))
from make_scenes import actor, level, room, save as save_e1, weapon  # noqa: E402  (the E1 helpers, same format)

PACK = os.path.join(HERE, "..")
BASE = os.path.join(HERE, "..", "..", "..", "..", "Content", "Base")


def save(folder, name, data):
    path = os.path.join(PACK, folder, name + ".json")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(data, handle, indent=1, ensure_ascii=False)
        handle.write("\n")
    print("wrote", os.path.relpath(path))


def duo():
    # Two unarmed thugs: the second joins as one of the two configurations left (V: free -> lateral pair -> hold and
    # strike). K to fall at once.
    rows = room(18, 11)
    return level("a03e2_duo", rows, (5, 5), [actor("premier", "thug", 13, 4), actor("second", "thug", 13, 6)], [weapon("pipe", 3, 8)])


def low_blow():
    # One thug kicks from the side: K, then press fast (4/s or more): it ends on its knees, hands at the crotch, with
    # its sound, then gets back up. Two thugs further away to hear that the cue does not pile up.
    rows = room(20, 11)
    actors = [actor("premier", "thug", 12, 5), actor("loin1", "thug", 17, 2, behavior="dormant"), actor("loin2", "thug", 17, 8, behavior="dormant")]
    return level("a03e2_coup_bas", rows, (5, 5), actors)


def reversal():
    # One thug sits astride: K, then press fast: the player rolls it over and takes its place, a new struggle starts.
    rows = room(18, 11)
    return level("a03e2_retournement", rows, (5, 5), [actor("premier", "thug", 13, 5)], [weapon("pipe", 3, 8)])


def reversal_ai():
    # A fast rival (4/s, another side) in the middle, one thug: J floors the rival and sends the thug astride on it; the
    # rival wins, rolls the thug over and finishes it by the same rules as the player. The player watches from behind.
    rows = room(22, 12)
    actors = [actor("rival", "a03e2_rival", 7, 5.5, behavior="dormant"), actor("premier", "thug", 12, 5.5, behavior="dormant")]
    return level("a03e2_retournement_ia", rows, (15, 5.5), actors, facing=180)


def corner():
    # The player in a corner, one thug astride: the places may be against the wall (the reversal falls back on the E1
    # counter when the new places are not free).
    rows = room(18, 11)
    return level("a03e2_coin", rows, (1.55, 1.55), [actor("premier", "thug", 8, 4)], facing=180)


def weapons():
    # A thug with a knife (stabs astride), a thug with a bat (strikes from the side): the one rolled over drops its
    # weapon by the usual rule of a fall; against the bat, no reversal (not astride): the low blow.
    rows = room(20, 11)
    actors = [actor("couteau", "thug", 13, 4, weapon="knife"), actor("batte", "thug", 16, 7, weapon="bat")]
    return level("a03e2_armes", rows, (5, 5), actors)


def third_party():
    # One thug astride and another thug that waits close by (dormant): not a duel any more, the reversal falls back on
    # the E1 counter while the other one stands near; it can still strike the winner (no invulnerability).
    rows = room(18, 11)
    actors = [actor("premier", "thug", 11, 5), actor("guetteur", "thug", 7, 7, behavior="dormant", facing=270)]
    return level("a03e2_tiers", rows, (5, 5), actors)


def rival():
    # The base thug on another side, word for word, but named for the E2 settings (it presses at 4/s there); the scene
    # leaves it unarmed.
    text = open(os.path.join(BASE, "enemies", "humans.json"), encoding="utf-8").read()
    text = re.sub(r"^\s*//.*$", "", text, flags=re.M)
    thug = next(e for e in json.loads(text) if e["id"] == "thug")
    entry = copy.deepcopy(thug)
    entry["id"] = "a03e2_rival"
    entry["nameKey"] = "actor.a03e2_rival.name"
    entry["faction"] = "rival"
    return [entry]


SCENES = ["a03e2_duo", "a03e2_coup_bas", "a03e2_retournement", "a03e2_retournement_ia", "a03e2_coin", "a03e2_armes", "a03e2_tiers"]

if __name__ == "__main__":
    for build in (duo, low_blow, reversal, reversal_ai, corner, weapons, third_party):
        data = build()
        save("levels", data["id"], data)
    save("enemies", "rival", rival())
