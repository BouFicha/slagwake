"""Style frame 01: the Smelter (zone 1), first-person, mid-fight.

blender -b --python blender/scripts/style_frame_smelter.py -- <out.png> [<out.blend>] [--fast]
"""
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sw_common as c  # noqa: E402
import sw_rivet_driver as rd  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
fast = "--fast" in argv
argv = [a for a in argv if a != "--fast"]
out_png = argv[0] if argv else "//style_frame_smelter.png"
out_blend = argv[1] if len(argv) > 1 else None

c.reset()
P = c.PALETTE
gm = c.mat_metal("SW_Gunmetal", P["gunmetal"], rough=(0.25, 0.55), scale=18)
st = c.mat_metal("SW_Steel", P["steel"], metallic=1.0, rough=(0.2, 0.45), scale=22)
so = c.mat_metal("SW_Soot", P["soot"], metallic=0.4, rough=(0.5, 0.8), scale=14)
floor_m = c.mat_metal("SW_FloorPlates", P["soot"], metallic=0.7, rough=(0.45, 0.75), scale=3, plates=0.25)
wall_m = c.mat_metal("SW_WallPlates", P["gunmetal"], metallic=0.5, rough=(0.45, 0.8), scale=2, plates=0.12)
molten = c.mat_molten()
cy = c.mat_emit("SW_CyanGlow", P["cyan"], 18)
org = c.mat_emit("SW_OrangeGlow", P["molten"], 30)
ember = c.mat_emit("SW_Ember", P["ember"], 25)

# ---------------- hall ----------------
W, Y0, Y1, H = 13.5, -12, 33, 16
TR0, TR1 = 7.0, 11.0  # molten trench across the hall

c.box("Floor_Near", (0, (Y0 + TR0) / 2, -0.5), (2 * W, TR0 - Y0, 1.0), floor_m, bevel=0.04)
c.box("Floor_Far", (0, (TR1 + Y1) / 2, -0.5), (2 * W, Y1 - TR1, 1.0), floor_m, bevel=0.04)
c.box("Trench_Molten", (0, (TR0 + TR1) / 2, -0.15), (2 * W, TR1 - TR0, 0.1), molten, bevel=0)
for y in (TR0 + 0.15, TR1 - 0.15):
    c.box("Trench_Lip", (0, y, 0.04), (2 * W, 0.3, 0.08), st, bevel=0.02)

# grate bridge over the trench
c.box("Bridge", (-3, (TR0 + TR1) / 2, 0.05), (3.0, TR1 - TR0 + 0.6, 0.12), st, bevel=0.015)
for x in (-4.45, -1.55):
    c.box("Bridge_Rail", (x, (TR0 + TR1) / 2, 1.05), (0.06, TR1 - TR0 + 0.4, 0.06), st, bevel=0.01)
    for y in (TR0 + 0.2, (TR0 + TR1) / 2, TR1 - 0.2):
        c.box("Bridge_Post", (x, y, 0.55), (0.07, 0.07, 1.0), st, bevel=0.01)

# walls
for sx in (-1, 1):
    c.box("Wall_Side", (sx * (W + 0.5), (Y0 + Y1) / 2, H / 2), (1.0, Y1 - Y0, H), wall_m, bevel=0)
c.box("Wall_Back", (0, Y1 + 0.5, H / 2), (2 * W + 2, 1.0, H), wall_m, bevel=0)

# pillars with steel collars
for sx in (-1, 1):
    for y in (-4, 6, 16, 26):
        x = sx * (W - 1.2)
        c.box("Pillar", (x, y, H / 2), (1.8, 1.8, H), so, bevel=0.06)
        for z in (0.4, 9.5):
            c.box("Collar", (x, y, z), (2.0, 2.0, 0.5), st, bevel=0.03)

# ceiling: cross beams, long beams, roof panels with gaps for light shafts
for y in (-4, 6, 16, 26):
    c.box("Beam_X", (0, y, H - 2.5), (2 * W, 1.0, 1.4), gm, bevel=0.04)
for x in (-6, 6):
    c.box("Beam_Y", (x, (Y0 + Y1) / 2, H - 1.4), (0.7, Y1 - Y0, 0.8), gm, bevel=0.03)
y = Y0
while y < Y1:
    c.box("Roof", (0, y + 1.6, H + 0.2), (2 * W, 3.2, 0.4), so, bevel=0)
    y += 3.8

# furnace mouth on the back wall: the focal point
c.torus("Furnace_Ring", (0, Y1 - 0.2, 6.5), 4.2, 0.55, st, rot=c.deg(90, 0, 0))
c.cyl("Furnace_Core", (0, Y1 - 0.05, 6.5), 3.8, 0.2, molten, rot=c.deg(90, 0, 0), verts=64)
for i, ang in enumerate((0, 45, 90, 135)):
    c.box("Furnace_Bar", (0, Y1 - 0.4, 6.5), (8.0, 0.3, 0.35), gm, bevel=0.02, rot=c.deg(0, ang, 0))

