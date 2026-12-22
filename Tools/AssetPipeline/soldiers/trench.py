"""The trench kit: sandbags, revetments, duckboards, ladder and dugout door, whole and broken.

Every piece is centred on its own origin with x along the trench, y up and +z towards the men; sizes match TrenchKit.cs.
"""
import math
import random
import bmesh
from mathutils import Vector, noise
import materials as M
import parts as P
from common import share
from forge import G, block, cyl

PANEL_W, PANEL_H, BAG, DUCK = 1.9, 1.55, (0.62, 0.20, 0.36), 1.9


def burlap():
    g = M.Graph("burlap", 0.95, 0.0)
    light, dark = (0.300, 0.245, 0.160), (0.150, 0.118, 0.075)
    base = g.mix(g.ramp(g.noise(7.0, 5.0), 0.32, 0.70), dark, light)
    warp, weft = g.noise(150.0, 1.0, stretch=(0.12, 1.0, 1.0)), g.noise(150.0, 1.0, stretch=(1.0, 0.12, 0.12))
    weave = g.math("MAXIMUM", warp, weft)
    base = g.mix(g.ramp(weave, 0.45, 0.68, 0.55, 0.0), base, tuple(c * 0.45 for c in dark))
    base = g.mix(g.ramp(g.noise(4.5, 7.0), 0.50, 0.68, 0.0, 0.75), base, M.MUD)
    g.bump(g.math("ADD", weave, g.math("MULTIPLY", g.noise(14.0, 3.0), 1.6)), 0.004, 0.8)
    return g.finish(base)


def rusty():
    g = M.Graph("rusty", 0.75, 0.35)
    base = g.mix(g.ramp(g.noise(5.0, 7.0), 0.38, 0.62), (0.130, 0.128, 0.122), (0.120, 0.052, 0.024))
    base = g.mix(g.ramp(g.noise(17.0, 7.0, stretch=(1.0, 1.0, 0.18)), 0.50, 0.70, 0.0, 0.85), base, (0.060, 0.026, 0.014))  # runs
    base, mud = M.add_mud(g, base, -0.45, fade=0.18)
    g.bump(g.noise(70.0, 5.0), 0.0015)
    return g.finish(base, g.ramp(g.noise(12.0, 5.0), 0.3, 0.7, 0.55, 0.92))


def timber(name, colour, along):
    """Rough sawn wood with its grain along x, y or z of the game."""
    g = M.Graph(name, 0.78, 0.0)
    stretch = {"x": (0.05, 1.0, 1.0), "y": (1.0, 1.0, 0.05), "z": (1.0, 0.05, 1.0)}[along]
    grain = g.noise(55.0, 6.0, stretch=stretch)
    base = g.mix(g.ramp(grain, 0.34, 0.66), tuple(c * 0.38 for c in colour), colour)
    base = g.mix(g.ramp(g.noise(3.5, 4.0), 0.40, 0.70, 0.0, 0.55), base, tuple(c * 0.45 for c in colour))
    base = g.mix(g.ramp(g.noise(8.0, 6.0), 0.55, 0.70, 0.0, 0.7), base, M.MUD)
    g.bump(grain, 0.004, 0.8)
    return g.finish(base)


