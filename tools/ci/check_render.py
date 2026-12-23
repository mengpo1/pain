#!/usr/bin/env python3
"""INTEGRATION-01/E1 (mengpo1/pain#48), T7: checks a REAL frame of the combined scene, rendered under Xvfb.

The frame must be taken with the view widened by D (zoom not a whole number, "sharp" mode) while the image trembles
(drawn off screen first, then put down shifted): the case that gave a black screen before the fix S1. The game writes
what the frame was taken of to its log ("Screenshot state: ..."); this script checks that line, then the picture:

  - not black: mean brightness and share of lit pixels;
  - content: the wooden floor of the scene fills a good part of the picture;
  - HUD: the status banners at the top (light text) and the struggle gauge (saturated pink and red) are drawn.

Negative witness: --self-test takes the same real frame and makes it fail on purpose (blackened, HUD wiped, a log
without tremor) and checks that every one of those is rejected, so that a check that passes everything cannot go
unnoticed. Standard library only (PNG decoded with zlib).

--view-at-rest (ACTION-04/E3a, Easy: the gunman of the scene stands beyond the reach D admits): the same picture and the
same struggle, but the view must NOT be widened.

Usage: check_render.py FRAME.png LOG.txt [--self-test | --view-at-rest]
"""
import struct
import sys
import zlib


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
    """The frame must show D widened (zoom not whole, sharp) during a struggle, drawn off screen (tremor)."""
    line = next((l for l in log.splitlines() if "Screenshot state:" in l), None)
    if line is None:
        return ["log: no 'Screenshot state' line"]
    errors = []
    if "drawn off screen: yes" not in line:
        errors.append("log: the frame was not drawn off screen (no tremor)")
    if "struggle yes" not in line:
        errors.append("log: no struggle on the frame")
    if at_rest:
        if "threat scale 1.000;" not in line:
            errors.append("log: the view is widened, expected at rest")
        return errors
    if " sharp" not in line:
        errors.append("log: pixel zoom mode is not 'sharp'")
    try:
        zoom = float(line.split("zoom x", 1)[1].split()[0])
        if abs(zoom - round(zoom)) < 0.01:
            errors.append(f"log: zoom x{zoom} is a whole number, not the widened view of D")
    except (IndexError, ValueError):
        errors.append("log: no zoom")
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


def main(argv):
    if len(argv) < 3:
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

    # Negative witness: the same frame, broken three ways, must be rejected each time.
    black = [[(0, 0, 0)] * width for _ in range(height)]
    no_hud = [list(row) for row in rows]
    for y in range(height):
        if y < height // 18 or y >= height // 2:
            no_hud[y] = [(150, 95, 55)] * width  # floor-coloured: only the HUD is gone
    still = log.replace("drawn off screen: yes", "drawn off screen: no")
    whole = log.replace("zoom x", "zoom x2.000 was x", 1)
    cases = [
        ("black frame (what S1 reverted gives)", check_picture(width, height, black)[0], "black"),
        ("frame without HUD", check_picture(width, height, no_hud)[0], "banner"),
        ("log without tremor", check_log(still), "off screen"),
        ("log at a whole zoom", check_log(whole), "whole number"),
    ]
    failed = False
    for name, case_errors, reason in cases:
        rejected = any(reason in e for e in case_errors)
        print(f"witness {name}: {'rejected' if rejected else 'ACCEPTED'} {case_errors}")
        failed |= not rejected
    if failed:
        print("FAIL the check accepts a broken frame")
        return 1
    print("OK: every broken frame is rejected.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
