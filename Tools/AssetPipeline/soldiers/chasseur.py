"""Chasseurs Alpins: dark-blue vareuse, wide beret, light mountain kit with a coil of rope, Lebel rifle."""
import math
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import parts as P
import rifles
from mathutils import Vector

BLUE = (0.030, 0.038, 0.072)
FACES = [F.DARK, F.YOUNG, F.OLD]


def wear(human, surface):
    hide, brass = M.leather("webbing", (0.085, 0.042, 0.022)), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42)
    canvas = M.wool("canvas", (0.17, 0.14, 0.09), mud_line=0.85)
    out = C.belt_on(surface, hide, brass) + C.buttons(surface, brass, 6, 1.12, 0.060)
    for side in (-1, 1):
        out += [C.shoulder_strap(surface, side, hide), C.bag(surface, "pouch", side * 0.62, 1.043, (0.105, 0.045, 0.082), hide, 0.024, False, 60)]
    out += [C.neck_ring("scarf", M.wool("scarf", (0.20, 0.19, 0.17), mud_line=0.0), 0.020, 1.25), C.sling_across(surface, 1, canvas),
            C.bag(surface, "haversack", 1.75, 0.94, (0.22, 0.075, 0.21), canvas), C.bag(surface, "canteen", -1.75, 0.93, (0.16, 0.08, 0.18), M.wool("canteen", BLUE, mud_line=0.8), triangles=130),
            C.bag(surface, "rucksack", math.pi, 1.26, (0.30, 0.14, 0.32), canvas, 0.075, triangles=260, bind=C.BACK)]
    back = surface.around(math.pi, 1.27, 0.155)[0].y
    rope = [Vector((0.115 * math.sin(a), back, 1.27 - 0.13 * math.cos(a))) for a in (k * math.tau / 20 for k in range(20))]
    out.append(C.share(P.bind_to(P.tube("rope", rope, 0.014, M.wool("rope", (0.26, 0.21, 0.13), mud_line=0.0), 7, closed=True, up=(0, 1, 0)), C.BACK), 160))
    return out + H.beret(human, M.wool("beret", (0.022, 0.027, 0.050), mud_line=0.0), M.steel("horn", (0.40, 0.30, 0.12), 0.85, 0.4)) + rifles.lebel()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("tunic", BLUE, mud_line=0.62), wear, trousers=M.wool("trousers", (0.036, 0.043, 0.066), mud_line=0.60),
                        legs_material=M.wool("puttees", (0.045, 0.052, 0.075), mud_line=0.38, mud_strength=0.85))
