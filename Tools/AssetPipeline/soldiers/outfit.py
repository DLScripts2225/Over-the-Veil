"""The shared recipe for a man on foot. Each unit module says only what is its own."""
import bpy
import body
import common as C
import materials as M
import parts as P
import tailor as T
from common import share


def dress(face, cloth, wear, coat="tunic", trousers=None, legs="puttees", legs_material=None, boots=(0.055, 0.032, 0.018), hem=0.80, baggy=0.0, masked=False, **flesh):
    """
    Dresses the man with `face` (shape, whiskers, hair, stubble) and adds wear(human, surface): his headgear, kit and
    weapon. `legs` is "puttees" or "boots", `masked` leaves the head out, other options go to common.flesh.
    """
    shape, whiskers, hair, stubble = face
    human, rig = body.build_human(shape, C.MACRO)
    C.paint_face(human, stubble)
    top, skirt = T.tunic(human, cloth, hem) if coat == "tunic" else T.greatcoat(human, cloth)
    leather = M.leather("boots", boots, mud_line=0.24 if legs == "boots" else 0.13)
    made = [top, skirt, T.trousers(human, trousers or cloth, baggy), share(C.ankle_boots(human, leather), 420)]
    made.append(T.boot_shafts(human, leather) if legs == "boots" else T.puttees(human, legs_material or cloth))
    for part in C.flesh(human, whiskers, hair, **flesh):
        if masked and part.name.split(".")[0] in ("head", "eyes", "moustache", "beard", "hair"):
            bpy.data.objects.remove(part)
        else:
            made.append(part)
    made += wear(human, P.Surface(top, skirt, reach=0.23))
    bpy.data.objects.remove(human)
    return rig, made
