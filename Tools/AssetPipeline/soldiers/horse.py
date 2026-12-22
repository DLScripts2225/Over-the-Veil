"""A cavalry horse: its joints, body and harness. Built at REST, away from the rider, and mounted by mounted.py."""
import math
import materials as M
import parts as P
from common import share
from forge import G, blob
from mathutils import Vector

REST = Vector((3.0, 0.0, 0.0))  # Blender space
# Joint: (start, end, girth, parent), as the game sees it: x right, y up, z forward. "S" legs are made for both sides.
SPINE = {"HBody": ((0, 1.25, 0.42), (0, 1.27, -0.25), 0.30, None), "HRump": ((0, 1.28, -0.30), (0, 1.28, -0.66), 0.29, "HBody"),
         "HNeck": ((0, 1.36, 0.58), (0, 1.68, 0.84), 0.17, "HBody"), "HCrest": ((0, 1.68, 0.84), (0, 1.93, 1.00), 0.12, "HNeck"),
         "HHead": ((0, 1.93, 1.00), (0, 1.60, 1.38), 0.10, "HCrest"), "HTail": ((0, 1.40, -0.80), (0, 1.12, -0.95), 0.06, "HRump"), "HSwitch": ((0, 1.12, -0.95), (0, 0.62, -0.99), 0.07, "HTail")}
FRONT = [(0.17, 1.15, 0.52), (0.17, 0.90, 0.42), (0.16, 0.52, 0.45), (0.16, 0.17, 0.44), (0.16, 0.02, 0.53)]
HIND = [(0.17, 1.22, -0.50), (0.18, 0.90, -0.38), (0.17, 0.55, -0.70), (0.17, 0.17, -0.64), (0.17, 0.02, -0.55)]
FRONT_GIRTH, HIND_GIRTH = (0.13, 0.075, 0.050, 0.055), (0.17, 0.095, 0.055, 0.055)


def joints():
    """{bone: (start, end, girth, parent)} in game space, standing."""
    out = dict(SPINE)
    for side, s in (("L", 1), ("R", -1)):
        for leg, chain, girth, root in (("F", FRONT, FRONT_GIRTH, "HBody"), ("B", HIND, HIND_GIRTH, "HRump")):
            for k in range(4):
                at = lambda p: (s * p[0], p[1], p[2])
                out[f"H{leg}{side}{k}"] = (at(chain[k]), at(chain[k + 1]), girth[k], f"H{leg}{side}{k - 1}" if k else root)
    return out


JOINTS = joints()


def bind(obj):
    """Each point follows the bones it lies closest to."""
    from parts import PREFIX
    groups = {b: obj.vertex_groups.new(name=PREFIX + b) for b in JOINTS}
    segments = {b: (G(*a), G(*c), r) for b, (a, c, r, _) in JOINTS.items()}
    for v in obj.data.vertices:
        p = v.co - REST
        near = []
        for b, (a, c, r) in segments.items():
            if len(b) == 4 and (b[2] == "L") != (p.x > 0) and b[1] in "FB":
                continue
            d = c - a
            t = min(1.0, max(0.0, (p - a).dot(d) / d.length_squared))
            near.append((max(0.05, (p - a - d * t).length / r) ** -6, b))
        near = sorted(near, reverse=True)[:4]
        total = sum(w for w, _ in near)
        for w, b in near:
            if w / total > 0.02:
                groups[b].add([v.index], w / total, "REPLACE")
    return obj


def coat(name, body, points, dapple=0.25):
    """Short hair, dark towards the feet, splashed with mud."""
    g = M.Graph(name, 0.55, 0.0)
    base = g.mix(g.ramp(g.noise(3.0, 5.0), 0.3, 0.7), tuple(c * (1 - dapple) for c in body), tuple(c * (1 + dapple) for c in body))
    split = g.nodes.new("ShaderNodeSeparateXYZ")
    g.links.new(g.pos, split.inputs[0])
    base = g.mix(g.ramp(g.math("ADD", split.outputs[2], g.math("MULTIPLY", g.noise(5.0), 0.12)), 0.50, 0.92, 1.0, 0.0), base, points)
    base, mud = M.add_mud(g, base, 0.75, fade=0.5)
    g.bump(g.noise(90.0, 3.0), 0.0015)
    return g.finish(base, g.ramp(g.noise(8.0), 0.3, 0.7, 0.48, 0.68))


def place(obj):
    for v in obj.data.vertices:
        v.co += REST
    return obj


