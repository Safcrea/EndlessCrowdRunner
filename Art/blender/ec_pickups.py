"""Build, export and preview the Endless Crowd Runner pickups."""

import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ec_kit


PICKUP_PALETTE = {
    "GoldFace": "F7C23A",
    "GoldRim": "E39A26",
    "GoldShine": "FFE88A",
    "BoltYellow": "FFD23F",
    "BoltOrange": "F28C28",
    "MagnetRed": "E8463C",
    "MagnetSilver": "E6E9EE",
}


def join_loops(part, first, second, material):
    material_index = part.m(material)
    for i in range(len(first)):
        j = (i + 1) % len(first)
        part.bm.faces.new((first[i], first[j], second[j], second[i])).material_index = material_index


def build_coin(collection):
    coin = ec_kit.Part("GoldCoin")
    rim = "GoldRim"
    sides = 20
    ec_kit.revolved(coin, [
        (-0.031, 0.216, rim),
        (-0.035, 0.249, rim),
        (-0.023, 0.275, rim),
        (0.023, 0.275, rim),
        (0.035, 0.249, rim),
        (0.031, 0.216, rim),
    ], sides, axis="Y")
    # Only the two face caps have more than four edges.
    for polygon in coin.bm.faces:
        if len(polygon.verts) == sides:
            polygon.material_index = coin.m("GoldFace")

    existing_verts = set(coin.bm.verts)
    coin.star_prism(-0.040, 0.150, 0.073, 0.012, "GoldShine")
    coin.star_prism(0.028, 0.150, 0.073, 0.012, "GoldShine")
    # The kit extrudes stars along X. Turn both reliefs to face the running axis.
    for vert in coin.bm.verts:
        if vert not in existing_verts:
            x, y, z = vert.co
            vert.co = (-y, x, z)
    return coin.finish(collection)


def build_bolt(collection):
    bolt = ec_kit.Part("SpeedBolt")
    yellow = "BoltYellow"
    outline = [
        (0.232, 0.465), (-0.142, 0.465), (-0.350, -0.022),
        (-0.083, -0.022), (-0.213, -0.465), (0.344, 0.110),
        (0.056, 0.110),
    ]
    faces = [
        [bolt.bm.verts.new((x, y, z)) for x, z in outline]
        for y in (-0.090, 0.090)
    ]
    join_loops(bolt, *faces, yellow)
    for face in faces:
        bolt.bm.faces.new(face).material_index = bolt.m(yellow)
    bmesh.ops.recalc_face_normals(bolt.bm, faces=bolt.bm.faces[:])
    bmesh.ops.bevel(
        bolt.bm, geom=bolt.bm.edges[:], offset=0.020, segments=1,
        affect="EDGES", clamp_overlap=True, material=bolt.m(yellow),
    )

    # A rearward annulus frames the bolt while leaving the negative space open.
    profile = [
        (0.488, 0.023), (0.500, 0.035), (0.500, 0.075), (0.488, 0.087),
        (0.426, 0.087), (0.414, 0.075), (0.414, 0.035), (0.426, 0.023),
    ]
    angles = [math.tau * i / 20 for i in range(20)]
    rings = [
        [bolt.bm.verts.new((r * math.cos(a), y, r * math.sin(a))) for a in angles]
        for r, y in profile
    ]
    for i, ring in enumerate(rings):
        join_loops(bolt, ring, rings[(i + 1) % len(rings)], "BoltOrange")
    return bolt.finish(collection)


def magnet_section(magnet, inner, outer, tip_inset=0.0):
    """Build one beveled cross section between the two edges of the U."""
    inner = Vector(inner)
    outer = Vector(outer)
    width = (outer - inner).length
    outward = (outer - inner).normalized()
    depth = 0.100 - tip_inset
    bevel = 0.024
    left, right = tip_inset, width - tip_inset
    return [
        magnet.bm.verts.new(inner + outward * across + Vector((0, y, 0)))
        for across, y in (
            (left + bevel, -depth), (right - bevel, -depth),
            (right, -depth + bevel), (right, depth - bevel),
            (right - bevel, depth), (left + bevel, depth),
            (left, depth - bevel), (left, -depth + bevel),
        )
    ]


