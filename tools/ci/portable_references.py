#!/usr/bin/env python3
"""Anomaly #50: writes the portable trace references, from the historical source heads and never from the current code.

The simulation used the float functions of the system's maths library (atan2f above all), whose last bit changes from one
machine to the next. The current code goes through the double functions rounded to float (Geo.ToAngle, Geo.Sin...). This
script gives each source head that single change, runs there the very same test files, and writes:
  portable_integration_traces.json  heads bdfffd0, e66f686, 8460f8b (INTEGRATION-01/E1, T1 to T3)
  portable_action04_identity.json   base fb9ce69 (ACTION-04/E1, T1)
  portable_action04_exact.json      the same runs, to the bit (position, facing, speed and health of everyone, every step)
The files are the same whatever the machine: --check compares them with the versioned ones instead of writing. The older
references (integration_traces.json, action04_identity.json) are kept as they were.

Usage: portable_references.py [--check]   (from the repository root; needs git and dotnet)
"""
import json, os, pathlib, re, subprocess, sys, tempfile

SNAPSHOTS = os.path.join("tests", "TopDown.Tests", "Snapshots")
HEADS = [
    # commit, test class, variable that asks it to write, prefixes kept (None: all), older snapshot giving the notes, file written
    ("bdfffd0593d6b52e19259ca2750d394ad36bf53e", "IntegrationTraceTests", "PAIN_TRACE_WRITE", ("profile_", "scenario/"), "integration_traces.json"),
    ("e66f6860eecd91c3732ec3388356d811ec73dbc0", "IntegrationTraceTests", "PAIN_TRACE_WRITE", ("pack_camera/",), "integration_traces.json"),
    ("8460f8bf74685178034dfee0f57dde7e08a58aef", "IntegrationTraceTests", "PAIN_TRACE_WRITE", ("pack_floor_",), "integration_traces.json"),
    ("fb9ce69366c49e399719b8387185b2f68619407b", "Action04IdentityTraceTests", "PAIN_A04_WRITE", None, "action04_identity.json"),
]
NOTE = "Anomaly #50: written by tools/ci/portable_references.py on the source heads, given the portable functions only. Same values on every machine."


def run(cmd, **kw):
    print("+ " + " ".join(cmd), flush=True)
    subprocess.run(cmd, check=True, **kw)


def make_portable(tree):
    """The change of anomaly #50, in the simulation of an older head."""
    calls = 0
    core = pathlib.Path(tree, "src", "TopDown.Core")
    for path in core.rglob("*.cs"):
        if "Presentation" in path.relative_to(core).parts:
            continue
        text = path.read_bytes().decode("utf-8")
        new, n = re.subn(r"\bMathF\.(Atan2|Sin|Cos|Asin|Exp)\(", r"(float)Math.\1(", text)
        if n:
            path.write_bytes(new.encode("utf-8"))
            calls += n
    print(f"{calls} calls made portable", flush=True)


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def main(check):
    root = os.getcwd()
    # realpath: on macOS the temporary folder is reached through a link, which breaks the package references.
    work = os.path.realpath(tempfile.mkdtemp(prefix="pain-portable-"))
    written = {}
    for sha, test, variable, prefixes, older in HEADS:
        if subprocess.run(["git", "cat-file", "-e", sha + "^{commit}"], stderr=subprocess.DEVNULL).returncode:
            run(["git", "fetch", "--no-tags", "origin", sha])
        tree = os.path.join(work, sha[:7])
        run(["git", "worktree", "add", "--detach", tree, sha])
        try:
            source = os.path.join("tests", "TopDown.Tests", test + ".cs")
            with open(os.path.join(root, source), "rb") as src, open(os.path.join(tree, source), "wb") as dst:
                dst.write(src.read())
            make_portable(tree)
            out = os.path.join(work, sha[:7] + ".json")
            run(["dotnet", "test", os.path.join(tree, "tests", "TopDown.Tests"), "-c", "Release",
                 "--filter", f"FullyQualifiedName~{test}.Write_the_references_when_asked"], env=dict(os.environ, **{variable: out}))
        finally:
            run(["git", "worktree", "remove", "--force", tree])
        traces = {k: v for k, v in load(out).items() if prefixes is None or k.startswith(prefixes)}
        meta = {k: v for k, v in load(os.path.join(root, SNAPSHOTS, older)).items() if k == "_level04"}
        written.setdefault("portable_" + older, {"_about": NOTE, **meta}).update(traces)
        if os.path.exists(out + ".exact"):
            written["portable_action04_exact.json"] = {"_about": NOTE, **load(out + ".exact")}

    failed = False
    for name, now in written.items():
        path = os.path.join(root, SNAPSHOTS, name)
        now = {**{k: v for k, v in now.items() if k.startswith("_")}, **dict(sorted((k, v) for k, v in now.items() if not k.startswith("_")))}
        if check:
            versioned = load(path)
            differ = sorted(k for k in versioned.keys() | now.keys() if versioned.get(k) != now.get(k))
            failed |= bool(differ)
            print(f"{name}: {len(now)} entries, {len(differ)} differ from the versioned file")
            for k in differ:
                print(f"  {k}: versioned {versioned.get(k)}, here {now.get(k)}")
        else:
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                json.dump(now, f, indent=1, ensure_ascii=False)
                f.write("\n")
            print(f"{name}: {len(now)} entries written")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main("--check" in sys.argv[1:]))
