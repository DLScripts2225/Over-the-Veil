"""Builds the miniature cities and tree clumps of the campaign map: blender -b --python cities.py -- <folder with cities.json>
Every city gets NAME.map and NAME_ruined.map (shelled), from its role, its size and the landmark it is known for."""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import landmarks as lm
from shapes import Shape, STONE, PALE, BRICK, SLATE, TILE, COBBLE

RADIUS = {"Capital": 0.58, "MajorCity": 0.43, "Town": 0.31}
RED_STONE, OLD_STONE, LEAD = (0.62, 0.42, 0.33), (0.46, 0.43, 0.39), (0.45, 0.49, 0.52)

# city: [(landmark, x, z, clear radius, its settings)]; everything else follows from the city's role.
KNOWN = {
    "paris": [(lm.eiffel, -0.24, 0.16, 0.17, {}), (lm.cathedral, 0.20, -0.02, 0.21, dict(spire=0.24, hall=0.13, cap="flat", crossing=0.16))],
    "london": [(lm.big_ben, -0.30, 0.22, 0.24, {}), (lm.domed, 0.16, -0.10, 0.19, dict(colour=LEAD)), (lm.tower_bridge, 0.34, 0.28, 0.16, dict(yaw=0.5))],
    "berlin": [(lm.brandenburg_gate, -0.20, 0.24, 0.17, {}), (lm.domed, 0.17, -0.02, 0.20, {})],
    "vienna": [(lm.cathedral, 0.05, 0.05, 0.22, dict(towers=1, spire=0.72, hall=0.17, roof=(0.52, 0.45, 0.24)))],
    "budapest": [(lm.parliament, 0.0, 0.26, 0.24, {})],
    "brussels": [(lm.town_hall, 0.0, 0.08, 0.20, dict(h=0.60))],
    "cologne": [(lm.cathedral, 0.0, 0.02, 0.20, dict(spire=0.60, hall=0.17, wall=OLD_STONE))],
    "reims": [(lm.cathedral, 0.0, 0.0, 0.15, dict(spire=0.26, hall=0.13, length=0.22, cap="flat"))],
    "metz": [(lm.cathedral, 0.0, 0.0, 0.17, dict(towers=1, spire=0.56, hall=0.15, length=0.24, wall=RED_STONE))],
    "ypres": [(lm.town_hall, 0.0, 0.03, 0.19, dict(h=0.40))],
    "munich": [(lm.cathedral, 0.02, 0.10, 0.18, dict(spire=0.36, hall=0.14, length=0.26, roof=TILE, wall=BRICK, cap="onion"))],
    "dresden": [(lm.domed, 0.02, 0.10, 0.15, dict(r=0.075, h=0.24, colour=(0.62, 0.57, 0.47), wings=0.10))],
    "prague": [(lm.cathedral, 0.0, 0.08, 0.19, dict(towers=1, spire=0.44, hall=0.20, length=0.28, crossing=0.12))],
    "lyon": [(lm.cathedral, 0.10, 0.18, 0.18, dict(spire=0.26, hall=0.12, length=0.24, cap="flat"))],
    "edinburgh": [(lm.castle, 0.0, -0.10, 0.16, {})],
    "marseille": [(lm.domed, 0.0, -0.10, 0.14, dict(r=0.06, h=0.20, colour=(0.50, 0.50, 0.46), wings=0.10))],
}


def houses(s, city, r, clear, ruined):
    """Rows of town houses along ring streets, cut by avenues; taller and denser towards the middle."""
    rng = s.rng
    roofs = (TILE, TILE, (0.52, 0.30, 0.22)) if city["south"] else (SLATE, SLATE, TILE, (0.33, 0.27, 0.25))
    works = city["role"] == "Industrial"
    spokes = 6 if r > 0.5 else 5 if r > 0.4 else 4
    turn = rng.uniform(0, 1)
    avenues = [turn + math.tau * i / spokes for i in range(spokes)]
    limit = 0.58 * r if city["role"] == "Fortress" else r - 0.03
    ring = 0.07
    while ring < limit:
        a = start = rng.uniform(0, 0.4)
        while a < start + math.tau:
            wide = rng.uniform(0.042, 0.078)
            a += wide / 2 / ring
            x, z = ring * math.cos(a), ring * math.sin(a)
            street = min(abs((a - v + math.pi) % math.tau - math.pi) for v in avenues) * ring < 0.010 + wide / 2
            taken = any((x - cx) ** 2 + (z - cz) ** 2 < (cr + 0.02) ** 2 for cx, cz, cr in clear)
            if not (street or taken or city["port"] and z > r * 0.26 or rng.random() < 0.05):
                house(s, x, z, wide, math.pi / 2 - a, r, ring, works, roofs, ruined)
            a += wide / 2 / ring
        ring += 0.072


