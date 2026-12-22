"""The Mark IV landship's hull. The rolling track plates and their loop stay in the game (MarkIvTrack.cs)."""
import materials as M
from forge import add_detail, block, cyl, rivets, slab

# Side view of the track loop (forward, up), as in MarkIvTrack.Corners.
LOOP = [(-1.30, 0.05), (1.05, 0.05), (1.75, 0.36), (2.36, 0.98), (2.40, 1.22), (2.20, 1.42), (1.70, 1.50), (-0.40, 1.40), (-1.75, 1.12), (-2.26, 0.86), (-2.34, 0.66), (-2.18, 0.44)]


def inset(outline, amount):
    cz, cy = (sum(p[i] for p in outline) / len(outline) for i in (0, 1))
    out = []
    for z, y in outline:
        length = ((z - cz) ** 2 + (y - cy) ** 2) ** 0.5
        out.append((z + (cz - z) / length * amount, y + (cy - y) / length * amount))
    return out


def markiv():
    paint = M.steel("armour", (0.10, 0.095, 0.09), 0.7, 0.60, paint=(0.140, 0.118, 0.062))
    iron, dark = M.steel("iron", (0.055, 0.055, 0.060), 0.85, 0.42), M.steel("slit", (0.004, 0.004, 0.004), 0.1, 1.0)
    rust, timber = M.steel("rust", (0.11, 0.050, 0.026), 0.45, 0.85), M.wood("timber", (0.095, 0.065, 0.040))
    out = []

    def panel(obj, lines, outward, spacing=0.085):
        out.append(add_detail(obj, *(rivets(line, spacing, 0.0125, paint, outward) for line in lines)))
    for side in (-1, 1):
        frame = slab("frame", inset(LOOP, 0.075), side * 0.99, side * 1.49, paint, 150, 0.015)
        rim, x = inset(LOOP, 0.14), side * 1.492
        seams = [[(x, y, z) for z, y in rim + rim[:1]]]
        seams += [[(x, 0.18, z + d), (x, 1.24, z + d)] for z in (-1.45, -0.75, 1.15) for d in (-0.035, 0.035)]
        out.append(add_detail(frame, *(rivets(line, 0.085, 0.0125, paint, (side, 0, 0)) for line in seams),
                              *(block("seam", (0.006, 1.02, 0.012), (x, 0.72, z), dark) for z in (-1.45, -0.75, 1.15)),
                              *(rivets([(side * 0.988, y, z) for z, y in rim + rim[:1]], 0.085, 0.0125, paint, (-side, 0, 0)),)))
        # Male sponson: a bevelled casemate with a six-pounder behind a curved shield.
        plan = slab("sponson", [(-0.42, 0.52), (0.70, 0.52), (0.92, 0.66), (0.92, 1.12), (0.70, 1.30), (-0.42, 1.30)], side * 1.45, side * 2.00, paint, 90, 0.02)
        for v in plan.data.vertices:  # its front and rear walls run in towards the hull
            z = -v.co.y
            reach = 1.0 - 0.75 * max(0.0, (z - 0.35) / 0.57) - 0.45 * max(0.0, (-0.05 - z) / 0.37)
            v.co.x = side * (1.45 + (abs(v.co.x) - 1.45) * max(0.12, reach))
        edge = [(side * 2.0, 0.58, -0.02), (side * 2.0, 1.24, -0.02), (side * 2.0, 1.24, 0.33), (side * 2.0, 0.58, 0.33), (side * 2.0, 0.58, -0.02)]
        panel(plan, [edge], (side, 0, 0), 0.075)
        out.append(cyl("gunshield", (side * 1.68, 0.50, 0.62), (side * 1.68, 1.31, 0.62), 0.27, paint, 90, 20))
        out.append(cyl("sixpounder", (side * 1.72, 0.94, 0.70), (side * 1.76, 0.95, 1.92), [(0, 0.085), (0.18, 0.085), (0.19, 0.062), (0.9, 0.046), (0.91, 0.056), (1, 0.056)], iron, 120, 16))
        out.append(cyl("bore", (side * 1.76, 0.95, 1.915), (side * 1.76, 0.95, 1.926), 0.033, dark, 16, 10))
        out.append(block("sightslit", (0.012, 0.035, 0.20), (side * 2.003, 1.06, 0.16), dark, 12, bevel=0.002))
        out.append(cyl("lewis", (side * 1.80, 1.00, -0.40), (side * 1.86, 1.00, -0.78), 0.036, iron, 30, 10))
        out.append(cyl("rail", (side * 1.02, 1.62, -1.70), (side * 1.02, 1.76, 1.10), 0.030, iron, 24, 6))
        out += [block("railfoot", (0.05, h, 0.06), (side * 1.02, 1.70 + 0.05 * z - h / 2, z), iron, 12) for z, h in ((-1.5, 0.60), (-0.5, 0.42), (0.6, 0.38))]
    hull = slab("hull", [(-1.70, 0.34), (1.45, 0.34), (2.00, 0.86), (1.72, 1.38), (1.18, 1.44), (-0.70, 1.44), (-1.92, 1.02), (-1.92, 0.62)], -1.0, 1.0, paint, 60, 0.02)
    glacis = [[(x, 0.95, 1.965), (x, 1.36, 1.745)] for x in (-0.92, -0.32, 0.32, 0.92)] + [[(-0.92, 1.34, 1.75), (0.92, 1.34, 1.75)], [(-0.92, 0.92, 1.985), (0.92, 0.92, 1.985)]]
    deck = [[(x, 1.443, -0.62), (x, 1.443, 0.0)] for x in (-0.9, -0.3, 0.3, 0.9)]
    out.append(add_detail(hull, *(rivets(line, 0.08, 0.0125, paint, (0, 0.5, 1)) for line in glacis), *(rivets(line, 0.085, 0.0125, paint, (0, 1, 0)) for line in deck)))
    cab = slab("cab", [(0.10, 1.40), (1.42, 1.40), (1.36, 1.86), (1.22, 1.93), (0.10, 1.93)], -0.66, 0.66, paint, 50, 0.018)
    panel(cab, [[(-0.60, 1.88, 1.30), (0.60, 1.88, 1.30)], [(-0.60, 1.46, 1.42), (0.60, 1.46, 1.42)]] , (0, 0.1, 1), 0.075)
    add_detail(cab, *(rivets([(s * 0.662, 1.46, 0.16), (s * 0.662, 1.87, 0.16), (s * 0.662, 1.87, 1.20), (s * 0.662, 1.46, 1.34)], 0.075, 0.0125, paint, (s, 0, 0)) for s in (-1, 1)))
    out += [block("visor", (0.36, 0.17, 0.02), (x, 1.70, 1.405), paint, 24, pitch=0.12, bevel=0.006) for x in (-0.32, 0.32)]
    out += [block("visorslit", (0.24, 0.022, 0.01), (x, 1.71, 1.420), dark, 12, pitch=0.12, bevel=0.002) for x in (-0.32, 0.32)]
    out += [cyl("ballmount", (0, 1.62, 1.36), (0, 1.62, 1.46), [(0, 0.10), (0.6, 0.085), (1, 0.04)], iron, 50, 14), cyl("hullgun", (0, 1.62, 1.44), (0, 1.62, 1.72), 0.030, iron, 30, 10)]
    out += [block("hatch", (0.52, 0.035, 0.46), (0, 1.945, 0.62), paint, 30), cyl("hatchring", (0.0, 1.96, 0.44), (0.12, 1.96, 0.44), 0.014, iron, 14, 6)]
    out += [block("silencer", (0.78, 0.17, 0.26), (0, 1.53, -0.62), rust, 40, bevel=0.05), cyl("pipe", (0.30, 1.58, -0.70), (0.30, 1.42, -1.72), [(0, 0.055), (0.9, 0.055), (1, 0.062)], rust, 50, 12)]
    beam = block("beam", (2.50, 0.21, 0.24), (0, 1.84, -0.98), timber, 60, bevel=0.018)
    out += [beam] + [block("strap", (0.07, 0.235, 0.265), (x, 1.84, -0.98), rust, 24) for x in (-1.02, 0.0, 1.02)]
    out += [cyl("chain", (x, 1.95, -0.98), (x, 1.46, -0.55), 0.016, rust, 14, 6) for x in (-0.5, 0.5)]
    return {"hull": out}
