"""
Draws the two sheets of the gunnery guide, from scratch, in the style of the game's manuals.

    uv run --with pillow python tools/guide/draw.py src/Balistics.Mod/Guide

The paper in the game is 0.707 times as wide as it is high. The drawing is laid out 1024 units wide in the middle of
it, and the heading rules run out into the margins. The whole drawing sits a little low, because the clipboard's clip
covers the top of the paper. It uses fonts that come with macOS.
"""
import math, random, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = sys.argv[1]
S = 2                                   # drawn twice as large, then scaled down for smooth edges
SIDE = 212                              # the margin on each side of the 1024 units
FIT, BELOW_CLIP = 0.92, 150             # how much the drawing is shrunk, and how far down it then starts
W, H = (1024 + 2 * SIDE) * S, 2048 * S
INK, GREY, LIGHT, DARK = (28, 25, 22), (150, 150, 142), (205, 203, 192), (58, 62, 62)
RED, BRASS, IVORY, DIM, GILT = (178, 62, 50), (160, 130, 70), (232, 224, 200), (178, 170, 150), (214, 180, 112)
FONTS = "/System/Library/Fonts/Supplemental/"


def font(name, size):
    return ImageFont.truetype(FONTS + name, size * S)


def typed(size):
    return font("Courier New Bold.ttf", size)


def hand(size):
    return font("Bradley Hand Bold.ttf", size)


def p(*values):
    """Pairs of x and y in drawing units, as pixels."""
    return [(v + SIDE if i % 2 == 0 else v) * S for i, v in enumerate(values)]


