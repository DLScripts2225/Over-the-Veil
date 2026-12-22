"""Renders a soldier part-way through the pipeline: blender -b --python preview.py -- <unit> <out folder>"""
import importlib
import os
import sys
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(__file__))
unit, out = sys.argv[sys.argv.index("--") + 1:][:2]


def studio(resolution=(700, 1000), samples=48):
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("studio")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.34, 0.38, 1)
    for energy, rotation, colour in ((3.2, (0.85, 0.1, -0.7), (1, 0.93, 0.84)), (1.6, (1.2, 0, 2.6), (0.75, 0.85, 1))):
        light = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        light.data.energy, light.data.color, light.data.angle, light.rotation_euler = energy, colour, 0.1, rotation
        bpy.context.collection.objects.link(light)
    scene.camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    bpy.context.collection.objects.link(scene.camera)
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", samples, True
    scene.render.resolution_x, scene.render.resolution_y = resolution


def shoot(path, position, target, lens):
    camera = bpy.context.scene.camera
    camera.location, camera.data.lens = position, lens
    camera.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rig, made = importlib.import_module(unit).build()
    print("INFO parts", len(made), "budget", sum(p["triangles"] for p in made))
    studio()
    shoot(os.path.join(out, "front.png"), (1.3, -3.6, 1.35), (0, 0, 0.92), 55)
    shoot(os.path.join(out, "back.png"), (-1.8, 3.3, 1.5), (0, 0, 0.92), 55)
    shoot(os.path.join(out, "face.png"), (0.40, -1.05, 1.66), (0, -0.04, 1.60), 75)
    shoot(os.path.join(out, "rifle.png"), (3.6, -0.6, 1.3), (2.0, -0.5, 1.0), 40)
