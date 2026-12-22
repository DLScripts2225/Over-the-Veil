"""Uniform clothing cut from the MPFB body: tunics, greatcoats, trousers, puttees, boots, armour plates."""
import math
import bmesh
from mathutils import Vector
import parts as P
from common import share

TIGHTS = ["helper-tights"]


def tunic(human, cloth, hem=0.80):
    """A field tunic: (body and sleeves, skirt)."""
    tights = TIGHTS
    tunic = P.cut(human, "coat", tights, lambda c: 1.0 < c.z < 1.50 or abs(c.x) > 0.24, cloth)
    P.displace(tunic, lambda p, n: 0.010 + 0.008 * P.smooth(1.30, 1.10, p.z) * (abs(p.x) < 0.24) + 0.004 * P.smooth(0.24, 0.40, abs(p.x)))
    P.subdivide(tunic, 2)

    def folds(p, n):
        arm = P.smooth(0.21, 0.27, abs(p.x))
        elbow = math.exp(-((abs(p.x) - 0.36) / 0.055) ** 2)
        waist = math.exp(-((p.z - 1.10) / 0.06) ** 2) * (1 - arm)
        armpit = math.exp(-(math.dist((abs(p.x), p.z), (0.17, 1.33)) / 0.07) ** 2)
        creases = P.ridge(p, 14, (0.45, 1, 1.5)) ** 2
        fly = 0.004 * P.smooth(0.024, 0.018, abs(p.x)) * (p.y < 0) * (1 - arm)
        cuff = 0.008 * P.smooth(0.425, 0.432, abs(p.x)) * P.smooth(0.500, 0.490, abs(p.x))
        return 0.004 * P.fbm(p, 6) + creases * (0.003 + 0.012 * elbow * arm + 0.009 * waist + 0.008 * armpit) + fly + cuff
    P.displace(tunic, folds)

    # The tunic's skirt ends at mid-thigh.
    skirt = P.cut(human, "skirt", ["helper-skirt"], lambda c: c.z > hem, cloth)
    P.displace(skirt, lambda p, n: 0.016 + 0.012 * P.smooth(1.0, 0.8, p.z))
    P.subdivide(skirt, 2)

    def skirt_folds(p, n):
        angle, hang = math.atan2(p.x, -p.y), P.smooth(1.06, 0.86, p.z)
        opening = math.exp(-(angle / 0.05) ** 2)
        return hang * (0.012 * (0.5 + 0.5 * math.sin(angle * 9 + 2.2 * P.fbm(p, 3))) ** 1.6 + 0.007 * P.fbm(p, 8)) + 0.004 * P.ridge(p, 11, (1, 1, 0.5)) - 0.010 * opening * hang
    P.displace(skirt, skirt_folds)
    P.apply_modifier(skirt, "SOLIDIFY", thickness=0.007, offset=-1)
    return share(tunic, 1050), share(skirt, 420)


def greatcoat(human, cloth):
    """A knee-length coat: (body and sleeves, skirt)."""
    tights = TIGHTS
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
    return share(coat, 1050), share(skirt, 620)


def trousers(human, material, baggy=0.0):
    tights = TIGHTS
    trousers = P.cut(human, "trousers", tights, lambda c: 0.36 < c.z < 0.90 and abs(c.x) < 0.27, material)
    P.displace(trousers, lambda p, n: 0.012 + 0.008 * P.smooth(0.42, 0.50, p.z) + baggy * P.smooth(0.38, 0.55, p.z) * P.smooth(0.88, 0.70, p.z))
    P.subdivide(trousers, 2)
    knee = lambda p: math.exp(-((p.z - 0.50) / 0.07) ** 2)
    P.displace(trousers, lambda p, n: (0.005 + 0.012 * knee(p)) * P.ridge(p, 12, (0.6, 0.6, 1.6)) + 0.005 * P.fbm(p, 7))
    return share(trousers, 460)


def puttees(human, material):
    tights = TIGHTS
    puttees = P.cut(human, "puttees", tights, lambda c: 0.115 < c.z < 0.445 and abs(c.x) < 0.3, material)
    P.subdivide(puttees, 3)

    def wraps(p, n):
        side = 1 if p.x > 0 else -1
        turn = math.atan2(p.x - side * 0.17, -(p.y + 0.01)) * side / math.tau
        step = (p.z / 0.036 + turn) % 1.0
        return 0.011 + 0.0055 * step + 0.002 * P.fbm(p, 20)  # each turn overlaps the one below it
    P.displace(puttees, wraps)
    return share(puttees, 330)


def boot_shafts(human, leather):
    """The upper half of marching boots; the feet are common.ankle_boots."""
    tights = TIGHTS
    shafts = P.cut(human, "shafts", tights, lambda c: 0.115 < c.z < 0.42 and abs(c.x) < 0.33, leather)
    P.subdivide(shafts, 2)
    P.displace(shafts, lambda p, n: 0.015 + 0.012 * P.smooth(0.16, 0.38, p.z) + 0.009 * P.ridge(p, 15, (0.5, 0.5, 1.7)) * P.smooth(0.30, 0.16, p.z))
    P.apply_modifier(shafts, "SOLIDIFY", thickness=0.005, offset=-1)
    return share(shafts, 300)


