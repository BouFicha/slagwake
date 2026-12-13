"""The Ash Legion rifleman: the Quaternius mannequin dressed as a 1951 militiaman, with his machine carbine.

Grey wool greatcoat with a skirt to the knee, black leather boots, gloves and belt with pouches, a cross strap,
a balaclava, the Poly Haven gas mask and a crested steel helmet. The M49 machine carbine is modelled here.
Everything is one skinned mesh on the UAL rig (rigid parts weighted fully to one bone), exported as FBX with
the animations the AI uses.

    blender -b --factory-startup -P blender/scripts/bake_soldier.py -- <ual dir> <polyhaven dir> <out dir> [preview dir]
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import bake_common as bc  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
UAL, PH, OUT = argv[0], argv[1], argv[2]
PREVIEW = argv[3] if len(argv) > 3 else None
os.makedirs(OUT, exist_ok=True)

ACTIONS = ["Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Crouch_Idle_Loop", "Crouch_Fwd_Loop",
           "Pistol_Idle_Loop", "Pistol_Aim_Neutral", "Pistol_Aim_Up", "Pistol_Aim_Down", "Pistol_Shoot",
           "Pistol_Reload", "Hit_Chest", "Hit_Head", "Death01", "Interact", "Idle_Talking_Loop"]
HAND = ("hand", "f_", "thumb")


def tex(name, key):
    return bc.find(os.path.join(PH, "Textures", name), key)


def materials():
    wool = bc.pbr_material("legion_wool", bc.tinted_texture(tex("fabric_pattern_05", "_diff_"), os.path.join(OUT, "legion_wool.png"),
                                                             (0.62, 0.61, 0.57), contrast=0.4),
                           tex("fabric_pattern_05", "_nor_gl_"), roughness=0.95, normal_strength=1.8)
    dark = bc.pbr_material("legion_wool_dark", bc.tinted_texture(tex("fabric_pattern_05", "_diff_"), os.path.join(OUT, "legion_wool_dark.png"),
                                                                  (0.2, 0.2, 0.21), contrast=0.4),
                           tex("fabric_pattern_05", "_nor_gl_"), roughness=0.95, normal_strength=1.5)
    leather = bc.pbr_material("legion_leather", bc.tinted_texture(tex("fabric_leather_02", "_diff_"), os.path.join(OUT, "legion_leather.png"),
                                                                   (0.2, 0.17, 0.15), contrast=0.9),
                              tex("fabric_leather_02", "_nor_gl_"), roughness=0.45)
    steel = bc.pbr_material("helmet_paint", bc.tinted_texture(tex("metal_plate", "_diff_"), os.path.join(OUT, "helmet_paint.png"),
                                                               (0.4, 0.41, 0.38), contrast=0.6),
                            tex("metal_plate", "_nor_gl_"), roughness=0.55, metallic=0.4)
    gun = bc.pbr_material("carbine_steel", bc.tinted_texture(tex("rusty_metal_02", "_diff_"), os.path.join(OUT, "carbine_steel.png"),
                                                              (0.22, 0.22, 0.23), contrast=0.5, gray=False),
                          tex("rusty_metal_02", "_nor_gl_"), roughness=0.4, metallic=0.85)
    wood = bc.pbr_material("carbine_wood", bc.tinted_texture(tex("wood_planks_grey", "_diff_"), os.path.join(OUT, "carbine_wood.png"),
                                                              (0.55, 0.32, 0.18), contrast=1.0, gray=False),
                           tex("wood_planks_grey", "_nor_gl_"), roughness=0.6)
    return dict(wool=wool, dark=dark, leather=leather, steel=steel, gun=gun, wood=wood)


# ---------------------------------------------------------------- body

def dress_body(body, m):
    """Repaint the mannequin by region and thicken it into clothes."""
    groups = bc.dominant_group(body)
    me = body.data
    me.materials.clear()
    for k in ("wool", "dark", "leather"):
        me.materials.append(m[k])
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.normal_update()
    region = []
    for v in bm.verts:
        g, z = groups[v.index], v.co.z
        if any(k in g for k in HAND) or "foot" in g or "toe" in g or (("shin" in g) and z < 0.36):
            region.append(2)  # leather: gloves and boots
        elif "head" in g or "neck" in g:
            region.append(1)  # balaclava
        else:
            region.append(0)
    push = {0: 0.016, 1: 0.006, 2: 0.007}
    for v in bm.verts:
        r = region[v.index]
        v.co += v.normal * push[r]
        if r == 2 and v.co.z < 0.36 and ("shin" in groups[v.index] or "foot" in groups[v.index]):
            v.co += v.normal * 0.008  # boot shafts stand off the trouser leg
    for f in bm.faces:
        rs = [region[v.index] for v in f.verts]
        f.material_index = max(set(rs), key=rs.count)
        f.smooth = True
    bm.to_mesh(me)
    bm.free()


def add_part(name, bm_builder, mat, bone=None, weights_from=None):
    """Make a mesh object from a bmesh builder; rigid parts get one bone, cloth parts copy weights from the body."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bm_builder(bm)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    if bone:
        vg = obj.vertex_groups.new(name=bone)
        vg.add(range(len(me.vertices)), 1.0, "REPLACE")
    elif weights_from:
        for g in weights_from.vertex_groups:
            obj.vertex_groups.new(name=g.name)
        dt = obj.modifiers.new("weights", "DATA_TRANSFER")
        dt.object = weights_from
        dt.use_vert_data = True
        dt.data_types_verts = {"VGROUP_WEIGHTS"}
        dt.vert_mapping = "POLYINTERP_NEAREST"
        dt.layers_vgroup_select_src = "ALL"
        dt.layers_vgroup_select_dst = "NAME"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=dt.name)
    return obj


