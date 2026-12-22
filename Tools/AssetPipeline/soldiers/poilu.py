"""The French Poilu of 1916-17: horizon-blue greatcoat, puttees, Adrian helmet, full pack and Lebel rifle."""
import math
import bpy
from mathutils import Matrix, Vector
import body
import materials as M
import parts as P

FACE = {
    "nose/nose-hump-incr": 0.5, "nose/nose-scale-vert-incr": 0.3, "cheek/l-cheek-volume-decr": 0.7, "cheek/r-cheek-volume-decr": 0.7,
    "cheek/l-cheek-bones-incr": 0.5, "cheek/r-cheek-bones-incr": 0.5, "chin/chin-width-incr": 0.3, "head/head-age-incr": 0.4,
    "head/head-rectangular": 0.4,
}
MACRO = {"gender": 1.0, "age": 0.58, "muscle": 0.55, "weight": 0.42, "proportions": 0.6, "height": 0.52}
HORIZON = (0.128, 0.168, 0.205)
RIFLE_REST = Vector((2.0, 0.0, 1.0))  # the rifle is modelled off to one side, gripped at this point, muzzle towards -Y
BELT_Z = 1.055


def build():
    """Returns (rig, [parts]). Each part has weights, one bakeable material and a `share` of the triangle budget."""
    human, rig = body.build_human(FACE, MACRO)
    paint_face(human)
    coat_cloth = M.wool("coat", HORIZON, mud_line=0.70)
    made = clothing(human, coat_cloth)
    surface = P.Surface(made["coat"], made["skirt"], reach=0.23)
    result = list(made.values()) + flesh(human) + webbing(surface, coat_cloth) + pack(surface) + helmet(human) + rifle()
    bpy.data.objects.remove(human)
    return rig, result


def share(obj, triangles):
    obj["triangles"] = triangles
    return obj


# ---- Body ------------------------------------------------------------------------------------------------

def paint_face(human):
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
            "stubble": jaw,
            "scalp": P.smooth(-0.020, -0.008, y) * P.smooth(1.540, 1.560, z) * P.smooth(0.084, 0.076, x),
            "flush": front * max(P.smooth(0.026, 0.008, math.dist((x, z), (0.042, 1.612))), P.smooth(0.016, 0.006, math.dist((x, z), (0.0, 1.605)))),
            "socket": front * P.smooth(0.021, 0.010, math.dist((x, z), (0.028, 1.640))),
        }
        for n, value in values.items():
            layers[n].data[v.index].value = value


def flesh(human):
    skin = M.skin("skin")
    head = P.cut(human, "head", ["body"], lambda c: c.z > 1.475 and abs(c.x) < 0.12, skin)
    P.subdivide(head, 1)
    hands = P.cut(human, "hands", ["body"], lambda c: abs(c.x) > 0.478 and c.z < 1.2, skin)
    P.subdivide(hands, 1)
    eyes = P.cut(human, "eyes", ["helper-l-eye", "helper-r-eye"], lambda c: True, M.eye("eye", (0.0295, 1.642)))
    whiskers = P.cut(human, "moustache", ["body"], lambda c: 1.578 < c.z - 0.12 * abs(c.x) < 1.597 and abs(c.x) < 0.040 and c.y < -0.12, M.hair("moustache", (0.075, 0.045, 0.026)))
    P.subdivide(whiskers, 2)
    P.displace(whiskers, lambda p, n: 0.0015 + 0.010 * P.smooth(0.040, 0.012, abs(p.x)) * P.smooth(1.574, 1.583, p.z - 0.12 * abs(p.x))
               * P.smooth(1.601, 1.592, p.z - 0.12 * abs(p.x)) * (0.75 + 0.5 * P.fbm(p, 160, (1, 1, 0.3))))
    return [share(head, 1300), share(hands, 700), share(eyes, 60), share(whiskers, 90)]


# ---- Clothing --------------------------------------------------------------------------------------------

