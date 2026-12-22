"""Templars of the Marne: horizon-blue coat under gilded plate, steel mask, tower shield with a shining sigil, Lebel."""
import math
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import parts as P
import poilu
import rifles
import tailor as T
from common import SHIELD_REST
from mathutils import Matrix, Vector

MOVES = "shield"
FACES = [F.BROAD, F.FAIR]
CROSS = [[(0.0, 1.385), (0.0, 1.215)], [(-0.34, 1.325), (0.0, 1.325), (0.34, 1.325)]]


def shield(steel, gold, light):
    """Curved tower shield, face to -Y, notched at the top for the rifle."""
    at = lambda x, z, y=0.0: SHIELD_REST + Vector((x, y + 0.9 * x * x, z))

    def half(z):
        return 0.270 if z > -0.30 else 0.270 * max(0.02, 1 - ((-0.30 - z) / 0.36) ** 2) ** 0.5
    rows = []
    for j in range(23):
        t = j / 22
        z = -0.655 + 0.985 * t
        rows.append([at(half(z) * (i / 10 - 1), z - 0.075 * t ** 6 * P.smooth(0.55, 0.15, abs(i / 10 - 0.75))) for i in range(21)])
    out = [C.share(P.loft("shield", [r + [p + Vector((0, 0.012, 0)) for p in reversed(r)] for r in rows], steel), 420)]
    edge = [r[0] for r in rows] + rows[-1][1:-1] + [r[-1] for r in reversed(rows)] + rows[0][1:-1][::-1]
    out.append(C.share(P.tube("rim", edge, 0.013, gold, 7, closed=True, up=(0, -1, 0)), 380))
    line = lambda name, pts, r, m, tris, closed=False: C.share(P.tube(name, [at(x, z, -0.012) for x, z in pts], r, m, 6, closed=closed, up=(0, -1, 0)), tris)
    out += [line("sigil", [(0, 0.21), (0, -0.50)], 0.012, light, 40), line("sigil", [(-0.18, 0.02), (0, 0.02), (0.18, 0.02)], 0.012, light, 40)]
    out.append(line("sigil", [(0.105 * math.sin(a), 0.02 + 0.105 * math.cos(a)) for a in (k * math.tau / 24 for k in range(24))], 0.009, light, 150, True))
    out += [C.share(P.disc("rivet", 0.012, 0.008, Matrix.Translation(at(x, z, -0.004)), gold, 8), 16) for x in (-0.225, 0.225) for z in (0.22, 0.0, -0.22)]
    return [P.bind_to(o, {"Shield": 1.0}) for o in out]


def wear(human, surface):
    steel, gold = M.steel("plate", (0.36, 0.37, 0.39), 0.85, 0.36), M.steel("gold", (0.62, 0.40, 0.12), 0.95, 0.30)
    light, hide = M.glow("sigil", (1.0, 0.78, 0.35)), M.leather("webbing", (0.085, 0.045, 0.024))
    form = T.form(human, 0.036)
    out = [T.plate(form, (-1.45, 1.45), (1.10, 1.445), steel, 0.004, 0.010, "breastplate", C.CHEST, 340, 0.055), T.plate(form, (1.69, 4.59), (1.10, 1.43), steel, 0.0, 0.008, "backplate", C.CHEST, 240)]
    out.append(T.line_on(form, [(-1.42 + 2.84 * k / 20, 1.106) for k in range(21)], 0.0075, gold, 0.022, "gilt", 120, C.CHEST))
    out.append(T.line_on(form, [(-0.95 + 1.9 * k / 16, 1.440 - 0.055 * P.smooth(0.35, 0.95, 1 - abs(k / 8 - 1))) for k in range(17)], 0.0070, gold, 0.013, "gilt", 100, C.CHEST))
    out += [T.line_on(form, line, 0.0085, light, 0.016, "sigil", 36, C.CHEST) for line in CROSS]
    out += [T.plate(form, (-1.25, 1.25), (0.985 - 0.09 * k, 1.085 - 0.09 * k), steel, 0.010, 0.014, "fauld", {"Hips": 1.0}, 120, rows=5) for k in range(2)]
    out += [T.pauldrons(human, steel)] + C.belt_on(surface, hide, gold)
    out += [C.bag(surface, "pouch", s * 1.45, 1.045, (0.10, 0.045, 0.082), hide, 0.030, False, 50) for s in (-1, 1)]
    painted = M.steel("shieldpaint", (0.36, 0.37, 0.39), 0.7, 0.42, paint=(0.105, 0.150, 0.215))
    return out + H.adrian(human, C.steel_paint((0.175, 0.205, 0.245), 0.45), gold) + H.steel_mask(human, steel, gold) + shield(painted, gold, light) + rifles.lebel()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("coat", poilu.HORIZON, mud_line=0.70), wear, coat="greatcoat", trousers=M.wool("trousers", (0.145, 0.19, 0.24), mud_line=0.62),
                        legs_material=M.wool("puttees", (0.12, 0.155, 0.19), mud_line=0.40, mud_strength=0.85))
