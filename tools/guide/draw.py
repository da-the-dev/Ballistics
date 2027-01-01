"""
Draws the five sheets of the gunnery guide, and the sheet the story puts on the artillery computer's clipboard,
from scratch, in the style of the game's manuals.

    uv run --with pillow python tools/guide/draw.py src/Ballistics.Mod/Guide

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


def windows(sheet, y, turns, result, note=None):
    """The two windows as they look after a step."""
    sheet.text(20, y + 31, "TURNS", typed(26))
    sheet.dials(130, y, turns, cell=46, height=62)
    sheet.text(380, y + 31, "RESULT", typed(26))
    sheet.dials(510, y, result, dim=2, cell=46, height=62)
    if note:
        sheet.text(512, y + 108, note, hand(38), anchor="mm")


def machine_step(sheet, y, levers, key_words, key_way, crank_words):
    sheet.levers(70, y, levers, pitch=56, step=19)
    sheet.key(424, y + 48)
    if key_way > 0:
        sheet.arrow(400, y + 128, 508, y + 128)
    else:
        sheet.arrow(508, y + 128, 400, y + 128)
    sheet.text(450, y + 170, key_words, typed(30), anchor="mm")
    sheet.crank(680, y + 74, 52)
    sheet.turn(680, y + 74, 84, 200, 500)
    sheet.text(880, y + 82, crank_words, typed(34), anchor="mm")


# ---- Sheet 1: the whole job.
a = Sheet()
a.text(512, 80, "LAYING THE GUN BY HAND", typed(50), anchor="mm")
a.header(190, 1, "Click a row in the firing tables")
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
a.text(326, 862, "90.0° / 9.57km", hand(40), anchor="mm")
a.mouse(470, 850, 46)
a.arrow(570, 852, 660, 852)
a.card(672, 784, [("RANGE", "9.57 km"), ("BEARING", "90.0")])
a.header(1070, 3, "Work the sum on the machine")
a.text(512, 1140, "9.57 km is 0.57 past the 9 km row: your part", hand(36), anchor="mm")
a.text(512, 1210, "25.74 + 0.57 × 5.49 = 28.87", typed(44), anchor="mm")
a.text(512, 1300, "sheet 4 works it, step by step", hand(38), anchor="mm")
a.text(512, 1360, "windy? use the wind wheel and sheet 5 first", hand(38), anchor="mm")
a.header(1560, 4, "Print it and lay the gun")
a.dials(100, 1630, "00288693", dim=2, cell=42, height=62)
a.mouse(300, 1680, 52)
a.arrow(450, 1662, 540, 1662)
a.card(568, 1622, [("ELEVATION", "28.87"), ("BEARING", "90.0")], w=350, mark="ELEVATION")
a.text(512, 1810, "click the result dials, or type it on your sheet", hand(36), anchor="mm")
a.footer("click the paper for sheet 2")
a.save("guide-1")

# ---- Sheet 2: the book in your hand.
k = Sheet()
k.text(512, 80, "YOUR BOOK", typed(54), anchor="mm")
k.box(100, 170, 924, 660, DARK, radius=24)
k.box(124, 192, 508, 638, IVORY, width=3, radius=6)
k.box(516, 192, 900, 638, IVORY, width=3, radius=6)
k.text(316, 238, "FIRE MISSION", typed(34), anchor="mm")
for i, label in enumerate(("SHELL", "CHARGE", "ROW", "RANGE", "BEARING", "ELEVATION")):
    k.text(150, 306 + i * 56, label, typed(26))
    k.line([(330, 320 + i * 56), (482, 320 + i * 56)], width=2)
k.text(708, 238, "NOTES", typed(34), anchor="mm")
k.text(708, 320, "Bearing / Distance", hand(32), anchor="mm")
k.text(708, 384, "90.0° / 9.57km", hand(38), anchor="mm")
k.line([(600, 412), (816, 412)], fill=RED, width=4)
k.text(316, 704, "left: your sum", hand(38), anchor="mm")
k.text(708, 704, "right: your old clipboard", hand(38), anchor="mm")

k.header(790, 1, "Open it")
k.text(20, 870, "Caps Lock: the right page.", typed(34))
k.text(20, 924, "Tab: both pages.", typed(34))

k.header(1030, 2, "Write on it")
k.text(20, 1110, "Click a box, type the figures, press Enter.", hand(38))
k.text(20, 1162, "A red bracket marks what to do next.", hand(38))
k.text(20, 1214, "A red line under a map line: click it.", hand(38))

k.header(1290, 3, "At this desk")
k.text(20, 1370, "Point at the book to bring it forward.", hand(38))
k.text(20, 1422, "Point at the bottom of the screen for the machine.", hand(38))

k.header(1520, 4, "Leave it on the map")
k.text(20, 1600, "Drag it by its rim onto the map station.", hand(38))
k.text(20, 1652, "Click the rim to take it back.", hand(38))
k.footer("click the paper for sheet 3")
k.save("guide-2")

# ---- Sheet 3: the machine and what it shows.
b = Sheet()
b.text(512, 80, "THE ARITHMOMETER", typed(54), anchor="mm")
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
# What a turn is worth, over each window of TURNS, and the arrow over the one that counts next.
for place, worth in enumerate(("1000", "100", "10", "1")):
    b.text(170 + 40 * place, 461, worth, typed(14), IVORY if worth == "1" else GILT, "mm")
b.d.polygon([p(278, 418), p(302, 418), p(290, 442)], fill=BRASS)
b.wing(100, 498)
b.wing(832, 498)
b.key(132, 540, 36)
b.box(826, 300, 880, 328, GREY, width=3)
b.box(866, 252, 896, 328, LIGHT, width=3, radius=6)
b.box(876, 236, 958, 270, BRASS, width=3, radius=10)
for words, x, y, tx, ty in (
    ("levers: the number to add", 600, 150, 590, 190), ("crank: add it once", 1000, 180, 912, 232),
    ("shift key: drag it", 330, 646, 160, 578), ("clear turns", 40, 652, 100, 536), ("clear result", 930, 620, 836, 540),
):
    b.text(x, y, words, hand(38), anchor="mm")
    b.line([(x, y + (16 if y < ty else -16)), (tx, ty)], width=2)

b.header(780, 1, "RESULT is your running total")
b.text(20, 860, "Each turn of the crank adds the levers to it.", hand(38))
b.text(20, 912, "The red dot is the decimal point for angles.", hand(38))
b.text(20, 964, "Click the crank or drag it round. Backwards takes away.", hand(36))

b.header(1060, 2, "TURNS is what you multiplied by")
b.text(20, 1140, "It counts your cranking. Read it with a point", hand(38))
b.text(20, 1192, "before the last two digits.", hand(38))
b.dials(60, 1250, "0050", cell=50, height=66)
b.text(160, 1352, "5 turns: 0.50", typed(30), anchor="mm")
b.arrow(290, 1283, 380, 1283)
b.dials(420, 1250, "0057", cell=50, height=66)
b.text(560, 1352, "7 more, one place down: 0.57", typed(30), anchor="mm")

b.header(1480, 3, "The red key sets what a turn is worth")
b.text(20, 1560, "Each place to the right makes it ten times more.", hand(38))
b.text(20, 1612, "far left: 0.01    one right: 0.1    two right: 1", typed(32))
b.text(20, 1672, "The lit number under the arrow counts next.", hand(38))

b.header(1760, 4, "To start again")
b.wing(130, 1860, 1.2)
b.wing(200, 1860, 1.2)
b.text(165, 1920, "click both nuts", hand(36), anchor="mm")
b.levers(330, 1826, [0, 0, 0, 0], step=9, numbered=False)
b.text(420, 1952, "levers to 0", hand(36), anchor="mm")
b.key(640, 1836)
b.arrow(756, 1858, 696, 1858)
b.text(700, 1920, "key to far left", hand(36), anchor="mm")
b.footer("click the paper for sheet 4")
b.save("guide-3")

# ---- Sheet 4: the sum between two rows.
c = Sheet()
c.text(512, 80, "25.74 + 0.57 × 5.49", typed(54), anchor="mm")
c.header(230, 1, "Add the row's elevation once")
machine_step(c, 300, [2, 5, 7, 4], "2 right", 1, "turn once")
windows(c, 540, "0100", "00257400", "TURNS says 1.00: you added it once")
c.header(770, 2, "Clear TURNS, so it counts only your part")
c.wing(130, 850, 1.1)
c.mouse(150, 850, 36)
c.text(230, 860, "click the left wing nut", hand(38))
c.header(1040, 3, "Set the gap, 5.49. Add the tenths: 5")
machine_step(c, 1110, [0, 5, 4, 9], "1 back", -1, "5 turns")
windows(c, 1350, "0050", "00284850")
c.header(1550, 4, "Add the hundredths: 7")
c.key(150, 1628)
c.arrow(330, 1650, 226, 1650)
c.text(230, 1712, "1 back", typed(30), anchor="mm")
c.crank(560, 1668, 46)
c.turn(560, 1668, 74, 200, 500)
c.text(780, 1668, "7 turns", typed(34), anchor="mm")
windows(c, 1790, "0057", "00288693", "TURNS says 0.57, your part. The answer: 28.87")
c.footer("click the paper for sheet 5")
c.save("guide-4")

# ---- Sheet 5: the wind.
w = Sheet()
w.text(512, 80, "THE WIND, ON THE MACHINE", typed(50), anchor="mm")
w.text(512, 160, "Do this before the elevation. Two short sums.", hand(40), anchor="mm")
w.text(512, 240, "example: HE at 19 km, wind at 45 degrees", typed(30), anchor="mm")
w.text(512, 290, "book: HEAD 210, CROSS 0.33", typed(30), anchor="mm")
w.text(512, 350, "wind wheel: needle on the target, click its windows", hand(36), anchor="mm")
w.text(512, 400, "they say: HEAD times 0.6, CROSS times 0.6", typed(30), anchor="mm")

w.header(520, 1, "Range: 210 × 0.6")
w.levers(70, 600, [0, 2, 1, 0], pitch=56, step=19, red=1)
w.text(470, 660, "key 1 right", typed(30), anchor="mm")
w.crank(680, 674, 52)
w.turn(680, 674, 84, 200, 500)
w.text(880, 682, "6 turns", typed(34), anchor="mm")
windows(w, 850, "0060", "00012600", "drop the last two digits: 126 m")

w.header(1100, 2, "Bearing: 0.33 × 0.6")
w.text(20, 1180, "Click both wing nuts first. Key stays 1 right.", hand(38))
w.levers(70, 1240, [0, 0, 3, 3], pitch=56, step=19, red=1)
w.crank(680, 1314, 52)
w.turn(680, 1314, 84, 200, 500)
w.text(880, 1322, "6 turns", typed(34), anchor="mm")
windows(w, 1490, "0060", "00001980", "the red dot reads 0.1980: 0.2 degrees")

w.header(1720, 3, "Type the answers on the fire mission sheet")
w.text(20, 1795, "Click a box, type the figures, press Enter.", hand(34))
w.text(20, 1850, "The sheet then sets out your new range and bearing sums.", hand(34))
w.text(20, 1905, "Then work the elevation from the new range.", hand(34))
w.footer("click the paper to go back to sheet 1")
w.save("guide-5")

# ---- The artillery computer's clipboard while the computer is under canvas. Big, to be read from where you stand.
h = Sheet()
h.text(512, 90, "LAY THE GUN", typed(92), anchor="mm")
h.text(512, 200, "BY HAND", typed(92), anchor="mm")

h.header(380, 1, "Read the firing tables", 56)
h.box(120, 450, 360, 790, RED, width=4, radius=10)
h.text(240, 545, "FIRING", typed(44), GILT, "mm")
h.text(240, 605, "TABLES", typed(44), GILT, "mm")
h.arrow(400, 620, 520, 620, width=18)
h.text(780, 570, "on the desk", hand(62), anchor="mm")
h.text(780, 660, "to your right", hand(62), anchor="mm")

h.header(960, 2, "Work it on the crank", 56)
h.levers(110, 1050, [2, 8, 8, 7], pitch=70, step=24)
h.crank(560, 1160, 80)
h.turn(560, 1160, 124, 200, 500, width=18)
h.dials(730, 1125, "2887", dim=0, cell=66, height=90)

h.header(1420, 3, "Print the card, lay the gun", 56)
h.card(150, 1500, [("ELEVATION", "28.87"), ("BEARING", "90.0")], w=420, mark="ELEVATION")
h.arrow(620, 1580, 750, 1580, width=18)
h.text(890, 1540, "lay the", hand(62), anchor="mm")
h.text(890, 1630, "gun", hand(62), anchor="mm")
h.text(512, 1850, "the gunnery guide shows each step", hand(52), anchor="mm")
h.save("by-hand")