def clothing(human, cloth):
    tights = ["helper-tights"]
    coat = P.cut(human, "coat", tights, lambda c: 1.0 < c.z < 1.50 or abs(c.x) > 0.24, cloth)
    P.displace(coat, lambda p, n: 0.012 + 0.010 * P.smooth(1.30, 1.10, p.z) * (abs(p.x) < 0.24) + 0.007 * P.smooth(0.24, 0.40, abs(p.x)))
    P.subdivide(coat, 2)

    def coat_folds(p, n):
        arm = P.smooth(0.21, 0.27, abs(p.x))
        elbow = math.exp(-((abs(p.x) - 0.36) / 0.055) ** 2)
        waist = math.exp(-((p.z - 1.10) / 0.07) ** 2) * (1 - arm)
        armpit = math.exp(-(math.dist((abs(p.x), p.z), (0.17, 1.33)) / 0.07) ** 2)
        folds = P.ridge(p, 13, (0.45, 1, 1.5)) ** 2
        return 0.0045 * P.fbm(p, 6) + folds * (0.004 + 0.012 * elbow * arm + 0.010 * waist + 0.008 * armpit) + 0.014 * P.smooth(0.40, 0.46, abs(p.x)) * P.smooth(0.500, 0.488, abs(p.x))
    P.displace(coat, coat_folds)

    skirt = P.cut(human, "skirt", ["helper-skirt"], lambda c: c.z > 0.56, cloth)
    P.displace(skirt, lambda p, n: 0.020 + 0.03 * P.smooth(1.0, 0.6, p.z))
    P.subdivide(skirt, 2)

    def skirt_folds(p, n):
        angle = math.atan2(p.x, -p.y)
        hang = P.smooth(1.06, 0.80, p.z)
        pleats = 0.5 + 0.5 * math.sin(angle * 11 + 2.2 * P.fbm(p, 3))
        opening = math.exp(-(angle / 0.055) ** 2)  # the front edges meet a little left of centre
        return hang * (0.020 * pleats ** 1.6 + 0.010 * P.fbm(p, 7)) + 0.005 * P.ridge(p, 11, (1, 1, 0.5)) - 0.014 * opening * hang + 0.008 * P.smooth(0.585, 0.565, p.z)
    P.displace(skirt, skirt_folds)
    P.apply_modifier(skirt, "SOLIDIFY", thickness=0.008, offset=-1)

    trousers = P.cut(human, "trousers", tights, lambda c: 0.40 < c.z < 0.72 and abs(c.x) < 0.24, M.wool("trousers", (0.145, 0.19, 0.24), mud_line=0.62))
    P.displace(trousers, lambda p, n: 0.012)
    P.subdivide(trousers, 1)
    P.displace(trousers, lambda p, n: 0.012 * P.ridge(p, 11, (0.6, 0.6, 1.6)) * P.smooth(0.64, 0.46, p.z))

    puttees = P.cut(human, "puttees", tights, lambda c: 0.115 < c.z < 0.445 and abs(c.x) < 0.3, M.wool("puttees", (0.12, 0.155, 0.19), mud_line=0.40, mud_strength=0.85))
    P.subdivide(puttees, 3)

    def wraps(p, n):
        side = 1 if p.x > 0 else -1
        turn = math.atan2(p.x - side * 0.17, -(p.y + 0.01)) * side / math.tau
        step = (p.z / 0.036 + turn) % 1.0
        return 0.011 + 0.0055 * step + 0.002 * P.fbm(p, 20)  # each turn overlaps the one below it
    P.displace(puttees, wraps)

    boots = P.cut(human, "boots", tights, lambda c: c.z < 0.155 and abs(c.x) < 0.33, M.leather("boots", (0.055, 0.032, 0.018), mud_line=0.13))
    P.displace(boots, lambda p, n: 0.011)
    P.subdivide(boots, 2)
    for v in boots.data.vertices:
        if v.co.z < 0.022:
            v.co.z = -0.012  # flat hobnailed sole
            v.co.xy += v.normal.xy * 0.006
    P.displace(boots, lambda p, n: 0.004 * P.ridge(p, 26, (0.4, 1.6, 1)) * P.smooth(0.03, 0.07, p.z))
    for v in boots.data.vertices:
        v.co.z += 0.012

    return {"coat": share(coat, 1050), "skirt": share(skirt, 620), "trousers": share(trousers, 180), "puttees": share(puttees, 330), "boots": share(boots, 420)}


