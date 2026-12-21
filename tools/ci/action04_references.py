#!/usr/bin/env python3
"""ACTION-04/E1 (mengpo1/pain#54), T1 on the machine itself: the references of the integrated base.

Builds the base fb9ce69 in a worktree, runs there the very same tests/TopDown.Tests/Action04IdentityTraceTests.cs
(PAIN_A04_WRITE) and writes the fingerprints and random draws it gives. The test suite of E1 then reads them
(PAIN_A04_REFERENCES) instead of the versioned snapshot, so that base, E1 without difficulty.json and E1 with Normal are
compared AT EQUAL MACHINE (open anomaly #50: the 30 s floor runs can give other fingerprints on another machine for the same
code). The versioned snapshot is never rewritten: the script prints how this machine's references differ from it.

Usage: action04_references.py OUT.json   (from the repository root; needs git and dotnet)
"""
import json, os, subprocess, sys, tempfile

BASE = "fb9ce69366c49e399719b8387185b2f68619407b"
TEST = os.path.join("tests", "TopDown.Tests", "Action04IdentityTraceTests.cs")
SNAPSHOT = os.path.join("tests", "TopDown.Tests", "Snapshots", "action04_identity.json")


def run(cmd, **kw):
    print("+ " + " ".join(cmd), flush=True)
    subprocess.run(cmd, check=True, **kw)


def main(out):
    root = os.getcwd()
    # realpath: on macOS the temporary folder is reached through the /var -> /private/var link, and a project restored under
    # one spelling with references under the other loses the transitive package references (Microsoft.Xna of MonoGame).
    work = os.path.realpath(tempfile.mkdtemp(prefix="pain-a04-"))
    run(["git", "fetch", "--no-tags", "--depth=1", "origin", BASE])
    tree = os.path.join(work, "base")
    run(["git", "worktree", "add", "--detach", tree, BASE])
    try:
        with open(os.path.join(root, TEST), "rb") as src, open(os.path.join(tree, TEST), "wb") as dst:
            dst.write(src.read())
        written = os.path.join(work, "base.json")
        env = dict(os.environ, PAIN_A04_WRITE=written)
        run(["dotnet", "test", os.path.join(tree, "tests", "TopDown.Tests"), "-c", "Release",
             "--filter", "FullyQualifiedName~Action04IdentityTraceTests.Write_the_references_when_asked"], env=env)
        with open(written, encoding="utf-8") as f:
            references = json.load(f)
    finally:
        run(["git", "worktree", "remove", "--force", tree])

    with open(os.path.join(root, SNAPSHOT), encoding="utf-8") as f:
        snapshot = json.load(f)
    versioned = {k: v for k, v in snapshot.items() if not k.startswith("_")}
    # Both directions: the keys first (none missing, none extra), then the values (a difference of value is anomaly #50).
    missing = sorted(k for k in versioned if k not in references)
    extra = sorted(k for k in references if k not in versioned)
    differ = sorted(k for k in versioned if k in references and references[k] != versioned[k])
    print(f"References of this machine: {len(references)}; versioned: {len(versioned)}; missing: {len(missing)}; extra: {len(extra)}; different here: {len(differ)}")
    for k in differ:
        print(f"  {k}: versioned {versioned[k]}, this machine {references[k]}")
    if missing or extra:
        for k in missing: print(f"  missing {k}")
        for k in extra: print(f"  extra {k}")
        print("FAIL the base does not produce exactly the versioned set of references")
        return 1
    meta = {k: v for k, v in snapshot.items() if k.startswith("_")}
    meta["_source"] = f"this machine, from the base {BASE[:7]} (tools/ci/action04_references.py)"
    with open(out, "w", encoding="utf-8") as f:
        json.dump({**meta, **dict(sorted(references.items()))}, f, indent=2, ensure_ascii=False)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
