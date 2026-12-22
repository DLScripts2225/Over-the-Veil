"""Crew-served weapons. Each function returns {piece: [parts]}; the "barrel" piece slides back when the gun fires."""
import math
import materials as M
import parts as P
from common import share
from forge import G, add_detail, block, cyl, rivets, slab

BLUE_GREY, FIELD_GREY, IRON_GREY = (0.105, 0.130, 0.150), (0.098, 0.106, 0.080), (0.110, 0.112, 0.108)


def wheel(side, radius, wood, iron, spokes=12, y=None, z=0.0, width=0.075):
    y = radius if y is None else y
    rim = [G(side, y + math.cos(a) * (radius - 0.05), z + math.sin(a) * (radius - 0.05)) for a in (k * math.tau / 28 for k in range(28))]
    tyre = [G(side, y + math.cos(a) * (radius - 0.012), z + math.sin(a) * (radius - 0.012)) for a in (k * math.tau / 28 for k in range(28))]
    out = [share(P.tube("rim", rim, 0.040, wood, 8, closed=True, up=(1, 0, 0)), 300), share(P.tube("tyre", tyre, width * 0.55, iron, 6, closed=True, up=(1, 0, 0), flat=0.9), 260)]
    outer = side + math.copysign(0.10, side)
    out.append(cyl("hub", (side - math.copysign(0.09, side), y, z), (outer, y, z), [(0, 0.075), (0.3, 0.10), (0.7, 0.10), (1, 0.055)], iron, 70, 14))
    for k in range(spokes):
        a = k * math.tau / spokes
        d = (math.cos(a), math.sin(a))
        out.append(cyl("spoke", (side, y + d[0] * 0.07, z + d[1] * 0.07), (side, y + d[0] * (radius - 0.08), z + d[1] * (radius - 0.08)), [(0, 0.026), (1, 0.020)], wood, 16, 7))
    return out


def tilt(z, y, degrees, pivot):
    """Turns a side-view point about `pivot` (z, y), muzzle up."""
    a = math.radians(degrees)
    dz, dy = z - pivot[0], y - pivot[1]
    return pivot[1] + dy * math.cos(a) + dz * math.sin(a), pivot[0] + dz * math.cos(a) - dy * math.sin(a)


def canon75():
    """French 75 mm field gun, Model 1897."""
    paint, iron = M.steel("paint", (0.08, 0.08, 0.08), 0.7, 0.55, paint=BLUE_GREY), M.steel("iron", (0.055, 0.055, 0.060), 0.85, 0.42)
    bright, wood = M.steel("breech", (0.26, 0.26, 0.27), 0.9, 0.30), M.wood("ash", (0.150, 0.130, 0.100))
    out = wheel(-0.78, 0.66, wood, iron) + wheel(0.78, 0.66, wood, iron)
    out.append(cyl("axle", (-0.74, 0.66, 0), (0.74, 0.66, 0), 0.050, iron, 40, 12))
    trail = slab("trail", [(0.18, 0.62), (0.10, 0.80), (-0.35, 0.78), (-2.05, 0.18), (-2.10, 0.06), (-0.30, 0.56)], -0.11, 0.11, paint, 110)
    out.append(add_detail(trail, *(rivets([(x, 0.70, 0.05), (x, 0.70, -0.30), (x, 0.16, -1.95)], 0.12, 0.012, paint, (x, 0, 0)) for x in (-0.112, 0.112))))
    out.append(block("spade", (0.34, 0.30, 0.05), (0, 0.06, -2.10), iron, 30, pitch=0.35))
    out.append(cyl("handspike", (0.0, 0.24, -1.95), (0.0, 0.62, -2.45), 0.022, wood, 24, 7))
    for side in (-1, 1):
        outline = [(-0.62, 0.0), (0.62, 0.0), (0.62, 0.66), (0.48, 0.84), (-0.50, 0.84), (-0.62, 0.66)]
        x0 = 0.12 if side > 0 else -0.68
        shield = block("shield", (0.56, 0.86, 0.012), (x0 + 0.28, 0.98, 0.24), paint, 40, bevel=0.004, pitch=-0.05)
        edge = [(x0 + 0.03, 0.58, 0.27), (x0 + 0.03, 1.38, 0.24), (x0 + 0.53, 1.38, 0.24), (x0 + 0.53, 0.58, 0.27), (x0 + 0.03, 0.58, 0.27)]
        out.append(add_detail(shield, rivets(edge, 0.07, 0.010, paint, (0, 0, 1)), rivets([(a, b, c - 0.03) for a, b, c in edge], 0.07, 0.010, paint, (0, 0, -1))))
        out.append(cyl("stay", (side * 0.42, 0.68, 0.0), (side * 0.42, 1.10, 0.23), 0.014, iron, 16, 6))
        out.append(block("seat", (0.24, 0.03, 0.22), (side * 0.40, 0.62, -0.62), iron, 20))
        out.append(cyl("seatarm", (side * 0.10, 0.60, -0.55), (side * 0.40, 0.60, -0.62), 0.016, iron, 16, 6))
    out.append(cyl("handwheel", (-0.20, 0.92, -0.20), (-0.225, 0.92, -0.20), 0.10, iron, 40, 14))
    out.append(cyl("sight", (-0.17, 1.00, -0.12), (-0.17, 1.28, -0.12), [(0, 0.022), (0.7, 0.022), (0.72, 0.034), (1, 0.034)], bright, 40, 10))
    pivot, up = (0.0, 0.92), 9
    pt = lambda x, y, z: (x, *tilt(z, y, up, pivot))
    out.append(cyl("cradle", pt(0, 0.88, -0.42), pt(0, 0.88, 0.98), 0.095, paint, 60, 14))
    barrel = [cyl("tube", pt(0, 1.02, -0.62), pt(0, 1.02, 1.92), [(0, 0.115), (0.09, 0.115), (0.095, 0.092), (0.42, 0.088), (0.43, 0.074), (0.95, 0.055), (0.955, 0.066), (1, 0.066)], iron, 190, 18),
              cyl("breech", pt(0.02, 1.02, -0.68), pt(0.02, 1.02, -0.60), 0.125, bright, 50, 16), cyl("bore", pt(0, 1.02, 1.915), pt(0, 1.02, 1.925), 0.038, M.steel("bore", (0.003, 0.003, 0.003), 0.1, 1.0), 20, 12),
              cyl("lever", pt(0.10, 1.05, -0.66), pt(0.26, 1.10, -0.66), 0.014, bright, 16, 6)]
    return {"body": out, "barrel": barrel}


