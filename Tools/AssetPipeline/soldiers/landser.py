"""The German infantryman of 1916-17: field-grey tunic, marching boots, steel helmet, light assault pack and Gewehr 98."""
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

FIELD_GREY = (0.112, 0.122, 0.092)
STONE_GREY = (0.092, 0.098, 0.092)
# (face shape, whiskers, hair colour, stubble)
FACES = [
    ({"head/head-square": 0.5, "chin/chin-width-incr": 0.5, "chin/chin-prominent-incr": 0.4, "cheek/l-cheek-bones-incr": 0.6, "cheek/r-cheek-bones-incr": 0.6,
      "cheek/l-cheek-volume-decr": 0.5, "cheek/r-cheek-volume-decr": 0.5, "nose/nose-greek-incr": 0.3}, None, C.FAIR, 0.8),
    ({"head/head-rectangular": 0.6, "nose/nose-scale-vert-incr": 0.5, "nose/nose-hump-incr": 0.3, "head/head-age-incr": 0.8, "cheek/l-cheek-volume-decr": 0.8,
      "cheek/r-cheek-volume-decr": 0.8}, "moustache", C.BROWN, 1.0),
    ({"head/head-oval": 0.6, "head/head-age-decr": 0.6, "nose/nose-point-width-decr": 0.3, "chin/chin-height-decr": 0.4, "mouth/mouth-scale-horiz-incr": 0.3}, None, C.FAIR, 0.35),
]


def build(face=0):
    """Returns (rig, [parts]); see poilu.py."""
    shape, whiskers, hair, stubble = FACES[face]
    human, rig = body.build_human(shape, C.MACRO)
    C.paint_face(human, stubble)
    cloth = M.wool("tunic", FIELD_GREY, mud_line=0.72)
    made = clothing(human, cloth)
    surface = P.Surface(made["coat"], made["skirt"], reach=0.23)
    result = list(made.values()) + C.flesh(human, whiskers, hair) + webbing(surface, cloth) + pack(surface, cloth) + H.stahlhelm(human, C.steel_paint((0.098, 0.106, 0.080))) + rifles.gewehr98()
    bpy.data.objects.remove(human)
    return rig, result


def clothing(human, cloth):
    hide = M.leather("boots", (0.038, 0.026, 0.018), mud_line=0.24)
    coat, skirt = T.tunic(human, cloth)
    return {"coat": coat, "skirt": skirt, "trousers": T.trousers(human, M.wool("trousers", STONE_GREY, mud_line=0.62)),
            "boots": share(C.ankle_boots(human, hide), 420), "shafts": T.boot_shafts(human, hide)}


