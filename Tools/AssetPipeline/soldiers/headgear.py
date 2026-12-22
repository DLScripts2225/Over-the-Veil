"""Helmets, caps and masks. Each takes the MPFB human and returns finished parts bound to the head."""
import math
import bpy
from mathutils import Matrix, Vector
import common as C
import materials as M
import parts as P
from common import share

RIM = 1.676


def on_head(*objects):
    for o in objects:
        P.bind_to(o, {"Head": 1.0})
    return list(objects)


def ring(skull, scale, z, segments=48, offset=(0.0, 0.0), brim=None, drop=None):
    """One ring round the head. `brim` and `drop` are functions of the direction c (-1 front, 0 side, 1 back)."""
    pts = []
    for k in range(segments):
        a = k * math.tau / segments
        s, c = math.sin(a), -math.cos(a)
        out = brim(c) if brim else 0.0
        pts.append(Vector((offset[0] + s * (skull.rx * scale + out), skull.cy + offset[1] + c * (skull.ry * scale + out), z - (drop(c) if drop else 0.0))))
    return pts


def head_piece(human, name, keep, lift, material, triangles, levels=1):
    """A mask or hood shaped by the face under it."""
    piece = P.cut(human, name, ["body"], lambda c: abs(c.x) < 0.12 and keep(c), material)
    P.apply_modifier(piece, "SMOOTH", factor=0.6, iterations=5)
    P.displace(piece, lambda p, n: lift)
    P.subdivide(piece, levels)
    return share(piece, triangles)


def face_point(human, x, z):
    """Point on the face straight ahead of (x, z)."""
    head = P.cut(human, "tmpface", ["body"], lambda c: c.z > 1.45 and abs(c.x) < 0.12, None)
    hit = P.Surface(head).tree.ray_cast(Vector((x, -0.6, z)), Vector((0, 1, 0)))[0]
    bpy.data.objects.remove(head)
    return hit


def adrian(human, paint, crest_paint=None):
    """Adrian helmet: shallow bowl, sloping brim longer at front and back, crest along the top, grenade badge."""
    skull = C.Skull(human)
    cy, top, rx, ry = skull.cy, skull.top, skull.rx, skull.ry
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
    crest = P.tube("crest", crest_path, [0.005 + 0.006 * math.sin(math.pi * k / 14) for k in range(15)], crest_paint or paint, 8, flat=1.35)
    badge = P.disc("badge", 0.013, 0.007, Matrix.Translation((0, cy - ry * 0.965, rim + 0.036)) @ Matrix.Rotation(-0.30, 4, "X"), crest_paint or paint, 10, 1.45)
    out = [share(bowl, 520), share(lining, 90), share(crest, 110), share(badge, 20), C.chinstrap(human)]
    for o in out:
        P.bind_to(o, {"Head": 1.0})
    return out


def stahlhelm(human, paint):
    """M1916 steel helmet: deep bowl, visor in front, stepped down over ears and neck, two vent lugs."""
    skull = C.Skull(human, 0.023)
    cy, rx, ry, segments = skull.cy, skull.rx, skull.ry, 56
    crown = skull.top + 0.030

    def ring(scale, up, flare=0.0):
        """`up` runs from 0 at the lower edge to 1 at the crown."""
        pts = []
        for k in range(segments):
            a = k * math.tau / segments
            s, c = math.sin(a), -math.cos(a)  # c = -1 at the front
            behind = P.smooth(-0.62, -0.22, c)  # 0 over the visor, 1 over ears and neck
            edge = 1.676 - 0.052 * behind
            out = flare * (0.044 * P.smooth(-0.35, -0.9, c) + behind * (0.016 + 0.026 * P.smooth(0.2, 0.95, c)))
            pts.append(Vector((s * (rx * scale + out), cy + c * (ry * scale + out), edge + (crown - edge) * up)))
        return pts
    shell = [ring(0.985, 0.0, 0.95), ring(1.0, 0.0, 1.0), ring(1.0, 0.035, 0.90), ring(1.0, 0.13, 0.35), ring(1.0, 0.24, 0.05)]
    shell += [ring(math.cos(a) * 0.995, 0.26 + 0.74 * math.sin(a)) for a in (k * math.pi / 2 / 9 for k in range(9))]
    out = [share(P.loft("helmet", shell, paint, cap=True), 640),
           share(P.loft("lining", [ring(0.985, 0.0, 0.93), ring(0.95, 0.14, 0.2), ring(0.90, 0.30)], M.leather("lining", (0.03, 0.018, 0.012))), 110),
           C.chinstrap(human)]
    for side in (-1, 1):
        base = Vector((side * rx * 0.70, cy - ry * 0.50, 1.735))
        lug = P.tube("lug", [base, base + Vector((side * 0.028, -0.012, 0.0))], [0.0125, 0.0105], paint, 10)
        out.append(share(lug, 36))
    for o in out:
        P.bind_to(o, {"Head": 1.0})
    return out


