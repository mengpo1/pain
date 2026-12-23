#!/usr/bin/env python3
"""INTEGRATION-01/E1 (mengpo1/pain#48), T7: checks a REAL frame of the combined scene, rendered under Xvfb.

The frame must be taken with the view widened by D (zoom not a whole number, "sharp" mode) while the image trembles
(drawn off screen first, then put down shifted): the case that gave a black screen before the fix S1. The game writes
what the frame was taken of to its log ("Screenshot state: ..."); this script checks that line, then the picture:

  - state (#52): the level is i01_combinee, in a struggle, drawn off screen, and D itself widens the view (threat scale
    above 1). A zoom that is not whole is not enough: the framing of the variants B and C gives one too, at scale 1;
  - not black: mean brightness and share of lit pixels;
  - content: the wooden floor of the scene fills a good part of the picture;
  - HUD: the status banners at the top (light text) and the struggle gauge (saturated pink and red) are drawn.

Negative witness: --self-test takes the same real frame and its log and breaks one thing at a time, one witness per
check; each must be rejected for that reason and no other, so that a check that passes everything cannot go unnoticed.
Standard library only (PNG decoded with zlib).

--view-at-rest (ACTION-04/E3a, Easy: the gunman of the scene stands beyond the reach D admits): the same picture and the
same struggle, but the view must NOT be widened, by D or by another framing.

Usage: check_render.py FRAME.png LOG.txt [--self-test] [--view-at-rest]
"""
import re
import struct
import sys
import zlib

LEVEL = "i01_combinee"
OPTIONS = {"--self-test", "--view-at-rest"}


def read_png(path):
    with open(path, "rb") as f:
        data = f.read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{path}: not a PNG")
    pos, chunks, width = 8, [], 0
    while pos < len(data):
        length, kind = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if kind == b"IHDR":
            width, height, depth, color, _, _, interlace = struct.unpack(">IIBBBBB", body)
            if depth != 8 or color not in (2, 6) or interlace:
                raise ValueError(f"{path}: unsupported PNG (depth {depth}, color {color}, interlace {interlace})")
            channels = 4 if color == 6 else 3
        elif kind == b"IDAT":
            chunks.append(body)
        elif kind == b"IEND":
            break
    raw = zlib.decompress(b"".join(chunks))
    stride = width * channels
    rows, previous, at = [], bytearray(stride), 0
    for _ in range(height):
        kind, line = raw[at], bytearray(raw[at + 1:at + 1 + stride])
        at += 1 + stride
        for i in range(stride):
            a = line[i - channels] if i >= channels else 0
            b = previous[i]
            c = previous[i - channels] if i >= channels else 0
            if kind == 1:
                line[i] = (line[i] + a) & 255
            elif kind == 2:
                line[i] = (line[i] + b) & 255
            elif kind == 3:
                line[i] = (line[i] + ((a + b) >> 1)) & 255
            elif kind == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append([tuple(line[x * channels:x * channels + 3]) for x in range(width)])
        previous = line
    return width, height, rows


def luminance(p):
    return 0.2126 * p[0] + 0.7152 * p[1] + 0.0722 * p[2]


def is_wood(p):
    r, g, b = p
    return r > 90 and r > g > b and r - b > 45


def is_text(p):
    return min(p) > 150 and max(p) - min(p) < 50


def is_gauge(p):
    r, g, b = p
    return r > 140 and g < 90 and r - g > 80


def check_log(log, at_rest=False):
    """The frame must show the combined scene during a struggle, drawn off screen (tremor), and D widened (or at rest)."""
    line = next((l for l in log.splitlines() if "Screenshot state:" in l), None)
    if line is None:
        return ["log: no 'Screenshot state' line"]
    errors = []
    if f"level {LEVEL};" not in line:
        errors.append(f"log: the level is not {LEVEL}")
    if "drawn off screen: yes" not in line:
        errors.append("log: the frame was not drawn off screen (no tremor)")
    if "struggle yes" not in line:
        errors.append("log: no struggle on the frame")
    view = re.search(r"zoom x(\d+\.\d+) (\w+); threat scale (\d+\.\d+);", line)
    if view is None:
        return errors + ["log: no zoom or no threat scale"]
    zoom, mode, scale = float(view[1]), view[2], float(view[3])
    whole = abs(zoom - round(zoom)) < 0.01
    if at_rest:
        if scale != 1:
            errors.append(f"log: threat scale {scale}, D widens the view, expected at rest")
        if not whole or mode != "integer":
            errors.append(f"log: zoom x{zoom} {mode}, the view is not at rest")
        return errors
    if scale <= 1:
        errors.append(f"log: threat scale {scale}, D does not widen the view")
    if mode != "sharp":
        errors.append("log: pixel zoom mode is not 'sharp'")
    if whole:
        errors.append(f"log: zoom x{zoom} is a whole number, not the widened view of D")
    return errors


