"""The buildings people know a city by. Each takes a Shape and draws around (x, z); sizes are far larger than life."""
import math
from shapes import STONE, PALE, BRICK, SLATE, COPPER, IRON, GOLD, SOOT

SANDSTONE, DARK_STONE, RED_ROOF = (0.74, 0.61, 0.40), (0.34, 0.32, 0.30), (0.44, 0.25, 0.20)


def around(x, z, yaw):
    """Turns (along, across) into map positions for something standing at (x, z)."""
    c, k = math.cos(yaw), math.sin(yaw)
    return lambda a, b: (x + a * c + b * k, z - a * k + b * c)


def eiffel(s, x, z, h=0.92):
    half = lambda t: 0.125 * (1 - t) ** 2.3 + 0.006  # t = 0 at the ground, 1 at the top
    levels = [0, 0.09, 0.19, 0.30, 0.43, 0.57, 0.72, 0.87, 1.0]
    at = lambda t, a, b, in_x=0.0, in_z=0.0: (x + a * (half(t) - in_x), t * h, z + b * (half(t) - in_z))
    corners = ((1, 1), (-1, 1), (-1, -1), (1, -1))
    for lo, hi in zip(levels, levels[1:]):
        thick = 0.0085 * (1 - lo) + 0.0035
        for a, b in corners:
            s.bar(at(lo, a, b), at(hi, a, b), thick, IRON)
            if lo < 0.19:  # below the first floor each corner is a leg of its own
                w0, w1 = half(lo) * 0.42, half(hi) * 0.42
                s.bar(at(lo, a, b, w0), at(hi, a, b, w1), thick * 0.8, IRON)
                s.bar(at(lo, a, b, 0, w0), at(hi, a, b, 0, w1), thick * 0.8, IRON)
                s.bar(at(lo, a, b), at(hi, a, b, w1), thick * 0.5, IRON)
                s.bar(at(lo, a, b), at(hi, a, b, 0, w1), thick * 0.5, IRON)
        if lo >= 0.19:
            for p, q in zip(corners, corners[1:] + corners[:1]):
                s.bar(at(lo, *p), at(hi, *q), 0.0028, IRON)
                s.bar(at(lo, *q), at(hi, *p), 0.0028, IRON)
    for t, extra in ((0.19, 0.014), (0.43, 0.010), (0.90, 0.006)):
        s.box(x, t * h - 0.007, z, 2 * (half(t) + extra), 0.016, 2 * (half(t) + extra), IRON)
    s.cylinder(x, h, z, 0.006, 0.001, 0.06, IRON, 5)


def cathedral(s, x, z, towers=2, spire=0.5, hall=0.16, length=0.30, yaw=0.0, roof=SLATE, wall=STONE, cap="spire", crossing=0.0):
    """A nave with aisles and one or two west towers; cap = spire, flat or onion."""
    at = around(x, z, yaw)
    s.gable(*spot(at(0.03, 0)), length, hall, 0.10, wall, roof, yaw, 1.5, lit=1)
    s.box(*spot(at(0.03, 0)), length * 0.95, hall * 0.5, 0.17, wall, yaw, roof)
    s.gable(*spot(at(0.07, 0)), 0.20, hall, 0.08, wall, roof, yaw + math.pi / 2, 1.5)
    for i in range(6):  # buttresses
        for side in (1, -1):
            s.box(*spot(at((i / 5 - 0.35) * length * 0.8, side * 0.09)), 0.010, hall * 0.72, 0.022, wall, yaw, taper=0.6)
    for side in ((1, -1) if towers == 2 else (0,)):
        px, pz = at(-length / 2 + 0.01, side * 0.055)
        wide = 0.072 if towers == 2 else 0.09
        body = spire * (0.55 if cap == "spire" else 0.9)
        s.box(px, 0, pz, wide, body, wide, wall, yaw, taper=0.92)
        if cap == "spire":
            s.cylinder(px, body, pz, wide * 0.62, 0, spire * 0.5, roof, 8, yaw + 0.39)
            for a, b in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
                s.cylinder(px + a * wide * 0.4, body, pz + b * wide * 0.4, 0.009, 0, 0.05, wall, 5)
        elif cap == "onion":
            s.dome(px, body, pz, wide * 0.55, COPPER, 10, 1.3)
        else:
            s.box(px, body, pz, wide * 1.05, 0.012, wide * 1.05, wall, yaw)
    if crossing:
        tx, tz = at(0.07, 0)
        s.cylinder(tx, hall + 0.06, tz, 0.018, 0, crossing, roof, 6)


