"""Draws Sgt. Bootstrap at build time: full body, bust and .exe icon, plus the 8 holiday costumes.

The pixel art is the approved concept-sheet sprite (42 x 62 pixels). Every image is saved at 1 pixel per art
pixel; the program scales it up by a whole number so the pixels stay sharp.

Output (assets/art/, not stored in the repository):
  full.png, full-<holiday>.png   full body, all on the same canvas so the feet never move
  bust.png, bust-<holiday>.png   head and chest
  art.json                       sizes the program needs (sprite height, head position)
  ../app.ico, ../icon_256.png    the .exe icon (mascot head on a dark tile with an olive edge)
"""
import json
import os

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "art")

HOLIDAYS = ["halloween", "christmas", "newyear", "valentine", "stpatrick", "easter", "july4", "thanksgiving"]


def hexc(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


# ---------------- pixel canvas ----------------
class C:
    def __init__(s, w, h, pal):
        s.w, s.h, s.pal = w, h, pal
        s.g = [["."] * w for _ in range(h)]

    def p(s, x, y, c):
        if 0 <= x < s.w and 0 <= y < s.h:
            s.g[y][x] = c

    def r(s, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                s.p(x, y, c)

    def circ(s, cx, cy, rad, c, ring=False):
        for y in range(cy - rad, cy + rad + 1):
            for x in range(cx - rad, cx + rad + 1):
                d = (x - cx) ** 2 + (y - cy) ** 2
                if d <= rad * rad + rad and (not ring or d >= (rad - 1) ** 2):
                    s.p(x, y, c)

    def line(s, x0, y0, x1, y1, c):
        n = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(n + 1):
            s.p(round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n), c)

    def outline(s, oc="K"):
        out = [row[:] for row in s.g]
        for y in range(s.h):
            for x in range(s.w):
                if s.g[y][x] != ".":
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    xx, yy = x + dx, y + dy
                    if 0 <= xx < s.w and 0 <= yy < s.h and s.g[yy][xx] != ".":
                        out[y][x] = oc
                        break
        s.g = out

    def img(s, k=1):
        im = Image.new("RGBA", (s.w * k, s.h * k), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        for y, row in enumerate(s.g):
            for x, c in enumerate(row):
                if c != ".":
                    d.rectangle([x * k, y * k, x * k + k - 1, y * k + k - 1], fill=s.pal[c] + (255,))
        return im


# ---------------- Sgt. Bootstrap (approved concept sheet) ----------------
def sergeant():
    pal = {"K": (16, 18, 12), "D": (112, 70, 42), "d": (80, 48, 27), "B": (26, 20, 16), "H": (132, 124, 74), "h": (96, 90, 52),
           "k": (24, 24, 22), "O": (88, 104, 50), "o": (64, 76, 36), "P": (52, 60, 32), "S": (205, 210, 214), "W": (244, 244, 236),
           "R": (196, 52, 48), "M": (110, 118, 126), "G": (120, 170, 70)}
    c = C(42, 62, pal)
    # campaign hat: crown with a centre crease and four dents, flat wide brim
    c.r(15, 1, 26, 1, "H"); c.r(13, 2, 28, 8, "H"); c.r(20, 1, 21, 4, "h"); c.p(14, 3, "h"); c.p(27, 3, "h")
    c.r(13, 7, 28, 8, "k")                    # hat band
    c.r(5, 9, 36, 10, "H"); c.r(5, 10, 36, 10, "h")
    # head, buzzcut, ears
    c.r(13, 11, 28, 23, "D"); c.r(27, 11, 28, 23, "d")
    c.r(13, 11, 14, 14, "B"); c.r(27, 11, 28, 14, "B")
    c.r(12, 15, 12, 17, "D"); c.r(29, 15, 29, 17, "d")
    # angry brows, eyes, nose, shouting mouth
    c.r(15, 13, 16, 13, "k"); c.r(17, 14, 18, 14, "k"); c.r(23, 14, 24, 14, "k"); c.r(25, 13, 26, 13, "k")
    c.r(16, 15, 18, 15, "W"); c.p(18, 15, "k"); c.r(23, 15, 25, 15, "W"); c.p(23, 15, "k")
    c.r(20, 16, 21, 18, "d")
    c.r(17, 19, 24, 21, "k"); c.r(18, 19, 23, 19, "W"); c.r(19, 21, 22, 21, "R")
    c.r(15, 23, 26, 23, "d")
    # neck, shirt, collar, pockets, sleeves rolled up
    c.r(18, 24, 23, 25, "D")
    c.r(10, 26, 31, 42, "O"); c.r(29, 26, 31, 42, "o")
    c.r(15, 26, 17, 28, "o"); c.r(24, 26, 26, 28, "o")
    c.r(12, 29, 16, 30, "o"); c.r(25, 29, 29, 30, "o")
    c.r(20, 26, 21, 42, "o")
    c.r(6, 26, 9, 33, "O"); c.r(6, 34, 9, 35, "o"); c.r(6, 36, 9, 41, "D"); c.r(6, 42, 9, 43, "d")
    c.r(32, 26, 35, 33, "o"); c.r(32, 34, 35, 35, "o"); c.r(32, 36, 35, 39, "D")
    for y in (28, 30):                        # sleeve chevrons
        c.p(6, y + 1, "k"); c.r(7, y, 8, y, "k"); c.p(9, y + 1, "k")
    # whistle on a lanyard
    c.line(17, 26, 20, 32, "k"); c.r(20, 32, 23, 33, "S"); c.p(23, 33, "M")
    # belt, pants, boots
    c.r(10, 43, 31, 44, "k"); c.r(19, 43, 22, 44, "S")
    c.r(11, 45, 30, 56, "P"); c.r(20, 48, 21, 56, ".")
    c.r(10, 57, 19, 60, "k"); c.r(22, 57, 31, 60, "k"); c.p(12, 58, "M"); c.p(24, 58, "M")
    # clipboard: STARTUP list with checks and crosses
    c.r(33, 34, 41, 47, "M"); c.r(34, 36, 40, 46, "W"); c.r(36, 33, 38, 35, "S")
    for i, y in enumerate((38, 41, 44)):
        c.r(37, y, 40, y, "k")
        if i == 1:
            c.p(35, y - 1, "R"); c.p(36, y, "R"); c.p(35, y, "R"); c.p(36, y - 1, "R")
        else:
            c.p(35, y, "G"); c.p(36, y - 1, "G")
    c.r(32, 38, 34, 40, "D")                  # hand on the clipboard
    c.outline()
    return c


# ---------------- holiday costume layers (approved holiday sheet) ----------------
PAD = 14
X = {  # extra costume colors (characters the base sprite does not use)
    "0": (214, 40, 48), "1": (250, 250, 250), "2": (40, 150, 70), "3": (20, 100, 45), "4": (250, 205, 50), "5": (240, 110, 160),
    "6": (60, 90, 210), "7": (130, 84, 44), "9": (30, 30, 34), "@": (120, 170, 100), "#": (86, 128, 72),
    "*": (150, 154, 168), "+": (110, 116, 132), "!": (255, 240, 160), "~": (250, 180, 200), "^": (90, 60, 30),
}


class Look:
    """A padded copy of the sprite. Layers are drawn in sprite coordinates and get their own outline."""

    def __init__(s, base):
        s.pal = dict(base.pal)
        s.pal.update(X)
        s.c = C(base.w + 2 * PAD, base.h + 2 * PAD, s.pal)
        for y in range(base.h):
            for x in range(base.w):
                s.c.g[y + PAD][x + PAD] = base.g[y][x]

    def front(s, draw):
        layer = C(s.c.w, s.c.h, s.pal)
        draw(Pen(layer))
        layer.outline()
        for y in range(s.c.h):
            for x in range(s.c.w):
                if layer.g[y][x] != ".":
                    s.c.g[y][x] = layer.g[y][x]

    def recolor(s, mapping, box=None):
        for y in range(s.c.h):
            for x in range(s.c.w):
                bx, by = x - PAD, y - PAD
                if box and not (box[0] <= bx <= box[2] and box[1] <= by <= box[3]):
                    continue
                if s.c.g[y][x] in mapping:
                    s.c.g[y][x] = mapping[s.c.g[y][x]]


class Pen:
    def __init__(s, c):
        s.c = c

    def p(s, x, y, k): s.c.p(x + PAD, y + PAD, k)

    def r(s, x0, y0, x1, y1, k): s.c.r(x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD, k)

    def line(s, x0, y0, x1, y1, k): s.c.line(x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD, k)

    def heart(s, x, y, k):
        s.r(x + 1, y, x + 2, y, k); s.r(x + 4, y, x + 5, y, k); s.r(x, y + 1, x + 6, y + 2, k); s.r(x + 1, y + 3, x + 5, y + 3, k)
        s.r(x + 2, y + 4, x + 4, y + 4, k); s.p(x + 3, y + 5, k)

    def shamrock(s, x, y):
        for dx, dy in ((-2, 0), (1, 0), (0, -2)):
            s.r(x + dx, y + dy, x + dx + 1, y + dy + 1, "2")
        s.p(x, y + 2, "3"); s.p(x, y + 3, "3")

    def egg(s, x, y, k, band):
        s.r(x + 1, y, x + 2, y, k); s.r(x, y + 1, x + 3, y + 4, k); s.r(x + 1, y + 5, x + 2, y + 5, k); s.r(x, y + 3, x + 3, y + 3, band)

    def party(s, cx, base, h=9):
        for y in range(base - h, base + 1):
            half = (y - (base - h)) * 4 // h
            s.r(cx - half, y, cx + half, y, "6" if (y // 2) % 2 else "5")
        s.r(cx - 1, base - h - 2, cx + 1, base - h - 1, "4")

    def bunny(s, xa, xb, base, h=10):
        for x in (xa, xb):
            s.r(x, base - h, x + 2, base, "1"); s.p(x + 1, base - h + 2, "~"); s.r(x + 1, base - h + 3, x + 1, base - 2, "~")

    def sparkler(s, x0, y0, x1, y1):
        s.line(x0, y0, x1, y1, "*")
        for dx, dy in ((0, -2), (2, 0), (-2, 0), (0, 2), (1, -1), (-1, 1), (1, 1), (-1, -1)):
            s.p(x1 + dx, y1 + dy, "4" if abs(dx) + abs(dy) == 2 else "!")


def costume(h):
    look = Look(sergeant())
    if h == "halloween":      # zombie drill sergeant, still yelling
        look.recolor({"D": "@", "d": "#"})
        look.front(lambda p: (p.r(14, 14, 18, 14, "#"), p.r(23, 14, 27, 14, "#"), p.p(15, 12, "9"), p.p(26, 12, "9"),
                              p.r(12, 37, 14, 39, "."), p.r(28, 34, 30, 35, "."), p.line(22, 12, 25, 12, "9")))
        look.recolor({"O": "*", "o": "+"}, (10, 26, 31, 42))
    elif h == "christmas":    # Santa trim on the campaign hat, NAUGHTY LIST clipboard
        look.recolor({"H": "0", "h": "0"}, (13, 0, 28, 8))
        look.front(lambda p: (p.r(5, 9, 36, 10, "1"), p.r(19, -2, 22, 0, "1"), p.r(34, 36, 40, 37, "0")))
    elif h == "newyear":      # party horn instead of the whistle, party hat
        look.front(lambda p: (p.r(24, 19, 30, 20, "4"), p.r(26, 19, 27, 20, "5"), p.r(31, 17, 33, 22, "5"),
                              p.r(34, 16, 34, 23, "4"), p.party(21, 0, 8)))
    elif h == "valentine":    # heart dog tags
        look.front(lambda p: (p.line(17, 26, 19, 31, "*"), p.line(24, 26, 22, 31, "*"), p.heart(17, 32, "5")))
    elif h == "stpatrick":    # green hat, green chevrons, shamrock
        look.recolor({"H": "2", "h": "3"}, (5, 0, 36, 10))
        look.recolor({"k": "2"}, (6, 27, 9, 32))
        look.front(lambda p: p.shamrock(17, 5))
    elif h == "easter":       # bunny ears on the hat, camo-painted eggs
        look.front(lambda p: (p.bunny(15, 24, 0, 10), p.egg(0, 55, "#", "@"), p.egg(5, 56, "@", "#"), p.egg(36, 55, "#", "^")))
    elif h == "july4":        # flag hat band, sparkler
        look.front(lambda p: (p.r(13, 7, 28, 8, "0"), p.r(13, 8, 28, 8, "1"), p.r(13, 7, 16, 8, "6"), p.p(14, 7, "1"),
                              p.sparkler(8, 42, 3, 33)))
    elif h == "thanksgiving":  # KISS THE COOK apron
        look.front(lambda p: (p.r(13, 31, 28, 50, "1"), p.line(13, 31, 17, 26, "1"), p.line(28, 31, 24, 26, "1"),
                              p.r(16, 34, 25, 34, "0"), p.r(17, 36, 24, 36, "0"), p.heart(19, 39, "0"), p.r(10, 42, 31, 43, "1")))
    return look


# ---------------- icon ----------------
ICON_CROP = (2, 0, 40, 38)     # head and chest
TILE = hexc("222B17")          # dark theme card
EDGE = hexc("8FA63E")          # dark theme olive button


def make_icon(base):
    head = base.img(1).crop(ICON_CROP)
    n = 40
    tile = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    edge = lambda x, y: min(x, n - 1 - x, y, n - 1 - y) == 0 or min(x, n - 1 - x) + min(y, n - 1 - y) == 2
    for y in range(n):
        for x in range(n):
            if min(x, n - 1 - x) + min(y, n - 1 - y) >= 2:
                tile.putpixel((x, y), (EDGE if edge(x, y) else TILE) + (255,))
    inner = Image.new("RGBA", (n - 2, n - 2), (0, 0, 0, 0))
    inner.paste(head, ((n - 2 - head.width) // 2, n - 2 - head.height), head)
    tile.alpha_composite(inner, (1, 1))
    for y in range(n):          # the olive edge stays on top of the art
        for x in range(n):
            if tile.getpixel((x, y))[3] and edge(x, y):
                tile.putpixel((x, y), EDGE + (255,))
    big = tile.resize((320, 320), Image.NEAREST)
    big.save(os.path.join(HERE, "app.ico"), sizes=[(z, z) for z in (16, 24, 32, 48, 64, 128, 256)])
    big.resize((256, 256), Image.NEAREST).save(os.path.join(HERE, "icon_256.png"))
    tile.save(os.path.join(OUT, "icon.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    base = sergeant()
    looks = {"": Look(base)}
    for h in HOLIDAYS:
        looks[h] = costume(h)

    # One box that holds every costume, so all frames have the same size and the feet stay in place.
    boxes = [look.c.img(1).getbbox() for look in looks.values()]
    box = (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))
    for name, look in looks.items():
        suffix = f"-{name}" if name else ""
        im = look.c.img(1)
        im.crop(box).save(os.path.join(OUT, f"full{suffix}.png"))
        # Bust: the hat (and anything on it) down to the chest, same width as the icon crop.
        top = box[1]
        im.crop((PAD + 3, top, PAD + 39, PAD + 33)).save(os.path.join(OUT, f"bust{suffix}.png"))

    make_icon(base)
    with open(os.path.join(OUT, "art.json"), "w", encoding="utf-8") as f:
        json.dump({
            "spriteHeight": base.h,
            "width": box[2] - box[0],
            "height": box[3] - box[1],
            "headCenterX": PAD + 21 - box[0],
            "hatTopY": PAD + 1 - box[1],
            "feetY": PAD + base.h - box[1],
        }, f, indent=2)


if __name__ == "__main__":
    main()
