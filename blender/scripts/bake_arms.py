"""First-person arms holding the rifle and the pistol, posed on the Quaternius mannequin and cut at the shoulders.

The arms are exported in each weapon's own glTF frame, so in Unity the weapon model and its arms line up when
both sit at the same transform. Each file also carries two empties: "Eye" (where the camera goes to aim down
the sights, looking along the empty's -Z in Blender) and "Muzzle".

    blender -b --factory-startup -P blender/scripts/bake_arms.py -- <ual dir> <polyhaven dir> <out dir> [preview dir]
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bake_common as bc  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
UAL, PH, OUT = argv[0], argv[1], argv[2]
PREVIEW = argv[3] if len(argv) > 3 else None
os.makedirs(OUT, exist_ok=True)

ARM_BONES = ("upper_arm", "forearm", "hand", "f_", "thumb")
HAND_BONES = ("hand", "f_", "thumb")
FINGERS = [f"DEF-{f}.0{i}.{s}" for s in "LR" for f in ("f_index", "f_middle", "f_ring", "f_pinky", "thumb")
           for i in (1, 2, 3)]

# Weapon points in the weapon's own frame (Blender axes after glTF import: X = toward the muzzle, Z = up).
RIFLE = {
    "file": "bolt_action_rifle_7_62/bolt_action_rifle_7_62_2k.gltf",
    "butt": Vector((-0.625, 0.0, -0.040)),      # centre of the butt plate
    "sight": Vector((-0.261, 0.007, 0.071)),     # rear of the scope tube
    "muzzle": Vector((0.596, 0.0, 0.010)),
    "grip_r": Vector((-0.355, 0.0, -0.012)),     # wrist of the stock, behind the trigger
    "grip_l": Vector((0.020, 0.0, -0.022)),      # fore-end
    "hide": ("bolt_b", "bullet"),
}
PISTOL = {
    "file": "service_pistol/service_pistol_2k.gltf",
    "sight": Vector((-0.030, 0.0, 0.082)),
    "muzzle": Vector((0.174, 0.0, 0.060)),
    "grip_r": Vector((-0.020, 0.0, -0.006)),   # low on the grip: the slide clears the hand in the sight picture
    "keep": ("pistol_a", "slide_a", "hammer_a", "trigger_a"),
    "sides": "R",       # one hand: a two-handed grip puts both sleeves across the sight line
    "upper_keep": 0.1,
}


def finger_pose(rig):
    """Finger rotations from the UAL two-handed pistol aim: both hands closed around a grip."""
    bc.set_action(rig, "Pistol_Aim_Neutral", 2)
    return {n: rig.pose.bones[n].rotation_quaternion.copy() for n in FINGERS if n in rig.pose.bones}


def empty(name, matrix):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.matrix_world = matrix
    return e


def reach(rig, side, grip, fingers_dir, back_dir, pole):
    """IK the arm so the palm closes on grip, with the hand turned as asked (world directions)."""
    y = fingers_dir.normalized()
    back = (back_dir - y * back_dir.dot(y)).normalized()
    x = back if side == "R" else -back  # bone X is the back of the right hand but the palm of the left
    z = x.cross(y)
    hand_rot = Matrix((x, y, z)).transposed().to_4x4()
    wrist = grip - y * 0.07 + back * 0.03
    target = empty(f"ik_{side}", Matrix.Translation(wrist) @ hand_rot)
    pole_e = empty(f"pole_{side}", Matrix.Translation(pole))
    ik = rig.pose.bones[f"DEF-forearm.{side}"].constraints.new("IK")
    ik.target = target
    ik.pole_target = pole_e
    ik.pole_angle = math.radians(-90)
    ik.chain_count = 2
    cr = rig.pose.bones[f"DEF-hand.{side}"].constraints.new("COPY_ROTATION")
    cr.target = target
    bpy.context.view_layer.update()


def pose_rifle(rig):
    """Blade the torso, shoulder the rifle, and reach both hands to the stock with IK."""
    fingers = finger_pose(rig)
    bc.clear_action(rig)
    for n, q in fingers.items():
        if n.endswith(".L") and "thumb" not in n:
            axis, angle = q.to_axis_angle()  # the support hand closes tighter around the fore-end
            q = Quaternion(axis, angle * 1.7)
        rig.pose.bones[n].rotation_quaternion = q
    for n, deg in (("DEF-spine.001", -10), ("DEF-spine.002", -12), ("DEF-spine.003", -12)):
        rig.pose.bones[n].rotation_quaternion = Quaternion((0, 1, 0), math.radians(deg))
    bpy.context.view_layer.update()

    pocket = bc.bone_world(rig, "DEF-upper_arm.R") + Vector((0.035, -0.06, -0.03))
    rot = Matrix.Rotation(math.radians(-90), 4, "Z")  # weapon X (muzzle) -> world -Y (aim)
    weapon = Matrix.Translation(pocket - (rot @ RIFLE["butt"])) @ rot
    aim = Vector((0, -1, 0))
    reach(rig, "R", weapon @ RIFLE["grip_r"], fingers_dir=Vector((0.35, -0.25, -0.9)),
          back_dir=Vector((-1, 0.05, 0.25)), pole=pocket + Vector((-0.45, 0.25, -0.25)))
    reach(rig, "L", weapon @ RIFLE["grip_l"], fingers_dir=Vector((-0.85, -0.35, 0.1)),
          back_dir=Vector((0.35, 0.0, -1)), pole=(weapon @ RIFLE["grip_l"]) + Vector((0.35, 0.3, -0.6)))
    eye = (weapon @ scope_rear()) - aim * 0.075
    return weapon, eye, aim


def scope_rear():
    """Centre of the scope's eyepiece, from the scope mesh itself (weapon frame)."""
    objs = bc.import_gltf(os.path.join(PH, "Models", RIFLE["file"]))
    scope = next(o for o in objs if o.name.endswith("_scope"))
    pts = [scope.matrix_world @ v.co for v in scope.data.vertices]
    x0 = min(p.x for p in pts)
    ring = [p for p in pts if p.x < x0 + 0.004]
    c = sum(ring, Vector()) / len(ring)
    for o in objs:
        bpy.data.objects.remove(o)
    return Vector((c.x, (max(p.y for p in ring) + min(p.y for p in ring)) / 2, (max(p.z for p in ring) + min(p.z for p in ring)) / 2))


