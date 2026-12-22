"""The k.u.k. Landwehr conscript: pike-grey greatcoat, field cap, brown leathers, rucksack, blanket and Mannlicher."""
import math
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import parts as P
import rifles
from mathutils import Vector

PIKE = (0.150, 0.162, 0.168)
FACES = [F.OLD, F.YOUNG, F.DARK]


def leathers(surface):
    """Belt, straps and paired ammunition pouches of the k.u.k. infantry."""
    hide, brass = M.leather("webbing", (0.120, 0.058, 0.026)), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42)
    out = C.belt_on(surface, hide, brass) + C.buttons(surface, brass)
    for side in (-1, 1):
        out += [C.shoulder_strap(surface, side, hide)] + [C.bag(surface, "pouch", side * a, 1.045, (0.066, 0.042, 0.080), hide, 0.022, False, 44) for a in (0.44, 0.80)]
    return out, hide, brass, M.wool("canvas", (0.150, 0.130, 0.085), mud_line=0.85)


def wear(human, surface):
    out, hide, brass, canvas = leathers(surface)
    out += [C.bag(surface, "breadbag", 1.75, 0.94, (0.24, 0.07, 0.22), canvas), C.sling_across(surface, 1, canvas),
            C.bag(surface, "canteen", -1.75, 0.94, (0.13, 0.07, 0.17), M.wool("felt", PIKE, mud_line=0.8)),
            C.bag(surface, "rucksack", math.pi, 1.24, (0.31, 0.15, 0.34), canvas, 0.080, triangles=260, bind=C.BACK)]
    back = surface.around(math.pi, 1.40, 0.075)[0].y
    blanket = P.tube("blanket", [Vector((x, back, 1.450 - 0.6 * x * x)) for x in (-0.21, -0.12, 0.0, 0.12, 0.21)], 0.055, M.wool("blanket", (0.17, 0.13, 0.095), mud_line=0.0), 12)
    P.subdivide(blanket, 1)
    P.displace(blanket, lambda p, n: 0.008 * P.ridge(p, 17))
    out += [C.share(P.bind_to(blanket, C.BACK), 200), C.neck_ring("collar", M.wool("collar", PIKE, mud_line=0.0), 0.012, 2.0, z=1.490, size=(0.070, 0.074))]
    return out + H.field_cap(human, M.wool("cap", (0.135, 0.147, 0.153), mud_line=0.0), brass) + rifles.mannlicher()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("coat", PIKE, mud_line=0.72), wear, coat="greatcoat", legs_material=M.wool("puttees", (0.125, 0.130, 0.128), mud_line=0.42, mud_strength=0.85))
