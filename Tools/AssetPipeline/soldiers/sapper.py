"""Tempest Sappers: khaki, leather jerkin and gauntlets, goggles, twin storm coils on the back, arc projector."""
import math
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import parts as P
import rifles
import tailor as T
import tommy
from mathutils import Matrix, Vector

FACES = [F.BROAD]


def wear(human, surface):
    web, iron = M.wool("webbing", (0.215, 0.180, 0.110), mud_line=0.80), M.steel("frame", (0.075, 0.075, 0.075), 0.8, 0.45)
    copper, brass, spark = M.steel("copper", (0.42, 0.17, 0.07), 0.9, 0.35), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42), M.glow("spark", (0.25, 0.85, 1.0))
    jerkin = M.leather("jerkin", (0.095, 0.052, 0.026), mud_line=0.8)
    vest = T.plate(surface, (-3.10, 3.10), (0.90, 1.40), jerkin, 0.012, 0.012, "jerkin", None, 620, columns=56, rows=14)
    out = [vest] + C.belt_on(P.Surface(vest), web, brass) + [C.shoulder_strap(surface, s, web) for s in (-1, 1)]
    mid = surface.around(math.pi, 1.27, 0.0)[0].y + 0.085
    out.append(C.share(P.bind_to(P.box("battery", (0.32, 0.13, 0.28), Matrix.Translation((0, mid, 1.20)), iron, 0.014), C.BACK), 80))
    out += [C.share(P.bind_to(P.disc("dial", 0.030, 0.006, Matrix.Translation((x, mid + 0.066, 1.24)) @ Matrix.Rotation(math.pi, 4, "Z"), spark, 12), C.BACK), 24) for x in (-0.07, 0.07)]

    def on_back(name, path, radii, material, sides, triangles):
        out.append(C.share(P.bind_to(P.tube(name, path, radii, material, sides, up=(0, 1, 0)), C.BACK), triangles))
    for side in (-1, 1):
        axis = lambda z: Vector((side * 0.095, mid, z))
        on_back("core", [axis(1.33), axis(1.70)], 0.016, iron, 8, 30)
        for k, z in enumerate((1.345, 1.375, 1.405, 1.435, 1.465, 1.495, 1.525)):
            on_back("winding", [axis(z), axis(z + 0.024)], 0.040 - 0.002 * k, copper if k % 2 == 0 else spark, 12, 48)
        on_back("electrode", [axis(z) for z in (1.655, 1.670, 1.700, 1.730, 1.745)], [0.018, 0.042, 0.052, 0.042, 0.012], brass, 12, 100)
        on_back("arcring", [axis(1.585), axis(1.600)], 0.030, spark, 12, 48)
    out += [C.bag(surface, "toolbag", 1.75, 0.93, (0.20, 0.08, 0.17), jerkin, 0.052), T.gauntlets(human, M.leather("gloves", (0.060, 0.034, 0.020), rough=0.5))]
    return out + H.brodie(human, C.steel_paint((0.120, 0.108, 0.062), 0.75)) + H.goggles(human, brass, spark) + rifles.arc_projector()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("tunic", tommy.KHAKI, mud_line=0.70), wear, legs_material=M.wool("puttees", tommy.PUTTEES, mud_line=0.40, mud_strength=0.85), bare_hands=False)
