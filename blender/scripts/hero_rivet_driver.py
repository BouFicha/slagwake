"""Hero render of the Rivet Driver on a dark studio backdrop, and optional FBX export.

blender -b --python blender/scripts/hero_rivet_driver.py -- <out.png> [<out.fbx>] [--fast]
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sw_common as c  # noqa: E402
import sw_rivet_driver as rd  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
fast = "--fast" in argv
argv = [a for a in argv if a != "--fast"]
out_png = argv[0] if argv else "//rivet_driver.png"
out_fbx = argv[1] if len(argv) > 1 else None

c.reset()
gun = rd.build(with_hand=False)
gun.rotation_euler = c.deg(0, 0, 62)
gun.location = (0, 0, 0.12)

c.box("Backdrop", (0, 0, -0.02), (6, 6, 0.04), c.mat_metal("SW_Backdrop", "15171B", metallic=0.0, rough=(0.55, 0.65), scale=1), bevel=0)

cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 85
cam = bpy.data.objects.new("Camera", cam_d)
bpy.context.collection.objects.link(cam)
bpy.context.scene.camera = cam
cam.location = (0.0, -2.1, 1.0)
c.look_at(cam, (0.0, 0.02, 0.12))


def area(loc, target, hex_col, energy, size):
    d = bpy.data.lights.new("A", "AREA")
    d.color = c.srgb(hex_col)[:3]
    d.energy, d.size = energy, size
    o = bpy.data.objects.new("A", d)
    o.location = loc
    bpy.context.collection.objects.link(o)
    c.look_at(o, target)


area((-1.2, -0.8, 1.4), (0, 0, 0.1), "DCE6F5", 120, 1.2)   # key
area((1.3, 0.9, 0.7), (0, 0, 0.1), c.PALETTE["molten"], 160, 0.6)  # warm rim: the foundry behind
area((0.2, 1.4, 0.3), (0, 0, 0.1), "7FA6D9", 60, 1.0)   # cool back rim

c.setup_render(res=(960, 540) if fast else (1920, 1080), samples=16 if fast else 96, fog=0,
               world_hex="07090C", world_strength=0.4)
c.render(out_png)

if out_fbx:
    bpy.ops.object.select_all(action="DESELECT")
    gun.select_set(True)
    for ch in gun.children:
        ch.select_set(not ch.name.startswith("RD_Cutter"))
    gun.location = (0, 0, 0)
    gun.rotation_euler = (0, 0, 0)
    # Unity: +Y up, +Z forward. Blender barrel is +Y, so map forward = Y.
    bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="Y", axis_up="Z", use_mesh_modifiers=True, bake_space_transform=True,
                             object_types={"EMPTY", "MESH"}, mesh_smooth_type="FACE")
print("SW_DONE", out_png)