def spot(p):
    """A place on the ground as x, y, z."""
    return p[0], 0, p[1]


def domed(s, x, z, r=0.085, h=0.20, colour=COPPER, wings=0.16, yaw=0.0, wall=PALE):
    """A great domed church or palace."""
    s.gable(x, 0, z, wings * 2, h * 0.55, r * 1.3, wall, SLATE, yaw, 0.6, lit=1)
    s.gable(x, 0, z, wings * 1.4, h * 0.55, r * 1.3, wall, SLATE, yaw + math.pi / 2, 0.6)
    s.box(x, 0, z, r * 2.1, h * 0.75, r * 2.1, wall, yaw)
    s.cylinder(x, h * 0.75, z, r * 0.95, r * 0.95, h * 0.35, wall, 14)
    for i in range(14):
        a = math.tau * i / 14
        s.cylinder(x + r * 1.02 * math.cos(a), h * 0.75, z + r * 1.02 * math.sin(a), 0.006, 0.006, h * 0.33, wall, 4)
    s.dome(x, h * 1.1, z, r * 0.98, colour, 14, 1.1)


def big_ben(s, x, z):
    """The Palace of Westminster with its clock tower at the near end."""
    s.gable(x + 0.13, 0, z, 0.26, 0.085, 0.07, SANDSTONE, SLATE, 0, 1.0, lit=1)
    s.box(x + 0.27, 0, z, 0.065, 0.24, 0.065, SANDSTONE)
    for a, b in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        s.cylinder(x + 0.27 + a * 0.03, 0.24, z + b * 0.03, 0.008, 0, 0.05, SLATE, 5)
    x -= 0.03
    s.box(x, 0, z, 0.055, 0.36, 0.055, SANDSTONE)
    s.box(x, 0.36, z, 0.066, 0.07, 0.066, PALE)
    for dx, dz in ((0.034, 0), (-0.034, 0), (0, 0.034), (0, -0.034)):
        s.box(x + dx, 0.375, z + dz, 0.040 if dz else 0.002, 0.04, 0.040 if dx else 0.002, (1.0, 0.9, 0.6, 0.0))
    s.cylinder(x, 0.43, z, 0.046, 0, 0.15, SLATE, 4, math.pi / 4)


def tower_bridge(s, x, z, yaw=0.0):
    at = around(x, z, yaw)
    for a in (-0.08, 0.08):
        px, pz = at(a, 0)
        s.box(px, 0, pz, 0.045, 0.19, 0.045, STONE, yaw)
        s.cylinder(px, 0.19, pz, 0.036, 0, 0.07, SLATE, 4, yaw + math.pi / 4)
    s.box(x, 0.035, z, 0.34, 0.012, 0.04, DARK_STONE, yaw)
    s.box(x, 0.14, z, 0.12, 0.014, 0.02, (0.35, 0.45, 0.55), yaw)


def brandenburg_gate(s, x, z, yaw=0.0):
    at = around(x, z, yaw)
    for i in range(6):
        for b in (-0.028, 0.028):
            s.cylinder(*spot(at(-0.115 + i * 0.046, b)), 0.011, 0.010, 0.13, PALE, 8)
    s.box(x, 0.13, z, 0.27, 0.035, 0.085, PALE, yaw)
    s.box(x, 0.165, z, 0.13, 0.025, 0.07, PALE, yaw)
    for i in range(4):  # the quadriga
        px, pz = at(-0.024 + i * 0.016, 0.012)
        s.box(px, 0.19, pz, 0.007, 0.028, 0.026, COPPER, yaw)
    px, pz = at(0, -0.012)
    s.cylinder(px, 0.19, pz, 0.010, 0.004, 0.055, COPPER, 6)