def check_picture(width, height, rows):
    errors = []
    pixels = [p for row in rows[::2] for p in row[::2]]
    mean = sum(luminance(p) for p in pixels) / len(pixels)
    lit = sum(1 for p in pixels if luminance(p) > 40) / len(pixels)
    wood = sum(1 for p in pixels if is_wood(p)) / len(pixels)
    banner = sum(1 for row in rows[: height // 18] for p in row[width // 6: 5 * width // 6] if is_text(p))
    gauge = sum(1 for row in rows[height // 2:] for p in row if is_gauge(p))
    measures = f"mean {mean:.1f}, lit {lit:.2f}, wood {wood:.2f}, banner text px {banner}, gauge px {gauge}"
    if mean < 25 or lit < 0.30:
        errors.append(f"picture: black or nearly ({measures})")
    if wood < 0.20:
        errors.append(f"picture: the floor of the scene is missing ({measures})")
    if banner < 150:
        errors.append(f"picture: no status banner at the top ({measures})")
    if gauge < 400:
        errors.append(f"picture: no struggle gauge ({measures})")
    return errors, measures


def witnesses(width, height, rows, log, at_rest):
    """The same frame or log with one thing broken: (name, errors found, the reason expected)."""
    def picture(change):
        return check_picture(width, height, [[change(x, y, p) for x, p in enumerate(row)] for y, row in enumerate(rows)])[0]

    def state(pattern, value):
        broken, count = re.subn(pattern, value, log)
        return check_log(broken, at_rest) if count else ["witness: nothing to break in the log"]

    grey = (60, 60, 60)  # lit, but neither floor, nor text, nor gauge
    yield "black frame (what S1 reverted gives)", picture(lambda x, y, p: (0, 0, 0)), "black"
    yield "frame without its floor", picture(lambda x, y, p: grey if is_wood(p) else p), "floor"
    yield "frame without banners", picture(lambda x, y, p: grey if y < height // 18 and is_text(p) else p), "banner"
    yield "frame without gauge", picture(lambda x, y, p: grey if y >= height // 2 and is_gauge(p) else p), "gauge"
    yield "log of another level", state(rf"level {LEVEL};", "level a03_agresseur;"), "level"
    yield "log without tremor", state("drawn off screen: yes", "drawn off screen: no"), "off screen"
    yield "log without struggle", state("struggle yes", "struggle no"), "struggle"
    if at_rest:
        yield "log with D widened", state(r"threat scale [\d.]+", "threat scale 1.310"), "D widens"
        yield "log at another framing's zoom", state(r"zoom x[\d.]+", "zoom x1.171"), "not at rest"
        yield "log in 'sharp' mode", state(r"(zoom x[\d.]+) \w+", r"\1 sharp"), "not at rest"
    else:
        yield "log of another framing (variants B and C)", state(r"threat scale [\d.]+", "threat scale 1.000"), "D does not widen"
        yield "log at a whole zoom", state(r"zoom x[\d.]+", "zoom x2.000"), "whole number"
        yield "log in 'integer' mode", state(r"(zoom x[\d.]+) \w+", r"\1 integer"), "'sharp'"


def main(argv):
    if len(argv) < 3 or not set(argv[3:]) <= OPTIONS:
        print(__doc__)
        return 2
    width, height, rows = read_png(argv[1])
    with open(argv[2], encoding="utf-8", errors="replace") as f:
        log = f.read()
    at_rest = "--view-at-rest" in argv
    errors = check_log(log, at_rest)
    picture_errors, measures = check_picture(width, height, rows)
    errors += picture_errors
    print(f"{argv[1]}: {width}x{height}, {measures}")
    for e in errors:
        print("FAIL " + e)
    if errors:
        return 1
    print(f"OK: real frame, {'view at rest' if at_rest else 'D widened'}, drawn off screen during a struggle, content and HUD present.")
    if "--self-test" not in argv:
        return 0

    failed = False
    for name, case_errors, reason in witnesses(width, height, rows, log, at_rest):
        # A black frame has nothing left: it fails every check of the picture. The others break one thing only.
        rejected = any(reason in e for e in case_errors) and (len(case_errors) == 1 or reason == "black")
        print(f"witness {name}: {'rejected' if rejected else 'NOT REJECTED AS EXPECTED'} {case_errors}")
        failed |= not rejected
    if failed:
        print("FAIL a broken frame is accepted, or rejected for another reason")
        return 1
    print("OK: every broken frame is rejected.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
