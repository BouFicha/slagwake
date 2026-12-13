"""Shared Blender helpers for Slagwake: palette, materials, primitives, render setup.

Run scripts with: blender -b --python <script> -- <out_dir>
"""
import math
import random

import bpy

# Palette from docs/PLAN.md (sRGB hex).
PALETTE = {
    "gunmetal": "1B1E23",
    "soot": "2C2F36",
    "steel": "6B7280",
    "molten": "FF6A1A",
    "ember": "FFB238",
    "cyan": "35E0F0",
}


def srgb(hex_str, a=1.0):
    """Hex sRGB -> linear RGBA, which is what Blender colour sockets expect."""
    out = []
    for i in (0, 2, 4):
        c = int(hex_str[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (*out, a)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    random.seed(7)


# ---------- materials ----------

def _mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m, None
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m, m.node_tree


def mat_metal(name, hex_col, metallic=0.85, rough=(0.3, 0.65), scale=6.0, plates=0.0):
    """Worn metal: noise drives roughness and slight colour variation. plates>0 adds plate seams."""
    m, t = _mat(name)
    if t is None:
        return m
    n = t.nodes
    bsdf = n["Principled BSDF"]
    bsdf.inputs["Metallic"].default_value = metallic
    coord = n.new("ShaderNodeTexCoord")
    noise = n.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = scale
    noise.inputs["Detail"].default_value = 8
    t.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    rr = n.new("ShaderNodeMapRange")
    rr.inputs["To Min"].default_value, rr.inputs["To Max"].default_value = rough
    t.links.new(noise.outputs["Fac"], rr.inputs["Value"])
    t.links.new(rr.outputs["Result"], bsdf.inputs["Roughness"])
    base = srgb(hex_col)
    dark = tuple(c * 0.55 for c in base[:3]) + (1,)
    ramp = n.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = dark
    ramp.color_ramp.elements[1].color = base
    t.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    col_out = ramp.outputs["Color"]
    if plates > 0:
        brick = n.new("ShaderNodeTexBrick")
        brick.inputs["Scale"].default_value = plates
        brick.inputs["Mortar Size"].default_value = 0.012
        brick.offset = 0.0
        brick.inputs["Color1"].default_value = (1, 1, 1, 1)
        brick.inputs["Color2"].default_value = (0.85, 0.85, 0.85, 1)
        brick.inputs["Mortar"].default_value = (0.05, 0.05, 0.05, 1)
        t.links.new(coord.outputs["Object"], brick.inputs["Vector"])
        mix = n.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        t.links.new(col_out, mix.inputs["A"])
        t.links.new(brick.outputs["Color"], mix.inputs["B"])
        col_out = mix.outputs["Result"]
        bump = n.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.7
        t.links.new(brick.outputs["Fac"], bump.inputs["Height"])
        t.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    t.links.new(col_out, bsdf.inputs["Base Color"])
    return m


def mat_emit(name, hex_col, strength):
    m, t = _mat(name)
    if t is None:
        return m
    n = t.nodes
    n.remove(n["Principled BSDF"])
    e = n.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = srgb(hex_col)
    e.inputs["Strength"].default_value = strength
    t.links.new(e.outputs["Emission"], n["Material Output"].inputs["Surface"])
    return m


def mat_molten(name="SW_Molten", strength=14.0):
    """Molten metal: crusted dark patches over ember-to-molten glow."""
    m, t = _mat(name)
    if t is None:
        return m
    n = t.nodes
    n.remove(n["Principled BSDF"])
    coord = n.new("ShaderNodeTexCoord")
    noise = n.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.6
    noise.inputs["Detail"].default_value = 10
    noise.inputs["Distortion"].default_value = 1.2
    t.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    ramp = n.new("ShaderNodeValToRGB")
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.38, (0.02, 0.008, 0.004, 1)
    els[1].position, els[1].color = 0.62, srgb(PALETTE["ember"])
    mid = els.new(0.5)
    mid.color = srgb(PALETTE["molten"])
    t.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    e = n.new("ShaderNodeEmission")
    e.inputs["Strength"].default_value = strength
    t.links.new(ramp.outputs["Color"], e.inputs["Color"])
    t.links.new(e.outputs["Emission"], n["Material Output"].inputs["Surface"])
    return m


# ---------- primitives ----------

def box(name, loc, size, mat, bevel=0.03, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    bpy.ops.object.transform_apply(scale=True)
    if bevel:
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width, b.segments, b.limit_method = bevel, 2, "ANGLE"
    o.data.materials.append(mat)
    return o


def cyl(name, loc, r, depth, mat, rot=(0, 0, 0), verts=32, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    if bevel:
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width, b.segments, b.limit_method = bevel, 2, "ANGLE"
    bpy.ops.object.shade_smooth_by_angle()
    o.data.materials.append(mat)
    return o


def torus(name, loc, R, r, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, location=loc, rotation=rot,
                                     major_segments=48, minor_segments=12)
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.shade_smooth()
    o.data.materials.append(mat)
    return o


def sphere(name, loc, r, mat, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=32, ring_count=16)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    bpy.ops.object.shade_smooth()
    o.data.materials.append(mat)
    return o


def point_light(loc, hex_col, energy, radius=0.3):
    d = bpy.data.lights.new("L", "POINT")
    d.color = srgb(hex_col)[:3]
    d.energy = energy
    d.shadow_soft_size = radius
    o = bpy.data.objects.new("L", d)
    o.location = loc
    bpy.context.collection.objects.link(o)
    return o


def look_at(obj, target):
    from mathutils import Vector
    d = Vector(target) - obj.location
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


# ---------- render ----------

def setup_render(res=(1920, 1080), samples=64, fog=0.012, world_hex="0B0E14", world_strength=0.25):
    s = bpy.context.scene
    s.render.engine = "BLENDER_EEVEE"
    s.render.resolution_x, s.render.resolution_y = res
    s.eevee.taa_render_samples = samples
    s.eevee.use_raytracing = True
    s.eevee.use_shadows = True
    s.eevee.shadow_pool_size = "1024"  # full-res frames overflow the default pool
    s.eevee.shadow_resolution_scale = 0.5
    s.eevee.volumetric_tile_size = "4"
    s.eevee.volumetric_end = 80
    s.eevee.use_volumetric_shadows = True
    s.view_settings.view_transform = "AgX"
    s.view_settings.exposure = 0.0

    w = bpy.data.worlds.new("SW_World")
    s.world = w
    w.use_nodes = True
    t = w.node_tree
    t.nodes["Background"].inputs["Color"].default_value = srgb(world_hex)
    t.nodes["Background"].inputs["Strength"].default_value = world_strength
    if fog:
        vol = t.nodes.new("ShaderNodeVolumePrincipled")
        vol.inputs["Density"].default_value = fog
        vol.inputs["Color"].default_value = (0.8, 0.8, 0.85, 1)
        vol.inputs["Anisotropy"].default_value = 0.4
        t.links.new(vol.outputs["Volume"], t.nodes["World Output"].inputs["Volume"])

    # Compositor: soft bloom plus a mild vignette-free glare, game-like.
    tree = bpy.data.node_groups.new("SW_Comp", "CompositorNodeTree")
    s.compositing_node_group = tree
    rl = tree.nodes.new("CompositorNodeRLayers")
    glare = tree.nodes.new("CompositorNodeGlare")
    glare.inputs["Type"].default_value = "Bloom"
    glare.inputs["Threshold"].default_value = 1.0
    glare.inputs["Strength"].default_value = 0.35
    glare.inputs["Size"].default_value = 0.6
    out = tree.nodes.new("NodeGroupOutput")
    tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
    tree.links.new(glare.outputs["Image"], out.inputs[0])
    s.render.use_compositing = True


def render(path):
    s = bpy.context.scene
    s.render.filepath = path
    s.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)


def deg(*a):
    return tuple(math.radians(x) for x in a)