# gantry on the left wall
gx = -(W - 3.4)
c.box("Gantry", (gx, (Y0 + Y1) / 2, 4.5), (3.0, Y1 - Y0, 0.25), floor_m, bevel=0.02)
c.cyl("Gantry_Rail", (gx + 1.4, (Y0 + Y1) / 2, 5.6), 0.04, Y1 - Y0, st, rot=c.deg(90, 0, 0))
for y in range(Y0 + 1, Y1, 2):
    c.box("Gantry_Post", (gx + 1.4, y, 5.05), (0.06, 0.06, 1.1), st, bevel=0.01)
for y in range(Y0 + 2, Y1, 6):
    c.cyl("Gantry_Strut", (gx + 1.0, y, 2.2), 0.12, 4.4, gm)

# pipes on the right wall
for z, r, m in ((2.0, 0.32, gm), (2.85, 0.2, st), (3.55, 0.26, so)):
    c.cyl("Pipe", (W - 0.6 - r, (Y0 + Y1) / 2, z), r, Y1 - Y0, m, rot=c.deg(90, 0, 0))
    for y in range(Y0 + 2, Y1, 4):
        c.cyl("Flange", (W - 0.6 - r, y, z), r * 1.25, 0.12, st, rot=c.deg(90, 0, 0))

# cover pieces
c.box("Cover_Low", (-6.5, 2.5, 0.6), (2.6, 1.2, 1.2), so, bevel=0.06)
c.box("Cover_Low_Plate", (-6.5, 1.88, 0.6), (2.4, 0.05, 0.9), st, bevel=0.01)
c.box("Cover_Tall", (5.5, 4.0, 1.0), (1.4, 1.4, 2.0), gm, bevel=0.06)
c.cyl("Tank", (8.0, 15.0, 1.3), 1.2, 2.6, so, bevel=0.05)
c.torus("Tank_Band", (8.0, 15.0, 2.0), 1.22, 0.06, st)
c.box("Crate", (-7.5, 17.0, 0.7), (1.6, 1.6, 1.4), gm, bevel=0.05)

# jump pad (cyan = player-side)
c.cyl("JumpPad_Base", (2.5, 1.5, 0.06), 1.1, 0.12, gm, bevel=0.02)
c.torus("JumpPad_Ring", (2.5, 1.5, 0.14), 0.85, 0.05, cy)
c.cyl("JumpPad_Core", (2.5, 1.5, 0.125), 0.6, 0.01, c.mat_emit("SW_CyanDim", P["cyan"], 2.5))
c.point_light((2.5, 1.5, 0.8), P["cyan"], 120, 0.6)

# crucible pouring into the trench
cx, cyy, cz = 8.5, 9.0, 8.5
cru = c.cyl("Crucible", (cx, cyy, cz), 1.8, 2.4, gm, bevel=0.05)
cru.rotation_euler = c.deg(0, -18, 0)
c.cyl("Crucible_Melt", (cx - 0.05, cyy, cz + 1.15), 1.6, 0.05, molten).rotation_euler = c.deg(0, -18, 0)
c.cyl("Pour", (cx - 1.9, cyy, (cz - 0.55) / 2), 0.28, cz + 0.3, molten)
for dy in (-0.9, 0.9):
    c.cyl("Chain", (cx, cyy + dy, (cz + H - 2.5) / 2 + 0.6), 0.06, H - 2.5 - cz, st)

# ---------------- combat ----------------
# Scrap Drone: enemy, so its glow is molten orange.
drone_pos = Vector((-2.4, 5.0, 3.4))
droot = bpy.data.objects.new("SW_ScrapDrone", None)
bpy.context.collection.objects.link(droot)
droot.location = drone_pos
dparts = [
    c.sphere("Drone_Core", (0, 0, 0), 0.45, gm, scale=(1, 1, 0.78)),
    c.box("Drone_Brow", (0, -0.28, 0.24), (0.7, 0.25, 0.12), st, bevel=0.03),
    c.box("Drone_Jaw", (0, -0.3, -0.22), (0.55, 0.2, 0.1), so, bevel=0.03),
    c.cyl("Drone_EyeRim", (0, -0.42, 0.02), 0.2, 0.1, st, rot=c.deg(90, 0, 0)),
    c.cyl("Drone_Eye", (0, -0.46, 0.02), 0.13, 0.04, org, rot=c.deg(90, 0, 0)),
    c.cyl("Drone_Thruster", (0, 0, -0.42), 0.12, 0.12, org),
    c.cyl("Drone_Antenna", (0.18, 0.15, 0.6), 0.012, 0.4, st),
]
for sx in (-1, 1):
    dparts += [
        c.box("Drone_Arm", (sx * 0.55, 0, 0), (0.4, 0.12, 0.08), st, bevel=0.015),
        c.cyl("Drone_Rotor", (sx * 0.8, 0, 0.02), 0.25, 0.08, gm, bevel=0.01),
        c.torus("Drone_RotorRing", (sx * 0.8, 0, 0.02), 0.27, 0.025, org),
    ]
