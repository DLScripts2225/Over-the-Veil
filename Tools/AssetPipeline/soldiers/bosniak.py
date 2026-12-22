"""Bosniak assault infantry: grey tunic, wide breeches, red fez with a black tassel, slung blanket, knife, Mannlicher."""
import math
import common as C
import faces as F
import headgear as H
import landwehr
import materials as M
import outfit
import parts as P
import rifles
from mathutils import Vector

FACES = [F.DARK, F.BEARDED, F.GAUNT]


def wear(human, surface):
    out, hide, brass, canvas = landwehr.leathers(surface)
    at, _ = surface.around(1.25, 1.035, 0.020)
    knife = P.tube("knife", [at + Vector((0, 0, 0.09)), at, at - Vector((0, 0, 0.015)), at - Vector((0.0, -0.02, 0.20))], [0.012, 0.012, 0.019, 0.013], hide, 8, up=(0, 1, 0))
    out += [C.share(P.bind_to(knife, {"Hips": 1.0}), 60), C.bag(surface, "breadbag", 1.95, 0.94, (0.22, 0.065, 0.20), canvas), C.sling_across(surface, 1, canvas),
            C.bag(surface, "grenadebag", -1.55, 0.96, (0.17, 0.08, 0.17), canvas, triangles=130),
            C.bag(surface, "bundle", math.pi, 1.24, (0.27, 0.11, 0.24), M.wool("blanket", (0.17, 0.13, 0.095), mud_line=0.0), 0.058, triangles=220, bind=C.BACK),
            C.neck_ring("collar", M.wool("collar", (0.20, 0.035, 0.030), mud_line=0.0), 0.0085, 2.4, z=1.490, size=(0.068, 0.072))]
    return out + H.fez(human, M.wool("fez", (0.230, 0.022, 0.024), mud_line=0.0), M.hair("tassel", (0.012, 0.011, 0.012))) + rifles.mannlicher()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("tunic", (0.135, 0.142, 0.132), mud_line=0.70), wear, baggy=0.045, legs_material=M.wool("puttees", (0.120, 0.122, 0.112), mud_line=0.42, mud_strength=0.85))