# ---- Kit -------------------------------------------------------------------------------------------------

def ring_on(surface, z, lift, count=40, tilt=0.0):
    return [surface.around(k * math.tau / count, z + tilt * math.cos(k * math.tau / count), lift)[0] for k in range(count)]


def webbing(surface, cloth):
    hide, brass = M.leather("webbing", (0.105, 0.050, 0.024)), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42)
    canvas = M.wool("canvas", (0.19, 0.155, 0.10), mud_line=0.85)
    out = []

    belt_path = ring_on(surface, BELT_Z, 0.006)
    outward = [Vector((p.x, p.y, 0)).normalized() for p in belt_path]
    belt = P.tube("belt", belt_path, 0.023, hide, 8, closed=True, flat=0.16, up=outward)
    out.append(share(P.bind_like(belt, surface), 240))
    buckle, n = surface.around(0.0, BELT_Z, 0.012)
    out.append(share(P.bind_to(P.box("buckle", (0.046, 0.007, 0.050), Matrix.Translation(buckle), brass, 0.002), surface.weights_at(buckle)), 24))

    for side in (-1, 1):
        for name, angle, z, size in (("pouch", 0.62, BELT_Z - 0.012, (0.105, 0.045, 0.082)),):
            at, n = surface.around(side * angle, z, 0.024)
            face = Matrix.Translation(at) @ Matrix.Rotation(math.atan2(n.x, -n.y), 4, "Z")
            out.append(share(P.bind_to(P.box(name, size, face, hide, 0.009), surface.weights_at(at)), 60))
            out.append(share(P.bind_to(P.box("flap", (size[0] + 0.006, size[1] + 0.006, 0.034), face @ Matrix.Translation((0, -0.002, 0.026)), hide, 0.007), surface.weights_at(at)), 40))
        # Shoulder straps: up the chest from the pouch, over the shoulder and down to the pack.
        path, ups = [], []
        for t in range(13):
            f = t / 12
            z = BELT_Z + 0.03 + f * 0.345
            p, n = surface.around(side * (0.50 - 0.02 * f + 0.05 * math.sin(f * 3)), z, 0.006)
            p.x += (side * (0.082 + 0.018 * f) - p.x) * 0.85
            q, qn, _, _ = surface.tree.find_nearest(p)
            path.append(q + qn * 0.006)
            ups.append(qn)
        for t in range(1, 8):
            f = t / 7
            q, qn, _, _ = surface.tree.find_nearest(Vector((side * 0.100, -0.085 + 0.20 * f, 1.52 - 0.14 * f ** 3)))
            path.append(q + qn * 0.006)
            ups.append(qn)
        strap = P.tube("strap", path, 0.016, hide, 6, flat=0.18, up=ups)
        out.append(share(P.bind_like(strap, surface), 130))

    # Coat collar and a wool scarf under it.
    collar = P.tube("scarf", [Vector((0.074 * math.sin(a), -0.040 - 0.078 * math.cos(a), 1.500 - 0.020 * math.cos(a))) for a in (k * math.tau / 28 for k in range(28))],
                    [0.022 + 0.004 * math.sin(k * 2.1) for k in range(28)], M.wool("scarf", (0.13, 0.12, 0.10), mud_line=0.0), 10, closed=True, flat=1.25)
    out.append(share(P.bind_to(collar, {"Neck": 0.45, "Spine2": 0.55}), 220))
    for side in (-1, 1):
        for k in range(5):
            at, n = surface.around(side * 0.27, 1.12 + k * 0.075, 0.003)
            if k * 0.075 > 0.31:
                continue
            button = P.disc("button", 0.0105, 0.006, Matrix.Translation(at) @ Matrix.Rotation(math.atan2(n.x, -n.y), 4, "Z"), brass, 8)
            out.append(share(P.bind_to(button, surface.weights_at(at)), 12))

    # Haversack on the left hip, two-litre canteen on the right.
    at, n = surface.around(1.75, 0.93, 0.045)
    face = Matrix.Translation(at) @ Matrix.Rotation(math.atan2(n.x, -n.y), 4, "Z")
    sack = P.box("haversack", (0.24, 0.085, 0.23), face, canvas, 0.030, 3)
    P.subdivide(sack, 2)
    P.displace(sack, lambda p, _: 0.012 * P.fbm(p, 9) + 0.006 * P.ridge(p, 14))
    out.append(share(P.bind_to(sack, {"Hips": 0.85, "LeftUpLeg": 0.15}), 120))
    at, n = surface.around(-1.75, 0.92, 0.050)
    flask = P.box("canteen", (0.17, 0.085, 0.19), Matrix.Translation(at) @ Matrix.Rotation(math.atan2(n.x, -n.y), 4, "Z"), M.wool("canteen", HORIZON, mud_line=0.8), 0.036, 4)
    out.append(share(P.bind_to(flask, {"Hips": 0.85, "RightUpLeg": 0.15}), 130))
    for side, angle in ((1, 1.75), (-1, -1.75)):
        path = []
        for t in range(18):  # slings cross the chest from the opposite shoulder
            f = t / 17
            x = side * (0.165 - 0.265 * f)
            q, qn, _, _ = surface.tree.find_nearest(Vector((x, -0.20 + 0.10 * f ** 4, 1.04 + 0.44 * f)))
            path.append(q + qn * 0.005)
        out.append(share(P.bind_like(P.tube("sling", path, 0.013, canvas if side > 0 else hide, 6, flat=0.2, up=[Vector((0, -1, 0.2))] * 18), surface), 90))
    return out


