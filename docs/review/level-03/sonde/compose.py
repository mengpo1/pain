import sys
from PIL import Image, ImageDraw, ImageFont
C = sys.argv[1]; out = sys.argv[2]
F = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 18)
names = {"S": "Salle de bains (P10)", "K": "Cuisine (P2, P3, P5) et angles voisins (P1, P7)", "B": "Bar (P4, P6, P7)", "L": "Hall (P8, P9)", "O": "Salle de bains, bureaux, rue (P10, P11, P12)"}
for shot in "KBLOS":
    tiles = []
    for prof, plab in (("action", "Action"), ("signal", "Signal")):
        for ver, vlab in (("main", "main 37ac6ce"), ("A", "variante A (essai hors dépôt)")):
            im = Image.open(f"{C}/png/{shot}-{prof}-{ver}.png").convert("RGB").crop((0, 96, 1280, 720)).resize((640, 312), Image.LANCZOS)
            g = ImageDraw.Draw(im, "RGBA")
            t = f"{plab} — {vlab}"
            bb = g.textbbox((10, 8), t, font=F)
            g.rectangle([bb[0] - 6, bb[1] - 4, bb[2] + 6, bb[3] + 4], fill=(0, 0, 0, 170))
            g.text((10, 8), t, fill="white", font=F)
            tiles.append(im)
    grid = Image.new("RGB", (640 * 2 + 8, 312 * 2 + 8), "white")
    for i, im in enumerate(tiles): grid.paste(im, ((i % 2) * 648, (i // 2) * 320))
    grid.save(f"{out}/avant_apres_{shot}.png")
print("ok")
