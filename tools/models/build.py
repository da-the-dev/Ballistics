"""
Builds our own models: the crank calculator, the gunnery desk, the firing table book's holder, the guide's peg and the
story's canvas, whose shape is in canvas.py.
Runs inside Blender. It uses no game assets. Each part names the surface it should wear, and markers say where the
game's own lamp, pencils and bolts go.

Coordinates are the mod's: x right, y up, z away from the reader. The calculator and the desk are in the calculator's
space, the holder in the book's, the peg in the guide's and the canvas in the artillery computer's. Parts that move are built around their pivot. The numbers
that decide what a click hits are copied from CalculatorLayout and must stay in step with it.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

from canvas import LEFT_COLUMNS, NOTCH_Y, NOTCH_Z, ROWS

# From CalculatorLayout.
PITCH = 0.0265
UNITS_X = 0.140
CARRIAGE_LEFT = UNITS_X - (8 + 4 + 0.55) * PITCH
HOUSING_LEFT = CARRIAGE_LEFT + 0.012
HOUSING_RIGHT = UNITS_X + 0.020
RADIUS = 0.062
HEIGHT = 0.086
LEVER_ZERO = 71.0
LEVER_STEP = 8.6
DIAL_RADIUS = 0.0205
# Where the desk's space is in the turret's space. The desk is laid out in the turret's space.
DESK_AT = (-3.52, -0.52, -15.98)
# Where the game's artillery computer stands in the turret's space.
COMPUTER_AT = (-3.80, -0.13, -16.95)


def place(x, y, z):
    """The mod's coordinates as Blender's, which is right-handed: depth changes sign."""
    return Vector((x, y, -z))


class Model:
    def __init__(self, name):
        self.name = name
        self.meshes = []      # (part, surface, bmesh)
        self.markers = []     # (prop, position, main direction, side direction, size)

    def add(self, part, surface, bm):
        self.meshes.append((part, surface, bm))
        return bm

    def marker(self, prop, position, main=(0, 1, 0), side=(1, 0, 0), size=1.0):
        """Where one of the game's own props goes: its middle, the way it points and its scale."""
        self.markers.append((prop, position, Vector(main).normalized(), Vector(side).normalized(), size))

    # Solids. Each makes its own mesh, so that edges can be rounded per solid.

    def solid(self, part, surface, points, faces, bevel=0.0):
        bm = bmesh.new()
        verts = [bm.verts.new(place(*p)) for p in points]
        for face in faces:
            bm.faces.new([verts[i] for i in face])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bevel:
            sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(30)]
            bmesh.ops.bevel(bm, geom=sharp, offset=bevel, segments=1, affect="EDGES", profile=0.7, clamp_overlap=True)
        return self.add(part, surface, bm)

    def box(self, part, surface, x0, x1, y0, y1, z0, z1, bevel=0.0012):
        points = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        return self.solid(part, surface, points, faces, bevel)

    def prism(self, part, surface, outline, start, end, axis="x", bevel=0.0012):
        """A flat shape drawn around an axis and pushed along it. The outline is (y, z) for x, (x, y) for z and
        (x, z) for y."""
        n = len(outline)

        def point(a, b, along):
            if axis == "x":
                return (along, a, b)
            if axis == "z":
                return (a, b, along)
            return (a, along, b)

        points = [point(a, b, along) for along in (start, end) for a, b in outline]
        faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        faces += [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
        return self.solid(part, surface, points, faces, bevel)

    def lathe(self, part, surface, origin, axis, profile, segments=28, bevel=0.0):
        """Turns a profile of (radius, distance along the axis) around the axis."""
        along = Vector(axis).normalized()
        side = along.orthogonal().normalized()
        other = along.cross(side)
        rings = []
        for radius, distance in profile:
            ring = []
            for k in range(segments):
                angle = 2 * math.pi * k / segments
                offset = (side * math.cos(angle) + other * math.sin(angle)) * radius
                ring.append(Vector(origin) + along * distance + offset)
            rings.append(ring)
        points = [tuple(p) for ring in rings for p in ring]
        faces = []
        for r in range(len(rings) - 1):
            for k in range(segments):
                a = r * segments + k
                b = r * segments + (k + 1) % segments
                faces.append((a, b, b + segments, a + segments))
        faces.append(tuple(range(segments - 1, -1, -1)))
        last = (len(rings) - 1) * segments
        faces.append(tuple(range(last, last + segments)))
        return self.solid(part, surface, points, faces, bevel)

    def rod(self, part, surface, start, end, radius, segments=16):
        a, b = Vector(start), Vector(end)
        length = (b - a).length
        return self.lathe(part, surface, a, b - a, [(radius, 0), (radius, length)], segments)

    def tube(self, part, surface, path, radius, segments=8):
        """A round rope along a line of points."""
        path = [Vector(p) for p in path]
        side = (path[1] - path[0]).orthogonal().normalized()
        points = []
        for k, centre in enumerate(path):
            along = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
            # Each ring keeps as near the last one's turn as it can, so the rope doesn't twist.
            side = (side - along * side.dot(along)).normalized()
            other = along.cross(side)
            for s in range(segments):
                angle = 2 * math.pi * s / segments
                points.append(tuple(centre + (side * math.cos(angle) + other * math.sin(angle)) * radius))
        faces = []
        for k in range(len(path) - 1):
            for s in range(segments):
                a = k * segments + s
                b = k * segments + (s + 1) % segments
                faces.append((a, b, b + segments, a + segments))
        faces.append(tuple(range(segments - 1, -1, -1)))
        last = (len(path) - 1) * segments
        faces.append(tuple(range(last, last + segments)))
        return self.solid(part, surface, points, faces)

    def dome(self, part, surface, centre, normal, radius, height=None):
        """A rivet head."""
        height = height or radius * 0.6
        profile = [(radius, 0), (radius * 0.86, height * 0.55), (radius * 0.5, height)]
        return self.lathe(part, surface, centre, normal, profile, segments=10)

    def screw(self, part, centre, normal, radius):
        """A slotted screw head, seen face on along the normal."""
        self.lathe(part, "steel", centre, normal, [(radius, 0), (radius, radius * 0.45), (radius * 0.75, radius * 0.6)], 14)
        n = Vector(normal).normalized()
        across = n.orthogonal().normalized()
        up = n.cross(across)
        top = Vector(centre) + n * radius * 0.62
        points = []
        for depth in (-0.0002, 0.0003):
            for s, t in ((-0.85, -0.14), (0.85, -0.14), (0.85, 0.14), (-0.85, 0.14)):
                points.append(tuple(top + n * depth + across * s * radius + up * t * radius))
        faces = [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
        self.solid(part, "ink", points, faces)

    def drum_strip(self, part, surface, x0, x1, inner, outer, a0, a1, steps=24, bevel=0.0):
        """A band lying on the calculator's drum, between two angles. Angles go up from the reader's side."""
        points = []
        for k in range(steps + 1):
            angle = math.radians(a0 + (a1 - a0) * k / steps)
            for radius in (inner, outer):
                for x in (x0, x1):
                    points.append((x, HEIGHT + radius * math.sin(angle), -radius * math.cos(angle)))
        faces = []
        for k in range(steps):
            a = k * 4
            b = a + 4
            faces += [(a + 2, a + 3, b + 3, b + 2), (a, b, b + 1, a + 1), (a, a + 2, b + 2, b), (a + 1, b + 1, b + 3, a + 3)]
        faces += [(0, 1, 3, 2), (steps * 4, steps * 4 + 2, steps * 4 + 3, steps * 4 + 1)]
        return self.solid(part, surface, points, faces, bevel)


def arc(radius, height, a0, a1, steps):
    """(y, z) points around the drum's axis."""
    out = []
    for k in range(steps + 1):
        angle = math.radians(a0 + (a1 - a0) * k / steps)
        out.append((height + radius * math.sin(angle), -radius * math.cos(angle)))
    return out


def circle(cy, cz, radius, a0, a1, steps):
    return [(cy + radius * math.cos(math.radians(a0 + (a1 - a0) * k / steps)),
             cz + radius * math.sin(math.radians(a0 + (a1 - a0) * k / steps))) for k in range(steps + 1)]


def rounded(x0, x1, y0, y1, radius, steps=4):
    """A rectangle with round corners, as (a, b) points."""
    out = []
    for cx, cy, start in ((x1 - radius, y1 - radius, 0), (x0 + radius, y1 - radius, 90),
                          (x0 + radius, y0 + radius, 180), (x1 - radius, y0 + radius, 270)):
        for k in range(steps + 1):
            angle = math.radians(start + 90 * k / steps)
            out.append((cx + radius * math.cos(angle), cy + radius * math.sin(angle)))
    return out


# ---- The calculator.

def housing(m):
    part = "Housing"
    left, right = HOUSING_LEFT, HOUSING_RIGHT
    # The drum, with a brass band around each end.
    outline = arc(RADIUS, HEIGHT, -14, 200, 56)
    m.prism(part, "enamel", outline, left, right, bevel=0.0008)
    for x0 in (left, right - 0.008):
        m.drum_strip(part, "brass", x0, x0 + 0.008, RADIUS - 0.0004, RADIUS + 0.0022, -14, 200, 44, bevel=0.0005)

    # End plates: a rimmed disc with four screws and a boss, on a shaped foot.
    for x, out in ((left, -1), (right, 1)):
        profile = [(RADIUS + 0.004, 0), (RADIUS + 0.0075, 0.0016), (RADIUS + 0.0075, 0.009), (RADIUS + 0.0045, 0.0115),
                   (RADIUS - 0.007, 0.0115), (RADIUS - 0.0095, 0.0085)]
        m.lathe(part, "enamel", (x, HEIGHT, 0), (out, 0, 0), profile, 48)
        face = x + out * 0.0085
        m.lathe(part, "brass", (face, HEIGHT, 0), (out, 0, 0),
                [(0.017, 0), (0.017, 0.003), (0.012, 0.0045), (0.006, 0.0045), (0.005, 0.006)], 20)
        for angle in (45, 135, 225, 315):
            a = math.radians(angle)
            m.screw(part, (face, HEIGHT + 0.040 * math.sin(a), 0.040 * math.cos(a)), (out, 0, 0), 0.0048)
        foot = [(0, -0.058), (0.007, -0.058), (0.012, -0.046), (0.032, -0.034), (HEIGHT, -0.030),
                (HEIGHT, 0.030), (0.034, 0.040), (0.012, 0.058), (0, 0.062)]
        a0, a1 = sorted((x, x + out * 0.0105))
        m.prism(part, "enamel", foot, a0, a1, bevel=0.0014)

    # Lever slots, each between two thin brass rails.
    top = LEVER_ZERO + 6
    bottom = LEVER_ZERO + 3 - 9 * LEVER_STEP - 6
    for lever in range(6):
        x = UNITS_X - lever * PITCH
        m.drum_strip(part, "ink", x - 0.0015, x + 0.0015, RADIUS - 0.001, RADIUS + 0.0003, bottom, top, 16)
        for side in (-0.0031, 0.0031):
            m.drum_strip(part, "brass", x + side - 0.0005, x + side + 0.0005, RADIUS - 0.0005, RADIUS + 0.0007,
                         bottom, top, 16)

    # A brass frame around the maker's name.
    x0, x1 = -0.1705, -0.0185
    for x in (x0, x1 - 0.0035):
        m.drum_strip(part, "brass", x, x + 0.0035, RADIUS - 0.0005, RADIUS + 0.0018, 7, 64, 20, bevel=0.0004)
    for a in (7, 61):
        m.drum_strip(part, "brass", x0, x1, RADIUS - 0.0005, RADIUS + 0.0018, a, a + 3, 2, bevel=0.0004)
    for x in (x0 + 0.0085, x1 - 0.0085):
        for a in (13.5, 57.5):
            radians = math.radians(a)
            centre = (x, HEIGHT + RADIUS * math.sin(radians), -RADIUS * math.cos(radians))
            m.dome(part, "brass", centre, (0, math.sin(radians), -math.cos(radians)), 0.0035)

    # The wooden base with brass corners and button feet, the back plate and the carriage's rail.
    bx0, bx1 = left - 0.022, right + 0.022
    m.box(part, "wood", bx0, bx1, -0.012, 0, -0.113, 0.07, bevel=0.0028)
    for x, sx in ((bx0, 1), (bx1, -1)):
        for z, sz in ((-0.113, 1), (0.07, -1)):
            a, b = sorted((x - sx * 0.0008, x + sx * 0.024))
            c, d = sorted((z - sz * 0.0008, z + sz * 0.024))
            m.box(part, "brass", a, b, -0.0006, 0.0014, c, d, bevel=0.0005)
            a, b = sorted((x - sx * 0.0012, x + sx * 0.0004))
            m.box(part, "brass", a, b, -0.011, 0.0006, c, d, bevel=0.0004)
            m.screw(part, (x + sx * 0.012, 0.0014, z + sz * 0.012), (0, 1, 0), 0.0036)
            m.lathe(part, "brass", (x + sx * 0.02, -0.012, z + sz * 0.02), (0, -1, 0),
                    [(0.01, 0), (0.0095, 0.0025), (0.0065, 0.004)], 14)
    m.box(part, "enamel", left, right, 0, HEIGHT, 0.05, 0.062, bevel=0.002)
    m.rod(part, "steel", (left - 0.012, 0.009, -0.048), (right + 0.012, 0.009, -0.048), 0.0033, 12)
    for x, out in ((left - 0.012, -1), (right + 0.012, 1)):
        m.lathe(part, "steel", (x, 0.009, -0.048), (out, 0, 0), [(0.0033, 0), (0.0055, 0.002), (0.005, 0.005), (0.002, 0.007)], 12)


CARRIAGE = [(0.003, -0.050), (0.003, -0.104), (0.024, -0.104), (0.060, -0.076), (0.060, -0.056), (0.054, -0.050)]


def carriage(m):
    part = "Carriage"
    m.prism(part, "enamel", CARRIAGE, CARRIAGE_LEFT - 0.004, UNITS_X + 0.014, bevel=0.0026)
    # Brass end caps, a little inside the outline, with two screws each.
    middle = (sum(y for y, _ in CARRIAGE) / 6, sum(z for _, z in CARRIAGE) / 6)
    cap = [(middle[0] + (y - middle[0]) * 0.82, middle[1] + (z - middle[1]) * 0.82) for y, z in CARRIAGE]
    for x, out in ((CARRIAGE_LEFT - 0.004, -1), (UNITS_X + 0.014, 1)):
        a, b = sorted((x, x + out * 0.0018))
        m.prism(part, "brass", cap, a, b, bevel=0.0006)
        for y, z in ((0.048, -0.064), (0.013, -0.092)):
            m.screw(part, (x + out * 0.0018, y, z), (out, 0, 0), 0.0032)
    # A brass lip along the front edge.
    m.box(part, "brass", CARRIAGE_LEFT - 0.002, UNITS_X + 0.012, 0.0228, 0.0262, -0.1056, -0.1036, bevel=0.0007)
    # A frame around each window, lying on the sloping face.
    tilt = math.radians(39.3)
    for count, units_x in ((8, UNITS_X), (4, UNITS_X - (8 + 0.55) * PITCH)):
        half = count * PITCH / 2
        cx = units_x - (count - 1) * PITCH / 2

        def on_slope(x, up, out):
            # "up" runs up the slope and "out" stands off it, towards the reader.
            return (cx + x, 0.041 + up * math.cos(tilt) + out * math.sin(tilt),
                    -0.087 + up * math.sin(tilt) - out * math.cos(tilt))

        def plate(surface, x0, x1, up0, up1, out0, out1, bevel):
            points = [on_slope(x, u, o) for x in (x0, x1) for u in (up0, up1) for o in (out0, out1)]
            faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
            m.solid(part, surface, points, faces, bevel)

        plate("ink", -half, half, -0.0122, 0.0122, 0.0002, 0.0006, 0)
        for up0, up1 in ((0.012, 0.0158), (-0.0158, -0.012)):
            plate("brass", -half - 0.0042, half + 0.0042, up0, up1, 0, 0.0028, 0.0009)
        for x0, x1 in ((-half - 0.0042, -half), (half, half + 0.0042)):
            plate("brass", x0, x1, -0.012, 0.012, 0, 0.0028, 0.0009)
        for x in (-half - 0.0021, half + 0.0021):
            for up in (-0.0139, 0.0139):
                m.dome(part, "steel", on_slope(x, up, 0.0028), (0, math.sin(tilt), -math.cos(tilt)), 0.0017)
    # The decimal point of the result.
    m.dome(part, "red", (UNITS_X - 3.5 * PITCH, 0.0262, -0.1045), (0, 0, -1), 0.0028, 0.0022)


def shift_key(m):
    x = CARRIAGE_LEFT + 0.012
    m.lathe("ShiftKey", "brass", (x, 0.012, -0.1038), (0, 0, -1), [(0.0092, 0), (0.0092, 0.0018), (0.0078, 0.0028)], 20)
    m.lathe("ShiftKey", "red", (x, 0.012, -0.106), (0, 0, -1),
            [(0.0066, 0), (0.0068, 0.0052), (0.0058, 0.0072), (0.0035, 0.0082)], 20)


def wing(m, part, side):
    """A butterfly nut on a short shaft, built around where it meets the carriage. side is -1 or 1."""
    m.rod(part, "steel", (0, 0, 0), (side * 0.009, 0, 0), 0.0033, 10)
    m.lathe(part, "brass", (side * 0.0055, 0, 0), (side, 0, 0), [(0.0044, 0), (0.0058, 0.0016), (0.0058, 0.0052), (0.0036, 0.0064)], 14)
    for way in (-1, 1):
        blade = [(way * 0.0035, -0.0024)]
        blade += [(way * (0.0105 + 0.0048 * math.cos(math.radians(a))), 0.0052 * math.sin(math.radians(a)))
                  for a in range(-110, 111, 22)]
        blade.append((way * 0.0035, 0.0024))
        a, b = sorted((side * 0.0075, side * 0.0108))
        m.prism(part, "brass", blade, a, b, bevel=0.0008)


def crank(m):
    part = "Crank"
    m.lathe(part, "steel", (0, 0, 0), (1, 0, 0), [(0.0135, 0), (0.0135, 0.004), (0.0105, 0.0055), (0.0105, 0.0095)], 24)
    m.lathe(part, "steel", (0.016, 0, 0), (1, 0, 0), [(0.0065, 0), (0.0065, 0.0042), (0.0048, 0.0052)], 6, bevel=0.0005)
    # A tapered arm with round ends.
    arm = circle(0, 0, 0.008, -90, 90, 8) + circle(-0.070, 0, 0.0064, 90, 270, 8)
    m.prism(part, "steel", arm, 0.0098, 0.0158, bevel=0.0012)
    handle = (0.0158, -0.070, 0)
    m.lathe(part, "brass", handle, (1, 0, 0), [(0.0086, 0), (0.0086, 0.004), (0.0074, 0.0052)], 18)
    m.lathe(part, "wood", (0.0208, -0.070, 0), (1, 0, 0),
            [(0.0074, 0), (0.0092, 0.006), (0.0101, 0.017), (0.0092, 0.028), (0.0076, 0.035)], 20)
    m.lathe(part, "brass", (0.0556, -0.070, 0), (1, 0, 0), [(0.0082, 0), (0.0088, 0.0022), (0.0074, 0.0062), (0.004, 0.0084)], 18)
    m.screw(part, (0.064, -0.070, 0), (1, 0, 0), 0.0032)


def lever(m, part="Lever", surface="pointer"):
    """An arrow that lies level with its digit, built pointing straight at the reader."""
    near, far = -(RADIUS + 0.002), -(RADIUS + 0.0006)
    outline = [(-0.0082, 0.0054), (-0.004, 0.0054), (0.0058, 0), (-0.004, -0.0054), (-0.0082, -0.0054), (-0.0062, 0)]
    m.prism(part, surface, outline, near, far, axis="z", bevel=0.0004)
    m.dome(part, "steel", (-0.0042, 0, near), (0, 0, -1), 0.0016)


def dial(m):
    """A number drum around its own axis, with a knurled ring at each end."""
    m.lathe("Dial", "ivory", (-0.0096, 0, 0), (1, 0, 0), [(DIAL_RADIUS, 0), (DIAL_RADIUS, 0.0192)], 40)
    for start in (-0.0112, 0.0096):
        m.lathe("Dial", "steel", (start, 0, 0), (1, 0, 0),
                [(DIAL_RADIUS - 0.0006, 0), (DIAL_RADIUS + 0.0009, 0.0004), (DIAL_RADIUS + 0.0009, 0.0012),
                 (DIAL_RADIUS - 0.0006, 0.0016)], 40)


def calculator():
    m = Model("calculator")
    housing(m)
    carriage(m)
    shift_key(m)
    wing(m, "WingTurns", -1)
    wing(m, "WingResult", 1)
    crank(m)
    lever(m)
    lever(m, "LeverRed", "pointer_red")
    dial(m)
    return m


# ---- The desk.

BOARD, FRONT, TOP, DESK_TOP, DECK = -3.745, -3.40, 0.27, -0.536, -1.82
LEFT, RIGHT, LAMP_AT = -16.34, -15.50, -15.92


def here(x, y, z):
    """A place in the turret's space, as one in the calculator's."""
    return (z - DESK_AT[2], y - DESK_AT[1], DESK_AT[0] - x)


class Desk(Model):
    """The desk is easier to lay out in the turret's space, where the reader stands towards +x."""

    def wbox(self, surface, x0, x1, y0, y1, z0, z1, bevel=0.0022):
        a, b = here(x0, y0, z0), here(x1, y1, z1)
        lo = [min(a[i], b[i]) for i in range(3)]
        hi = [max(a[i], b[i]) for i in range(3)]
        self.box("Desk", surface, lo[0], hi[0], lo[1], hi[1], lo[2], hi[2], bevel)

    def wrod(self, surface, a, b, radius, segments=16):
        self.rod("Desk", surface, here(*a), here(*b), radius, segments)

    def wlathe(self, surface, origin, axis, profile, segments=24):
        towards = Vector(here(*[origin[i] + axis[i] for i in range(3)])) - Vector(here(*origin))
        self.lathe("Desk", surface, here(*origin), towards, profile, segments)

    def wdome(self, surface, centre, normal, radius):
        towards = Vector(here(*[centre[i] + normal[i] for i in range(3)])) - Vector(here(*centre))
        self.dome("Desk", surface, here(*centre), towards, radius)

    def wmarker(self, prop, centre, main=(0, 1, 0), side=(1, 0, 0), size=1.0):
        def turned(v):
            return tuple(Vector(here(*v)) - Vector(here(0, 0, 0)))
        self.marker(prop, here(*centre), turned(main), turned(side), size)


def posts(d):
    for z in (LEFT + 0.02, RIGHT - 0.02):
        x = BOARD - 0.008
        d.wrod("paint", (x, DECK, z), (x, TOP + 0.02, z), 0.022)
        # Flange bolted to the deck.
        d.wlathe("paint", (x, DECK, z), (0, 1, 0), [(0.062, 0), (0.062, 0.012), (0.056, 0.015), (0.033, 0.015),
                                                     (0.029, 0.04), (0.023, 0.044)])
        for dx in (-0.038, 0.038):
            for dz in (-0.028, 0.028):
                d.wmarker("nut", (x + dx, DECK + 0.021, z + dz), size=0.30)
        # Joint collars, and a brass finial on top.
        for y in (DECK + 0.20, DESK_TOP - 0.075, DESK_TOP + 0.05, TOP - 0.006):
            d.wlathe("steel", (x, y - 0.012, z), (0, 1, 0), [(0.0222, 0), (0.028, 0.003), (0.028, 0.021), (0.0222, 0.024)])
        d.wlathe("brass", (x, TOP + 0.02, z), (0, 1, 0),
                 [(0.028, 0), (0.028, 0.008), (0.016, 0.012), (0.02, 0.022), (0.022, 0.03), (0.016, 0.04), (0.006, 0.045)])
    x = BOARD - 0.008
    d.wrod("paint", (x, TOP - 0.006, LEFT + 0.02), (x, TOP - 0.006, RIGHT - 0.02), 0.015)
    d.wrod("steel", (x, DECK + 0.20, LEFT + 0.02), (x, DECK + 0.20, RIGHT - 0.02), 0.013)


def board(d):
    z0, z1 = LEFT + 0.038, RIGHT - 0.038
    y0, y1 = DESK_TOP, TOP - 0.012
    d.wbox("paint", BOARD - 0.014, BOARD - 0.002, y0, y1, z0, z1, 0.001)
    # A raised frame, riveted.
    for za, zb in ((z0, z0 + 0.032), (z1 - 0.032, z1)):
        d.wbox("paint", BOARD - 0.002, BOARD + 0.004, y0, y1, za, zb)
    for ya, yb in ((y1 - 0.022, y1), (y0 + 0.036, y0 + 0.068)):
        d.wbox("paint", BOARD - 0.002, BOARD + 0.004, ya, yb, z0 + 0.032, z1 - 0.032)
    for i in range(8):
        y = y0 + 0.11 + i * (y1 - y0 - 0.135) / 7
        for z in (z0 + 0.016, z1 - 0.016):
            d.wdome("steel", (BOARD + 0.004, y, z), (1, 0, 0), 0.0058)
    for i in range(7):
        z = z0 + 0.09 + i * (z1 - z0 - 0.18) / 6
        d.wdome("steel", (BOARD + 0.004, y0 + 0.052, z), (1, 0, 0), 0.0058)
    for y in (y0 + 0.052, y1 - 0.011):
        for z in (z0 + 0.016, z1 - 0.016):
            d.wmarker("nut", (BOARD + 0.009, y, z), main=(1, 0, 0), side=(0, 1, 0), size=0.36)


def nameplate(d):
    d.wbox("brass", BOARD - 0.002, BOARD + 0.006, TOP - 0.080, TOP - 0.022, -16.146, -15.854, 0.003)
    d.wbox("ink", BOARD + 0.004, BOARD + 0.0085, TOP - 0.074, TOP - 0.028, -16.139, -15.861, 0.0015)
    for y in (TOP - 0.067, TOP - 0.035):
        for z in (-16.131, -15.869):
            d.wdome("brass", (BOARD + 0.0085, y, z), (1, 0, 0), 0.0036)
    d.wmarker("nameplate", (BOARD + 0.0096, TOP - 0.051, -16.0))


def top(d):
    z0, z1 = LEFT + 0.036, RIGHT - 0.036
    # Three oak planks along the desk.
    width = (FRONT - 0.016 - BOARD) / 3
    for i in range(3):
        x0 = BOARD + i * width
        d.wbox("wood", x0 + 0.0008, x0 + width - 0.0008, DESK_TOP - 0.028, DESK_TOP, z0, z1, 0.0024)
    # A rounded brass nosing that stands proud of the planks.
    nosing = [(0.0, -0.040), (0.010, -0.038), (0.016, -0.028), (0.016, -0.001), (0.011, 0.007), (0.004, 0.008), (0.0, 0.004)]
    a, b = here(FRONT - 0.016, DESK_TOP, z0), here(FRONT - 0.016, DESK_TOP, z1)
    outline = [(DESK_TOP - DESK_AT[1] + up, a[2] - out) for out, up in nosing]
    d.prism("Desk", "brass", outline, min(a[0], b[0]), max(a[0], b[0]), bevel=0.0008)
    # Steel cheeks at the ends, with rounded front corners.
    for z in (z0 - 0.007, z1 + 0.007):
        cheek = [(BOARD, DESK_TOP - 0.062), (FRONT - 0.03, DESK_TOP - 0.062), (FRONT - 0.006, DESK_TOP - 0.05),
                 (FRONT + 0.004, DESK_TOP - 0.02), (FRONT + 0.002, DESK_TOP + 0.012), (FRONT - 0.012, DESK_TOP + 0.022),
                 (FRONT - 0.06, DESK_TOP + 0.026), (BOARD, DESK_TOP + 0.026)]
        points = [(DESK_AT[0] - x, y - DESK_AT[1]) for x, y in cheek]
        outline = [(y, depth) for depth, y in points]
        d.prism("Desk", "paint", outline, z - DESK_AT[2] - 0.0065, z - DESK_AT[2] + 0.0065, bevel=0.0018)
        out = -1 if z < LAMP_AT else 1
        for x in (BOARD + 0.05, FRONT - 0.04):
            d.wdome("steel", (x, DESK_TOP - 0.032, z + out * 0.0065), (0, 0, out), 0.007)


def gussets(d):
    # Open triangular brackets under the top.
    for z in (LEFT + 0.085, RIGHT - 0.085):
        a = (BOARD, DESK_TOP - 0.062)
        b = (BOARD, DESK_TOP - 0.36)
        c = (FRONT - 0.07, DESK_TOP - 0.062)
        for start, end in ((a, b), (b, c), (a, c)):
            sx, sy = start
            ex, ey = end
            dx, dy = ex - sx, ey - sy
            length = math.hypot(dx, dy)
            nx, ny = -dy / length * 0.012, dx / length * 0.012
            bar = [(sx + nx, sy + ny), (ex + nx, ey + ny), (ex - nx, ey - ny), (sx - nx, sy - ny)]
            outline = [(y - DESK_AT[1], DESK_AT[0] - x) for x, y in bar]
            d.prism("Desk", "paint", outline, z - DESK_AT[2] - 0.006, z - DESK_AT[2] + 0.006, bevel=0.0018)
        for x, y in (a, b, c):
            d.wmarker("nut", (x + (0.012 if x == BOARD else -0.006), y + (0.008 if y < DESK_TOP - 0.1 else -0.004), z),
                      main=(0, 0, 1), side=(0, 1, 0), size=0.42)


def drawer(d):
    y0, y1 = DESK_TOP - 0.150, DESK_TOP - 0.032
    d.wbox("paint", -3.722, -3.446, y0 + 0.006, y1, -16.122, -15.718)
    d.wbox("paint", -3.446, -3.428, y0, y1, -16.136, -15.704, 0.004)
    d.wbox("paint", -3.428, -3.424, y0 + 0.018, y1 - 0.018, -16.116, -15.724, 0.0018)
    # A brass cup pull and a keyhole.
    mid = (y0 + y1) / 2
    d.wbox("brass", -3.426, -3.406, mid + 0.003, mid + 0.015, -15.958, -15.882, 0.0055)
    d.wbox("brass", -3.426, -3.421, mid - 0.016, mid + 0.016, -15.962, -15.878, 0.0016)
    for z in (-15.954, -15.886):
        d.wdome("steel", (-3.421, mid - 0.009, z), (1, 0, 0), 0.0034)
    d.wlathe("brass", (-3.424, mid, -15.775), (1, 0, 0), [(0.0105, 0), (0.0105, 0.0022), (0.0075, 0.0035)], 18)
    d.wbox("ink", -3.421, -3.4202, mid - 0.0062, mid + 0.0046, -15.7764, -15.7736, 0)


def lamp_mount(d):
    """An arched plate standing above the board, which the lamp is bolted to."""
    outline = [(LAMP_AT - 0.078, TOP - 0.02), (LAMP_AT + 0.078, TOP - 0.02)]
    outline += [(LAMP_AT + 0.078 * math.cos(math.radians(a)), TOP + 0.072 + 0.078 * math.sin(math.radians(a)))
                for a in range(0, 181, 15)]
    points = [(z - DESK_AT[2], y - DESK_AT[1]) for z, y in outline]
    depth = DESK_AT[0] - BOARD
    d.prism("Desk", "paint", points, depth + 0.012, depth + 0.001, axis="z", bevel=0.002)
    d.wmarker("lamp", (BOARD, TOP + 0.078, LAMP_AT), size=0.62)
    d.wmarker("light", (-3.42, TOP - 0.03, LAMP_AT))


def pencil_can(d):
    can = (-3.659, DESK_TOP + 0.052, -15.619)
    d.wmarker("can", can, main=(0, 1, 0), side=(1, 0, 0), size=0.66)
    bottom = Vector((can[0], DESK_TOP + 0.006, can[2]))
    # Each stands a third of the way round and leans out a little, far enough in to clear the can's wall.
    for prop, degrees in (("pencil_red", 20), ("pencil_yellow", 140), ("pencil_white", 260)):
        out = Vector((math.cos(math.radians(degrees)), 0, math.sin(math.radians(degrees))))
        main = (out * 0.1 + Vector((0, 1, 0))).normalized()
        middle = bottom + out * 0.010 + main * 0.088
        d.wmarker(prop, tuple(middle), main=tuple(main), side=(1, 0, 0))
    d.wmarker("compass", (-3.547, DESK_TOP + 0.008, -15.692), main=(-0.82, 0, 0.57), side=(0, 1, 0), size=0.72)


def desk():
    d = Desk("desk")
    posts(d)
    board(d)
    nameplate(d)
    top(d)
    gussets(d)
    drawer(d)
    lamp_mount(d)
    pencil_can(d)
    return d


# ---- The book's holder and the guide's peg.

def holder():
    """The brass pocket the firing tables rest in, in the book's space."""
    m = Model("holder")
    side = 0.245 * 0.6 + 0.022
    back = [(x, y) for x, y in rounded(-side - 0.004, side + 0.004, -0.228, -0.058, 0.02)]
    m.prism("Holder", "brass", back, 0.008, 0.014, axis="z", bevel=0.0012)
    m.box("Holder", "brass", -side, side, -0.227, -0.206, -0.034, 0.012)
    front = rounded(-side - 0.002, side + 0.002, -0.228, -0.150, 0.01)
    m.prism("Holder", "brass", front, -0.036, -0.030, axis="z", bevel=0.0012)
    m.rod("Holder", "brass", (-side + 0.008, -0.150, -0.033), (side - 0.008, -0.150, -0.033), 0.0048)
    for x0, x1 in ((-side - 0.004, -side), (side, side + 0.004)):
        cheek = [(-0.228, -0.036), (-0.145, -0.036), (-0.135, -0.028), (-0.07, 0.008), (-0.07, 0.012), (-0.228, 0.012)]
        m.prism("Holder", "brass", cheek, x0, x1, bevel=0.001)
    for x in (-side + 0.014, side - 0.014):
        for y in (-0.214, -0.162):
            m.dome("Holder", "steel", (x, y, -0.036), (0, 0, -1), 0.0052)
        m.dome("Holder", "steel", (x, -0.074, 0.008), (0, 0, -1), 0.0052)
    # Spacer back to the desk's board.
    m.box("Holder", "steel", -0.045, 0.045, -0.2, -0.085, 0.014, 0.046, bevel=0.002)
    return m


def peg():
    """The hook the guide's clipboard hangs on, in the guide's space."""
    m = Model("peg")
    m.lathe("Peg", "brass", (0, 0.182, 0.086), (0, 0, -1), [(0.022, 0), (0.022, 0.004), (0.013, 0.007), (0.0075, 0.01)], 20)
    m.rod("Peg", "brass", (0, 0.182, 0.08), (0, 0.182, 0.018), 0.0065)
    # The end stays behind the clipboard's board.
    m.lathe("Peg", "brass", (0, 0.182, 0.02), (0, 0, -1), [(0.0065, 0), (0.0105, 0.004), (0.0095, 0.009), (0.004, 0.012)], 18)
    for angle in (45, 135, 225, 315):
        a = math.radians(angle)
        m.screw("Peg", (0.016 * math.cos(a), 0.182 + 0.016 * math.sin(a), 0.082), (0, 0, -1), 0.0032)
    return m


def cloth_columns(left, right, count):
    """Where a row's points are across the canvas. One column of every row is at the notch."""
    before = [left + (NOTCH_Z - left) * j / LEFT_COLUMNS for j in range(LEFT_COLUMNS)]
    after = count - LEFT_COLUMNS - 1
    return before + [NOTCH_Z + (right - NOTCH_Z) * j / after for j in range(after + 1)]


def cloth_x(y, z):
    """How far towards the reader the canvas stands at a point, in the turret's space."""
    def along(row):
        _, left, right, values = row
        across = cloth_columns(left, right, len(values))
        first = 0
        while first < len(values) - 2 and z > across[first + 1]:
            first += 1
        share = min(max((z - across[first]) / (across[first + 1] - across[first]), 0), 1)
        return values[first] + (values[first + 1] - values[first]) * share

    for below, above in zip(ROWS, ROWS[1:]):
        if y <= above[0]:
            share = min(max((y - below[0]) / (above[0] - below[0]), 0), 1)
            return along(below) + (along(above) - along(below)) * share
    return along(ROWS[-1])


def in_computer(x, y, z):
    """A place in the turret's space, as one in the computer's."""
    return (x - COMPUTER_AT[0], y - COMPUTER_AT[1], z - COMPUTER_AT[2])


def behind(front, rows, columns, thickness):
    """The other side of a sheet: each point moved back square to the cloth, which is steep near its edges."""
    def at(i, j):
        return Vector(front[min(max(i, 0), rows - 1) * columns + min(max(j, 0), columns - 1)])

    points = []
    for i in range(rows):
        for j in range(columns):
            normal = (at(i, j + 1) - at(i, j - 1)).cross(at(i + 1, j) - at(i - 1, j)).normalized()
            if normal.x < 0:
                normal = -normal
            points.append(tuple(at(i, j) - normal * thickness))
    return points


def cloth(m):
    """The canvas as a closed sheet 4 mm thick, its edges turned back a little."""
    columns, rows = len(ROWS[0][3]), len(ROWS)
    front = []
    for i, (y, left, right, values) in enumerate(ROWS):
        first = LEFT_COLUMNS if y > NOTCH_Y else 0
        for j, (x, z) in enumerate(zip(values, cloth_columns(left, right, columns))):
            turned_back = 0.025 if j in (first, columns - 1) or i == rows - 1 else 0
            front.append(in_computer(x - turned_back, y, z))
    points = front + behind(front, rows, columns, 0.004)
    back = len(front)

    sheet = []
    for i in range(rows - 1):
        for j in range(columns - 1):
            if j < LEFT_COLUMNS and ROWS[i + 1][0] > NOTCH_Y:
                continue
            a = i * columns + j
            sheet.append((a, a + 1, a + columns + 1, a + columns))
    faces = list(sheet) + [tuple(back + k for k in reversed(quad)) for quad in sheet]
    # An edge of the sheet is a side of one face only.
    sides = {(quad[k], quad[(k + 1) % 4]) for quad in sheet for k in range(4)}
    faces += [(b, a, back + a, back + b) for a, b in sorted(sides) if (b, a) not in sides]
    m.solid("Canvas", "canvas", points, faces)


def ropes(m):
    """Two ropes across and one down, lying on the cloth and going back round its edges."""
    lie = 0.010

    for height, sag in ((-0.03, 0.012), (-0.60, -0.018)):
        points = []
        for k in range(61):
            y = height + sag * math.sin(math.pi * k / 60)
            row = min(ROWS, key=lambda r: abs(r[0] - height))
            left = NOTCH_Z if height > NOTCH_Y else row[1]
            z = left + (row[2] - left) * k / 60
            points.append((cloth_x(y, z) + lie, y, z))
        first, last = points[0], points[-1]
        points = [(first[0] - 0.09, first[1], first[2] - 0.012)] + points + [(last[0] - 0.09, last[1], last[2] + 0.012)]
        m.tube("Canvas", "rope", [in_computer(*p) for p in points], 0.006)

    bottom, top = ROWS[0][0], ROWS[-1][0]
    points = []
    for k in range(61):
        y = top - (top - bottom) * k / 60
        z = -17.0 + 0.01 * math.sin(k / 9)
        points.append((cloth_x(y, z) + lie, y, z))
    first, last = points[0], points[-1]
    points = [(first[0] - 0.09, first[1] + 0.012, first[2])] + points + [(last[0] - 0.09, last[1] - 0.012, last[2])]
    m.tube("Canvas", "rope", [in_computer(*p) for p in points], 0.006)


def canvas():
    """What covers the computer until it is delivered."""
    m = Model("canvas")
    cloth(m)
    ropes(m)
    # High Command's notice: its middle, the way it faces and the way up on it.
    m.marker("notice", in_computer(-3.3904, -0.25, -17.0), (0.9511, 0.3086, 0.0162), (-0.309, 0.9498, 0.0498))
    return m


def build():
    return [calculator(), desk(), holder(), peg(), canvas()]


def to_objects(model, collection):
    """One Blender object for each part and surface, with sharp edges marked so that flat faces stay flat."""
    merged = {}
    for part, surface, bm in model.meshes:
        merged.setdefault((part, surface), []).append(bm)
    objects = []
    for (part, surface), pieces in merged.items():
        target = bmesh.new()
        for bm in pieces:
            mesh = bpy.data.meshes.new("piece")
            bm.to_mesh(mesh)
            target.from_mesh(mesh)
            bpy.data.meshes.remove(mesh)
        for face in target.faces:
            face.smooth = True
        for edge in target.edges:
            edge.smooth = len(edge.link_faces) == 2 and edge.calc_face_angle(0) < math.radians(35)
        mesh = bpy.data.meshes.new(f"{model.name} {part} {surface}")
        target.to_mesh(mesh)
        target.free()
        obj = bpy.data.objects.new(mesh.name, mesh)
        obj["part"] = part
        obj["surface"] = surface
        collection.objects.link(obj)
        objects.append(obj)
    return objects