def webbing(surface, cloth):
    hide, steel = M.leather("webbing", (0.052, 0.030, 0.018)), M.steel("buckle", (0.24, 0.23, 0.20), 0.8, 0.45)
    canvas = M.wool("canvas", (0.135, 0.120, 0.080), mud_line=0.85)
    out = C.belt_on(surface, hide, steel)
    for side in (-1, 1):
        for k in range(3):  # three pouches each side of the buckle
            at, n = surface.around(side * (0.40 + 0.27 * k), BELT_Z - 0.008, 0.019)
            box = P.box("pouch", (0.054, 0.036, 0.078), C.facing(at, n), hide, 0.008)
            out.append(share(P.bind_to(box, surface.weights_at(at)), 44))
        out.append(C.shoulder_strap(surface, side, hide))
        at = Vector((side * 0.128, -0.018, 1.462))
        q, n, _, _ = surface.tree.find_nearest(at)
        board = P.tube("shoulderboard", [q + n * 0.006 + Vector((side * d, 0, -0.35 * d)) for d in (-0.030, 0.0, 0.034)], 0.021, M.wool("boards", (0.10, 0.108, 0.082), mud_line=0.0), 6, flat=0.2, up=n)
        out.append(share(P.bind_to(board, surface.weights_at(q)), 24))
    out += [C.button(surface, 0.0, 1.13 + k * 0.068, steel) for k in range(5)]
    out.append(C.neck_ring("collar", M.wool("collar", (0.085, 0.098, 0.074), mud_line=0.0), 0.0085, 2.6, z=1.494, size=(0.066, 0.070)))

    # Bread bag and felt-covered canteen on the right hip, gas-mask tin on the left, one stick grenade in the belt.
    at, n = surface.around(-1.95, 0.945, 0.032)
    bag = P.box("breadbag", (0.23, 0.060, 0.20), C.facing(at, n), canvas, 0.022, 3)
    P.subdivide(bag, 2)
    P.displace(bag, lambda p, _: 0.010 * P.fbm(p, 9) + 0.005 * P.ridge(p, 14))
    out.append(share(P.bind_to(bag, {"Hips": 0.85, "RightUpLeg": 0.15}), 120))
    at, n = surface.around(-1.75, 0.945, 0.095)
    out.append(share(P.bind_to(P.box("canteen", (0.120, 0.062, 0.165), C.facing(at, n), M.wool("felt", (0.085, 0.065, 0.042), mud_line=0.8), 0.027, 4), {"Hips": 0.85, "RightUpLeg": 0.15}), 120))
    at, n = surface.around(1.95, 0.960, 0.070)
    tin = M.steel("masktin", (0.10, 0.10, 0.10), 0.7, 0.55, paint=(0.095, 0.105, 0.080))
    rings = [[at + Vector((math.sin(a) * r, math.cos(a) * r, z)) for a in (k * math.tau / 20 for k in range(20))]
             for z, r in ((-0.085, 0.050), (-0.080, 0.054), (0.050, 0.054), (0.052, 0.058), (0.082, 0.058), (0.088, 0.052))]
    out.append(share(P.bind_to(P.loft("masktin", rings, tin, cap=True), {"Hips": 0.85, "LeftUpLeg": 0.15}), 130))
    at, n = surface.around(1.32, BELT_Z - 0.02, 0.022)
    handle = [at + Vector((0, 0.02 * f, 0.075 - 0.26 * f)) for f in (0.0, 0.5, 1.0)]
    out.append(share(P.bind_to(P.tube("grenade", handle, 0.0125, M.wood("handle", (0.20, 0.125, 0.065)), 8), {"Hips": 1.0}), 36))
    can = [handle[0] + Vector((0, -0.006 * f, 0.085 * f)) for f in (0.0, 1.0)]
    out.append(share(P.bind_to(P.tube("charge", can, 0.031, tin, 12), {"Hips": 0.6, "Spine": 0.4}), 48))
    return out + [C.sling_across(surface, 1, canvas)]


def pack(surface, cloth):
    """Assault pack: greatcoat and tent square rolled round the mess tin."""
    tent, hide = M.wool("tent", (0.120, 0.105, 0.068), mud_line=0.0), M.leather("packstraps", (0.050, 0.030, 0.018))
    tin = M.steel("tin", (0.10, 0.10, 0.10), 0.7, 0.5, paint=(0.075, 0.080, 0.065))
    mid = surface.around(math.pi, 1.27, 0.0)[0].y + 0.062
    path = [Vector((math.sin(a) * 0.135, mid, 1.275 - math.cos(a) * 0.125)) for a in (k * math.tau / 24 for k in range(24))]
    roll = P.tube("roll", path, 0.052, tent, 12, closed=True, up=(0, 1, 0))
    P.subdivide(roll, 1)
    P.displace(roll, lambda p, n: 0.010 * P.ridge(p, 17) + 0.006 * P.fbm(p, 10))
    out = [share(roll, 380), share(P.box("messtin", (0.150, 0.100, 0.150), Matrix.Translation((0, mid + 0.018, 1.275)), tin, 0.028, 3), 110),
           share(P.box("tinlid", (0.158, 0.106, 0.018), Matrix.Translation((0, mid + 0.018, 1.318)), tin, 0.006), 30)]
    for a in (0.8, -0.8, 2.35, -2.35):
        c = Vector((math.sin(a) * 0.135, mid, 1.275 - math.cos(a) * 0.125))
        out.append(share(P.box("rollstrap", (0.116, 0.116, 0.018), Matrix.Translation(c) @ Matrix.Rotation(math.pi / 2 - a, 4, "Y") @ Matrix.Rotation(math.pi / 2, 4, "Y"), hide, 0.006, 1), 24))
    for o in out:
        P.bind_to(o, {"Spine2": 0.8, "Spine1": 0.2})
    return out
