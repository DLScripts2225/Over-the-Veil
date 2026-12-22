"""What every foot soldier shares: face and hands, boots, straps, buttons and helmet fittings."""
import math
import bpy
from mathutils import Matrix, Vector
import materials as M
import parts as P

MACRO = {"gender": 1.0, "age": 0.58, "muscle": 0.55, "weight": 0.42, "proportions": 0.6, "height": 0.52}  # one build, so all share a skeleton
RIFLE_REST = Vector((2.0, 0.0, 1.0))  # the rifle is modelled off to one side, gripped at this point, muzzle towards -Y
SHIELD_REST = Vector((-2.0, 0.0, 1.0))  # and so is the Templars' shield, on a bone of its own
BELT_Z = 1.055
BACK, CHEST = {"Spine2": 0.8, "Spine1": 0.2}, {"Spine2": 0.7, "Spine1": 0.3}  # what packs and plates move with
BROWN, DARK, FAIR, GREY = (0.075, 0.045, 0.026), (0.030, 0.020, 0.013), (0.19, 0.125, 0.065), (0.15, 0.14, 0.125)


def share(obj, triangles):
    obj["triangles"] = triangles
    return obj


def steel_paint(colour, rough=0.62):
    return M.steel("helmet", (0.10, 0.10, 0.10), 0.7, rough, paint=colour)


def facing(at, n):
    """A frame at `at` whose -Y side looks along the surface normal `n`."""
    return Matrix.Translation(at) @ Matrix.Rotation(math.atan2(n.x, -n.y), 4, "Z")


def paint_face(human, stubble=1.0):
    lips = human.vertex_groups["lips"].index
    names = ("lips", "brow", "stubble", "flush", "socket", "scalp")
    layers = {n: human.data.attributes.new(n, "FLOAT", "POINT") for n in names}
    for v in human.data.vertices:
        x, y, z = abs(v.co.x), v.co.y, v.co.z
        front = P.smooth(-0.045, -0.085, y)
        jaw = P.smooth(1.615, 1.585, z) * P.smooth(1.49, 1.52, z) * P.smooth(0.015, -0.03, y)
        values = {
            "lips": max((g.weight for g in v.groups if g.group == lips), default=0.0),
            "brow": front * P.smooth(0.0075, 0.003, abs(z - (1.668 - 0.10 * max(0.0, x - 0.032)))) * P.smooth(0.008, 0.014, x) * P.smooth(0.056, 0.046, x),
            "stubble": jaw * stubble,
            "scalp": P.smooth(-0.020, -0.008, y) * P.smooth(1.540, 1.560, z) * P.smooth(0.084, 0.076, x),
            "flush": front * max(P.smooth(0.026, 0.008, math.dist((x, z), (0.042, 1.612))), P.smooth(0.016, 0.006, math.dist((x, z), (0.0, 1.605)))),
            "socket": front * P.smooth(0.021, 0.010, math.dist((x, z), (0.028, 1.640))),
        }
        for n, value in values.items():
            layers[n].data[v.index].value = value


