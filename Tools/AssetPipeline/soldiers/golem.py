"""The Prague Golem, modelled like wet clay over a frame of iron. Pieces hinge at the joints named in PragueGolemBuilder (C#)."""
import math
import materials as M
import parts as P
from common import share
from forge import G, add_detail, blob, block, cyl, rivets
from mathutils import Vector

HIP, KNEE, SHOULDER, ELBOW = (0.42, 1.58, -0.02), (0.47, 0.82, 0.06), (1.02, 2.70, -0.05), (1.17, 1.95, 0.12)


def clay(name, seams=0.0):
    """River clay, dried pale on the ridges and cracked; `seams` lets violet light through the deepest cracks."""
    g = M.Graph(name, 0.9, 0.0)
    base = g.mix(g.ramp(g.noise(2.6, 6.0), 0.35, 0.65), (0.150, 0.092, 0.056), (0.235, 0.165, 0.110))
    base = g.mix(g.ramp(g.noise(7.0, 6.0), 0.50, 0.70, 0.0, 0.8), base, (0.085, 0.052, 0.034))
    base = g.mix(g.ramp(g.noise(17.0, 5.0), 0.60, 0.72, 0.0, 0.7), base, (0.300, 0.240, 0.180))
    warp = g.nodes.new("ShaderNodeTexNoise")
    warp.inputs["Scale"].default_value = 3.0
    g.links.new(g.pos, warp.inputs["Vector"])
    bent = g.nodes.new("ShaderNodeVectorMath")
    bent.operation = "MULTIPLY_ADD"
    g.links.new(warp.outputs["Color"], bent.inputs[0])
    bent.inputs[1].default_value = (0.35, 0.35, 0.35)
    g.links.new(g.pos, bent.inputs[2])
    cells = g.nodes.new("ShaderNodeTexVoronoi")
    cells.feature = "DISTANCE_TO_EDGE"
    cells.inputs["Scale"].default_value = 3.6
    g.links.new(bent.outputs[0], cells.inputs["Vector"])
    where = g.ramp(g.noise(1.9, 3.0), 0.42, 0.60)
    crack = g.math("MULTIPLY", g.ramp(cells.outputs["Distance"], 0.004, 0.022, 1.0, 0.0), where)
    base = g.mix(crack, base, (0.022, 0.014, 0.010))
    base, mud = M.add_mud(g, base, 0.55, fade=0.35)
    thumbs = g.math("ADD", g.math("MULTIPLY", g.noise(9.0, 3.0), 0.6), g.math("MULTIPLY", g.noise(55.0, 4.0), 0.14))
    g.bump(g.math("SUBTRACT", thumbs, g.math("MULTIPLY", crack, 0.8)), 0.030, 0.8)
    return g.finish(base, g.ramp(g.noise(6.0), 0.3, 0.7, 0.72, 0.98))


def model(obj, rough=0.022):
    """Scraped, gouged and slumped surface."""
    P.displace(obj, lambda p, n: rough * P.fbm(p, 2.2) + 0.55 * rough * P.fbm(p, 6.5) - 0.8 * rough * P.ridge(p, 3.1, (1, 1, 0.55)) ** 3)
    return obj


def stones(places, granite, triangles=60):
    out = []
    for k, (x, y, z, size) in enumerate(places):
        rock = blob("stone", [((x, y, z), (size, size * 0.72, size * 0.85))], granite, triangles, size / 6, 2)
        P.displace(rock, lambda p, n: size * 0.28 * P.fbm(p + Vector((k * 3.1, 0, 0)), 1.1 / size))
        out.append(rock)
    return out


def band(centre, axis, radius, width, iron, flat=1.0):
    """A riveted iron hoop round a limb."""
    c, d = G(*centre), G(*axis).normalized()
    u = d.orthogonal().normalized()
    w = d.cross(u)
    path = [c + (u * math.cos(a) + w * math.sin(a) * flat) * radius for a in (k * math.tau / 28 for k in range(28))]
    hoop = P.tube("band", path, width, iron, 8, closed=True, flat=0.28, up=[(p - c).normalized() for p in path])
    return share(hoop, 260)


def limb_materials():
    return clay("clay"), M.steel("rustiron", (0.105, 0.050, 0.028), 0.5, 0.8), granite_rock()


def granite_rock():
    g = M.Graph("granite", 0.85, 0.0)
    base = g.mix(g.ramp(g.noise(60.0, 3.0), 0.35, 0.65), (0.085, 0.085, 0.088), (0.20, 0.195, 0.185))
    g.bump(g.noise(28.0, 6.0), 0.010)
    return g.finish(g.mix(g.ramp(g.noise(5.0, 5.0), 0.5, 0.7, 0.0, 0.7), base, M.MUD))