def paper():
    random.seed(7)
    base = Image.new("RGB", (W, H), (231, 223, 202))
    blotch = Image.effect_noise((181, 256), 40).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(30))
    grain = Image.effect_noise((W // 2, H // 2), 14).resize((W, H))
    base = Image.blend(base, Image.merge("RGB", (blotch, blotch, blotch)), 0.10)
    base = Image.blend(base, Image.merge("RGB", (grain, grain, grain)), 0.05)
    edge = Image.new("L", (W, H), 255)
    ImageDraw.Draw(edge).rectangle([50 * S, 50 * S, W - 50 * S, H - 50 * S], fill=0)
    edge = edge.filter(ImageFilter.GaussianBlur(45 * S))
    return Image.composite(Image.new("RGB", (W, H), (132, 108, 78)), base, edge.point(lambda v: int(v * 0.8)))


class Sheet:
    def __init__(self):
        self.image = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.image)

    def text(self, x, y, words, f, fill=INK, anchor="lm"):
        self.d.text(p(x, y), words, font=f, fill=fill, anchor=anchor)

    def box(self, x0, y0, x1, y1, fill, outline=INK, width=2, radius=0):
        self.d.rounded_rectangle(p(x0, y0, x1, y1), radius=radius * S, fill=fill, outline=outline, width=width * S)

    def disc(self, x, y, r, fill, outline=INK, width=2):
        self.d.ellipse(p(x - r, y - r, x + r, y + r), fill=fill, outline=outline, width=width * S)

    def line(self, points, fill=INK, width=2):
        self.d.line(p(*[v for point in points for v in point]), fill=fill, width=width * S, joint="curve")

    def header(self, y, number, title, size=44):
        self.line([(-112, y), (1136, y)], width=9)
        self.line([(-112, y + 17), (1114, y + 17)], width=4)
        self.line([(-108, y), (-108, y + 120)], width=8)
        self.line([(-92, y + 17), (-92, y + 100)], width=3)
        self.disc(-100, y - 30, 34, IVORY, width=8)
        self.text(-100, y - 30, str(number), typed(38), anchor="mm")
        self.text(-50, y - 30, title, typed(size))

    def head(self, x, y, angle, size=26, fill=RED):
        tip = (x + size * math.cos(angle), y + size * math.sin(angle))
        left = (x + size * 0.7 * math.cos(angle + 2.2), y + size * 0.7 * math.sin(angle + 2.2))
        right = (x + size * 0.7 * math.cos(angle - 2.2), y + size * 0.7 * math.sin(angle - 2.2))
        self.d.polygon(p(*[v for point in (tip, left, right) for v in point]), fill=fill)

    def arrow(self, x0, y0, x1, y1, fill=RED, width=12):
        self.line([(x0, y0), (x1, y1)], fill=fill, width=width)
        self.head(x1, y1, math.atan2(y1 - y0, x1 - x0), width * 2.2, fill)

    def turn(self, x, y, r, start, end, width=12):
        self.d.arc(p(x - r, y - r, x + r, y + r), start, end, fill=RED, width=width * S)
        a = math.radians(end)
        mid = r - width / 2
        self.head(x + mid * math.cos(a), y + mid * math.sin(a), a + math.pi / 2, width * 2.2)

    # Parts of the machine.
    def levers(self, x, y, digits, pitch=46, step=21, red=1, numbered=True):
        """Columns of 0 to 9 with a knob beside the digit that is set. `red` counts from the left."""
        self.box(x - 14, y - 22, x + pitch * len(digits), y + step * 9 + 22, DARK, radius=16)
        for column, value in enumerate(digits):
            cx = x + 10 + column * pitch
            self.line([(cx, y - 8), (cx, y + step * 9 + 8)], fill=(10, 10, 10), width=5)
            if numbered:
                for digit in range(10):
                    lit = digit == value
                    self.text(cx + 19, y + digit * step, str(digit), typed(21), (255, 246, 216) if lit else (150, 132, 92), "mm")
            ky = y + value * step
            arrow = (cx - 14, ky - 10, cx + 9, ky, cx - 14, ky + 10)
            self.d.polygon(p(*arrow), fill=(212, 84, 60) if column == red else (240, 190, 84), outline=INK)

    def footer(self, words):
        self.text(512, 2004, words, hand(34), anchor="mm")

    def dials(self, x, y, digits, dim=0, cell=38, height=56):
        for i, digit in enumerate(digits):
            shade = DIM if i >= len(digits) - dim else IVORY
            self.box(x + i * cell, y, x + i * cell + cell - 6, y + height, shade, width=2, radius=4)
            self.text(x + i * cell + (cell - 6) / 2, y + height / 2, digit, typed(34), anchor="mm")

    def key(self, x, y, size=44):
        self.box(x, y, x + size, y + size, RED, width=3, radius=6)

    def wing(self, x, y, scale=1.0):
        self.box(x - 7 * scale, y - 34 * scale, x + 7 * scale, y + 34 * scale, LIGHT, width=3, radius=6)
        self.disc(x, y, 9 * scale, GREY)

    def crank(self, x, y, r=62):
        self.disc(x, y, r + 8, None, outline=GREY, width=3)
        self.disc(x, y, 18, GREY)
        hx, hy = x + r * 0.55, y + r * 0.55
        self.line([(x, y), (hx, hy)], fill=DARK, width=18)
        self.disc(hx, hy, 17, BRASS, width=3)

    def mouse(self, x, y, w=54):
        self.box(x, y, x + w, y + w * 1.5, LIGHT, width=3, radius=w // 2)
        self.d.pieslice(p(x, y, x + w, y + w), 180, 270, fill=RED, outline=INK, width=2 * S)
        self.line([(x, y + w / 2), (x + w, y + w / 2)], width=3)
        self.line([(x + w / 2, y), (x + w / 2, y + w / 2)], width=3)

    def card(self, x, y, rows, w=262, mark=None):
        self.box(x, y, x + w, y + 50 + 40 * len(rows), (240, 232, 208), width=3)
        self.text(x + w / 2, y + 24, "FIRE MISSION", typed(27), anchor="mm")
        self.line([(x + 14, y + 44), (x + w - 14, y + 44)], width=2)
        for i, (label, value) in enumerate(rows):
            ry = y + 68 + 40 * i
            self.text(x + 16, ry, label, typed(23))
            self.text(x + w - 14, ry, value, hand(34), RED if label == mark else (30, 40, 95), "rm")

    def save(self, name):
        sheet = paper().convert("RGBA")
        drawing = self.image.resize((int(W * FIT), int(H * FIT)), Image.LANCZOS)
        sheet.alpha_composite(drawing, ((W - drawing.width) // 2, BELOW_CLIP * S))
        sheet.convert("RGB").resize((1448, 2048), Image.LANCZOS).save(f"{OUT}/{name}.jpg", quality=90)


# ---- Sheet 1: the whole job.
a = Sheet()
a.text(512, 80, "LAYING THE GUN BY HAND", typed(50), anchor="mm")

a.header(190, 1, "Click the row in the book")
a.box(96, 240, 556, 520, IVORY, width=3, radius=6)
a.text(116, 272, "HE   CHARGE 2", typed(26))
a.text(116, 316, " KM    ELEV", typed(26))
for i, row in enumerate(("  8    21.49", "  9    25.74", " 10    31.23")):
    a.text(116, 362 + i * 46, row, typed(30))
a.box(108, 386, 520, 430, None, outline=(214, 160, 30), width=5, radius=4)
a.mouse(456, 396, 46)
a.arrow(570, 408, 660, 408)
a.card(672, 280, [("SHELL", "HE"), ("CHARGE", "2"), ("9 KM", "25.74"), ("GAP", "5.49")])
a.text(330, 556, "the row just below your range", hand(36), anchor="mm")

a.header(680, 2, "Click your map line")
a.box(96, 736, 556, 936, IVORY, width=3, radius=6)
a.text(326, 790, "Bearing / Distance", hand(34), anchor="mm")
a.line([(130, 816), (522, 816)], width=3)
a.text(326, 862, "90.0° / 9.50km", hand(40), anchor="mm")
a.mouse(470, 850, 46)
a.arrow(570, 852, 660, 852)
a.card(672, 784, [("RANGE", "9.50 km"), ("BEARING", "90.0")])

a.header(1070, 3, "Work the sum on the machine")
a.text(512, 1140, "9.50 km is 0.50 past the 9 km row: your part", hand(36), anchor="mm")
a.text(512, 1206, "25.74 + 0.50 × 5.49 = 28.48", typed(44), anchor="mm")
a.levers(150, 1280, [2, 5, 7, 4], pitch=62, step=22)
a.crank(560, 1380)
a.turn(560, 1380, 100, 200, 510)
a.dials(690, 1350, "2848", cell=52, height=70)
a.text(794, 1452, "see sheet 2", hand(38), anchor="mm")

a.header(1650, 4, "Print it and lay the gun")
a.dials(100, 1720, "0028 4850".replace(" ", ""), dim=2, cell=42, height=62)
a.mouse(300, 1770, 52)
a.arrow(450, 1752, 540, 1752)
a.card(568, 1712, [("ELEVATION", "28.48"), ("BEARING", "90.0")], w=350, mark="ELEVATION")
a.text(270, 1900, "click the result dials", hand(36), anchor="mm")
a.footer("click the paper to turn over")
a.save("guide-1")

# ---- Sheet 2: the machine.
b = Sheet()
b.text(512, 80, "THE ARITHMOMETER", typed(54), anchor="mm")

# The whole machine, with its parts named.
b.box(130, 190, 800, 440, DARK, radius=60)
b.text(280, 280, "IRON NEST", typed(34), GILT, "mm")
b.text(280, 328, "No. 17", typed(24), GILT, "mm")
b.levers(440, 214, [0, 0, 0, 0, 0, 0], pitch=56, step=20, red=3)
b.box(110, 452, 820, 588, DARK, radius=10)
b.dials(150, 470, "0000", cell=40)
b.dials(440, 470, "00000000", dim=2, cell=45)
b.text(228, 558, "TURNS", typed(22), GILT, "mm")
b.text(618, 558, "RESULT", typed(22), GILT, "mm")
b.disc(665, 540, 5, RED, outline=None)
b.wing(100, 498)
b.wing(832, 498)
b.key(132, 540, 36)
b.box(826, 300, 880, 328, GREY, width=3)
b.box(866, 252, 896, 328, LIGHT, width=3, radius=6)
b.box(876, 236, 958, 270, BRASS, width=3, radius=10)
for words, x, y, tx, ty in (
    ("levers: drag up or down", 610, 150, 590, 190), ("crank: circle or click", 1000, 180, 912, 232),
    ("shift key: drag it", 330, 646, 160, 578), ("clear turns", 40, 652, 100, 536), ("clear result", 930, 620, 836, 540),
):
    b.text(x, y, words, hand(38), anchor="mm")
    b.line([(x, y + (16 if y < ty else -16)), (tx, ty)], width=2)

b.header(740, 1, "Set the row's elevation, 25.74")
b.levers(130, 814, [2, 5, 7, 4], step=19)
b.key(346, 870)
b.arrow(342, 940, 456, 940)
b.text(404, 978, "2 right", typed(30), anchor="mm")
b.crank(560, 896, 52)
b.turn(560, 896, 84, 200, 500)
b.text(560, 1010, "turn once", typed(36), anchor="mm")
b.dials(668, 868, "00257400", dim=2, cell=42)

b.header(1100, 2, "Clear the turn counter")
b.wing(130, 1196, 1.3)
b.mouse(150, 1196, 40)
b.dials(250, 1168, "0000", cell=44)
b.text(470, 1196, "click the left wing nut", hand(38))

b.header(1336, 3, "Set the gap, 5.49. Add 0.50 of it")
b.levers(130, 1410, [0, 5, 4, 9], step=19)
b.key(406, 1466)
b.arrow(456, 1536, 352, 1536)
b.text(404, 1574, "1 back", typed(30), anchor="mm")
b.crank(560, 1492, 52)
b.turn(560, 1492, 84, 200, 500)
b.dials(668, 1464, "00284850", dim=2, cell=42)
b.text(512, 1628, "Drag 1 back, then turn once per tenth: 5.", hand(38), anchor="mm")
b.text(512, 1672, "Drag 1 back again, turn once per hundredth: 0.", hand(38), anchor="mm")

b.header(1760, 4, "To start again")
b.wing(130, 1860, 1.2)
b.wing(200, 1860, 1.2)
b.text(165, 1920, "click both nuts", hand(36), anchor="mm")
b.levers(330, 1826, [0, 0, 0, 0], step=9, numbered=False)
b.text(420, 1952, "levers to 0", hand(36), anchor="mm")
b.key(640, 1836)
b.arrow(756, 1858, 696, 1858)
b.text(700, 1920, "key to far left", hand(36), anchor="mm")
b.footer("click the paper to turn back")
b.save("guide-2")
