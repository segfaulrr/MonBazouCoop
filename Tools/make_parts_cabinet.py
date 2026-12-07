import bpy
import bmesh
import math
import os
import random

out_dir = r"D:\MonBazouCoop\Dist\ModFiles\BepInEx\plugins\MonBazouCoop_Assets"
os.makedirs(out_dir, exist_ok=True)
obj_path = os.path.join(out_dir, "parts_cabinet.obj")
tex_path = os.path.join(out_dir, "parts_cabinet.png")

bpy.ops.wm.read_factory_settings(use_empty=True)

# Create procedural garage cabinet texture (red steel, dark frame, wood top, pegboard)
W, H = 512, 512
img = bpy.data.images.new("PartsCabinetTex", width=W, height=H)
pixels = [0.0] * (W * H * 4)

random.seed(42)
for y in range(H):
    for x in range(W):
        u = x / W
        v = y / H
        idx = (y * W + x) * 4
        noise = (random.random() - 0.5) * 0.04
        # 4 quadrants in UV:
        # Bottom-left (u<0.5, v<0.5): Fleetari-style mechanic red steel
        # Bottom-right (u>=0.5, v<0.5): Dark charcoal powder-coated steel
        # Top-left (u<0.5, v>=0.5): Warm oiled workshop wood
        # Top-right (u>=0.5, v>=0.5): Pegboard grey with dots
        if u < 0.5 and v < 0.5:
            r, g, b = 0.62 + noise, 0.11 + noise * 0.5, 0.09 + noise * 0.5
        elif u >= 0.5 and v < 0.5:
            r, g, b = 0.14 + noise, 0.15 + noise, 0.17 + noise
        elif u < 0.5 and v >= 0.5:
            grain = math.sin(u * 90.0 + math.sin(v * 20.0) * 1.5) * 0.03
            r, g, b = 0.48 + grain + noise, 0.31 + grain * 0.7 + noise, 0.16 + grain * 0.4 + noise
        else:
            gx = (x % 16) - 8
            gy = (y % 16) - 8
            hole = (gx * gx + gy * gy) < 6
            if hole:
                r, g, b = 0.06, 0.06, 0.07
            else:
                r, g, b = 0.24 + noise, 0.26 + noise, 0.28 + noise

        pixels[idx] = max(0.0, min(1.0, r))
        pixels[idx + 1] = max(0.0, min(1.0, g))
        pixels[idx + 2] = max(0.0, min(1.0, b))
        pixels[idx + 3] = 1.0

img.pixels = pixels
img.filepath_raw = tex_path
img.file_format = 'PNG'
img.save()

mesh = bpy.data.meshes.new("PartsCabinetMesh")
obj = bpy.data.objects.new("PartsCabinet", mesh)
bpy.context.collection.objects.link(obj)
bm = bmesh.new()
uv_layer = bm.loops.layers.uv.new("UVMap")


def add_box(cx, cy, cz, sx, sy, sz, uv_quad):
    # uv_quad: (u0, v0, u1, v1)
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    for v in verts:
        v.co.x = v.co.x * sx + cx
        v.co.y = v.co.y * sz + cz  # Blender Y -> depth
        v.co.z = v.co.z * sy + cy  # Blender Z -> height

    u0, v0, u1, v1 = uv_quad
    uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    vert_set = set(verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            for i, loop in enumerate(f.loops):
                loop[uv_layer].uv = uvs[i % 4]


RED = (0.05, 0.05, 0.45, 0.45)
DARK = (0.55, 0.05, 0.95, 0.45)
WOOD = (0.05, 0.55, 0.45, 0.95)
PEG = (0.55, 0.55, 0.95, 0.95)

# Cabinet dimensions: width=2.8m (X), depth=0.84m (Z), height=1.62m (Y)
W_CAB = 2.80
D_CAB = 0.84

# 4 heavy-duty corner posts + 2 middle uprights
for px in [-1.36, -0.02, 1.36]:
    for pz in [-0.39, 0.39]:
        add_box(px, 0.81, pz, 0.07, 1.62, 0.07, DARK)

# 4 rubber feet
for px in [-1.36, 1.36]:
    for pz in [-0.39, 0.39]:
        add_box(px, 0.02, pz, 0.11, 0.04, 0.11, DARK)

# Bottom plinth + 3 main shelves (at y=0.14, y=0.58, y=1.02) + top wood workbench (y=1.42)
add_box(0.0, 0.14, 0.0, W_CAB - 0.06, 0.05, D_CAB - 0.04, RED)
add_box(0.0, 0.58, 0.0, W_CAB - 0.06, 0.04, D_CAB - 0.04, WOOD)
add_box(0.0, 1.02, 0.0, W_CAB - 0.06, 0.04, D_CAB - 0.04, WOOD)
add_box(0.0, 1.44, 0.0, W_CAB, 0.05, D_CAB, RED)

# Side panels (left/right)
add_box(-1.38, 0.79, 0.0, 0.03, 1.30, D_CAB - 0.06, RED)
add_box(1.38, 0.79, 0.0, 0.03, 1.30, D_CAB - 0.06, RED)

# Back pegboard wall
add_box(0.0, 0.96, -0.40, W_CAB - 0.06, 1.64, 0.03, PEG)

# Front lip rails on shelves so parts look tucked in neatly
for sy in [0.18, 0.61, 1.05]:
    add_box(0.0, sy, 0.40, W_CAB - 0.08, 0.04, 0.025, DARK)

# Top sign header bar (Fleetari-style red header)
add_box(0.0, 1.72, -0.35, W_CAB, 0.18, 0.14, RED)

# Chrome/metal handles on sides
add_box(-1.42, 1.10, 0.0, 0.04, 0.04, 0.42, DARK)
add_box(1.42, 1.10, 0.0, 0.04, 0.04, 0.42, DARK)

bm.normal_update()
bm.to_mesh(mesh)
bm.free()

# Export OBJ (Y-up for Unity: forward_axis='NEGATIVE_Z', up_axis='Y')
bpy.ops.object.select_all(action='SELECT')
bpy.ops.wm.obj_export(
    filepath=obj_path,
    export_selected_objects=True,
    export_uv=True,
    export_normals=True,
    export_materials=False,
    forward_axis='NEGATIVE_Z',
    up_axis='Y'
)
print("Exported:", obj_path, tex_path)