def build_magnet(collection):
    magnet = ec_kit.Part("Magnet")
    red, silver = "MagnetRed", "MagnetSilver"
    inner, outer, spring = 0.145, 0.360, -0.065

    def arm_section(side, height, tip_inset=0.0):
        return magnet_section(
            magnet, (side * inner, 0, height), (side * outer, 0, height), tip_inset,
        )

    stations = [
        (arm_section(1, 0.425, 0.018), silver),
        (arm_section(1, 0.407), silver),
        (arm_section(1, 0.238), silver),
    ]
    for i in range(13):
        angle = math.pi * i / 12
        x, z = math.cos(angle), -math.sin(angle)
        stations.append((magnet_section(
            magnet, (inner * x, 0, spring + inner * z), (outer * x, 0, spring + outer * z),
        ), red))
    stations += [
        (arm_section(-1, 0.238), red),
        (arm_section(-1, 0.407), silver),
        (arm_section(-1, 0.425, 0.018), silver),
    ]
    for (first, _), (second, material) in zip(stations, stations[1:]):
        join_loops(magnet, first, second, material)
    for section, _ in (stations[0], stations[-1]):
        magnet.bm.faces.new(section).material_index = magnet.m(silver)
    return magnet.finish(collection)


def make_preview(objects, path):
    scene = bpy.data.scenes.new("Pickup Preview")
    copies = []
    for obj, x in zip(objects, (-1.18, 0.0, 1.18)):
        copy = obj.copy()
        copies.append(copy)
        scene.collection.objects.link(copy)
        copy.location.x = x

    camera_data = bpy.data.cameras.new("Pickup Preview Camera")
    camera = bpy.data.objects.new(camera_data.name, camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.location = (1.65, -8.0, 1.30)
    camera.rotation_euler = (-camera.location).to_track_quat("-Z", "Y").to_euler()
    camera_data.type = "ORTHO"
    camera_data.ortho_scale = 3.65

    world = bpy.data.worlds.new("Pickup Preview World")
    world.color = (0.080, 0.125, 0.135)
    scene.world = world
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "MATERIAL"
    shading.background_type = "WORLD"
    shading.show_shadows = False
    shading.show_object_outline = False
    shading.show_cavity = False
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 0.55
    scene.render.resolution_x = 660
    scene.render.resolution_y = 260
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = str(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    try:
        bpy.ops.render.render(write_still=True, scene=scene.name)
    finally:
        bpy.data.scenes.remove(scene)
        for obj in [*copies, camera]:
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.cameras.remove(camera_data)
        bpy.data.worlds.remove(world)


def build():
    ec_kit.PALETTE.update(PICKUP_PALETTE)
    art = Path(ec_kit.PROJECT) / "Art"
    scene = bpy.data.scenes.get("EndlessPickups") or bpy.data.scenes.new("EndlessPickups")
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    collection = bpy.data.collections.get("EC_Pickups") or bpy.data.collections.new("EC_Pickups")
    if collection.name not in scene.collection.children:
        scene.collection.children.link(collection)
    window = bpy.context.window
    if window is not None:
        window.scene = scene

    objects = [build_coin(collection), build_bolt(collection), build_magnet(collection)]
    preview = art / "previews" / "pickups.png"
    make_preview(objects, preview)

    original_scene_name = ec_kit.SCENE_NAME
    try:
        ec_kit.SCENE_NAME = scene.name
        fbx = ec_kit.export_collection(collection, "Pickups.fbx")
    finally:
        ec_kit.SCENE_NAME = original_scene_name
    blend = art / "EndlessPickups.blend"
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(blend), copy=True)
    return {"fbx": fbx, "blend": str(blend), "preview": str(preview)}


if __name__ == "__main__":
    print(build())
