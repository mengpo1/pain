import json, sys
from PIL import Image, ImageDraw, ImageFont
S = sys.argv[1]
def font(size, bold=False):
    for p in ["/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf" if bold else "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"]:
        try: return ImageFont.truetype(p, size)
        except OSError: pass
    return ImageFont.load_default()
LABELS = {  # first prop of the pocket -> label (Action numbering, used in the report)
    (4,): "P1", (6, 7): "P2", (8,): "P3", (15,): "P4", (9, 10, 11): "P5", (16, 17): "P6",
    (18,): "P7", (21,): "P8", (22,): "P9", (24,): "P10", (32, 33): "S1",
}
PLACE = {"P1": (392, 40), "P2": (660, 112), "P3": (795, 112), "P4": (1136, 112), "P5": (672, 300), "P6": (1166, 240),
         "P7": (955, 300), "P8": (128, 362), "P9": (392, 362), "P10": (572, 420), "P11": (1160, 546), "P12": (1100, 700), "S1": (770, 516)}
def label(p, spots):
    key = tuple(p["props"])
    if key in LABELS: return LABELS[key]
    if key == (34, 36):  # office corner or street corner, split by the wall row 18
        return "P11" if spots[0]["y"] < 592 else "P12"
    if key == (34,): return "P11"
    if key == (36,): return "P12"
    return "?"
def draw(dump, scale, title, out=None, labels=True):
    d = json.load(open(dump))
    W, H = d["width"] * 32, d["height"] * 32
    pad_top = int(34 * max(scale, 0.6))
    img = Image.new("RGB", (int(W * scale), int(H * scale) + pad_top), "white")
    g = ImageDraw.Draw(img, "RGBA")
    T = lambda x, y: (x * scale, y * scale + pad_top)
    R = lambda x, y, w, h: [T(x, y), T(x + w, y + h)]
    for x in range(d["width"]):
        for y in range(d["height"]):
            g.rectangle(R(x * 32, y * 32, 32, 32), fill=(238, 238, 234), outline=(225, 225, 220))
    walls = set()
    for l, t, w, h in d["solids"]:
        for tx in range(int(l // 32), int((l + w - 0.01) // 32) + 1):
            for ty in range(int(t // 32), int((t + h - 0.01) // 32) + 1): walls.add((tx, ty))
    for x, y in d["blocked"]:
        g.rectangle(R(x * 32, y * 32, 32, 32), fill=(214, 214, 214) if (x, y) in walls else (248, 196, 180))
    for x, y in d["doors"]:
        g.rectangle(R(x * 32, y * 32, 32, 32), fill=(205, 222, 245))
    for l, t, w, h in d["solids"]:
        g.rectangle(R(l, t, w, h), fill=(60, 60, 66))
    fsmall = font(max(9, int(15 * scale)))
    for p in d["props"]:
        l, t, w, h = p["box"]
        g.rectangle(R(l, t, w, h), fill=(150, 112, 70, 200), outline=(90, 62, 30))
        if scale >= 0.9:
            g.text(T(l + w / 2, t + h / 2), str(p["i"]), fill="white", font=fsmall, anchor="mm")
    flab = font(max(11, int(20 * scale)), bold=True)
    for p in d["pockets"]:
        for s in p["spots"]:
            c = (205, 30, 30, 230) if s["exit"] == "none" else (240, 140, 0, 230)
            r = max(1.2, 2.2 * scale)
            x, y = T(s["x"], s["y"])
            g.ellipse([x - r, y - r, x + r, y + r], fill=c)
        if labels:
            lab = label(p, p["spots"])
            lx, ly = PLACE.get(lab, (p["spots"][0]["x"], p["spots"][0]["y"]))
            x, y = T(lx, ly)
            bb = g.textbbox((x, y), lab, font=flab, anchor="mm")
            g.rectangle([bb[0] - 4, bb[1] - 2, bb[2] + 4, bb[3] + 2], fill=(255, 255, 255, 235), outline=(205, 30, 30))
            g.text((x, y), lab, fill=(160, 20, 20), font=flab, anchor="mm")
    g.text((8, pad_top / 2), title, fill="black", font=font(max(12, int(22 * scale)), bold=True), anchor="lm")
    if out: img.save(out)
    return img
a = draw(f"{S}/dump-main/dump-action.json", 1.0, "Action, main 37ac6ce : poches sans sortie pour l'A* (rouge) ou par la porte seulement (orange)", f"{S}/img/carte_poches_action.png")
panels = [
    draw(f"{S}/dump-main/dump-action.json", 0.5, "Action, main : 12 poches", labels=True),
    draw(f"{S}/dump-main/dump-noct_inspired.json", 0.5, "Signal, main : 11 poches", labels=True),
    draw(f"{S}/dump-A/dump-action.json", 0.5, "Action, variante A : 0 poche", labels=True),
    draw(f"{S}/dump-A/dump-noct_inspired.json", 0.5, "Signal, variante A : 1 (classeurs, chemin A* existant)", labels=True),
]
w, h = panels[0].size
grid = Image.new("RGB", (w * 2 + 12, h * 2 + 12), "white")
for i, p in enumerate(panels): grid.paste(p, ((i % 2) * (w + 12), (i // 2) * (h + 12)))
grid.save(f"{S}/img/poches_action_signal_variante.png")
print(a.size, grid.size)