def pack(surface):
    canvas, blanket = M.wool("packcloth", (0.10, 0.085, 0.060), mud_line=0.7), M.wool("blanket", (0.16, 0.12, 0.085), mud_line=0.0)
    hide, tin = M.leather("packstraps", (0.075, 0.038, 0.02)), M.steel("tin", (0.24, 0.24, 0.23), 0.75, 0.42)
    back = surface.around(math.pi, 1.27, 0.0)[0].y
    mid = back + 0.072
    frame = Matrix.Translation((0, mid, 1.265))
    out = [P.box("pack", (0.30, 0.125, 0.33), frame, canvas, 0.020, 3)]
    P.subdivide(out[0], 2)
    P.displace(out[0], lambda p, n: 0.009 * P.fbm(p, 9) + 0.004 * P.ridge(p, 16))
    share(out[0], 160)
    # Rolled blanket over the top and down both sides.
    path = [Vector((-0.185, mid, 1.14)), Vector((-0.187, mid, 1.25)), Vector((-0.180, mid, 1.38)), Vector((-0.135, mid, 1.455)), Vector((0, mid, 1.472)),
            Vector((0.135, mid, 1.455)), Vector((0.180, mid, 1.38)), Vector((0.187, mid, 1.25)), Vector((0.185, mid, 1.14))]
    roll = P.tube("blanket", path, 0.048, blanket, 14, up=(0, 1, 0))
    P.subdivide(roll, 2)
    P.displace(roll, lambda p, n: 0.010 * P.ridge(p, 17) + 0.006 * P.fbm(p, 10))
    out.append(share(roll, 300))
    out.append(share(P.box("messtin", (0.15, 0.085, 0.115), Matrix.Translation((0, mid + 0.098, 1.335)), tin, 0.022, 3), 110))
    out.append(share(P.box("tinlid", (0.158, 0.092, 0.022), Matrix.Translation((0, mid + 0.098, 1.392)), tin, 0.006), 40))
    for x in (-0.095, 0.095):
        out.append(share(P.box("packstrap", (0.020, 0.138, 0.345), Matrix.Translation((x, mid, 1.265)), hide, 0.004, 1), 24))
        out.append(share(P.box("rollstrap", (0.020, 0.112, 0.112), Matrix.Translation((x * 1.05, mid, 1.468)), hide, 0.012, 2), 40))
    for o in out:
        P.bind_to(o, {"Spine2": 0.8, "Spine1": 0.2})
    return out


