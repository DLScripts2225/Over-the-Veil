"""Shell-shattered trees. Each is a stump and a trunk that part 0.9 m up, so that the game can topple the trunk.

Origins: the stump's on the ground, the trunk's at the break. Lengths must match TreeView.cs.
"""
import math
import random
import bmesh
from mathutils import Vector, noise
import materials as M
import parts as P
from common import share
from forge import G

BREAK, LENGTHS = 0.9, (2.6, 3.7, 4.8, 5.7)


def bark():
    g = M.Graph("bark", 0.92, 0.0)
    ridges = g.noise(46.0, 6.0, stretch=(1.0, 1.0, 0.10))
    base = g.mix(g.ramp(ridges, 0.36, 0.64), (0.026, 0.021, 0.017), (0.088, 0.074, 0.060))
    base = g.mix(g.ramp(g.noise(2.2, 5.0), 0.46, 0.72, 0.0, 0.45), base, (0.066, 0.070, 0.050))  # lichen
    base = g.mix(g.ramp(g.noise(1.6, 4.0), 0.52, 0.76, 0.0, 0.75), base, (0.016, 0.014, 0.013))  # scorched
    g.bump(ridges, 0.02, 0.9)
    return g.finish(base)


def split():
    g = M.Graph("split", 0.85, 0.0)
    grain = g.noise(70.0, 4.0, stretch=(1.0, 1.0, 0.06))
    g.bump(grain, 0.004, 0.8)
    return g.finish(g.mix(g.ramp(grain, 0.34, 0.66), (0.120, 0.080, 0.045), (0.330, 0.245, 0.150)))


def limb(name, points, radius, material, triangles, seed, sides=40, rough=0.10, flare=0.0, lift=0.0):
    """A crooked, ridged branch through game `points`; `radius` is (thick end, thin end)."""
    path, radii, steps = [], [], 14
    for i, (a, b) in enumerate(zip(points, points[1:])):
        for k in range(steps + (i == len(points) - 2)):
            t = (i + k / steps) / (len(points) - 1)
            path.append(G(*(p + (q - p) * k / steps for p, q in zip(a, b))))
            radii.append(radius[0] + (radius[1] - radius[0]) * t + flare * max(0.0, 1 - t * 3.0) ** 2)
    obj = P.tube(name, path, radii, material, sides, up=(path[-1] - path[0]).orthogonal())
    shift = Vector((seed * 3.7, seed * 1.9, seed * 5.3))
    for v in obj.data.vertices:
        n = noise.noise(Vector((v.co.x * 9, v.co.y * 9, (v.co.z + lift) * 1.6)) + shift) * rough
        n += noise.noise((v.co + Vector((0, 0, lift))) * 2.2 + shift) * rough * 1.2
        v.co += v.normal * n * radius[0] * 1.4
    return share(obj, triangles)


