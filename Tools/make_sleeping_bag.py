import bpy
import math
import os
import random

OUT_DIR = r"D:\MonBazouCoop\Dist\ModFiles\BepInEx\plugins\MonBazouCoop_Assets"
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_obj(obj_list, filename):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obj_list:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obj_list[0]
    bpy.ops.wm.obj_export(
        filepath=os.path.join(OUT_DIR, filename),
        export_selected_objects=True,
        export_uv=True,
        export_normals=True,
        export_materials=False,
        forward_axis='Z',
        up_axis='Y'
    )


def make_sleeping_bag():
    clear_scene()

    # Основной матрас/мешок (разложенный на земле: 0.90 x 0.14 x 2.05)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.07))
    bag = bpy.context.active_object
    bag.scale = (0.88, 2.02, 0.14)
    bpy.ops.object.transform_apply(scale=True)

    # Подушка у изголовья
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, -0.78, 0.16))
    pillow = bpy.context.active_object
    pillow.scale = (0.64, 0.34, 0.11)
    bpy.ops.object.transform_apply(scale=True)

    # Отворот одеяла сверху
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0.15, 0.15))
    flap = bpy.context.active_object
    flap.scale = (0.84, 1.45, 0.04)
    bpy.ops.object.transform_apply(scale=True)

    bpy.ops.object.select_all(action='DESELECT')
    for o in (bag, pillow, flap):
        o.select_set(True)
    bpy.context.view_layer.objects.active = bag
    bpy.ops.object.join()

    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=66.0, island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    export_obj([bag], "sleeping_bag.obj")

    # Текстура туристического спального мешка (оливково-зелёная ткань + оранжевая подкладка)
    w, h = 256, 256
    img = bpy.data.images.new("sleeping_bag", width=w, height=h, alpha=False)
    px = [0.0] * (w * h * 4)
    rng = random.Random(42)
    for y in range(h):
        for x in range(w):
            n = (rng.random() - 0.5) * 0.04
            # Простёжка ромбами/полосами
            seam = (x % 32 == 0) or (y % 32 == 0)
            b = -0.06 if seam else 0.0
            if y > 180:
                # Тёплая оранжевая зона / подушка
                r, g, bl = 0.78 + n + b, 0.42 + n + b, 0.16 + n + b
            else:
                r, g, bl = 0.18 + n + b, 0.36 + n + b, 0.22 + n + b
            idx = (y * w + x) * 4
            px[idx] = max(0, min(1, r))
            px[idx + 1] = max(0, min(1, g))
            px[idx + 2] = max(0, min(1, bl))
            px[idx + 3] = 1.0
    img.pixels = px
    img.filepath_raw = os.path.join(OUT_DIR, "sleeping_bag.png")
    img.file_format = 'PNG'
    img.save()
    print("SLEEPING_BAG_EXPORTED")


if __name__ == "__main__":
    make_sleeping_bag()
