"""Iron Hex Squads: lobster-plate trench armour with burning green signs, brow plate on the helmet, Gewehr 98."""
import math
import common as C
import faces as F
import headgear as H
import landser
import materials as M
import outfit
import parts as P
import rifles
import tailor as T
from mathutils import Vector

FACES = [F.GAUNT, F.BROAD]
HEX = [(0.0, 1.385), (0.30, 1.335), (0.30, 1.255), (0.0, 1.205), (-0.30, 1.255), (-0.30, 1.335)]
# An alchemist's triangle. Avoid lone zigzags and angular runes, which read as later Nazi emblems.
RUNE = [[(-0.17, 1.250), (0.17, 1.250), (0.0, 1.345), (-0.17, 1.250)], [(-0.12, 1.288), (0.12, 1.288)]]


def wear(human, surface):
    hide, buckle = M.leather("webbing", (0.045, 0.027, 0.018)), M.steel("buckle", (0.24, 0.23, 0.20), 0.8, 0.45)
    iron, rune = M.steel("plate", (0.060, 0.062, 0.064), 0.75, 0.50), M.glow("rune", (0.30, 1.0, 0.30))
    form = T.form(human, 0.036)
    out = [T.plate(form, (-1.25, 1.25), (1.135, 1.445), iron, 0.004, 0.012, "breastplate", C.CHEST, 300, 0.055)]
    for k in range(3):  # belly lames hang from the breastplate on felt straps
        out.append(T.plate(form, (-1.05 + 0.10 * k, 1.05 - 0.10 * k), (1.045 - 0.095 * k, 1.155 - 0.095 * k), iron, 0.010 - 0.002 * k, 0.016, "lame", {"Spine": 0.6, "Hips": 0.4} if k == 0 else {"Hips": 1.0}, 110, rows=5))
    out += [T.plate(form, (1.95, 4.33), (1.14, 1.42), iron, 0.0, 0.006, "backplate", C.CHEST, 180), T.pauldrons(human, iron)]
    out.append(T.line_on(form, HEX, 0.0050, rune, 0.017, "rune", 72, C.CHEST, closed=True))
    out += [T.line_on(form, stroke, 0.0060, rune, 0.017, "rune", 24, C.CHEST) for stroke in RUNE]
    out += C.belt_on(surface, hide, buckle)
    out += [C.bag(surface, "breadbag", -1.95, 0.945, (0.23, 0.06, 0.20), M.wool("canvas", (0.135, 0.120, 0.080), mud_line=0.85)), C.neck_ring("scarf", M.wool("scarf", (0.075, 0.080, 0.068), mud_line=0.0), 0.018, 1.3)]
    k = C.Skull(human, 0.031)
    brow = P.loft("browplate", [[Vector((math.sin(a) * k.rx * s, k.cy - math.cos(a) * k.ry * s, z)) for a in (-1.15 + i * 0.115 for i in range(21))]
                                for z, s in ((1.690, 1.03), (1.715, 1.03), (1.750, 1.01), (1.785, 0.95))], iron, closed=False)
    P.apply_modifier(brow, "SOLIDIFY", thickness=0.008, offset=0)
    marks = [P.tube("rune", [Vector((x, k.cy - k.ry * 1.065, z)) for x, z in pts], 0.0035, rune, 5, up=(0, -1, 0)) for pts in ([(-0.020, 1.714), (0.020, 1.714), (0, 1.754), (-0.020, 1.714)],)]
    return out + H.stahlhelm(human, C.steel_paint((0.062, 0.066, 0.060))) + H.on_head(C.share(brow, 100), *(C.share(m, 20) for m in marks)) + rifles.gewehr98()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("tunic", (0.085, 0.092, 0.074), mud_line=0.75), wear, trousers=M.wool("trousers", landser.STONE_GREY, mud_line=0.62), legs="boots", boots=(0.038, 0.026, 0.018))