def brodie(human, paint):
    """British steel helmet: a shallow bowl with a wide flat brim."""
    k = C.Skull(human)
    rim, height = 1.700, k.top + 0.022 - 1.700
    brim = lambda w: (lambda c: w * (0.88 + 0.12 * abs(c)))
    fall = lambda d: (lambda c: d * (1.0 - 0.35 * abs(c)))
    shell = [ring(k, 1.0, rim - 0.003, brim=brim(0.050), drop=fall(0.013)), ring(k, 1.0, rim, brim=brim(0.053), drop=fall(0.011)),
             ring(k, 1.0, rim + 0.002, brim=brim(0.030), drop=fall(0.004)), ring(k, 1.0, rim + 0.006, brim=brim(0.006))]
    shell += [ring(k, 0.99 * math.cos(a) ** 0.85, rim + 0.010 + height * math.sin(a)) for a in (i * math.pi / 2 / 9 * 0.995 for i in range(9))]
    lining = P.loft("lining", [ring(k, 1.0, rim - 0.003, brim=brim(0.048), drop=fall(0.012)), ring(k, 0.97, rim + 0.004), ring(k, 0.90, rim + 0.03)], M.leather("lining", (0.03, 0.018, 0.012)))
    return on_head(share(P.loft("helmet", shell, paint, cap=True), 520), share(lining, 90), C.chinstrap(human))


def field_cap(human, cloth, badge):
    """Austro-Hungarian field cap: upright, with folded ear flaps buttoned in front and a cloth peak."""
    k = C.Skull(human, 0.016)
    base, top = 1.694, k.top + 0.020
    tilt = lambda c: -0.012 * c
    walls = [ring(k, 1.0, base - 0.004), ring(k, 1.02, base), ring(k, 1.015, base + 0.035), ring(k, 0.985, base + 0.07), ring(k, 0.955, top - 0.010, drop=tilt),
             ring(k, 0.90, top, drop=tilt), ring(k, 0.55, top + 0.001, drop=tilt), ring(k, 0.02, top - 0.003)]
    cap = P.loft("cap", walls, cloth, cap=True)
    P.displace(cap, lambda p, n: 0.004 * P.fbm(p, 16) + 0.003 * P.ridge(p, 18))
    flap = P.loft("capflap", [ring(k, 1.0, base + 0.001), ring(k, 1.075, base + 0.001), ring(k, 1.075, base + 0.050, drop=lambda c: 0.016 * P.smooth(-0.6, -1.0, c)),
                              ring(k, 1.0, base + 0.052, drop=lambda c: 0.016 * P.smooth(-0.6, -1.0, c))], cloth)
    peak = []
    for w, d in ((0.0, 0.0), (0.030, 0.010), (0.052, 0.024), (0.050, 0.028), (0.0, 0.006)):
        peak.append([Vector((math.sin(a) * (k.rx + w * 0.8), k.cy - math.cos(a) * (k.ry + w * max(0.0, math.cos(a * 1.25))), base + 0.004 - d * math.cos(a * 1.1))) for a in (-1.15 + i * 2.3 / 20 for i in range(21))])
    visor = P.loft("peak", peak, cloth, closed=False)
    pins = [P.disc("pin", 0.008, 0.006, Matrix.Translation((x, k.cy - k.ry * 1.085, z)), badge, 8) for x, z in ((0.012, base + 0.022), (-0.012, base + 0.022))]
    pins.append(P.disc("pin", 0.012, 0.007, Matrix.Translation((0, k.cy - k.ry * 1.03, base + 0.066)), badge, 10))
    return on_head(share(cap, 260), share(flap, 150), share(visor, 80), *(share(p, 16) for p in pins))