def town_hall(s, x, z, h=0.52, yaw=0.0, wall=STONE):
    """A Gothic hall with a belfry in the middle, as in Brussels and Ypres."""
    at = around(x, z, yaw)
    s.gable(x, 0, z, 0.34, 0.13, 0.10, wall, SLATE, yaw, 1.4, lit=1)
    s.box(x, 0, z, 0.068, h * 0.6, 0.068, wall, yaw, taper=0.9)
    s.cylinder(x, h * 0.6, z, 0.042, 0, h * 0.45, SLATE, 8)
    for a in (-0.165, 0.165):
        for b in (-0.045, 0.045):
            s.cylinder(*spot(at(a, b)), 0.012, 0.010, 0.19, wall, 6)


def parliament(s, x, z, yaw=0.0):
    """Budapest: a long pinnacled front with a ribbed dome."""
    at = around(x, z, yaw)
    s.gable(x, 0, z, 0.50, 0.12, 0.10, PALE, RED_ROOF, yaw, 1.0, lit=1)
    s.gable(x, 0, z, 0.22, 0.15, 0.10, PALE, RED_ROOF, yaw + math.pi / 2, 1.0)
    for i in range(11):
        for b in (-0.055, 0.055):
            s.cylinder(*spot(at(-0.25 + i * 0.05, b)), 0.007, 0.001, 0.21 if i % 5 else 0.27, PALE, 5)
    s.cylinder(x, 0.15, z, 0.075, 0.072, 0.10, PALE, 12)
    s.dome(x, 0.25, z, 0.074, RED_ROOF, 12, 1.35, False)
    s.cylinder(x, 0.34, z, 0.016, 0, 0.14, GOLD, 6)


def castle(s, x, z):
    """Edinburgh: a keep on its crag."""
    s.cylinder(x, 0, z, 0.17, 0.11, 0.10, (0.36, 0.34, 0.31), 9)
    s.box(x, 0.10, z, 0.13, 0.07, 0.10, STONE)
    for a, b in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        s.cylinder(x + a * 0.065, 0.10, z + b * 0.05, 0.018, 0.018, 0.10, STONE, 8)
    s.box(x + 0.02, 0.17, z, 0.05, 0.07, 0.05, STONE)


def factory(s, x, z, yaw=0.0, stacks=3, w=0.30, tall=0.44):
    at = around(x, z, yaw)
    bays = 5
    for i in range(bays):  # saw-tooth roof with north lights
        px, pz = at((i - (bays - 1) / 2) * w / bays, 0)
        s.box(px, 0, pz, w / bays, 0.075, 0.17, s.shade(BRICK, 0.06), yaw)
        p, q, r, t = s.corners(px, pz, w / bays, 0.17, yaw, 0.075)
        lift = lambda v: (v[0], v[1] + 0.035, v[2])
        s.face([p, q, lift(q)], BRICK)
        s.face([q, r, lift(r), lift(q)], (0.95, 0.72, 0.38, 0.0))
        s.face([r, t, lift(r)], BRICK)
        s.face([t, p, lift(q), lift(r)], SLATE)
    for i in range(stacks):
        px, pz = at(-w * 0.42 + i * 0.075, -0.125)
        h = tall * (1 - 0.14 * i)
        s.cylinder(px, 0, pz, 0.021, 0.012, h, s.shade(BRICK), 9, cap=SOOT)
        s.cylinder(px, h - 0.022, pz, 0.0165, 0.0165, 0.012, PALE, 9)
    px, pz = at(w * 0.36, -0.13)  # gasholder
    s.cylinder(px, 0, pz, 0.052, 0.052, 0.10, (0.34, 0.36, 0.37), 14)
    s.dome(px, 0.10, pz, 0.052, (0.30, 0.32, 0.33), 14, 0.35, False)


