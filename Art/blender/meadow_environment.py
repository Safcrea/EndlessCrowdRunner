"""Build the seamless meadow tiles, layered horizon and clouds in background Blender.

blender --background --factory-startup --python-exit-code 1 --python Art/blender/meadow_environment.py
"""
import math
from pathlib import Path
from random import Random

import bpy
from mathutils import Vector

PROJECT = Path(__file__).resolve().parents[2]
MODELS = PROJECT / "Assets/Game/Resources/EndlessCrowd/Models"
TILE_LENGTH = 40
TILE_COUNT = 12
PERIOD = TILE_LENGTH * TILE_COUNT
WIDTHS = (14, 17, 21, 26, 32, 40, 50, 62, 76)
COLUMNS = [-x for x in reversed(WIDTHS)] + list(range(-12, 13)) + list(WIDTHS)


def make_material(name, rgb):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    return mat


def make_mesh(collection, name, vertices, faces, material):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    data.materials.append(material)
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    return obj


def grade(x, z, mounds):
    # Integer frequency per course loop keeps both ends of the meadow seamless.
    a = math.tau * (z % PERIOD) / PERIOD
    y = 0.63 * math.sin(9 * a) + 0.34 * math.sin(16 * a + 0.18 * x + 0.25)
    y += 0.17 * math.sin(23 * a - 0.21 * x)
    # Compact raised mounds fade smoothly into the surrounding grade.
    for cx, cz, w, length, height in mounds:
        dz = (z - cz + PERIOD / 2) % PERIOD - PERIOD / 2
        r2 = ((x - cx) / w) ** 2 + (dz / length) ** 2
        if r2 < 1:
            y += height * (1 - r2) ** 3
    shoulder = min(1, max(0, (abs(x) - 7) / 16))
    shoulder = shoulder * shoulder * (3 - 2 * shoulder)
    y += shoulder * (2.5 + 0.95 * math.sin(6 * a + x * 0.16) + 0.4 * math.cos(11 * a - x * 0.115))
    return y + max(0, abs(x) - 28) * (0.065 + 0.035 * math.cos(4 * a + x * 0.16))


def terrain(collection, material):
    rng = Random(65)
    mounds = [(rng.uniform(-7, 7), 7 * i + rng.uniform(-1.8, 1.8), rng.uniform(2.5, 4.5),
               rng.uniform(4.0, 7.0), rng.uniform(0.16, 0.44)) for i in range(PERIOD // 7)]
    stride = len(COLUMNS)
    names = []
    for slot in range(TILE_COUNT):
        start = slot * TILE_LENGTH
        vertices = [(x, row, grade(x, start + row, mounds))
                    for row in range(TILE_LENGTH + 1) for x in COLUMNS]
        faces = []
        for row in range(TILE_LENGTH):
            for col in range(stride - 1):
                a = row * stride + col
                d = a + stride + 1
                faces.extend(((a, d, a + stride), (a, a + 1, d)))
        obj = make_mesh(collection, f"Meadow_{slot:02d}", vertices, faces, material)
        obj.location.y = start
        names.append(obj.name)
        uv = obj.data.uv_layers.new(name="MeadowUV")
        for loop in obj.data.loops:
            vertex = obj.data.vertices[loop.vertex_index].co
            uv.data[loop.index].uv = (vertex.x / TILE_LENGTH, vertex.y / TILE_LENGTH)

        normals = []
        for x, y, _ in vertices:
            z = start + y
            step = 0.35
            dx = grade(x - step, z, mounds) - grade(x + step, z, mounds)
            dz = grade(x, z + step, mounds) - grade(x, z - step, mounds)
            normals.append(Vector((dx, -dz, 2 * step)).normalized())
        for poly in obj.data.polygons:
            poly.use_smooth = True
        obj.data.normals_split_custom_set_from_vertices(normals)
    return names


def ridge(collection, name, distance, base, lift, seed, material):
    rng = Random(seed)
    vertices = []
    for index in range(81):
        x = 13.0 * index - 520
        height = base + lift * (0.5 + 0.25 * math.sin(x * 0.044 + seed)
                                + 0.23 * math.cos(x * 0.025 + seed)) + rng.uniform(-0.7, 0.7)
        y = distance + 5 * math.sin(x * 0.052)
        vertices.extend(((x, y, -12), (x, y, height)))
    faces = []
    for a in range(0, len(vertices) - 2, 2):
        faces.extend(((a, a + 2, a + 1), (a + 1, a + 2, a + 3)))
    return make_mesh(collection, name, vertices, faces, material)


def clouds(collection, material):
    vertices = []
    faces = []
    profile = [(-1.0, 0.0), (-0.73, 0.06), (-0.51, 0.23), (-0.29, 0.22),
               (-0.11, 0.43), (0.13, 0.48), (0.38, 0.25), (0.57, 0.18),
               (0.82, 0.06), (1.0, 0), (0.68, -0.09), (0.22, -0.13),
               (-0.29, -0.12), (-0.64, -0.08)]
    placements = [(-83, 37, 34), (-39, 58, 29), (2, 49, 21), (55, 39, 26), (97, 61, 35)]
    for x, height, size in placements:
        start = len(vertices)
        vertices.append((x, 201, height + 0.04 * size))
        vertices.extend((x + px * size, 206, height + pz * size * 0.47) for px, pz in profile)
        for i in range(len(profile)):
            faces.append((start, start + 1 + (i + 1) % len(profile), start + 1 + i))
    return make_mesh(collection, "Clouds", vertices, faces, material)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.name = "Endless Idea Meadow"
    scene.unit_settings.system = "METRIC"
    ground = bpy.data.collections.new("Meadow Modules")
    skyline = bpy.data.collections.new("Horizon")
    scene.collection.children.link(ground)
    scene.collection.children.link(skyline)
    grass = make_material("Meadow", (0.18, 0.41, 0.28))
    names = terrain(ground, grass)
    ridge(skyline, "RidgeNear", 265, 5, 10, 2, make_material("RidgeNear", (0.39, 0.27, 0.52)))
    ridge(skyline, "RidgeMid", 305, 9, 15, 4, make_material("RidgeMid", (0.48, 0.33, 0.59)))
    ridge(skyline, "RidgeFar", 350, 14, 20, 6, make_material("RidgeFar", (0.58, 0.41, 0.65)))
    clouds(skyline, make_material("Cloud", (1, 0.73, 0.65)))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(PROJECT / "Art/EndlessMeadow.blend"))
    bpy.ops.export_scene.fbx(
        filepath=str(MODELS / "MeadowEnvironment.fbx"), object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=False, use_custom_props=False, path_mode="AUTO")
    print(f"Exported {len(names)} meadow modules and {len(skyline.objects)} horizon meshes.")


if __name__ == "__main__":
    main()