def fez(human, felt, tassel):
    k = C.Skull(human, 0.014)
    base, top = 1.700, k.top + 0.052
    lean = lambda c: 0.010 * c
    crown = P.loft("fez", [ring(k, 0.99, base - 0.003), ring(k, 1.03, base)] + [ring(k, 1.03 - 0.20 * t, base + (top - base) * t, drop=lean if t > 0.5 else None) for t in (0.3, 0.65, 0.95)]
                   + [ring(k, 0.79, top, drop=lean), ring(k, 0.02, top)], felt, cap=True)
    P.displace(crown, lambda p, n: 0.003 * P.fbm(p, 14))
    cord = [Vector((0, k.cy, top + 0.004)), Vector((-0.045, k.cy + 0.035, top + 0.006)), Vector((-0.078, k.cy + 0.058, top - 0.022)), Vector((-0.086, k.cy + 0.064, top - 0.065)), Vector((-0.087, k.cy + 0.065, top - 0.110))]
    return on_head(share(crown, 260), share(P.tube("tassel", cord, [0.004, 0.004, 0.007, 0.011, 0.013], tassel, 7), 60))


def beret(human, cloth, badge):
    """The Chasseurs' wide "tarte", pulled down over one ear."""
    k = C.Skull(human, 0.012)
    base = 1.700
    lean = lambda x: 0.30 * x
    rows = [ring(k, 1.0, base - 0.006), ring(k, 1.03, base + 0.010)]
    for scale, z, x in ((1.30, 0.022, 0.5), (1.55, 0.034, 0.9), (1.56, 0.050, 1.1), (1.25, 0.074, 1.1), (0.70, 0.088, 1.0), (0.02, 0.092, 1.0)):
        rows.append([Vector((p.x, p.y, max(p.z + lean(p.x) * x, 1.69 if abs(p.x) > 0.09 else 0))) for p in ring(k, scale, base + z, offset=(-0.018 * x, 0.012 * x))])
    crown = P.loft("beret", rows, cloth, cap=True)
    P.subdivide(crown, 1)
    P.displace(crown, lambda p, n: 0.005 * P.fbm(p, 13) + 0.004 * P.ridge(p, 13))
    horn = P.disc("badge", 0.017, 0.007, Matrix.Translation((0.035, k.cy - k.ry * 1.10, base + 0.036)) @ Matrix.Rotation(0.25, 4, "Z"), badge, 10)
    return on_head(share(crown, 380), share(horn, 20))


def goggles(human, rim_metal, glass, radius=0.027, reach=0.016, x=0.0325, z=1.642):
    parts = []
    for side in (-1, 1):
        at = face_point(human, side * x, z)
        at.y = min(at.y, face_point(human, side * x, z + 0.022).y)
        turn = Matrix.Translation(at + Vector((0, 0.010, 0))) @ Matrix.Rotation(side * 0.22, 4, "Z")
        cup = [turn @ Vector((0, 0, 0)), turn @ Vector((0, -reach - 0.010, 0))]
        parts.append(share(P.tube("goggle", cup, radius, rim_metal, 14), 52))
        parts.append(share(P.disc("lens", radius * 0.82, 0.004, turn @ Matrix.Translation((0, -reach - 0.0095, 0)), glass, 14), 40))
    return on_head(*parts)


def gas_mask(human, hide, metal, glass):
    """Leather mask with round eyepieces and a drum filter."""
    mask = head_piece(human, "mask", lambda c: 1.520 < c.z < 1.700 and c.y < -0.050, 0.010, hide, 620)
    P.displace(mask, lambda p, n: 0.012 * math.exp(-(math.dist((p.x, p.z), (0, 1.585)) / 0.030) ** 2) + 0.003 * P.ridge(p, 24))
    mouth = face_point(human, 0.0, 1.583)
    drum = [mouth + Vector((0, 0.0, 0)), mouth + Vector((0, -0.030, -0.006)), mouth + Vector((0, -0.031, -0.006)), mouth + Vector((0, -0.095, -0.022))]
    strap = [Vector((p.x, p.y, p.z)) for p in ring(C.Skull(human, 0.006), 1.0, 1.650, 28)]
    band = P.tube("maskband", strap, 0.010, hide, 6, closed=True, flat=0.25, up=[Vector((p.x, p.y + 0.03, 0)).normalized() for p in strap])
    return on_head(mask, share(P.tube("drum", drum, [0.026, 0.026, 0.042, 0.042], metal, 16), 90), share(band, 90)) + goggles(human, metal, glass, 0.029, 0.014)