def ring_tube(bm, rings, segments=24):
    """rings: list of (z, rx, ry, cy). Builds a side wall through ellipses; returns nothing."""
    prev = None
    for z, rx, ry, cy in rings:
        cur = [bm.verts.new((math.cos(a) * rx, cy + math.sin(a) * ry, z))
               for a in (2 * math.pi * i / segments for i in range(segments))]
        if prev:
            for i in range(segments):
                j = (i + 1) % segments
                bm.faces.new((prev[i], prev[j], cur[j], cur[i]))
        prev = cur
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True


def coat_skirt(bm):
    ring_tube(bm, [(1.02, 0.18, 0.13, 0.015), (0.92, 0.2, 0.15, 0.02), (0.76, 0.235, 0.18, 0.025),
                   (0.64, 0.255, 0.2, 0.03)], segments=28)
    # open front: delete a thin slit of faces facing -Y below the waist, so the legs can stride
    slit = [f for f in bm.faces if f.calc_center_median().y < -0.16 and f.calc_center_median().z < 0.8
            and abs(f.calc_center_median().x) < 0.03]
    bmesh.ops.delete(bm, geom=slit, context="FACES")
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.012)


def belt(bm):
    ring_tube(bm, [(1.005, 0.185, 0.14, 0.015), (1.055, 0.185, 0.14, 0.015)], segments=28)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.006)
    for x, y in ((-0.11, -0.115), (0.11, -0.115), (0.19, 0.0)):  # ammunition pouches
        m = Matrix.Translation((x, y, 0.995)) @ Matrix.Rotation(math.atan2(x, -y), 4, "Z")
        bmesh.ops.create_cube(bm, size=1.0, matrix=m @ Matrix.Diagonal((0.075, 0.035, 0.09, 1)))
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((0, -0.142, 1.03)) @ Matrix.Diagonal((0.05, 0.012, 0.045, 1)))


def cross_strap(bm):
    """From the right shoulder across the chest to the left hip, and back down the spine."""
    pts = [(-0.13, -0.11, 1.45), (-0.03, -0.155, 1.3), (0.08, -0.16, 1.14), (0.16, -0.12, 1.04),
           (0.18, 0.06, 1.04), (0.07, 0.15, 1.2), (-0.06, 0.14, 1.36), (-0.13, 0.04, 1.46)]
    w = 0.025
    prev = None
    verts = []
    for i, p in enumerate(pts + [pts[0]]):
        p = Vector(p)
        q = Vector(pts[(i + 1) % len(pts)]) - Vector(pts[i - 1])
        side = q.cross(Vector((p.x, p.y, 0)).normalized()).normalized() * w
        a, b = bm.verts.new(p - side), bm.verts.new(p + side)
        if prev:
            bm.faces.new((prev[0], prev[1], b, a))
        prev = (a, b)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)


def _wrist_cuff(bm, wrist, sx):
    """Gauntlet cuff around the T-posed forearm (arm along X), just above the wrist."""
    seg = 16
    rings = []
    for dx, r in ((-0.07, 0.047), (0.0, 0.044)):
        x = wrist.x + sx * dx
        rings.append([bm.verts.new((x, wrist.y + math.cos(a) * r, wrist.z + math.sin(a) * r))
                      for a in (2 * math.pi * i / seg for i in range(seg))])
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)