def cape(human, cloth, reach=0.34, low=1.20):
    """A short cape over shoulders and upper arms."""
    cloak = P.cut(human, "cape", TIGHTS, lambda c: c.z > low and abs(c.x) < reach, cloth)
    P.displace(cloak, lambda p, n: 0.034 + 0.030 * P.smooth(1.42, low, p.z))
    P.subdivide(cloak, 2)
    P.displace(cloak, lambda p, n: 0.016 * (0.5 + 0.5 * math.sin(math.atan2(p.x, -p.y) * 13 + 2 * P.fbm(p, 4))) * P.smooth(1.46, low, p.z) + 0.007 * P.fbm(p, 9))
    P.apply_modifier(cloak, "SOLIDIFY", thickness=0.006, offset=-1)
    return share(cloak, 620)


def gauntlets(human, leather):
    gloves = P.cut(human, "gauntlets", TIGHTS + ["body"], lambda c: abs(c.x) > 0.40 and c.z < 1.2, leather)
    P.displace(gloves, lambda p, n: 0.005 + 0.018 * P.smooth(0.50, 0.42, abs(p.x)))
    P.subdivide(gloves, 1)
    return share(gloves, 800)


def form(human, lift=0.030):
    """A smooth torso to hang armour on, a little outside the clothing."""
    torso = P.cut(human, "form", TIGHTS, lambda c: 0.96 < c.z < 1.50 and abs(c.x) < 0.24, None)
    P.apply_modifier(torso, "SMOOTH", factor=0.8, iterations=12)
    P.displace(torso, lambda p, n: lift + 0.006)
    P.subdivide(torso, 1)
    surface = P.Surface(torso, reach=0.23)
    import bpy
    bpy.data.objects.remove(torso)
    return surface


def plate(surface, angles, heights, material, lift=0.0, flare=0.0, name="plate", bind=None, triangles=160, neckline=0.0, columns=22, rows=10):
    """A bent sheet of steel (or leather) over `angles` (radians, 0 = front) and `heights` (bottom, top) with a turned edge."""
    (a0, a1), (z0, z1) = angles, heights
    bm = bmesh.new()
    grid = []
    for j in range(rows + 1):
        v = j / rows
        line = []
        for i in range(columns + 1):
            u = i / columns
            mid = 1 - abs(2 * u - 1)
            top = z1 - neckline * P.smooth(0.35, 0.95, mid)
            angle = a0 + (a1 - a0) * u
            z = z0 + (top - z0) * v
            p, n = surface.around(angle, z, 0.0)
            out = Vector((math.sin(angle), -math.cos(angle), 0))
            edge = 0.004 * (P.smooth(0.06, 0.0, min(u, 1 - u)) + P.smooth(0.08, 0.0, min(v, 1 - v)))
            line.append(bm.verts.new(p + out * (lift + flare * (1 - v) ** 2 + edge)))
        grid.append(line)
    for a, b in zip(grid, grid[1:]):
        for i in range(columns):
            bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    sheet = P.new_object(name, bm, material)
    middle = sheet.data.polygons[len(sheet.data.polygons) // 2]
    if middle.normal.dot(Vector((middle.center.x, middle.center.y, 0))) < 0:
        sheet.data.flip_normals()
    P.apply_modifier(sheet, "SOLIDIFY", thickness=0.007, offset=1)
    return share(P.bind_to(sheet, bind) if bind else P.bind_like(sheet, surface), triangles)


def line_on(surface, points, radius, material, lift=0.008, name="line", triangles=24, bind=None, closed=False):
    """A raised line through (angle, height) points: gilt edging, runes, seams."""
    path, ups = [], []
    for angle, z in points:
        p, n = surface.around(angle, z, 0.0)
        out = Vector((math.sin(angle), -math.cos(angle), 0))
        path.append(p + out * lift)
        ups.append(out)
    line = P.tube(name, path, radius, material, 6, closed=closed, flat=0.7, up=ups)
    return share(P.bind_to(line, bind) if bind else P.bind_like(line, surface), triangles)


def pauldrons(human, material, lift=0.036):
    caps = P.cut(human, "pauldrons", TIGHTS, lambda c: 0.135 < abs(c.x) < 0.285 and c.z > 1.30 + 0.5 * max(0, 0.19 - abs(c.x)), material)
    P.apply_modifier(caps, "SMOOTH", factor=0.7, iterations=6)
    P.displace(caps, lambda p, n: lift + 0.012 * P.smooth(0.17, 0.25, abs(p.x)))
    P.subdivide(caps, 1)
    P.displace(caps, lambda p, n: 0.005 * (((abs(p.x) - 0.13) / 0.045) % 1.0))
    P.apply_modifier(caps, "SOLIDIFY", thickness=0.006, offset=-1)
    return share(caps, 420)
