"""Stormtrooper: dark field-grey, camouflaged helmet, puttees and ankle boots, two grenade bags and an MP 18."""
import math
import common as C
import faces as F
import headgear as H
import landser
import materials as M
import outfit
import parts as P
import rifles
from mathutils import Vector

FACES = [F.GAUNT, F.FAIR, F.BROAD]
RIBS = {"Spine1": 0.7, "Spine": 0.3}


def camouflage():
    """The jagged ochre, green and brown fields painted on in 1918."""
    g = M.Graph("helmet", 0.8, 0.12)
    v = g.nodes.new("ShaderNodeTexVoronoi")
    v.inputs["Scale"].default_value = 11.0
    g.links.new(g.pos, v.inputs["Vector"])
    pick = g.nodes.new("ShaderNodeSeparateColor")
    g.links.new(v.outputs["Color"], pick.inputs[0])
    base = g.mix(g.ramp(pick.outputs[0], 0.36, 0.38), (0.060, 0.075, 0.038), (0.165, 0.115, 0.045))
    base = g.mix(g.ramp(pick.outputs[0], 0.68, 0.70), base, (0.062, 0.034, 0.020))
    base = g.mix(g.ramp(g.noise(12.0, 5.0), 0.55, 0.72, 0.0, 0.6), base, M.MUD)
    g.bump(g.noise(90.0, 4.0), 0.0006)
    return g.finish(base)


def wear(human, surface):
    hide, steel = M.leather("webbing", (0.052, 0.030, 0.018)), M.steel("buckle", (0.24, 0.23, 0.20), 0.8, 0.45)
    sack = M.wool("sandbag", (0.155, 0.125, 0.080), mud_line=0.0, wear=0.6)
    handle, tin = M.wood("handle", (0.20, 0.125, 0.065)), M.steel("charge", (0.1, 0.1, 0.1), 0.7, 0.55, paint=(0.085, 0.092, 0.072))
    out = C.belt_on(surface, hide, steel) + C.buttons(surface, steel) + [C.shoulder_strap(surface, s, hide) for s in (-1, 1)]
    for side in (-1, 1):  # sandbags full of stick grenades under both arms
        out.append(C.bag(surface, "grenadebag", side * 1.15, 1.150, (0.17, 0.085, 0.19), sack, 0.048, triangles=170, bind=RIBS))
        for k in range(3):
            at, _ = surface.around(side * (0.98 + 0.17 * k), 1.215, 0.050)
            out.append(C.share(P.bind_to(P.tube("stick", [at, at + Vector((side * 0.008, 0, 0.130))], 0.011, handle, 7, up=(0, 1, 0)), RIBS), 28))
        out.append(C.sling_across(surface, side, hide))
    at, _ = surface.around(math.pi, 0.98, 0.075)
    out.append(C.share(P.bind_to(P.tube("masktin", [at - Vector((0.09, 0, 0)), at + Vector((0.09, 0, 0))], 0.055, tin, 14), {"Hips": 1.0}), 70))
    out += [C.bag(surface, "spade", 1.75, 0.92, (0.15, 0.030, 0.20), hide, 0.030, False, 40),
            C.bag(surface, "canteen", -1.85, 0.93, (0.12, 0.062, 0.165), M.wool("felt", (0.085, 0.065, 0.042), mud_line=0.8), 0.034),
            C.neck_ring("collar", M.wool("collar", (0.060, 0.068, 0.054), mud_line=0.0), 0.0085, 2.6, z=1.494, size=(0.066, 0.070))]
    return out + H.stahlhelm(human, camouflage()) + rifles.mp18()


def build(face=0):
    return outfit.dress(FACES[face], M.wool("tunic", (0.072, 0.080, 0.064), mud_line=0.85), wear, trousers=M.wool("trousers", landser.STONE_GREY, mud_line=0.70),
                        legs_material=M.wool("puttees", (0.080, 0.082, 0.068), mud_line=0.42, mud_strength=0.9), boots=(0.038, 0.026, 0.018))
