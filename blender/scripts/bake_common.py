"""Shared helpers for the bake scripts (tools/bake_assets.py runs them headless in Blender 5.3).

Conventions: Blender is Z up with characters facing -Y. glTF export turns that into Y up, +Z forward,
which glTFast and our Unity builders read. Metres everywhere.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

UAL_GLB = "Animation Library[Standard]/Godot/AnimationLibrary_Godot_Standard.glb"


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_gltf(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def load_mannequin(ual_dir):
    """The Quaternius mannequin and its rig, with every UAL action. Returns (rig, body)."""
    objs = import_gltf(os.path.join(ual_dir, UAL_GLB))
    for o in objs:
        if o.name.startswith("Icosphere"):
            bpy.data.objects.remove(o)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("Mannequin"))
    if rig.animation_data is None:
        rig.animation_data_create()
    return rig, body


def set_action(rig, name, frame_offset=0):
    act = bpy.data.actions[name]
    rig.animation_data.action = act
    if act.slots:
        rig.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_set(int(act.frame_range[0]) + frame_offset)


def clear_action(rig):
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def bone_world(rig, name, tail=False):
    pb = rig.pose.bones[name]
    return rig.matrix_world @ (pb.tail if tail else pb.head)


# ---------------------------------------------------------------- textures and materials

def tinted_texture(src, dst, tint, contrast=1.0, gray=True):
    """Multiply an sRGB image by a colour (sRGB 0..1) and save it: glTF can't carry node maths.
    gray drops the source's own hue first, so the tint alone sets the colour."""
    img = bpy.data.images.load(src, check_existing=False)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    rgb = px[..., :3]
    if gray:
        lum = rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
        rgb = np.repeat((lum / max(float(lum.mean()), 1e-4) * 0.5)[..., None], 3, axis=2)
    if contrast != 1.0:
        mean = rgb.mean(axis=(0, 1), keepdims=True)
        rgb = np.clip((rgb - mean) * contrast + mean, 0, 1)
    rgb = rgb * np.array(tint, dtype=np.float32)
    px[..., :3] = rgb
    out = bpy.data.images.new(os.path.basename(dst), w, h, alpha=False)
    out.pixels = px.ravel()
    out.filepath_raw = dst
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(img)
    return out


def find(folder, key):
    return os.path.join(folder, next(f for f in os.listdir(folder) if key in f))


def pbr_material(name, base_img, normal_path=None, roughness=0.8, metallic=0.0, normal_strength=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    tex = t.nodes.new("ShaderNodeTexImage")
    tex.image = base_img
    t.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if normal_path:
        ntex = t.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(normal_path, check_existing=True)
        ntex.image.colorspace_settings.name = "Non-Color"
        nmap = t.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = normal_strength
        t.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        t.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return m


def flat_material(name, rgb, roughness=0.7, metallic=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(rgb), 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return m


def srgb_to_linear(rgb):
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb)


# ---------------------------------------------------------------- mesh helpers

def baked_copy(obj, name):
    """A new mesh object with obj's modifiers (the posed armature) applied, in world space."""
    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=deps)
    me.transform(obj.matrix_world)
    out = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(out)
    return out


def dominant_group(obj):
    """Vertex index -> name of the vertex group with the highest weight."""
    names = {g.index: g.name for g in obj.vertex_groups}
    out = []
    for v in obj.data.vertices:
        best = max(v.groups, key=lambda g: g.weight, default=None)
        out.append(names[best.group] if best else "")
    return out


def look_rotation(forward, up):
    """Rotation whose -Z looks along forward (Blender camera convention)."""
    f = Vector(forward).normalized()
    r = f.cross(Vector(up)).normalized()
    u = r.cross(f)
    return Matrix((r, u, -f)).transposed().to_4x4()


# ---------------------------------------------------------------- export and preview

def export_glb(objs, path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True,
                              export_apply=True, export_extras=False, export_cameras=False, export_lights=False)


def preview(path, cam_matrix, lens=24, size=(960, 540), world=(0.35, 0.37, 0.4)):
    """Render a quick EEVEE still from a camera at cam_matrix (for checking a bake by eye)."""
    sc = bpy.context.scene
    cam = bpy.data.objects.get("PreviewCam")
    if cam is None:
        cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
        sc.collection.objects.link(cam)
        sun = bpy.data.objects.new("PreviewSun", bpy.data.lights.new("PreviewSun", "SUN"))
        sun.data.energy = 3.5
        sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
        sc.collection.objects.link(sun)
        w = bpy.data.worlds.new("PreviewWorld")
        sc.world = w
        w.use_nodes = True
        bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
        bg.inputs[0].default_value = (*world, 1)
        bg.inputs[1].default_value = 1.0
    cam.matrix_world = cam_matrix
    cam.data.lens = lens
    cam.data.clip_start = 0.01
    sc.camera = cam
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