def sack(name, seed, material, triangles, fill=1.0, at=(0.0, 0.0, 0.0)):
    """A pillow shape, sagging and lumpy, with a gathered neck at one end."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=96, v_segments=56, radius=1.0)
    power = lambda v, e: math.copysign(abs(v) ** e, v)
    shift = Vector((seed * 7.3, seed * 3.1, seed * 5.7))
    for v in bm.verts:
        z, x, y = v.co  # the sphere's poles become the tied ends
        x, y, z = v.co.z, v.co.x, v.co.y
        x, y, z = power(x, 0.62), power(y, 0.72), power(z, 0.62)
        pinch = 1.0 - 0.30 * abs(x) ** 5 - (0.22 * max(0.0, x) ** 9)
        lumps = noise.noise(Vector((x * 1.4, y, z * 1.4)) + shift) * 0.20 + noise.noise(Vector((x * 4, y * 3, z * 4)) + shift) * 0.06
        folds = 0.045 * abs(x) ** 4 * math.sin(math.atan2(z, y) * 11 + seed)
        size = pinch * (1.0 + lumps + folds)
        top = 1.0 - 0.20 * max(0.0, y) if fill == 1.0 else fill * (1.0 + 0.5 * noise.noise(Vector((x * 2.5, z * 2.5, seed))))
        v.co = G(at[0] + x * BAG[0] * 0.5, at[1] + y * BAG[1] * 0.5 * size * top, at[2] + z * BAG[2] * 0.5 * size * (1.0 if fill == 1.0 else 1.18))
    return share(P.new_object(name, bm, material), triangles)


def sheet(name, material, seed, bend=0.0, columns=84, rows=3):
    """Corrugated iron; `bend` curls the top over."""
    bm, rng = bmesh.new(), random.Random(seed)
    grid = []
    torn = [rng.uniform(0.0, 0.30) if bend and c > columns * 0.6 else 0.0 for c in range(columns + 1)]
    if bend:
        rows = 9
    for r in range(rows + 1):
        line = []
        for c in range(columns + 1):
            x, h = (c / columns - 0.5) * PANEL_W, r / rows * PANEL_H * (1 - torn[c] * 0.5)
            z = math.sin(x / 0.135 * math.tau) * 0.030 + 0.03 * noise.noise(Vector((x * 1.6, h * 1.6, seed)))
            y = h
            if bend:
                a = max(0.0, h / PANEL_H - 0.30) * bend * (0.7 + 0.5 * c / columns)
                y, z = min(h, 0.47) + math.sin(a) / max(bend, 0.1) * 1.3, z + (1 - math.cos(a)) * 0.75
            line.append(bm.verts.new(G(x, y - PANEL_H / 2, z)))
        grid.append(line)
    for r in range(rows):
        for c in range(columns):
            bm.faces.new((grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]))
    return share(P.new_object(name, bm, material), 2 * columns * (3 if bend else 1))


def boards(seed, wood, post, broken=False):
    rng, out, count = random.Random(seed), [], 8
    height = PANEL_H / count
    for k in range(count):
        y = -PANEL_H / 2 + height * (k + 0.5)
        for part in ((-1, 1) if broken and k >= 2 else (0,)):
            if part and rng.random() < 0.28:
                continue
            length = PANEL_W * (rng.uniform(0.96, 1.02) if not part else rng.uniform(0.22, 0.48))
            x = part * (PANEL_W - length) / 2
            out.append(block("board", (length, height * rng.uniform(0.86, 0.96), 0.032), (x, y + rng.uniform(-0.008, 0.008), rng.uniform(-0.012, 0.012) + (rng.uniform(0, 0.10) if part else 0)),
                             wood, 14, roll=rng.uniform(-0.012, 0.012) + (part * rng.uniform(-0.30, 0.10) if part else 0), yaw=(part * rng.uniform(0, 0.3) if part else 0), bevel=0.005))
    for x in (-0.55, 0.60):
        tall = PANEL_H * (0.55 if broken and x > 0 else 1.02)
        out.append(block("batten", (0.085, tall, 0.045), (x, (tall - PANEL_H) / 2, 0.045), post, 16, roll=rng.uniform(-0.03, 0.03), bevel=0.006))
    return out


def wattle(stake, twig):
    """Woven branches between stakes."""
    rng, out, stakes = random.Random(5), [], 7
    gap = PANEL_W / stakes
    for k in range(stakes):
        x = (k + 0.5) * gap - PANEL_W / 2
        out.append(cyl("stake", (x, -PANEL_H / 2, 0), (x + rng.uniform(-0.02, 0.02), PANEL_H / 2 + rng.uniform(-0.02, 0.10), 0), [(0, 0.024), (1, 0.019)], stake, 14, 8))
    rows = 25
    for r in range(rows):
        y, phase = (r + 0.5) / rows * PANEL_H - PANEL_H / 2, r % 2 * math.pi
        points = []
        for i in range(29):
            x = (i / 28 - 0.5) * PANEL_W * 1.01
            points.append(G(x, y + 0.010 * math.sin(x * 5 + r * 1.7), 0.030 * math.cos((x + PANEL_W / 2) / gap * math.pi - math.pi / 2 + phase)))
        out.append(share(P.tube("withy", points, 0.030 * rng.uniform(0.85, 1.1), twig, 7, up=(0, 0, 1)), 46))
    return out


def duckboard(rail, slat, broken=False):
    rng, out = random.Random(9), []
    for z in (-0.2, 0.2):
        if broken:
            out.append(block("rail", (0.95, 0.07, 0.08), (-0.46, -0.04, z), rail, 14, roll=0.10, bevel=0.006))
            out.append(block("rail", (0.80, 0.07, 0.08), (0.50, 0.0, z + 0.06), rail, 14, roll=-0.20, yaw=0.12, bevel=0.006))
        else:
            out.append(block("rail", (DUCK, 0.07, 0.08), (0, -0.04, z), rail, 14, bevel=0.006))
    count = 11
    for k in range(count):
        if broken and rng.random() < 0.42:
            continue
        x = (k + 0.5) / count * DUCK - DUCK / 2
        lift = (0.05 + 0.10 * abs(x) * (0.5 - x) if x < 0 else 0.03 - 0.16 * (x - 0.5)) if broken else 0.0
        out.append(block("slat", (rng.uniform(0.095, 0.13), 0.028, rng.uniform(0.58, 0.64)), (x, 0.012 + max(0.0, lift), rng.uniform(-0.012, 0.012)), slat, 14,
                         yaw=rng.uniform(-0.05, 0.05) * (6 if broken else 1), roll=rng.uniform(-0.25, 0.25) if broken else 0.0, bevel=0.005))
    return out


def ladder(rail, rung):
    out = [cyl("rail", (x, -1.1, 0), (x * 0.92, 1.1, 0), [(0, 0.032), (1, 0.026)], rail, 24, 9) for x in (-0.21, 0.21)]
    return out + [cyl("rung", (-0.25, -0.88 + k * 0.29, 0.02), (0.25, -0.87 + k * 0.29, 0.02), 0.019, rung, 14, 7) for k in range(7)]


def dugout(post, beam):
    hole = M.Graph("hole", 1.0, 0.0)
    hole.bsdf.inputs["Base Color"].default_value = (0.004, 0.004, 0.004, 1.0)
    dark = hole.mat
    out = [block("hole", (0.95, 1.50, 0.02), (0, -0.02, -0.10), dark, 12, bevel=0.0)]
    for x in (-0.52, 0.52):
        out.append(block("post", (0.14, 1.52, 0.16), (x, -0.02, 0.02), post, 16, bevel=0.012))
    out.append(block("lintel", (1.42, 0.17, 0.20), (0, 0.78, 0.04), beam, 16, roll=0.015, bevel=0.014))
    out.append(block("lintel", (1.60, 0.10, 0.24), (0.03, 0.91, 0.05), beam, 16, roll=-0.02, bevel=0.012))
    return out


def trench():
    cloth, iron = burlap(), rusty()
    pale, brown, grey = (0.150, 0.112, 0.070), (0.090, 0.063, 0.040), (0.120, 0.105, 0.085)
    x_pale, x_grey, y_brown, z_grey = timber("x_pale", pale, "x"), timber("x_grey", grey, "x"), timber("y_brown", brown, "y"), timber("z_grey", grey, "z")
    earth = timber("earth", (0.085, 0.062, 0.040), "z")
    pieces = {
        "bag_a": [sack("bag", 1, cloth, 170)], "bag_b": [sack("bag", 2, cloth, 170)], "bag_c": [sack("bag", 3, cloth, 170)],
        "bag_burst": [sack("bag", 4, cloth, 130, fill=0.45), sack("soil", 6, earth, 90, fill=0.62, at=(0.20, -0.02, 0.05))],
        "iron": [sheet("sheet", iron, 1)], "iron_broken": [sheet("sheet", iron, 2, bend=2.3)],
        "planks": boards(3, x_pale, y_brown), "planks_broken": boards(4, x_pale, y_brown, True),
        "wattle": wattle(y_brown, x_grey),
        "picket": [cyl("picket", (0, -0.90, 0), (0, 0.90, 0), [(0, 0.046), (0.5, 0.050), (0.97, 0.044), (1, 0.030)], y_brown, 40, 10)],
        "duckboard": duckboard(x_grey, z_grey), "duckboard_broken": duckboard(x_grey, z_grey, True),
        "ladder": ladder(y_brown, x_grey), "dugout": dugout(y_brown, x_pale),
    }
    for k, parts in enumerate(pieces.values()):
        for part in parts:  # stood apart while baking, so that none shades another; the mesh itself stays centred
            part.location += G(k % 5 * 3.0 - 6.0, 0.0, k // 5 * 3.0 - 3.0)
    return pieces
