"""Diagnostic only (anomaly #50): routes the trigonometric calls of TopDown.Core through ProbeMath in THIS checkout (never committed)."""
import pathlib, re, shutil
core = pathlib.Path("src/TopDown.Core")
here = pathlib.Path(__file__).parent
n = 0
for f in core.rglob("*.cs"):
    if "obj" in f.parts or "bin" in f.parts: continue
    raw = f.read_bytes().decode("utf-8")
    new, k = re.subn(r"\bMathF\.(Atan2|Sin|Cos|Exp|Asin)\(", r"TopDown.Core.Geometry.ProbeMath.\1(", raw)
    if k: f.write_bytes(new.encode("utf-8")); n += k
pose = core / "World" / "ExecutionPose.cs"
text = pose.read_bytes().decode("utf-8")
old = "return Vector2.Dot(executioner.Position - victim.Position, right) < 0f ? -1 : 1;"
assert old in text
pose.write_bytes(text.replace(old, "return ProbeMath.Side(Vector2.Dot(executioner.Position - victim.Position, right));").encode("utf-8"))
shutil.copy(here / "ProbeMath.cs", core / "Geometry" / "ProbeMath.cs")
print("instrumented calls:", n)