def flesh(human, whiskers="moustache", hair=BROWN, skin=None, eyes=None, bare_hands=True):
    """`whiskers`: "moustache", "beard" (with moustache) or None."""
    skin = skin or M.skin("skin")
    head = P.cut(human, "head", ["body"], lambda c: c.z > 1.475 and abs(c.x) < 0.12, skin)
    P.subdivide(head, 1)
    out = [share(head, 1300), share(P.cut(human, "eyes", ["helper-l-eye", "helper-r-eye"], lambda c: True, eyes or M.eye("eye", (0.0295, 1.642))), 60)]
    crop = lambda c: (c.y > -0.014 and c.z > 1.552 or c.y > -0.070 and c.z > 1.662) and abs(c.x) < 0.0775
    cropped = P.cut(human, "hair", ["body"], crop, M.hair("hair", hair))
    P.subdivide(cropped, 1)
    P.displace(cropped, lambda p, n: 0.0035 + 0.0025 * P.fbm(p, 90, (1, 1, 0.3)))
    out.append(share(cropped, 220))
    if bare_hands:
        hands = P.cut(human, "hands", ["body"], lambda c: abs(c.x) > 0.478 and c.z < 1.2, skin)
        P.subdivide(hands, 1)
        out.append(share(hands, 700))
    if whiskers:
        out.append(moustache(human, M.hair("moustache", hair)))
    if whiskers == "beard":
        beard = P.cut(human, "beard", ["body"], lambda c: 1.520 < c.z < 1.578 + 0.35 * max(0.0, abs(c.x) - 0.030) and c.y < -0.045 and abs(c.x) < 0.075, M.hair("beard", hair))
        P.subdivide(beard, 1)
        P.displace(beard, lambda p, n: 0.001 + 0.013 * P.smooth(1.582, 1.560, p.z) * P.smooth(-0.045, -0.085, p.y) * (0.7 + 0.6 * P.fbm(p, 120, (1, 1, 0.3))))
        out.append(share(beard, 260))
    return out


def moustache(human, material, reach=0.038, thick=0.0075):
    low = lambda p: p.z - 0.12 * abs(p.x)
    hairs = P.cut(human, "moustache", ["body"], lambda c: 1.578 < low(c) < 1.597 and abs(c.x) < reach and c.y < -0.12, material)
    P.subdivide(hairs, 2)
    P.displace(hairs, lambda p, n: 0.0015 + thick * P.smooth(reach, reach * 0.3, abs(p.x)) * P.smooth(1.574, 1.583, low(p)) * P.smooth(1.601, 1.592, low(p))
               * (0.75 + 0.5 * P.fbm(p, 160, (1, 1, 0.3))))
    return share(hairs, 90)


def ankle_boots(human, leather, top=0.155):
    boots = P.cut(human, "boots", ["helper-tights"], lambda c: c.z < top and abs(c.x) < 0.33, leather)
    P.displace(boots, lambda p, n: 0.011)
    P.subdivide(boots, 2)
    for v in boots.data.vertices:
        if v.co.z < 0.022:
            v.co.z = -0.012  # flat hobnailed sole
            v.co.xy += v.normal.xy * 0.006
    P.displace(boots, lambda p, n: 0.004 * P.ridge(p, 26, (0.4, 1.6, 1)) * P.smooth(0.03, 0.07, p.z))
    for v in boots.data.vertices:
        v.co.z += 0.012
    return boots


def ring_on(surface, z, lift, count=40, tilt=0.0):
    return [surface.around(k * math.tau / count, z + tilt * math.cos(k * math.tau / count), lift)[0] for k in range(count)]


def belt_on(surface, hide, metal):
    path = ring_on(surface, BELT_Z, 0.006)
    belt = P.tube("belt", path, 0.023, hide, 8, closed=True, flat=0.16, up=[Vector((p.x, p.y, 0)).normalized() for p in path])
    at, n = surface.around(0.0, BELT_Z, 0.012)
    buckle = P.box("buckle", (0.046, 0.007, 0.050), Matrix.Translation(at), metal, 0.002)
    return [share(P.bind_like(belt, surface), 240), share(P.bind_to(buckle, surface.weights_at(at)), 24)]


def shoulder_strap(surface, side, hide):
    """Up the chest from the belt, over the shoulder and down to the pack."""
    path, ups = [], []
    for t in range(13):
        f = t / 12
        p, n = surface.around(side * (0.50 - 0.02 * f + 0.05 * math.sin(f * 3)), BELT_Z + 0.03 + f * 0.345, 0.006)
        p.x += (side * (0.082 + 0.018 * f) - p.x) * 0.85
        q, qn, _, _ = surface.tree.find_nearest(p)
        path.append(q + qn * 0.006)
        ups.append(qn)
    for t in range(1, 8):
        f = t / 7
        q, qn, _, _ = surface.tree.find_nearest(Vector((side * 0.100, -0.085 + 0.20 * f, 1.52 - 0.14 * f ** 3)))
        path.append(q + qn * 0.006)
        ups.append(qn)
    return share(P.bind_like(P.tube("strap", path, 0.016, hide, 6, flat=0.18, up=ups), surface), 130)