def build(body, points, hair):
    hide, dark = coat("horsehide", body, points), M.cloth_like("mane", hair) if hasattr(M, "cloth_like") else M.wool("mane", hair, mud_line=0.0)
    leather, steel = M.leather("harness", (0.050, 0.026, 0.014)), M.steel("bit", (0.30, 0.30, 0.30), 0.9, 0.35)
    cloth = M.wool("shabraque", (0.050, 0.068, 0.125), mud_line=0.95)
    trunk = [((0, 1.24, 0.30), (0.265, 0.34, 0.36)), ((0, 1.22, 0.02), (0.300, 0.325, 0.42)), ((0, 1.25, -0.28), (0.285, 0.30, 0.36)), ((0, 1.30, -0.55), (0.270, 0.265, 0.29)), ((0, 1.44, 0.28), (0.10, 0.12, 0.26)),
             ((0, 1.17, 0.58), (0.200, 0.215, 0.17)), ((0, 1.36, 0.56), (0.135, 0.22, 0.20)), ((0, 1.36, 0.60), (0, 1.72, 0.86), 0.165, 0.112), ((0, 1.44, 0.50), (0, 1.80, 0.86), 0.10, 0.075), ((0, 1.72, 0.86), (0, 1.90, 0.98), 0.112, 0.092)]
    trunk += [((0, 1.88, 1.02), (0.088, 0.105, 0.125)), ((0, 1.80, 1.10), (0, 1.63, 1.33), 0.082, 0.050), ((0, 1.86, 1.12), (0, 1.67, 1.34), 0.062, 0.046), ((0, 1.625, 1.355), (0.054, 0.060, 0.058)), ((0, 1.575, 1.325), (0.036, 0.030, 0.042))]
    for s in (-1, 1):
        at = lambda p: (s * p[0], p[1], p[2])
        trunk += [((s * 0.060, 1.80, 1.05), (0.045, 0.085, 0.075)), ((s * 0.064, 1.885, 1.105), (0.026, 0.026, 0.030)), ((s * 0.17, 1.12, 0.42), (0.115, 0.23, 0.17)), ((s * 0.17, 1.12, -0.48), (0.140, 0.26, 0.23)), ((s * 0.18, 0.95, -0.42), (0.105, 0.16, 0.14))]
        trunk += [(at(FRONT[1]), at(FRONT[2]), 0.088, 0.050), (at(FRONT[2]), at(FRONT[3]), 0.050, 0.037), (at(FRONT[2]), (0.052, 0.062, 0.056)), (at(FRONT[3]), (0.043, 0.045, 0.048)), (at(FRONT[3]), (s * 0.16, 0.08, 0.495), 0.040, 0.046)]
        trunk += [(at(HIND[1]), at(HIND[2]), 0.115, 0.050), (at(HIND[2]), at(HIND[3]), 0.050, 0.038), (at(HIND[2]), (0.048, 0.070, 0.060)), (at(HIND[3]), (0.044, 0.045, 0.048)), (at(HIND[3]), (s * 0.17, 0.08, -0.585), 0.041, 0.046)]
    trunk = [((b[0], (b[1], b[1], b[1])) if len(b) == 2 and not isinstance(b[1], tuple) else b) for b in trunk]
    beast = blob("horse", trunk, hide, 2500, 0.020, 7)
    P.displace(beast, lambda p, n: 0.006 * P.fbm(p, 4.0) - 0.004 * P.ridge(p, 7.0, (1, 1, 0.5)) ** 3)
    out = [beast]
    horn = M.leather("hoof", (0.045, 0.036, 0.028))
    for s in (-1, 1):
        for x, z in ((0.16, 0.51), (0.17, -0.57)):
            out.append(share(P.tube("hoof", [G(s * x, 0.085, z - 0.015), G(s * x, 0.045, z + 0.005), G(s * x, 0.0, z + 0.015)], [0.046, 0.056, 0.064], horn, 12, up=(0, -1, 0)), 44))
        ear = P.tube("ear", [G(s * 0.045, 1.95, 1.00), G(s * 0.056, 2.02, 1.01), G(s * 0.058, 2.08, 1.025)], [0.026, 0.024, 0.004], hide, 8, flat=0.6, up=(0, -1, 0))
        out += [share(ear, 34), share(P.disc("eye", 0.017, 0.012, P.Matrix.Translation(G(s * 0.088, 1.885, 1.12)) @ P.Matrix.Rotation(s * 1.35, 4, "Z") @ P.Matrix.Rotation(math.pi / 2, 4, "X"), M.leather("horseeye", (0.006, 0.004, 0.003)), 10), 20)]
    crest = [((0, 1.50, 0.42), 0.02), ((0, 1.62, 0.54), 0.05), ((0, 1.76, 0.69), 0.06), ((0, 1.90, 0.84), 0.055), ((0, 2.00, 0.97), 0.04), ((0, 1.985, 1.07), 0.012)]
    rows = []
    for (x, y, z), w in crest:  # the mane falls to the horse's right
        lie = [(0.018, 0.0), (0.0, 0.022), (-0.035, 0.012), (-0.085 - 0.3 * w, -0.09 - w), (-0.095 - 0.35 * w, -0.17 - 1.6 * w), (-0.070 - 0.3 * w, -0.15 - 1.5 * w), (-0.03, -0.05)]
        rows.append([G(x + dx, y + dy, z - 0.25 * dy) for dx, dy in lie])
    mane = P.loft("mane", rows, dark)
    P.subdivide(mane, 2)
    P.displace(mane, lambda p, n: 0.012 * P.fbm(p, 9.0, (1, 1, 0.25)))
    tail = P.tube("tail", [G(0, 1.43, -0.79), G(0, 1.34, -0.90), G(0, 1.12, -0.96), G(0, 0.85, -0.99), G(0, 0.62, -0.99), G(0, 0.48, -0.97)], [0.034, 0.048, 0.070, 0.080, 0.058, 0.010], dark, 12, up=(1, 0, 0))
    P.subdivide(tail, 2)
    P.displace(tail, lambda p, n: 0.022 * P.fbm(p, 8.0, (1, 1, 0.2)))
    out += [share(mane, 260), share(tail, 220)]
    skin = P.Surface(beast)

    def over(z, lift, low, name, material, half, triangles, thick=0.012):
        """A cloth or saddle laid over the back from z - half to z + half, hanging down to height `low`."""
        rows = []
        for i in range(9):
            zz = z + half * (i / 4 - 1)
            row = []
            for k in range(25):
                a = (k / 12 - 1) * 2.05
                hit, n, *_ = skin.tree.ray_cast(G(0, 1.25, zz) + Vector((math.sin(a), 0, math.cos(a))) * 0.9, -Vector((math.sin(a), 0, math.cos(a))))
                p = hit + Vector((math.sin(a), 0, math.cos(a))) * lift
                p.z = max(p.z, low + 0.03 * math.cos(6 * a))
                row.append(p)
            rows.append(row)
        sheet = P.loft(name, rows, material, closed=False)
        P.apply_modifier(sheet, "SOLIDIFY", thickness=thick, offset=0)
        return share(sheet, triangles)
    out.append(over(-0.12, 0.014, 1.02, "shabraque", cloth, 0.36, 330))
    out.append(over(-0.02, 0.034, 1.22, "saddle", leather, 0.20, 240, 0.026))
    out.append(share(P.tube("pommel", [G(x, 1.585 - 1.2 * x * x, 0.17) for x in (-0.12, -0.06, 0, 0.06, 0.12)], 0.030, leather, 8, up=(0, -1, 0)), 60))
    out.append(share(P.tube("cantle", [G(x, 1.600 - 1.1 * x * x, -0.25) for x in (-0.14, -0.07, 0, 0.07, 0.14)], 0.030, leather, 8, up=(0, -1, 0)), 60))
    out.append(share(P.tube("roll", [G(-0.30, 1.50, -0.36), G(-0.15, 1.61, -0.36), G(0.15, 1.61, -0.36), G(0.30, 1.50, -0.36)], 0.065, M.wool("greatcoat", (0.12, 0.155, 0.19), mud_line=0.0), 12, up=(0, -1, 0)), 110))

    def strap(name, centre, ray, width, count=20, closed=True, lift=0.006, triangles=90):
        pts, ups = [], []
        for k in range(count):
            d = ray(k / count)
            hit, *_ = skin.tree.ray_cast(centre + d * 0.8, -d)
            if hit is not None:
                pts.append(hit + d * lift)
                ups.append(d)
        return share(P.tube(name, pts, width, leather, 6, closed=closed, flat=0.28, up=ups), triangles)
    round_x = lambda t: Vector((math.sin(t * math.tau), 0, math.cos(t * math.tau)))
    out.append(strap("girth", G(0, 1.25, 0.10), round_x, 0.034, 28))
    out.append(strap("breast", G(0, 1.24, 0.35), lambda t: Vector((math.sin((t - 0.5) * 3.0), -math.cos((t - 0.5) * 3.0), 0.0)), 0.026, 24, False))
    axis = (G(0, 1.62, 1.36) - G(0, 1.90, 1.03)).normalized()
    side = Vector((1, 0, 0))
    lift = side.cross(axis).normalized()
    round_head = lambda t: side * math.sin(t * math.tau) + lift * math.cos(t * math.tau)
    out += [strap("noseband", G(0, 1.70, 1.25), round_head, 0.013, 16, triangles=70), strap("browband", G(0, 1.86, 1.07), round_head, 0.013, 16, triangles=70)]
    for s in (-1, 1):
        out.append(share(P.tube("cheek", [G(s * 0.100, 1.84, 1.09), G(s * 0.082, 1.74, 1.20), G(s * 0.066, 1.655, 1.295)], 0.011, leather, 6, flat=0.4, up=(1, 0, 0)), 30))
        out.append(share(P.disc("bit", 0.020, 0.010, P.Matrix.Translation(G(s * 0.064, 1.635, 1.305)) @ P.Matrix.Rotation(math.pi / 2, 4, "Z") @ P.Matrix.Rotation(math.pi / 2, 4, "X"), steel, 10), 24))
        out.append(share(P.tube("rein", [G(s * 0.070, 1.635, 1.30), G(s * 0.155, 1.56, 0.95), G(s * 0.135, 1.60, 0.55), G(s * 0.03, 1.72, 0.30)], 0.009, leather, 5, flat=0.4, up=(1, 0, 0)), 36))
        out.append(share(P.tube("leather", [G(s * 0.325, 1.34, 0.08), G(s * 0.365, 1.05, 0.11), G(s * 0.375, 0.86, 0.13)], 0.014, leather, 6, flat=0.4, up=(1, 0, 0)), 30))
    for o in out:
        bind(place(o))
    return out
