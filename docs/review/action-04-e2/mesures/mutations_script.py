"""ACTION-04/E2 mutations (docs/review/action-04-e2): applies each mutation to the E2 branch, rebuilds, runs the WHOLE test
suite, restores. Usage: python3 mutations_script.py [M01 M02 ...]  (log in /tmp/mutA4E2/log.txt)."""
import subprocess, sys, os, re
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
D = 'src/TopDown.Desktop/DifficultySelection.cs'
U = 'src/TopDown.Desktop/UserSettings.cs'
P = 'src/TopDown.Desktop/Screens/PlayScreen.cs'
MS = 'src/TopDown.Desktop/Screens/MenuScreen.cs'
NULL_BRANCH = "            Active = null;\n            Source = \"none\";\n"
SAVE = "        settings.Difficulty[profileId] = Active.Name;\n"
M = [
# persistence per profile
("the choice is saved for every profile at once (global)", [(D, SAVE, "        settings.Difficulty[\"*\"] = Active.Name;\n"),
    (D, "settings.Difficulty.TryGetValue(profileId, out string? saved)", "settings.Difficulty.TryGetValue(\"*\", out string? saved)")]),
("the choice of the game is not saved", [(D, SAVE, "")]),
("the old settings file with \"difficulty\": null is not repaired", [(U, "set => Difficulty = value is null ? new Dictionary<string, string>(StringComparer.Ordinal) : ", "set => Difficulty = value is null ? null! : ")]),
("an empty choice is still written to the settings file", [(U, "get => Difficulty.Count == 0 ? null : Difficulty;", "get => Difficulty;")]),
# default
("the default is the first level of the catalog, not Normal", [(D, "        Active = catalog.Normal;\n        Source = \"default\";", "        Active = catalog.Levels[catalog.Names.First()];\n        Source = \"default\";")]),
# command line
("--difficulty overwrites the saved choice", [(D, "            Active = Pick(catalog, asked, $\"--difficulty {asked}\", \"command line\");\n", "            Active = Pick(catalog, asked, $\"--difficulty {asked}\", \"command line\");\n            settings.Difficulty[profileId] = Active.Name;\n")]),
("--difficulty is ignored (the saved choice wins)", [(D, "        if (CommandLine is { } asked)\n", "        if (CommandLine is { } asked && string.Empty.Length > 0)\n")]),
("a choice in the game keeps the command line in force", [(D, "        CommandLine = null;\n        Warning = null;\n        Source = \"choice\";", "        Warning = null;\n        Source = \"choice\";")]),
("the name of --difficulty is read as typed (case, spaces)", [(D, "catalog.Level(name.Trim().ToLowerInvariant())", "catalog.Level(name)")]),
# fallback
("an unavailable level falls back silently", [(D, "        _warn($\"The {what} is not available", "        if (string.Empty.Length > 0) _warn($\"The {what} is not available")]),
("an unavailable level falls back to the first level, not Normal", [(D, "        Source = \"fallback\";\n        _warn", "        Source = \"fallback\";\n        if (catalog.Names.First() is { } first) return catalog.Levels[first];\n        _warn")]),
("the fallback erases the saved choice", [(D, "            Active = Pick(catalog, saved, $\"saved difficulty '{saved}' of profile '{profileId}'\", \"saved\");\n", "            Active = Pick(catalog, saved, $\"saved difficulty '{saved}' of profile '{profileId}'\", \"saved\");\n            if (Warning is not null) settings.Difficulty.Remove(profileId);\n")]),
("the warning stays after a choice", [(D, "        CommandLine = null;\n        Warning = null;\n", "        CommandLine = null;\n")]),
# opt-in
("the setting is offered without a catalog", [(D, "    public bool Offered => Catalog is not null;", "    public bool Offered => true;")]),
("a profile without catalog clears its saved choice", [(D, NULL_BRANCH, NULL_BRANCH + "            settings.Difficulty.Remove(profileId);\n")]),
("a profile without catalog gets Normal anyway", [(D, NULL_BRANCH, "            Active = DifficultyLevel.Neutral;\n            Source = \"none\";\n")]),
("a single level is still 'chosen' and saved", [(D, "        if (names.Count < 2) return false;\n", "")]),
# order
("the choice always goes forward", [(D, "(current + Math.Sign(step))", "(current + 1)")]),
# next level, restart
("worlds are created with the level of the definitions, not the one captured", [(D, "        definitions.Difficulty = difficulty;\n", "")]),
("the chosen level stays in the shared definitions after a world is created", [(D, "            definitions.Difficulty = loaded;\n", "")]),
("a restart takes the choice made meanwhile (play screen reads it live)", [(P, "seed: _attempt * 7919, _modifier, _difficulty);", "seed: _attempt * 7919, _modifier, Host.Difficulty.Active);")]),
# R1 (counter-review of fe7cc26): menu screen, not testable without a graphics device (expected survivors, guide steps 2 and 8)
("R1-01: the menu plays its generic sounds on the difficulty line", [(MS, "            if (!item.OwnSounds) Session.Audio.Play(Session.Content.Game.Sounds.UiSelect", "            if (true) Session.Audio.Play(Session.Content.Game.Sounds.UiSelect")]),
("R1-02: the warning goes back under the list (where the hints of the items are)", [(MS, "    private static Vector2 WarningPosition(Rectangle screen) => new(screen.Width * 0.5f, screen.Height * 0.30f);", "    private Vector2 WarningPosition(Rectangle screen) => new(screen.Width * 0.5f, ItemArea(_items.Count - 1).Bottom + 24f * Session.Ui.Scale);")]),
]

only = set(sys.argv[1:])
os.makedirs('/tmp/mutA4E2', exist_ok=True)
out = open('/tmp/mutA4E2/log.txt', 'a')
for i, (desc, edits) in enumerate(M, 1):
    mid = f"M{i:02d}"
    if only and mid not in only: continue
    saved, ok = {}, True
    for f, old, new in edits:
        p = os.path.join(R, f)
        saved.setdefault(p, open(p).read())
        cur = open(p).read()
        if cur.count(old) != 1:
            ok = False; print(mid, "NOT UNIQUE", f, cur.count(old)); break
        open(p, 'w').write(cur.replace(old, new))
    try:
        if not ok:
            out.write(f"{mid}  N/A  {desc}\n"); continue
        b = subprocess.run("dotnet build tests/TopDown.Tests -c Release 2>&1 | tail -3", shell=True, cwd=R, capture_output=True, text=True).stdout
        if " 0 Error(s)" not in b:
            out.write(f"{mid}  COMPILE  {desc}\n{b}\n"); print(mid, "compile"); continue
        t = subprocess.run("dotnet test tests/TopDown.Tests -c Release --no-build 2>&1", shell=True, cwd=R, capture_output=True, text=True).stdout
        fails = sorted(set(re.findall(r"^\s+Failed (\S+)", t, re.M)))
        s = [l for l in t.splitlines() if "Passed!" in l or "Failed!" in l]
        summ = s[-1].strip() if s else "?"
        status = "KILLED" if fails else "SURVIVED"
        out.write(f"{mid}  {status}  {desc}\n    {', '.join(sorted(set(f for f, _, _ in edits)))}\n    {summ}\n")
        for f in fails[:6]: out.write(f"    - {f.replace('TopDown.Tests.', '')}\n")
        if len(fails) > 6: out.write(f"    ... and {len(fails) - 6} more\n")
        out.flush(); print(mid, status, len(fails), flush=True)
    finally:
        for p, s in saved.items(): open(p, 'w').write(s)
