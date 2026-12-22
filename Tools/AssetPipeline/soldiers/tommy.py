"""The British Tommy: khaki service dress, 1908 web equipment, box respirator, Brodie helmet and Lee-Enfield."""
import math
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import rifles

KHAKI = (0.165, 0.122, 0.066)
PUTTEES = (0.150, 0.115, 0.066)
FACES = [F.BROAD, F.YOUNG, F.FAIR]


def wear(human, surface):
    web, brass = M.wool("webbing", (0.215, 0.180, 0.110), mud_line=0.80), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42)
    out = C.belt_on(surface, web, brass) + C.buttons(surface, brass)
    for side in (-1, 1):
        out.append(C.shoulder_strap(surface, side, web))
        for angle in (0.36, 0.62, 0.88):
            out += [C.bag(surface, "pouch", side * angle, z, (0.050, 0.030, 0.056), web, 0.016, False, 24) for z in (1.040, 1.100)]
    out += [C.bag(surface, "haversack", 1.75, 0.94, (0.24, 0.065, 0.22), web), C.bag(surface, "canteen", -1.75, 0.93, (0.15, 0.08, 0.18), M.wool("felt", KHAKI, mud_line=0.8), triangles=130),
            C.bag(surface, "respirator", 0.0, 1.30, (0.20, 0.060, 0.17), M.wool("satchel", (0.19, 0.155, 0.095), mud_line=0.0), 0.036, triangles=110),
            C.bag(surface, "pack", math.pi, 1.27, (0.30, 0.12, 0.31), web, 0.066, triangles=220, bind=C.BACK),
            C.bag(surface, "messtin", math.pi, 1.10, (0.17, 0.075, 0.12), M.wool("tincover", (0.15, 0.12, 0.07), mud_line=0.0), 0.040, triangles=80, bind={"Spine1": 0.6, "Spine": 0.4}),
            C.neck_ring("collar", M.wool("collar", KHAKI, mud_line=0.0), 0.0085, 2.4, z=1.490, size=(0.068, 0.072))]
    return out + H.brodie(human, C.steel_paint((0.120, 0.108, 0.062), 0.75)) + rifles.enfield()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("tunic", KHAKI, mud_line=0.70), wear, legs_material=M.wool("puttees", PUTTEES, mud_line=0.40, mud_strength=0.85))