def helmet(bm):
    """A deep steel helmet with a slightly flared rim."""
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=14, radius=1.0)
    for v in list(bm.verts):
        if v.co.z < -0.12:
            bm.verts.remove(v)
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        flare = 1.0 + 0.15 * max(0.0, 0.25 - v.co.z)  # the skirt flares a little at the rim
        v.co = Vector((v.co.x * 0.122 * flare, v.co.y * 0.137 * flare, v.co.z * 0.112))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.006)
    for v in bm.verts:  # rim at the brow, crown just clear of the head
        v.co += Vector((0, 0.008, 1.70))
    for f in bm.faces:
        f.smooth = True


def carbine(bm, mats_index):
    """M49 machine carbine, X = muzzle: tubular receiver, perforated shroud, side magazine well, wooden stock."""
    def cyl(r, length, at, axis="X", seg=16, mat=0):
        m = Matrix.Translation(at) @ (Matrix.Rotation(math.radians(90), 4, "Y") if axis == "X" else Matrix())
        res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=length, matrix=m)
        for v in res["verts"]:
            for f in v.link_faces:
                f.material_index = mat
    def box(size, at, rot=0.0, mat=0):
        m = Matrix.Translation(at) @ Matrix.Rotation(math.radians(rot), 4, "Y") @ Matrix.Diagonal((*size, 1))
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        for v in res["verts"]:
            for f in v.link_faces:
                f.material_index = mat
    g, w = mats_index["gun"], mats_index["wood"]
    cyl(0.021, 0.30, (0.02, 0, 0.0), mat=g)             # receiver tube
    cyl(0.017, 0.20, (0.27, 0, -0.002), mat=g)          # barrel shroud
    cyl(0.007, 0.06, (0.40, 0, -0.002), mat=g)          # muzzle
    box((0.012, 0.012, 0.02), (0.36, 0, 0.022), mat=g)  # front sight
    box((0.03, 0.2, 0.03), (0.06, 0.13, -0.002), mat=g)  # magazine, out to the left side
    box((0.05, 0.034, 0.1), (-0.06, 0, -0.06), rot=-18, mat=w)  # pistol grip
    box((0.05, 0.006, 0.04), (-0.015, 0, -0.035), mat=g)        # trigger guard
    box((0.26, 0.036, 0.05), (-0.25, 0, -0.035), rot=-8, mat=w)  # stock
    box((0.02, 0.04, 0.11), (-0.385, 0, -0.06), rot=-8, mat=w)  # butt


def gas_mask(rig):
    """The Poly Haven gas mask without its hose and canister, turned to face forward and fitted to the head."""
    objs = bc.import_gltf(os.path.join(PH, "Models", "old_gas_mask", "old_gas_mask_1k.gltf"))
    mask = next(o for o in objs if o.type == "MESH")
    bm = bmesh.new()
    bm.from_mesh(mask.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if (mask.matrix_world @ v.co).z < -0.17], context="VERTS")
    bm.to_mesh(mask.data)
    bm.free()
    # native: front -Z, forehead +Y  ->  world: front -Y, forehead +Z
    turn = Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    mask.matrix_world = Matrix.Translation((0, -0.13, 1.64)) @ Matrix.Diagonal((0.8, 0.8, 0.8, 1)) @ turn @ mask.matrix_world
    vg = mask.vertex_groups.new(name="DEF-head")
    vg.add(range(len(mask.data.vertices)), 1.0, "REPLACE")
    return mask


