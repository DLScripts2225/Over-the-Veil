"""Mist-Walkers: ashen greatcoats and capes, gas hoods with cold shining eyes; the shader lets them dissolve into fog."""
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import rifles
import tailor as T

FACES = [F.GAUNT]


def wear(human, surface):
    web, iron = M.wool("webbing", (0.120, 0.130, 0.128), mud_line=0.0), M.steel("frame", (0.075, 0.080, 0.085), 0.8, 0.45)
    out = C.belt_on(surface, web, iron) + [C.bag(surface, "pouch", s * 0.62, 1.043, (0.105, 0.045, 0.082), web, 0.024, False, 60) for s in (-1, 1)]
    out += [T.cape(human, M.wool("cape", (0.120, 0.142, 0.148), mud_line=0.0, wear=0.6)), T.gauntlets(human, M.leather("gloves", (0.050, 0.054, 0.056)))]
    return out + H.hood(human, M.wool("hood", (0.150, 0.170, 0.172), mud_line=0.0, wear=0.6), iron, M.glow("cold", (0.45, 0.95, 1.0))) + rifles.enfield()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("coat", (0.175, 0.200, 0.205), mud_line=0.35, wear=0.6), wear, coat="greatcoat", masked=True, bare_hands=False)