for o in dparts:
    o.parent = droot

# camera and viewmodel
cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 22
cam = bpy.data.objects.new("Camera", cam_d)
bpy.context.collection.objects.link(cam)
bpy.context.scene.camera = cam
cam.location = (-0.6, -6.5, 1.7)
c.look_at(cam, drone_pos + Vector((0.25, 0, -0.1)))  # the player aims at the drone: it sits under the crosshair
# +Y points away from the player, so the eye side (-Y) faces them
droot.rotation_euler = (drone_pos - Vector(cam.location)).to_track_quat("Y", "Z").to_euler()
droot.rotation_euler.y += 0.25  # banking mid-strafe
droot.scale = (1.5, 1.5, 1.5)

gun = rd.build(with_hand=True)
gun.parent = cam
gun.location = (0.19, -0.2, -0.48)
gun.rotation_euler = c.deg(-91, 0, 7)
bpy.context.view_layer.update()

muzzle = gun.matrix_world @ Vector(rd.MUZZLE_LOCAL)
hit = drone_pos + Vector((0.35, -0.55, -0.25))


def beam(name, a, b, r, mat):
    d = b - a
    o = c.cyl(name, (a + b) / 2, r, d.length, mat, verts=12)
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    return o


# player shot: cyan tracer, impact sparks
beam("Tracer", muzzle + (hit - muzzle) * 0.18, hit, 0.012, cy)
beam("Tracer_Halo", muzzle + (hit - muzzle) * 0.4, hit, 0.03, c.mat_emit("SW_CyanHalo", P["cyan"], 3))
c.sphere("MuzzleFlash", muzzle + (hit - muzzle).normalized() * 0.03, 0.018, cy)
c.point_light(muzzle + (hit - muzzle).normalized() * 0.1, P["cyan"], 18, 0.05)
c.sphere("Impact", hit, 0.05, cy)
c.point_light(hit + Vector((0, -0.3, 0)), P["cyan"], 120, 0.1)
for _ in range(9):
    d = Vector((random.uniform(-1, 1), random.uniform(-1, -0.2), random.uniform(-0.5, 1))).normalized()
    beam("Spark", hit + d * 0.1, hit + d * random.uniform(0.2, 0.5), 0.006, cy)

# enemy shots: slow molten bolts the player can dodge
cam_v = Vector(cam.location)
for t, aim in ((0.3, Vector((3.5, 0, -0.6))), (0.55, Vector((2.2, 0, 1.4)))):
    target = cam_v + aim  # the player dodged: bolts slide past the right side of the screen
    d = (target - drone_pos).normalized()
    p = drone_pos.lerp(target, t)
    b = c.sphere("Bolt", p, 0.09, org)
    b.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    b.scale = (1, 1, 3.0)
    bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.005, radius2=0.075, depth=1.6, location=p - d * 0.85)
    trail = bpy.context.active_object  # tapered trail: thin at the tail, wide at the bolt
    trail.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    trail.data.materials.append(c.mat_emit("SW_OrangeTrail", P["molten"], 6))
    c.point_light(p, P["molten"], 300, 0.15)

# embers rising from the trench
for _ in range(70 if not fast else 25):
    p = (random.uniform(-11, 11), random.uniform(TR0 - 1, TR1 + 2), random.uniform(0.1, 1.0) ** 2 * 5)
    c.sphere("Ember", p, random.uniform(0.012, 0.035), ember)

# ---------------- light ----------------
for x in range(-12, 13, 4):
    c.point_light((x, (TR0 + TR1) / 2, 0.4), P["molten"], 1000, 1.2)
c.point_light((0, Y1 - 3, 6.5), P["molten"], 8000, 3.0)
c.point_light((cx - 1.8, cyy, 2.0), P["ember"], 3000, 1.0)
sun_d = bpy.data.lights.new("Sun", "SUN")
sun_d.color = (0.62, 0.75, 1.0)
sun_d.energy = 6.0
sun_d.angle = 0.03
sun = bpy.data.objects.new("Sun", sun_d)
sun.rotation_euler = c.deg(28, 0, -20)
bpy.context.collection.objects.link(sun)
c.point_light((-2, -8, 4), "7FA6D9", 400, 3.0)  # cool fill behind the player

c.setup_render(res=(960, 540) if fast else (1920, 1080), samples=16 if fast else 64, fog=0.007)
if out_blend:
    bpy.ops.wm.save_as_mainfile(filepath=out_blend)
c.render(out_png)
print("SW_DONE", out_png)
