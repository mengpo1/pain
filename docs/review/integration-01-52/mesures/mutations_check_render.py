"""mengpo1/pain#52: switches off each check of tools/ci/check_render.py in turn and runs its own --self-test on a real frame.
A check whose removal the self-test does not notice has no witness. Usage, from anywhere:
    python3 mutations_check_render.py CHECK_RENDER.py WIDENED.png WIDENED.log REST.png REST.log
The frames are those of the CI step T7 and of the Easy level (see the report, "Reproduire")."""
import contextlib
import io
import re
import sys
from concurrent.futures import ProcessPoolExecutor

CHECK = re.compile(r"^(?P<indent> +)if (?P<test>.+):\n(?= +errors\.append\((?P<message>f?\".*?\"))", re.M)


def run(source, args):
    space = {"__name__": "check_render"}
    exec(compile(source, "check_render", "exec"), space)
    with contextlib.redirect_stdout(io.StringIO()):
        return space["main"](["check_render", *args])


def attempt(job):
    source, frames = job
    return [run(source, frame) for frame in frames]


def main(script, wide_png, wide_log, rest_png, rest_log):
    source = open(script, encoding="utf-8").read()
    frames = [[wide_png, wide_log, "--self-test"], [rest_png, rest_log, "--view-at-rest", "--self-test"]]
    checks = list(CHECK.finditer(source))
    mutants = [source[:m.start("test")] + "False" + source[m.end("test"):] for m in checks]
    with ProcessPoolExecutor(4) as pool:
        base, *results = pool.map(attempt, [(source, frames)] + [(m, frames) for m in mutants])
    print(f"unchanged: exit codes {base} (widened, at rest)")
    seen = 0
    for m, codes in zip(checks, results):
        noticed = codes != base
        seen += noticed
        print(f"{'noticed    ' if noticed else 'NOT NOTICED'} {m['message']}")
    print(f"{seen}/{len(checks)} checks have a witness")


if __name__ == "__main__":
    main(*sys.argv[1:])
