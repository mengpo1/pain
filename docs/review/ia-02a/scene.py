"""IA-02A manual scenes: a copy of Content and Mods where one level holds only the player and the given actors.

    python3 docs/review/ia-02a/scene.py <repository> <destination> <level file> <player x> <player y> '<actors JSON>'

The level file is relative to the repository (Content/Base/levels/demo.json, Mods/NoctPrototype/levels/installation.json).
Triggers are removed and the objective becomes a far, unreachable zone, so the scene lasts. Positions are in tiles.
Then run the game with --content <destination>/Content --mods <destination>/Mods.
"""
import json
import os
import re
import shutil
import sys

repository, destination, level_file = sys.argv[1], sys.argv[2], sys.argv[3]
px, py = float(sys.argv[4]), float(sys.argv[5])
actors = json.loads(sys.argv[6]) if len(sys.argv) > 6 else []

if os.path.exists(destination):
    shutil.rmtree(destination)
for folder in ("Content", "Mods"):
    shutil.copytree(os.path.join(repository, folder), os.path.join(destination, folder))

path = os.path.join(destination, level_file)
text = open(path, encoding="utf-8").read()
text = re.sub(r"^\s*//.*$", "", text, flags=re.M)          # line comments
text = re.sub(r",(\s*[}\]])", r"\1", text)                  # trailing commas
level = json.loads(text)
level["player"]["position"] = [px, py]
level["actors"] = actors
level["triggers"] = []
level.setdefault("zones", {})["far"] = {"x": 0, "y": 0, "width": 1, "height": 1}
level["objectives"] = [{"type": "reachZone", "zone": "far", "textKey": "objective.eliminateAll"}]
json.dump(level, open(path, "w", encoding="utf-8"), indent=1)
print(f"{path}: player at ({px}, {py}), {len(actors)} actor(s)")
