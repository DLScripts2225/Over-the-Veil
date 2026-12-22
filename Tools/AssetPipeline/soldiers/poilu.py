"""The French Poilu of 1916-17: horizon-blue greatcoat, puttees, Adrian helmet, full pack and Lebel rifle."""
import math
import bpy
from mathutils import Matrix, Vector
import body
import common as C
import headgear as H
import materials as M
import parts as P
import rifles
import tailor as T
from common import BELT_Z, share

HORIZON = (0.128, 0.168, 0.205)
# (face shape, whiskers, hair colour, stubble)
FACES = [
    ({"nose/nose-hump-incr": 0.5, "nose/nose-scale-vert-incr": 0.3, "cheek/l-cheek-volume-decr": 0.7, "cheek/r-cheek-volume-decr": 0.7,
      "cheek/l-cheek-bones-incr": 0.5, "cheek/r-cheek-bones-incr": 0.5, "chin/chin-width-incr": 0.3, "head/head-age-incr": 0.4,
      "head/head-rectangular": 0.4}, "moustache", C.BROWN, 1.0),
    ({"head/head-round": 0.7, "nose/nose-volume-incr": 0.6, "nose/nose-width3-incr": 0.5, "head/head-age-incr": 0.8, "head/head-fat-incr": 0.35,
      "cheek/l-cheek-inner-decr": 0.4, "cheek/r-cheek-inner-decr": 0.4}, "beard", C.DARK, 1.0),
    ({"head/head-oval": 0.6, "nose/nose-point-width-decr": 0.5, "nose/nose-greek-incr": 0.4, "head/head-age-decr": 0.5, "chin/chin-width-decr": 0.4,
      "cheek/l-cheek-volume-decr": 0.4, "cheek/r-cheek-volume-decr": 0.4}, None, C.BROWN, 0.55),
]


def build(face=0):
    """Returns (rig, [parts]). Each part has weights, one bakeable material and a `share` of the triangle budget."""
    shape, whiskers, hair, stubble = FACES[face]
    human, rig = body.build_human(shape, C.MACRO)
    C.paint_face(human, stubble)
    coat_cloth = M.wool("coat", HORIZON, mud_line=0.70)
    made = clothing(human, coat_cloth)
    surface = P.Surface(made["coat"], made["skirt"], reach=0.23)
    result = list(made.values()) + C.flesh(human, whiskers, hair) + webbing(surface, coat_cloth) + pack(surface) + H.adrian(human, C.steel_paint((0.120, 0.160, 0.205), 0.55)) + rifles.lebel()
    bpy.data.objects.remove(human)
    return rig, result


def clothing(human, cloth):
    coat, skirt = T.greatcoat(human, cloth)
    trousers = P.cut(human, "trousers", T.TIGHTS, lambda c: 0.40 < c.z < 0.72 and abs(c.x) < 0.24, M.wool("trousers", (0.145, 0.19, 0.24), mud_line=0.62))
    P.displace(trousers, lambda p, n: 0.012)
    P.subdivide(trousers, 1)
    P.displace(trousers, lambda p, n: 0.012 * P.ridge(p, 11, (0.6, 0.6, 1.6)) * P.smooth(0.64, 0.46, p.z))

    boots = C.ankle_boots(human, M.leather("boots", (0.055, 0.032, 0.018), mud_line=0.13))
    return {"coat": coat, "skirt": skirt, "trousers": share(trousers, 180), "boots": share(boots, 420),
            "puttees": T.puttees(human, M.wool("puttees", (0.12, 0.155, 0.19), mud_line=0.40, mud_strength=0.85))}


def webbing(surface, cloth):
    hide, brass = M.leather("webbing", (0.105, 0.050, 0.024)), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42)
    canvas = M.wool("canvas", (0.19, 0.155, 0.10), mud_line=0.85)
    out = C.belt_on(surface, hide, brass)
    for side in (-1, 1):
        at, n = surface.around(side * 0.62, BELT_Z - 0.012, 0.024)
        face, size = C.facing(at, n), (0.105, 0.045, 0.082)
        out.append(share(P.bind_to(P.box("pouch", size, face, hide, 0.009), surface.weights_at(at)), 60))
        out.append(share(P.bind_to(P.box("flap", (size[0] + 0.006, size[1] + 0.006, 0.034), face @ Matrix.Translation((0, -0.002, 0.026)), hide, 0.007), surface.weights_at(at)), 40))
        out.append(C.shoulder_strap(surface, side, hide))
        out += [C.button(surface, side * 0.27, 1.12 + k * 0.075, brass) for k in range(5)]
    out.append(C.neck_ring("scarf", M.wool("scarf", (0.13, 0.12, 0.10), mud_line=0.0), 0.022, 1.25))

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
    return out + [C.sling_across(surface, 1, canvas), C.sling_across(surface, -1, hide)]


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
