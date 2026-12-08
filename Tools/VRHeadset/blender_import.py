"""
blender_import.py - imports VRHeadset.obj into an empty Blender scene and saves a .blend.

Run headless (Blender 4.x):
    blender --background --factory-startup --python blender_import.py -- [model.obj] [out.blend]
"""

import os
import sys

import bpy

here = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
obj_path = os.path.abspath(args[0] if args else os.path.join(here, "..", "..", "Assets", "Models", "VRHeadset", "VRHeadset.obj"))
blend_path = os.path.abspath(args[1] if len(args) > 1 else os.path.splitext(obj_path)[0] + ".blend")

bpy.ops.wm.read_factory_settings(use_empty=True)
# OBJ is Y-up with the face opening along -Z: these are Blender's default OBJ axes.
bpy.ops.wm.obj_import(filepath=obj_path, forward_axis="NEGATIVE_Z", up_axis="Y")
objects = [o for o in bpy.context.scene.objects if o.type == "MESH"]
print("Imported %d objects: %s" % (len(objects), ", ".join(sorted(o.name for o in objects))))
print("Triangles: %d" % sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objects))
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("Saved", blend_path)
