#!/usr/bin/env python3
"""INTEGRATION-01/E1 (mengpo1/pain#48), T1 to T3 on the CI machine itself.

The trace references in tests/TopDown.Tests/Snapshots/integration_traces.json were written on the source heads on one
machine. A run of 30 s on the floor scenes is chaotic enough that another machine can give other fingerprints for the
same code (measured on the GitHub runners: 15 floor entries differ, the same on Linux, Windows and macOS). So that T1 to
T3 still compare the integration with its heads AT EQUAL MACHINE, this script builds each source head on the runner,
runs the very same test file there (PAIN_TRACE_WRITE) and writes the references it gives; the test suite then reads
them (PAIN_TRACE_REFERENCES) in place of the versioned file. It also prints how they differ from the versioned file.

Usage: trace_references.py OUT.json   (from the repository root; needs git and dotnet)
"""
import json, os, subprocess, sys, tempfile

HEADS = [
    ("bdfffd0593d6b52e19259ca2750d394ad36bf53e", ("profile_", "scenario/")),
    ("e66f6860eecd91c3732ec3388356d811ec73dbc0", ("pack_camera/",)),
    ("8460f8bf74685178034dfee0f57dde7e08a58aef", ("pack_floor_",)),
]
TEST = os.path.join("tests", "TopDown.Tests", "IntegrationTraceTests.cs")
SNAPSHOT = os.path.join("tests", "TopDown.Tests", "Snapshots", "integration_traces.json")


def run(cmd, **kw):
    print("+ " + " ".join(cmd), flush=True)
    subprocess.run(cmd, check=True, **kw)


def main(out):
    root = os.getcwd()
    work = tempfile.mkdtemp(prefix="pain-traces-")
    references = {}
    for sha, prefixes in HEADS:
        run(["git", "fetch", "--no-tags", "--depth=1", "origin", sha])
        tree = os.path.join(work, sha[:7])
        run(["git", "worktree", "add", "--detach", tree, sha])
        with open(os.path.join(root, TEST), "rb") as src, open(os.path.join(tree, TEST), "wb") as dst:
            dst.write(src.read())
        written = os.path.join(work, sha[:7] + ".json")
        env = dict(os.environ, PAIN_TRACE_WRITE=written)
        run(["dotnet", "test", os.path.join(tree, "tests", "TopDown.Tests"), "-c", "Release",
             "--filter", "FullyQualifiedName~IntegrationTraceTests.Write_the_references_when_asked"], env=env)
        with open(written, encoding="utf-8") as f:
            traces = json.load(f)
        kept = {k: v for k, v in traces.items() if k.startswith(prefixes)}
        print(f"{sha[:7]}: {len(kept)} references", flush=True)
        references.update(kept)
        run(["git", "worktree", "remove", "--force", tree])

    with open(os.path.join(root, SNAPSHOT), encoding="utf-8") as f:
        versioned = {k: v for k, v in json.load(f).items() if not k.startswith("_")}
    differ = sorted(k for k in versioned if references.get(k) != versioned[k])
    missing = sorted(k for k in versioned if k not in references)
    print(f"References of this machine: {len(references)}; versioned: {len(versioned)}; different here: {len(differ)}; missing: {len(missing)}")
    for k in differ:
        print(f"  {k}: versioned {versioned[k]}, this machine {references.get(k)}")
    if missing:
        print("FAIL some versioned references were not produced by the heads")
        return 1
    # Keep the expected changes of LEVEL-04 (they are not traces of a head).
    with open(os.path.join(root, SNAPSHOT), encoding="utf-8") as f:
        meta = {k: v for k, v in json.load(f).items() if k.startswith("_")}
    meta["_source"] = "this machine, from the source heads (tools/ci/trace_references.py)"
    with open(out, "w", encoding="utf-8") as f:
        json.dump({**meta, **dict(sorted(references.items()))}, f, indent=2, ensure_ascii=False)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