def golem():
    earth, rust, rock = limb_materials()
    violet = M.glow("core", (0.72, 0.42, 1.0))
    pieces = {}
    torso = [((0, 1.66, -0.02), (0.60, 0.30, 0.42)), ((0, 1.95, 0.02), (0.62, 0.36, 0.46)), ((0, 2.32, 0.02), (0.80, 0.42, 0.52)), ((0, 2.62, -0.08), (0.86, 0.34, 0.46)),
             ((0, 2.84, -0.20), (0.62, 0.26, 0.36)), ((0, 2.10, 0.26), (0.46, 0.30, 0.30))]
    for s in (-1, 1):
        torso += [((s * 0.40, 2.50, 0.30), (0.40, 0.30, 0.26)), ((s * 0.98, 2.72, -0.06), (0.34, 0.33, 0.34)), ((s * 0.52, 2.86, -0.18), (0.40, 0.22, 0.28)), ((s * 0.62, 2.10, -0.10), (0.24, 0.42, 0.34)), ((s * 0.40, 1.60, 0.0), (0.30, 0.26, 0.34))]
    body = blob("torso", torso, earth, 2600, 0.028, 10)
    # A hollow in the chest for the fire.
    P.displace(body, lambda p, n: -0.17 * P.smooth(0.30, 0.20, max(abs(p.x), abs(p.z - 2.25))) * (p.y < -0.1))
    model(body)
    skull = blob("skull", [((0, 3.14, 0.12), (0.235, 0.27, 0.26)), ((0, 2.98, 0.16), (0.22, 0.15, 0.22)), ((0, 3.22, 0.24), (0.225, 0.070, 0.16)), ((0, 3.10, 0.35), (0.050, 0.10, 0.07)),
                           ((-0.15, 3.05, 0.24), (0.09, 0.09, 0.10)), ((0.15, 3.05, 0.24), (0.09, 0.09, 0.10)), ((0, 2.90, 0.02), (0.27, 0.16, 0.26))], earth, 900, 0.016, 5)
    socket = lambda p, s: math.dist((p.x, p.z), (s * 0.095, 3.125))
    P.displace(skull, lambda p, n: (-0.075 * (P.smooth(0.070, 0.030, socket(p, 1)) + P.smooth(0.070, 0.030, socket(p, -1))) - 0.030 * P.smooth(0.022, 0.008, abs(p.z - 2.955)) * P.smooth(0.14, 0.10, abs(p.x))) * (p.y < -0.20))
    model(skull, 0.012)
    parts = [body, skull]
    parts += [share(P.disc("eye", 0.030, 0.012, P.Matrix.Translation(G(s * 0.095, 3.125, 0.315)), violet, 12), 24) for s in (-1, 1)]
    word = [[(0.085, 0.035), (0.085, -0.03)], [(0.085, 0.030), (0.045, 0.030)], [(0.045, 0.035), (0.045, -0.03)], [(0.020, 0.034), (-0.020, 0.034)], [(-0.020, 0.034), (-0.020, -0.03)], [(0.010, 0.034), (0.010, -0.03)],
            [(-0.045, -0.03), (-0.085, 0.035)], [(-0.045, 0.035), (-0.068, 0.005)]]  # the letters on his brow
    parts += [share(P.tube("letter", [G(x, 3.268 + y, 0.392 - 0.9 * x * x - 0.35 * y) for x, y in stroke], 0.0075, violet, 6, up=(0, -1, 0)), 20) for stroke in word]
    parts.append(share(P.new_object("ember", ball(0.0, 2.25, 0.22, 0.19), violet), 160))
    parts += [cyl("bar", (x, 1.98, 0.545 - 0.5 * x * x), (x, 2.53, 0.560 - 0.5 * x * x), 0.022, rust, 30, 8) for x in (-0.18, -0.09, 0.0, 0.09, 0.18)]
    for y in (1.99, 2.52):
        frame = P.tube("sill", [G(x, y, 0.550 - 0.5 * x * x) for x in (-0.27, -0.14, 0.0, 0.14, 0.27)], 0.040, rust, 8, up=(0, 0, 1))
        parts.append(add_detail(share(frame, 60), rivets([(-0.24, y, 0.575), (0.0, y, 0.595), (0.24, y, 0.575)], 0.08, 0.016, rust, (0, 0, 1))))
    parts += [cyl("jamb", (s * 0.255, 1.98, 0.520), (s * 0.255, 2.53, 0.525), 0.036, rust, 40, 8) for s in (-1, 1)]
    girdle = P.Surface(body)
    for y, w in ((1.72, 0.085),):
        path = [girdle.around(k * math.tau / 40, y, 0.012)[0] for k in range(40)]
        parts.append(share(P.tube("girdle", path, w, rust, 8, closed=True, flat=0.22, up=[Vector((p.x, p.y, 0)).normalized() for p in path]), 420))
    chain = [girdle.around(-0.95 + 1.9 * k / 24, 2.70 - 0.90 * k / 24, 0.030)[0] for k in range(25)]
    parts += [share(P.tube("link", [chain[k], chain[k + 1]], 0.030, rust, 6, flat=0.45, up=(0, -1, 0) if k % 2 else (1, 0, 0)), 20) for k in range(24)]
    parts += stones([(-0.55, 2.72, 0.24, 0.13), (0.62, 2.02, 0.28, 0.12), (0.30, 2.92, -0.36, 0.16), (-0.42, 2.25, -0.46, 0.17), (-0.66, 1.92, 0.18, 0.09)], rock)
    pieces["body"] = parts
    for side, s in (("l", -1), ("r", 1)):
        m = lambda p: (s * p[0], p[1], p[2])
        thigh = model(blob("thigh", [(m(HIP), m(KNEE), 0.315, 0.235), ((s * 0.45, 1.28, 0.14), (0.23, 0.30, 0.19)), ((s * 0.46, 0.86, 0.13), (0.20, 0.17, 0.17))], earth, 620, 0.026))
        pieces["thigh_" + side] = [thigh, band((s * 0.445, 1.20, 0.03), (0.05 * s, -0.76, 0.08), 0.318, 0.060, rust)] + stones([(s * 0.66, 1.42, 0.08, 0.10)], rock)
        ankle = (s * 0.46, 0.20, 0.02)
        shin = model(blob("shin", [(m(KNEE), ankle, 0.235, 0.215), ((s * 0.46, 0.56, -0.08), (0.24, 0.26, 0.21)), ((s * 0.47, 0.11, 0.10), (0.27, 0.13, 0.36)), ((s * 0.36, 0.08, 0.42), (0.105, 0.085, 0.12)), ((s * 0.50, 0.08, 0.42), (0.10, 0.080, 0.11)), ((s * 0.62, 0.075, 0.36), (0.09, 0.075, 0.10))], earth, 760, 0.024))
        for v in shin.data.vertices:
            v.co.z = max(v.co.z, -0.02)
        pieces["shin_" + side] = [shin, band((s * 0.462, 0.34, 0.02), (0, 1, 0.05), 0.262, 0.070, rust), band((s * 0.468, 0.68, 0.02), (0, 1, 0.05), 0.282, 0.045, rust)]
        upper = model(blob("upperarm", [(m(SHOULDER), m(ELBOW), 0.300, 0.215), ((s * 1.10, 2.62, -0.04), (0.30, 0.32, 0.31)), ((s * 1.12, 2.28, 0.14), (0.20, 0.26, 0.17))], earth, 620, 0.026))
        pieces["upperarm_" + side] = [upper, band((s * 1.09, 2.36, 0.03), (0.15 * s, -0.75, 0.17), 0.315, 0.055, rust)] + stones([(s * 1.33, 2.56, 0.06, 0.13), (s * 1.22, 2.72, -0.22, 0.10)], rock)
        wrist = (s * 1.12, 1.28, 0.34)
        fist = [(m(ELBOW), wrist, 0.215, 0.225), ((s * 1.17, 1.68, 0.20), (0.27, 0.27, 0.26)), ((s * 1.12, 1.04, 0.38), (0.22, 0.21, 0.25))]
        fist += [((s * 1.12 + 0.105 * k - 0.16, 0.90, 0.52), (0.070, 0.105, 0.100)) for k in range(4)] + [((s * 0.93, 1.03, 0.50), (0.085, 0.13, 0.10))]
        forearm = model(blob("forearm", fist, earth, 860, 0.022, 6), 0.018)
        pieces["forearm_" + side] = [forearm, band((s * 1.125, 1.36, 0.315), (0.05 * s, 0.67, -0.22), 0.272, 0.085, rust), band((s * 1.155, 1.72, 0.20), (0.05 * s, 0.67, -0.22), 0.300, 0.045, rust)]
    return pieces


def ball(x, y, z, r):
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r, matrix=P.Matrix.Translation(G(x, y, z)))
    return bm
