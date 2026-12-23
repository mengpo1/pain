#!/usr/bin/env python3
"""ACTION-04/E3a, R1: mutations of the four perception levers against the test of the four scenes.

Run on a COPY of the repository: python3 mutations_r1.py <copy>. Each mutation is undone before the next one.
Expected: every line "killed"."""
import json
import pathlib
import subprocess
import sys

root = pathlib.Path(sys.argv[1]).resolve()
brain = "src/TopDown.Core/Ai/EnemyBrain.cs"
world = "src/TopDown.Core/World/GameWorld.cs"
scenes = "tools/Prototypes/action04/levels/"


def edit(old, new):
    def apply(text):
        assert text.count(old) == 1, (old, text.count(old))
        return text.replace(old, new)
    return apply


def crates_away(text):
    scene = json.loads(text)
    scene["props"] = []
    return json.dumps(scene)


def ally_closer(text):
    scene = json.loads(text)
    ally = next(a for a in scene["actors"] if a["id"] == "allie_165")
    ally["position"][0] -= 1
    ally["patrol"] = [ally["position"]]
    return json.dumps(scene)


mutations = [
    ("N1 sight range ignores the level", brain, edit("Tuned(DifficultyKeys.VisionRange, _ai.VisionRange * _world.Modifier.EnemyVision)", "_ai.VisionRange * _world.Modifier.EnemyVision")),
    ("N2 field of view ignores the level", brain, edit("Geo.DegToRad(Tuned(DifficultyKeys.VisionAngle, _ai.VisionAngleDegrees))", "Geo.DegToRad(_ai.VisionAngleDegrees)")),
    ("N3 shared alert ignores the level", brain, edit("Tuned(DifficultyKeys.AlertAllies, _ai.AlertAlliesRadius)", "_ai.AlertAlliesRadius")),
    ("N4 hearing ignores the level", world, edit("noise.Radius * hearing;", "noise.Radius * actor.Definition.Ai.HearingMultiplier;")),
    ("N5 hearing reads the shared alert", world, edit("DifficultyKeys.Hearing,", "DifficultyKeys.AlertAllies,")),
    ("N6 those who are told tell others", brain, edit("BecomeAlerted(target, shareAlert: false)", "BecomeAlerted(target, shareAlert: true)")),
    ("N7 no crates around the player", scenes + "a04_portee.json", crates_away),
    ("N8 the farthest ally one tile closer", scenes + "a04_alerte.json", ally_closer),
]

survivors = 0
for name, file, change in mutations:
    path = root / file
    original = path.read_text(encoding="utf-8")
    try:
        path.write_text(change(original), encoding="utf-8")
        build = subprocess.run(["dotnet", "build", "tests/TopDown.Tests", "-c", "Release", "-v", "q"], cwd=root, capture_output=True, text=True)
        if build.returncode != 0:
            print(f"{name}: DOES NOT BUILD", flush=True)
            survivors += 1
            continue
        test = subprocess.run(["dotnet", "test", "tests/TopDown.Tests", "-c", "Release", "--no-build", "--filter", "Each_perception_scene"], cwd=root, capture_output=True, text=True)
        ran = "Failed:" in test.stdout
        killed = ran and test.returncode != 0
        survivors += not killed
        print(f"{name}: {'killed' if killed else 'SURVIVED' if ran else 'NO TEST RAN'}", flush=True)
    finally:
        path.write_text(original, encoding="utf-8")

print(f"{len(mutations) - survivors}/{len(mutations)} killed")
sys.exit(survivors != 0)