def helmet(human):
    """Adrian helmet: shallow bowl, sloping brim longer at front and back, crest along the top, grenade badge."""
    paint = M.steel("helmet", (0.10, 0.10, 0.10), 0.7, 0.55, paint=(0.120, 0.160, 0.205))
    skull = [v.co for v in human.data.vertices if v.co.z > 1.665 and any(g.group == human.vertex_groups["body"].index for g in v.groups)]
    cy = (min(p.y for p in skull) + max(p.y for p in skull)) / 2
    top = max(p.z for p in skull)
    rx, ry = max(p.x for p in skull) + 0.021, (max(p.y for p in skull) - min(p.y for p in skull)) / 2 + 0.021
    rim = 1.676
    height = top + 0.026 - rim
    segments = 48
    profile = [(math.cos(a), math.sin(a)) for a in (k * math.pi / 2 / 9 for k in range(9))]

    def ring(scale, z, brim=0.0, drop=0.0):
        pts = []
        for k in range(segments):
            a = k * math.tau / segments
            s, c = math.sin(a), -math.cos(a)  # c = -1 at the front
            reach = brim * (0.45 + 0.55 * abs(c) ** 1.5)
            pts.append(Vector((s * (rx * scale + reach), cy + c * (ry * scale + reach), z - drop * (0.6 + 0.4 * abs(c)))))
        return pts
    shell = [ring(0.985, rim - 0.004, 0.036, 0.021), ring(1.0, rim, 0.040, 0.018), ring(1.0, rim + 0.002, 0.018, 0.006), ring(1.0, rim + 0.004)]
    shell += [ring(c * 0.985, rim + 0.006 + height * s) for c, s in profile]
    bowl = P.loft("helmet", shell, paint, cap=True)
    lining = P.loft("lining", [ring(0.985, rim - 0.004, 0.034, 0.020), ring(0.95, rim + 0.004), ring(0.90, rim + 0.03)], M.leather("lining", (0.03, 0.018, 0.012)))
    crest_path = [Vector((0, cy + ry * math.cos(a), rim + 0.010 + (height + 0.004) * math.sin(a))) for a in (0.55 + k * (math.pi - 1.30) / 14 for k in range(15))]
    crest = P.tube("crest", crest_path, [0.005 + 0.006 * math.sin(math.pi * k / 14) for k in range(15)], paint, 8, flat=1.35)
    badge = P.disc("badge", 0.013, 0.007, Matrix.Translation((0, cy - ry * 0.965, rim + 0.036)) @ Matrix.Rotation(-0.30, 4, "X"), paint, 10, 1.45)
    strap_path = [Vector((math.sin(a) * 0.079, -0.062 - 0.012 * math.cos(a) - 0.030 * max(0, -math.cos(a)), 1.588 + 0.100 * math.cos(a))) for a in (k * math.tau / 28 for k in range(28))]
    head = P.Surface(P.cut(human, "tmphead", ["body"], lambda c: c.z > 1.45 and abs(c.x) < 0.12, None))
    strap_path = [(lambda q: q[0] + q[1] * 0.004)(head.tree.find_nearest(p)) for p in strap_path if p.z < 1.672]
    strap_path.sort(key=lambda p: p.x)
    chin = P.tube("chinstrap", strap_path, 0.0065, M.leather("chinstrap", (0.05, 0.026, 0.015)), 6, flat=0.3, up=[Vector((p.x, p.y + 0.05, p.z - 1.62)).normalized() for p in strap_path])
    bpy.data.objects.remove(bpy.data.objects["tmphead"])
    out = [share(bowl, 520), share(lining, 90), share(crest, 110), share(badge, 20), share(chin, 90)]
    for o in out:
        P.bind_to(o, {"Head": 1.0})
    return out