def build():
    bc.reset()
    rig, body = bc.load_mannequin(UAL)
    bc.clear_action(rig)
    m = materials()
    dress_body(body, m)

    skirt = add_part("coat_skirt", coat_skirt, m["wool"], weights_from=body)
    belt_o = add_part("belt", belt, m["leather"], weights_from=body)
    strap = add_part("strap", cross_strap, m["leather"], weights_from=body)
    helm = add_part("helmet", helmet, m["steel"], bone="DEF-head")
    cuffs = []
    for sx in (-1, 1):
        side = "L" if sx > 0 else "R"
        shin = bc.bone_world(rig, f"DEF-shin.{side}")
        foot = bc.bone_world(rig, f"DEF-foot.{side}")
        c = shin + (foot - shin) * ((shin.z - 0.36) / max(shin.z - foot.z, 1e-3))
        cuffs.append(add_part(f"boot_top_{side}", lambda bm, c=c: ring_tube(bm, [(c.z - 0.03, 0.062, 0.066, c.y), (c.z + 0.012, 0.064, 0.068, c.y)]),
                              m["leather"], bone=f"DEF-shin.{side}"))
        for v in cuffs[-1].data.vertices:
            v.co.x += c.x
        wrist = bc.bone_world(rig, f"DEF-hand.{side}")
        cuffs.append(add_part(f"glove_cuff_{side}", lambda bm, w=wrist, sx=sx: _wrist_cuff(bm, w, sx), m["leather"],
                              bone=f"DEF-forearm.{side}"))
    mask = gas_mask(rig)

    # the carbine sits in the right hand of the aim pose, then rides the hand bone in every clip
    bc.set_action(rig, "Pistol_Aim_Neutral", 2)
    hand = rig.matrix_world @ rig.pose.bones["DEF-hand.R"].matrix
    rest_hand = rig.matrix_world @ rig.data.bones["DEF-hand.R"].matrix_local
    palm = hand @ Vector((-0.02, 0.06, 0.0))
    aim_dir = (hand.to_3x3() @ Vector((0, 0, -1))).normalized()
    aim = Vector((aim_dir.x, aim_dir.y, 0)).normalized()
    side = aim.cross(Vector((0, 0, 1))).normalized()
    gun_in_pose = Matrix.Translation(palm) @ Matrix((aim, -side, Vector((0, 0, 1)))).transposed().to_4x4() @ \
        Matrix.Translation((0.06, 0, 0.05))
    # parts are built in rest space: carry the pose placement back through the hand's pose -> rest transform
    to_rest = rest_hand @ hand.inverted()
    gun = add_part("carbine", lambda bm: carbine(bm, {"gun": 0, "wood": 1}), m["gun"], bone="DEF-hand.R")
    gun.data.materials.append(m["wood"])
    gun.matrix_world = to_rest @ gun_in_pose
    muzzle_rest = to_rest @ gun_in_pose @ Vector((0.43, 0, -0.002))
    bc.clear_action(rig)

    parts = [body, skirt, belt_o, strap, helm, mask, gun] + cuffs
    for p in parts:
        if p is not body:
            bpy.context.view_layer.objects.active = p
            p.select_set(True)
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            p.select_set(False)
    # join into one skinned mesh
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    body.name = "Soldier"
    if not any(mod.type == "ARMATURE" for mod in body.modifiers):
        body.modifiers.new("rig", "ARMATURE").object = rig

    muzzle = bpy.data.objects.new("Muzzle", None)
    bpy.context.scene.collection.objects.link(muzzle)
    muzzle.parent = rig
    muzzle.parent_type = "BONE"
    muzzle.parent_bone = "DEF-hand.R"
    muzzle.matrix_world = Matrix.Translation(muzzle_rest)
    return rig, body, muzzle


def previews(rig):
    if not PREVIEW:
        return
    os.makedirs(PREVIEW, exist_ok=True)
    for name, action, frame, eye, look in (
            ("front", "Pistol_Aim_Neutral", 2, (-1.6, -2.6, 1.5), (0, 0, 1.15)),
            ("walk", "Walk_Loop", 8, (2.2, -2.2, 1.3), (0, 0, 1.0)),
            ("face", "Pistol_Idle_Loop", 4, (-0.5, -0.9, 1.75), (0, 0, 1.62)),
            ("profile", "Idle_Loop", 4, (-1.0, -0.05, 1.68), (0, -0.05, 1.62))):
        bc.set_action(rig, action, frame)
        cam = Matrix.Translation(eye) @ bc.look_rotation(Vector(look) - Vector(eye), Vector((0, 0, 1)))
        bc.preview(os.path.join(PREVIEW, f"soldier_{name}.png"), cam, lens=40 if name != "face" else 55, size=(640, 720))


def export(rig, body, muzzle):
    keep = set(ACTIONS)
    for a in list(bpy.data.actions):
        if a.name not in keep:
            bpy.data.actions.remove(a)
    bc.clear_action(rig)
    bpy.ops.object.select_all(action="DESELECT")
    for o in (rig, body, muzzle):
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "ash_legion_soldier.fbx"), use_selection=True,
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             object_types={"ARMATURE", "MESH", "EMPTY"}, add_leaf_bones=False,
                             use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, path_mode="COPY", embed_textures=False,
                             mesh_smooth_type="FACE")
    print(f"soldier: {len(body.data.polygons)} faces, {len(bpy.data.actions)} clips")


rig, body, muzzle = build()
previews(rig)
export(rig, body, muzzle)
