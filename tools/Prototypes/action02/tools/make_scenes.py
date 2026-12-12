#!/usr/bin/env python3
"""Writes the test scenes of the ACTION-02 prototype (levels/*.json) from the layouts below.

Run from anywhere: python3 tools/Prototypes/action02/tools/make_scenes.py
The scenes are plain level files; edit them by hand afterwards if needed (this script overwrites them).
"""
import json
import os

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "levels")


def grid(width, height):
    return [["#"] * width for _ in range(height)]


def carve(g, x0, y0, x1, y1, ch="."):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            g[y][x] = ch


def actor(ident, definition, x, y, facing, weapon, behavior="guard", patrol=None):
    a = {"id": ident, "definition": definition, "position": [x, y], "facingDegrees": facing, "behavior": behavior, "weaponId": weapon}
    if patrol:
        a["patrol"] = patrol
    return a


def level(ident, g, legend, player, actors, weapons, exit_zone, doors=True):
    data = {
        "id": ident,
        "nameKey": f"level.{ident}.name",
        "introKey": f"level.{ident}.intro",
        "tileSize": 32,
        "legend": legend,
        "map": ["".join(row) for row in g],
        "player": {"definition": "player", "position": player, "facingDegrees": 0, "weaponId": "none"},
        "actors": actors,
        "weapons": weapons,
        "objectives": [{"type": "reachZone", "zone": "exit", "textKey": "objective.reachExit"}],
        "zones": {"exit": {"x": exit_zone[0], "y": exit_zone[1], "width": exit_zone[2], "height": exit_zone[3]}},
        "music": "music.action",
    }
    if doors:
        data["doorSymbols"] = {"D": {"tile": "floor_concrete", "door": "door_wood"}}
    with open(os.path.join(HERE, ident + ".json"), "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1, ensure_ascii=False)
        f.write("\n")


LEGEND = {"#": "wall_plaster", ".": "floor_concrete", ",": "floor_tile", ";": "floor_carpet"}


def hall(ident, actors):
    """A small room, a short corridor behind a door, then a hall of 28 x 28 tiles with pillars and a low wall."""
    g = grid(44, 30)
    carve(g, 1, 12, 7, 17, ";")      # antechamber
    carve(g, 9, 14, 13, 15, ",")     # corridor
    g[14][8] = "D"                   # door between them (the tile below stays a wall)
    carve(g, 15, 1, 42, 28, ".")     # hall
    carve(g, 14, 14, 14, 15, ".")    # open threshold, two tiles
    for (x, y) in [(22, 7), (22, 21), (33, 7), (33, 21)]:
        carve(g, x, y, x + 1, y + 1, "#")   # pillars
    carve(g, 28, 12, 28, 17, "#")    # low wall in the middle
    weapons = [
        {"definition": "pistol", "position": [4.5, 13.5], "rotationDegrees": 20},
        {"definition": "bat", "position": [4.5, 16.5], "rotationDegrees": 70},
        {"definition": "shotgun", "position": [11.5, 15.5], "rotationDegrees": 0},
    ]
    level(ident, g, LEGEND, [3, 15], actors, weapons, (40, 26, 2, 2))


NORTH = actor("north_pistol", "guard", 21.5, 3.5, 90, "pistol")           # faces the entrance from above, off screen in A
EAST = actor("east_smg", "guard", 40.5, 15, 180, "smg")                   # behind the low wall
SOUTH = actor("south_back", "guard", 25.5, 26.5, 0, "shotgun")            # its back to the entrance
CROWD = [
    actor("far_rifle", "guard", 41.5, 2.5, 135, "rifle"),                 # far corner, out of the view
    actor("pillar_pistol", "guard", 35.5, 8, 180, "pistol"),              # behind a pillar
    actor("south_east", "guard", 38.5, 24.5, 225, "pistol"),
    actor("patrol_smg", "guard", 30.5, 22.5, 0, "smg", "patrol", [[30.5, 22.5], [30.5, 5.5], [38.5, 5.5]]),
]

hall("a02_hall", [NORTH, EAST, SOUTH])
hall("a02_hall_one", [NORTH])
hall("a02_hall_crowd", [NORTH, EAST, SOUTH] + CROWD)
hall("a02_hall_empty", [])


def corridors():
    """A long corridor with guards at both ends, a side corridor with a patrol, rooms behind doors."""
    g = grid(48, 24)
    carve(g, 1, 10, 46, 12, ".")     # main corridor, three tiles high
    carve(g, 20, 14, 26, 19, ";")    # start room, below the middle
    g[13][23] = "D"
    carve(g, 34, 1, 35, 9, ",")      # side corridor to the north
    carve(g, 8, 2, 16, 8, ";")       # room to the north-west
    g[9][12] = "D"
    carve(g, 38, 14, 46, 21, ";")    # room to the south-east
    g[13][42] = "D"
    carve(g, 36, 2, 46, 8, ".")      # wide room at the end of the side corridor
    carve(g, 36, 5, 36, 6, ".")
    actors = [
        actor("west_pistol", "guard", 3.5, 11.5, 0, "pistol"),
        actor("east_smg", "guard", 44.5, 11.5, 180, "smg"),
        actor("side_patrol", "guard", 35, 2.5, 90, "shotgun", "patrol", [[35, 2.5], [35, 8.5]]),
        actor("room_back", "guard", 12.5, 3.5, 270, "pistol"),
        actor("room_south", "guard", 44.5, 19.5, 225, "revolver"),
    ]
    weapons = [
        {"definition": "pistol", "position": [21.5, 16.5], "rotationDegrees": 20},
        {"definition": "bat", "position": [25.5, 16.5], "rotationDegrees": 70},
    ]
    level("a02_corridors", g, LEGEND, [23.5, 17.5], actors, weapons, (44, 2, 2, 2))


corridors()
print("scenes written to", os.path.normpath(HERE))