def rifle():
    """Lebel Mle 1886 with its long cruciform bayonet."""
    walnut, iron = M.wood("walnut", (0.150, 0.072, 0.032)), M.steel("gunmetal", (0.060, 0.060, 0.064), 0.85, 0.38)
    blade = M.steel("blade", (0.36, 0.36, 0.37), 0.9, 0.30)
    at = lambda y, z, x=0.0: RIFLE_REST + Vector((x, -y, z))  # y forward along the barrel, z up from the grip

    def stock(points, material, name, sides=10):
        return P.tube(name, [at(y, z) for y, z, _, _ in points], [w for _, _, w, _ in points], material, sides, flat=points[0][3])
    out = [
        share(stock([(-0.365, -0.055, 0.021, 2.6), (-0.350, -0.055, 0.0225, 0), (-0.20, -0.034, 0.0205, 0), (-0.085, -0.008, 0.0165, 0), (0.0, 0.004, 0.0155, 0), (0.05, 0.008, 0.017, 0)], walnut, "butt"), 120),
        share(stock([(0.04, 0.012, 0.0205, 1.35), (0.20, 0.014, 0.0215, 0), (0.45, 0.018, 0.0185, 0), (0.80, 0.022, 0.0155, 0)], walnut, "forestock"), 90),
        share(P.box("receiver", (0.036, 0.200, 0.046), Matrix.Translation(at(0.11, 0.030)), iron, 0.009, 2), 60),
        share(P.tube("barrel", [at(0.18, 0.040), at(0.60, 0.040), at(0.935, 0.040)], [0.0125, 0.0105, 0.0090], iron, 8), 48),
        share(P.tube("bolt", [at(0.055, 0.040), at(0.055, 0.036, 0.034), at(0.050, 0.018, 0.058)], [0.006, 0.0055, 0.010], iron, 6), 40),
        share(P.tube("guard", [at(0.02, -0.012), at(0.035, -0.040), at(0.085, -0.042), at(0.105, -0.010)], 0.0045, iron, 5), 36),
        share(P.box("buttplate", (0.040, 0.007, 0.115), Matrix.Translation(at(-0.368, -0.055)), iron, 0.003, 1), 20),
        share(P.box("sight", (0.016, 0.045, 0.016), Matrix.Translation(at(0.26, 0.058)), iron, 0.003, 1), 16),
        share(P.box("band", (0.040, 0.016, 0.052), Matrix.Translation(at(0.46, 0.024)), iron, 0.006, 1), 24),
        share(P.box("nosecap", (0.034, 0.030, 0.044), Matrix.Translation(at(0.795, 0.026)), iron, 0.006, 1), 24),
        share(P.tube("hilt", [at(0.835, 0.018), at(0.945, 0.018)], 0.0115, M.steel("hiltbrass", (0.30, 0.20, 0.09), 0.8, 0.45), 8, flat=1.3), 32),
        share(P.tube("blade", [at(0.945, 0.018), at(1.25, 0.018), at(1.455, 0.018)], [0.0068, 0.0052, 0.0008], blade, 4), 24),
        share(P.tube("rifle_sling", [at(-0.23, -0.080), at(-0.10, -0.095), at(0.12, -0.085), at(0.32, -0.050), at(0.45, -0.008)], 0.013, M.leather("riflesling", (0.09, 0.045, 0.022)), 6, flat=0.18), 60),
    ]
    for o in out:
        P.bind_to(o, {"Rifle": 1.0})
    return out