def house(s, x, z, wide, yaw, r, ring, works, roofs, ruined):
    rng, first = s.rng, len(s.tris)
    h = rng.uniform(0.048, 0.080) * (1.25 - 0.5 * ring / r) * (1.15 if r > 0.5 else 1)
    wall = s.shade(BRICK if works and rng.random() < 0.7 else rng.choice((STONE, PALE, (0.74, 0.62, 0.48), BRICK)))
    s.gable(x, 0, z, wide * 0.94, h, rng.uniform(0.042, 0.052), wall, s.shade(rng.choice(roofs), 0.16), yaw + rng.uniform(-0.06, 0.06),
            rng.uniform(0.75, 1.1), lit=0 if ruined else 0.22)
    if rng.random() < 0.4:
        s.box(x, h, z, 0.008, 0.032, 0.008, BRICK, yaw)
    if ruined and rng.random() < 0.72:
        s.batter(h * rng.uniform(0.25, 0.95), h * 0.35, first)
        s.rubble(x, z, 0.045, 3)


def city_model(city, ruined):
    s = Shape(sum(ord(c) * (i + 7) for i, c in enumerate(city["id"])))
    r, small = RADIUS[city["tier"]], city["tier"] == "Town"
    s.cylinder(0, -0.02, 0, r, r, 0.021, (0.33, 0.37, 0.24) if city["role"] == "Fortress" else COBBLE, 40)
    if city["role"] == "Fortress":
        lm.star_fort(s, r * 0.86)
    if city["port"]:
        lm.harbour(s, r)
    parts = list(KNOWN.get(city["id"], []))
    if city["role"] == "Industrial":
        z = -0.52 * r
        parts.append((lm.factory, 0.0, z, 0.14 if small else 0.19, dict(stacks=2 if small else 3, w=0.22 if small else 0.32, tall=0.34 if small else 0.46)))
    if city["id"] not in KNOWN:
        parts.append((lm.cathedral, 0.02, 0.04 if not city["port"] else -0.06, 0.10 if small else 0.14,
                      dict(towers=1, spire=0.30 if small else 0.42, hall=0.09 if small else 0.12, length=0.16 if small else 0.22, roof=TILE if city["south"] else SLATE)))
    clear = []
    for draw, x, z, room, settings in parts:
        first = len(s.tris)
        draw(s, x, z, **settings)
        clear.append((x, z, room))
        if ruined:
            top = max(p[1] for t in s.tris[first:] for p in t[:3])
            s.batter(top * 0.42, top * 0.16, first)
            s.rubble(x, z, room, 16)
    houses(s, city, r, clear, ruined)
    return s


def pines(seed):
    s = Shape(seed)
    for i in range(7):
        a, d = i * 2.4, 0.09 * math.sqrt(i) * s.rng.uniform(0.85, 1.15)
        h, w = s.rng.uniform(0.24, 0.40), s.rng.uniform(0.055, 0.08)
        for k in range(3):
            colour = s.shade((0.20 + 0.05 * k, 0.29 + 0.05 * k, 0.19 + 0.03 * k), 0.14)
            s.cone(d * math.cos(a), h * (0.06 + 0.27 * k), d * math.sin(a), w * (1 - 0.27 * k), h * 0.44, colour, 5, s.rng.uniform(0, 1))
    return s


def broadleaves(seed):
    s = Shape(seed)
    wobble = lambda r: s.rng.uniform(-0.15, 0.15) * r
    for i in range(6):
        a, d = i * 2.4, 0.11 * math.sqrt(i) * s.rng.uniform(0.85, 1.15)
        r = s.rng.uniform(0.065, 0.095)
        colour = s.shade((0.33, 0.40, 0.21) if s.rng.random() < 0.8 else (0.45, 0.40, 0.20), 0.14)
        rings = [[(x + wobble(r), y + wobble(r), z + wobble(r)) for x, y, z in s.ring(d * math.cos(a), r * high, d * math.sin(a), r * wide, 6, 0.4 * k)]
                 for k, (high, wide) in enumerate(((0.10, 0.75), (0.95, 1.0), (1.70, 0.45)))]
        for k in range(2):
            s.prism(rings[k], rings[k + 1], tuple(v * (0.88 + 0.14 * k) for v in colour))
    return s


if __name__ == "__main__":
    folder, *only = sys.argv[sys.argv.index("--") + 1:]
    save = lambda shape, name: print(f"[cities] {name}: {shape.write(os.path.join(folder, name + '.map'))} triangles", flush=True)
    with open(os.path.join(folder, "cities.json"), encoding="utf-8") as f:
        cities = json.load(f)
    for city in cities:
        if not only or city["id"] in only:
            save(city_model(city, False), city["id"])
            save(city_model(city, True), city["id"] + "_ruined")
    for i in range(2):
        save(pines(11 + i), f"pines_{i}")
        save(broadleaves(31 + i), f"leaves_{i}")