def sling_across(surface, side, material):
    """A bag strap across the chest: `side` 1 runs from the left shoulder to the right hip."""
    path = []
    for t in range(18):
        f = t / 17
        q, qn, _, _ = surface.tree.find_nearest(Vector((side * (0.165 - 0.265 * f), -0.20 + 0.10 * f ** 4, 1.04 + 0.44 * f)))
        path.append(q + qn * 0.005)
    return share(P.bind_like(P.tube("sling", path, 0.013, material, 6, flat=0.2, up=[Vector((0, -1, 0.2))] * 18), surface), 90)


def button(surface, angle, z, brass):
    at, n = surface.around(angle, z, 0.003)
    return share(P.bind_to(P.disc("button", 0.0105, 0.006, facing(at, n), brass, 8), surface.weights_at(at)), 12)


def neck_ring(name, material, radii, flat, z=1.500, size=(0.074, 0.078)):
    """A scarf or standing collar."""
    count = 28
    path = [Vector((size[0] * math.sin(a), -0.040 - size[1] * math.cos(a), z - 0.020 * math.cos(a))) for a in (k * math.tau / count for k in range(count))]
    ring = P.tube(name, path, [radii + 0.18 * radii * math.sin(k * 2.1) for k in range(count)], material, 10, closed=True, flat=flat)
    return share(P.bind_to(ring, {"Neck": 0.45, "Spine2": 0.55}), 220)


class Skull:
    """Measures of the head that a helmet has to fit over."""
    def __init__(self, human, padding=0.021):
        index = human.vertex_groups["body"].index
        points = [v.co for v in human.data.vertices if v.co.z > 1.665 and any(g.group == index for g in v.groups)]
        front, back = min(p.y for p in points), max(p.y for p in points)
        self.cy, self.top = (front + back) / 2, max(p.z for p in points)
        self.rx, self.ry = max(p.x for p in points) + padding, (back - front) / 2 + padding


def chinstrap(human, colour=(0.05, 0.026, 0.015)):
    path = [Vector((math.sin(a) * 0.079, -0.062 - 0.012 * math.cos(a) - 0.030 * max(0, -math.cos(a)), 1.588 + 0.100 * math.cos(a))) for a in (k * math.tau / 28 for k in range(28))]
    head = P.Surface(P.cut(human, "tmphead", ["body"], lambda c: c.z > 1.45 and abs(c.x) < 0.12, None))
    path = [(lambda q: q[0] + q[1] * 0.004)(head.tree.find_nearest(p)) for p in path if p.z < 1.672]
    path.sort(key=lambda p: p.x)
    bpy.data.objects.remove(bpy.data.objects["tmphead"])
    return share(P.tube("chinstrap", path, 0.0065, M.leather("chinstrap", colour), 6, flat=0.3, up=[Vector((p.x, p.y + 0.05, p.z - 1.62)).normalized() for p in path]), 90)


def bag(surface, name, angle, z, size, material, lift=None, soft=True, triangles=120, bind=None):
    """A box of kit hanging on the clothing at `angle` (0 front, positive to his left)."""
    at, n = surface.around(angle, z, size[1] / 2 if lift is None else lift)
    obj = P.box(name, size, facing(at, n), material, min(size) * 0.3, 3)
    if soft:
        P.subdivide(obj, 2)
        P.displace(obj, lambda p, _: 0.010 * P.fbm(p, 9) + 0.005 * P.ridge(p, 14))
    leg = "LeftUpLeg" if angle > 0 else "RightUpLeg"
    return share(P.bind_to(obj, bind or ({"Hips": 0.85, leg: 0.15} if z < 1.02 else surface.weights_at(at))), triangles)


def buttons(surface, metal, count=5, first=1.13, step=0.068):
    return [button(surface, 0.0, first + k * step, metal) for k in range(count)]
