"""Builds the battlefield's pillbox and ruins: blender -b --python make_structures.py -- <work folder> [name ...]

Writes <work>/<name>_<stage>.solid for StructureModelImporter; stage 0 stands, 1 is cracked, 2 breached, 3 rubble.
"""
import os
import sys
import bpy

sys.path.insert(0, os.path.dirname(__file__))
import buildings
import pillbox

KINDS = {"pillbox": pillbox.pillbox, "farm": buildings.farm, "church": buildings.church, "wall": buildings.garden_wall}
work, *names = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
for name in names or KINDS:
    for stage in range(4):
        solid, soot = KINDS[name](stage)
        print("INFO", name, stage, solid.write(os.path.join(work, f"{name}_{stage}.solid"), soot), "triangles", flush=True)