def minenwerfer():
    """German 17 cm medium trench mortar on its base plate."""
    paint, iron = M.steel("paint", (0.08, 0.08, 0.08), 0.7, 0.58, paint=FIELD_GREY), M.steel("iron", (0.055, 0.055, 0.060), 0.85, 0.42)
    wood = M.wood("oak", (0.120, 0.080, 0.045))
    bed = block("bed", (0.92, 0.10, 1.25), (0, 0.08, 0.0), paint, 40)
    out = [add_detail(bed, *(rivets([(x, 0.135, -0.58), (x, 0.135, 0.58)], 0.085, 0.012, paint, (0, 1, 0)) for x in (-0.41, 0.41)))]
    out += [block("beam", (1.10, 0.10, 0.14), (0, 0.04, z), wood, 24) for z in (-0.50, 0.0, 0.50)]
    out.append(cyl("turntable", (0, 0.12, 0), (0, 0.19, 0), [(0, 0.42), (0.6, 0.42), (1, 0.36)], iron, 90, 24))
    for side in (-1, 1):
        cheek = slab("cheek", [(-0.34, 0.16), (0.34, 0.16), (0.20, 0.62), (0.06, 0.72), (-0.10, 0.70), (-0.22, 0.50)], side * 0.235, side * 0.275, paint, 50, 0.008)
        out.append(add_detail(cheek, rivets([(side * 0.277, 0.21, -0.28), (side * 0.277, 0.21, 0.28), (side * 0.277, 0.58, 0.17)], 0.07, 0.011, paint, (side, 0, 0))))
        out.append(cyl("trunnion", (side * 0.20, 0.60, 0.0), (side * 0.31, 0.60, 0.0), [(0, 0.055), (0.8, 0.055), (1, 0.040)], iron, 40, 12))
    out.append(cyl("handwheel", (0.33, 0.42, -0.14), (0.355, 0.42, -0.14), 0.12, iron, 44, 16))
    out += [cyl("carryrod", (x, 0.17, -0.70), (x, 0.17, 0.70), 0.020, iron, 24, 8) for x in (-0.50, 0.50)]
    for k in range(3):  # bombs stacked ready beside it
        x, z = 0.78 + 0.0 * k, -0.35 + 0.24 * k
        out.append(cyl("bomb", (x, 0.0, z), (x, 0.52, z), [(0, 0.080), (0.08, 0.086), (0.62, 0.086), (0.86, 0.050), (0.93, 0.024), (1, 0.020)], M.steel("shell", (0.09, 0.09, 0.09), 0.6, 0.5, paint=(0.085, 0.082, 0.060)), 90, 14))
    pivot = (0.0, 0.60)
    pt = lambda x, y, z: (x, *tilt(z, y, 58, pivot))
    out += [cyl("recoil", pt(x, 0.44, -0.34), pt(x, 0.44, 0.40), 0.044, paint, 40, 12) for x in (-0.09, 0.09)]
    barrel = [cyl("tube", pt(0, 0.60, -0.40), pt(0, 0.60, 0.52), [(0, 0.085), (0.04, 0.140), (0.20, 0.140), (0.22, 0.122), (0.90, 0.112), (0.91, 0.128), (1, 0.128)], paint, 170, 20),
              cyl("bore", pt(0, 0.60, 0.515), pt(0, 0.60, 0.528), 0.090, M.steel("bore", (0.003, 0.003, 0.003), 0.1, 1.0), 30, 16)]
    return {"body": out, "barrel": barrel}