def pose_pistol(rig):
    """Pistol aim from the animation library, right hand only. The gun turns in the hand until its sight line runs
    back through the eyes, not straight ahead from the shoulder: then the arm reaches in from the lower right, as in a
    real one-handed aim, instead of a sleeve filling the middle of the screen."""
    bc.set_action(rig, "Pistol_Aim_Neutral", 2)
    hand = rig.matrix_world @ rig.pose.bones["DEF-hand.R"].matrix
    palm = hand @ Vector((-0.025, 0.055, 0.0))
    eyes = bc.bone_world(rig, "DEF-head") + Vector((0.0, -0.09, 0.08))  # in front of and above the neck joint
    up = Vector((0, 0, 1))
    aim = Vector((palm.x - eyes.x, palm.y - eyes.y, 0)).normalized()
    for _ in range(3):  # turning the gun about the palm moves the sight a little: settle it
        side = aim.cross(up).normalized()
        rot = Matrix((aim, -side, up)).transposed().to_4x4()  # weapon X -> aim, Z -> up
        weapon = Matrix.Translation(palm - (rot @ PISTOL["grip_r"])) @ rot
        sight = weapon @ PISTOL["sight"]
        aim = Vector((sight.x - eyes.x, sight.y - eyes.y, 0)).normalized()
    eye = (weapon @ PISTOL["sight"]) - aim * 0.55
    return weapon, eye, aim


def build_arms(rig, body, sleeve, glove, name, upper_keep=0.45, sides="LR"):
    """Bake the posed body, keep forearms, hands and the elbow half of the upper arms; thicken sleeves and gloves."""
    groups = bc.dominant_group(body)
    keep = [any(k in g for k in ARM_BONES) and g.endswith(tuple("." + s for s in sides)) for g in groups]
    hand = [any(k in g for k in HAND_BONES) for g in groups]
    baked = bc.baked_copy(body, name)  # an armature modifier keeps the vertex order, so indices still match
    me = baked.data
    for s in "LR":  # drop the shoulder end of each upper arm: it only ever fills the screen edge
        a = bc.bone_world(rig, f"DEF-upper_arm.{s}")
        b = bc.bone_world(rig, f"DEF-upper_arm.{s}", tail=True)
        d = b - a
        for v in me.vertices:
            if groups[v.index] == f"DEF-upper_arm.{s}" and (v.co - a).dot(d) / d.length_squared < 1 - upper_keep:
                keep[v.index] = False
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.normal_update()
    for v in bm.verts:
        if keep[v.index]:
            v.co += v.normal * (0.003 if hand[v.index] else 0.013)
    for f in bm.faces:
        f.material_index = 1 if sum(hand[v.index] for v in f.verts) * 2 >= len(f.verts) else 0
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep[v.index]], context="VERTS")
    me.materials.clear()
    me.materials.append(sleeve)
    me.materials.append(glove)
    bm.to_mesh(me)
    bm.free()
    return baked


def skinned_rig(rig, arms, name):
    """A copy of the rig whose rest pose is the current pose, skinning the baked arms. Untouched, the arms look exactly
    as baked; Unity moves the right arm's bones to work the bolt and load the rifle."""
    new = rig.copy()
    new.data = rig.data.copy()
    new.name = name
    bpy.context.scene.collection.objects.link(new)
    posed = {pb.name: pb.matrix.copy() for pb in rig.pose.bones}  # armature space, constraints included
    new.animation_data_clear()
    bpy.ops.object.select_all(action="DESELECT")
    new.select_set(True)
    bpy.context.view_layer.objects.active = new
    bpy.ops.object.mode_set(mode="EDIT")
    for eb in sorted(new.data.edit_bones, key=lambda b: len(b.parent_recursive)):  # parents first
        eb.matrix = posed[eb.name]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in new.pose.bones:
        for c in list(pb.constraints):
            pb.constraints.remove(c)
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)
    world = arms.matrix_world.copy()
    arms.parent = new
    arms.matrix_world = world
    mod = arms.modifiers.new("Armature", "ARMATURE")
    mod.object = new
    bpy.context.view_layer.update()
    return new


