#!/usr/bin/env python3
"""Writes the ACTION-03/E1 test scenes (docs/review/action-03-e1) into ../levels, and the rival character into
../enemies (a copy of the base thug on another side, for an AI attacked by a pair).

Small rooms, one situation each. Positions are in tiles: (x, y) is the centre of tile (x, y).
Run from anywhere: python3 tools/Prototypes/action03e1/tools/make_scenes.py
"""
import copy
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
PACK = os.path.join(HERE, "..")
BASE = os.path.join(HERE, "..", "..", "..", "..", "Content", "Base")
LEGEND = {"#": "wall_brick", ".": "floor_wood", ",": "floor_tile", ":": "floor_concrete"}


def room(width, height, fill="."):
    rows = ["#" * width]
    rows += ["#" + fill * (width - 2) + "#" for _ in range(height - 2)]
    rows += ["#" * width]
    return rows


def put(rows, x, y, symbol):
    rows[y] = rows[y][:x] + symbol + rows[y][x + 1:]


def actor(ident, definition, x, y, facing=180, behavior="guard", weapon="none"):
    entry = {"id": ident, "definition": definition, "position": [x, y], "facingDegrees": facing, "behavior": behavior}
    if weapon is not None:
        entry["weaponId"] = weapon
    return entry


def weapon(definition, x, y, ammo=None, rotation=0):
    entry = {"definition": definition, "position": [x, y], "rotationDegrees": rotation}
    if ammo is not None:
        entry["ammo"] = ammo
    return entry


def level(ident, rows, player, actors, weapons=(), exit_zone=None, facing=0):
    data = {"id": ident, "nameKey": f"level.{ident}.name", "tileSize": 32, "legend": LEGEND, "map": rows}
    data["player"] = {"definition": "player", "position": list(player), "facingDegrees": facing, "weaponId": "none"}
    data["actors"] = list(actors)
    data["weapons"] = list(weapons)
    # The scene never ends by itself: the exit is a far corner, there to give the level an objective.
    data["objectives"] = [{"type": "reachZone", "zone": "exit", "textKey": "objective.reachExit"}]
    data["zones"] = {"exit": exit_zone or {"x": len(rows[0]) - 2, "y": len(rows) - 2, "width": 1, "height": 1}}
    data["music"] = "music.action"
    return data


def save(folder, name, data):
    path = os.path.join(PACK, folder, name + ".json")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(data, handle, indent=1, ensure_ascii=False)
        handle.write("\n")
    print("wrote", os.path.relpath(path))


def pair_scene(ident):
    # Two unarmed thugs come at the player: one finishes off, the other joins. Press K (thrown object, conscious) to
    # fall at once and see the pair form. The scene's configuration is set in ground.json (duo.preferByLevel).
    rows = room(18, 11)
    actors = [actor("premier", "thug", 13, 4), actor("second", "thug", 13, 6)]
    return level(ident, rows, (5, 5), actors, [weapon("pipe", 3, 8), weapon("pistol", 3, 2, ammo=0)])


def wall():
    # The player stands in a corner: the places beside the body are against the wall, the pair falls back on a
    # configuration that fits (or the second waits).
    rows = room(18, 11)
    return level("a03e1_mur", rows, (1.6, 1.6), [actor("premier", "thug", 8, 3), actor("second", "thug", 8, 6)], facing=180)


def ai_attacked():
    # A rival (another side) stands in the middle; J floors it and sends the two nearest thugs at it. It defends itself
    # by the same rules as the player. The player watches from the side.
    # The thugs face the rival, the player stands behind them, out of their sight (they would turn on it otherwise).
    rows = room(22, 12)
    actors = [actor("rival", "a03e1_rival", 7, 5.5, behavior="dormant"), actor("premier", "thug", 12, 3.5, behavior="dormant"),
              actor("second", "thug", 12, 7.5, behavior="dormant")]
    return level("a03e1_ia", rows, (15, 5.5), actors, facing=180)


def wake():
    # Door and baton: L floors the player knocked out (as a door would). Two thugs finish off without a struggle;
    # with the preset "reveil-rapide" the player comes to during the execution and can struggle.
    rows = room(18, 11)
    actors = [actor("premier", "thug", 12, 4), actor("second", "thug", 12, 6)]
    return level("a03e1_reveil", rows, (5, 5), actors, [weapon("a03_baton", 3, 8)])


def group():
    # Four enemies: two at most hold the player, the third and fourth stay free (they wait, hit, or shoot); a loaded
    # pistol and a pipe on the floor to fight back.
    rows = room(22, 13)
    actors = [actor("premier", "thug", 15, 4), actor("second", "thug", 15, 8), actor("troisieme", "thug", 17, 6),
              actor("tireur", "guard", 19, 10, weapon="pistol")]
    return level("a03e1_groupe", rows, (5, 6), actors, [weapon("pipe", 4, 9), weapon("pistol", 4, 3)])


def rival():
    # The base thug, word for word, on another side: what a pair of thugs can attack besides the player.
    text = open(os.path.join(BASE, "enemies", "humans.json"), encoding="utf-8").read()
    text = re.sub(r"^\s*//.*$", "", text, flags=re.M)
    thug = next(e for e in json.loads(text) if e["id"] == "thug")
    entry = copy.deepcopy(thug)
    entry["id"] = "a03e1_rival"
    entry["nameKey"] = "actor.a03e1_rival.name"
    entry["faction"] = "rival"
    return [entry]


SCENES = ["a03e1_lateral", "a03e1_maintien", "a03e1_double", "a03e1_ia", "a03e1_reveil", "a03e1_mur", "a03e1_groupe"]

if __name__ == "__main__":
    for ident in ("a03e1_lateral", "a03e1_maintien", "a03e1_double"):
        save("levels", ident, pair_scene(ident))
    for build in (ai_attacked, wake, wall, group):
        data = build()
        save("levels", data["id"], data)
    save("enemies", "rival", rival())