def skoda():
    """Skoda 30.5 cm siege mortar on its great steel bed."""
    paint, iron = M.steel("paint", (0.08, 0.08, 0.08), 0.7, 0.55, paint=IRON_GREY), M.steel("iron", (0.055, 0.055, 0.060), 0.85, 0.42)
    bright = M.steel("breech", (0.26, 0.26, 0.27), 0.9, 0.30)
    bed = slab("bed", [(-1.35, 0.0), (1.30, 0.0), (1.30, 0.18), (1.05, 0.34), (-1.10, 0.34), (-1.35, 0.18)], -0.80, 0.80, paint, 80, 0.02)
    out = [add_detail(bed, *(rivets([(x, 0.345, -1.02), (x, 0.345, 0.98)], 0.10, 0.017, paint, (0, 1, 0)) for x in (-0.72, 0.72)), *(rivets([(x, 0.09, -1.28), (x, 0.09, 1.22)], 0.10, 0.017, paint, (x, 0, 0)) for x in (-0.803, 0.803)))]
    out.append(cyl("ring", (0, 0.34, -0.05), (0, 0.44, -0.05), [(0, 0.70), (0.7, 0.70), (1, 0.62)], iron, 110, 28))
    for side in (-1, 1):
        cheek = slab("cheek", [(-1.00, 0.42), (0.75, 0.42), (0.62, 0.72), (0.30, 1.22), (0.08, 1.36), (-0.18, 1.34), (-0.42, 1.10), (-1.00, 0.66)], side * 0.36, side * 0.45, paint, 80, 0.015)
        line = [(side * 0.455, 0.50, -0.90), (side * 0.455, 0.50, 0.62), (side * 0.455, 1.18, 0.24), (side * 0.455, 1.26, -0.12), (side * 0.455, 0.70, -0.88)]
        out.append(add_detail(cheek, rivets(line, 0.085, 0.016, paint, (side, 0, 0))))
        out.append(cyl("trunnion", (side * 0.30, 1.18, 0.05), (side * 0.52, 1.18, 0.05), [(0, 0.12), (0.8, 0.12), (1, 0.09)], iron, 60, 16))
        out.append(cyl("handwheel", (side * 0.52, 0.80, -0.42), (side * 0.55, 0.80, -0.42), 0.19, iron, 50, 18))
        out.append(cyl("rail", (side * 0.74, 0.86, -1.15), (side * 0.74, 0.86, 0.80), 0.016, iron, 20, 6))
        out += [cyl("post", (side * 0.74, 0.32, z), (side * 0.74, 0.86, z), 0.016, iron, 14, 6) for z in (-1.12, -0.15, 0.78)]
    out.append(cyl("crane", (-0.55, 0.40, -1.05), (-0.55, 1.95, -1.15), 0.035, iron, 30, 8))
    out.append(cyl("jib", (-0.55, 1.93, -1.15), (0.05, 2.15, -0.95), 0.028, iron, 24, 8))
    out.append(cyl("shell", (0.05, 1.32, -0.95), (0.05, 2.02, -0.95), [(0, 0.120), (0.05, 0.140), (0.60, 0.140), (0.85, 0.085), (0.96, 0.030), (1, 0.012)], M.steel("shell", (0.12, 0.10, 0.06), 0.6, 0.45), 120, 18))
    pivot = (0.05, 1.18)
    pt = lambda x, y, z: (x, *tilt(z, y, 55, pivot))
    out += [cyl("recoil", pt(0, y, -0.55), pt(0, y, 0.85), 0.105, paint, 60, 14) for y in (0.86, 1.50)]
    barrel = [cyl("tube", pt(0, 1.18, -0.90), pt(0, 1.18, 2.00), [(0, 0.20), (0.03, 0.300), (0.16, 0.300), (0.17, 0.262), (0.45, 0.250), (0.46, 0.225), (0.94, 0.205), (0.945, 0.235), (1, 0.235)], iron, 260, 26),
              cyl("breech", pt(0, 1.18, -0.98), pt(0, 1.18, -0.88), 0.215, bright, 60, 20), cyl("bore", pt(0, 1.18, 1.995), pt(0, 1.18, 2.010), 0.165, M.steel("bore", (0.003, 0.003, 0.003), 0.1, 1.0), 40, 20)]
    return {"body": out, "barrel": barrel}