def star_fort(s, r, wall=(0.56, 0.46, 0.38)):
    """Vauban's star: sloping ramparts and arrowhead bastions, each with a gun."""
    grass = (0.36, 0.41, 0.24)

    def star(radius, tip, y):
        out = []
        for i in range(5):
            a = math.tau * i / 5
            for turn, k in ((-0.30, 0.78), (-0.17, 0.86), (0.0, tip), (0.17, 0.86), (0.30, 0.78)):
                out.append((radius * k * math.cos(a + turn), y, -radius * k * math.sin(a + turn)))
        return out

    def slope(lo, hi, colour):
        for i in range(len(lo)):
            j = (i + 1) % len(lo)
            s.face([lo[i], lo[j], hi[j], hi[i]], colour)

    ditch = star(r * 1.13, 1.12, 0.002)
    for i in range(len(ditch)):
        s.face([(0, 0.002, 0), ditch[i], ditch[(i + 1) % len(ditch)]], (0.27, 0.31, 0.20))
    crest = star(r * 0.97, 1.18, 0.075)
    slope(star(r, 1.18, 0.001), crest, wall)
    slope(crest, star(r * 0.84, 1.14, 0.080), grass)
    slope(star(r * 0.84, 1.14, 0.080), star(r * 0.72, 1.08, 0.006), grass)
    yard = star(r * 0.72, 1.08, 0.006)
    for i in range(len(yard)):
        s.face([(0, 0.006, 0), yard[i], yard[(i + 1) % len(yard)]], (0.45, 0.42, 0.36))
    for i in range(5):
        a = math.tau * i / 5
        x, z = r * 0.93 * math.cos(a), -r * 0.93 * math.sin(a)
        s.cylinder(x, 0.075, z, 0.022, 0.022, 0.018, SOOT, 8)
        s.bar((x, 0.092, z), (x + 0.05 * math.cos(a), 0.100, z - 0.05 * math.sin(a)), 0.005, SOOT)


def harbour(s, r):
    """The seaward third of a port: basin, quay, cranes, steamers and a lighthouse."""
    z = r * 0.62
    s.box(0, 0.0005, z, r * 1.5, 0.004, r * 0.52, (0.16, 0.30, 0.38))
    s.box(0, 0, z - r * 0.29, r * 1.6, 0.028, 0.05, STONE)
    s.box(-r * 0.70, 0, z, 0.035, 0.028, r * 0.50, STONE)
    for a in (-0.42, -0.02, 0.36):
        s.box(a * r, 0.028, z - r * 0.27, 0.022, 0.07, 0.022, IRON)
        s.bar((a * r, 0.09, z - r * 0.27), (a * r + 0.03, 0.17, z - r * 0.10), 0.0045, IRON)
    for x, dz, k in ((-0.18 * r, 0.04, 1.0), (0.36 * r, 0.14, 0.8)):
        at = z + dz * r
        hull = lambda wide, deep, y: [(x + a * wide * k, y, at + b * deep) for a, b in ((-1, 0), (-0.6, 1), (0.65, 1), (1, 0), (0.65, -1), (-0.6, -1))]
        s.prism(hull(0.100, 0.022, 0.004), hull(0.112, 0.026, 0.034), (0.20, 0.17, 0.17), (0.50, 0.40, 0.28))
        s.box(x, 0.034, at, 0.07 * k, 0.020, 0.026, PALE)
        s.cylinder(x, 0.05, at, 0.010, 0.009, 0.05, (0.62, 0.25, 0.18), 8, cap=SOOT)
    x, z = r * 0.80, z - r * 0.05
    s.cylinder(x, 0, z, 0.030, 0.019, 0.22, PALE, 10)
    s.cylinder(x, 0.08, z, 0.0275, 0.0255, 0.045, (0.66, 0.22, 0.18), 10)
    s.cylinder(x, 0.22, z, 0.016, 0.016, 0.026, (1.0, 0.82, 0.45, 0.0), 8)
    s.cylinder(x, 0.246, z, 0.022, 0, 0.026, SOOT, 8)