def hood(human, cloth, metal, glass):
    """A cloth gas hood tucked into the collar, with glass eyes and a mouth valve."""
    bag = head_piece(human, "hood", lambda c: c.z > 1.465, 0.017, cloth, 1100, 2)
    P.displace(bag, lambda p, n: 0.010 * P.ridge(p, 13, (1, 1, 0.5)) * P.smooth(1.66, 1.56, p.z) + 0.007 * P.fbm(p, 9) + 0.014 * P.smooth(1.56, 1.50, p.z))
    mouth = face_point(human, 0.0, 1.582)
    valve = P.tube("valve", [mouth + Vector((0, -0.010, 0)), mouth + Vector((0, -0.050, -0.012))], [0.017, 0.014], metal, 10)
    tail = P.tube("valvetail", [mouth + Vector((0, y, z)) for y, z in ((-0.045, -0.010), (-0.066, -0.040), (-0.058, -0.095), (-0.040, -0.150))], [0.015, 0.017, 0.016, 0.012], M.leather("rubber", (0.03, 0.032, 0.034)), 9, up=(1, 0, 0))
    P.displace(tail, lambda p, n: 0.003 * math.sin(p.z * 620))
    k, rows = C.Skull(human), []
    for z, scale, gap, back in ((1.475, 1.50, 0.62, 0.0), (1.520, 1.22, 0.74, 0.0), (1.580, 1.20, 0.86, 0.0), (1.650, 1.24, 0.92, 0.004), (1.720, 1.25, 0.80, 0.008), (1.775, 1.16, 0.55, 0.014), (1.815, 0.92, 0.28, 0.022), (1.838, 0.50, 0.05, 0.034), (1.842, 0.10, 0.0, 0.04)):
        angles = (gap + (math.tau - 2 * gap) * i / 32 for i in range(33))
        rows.append([Vector((math.sin(a) * k.rx * scale, k.cy + back - math.cos(a) * k.ry * scale - 0.030 * P.smooth(gap + 0.5, gap, min(a, math.tau - a)) * P.smooth(1.50, 1.62, z), z)) for a in angles])
    cowl = P.loft("cowl", rows, cloth, closed=False)
    P.subdivide(cowl, 2)
    P.displace(cowl, lambda p, n: 0.008 * P.ridge(p, 9, (1, 1, 0.6)) + 0.005 * P.fbm(p, 12))
    P.apply_modifier(cowl, "SOLIDIFY", thickness=0.007, offset=-1)
    return on_head(bag, share(valve, 36), share(tail, 80), share(cowl, 520)) + goggles(human, metal, glass, 0.030, 0.020)


def steel_mask(human, steel, gold):
    """Plate over brow, cheeks and nose, with openings for the eyes."""
    eye = lambda c: ((abs(c.x) - 0.031) / 0.021) ** 2 + ((c.z - 1.642) / 0.011) ** 2 < 1.0
    mask = head_piece(human, "mask", lambda c: 1.603 < c.z < 1.700 and c.y < -0.060 and not eye(c), 0.009, steel, 520)
    P.apply_modifier(mask, "SMOOTH", factor=0.7, iterations=10)
    P.displace(mask, lambda p, n: 0.006 * P.smooth(0.035, 0.0, abs(p.x)))
    P.apply_modifier(mask, "SOLIDIFY", thickness=0.004, offset=-1)
    ridge = [face_point(human, 0.0, z) + Vector((0, -0.010, 0)) for z in (1.690, 1.670, 1.650, 1.630, 1.612)]
    return on_head(mask, share(P.tube("nosebar", ridge, 0.005, gold, 6), 30))