def vickers():
    """Vickers .303 machine gun on its tripod, with the belt box and condenser can."""
    paint, iron = M.steel("paint", (0.08, 0.08, 0.08), 0.7, 0.55, paint=(0.120, 0.108, 0.062)), M.steel("iron", (0.055, 0.055, 0.060), 0.85, 0.42)
    brass, wood = M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42), M.wood("ash", (0.130, 0.085, 0.045))
    y = 0.52
    ribs = [(0, 0.062), (0.015, 0.068)] + [(0.05 + k * 0.03, 0.068 if k % 2 else 0.060) for k in range(30)] + [(0.985, 0.068), (1, 0.050)]
    out = [cyl("jacket", (0, y, 0.10), (0, y, 0.82), ribs, paint, 260, 16), cyl("muzzle", (0, y - 0.01, 0.82), (0, y - 0.01, 0.94), [(0, 0.022), (0.5, 0.022), (0.55, 0.040), (1, 0.034)], iron, 50, 12),
           block("receiver", (0.105, 0.165, 0.50), (0, y, -0.15), iron, 50), block("feed", (0.20, 0.050, 0.10), (0, y + 0.045, 0.02), brass, 30), block("cover", (0.085, 0.020, 0.42), (0, y + 0.092, -0.17), iron, 20),
           cyl("socket", (0, 0.32, 0.0), (0, y - 0.08, 0.0), [(0, 0.050), (0.6, 0.050), (1, 0.075)], paint, 50, 12)]
    for side in (-1, 1):
        out.append(cyl("grip", (side * 0.055, y - 0.055, -0.44), (side * 0.055, y + 0.065, -0.44), [(0, 0.015), (0.5, 0.021), (1, 0.015)], wood, 30, 8))
        out.append(cyl("leg", (side * 0.03, 0.34, 0.05), (side * 0.40, 0.02, 0.42), [(0, 0.032), (0.7, 0.024), (1, 0.020)], paint, 30, 8))
        out.append(block("foot", (0.10, 0.03, 0.12), (side * 0.41, 0.015, 0.43), iron, 14))
    out += [block("spadeplate", (0.15, 0.020, 0.02), (0, y + 0.068, -0.44), iron, 12), cyl("rearleg", (0, 0.34, -0.03), (0, 0.02, -0.78), [(0, 0.034), (0.7, 0.026), (1, 0.022)], paint, 30, 8),
            block("ammobox", (0.105, 0.20, 0.36), (-0.30, 0.10, 0.02), wood, 40), block("can", (0.17, 0.25, 0.22), (0.42, 0.125, 0.78), paint, 40)]
    belt = P.tube("belt", [G(x, h, 0.02) for x, h in ((-0.10, y + 0.045), (-0.18, y + 0.03), (-0.25, y - 0.10), (-0.29, 0.30), (-0.30, 0.19))], 0.042, M.wool("webbelt", (0.24, 0.20, 0.13), mud_line=0.0), 6, flat=0.25, up=(1, 0, 0.3))
    hose = P.tube("hose", [G(x, h, z) for x, h, z in ((0.02, y - 0.06, 0.74), (0.06, 0.30, 0.78), (0.18, 0.10, 0.82), (0.32, 0.20, 0.80), (0.42, 0.26, 0.78))], 0.014, M.leather("rubber", (0.03, 0.028, 0.026)), 7)
    return {"body": out + [share(belt, 40), share(hose, 50)]}
