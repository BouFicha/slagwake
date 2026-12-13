"""Rivet Driver: the starter weapon, plus the salvage-frame hand that holds it.

Built at the origin: barrel along +Y, up along +Z, units in metres.
All parts are parented to the empty returned by build(), so the empty can be posed or exported.
"""
import bpy

import sw_common as c


def _parent(objs, root):
    for o in objs:
        o.parent = root


def build(with_hand=True):
    P = c.PALETTE
    gm = c.mat_metal("SW_Gunmetal", P["gunmetal"], rough=(0.25, 0.55), scale=18)
    st = c.mat_metal("SW_Steel", P["steel"], metallic=1.0, rough=(0.2, 0.45), scale=22)
    so = c.mat_metal("SW_Soot", P["soot"], metallic=0.4, rough=(0.5, 0.8), scale=14)
    cy = c.mat_emit("SW_CyanGlow", P["cyan"], 18)
    cy_soft = c.mat_emit("SW_CyanSoft", P["cyan"], 5)

    root = bpy.data.objects.new("SW_RivetDriver", None)
    bpy.context.collection.objects.link(root)

    # Slot cutter: carves a window into the coil housing so the coil glows through it.
    cutter = c.box("RD_Cutter", (0, 0.05, 0.075), (0.1, 0.15, 0.022), st, bevel=0)
    cutter.hide_render = True
    cutter.hide_viewport = True
    housing = c.box("RD_Housing", (0, 0.05, 0.075), (0.064, 0.22, 0.052), st, bevel=0.006)
    cut = housing.modifiers.new("Slot", "BOOLEAN")
    cut.operation, cut.object = "DIFFERENCE", cutter
    housing.modifiers.move(len(housing.modifiers) - 1, 0)  # cut before bevel

    parts = [
        housing,
        c.cyl("RD_Coil", (0, 0.05, 0.075), 0.017, 0.2, cy, rot=c.deg(90, 0, 0)),
        # body
        c.box("RD_Receiver", (0, 0, 0), (0.07, 0.3, 0.1), gm, bevel=0.008),
        c.box("RD_Grip", (0, -0.085, -0.1), (0.042, 0.056, 0.13), so, bevel=0.008, rot=c.deg(-14, 0, 0)),
        c.box("RD_Trigger", (0, -0.035, -0.07), (0.012, 0.016, 0.03), st, bevel=0.003),
        # front: barrel over a piston housing, tied by a block, ending in a square driver head
        c.cyl("RD_Barrel", (0, 0.26, 0.03), 0.022, 0.24, st, rot=c.deg(90, 0, 0)),
        c.cyl("RD_Piston", (0, 0.24, -0.025), 0.03, 0.2, gm, rot=c.deg(90, 0, 0), bevel=0.004),
        c.box("RD_Tie", (0, 0.3, 0.005), (0.07, 0.035, 0.1), gm, bevel=0.008),
        c.box("RD_Head", (0, 0.41, 0.005), (0.078, 0.07, 0.095), gm, bevel=0.012),
        c.cyl("RD_MuzzleCore", (0, 0.446, 0.03), 0.013, 0.004, cy, rot=c.deg(90, 0, 0)),
        # rear air tank
        c.cyl("RD_Tank", (0, -0.25, 0.005), 0.044, 0.2, st, rot=c.deg(90, 0, 0), bevel=0.006),
        c.cyl("RD_TankCap", (0, -0.355, 0.005), 0.034, 0.02, gm, rot=c.deg(90, 0, 0), bevel=0.004),
        c.cyl("RD_Gauge", (0, -0.24, 0.049), 0.016, 0.008, cy_soft),
        # rivet drum on the right side
        c.cyl("RD_Drum", (0.056, 0.02, -0.015), 0.056, 0.045, gm, rot=c.deg(0, 90, 0), bevel=0.006),
        c.cyl("RD_DrumCap", (0.08, 0.02, -0.015), 0.03, 0.008, cy_soft, rot=c.deg(0, 90, 0)),
        # light strip, left side
        c.box("RD_Strip", (-0.0355, 0.02, -0.025), (0.004, 0.2, 0.006), cy, bevel=0),
    ]
    for i, y in enumerate((-0.29, -0.21)):
        parts.append(c.torus(f"RD_TankBand{i}", (0, y, 0.005), 0.046, 0.005, gm, rot=c.deg(90, 0, 0)))
    for i in range(3):
        parts.append(c.box(f"RD_Vent{i}", (-0.039, 0.39 + i * 0.018, 0.02), (0.004, 0.008, 0.05), so, bevel=0))
    for z in (-0.035, 0.035):
        for i in range(6):  # rivet heads along the receiver: it's in the name
            parts.append(c.sphere(f"RD_Rivet", (-0.035, -0.12 + i * 0.048, z), 0.005, st))

    if with_hand:
        # Salvage-frame hand: blocky armour, it's a machine, not a person.
        parts += [
            c.box("Hand_Palm", (0.0, -0.095, -0.105), (0.075, 0.085, 0.08), so, bevel=0.012, rot=c.deg(-14, 0, 0)),
            c.box("Hand_Knuckles", (-0.03, -0.065, -0.1), (0.03, 0.05, 0.1), st, bevel=0.008, rot=c.deg(-14, 0, 0)),
            c.box("Hand_Thumb", (-0.03, -0.11, -0.04), (0.025, 0.07, 0.025), st, bevel=0.006, rot=c.deg(-30, 0, 10)),
            c.box("Arm_Fore", (0.02, -0.27, -0.2), (0.09, 0.3, 0.09), gm, bevel=0.015, rot=c.deg(-30, 0, 6)),
            c.box("Arm_Plate", (0.02, -0.25, -0.15), (0.1, 0.2, 0.02), st, bevel=0.006, rot=c.deg(-30, 0, 6)),
            c.box("Arm_Strip", (0.068, -0.27, -0.2), (0.004, 0.2, 0.008), cy, bevel=0, rot=c.deg(-30, 0, 6)),
        ]
    _parent(parts + [cutter], root)
    return root


MUZZLE_LOCAL = (0, 0.45, 0.03)
