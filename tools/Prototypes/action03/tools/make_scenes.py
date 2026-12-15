#!/usr/bin/env python3
"""Writes the ACTION-03 test scenes (docs/review/action-03) into ../levels.

Small rooms, one situation each. Positions are in tiles: (x, y) is the centre of tile (x, y).
Run from anywhere: python3 tools/Prototypes/action03/tools/make_scenes.py
"""
import json
import os

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "levels")
LEGEND = {"#": "wall_brick", ".": "floor_wood", ",": "floor_tile", ":": "floor_concrete"}


def room(width, height, fill="."):
    rows = ["#" * width]
    rows += ["#" + fill * (width - 2) + "#" for _ in range(height - 2)]
    rows += ["#" * width]
    return rows


def put(rows, x, y, symbol):
    rows[y] = rows[y][:x] + symbol + rows[y][x + 1:]


def actor(ident, definition, x, y, facing=180, behavior="dormant", weapon="none"):
    entry = {"id": ident, "definition": definition, "position": [x, y], "facingDegrees": facing, "behavior": behavior}
    if weapon is not None:
        entry["weaponId"] = weapon
    return entry


def weapon(definition, x, y, ammo=None, rotation=0):
    entry = {"definition": definition, "position": [x, y], "rotationDegrees": rotation}
    if ammo is not None:
        entry["ammo"] = ammo
    return entry


def level(ident, rows, player, actors, weapons=(), doors=None, exit_zone=None, player_weapon="none", facing=0):
    data = {
        "id": ident,
        "nameKey": f"level.{ident}.name",
        "tileSize": 32,
        "legend": LEGEND,
    }
    if doors:
        data["doorSymbols"] = doors
    data["map"] = rows
    data["player"] = {"definition": "player", "position": list(player), "facingDegrees": facing, "weaponId": player_weapon}
    data["actors"] = list(actors)
    data["weapons"] = list(weapons)
    # The scene never ends by itself: the exit is a far corner, there to give the level an objective.
    data["objectives"] = [{"type": "reachZone", "zone": "exit", "textKey": "objective.reachExit"}]
    data["zones"] = {"exit": exit_zone}
    data["music"] = "music.action"
    return data


def save(data):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, data["id"] + ".json")
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(data, handle, indent=1, ensure_ascii=False)
        handle.write("\n")
    print("wrote", os.path.relpath(path))


def bench():
    # Targets that do not move until touched, and everything to floor them with: fists, things to throw
    # (bat, pipe, an empty pistol), the non-lethal test baton, a loaded pistol and a knife.
    rows = room(26, 14)
    actors = [
        actor("cible1", "thug", 10, 3), actor("cible2", "thug", 10, 6), actor("cible3", "thug", 10, 10),
        actor("cible4", "guard", 15, 4), actor("cible5", "guard", 15, 9), actor("cible6", "thug", 19, 6.5),
    ]
    weapons = [
        weapon("a03_baton", 5, 4), weapon("bat", 3, 3, rotation=30), weapon("pipe", 3, 5, rotation=-20),
        weapon("pistol", 5, 9, ammo=0), weapon("pistol", 3, 9), weapon("knife", 3, 11, rotation=45),
        weapon("revolver", 5, 11, ammo=0, rotation=10),
    ]
    return level("a03_banc", rows, (4, 6.5), actors, weapons, exit_zone={"x": 24, "y": 12, "width": 1, "height": 1})


def doors():
    # Two doors with somebody standing just behind each: run into the door to slam it into them.
    rows = room(26, 9)
    for x, symbol in ((8, "D"), (17, "M")):
        for y in range(1, 8):
            put(rows, x, y, "#")
        put(rows, x, 4, symbol)
    actors = [actor("derriere_bois", "thug", 8.65, 4), actor("derriere_metal", "guard", 17.65, 4), actor("fond", "thug", 22, 2)]
    symbols = {"D": {"tile": "floor_wood", "door": "door_wood"}, "M": {"tile": "floor_wood", "door": "door_metal"}}
    return level("a03_porte", rows, (3, 4), actors, [weapon("a03_baton", 3, 6)], doors=symbols,
                 exit_zone={"x": 24, "y": 7, "width": 1, "height": 1})


def duel():
    # Nothing to pick up: the player's fists floor a target conscious, then finishing it off is a struggle
    # with the player attacking (stomp from the side or head bash astride: B chooses).
    rows = room(18, 11)
    actors = [actor("premier", "thug", 9, 5), actor("second", "thug", 13, 3), actor("troisieme", "guard", 13, 7)]
    return level("a03_duel", rows, (4, 5), actors, exit_zone={"x": 16, "y": 9, "width": 1, "height": 1})


def attacker():
    # One unarmed enemy that comes at the player: it punches, the player falls conscious, it finishes off.
    rows = room(18, 11)
    actors = [actor("agresseur", "thug", 13, 5, behavior="guard")]
    return level("a03_agresseur", rows, (4, 5), actors, [weapon("pipe", 3, 8), weapon("pistol", 3, 2, ammo=0)],
                 exit_zone={"x": 16, "y": 9, "width": 1, "height": 1})


def group():
    # Two unarmed enemies: only one holds, the other one can still act; whoever hits the attacker frees the victim.
    rows = room(22, 13)
    actors = [actor("premier", "thug", 14, 4, behavior="guard"), actor("second", "thug", 15, 8, behavior="guard")]
    return level("a03_groupe", rows, (5, 6), actors, [weapon("pipe", 4, 9), weapon("pistol", 4, 3)],
                 exit_zone={"x": 20, "y": 11, "width": 1, "height": 1})


def dog():
    # A dog: its bite on a floored player is filed as a lateral hold. Its leap still kills a standing player.
    rows = room(18, 11, fill=":")
    actors = [actor("chien", "dog", 13, 5, behavior="guard", weapon=None)]
    return level("a03_chien", rows, (4, 5), actors, [weapon("pipe", 3, 8)], exit_zone={"x": 16, "y": 9, "width": 1, "height": 1})


if __name__ == "__main__":
    for build in (bench, doors, duel, attacker, group, dog):
        save(build())