def main():
    bc.reset()
    rig, body = bc.load_mannequin(UAL)
    fab = os.path.join(PH, "Textures", "fabric_pattern_05")
    lea = os.path.join(PH, "Textures", "fabric_leather_02")
    sleeve = bc.pbr_material("varnhal_wool", bc.tinted_texture(bc.find(fab, "_diff_"), os.path.join(OUT, "varnhal_wool.png"),
                                                               (0.62, 0.58, 0.45), contrast=0.6),
                             bc.find(fab, "_nor_gl_"), roughness=0.95, normal_strength=1.5)
    glove = bc.pbr_material("glove_leather", bc.tinted_texture(bc.find(lea, "_diff_"), os.path.join(OUT, "glove_leather.png"),
                                                               (0.42, 0.33, 0.26), contrast=0.8),
                            bc.find(lea, "_nor_gl_"), roughness=0.55)

    for label, spec, poser in (("rifle", RIFLE, pose_rifle), ("pistol", PISTOL, pose_pistol)):
        for o in [o for o in bpy.data.objects if o.type == "EMPTY" and o.name[:3] in ("ik_", "pol")]:
            bpy.data.objects.remove(o)
        for pb in rig.pose.bones:
            for c in list(pb.constraints):
                pb.constraints.remove(c)
        weapon_m, eye, aim = poser(rig)
        bpy.context.view_layer.update()

        objs = bc.import_gltf(os.path.join(PH, "Models", spec["file"]))
        for o in objs:
            if o.type == "MESH" and (any(h in o.name for h in spec.get("hide", ()))
                                     or ("keep" in spec and not any(k in o.name for k in spec["keep"]))):
                o.hide_render = True
        for r in [o for o in objs if o.parent is None]:
            r.matrix_world = weapon_m @ r.matrix_world

        arms = build_arms(rig, body, sleeve, glove, f"{label}_arms", spec.get("upper_keep", 0.45), spec.get("sides", "LR"))
        eye_e = empty("Eye", Matrix.Translation(eye) @ bc.look_rotation(aim, Vector((0, 0, 1))))
        muzzle = empty("Muzzle", weapon_m @ Matrix.Translation(spec["muzzle"]))

        if PREVIEW:
            os.makedirs(PREVIEW, exist_ok=True)
            body.hide_render = True
            bc.preview(os.path.join(PREVIEW, f"{label}_eye.png"), eye_e.matrix_world, lens=20)
            bc.preview(os.path.join(PREVIEW, f"{label}_hip.png"),
                       eye_e.matrix_world @ Matrix.Translation((-0.07, 0.06, 0.16)), lens=24)
            for name, at, frm in (("hand_r", weapon_m @ spec["grip_r"], Vector((-0.35, 0.1, 0.05))),
                                  ("hand_r_under", weapon_m @ spec["grip_r"], Vector((-0.15, -0.2, -0.3)))) + (
                    (("hand_l", weapon_m @ spec["grip_l"], Vector((0.3, 0.15, -0.15))),
                     ("hand_l_side", weapon_m @ spec["grip_l"], Vector((-0.35, 0.05, 0.0)))) if "grip_l" in spec else ()):
                cam = Matrix.Translation(at + frm) @ bc.look_rotation(-frm, Vector((0, 0, 1)))
                bc.preview(os.path.join(PREVIEW, f"{label}_{name}.png"), cam, lens=35, size=(480, 360))
            body.hide_render = False
            side = Matrix.Translation(eye + Vector((-1.2, 0.2, 0.15))) @ bc.look_rotation(
                Vector((1.2, -0.45, -0.15)), Vector((0, 0, 1)))
            bc.preview(os.path.join(PREVIEW, f"{label}_side.png"), side, lens=35)

        skin = skinned_rig(rig, arms, f"{label}_rig")
        before = [v.co.copy() for v in arms.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices[:50]]
        assert all((a - b).length < 1e-4 for a, b in zip(before, (v.co for v in arms.data.vertices))), "rest pose moved the arms"
        inv = weapon_m.inverted()  # into the weapon's own frame
        for o in (skin, eye_e, muzzle):
            o.matrix_world = inv @ o.matrix_world
        bc.export_glb([skin, arms, eye_e, muzzle], os.path.join(OUT, f"{label}_arms.glb"))
        print(f"arms {label}: {len(arms.data.polygons)} faces, {len(skin.data.bones)} bones")
        rig_data = skin.data
        for o in objs + [arms, eye_e, muzzle, skin]:
            bpy.data.objects.remove(o)
        bpy.data.armatures.remove(rig_data)


main()
