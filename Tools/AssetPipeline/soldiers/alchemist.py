"""Blight Alchemists: rubberised coat and apron, gas mask, glowing flasks of blight on the back, projector lance."""
import math
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import parts as P
import rifles
import tailor as T
from mathutils import Matrix, Vector

FACES = [F.GAUNT]


def wear(human, surface):
    hide, iron = M.leather("webbing", (0.040, 0.026, 0.018)), M.steel("frame", (0.075, 0.075, 0.075), 0.8, 0.45)
    brass, venom = M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42), M.glow("venom", (0.35, 1.0, 0.25))
    out = C.belt_on(surface, hide, brass) + [C.shoulder_strap(surface, s, hide) for s in (-1, 1)]
    out.append(T.plate(surface, (-0.75, 0.75), (0.66, 1.36), M.leather("apron", (0.050, 0.036, 0.024), mud_line=0.8, rough=0.5), 0.012, 0.020, "apron", None, 320, 0.03, rows=16))
    mid = surface.around(math.pi, 1.27, 0.0)[0].y + 0.080

    def on_back(name, path, radii, material, sides, triangles):
        out.append(C.share(P.bind_to(P.tube(name, path, radii, material, sides, up=(0, 1, 0)), C.BACK), triangles))
    for side in (-1, 1):
        axis = lambda z: Vector((side * 0.082, mid, z))
        on_back("flask", [axis(z) for z in (1.075, 1.10, 1.40, 1.44)], [0.050, 0.066, 0.066, 0.040], venom, 16, 120)
        for z in (1.095, 1.235, 1.375):
            on_back("hoop", [axis(z), axis(z + 0.020)], 0.071, brass, 16, 64)
        on_back("cap", [axis(1.43), axis(1.47), axis(1.50)], [0.044, 0.044, 0.014], brass, 12, 60)
        out.append(C.bag(surface, "vials", side * 1.15, 1.02, (0.10, 0.045, 0.10), hide, 0.026, False, 50))
    on_back("pipe", [Vector((x, mid, z)) for x, z in ((-0.082, 1.49), (-0.06, 1.53), (0.06, 1.53), (0.082, 1.49))], 0.010, brass, 7, 50)
    out.append(C.share(P.bind_to(P.box("frame", (0.30, 0.030, 0.42), Matrix.Translation((0, mid - 0.062, 1.27)), iron, 0.008), C.BACK), 50))
    out += [C.sling_across(surface, 1, hide), T.gauntlets(human, M.leather("gloves", (0.030, 0.028, 0.026), rough=0.45))]
    return out + H.gas_mask(human, M.leather("mask", (0.085, 0.070, 0.045)), iron, venom) + H.stahlhelm(human, C.steel_paint((0.075, 0.084, 0.062))) + rifles.blight_projector()


def build(face=0):
    return outfit.dress(FACES[face], M.leather("coat", (0.058, 0.062, 0.040), mud_line=0.70, rough=0.55), wear, coat="greatcoat", trousers=M.wool("trousers", (0.09, 0.095, 0.085), mud_line=0.62),
                        legs="boots", boots=(0.030, 0.024, 0.020), bare_hands=False)