def splinters(name, at, up, radius, count, length, material, rng):
    """A crown of torn fibres round `at`, pointing along `up`."""
    bm = bmesh.new()
    centre, axis = G(*at), G(*up).normalized()
    u = axis.orthogonal().normalized()
    w = axis.cross(u)
    for k in range(count):
        a, r = k / count * math.tau + rng.uniform(-0.2, 0.2), radius * rng.uniform(0.35, 0.86)
        out = u * math.cos(a) + w * math.sin(a)
        foot, tip = centre + out * r - axis * 0.10, centre + out * r * rng.uniform(0.7, 1.15) + axis * length * rng.uniform(0.25, 1.0)
        side = axis.cross(out) * radius * rng.uniform(0.25, 0.42)
        base = [bm.verts.new(foot + side), bm.verts.new(foot + out * radius * 0.16), bm.verts.new(foot - side), bm.verts.new(foot - out * radius * 0.16)]
        top = bm.verts.new(tip)
        for i in range(4):
            bm.faces.new((base[i], base[(i + 1) % 4], top))
        bm.faces.new(base[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return share(P.new_object(name, bm, material), 9999)


def tree_parts(k, skin, wood):
    rng, length, r = random.Random(40 + k), LENGTHS[k], 0.165 + 0.022 * k
    stump = [limb("stump", [(0, -0.25, 0), (0.01, 0.35, 0.0), (0, BREAK, 0)], (r * 1.12, r), skin, 90, k, flare=r * 0.9),
             splinters("fibres", (0, BREAK, 0), (0, 1, 0), r, 13, 0.34, wood, rng)]
    for i in range(5):
        a = i / 5 * math.tau + rng.uniform(-0.3, 0.3)
        c, s, reach = math.cos(a), math.sin(a), rng.uniform(0.55, 0.85)
        stump.append(limb("root", [(c * r * 0.6, 0.22, s * r * 0.6), (c * reach * 0.6, 0.05, s * reach * 0.6), (c * reach, -0.14, s * reach)], (0.10, 0.03), skin, 22, i, 16))

    bend = lambda y: (0.10 * math.sin(y * 0.9 + k), y, 0.10 * math.sin(y * 0.7 + k * 2.0) - 0.10 * math.sin(k * 2.0))
    base = bend(0.0)[0]
    spine = [(bend(y)[0] - base, y, bend(y)[2]) for y in (length * i / 5 for i in range(6))]
    spine[0] = (0.0, -0.05, 0.0)  # overlaps the stump, and shares its bumps, so a standing tree shows no seam
    trunk = [limb("trunk", spine, (r * 1.02, r * 0.50), skin, 170, k, lift=BREAK),
             splinters("fibres", (0, 0.02, 0), (0, -1, 0), r, 9, 0.12, wood, rng),
             splinters("fibres", spine[-1], (0.08, 1, 0), r * 0.52, 14, 0.32, wood, rng)]
    for i in range(3 + k * 2):
        t = 0.34 + 0.60 * (i + rng.random()) / (3 + k * 2)
        at = [spine[int(t * 5)][j] + (spine[min(5, int(t * 5) + 1)][j] - spine[int(t * 5)][j]) * (t * 5 % 1) for j in range(3)]
        a, reach, lift = i * 2.4 + rng.uniform(-0.4, 0.4), rng.uniform(0.35, 1.45) * (1.15 - t * 0.4), rng.uniform(0.25, 0.9)
        mid = (at[0] + math.cos(a) * reach * 0.5, at[1] + reach * 0.5 * lift, at[2] + math.sin(a) * reach * 0.5)
        a += rng.uniform(-0.6, 0.6)
        end = (mid[0] + math.cos(a) * reach * 0.5, mid[1] + reach * rng.uniform(0.1, 0.7), mid[2] + math.sin(a) * reach * 0.5)
        thick = 0.075 * (1.2 - t * 0.5)
        trunk.append(limb("branch", [at, mid, end], (thick, thick * 0.45), skin, 34, i + k * 9, 14))
        trunk.append(splinters("fibres", end, [q - p for p, q in zip(mid, end)], thick * 0.5, 4, 0.14, wood, rng))
        if reach > 0.8:
            b = a + rng.choice((-0.9, 0.9))
            trunk.append(limb("twig", [mid, (mid[0] + math.cos(b) * 0.42, mid[1] + rng.uniform(0.1, 0.45), mid[2] + math.sin(b) * 0.42)], (thick * 0.55, 0.010), skin, 12, i, 10))
    return stump, trunk


def tree():
    skin, wood, pieces = bark(), split(), {}
    for k, name in enumerate("abcd"):
        pieces[name + "_stump"], pieces[name + "_trunk"] = tree_parts(k, skin, wood)
    for i, parts in enumerate(pieces.values()):
        for part in parts:  # each trunk stands on its stump while baking, so the bark runs on; the mesh itself stays centred
            part.location += G(i // 2 * 4.0 - 6.0, i % 2 * BREAK, 0.0)
    return pieces
