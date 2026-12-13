"""Game-ready conifers: tapered bark trunk plus drooping branch cards with a generated needle texture.

Poly Haven's pines are film assets (8 to 17 million polygons), so we build our own: about 3k triangles each.
Card normals are bent toward the outside of the crown so the tree shades as one soft volume.

    blender -b --factory-startup -P blender/scripts/bake_trees.py -- <bark texture dir> <out dir>

Writes pine_a.glb, pine_b.glb, pine_c.glb (glTF, Y up, metres) and the needle textures (green and snowy).
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
BARK_DIR, OUT = argv[0], argv[1]
os.makedirs(OUT, exist_ok=True)

SPECS = {  # name: height, crown base height, max branch length, seed
    "pine_a": (19.0, 3.2, 3.6, 11),
    "pine_b": (14.0, 2.0, 2.9, 23),
    "pine_c": (7.5, 0.6, 1.9, 37),
}


# ---------------------------------------------------------------- needle texture

def needle_texture(path, snow):
    """A sprig seen from above: a stem with dense needles, alpha cut out. Drawn at 2x and box-filtered."""
    w, h = 256, 512
    s = 2
    W, H = w * s, h * s
    rng = np.random.default_rng(5 if not snow else 6)
    rgba = np.zeros((H, W, 4), np.float32)
    yy, xx = np.mgrid[0:H, 0:W]

    def line(x0, y0, x1, y1, width, col):
        # distance from each pixel to the segment, only inside its bounding box
        xa, xb = int(max(0, min(x0, x1) - width - 2)), int(min(W, max(x0, x1) + width + 2))
        ya, yb = int(max(0, min(y0, y1) - width - 2)), int(min(H, max(y0, y1) + width + 2))
        if xa >= xb or ya >= yb:
            return
        px, py = xx[ya:yb, xa:xb], yy[ya:yb, xa:xb]
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((px - x0) * dx + (py - y0) * dy) / max(dx * dx + dy * dy, 1e-6), 0, 1)
        d = np.hypot(px - (x0 + t * dx), py - (y0 + t * dy))
        a = np.clip(width - d, 0, 1)
        region = rgba[ya:yb, xa:xb]
        for c in range(3):
            region[..., c] = region[..., c] * (1 - a) + col[c] * a
        region[..., 3] = np.maximum(region[..., 3], a)

    cx = W / 2
    # needles first, stem on top
    for i in range(900):
        y = rng.uniform(0.04, 0.97) * H
        taper = 1.0 - 0.55 * (y / H)            # sprig narrows toward its tip (top of the image)
        side = rng.choice([-1, 1])
        ang = math.radians(rng.uniform(28, 62))
        ln = rng.uniform(0.28, 0.46) * W * taper
        x0 = cx + side * rng.uniform(0, 6)
        x1 = x0 + side * math.sin(ang) * ln
        y1 = y - math.cos(ang) * ln * 0.55
        g = rng.uniform(0.75, 1.25)
        col = (0.05 * g, 0.085 * g, 0.035 * g) if rng.random() > 0.12 else (0.09 * g, 0.1 * g, 0.04 * g)
        line(x0, y, x1, y1, rng.uniform(1.6, 2.6), col)
    line(cx, H * 0.99, cx, H * 0.02, 5.0, (0.12, 0.08, 0.05))
    if snow:
        # clumps of snow resting on the upper side of the sprig
        for i in range(260):
            x = cx + rng.normal(0, W * 0.16)
            y = rng.uniform(0.05, 0.95) * H
            r = rng.uniform(5, 16)
            line(x - r * 0.6, y, x + r * 0.6, y + rng.uniform(-3, 3), r * 0.55, (0.86, 0.88, 0.92))
    img = rgba.reshape(h, s, w, s, 4).mean(axis=(1, 3))
    img[..., :3] = np.where(img[..., 3:4] > 1e-4, img[..., :3] / np.maximum(img[..., 3:4], 1e-4), 0.05)
    # bleed colour under transparent pixels so mipmaps don't fringe white
    img[..., :3] = np.where(img[..., 3:4] > 0.02, img[..., :3], np.array([0.05, 0.1, 0.05]))
    from_linear = np.where(img[..., :3] <= 0.0031308, img[..., :3] * 12.92, 1.055 * np.power(img[..., :3], 1 / 2.4) - 0.055)
    out = np.concatenate([from_linear, img[..., 3:4]], axis=2)
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels = np.flipud(out).astype(np.float32).ravel()  # Blender images start at the bottom row
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    return im


# ---------------------------------------------------------------- materials

def image(path):
    return bpy.data.images.load(path, check_existing=True)


def bark_material():
    m = bpy.data.materials.new("pine_bark")
    m.use_nodes = True
    t = m.node_tree
    bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    files = os.listdir(BARK_DIR)
    diff = next(f for f in files if "_diff_" in f)
    nor = next(f for f in files if "_nor_gl_" in f)
    tex = t.nodes.new("ShaderNodeTexImage")
    tex.image = image(os.path.join(BARK_DIR, diff))
    t.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    ntex = t.nodes.new("ShaderNodeTexImage")
    ntex.image = image(os.path.join(BARK_DIR, nor))
    ntex.image.colorspace_settings.name = "Non-Color"
    nmap = t.nodes.new("ShaderNodeNormalMap")
    t.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
    t.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return m


def needle_material(img):
    m = bpy.data.materials.new("pine_needles")
    m.use_nodes = True
    t = m.node_tree
    bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    tex = t.nodes.new("ShaderNodeTexImage")
    tex.image = img
    t.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    # Greater Than between texture alpha and BSDF alpha: the glTF exporter writes alphaMode MASK, cutoff 0.5
    gt = t.nodes.new("ShaderNodeMath")
    gt.operation = "GREATER_THAN"
    gt.inputs[1].default_value = 0.5
    t.links.new(tex.outputs["Alpha"], gt.inputs[0])
    t.links.new(gt.outputs[0], bsdf.inputs["Alpha"])
    bsdf.inputs["Roughness"].default_value = 0.85
    m.use_backface_culling = False
    return m


# ---------------------------------------------------------------- geometry

def build_tree(name, height, crown_base, max_len, seed, bark, needles):
    rng = random.Random(seed)
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    mesh.materials.append(bark)
    mesh.materials.append(needles)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    lean = Vector((rng.uniform(-0.02, 0.02), rng.uniform(-0.02, 0.02), 1.0)).normalized()

    def axis(z):  # trunk centre at height z, with a slight lean and wobble
        return Vector((lean.x * z + 0.05 * math.sin(z * 0.7 + seed), lean.y * z + 0.05 * math.cos(z * 0.5 + seed), z))

    # trunk: 10-sided tapered tube, bark UVs tile every 1.6 m
    sides, rings = 10, 12
    r0 = 0.018 * height + 0.08
    verts = []
    for i in range(rings + 1):
        z = height * (i / rings) ** 1.1 * 0.98
        r = r0 * (1 - z / height) ** 0.9 + 0.02
        if i == 0:
            r *= 1.25  # root flare
        c = axis(z)
        verts.append([bm.verts.new(c + Vector((math.cos(a) * r, math.sin(a) * r, 0)))
                      for a in (2 * math.pi * k / sides for k in range(sides))])
    for i in range(rings):
        for k in range(sides):
            k2 = (k + 1) % sides
            f = bm.faces.new((verts[i][k], verts[i][k2], verts[i + 1][k2], verts[i + 1][k]))
            f.material_index = 0
            z0, z1 = verts[i][k].co.z, verts[i + 1][k].co.z
            for loop, (u, v) in zip(f.loops, ((k / sides, z0 / 1.6), ((k + 1) / sides, z0 / 1.6),
                                              ((k + 1) / sides, z1 / 1.6), (k / sides, z1 / 1.6))):
                loop[uv].uv = (u * 2, v)

    # branches: whorls of drooping cards; each card is a strip of 3 segments, 2 crossed strips per branch
    card_faces = []
    z = crown_base
    while z < height - 0.4:
        t = (z - crown_base) / max(height - crown_base, 1e-3)
        length = max_len * (1 - t) ** 0.85 + 0.35
        count = rng.randint(5, 7) if t < 0.85 else 4
        spin = rng.uniform(0, 2 * math.pi)
        for b in range(count):
            a = spin + 2 * math.pi * b / count + rng.uniform(-0.25, 0.25)
            out = Vector((math.cos(a), math.sin(a), 0))
            side = Vector((-out.y, out.x, 0))
            root = axis(z) + out * 0.05
            droop = rng.uniform(0.25, 0.5) * (0.6 + 0.6 * (1 - t))
            ln = length * rng.uniform(0.8, 1.1)
            width = ln * 0.55 + 0.25
            for twist in (0.0, 1.0):
                normal_up = Vector((0, 0, 1)).lerp(side, 0.35 * twist)
                across = side if twist == 0 else (side * 0.55 + Vector((0, 0, 1)) * 0.45).normalized()
                pts = []
                for s in range(4):
                    f = s / 3
                    p = root + out * (ln * f) + Vector((0, 0, -droop * ln * f * f + 0.15 * ln * f * (1 - f)))
                    w = width * (0.35 + 0.65 * math.sin(math.pi * min(0.95, f * 0.9 + 0.1)))
                    pts.append((bm.verts.new(p - across * w / 2), bm.verts.new(p + across * w / 2), f))
                for s in range(3):
                    a0, a1, f0 = pts[s]
                    b0, b1, f1 = pts[s + 1]
                    face = bm.faces.new((a0, a1, b1, b0))
                    face.material_index = 1
                    for loop, (u, v) in zip(face.loops, ((0, f0), (1, f0), (1, f1), (0, f1))):
                        loop[uv].uv = (u, 0.02 + v * 0.96)
                    card_faces.append(face)
        z += rng.uniform(0.38, 0.55) * (0.7 + 0.5 * (1 - t))

    bm.to_mesh(mesh)
    bm.free()

    # Bent normals: cards shade by their direction from the crown axis, plus up, so the crown reads as a volume.
    mesh.shade_smooth()
    normals = [None] * len(mesh.loops)
    poly_of_loop = [None] * len(mesh.loops)
    for p in mesh.polygons:
        for li in p.loop_indices:
            poly_of_loop[li] = p
    for li, loop in enumerate(mesh.loops):
        p = poly_of_loop[li]
        v = mesh.vertices[loop.vertex_index].co
        if p.material_index == 1:
            c = axis(v.z)
            radial = Vector((v.x - c.x, v.y - c.y, 0))
            n = (radial.normalized() * 0.75 + Vector((0, 0, 0.65))).normalized() if radial.length > 1e-4 else Vector((0, 0, 1))
        else:
            n = p.normal if not p.use_smooth else mesh.vertices[loop.vertex_index].normal
        normals[li] = n
    mesh.normals_split_custom_set(normals)
    return obj


def export(obj, path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True,
                              export_apply=True, export_normals=True, export_tangents=False)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    green = needle_texture(os.path.join(OUT, "pine_needles.png"), snow=False)
    needle_texture(os.path.join(OUT, "pine_needles_snow.png"), snow=True)
    bark = bark_material()
    needles = needle_material(green)
    for name, (h, base, ln, seed) in SPECS.items():
        obj = build_tree(name, h, base, ln, seed, bark, needles)
        export(obj, os.path.join(OUT, name + ".glb"))
        print(f"tree {name}: {len(obj.data.polygons)} faces")


main()
