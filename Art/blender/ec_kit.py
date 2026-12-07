"""
Endless Crowd Runner - Blender modelling kit (run through the Blender MCP).

Builds the meadow props in the "EndlessProps" scene and exports Props.fbx.
Character source and exports are kept separate.

Conventions
- Metres, Blender Z up. "Front" (running direction) is Blender -Y.
- Material names are palette keys (Bark, Hay, Shirt ...). Unity swaps them for its
  own flat URP materials by name, so colours stay in one place (Palette.cs).
- Pivots: props sit on the ground at z = 0; limbs pivot at the joint; coin at its centre.

CLI from the Unity project folder:
    blender --background --factory-startup Art/EndlessProps.blend --python-exit-code 1 --python Art/blender/ec_kit.py
"""

import math
import os
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

PROJECT = Path(__file__).resolve().parents[2].as_posix()
MODELS_DIR = PROJECT + "/Assets/Game/Art/Models"
SCENE_NAME = "EndlessProps"

PALETTE = {
    "Bark": "82574D", "CutFace": "E89056", "Hay": "EC9E4D", "HayRing": "F6B562", "HayCore": "D98A3F",
    "Boulder": "9882A0", "Leaf": "6FA35A", "Flower": "F48594", "Fence": "A0634C", "Bush": "5E9A5C",
    "CoinFace": "F7B733", "CoinRim": "E0892A", "CoinStar": "FFD45C",
    "Shirt": "3A6ABE", "Cap": "2F5AA8", "Skin": "F2B98E", "Pants": "3B3A4A", "Shoe": "ECE6DC", "Hair": "7A4A30",
}


# --------------------------------------------------------------------------- materials

def _srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    hexv = PALETTE.get(name, "FF00FF")
    rgb = [int(hexv[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    lin = [_srgb_to_linear(c) for c in rgb]
    mat.diffuse_color = (*lin, 1.0)
    if hasattr(mat, "use_nodes") and not mat.use_nodes:
        try:
            mat.use_nodes = True
        except Exception:
            pass
    if mat.node_tree:
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
            bsdf.inputs["Roughness"].default_value = 1.0
    return mat


# --------------------------------------------------------------------------- mesh builder

class Part:
    """One object being built: a bmesh plus its ordered material list."""

    def __init__(self, name, seed=0):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []
        self.rnd = random.Random(seed)

    def m(self, mat_name):
        if mat_name not in self.mats:
            self.mats.append(mat_name)
        return self.mats.index(mat_name)

    # -- primitives ------------------------------------------------------------------
    @staticmethod
    def _faces(verts):
        return list({f for v in verts for f in v.link_faces})

    def box(self, size, loc, mat, bevel=0.0, rot=None):
        vs = bmesh.ops.create_cube(self.bm, size=1.0)["verts"]
        R = rot.to_matrix().to_4x4() if rot is not None else Matrix()
        M = Matrix.Translation(Vector(loc)) @ R @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        bmesh.ops.transform(self.bm, matrix=M, verts=vs)
        fs = self._faces(vs)
        for f in fs:
            f.material_index = self.m(mat)
        if bevel > 0.0:
            es = list({e for f in fs for e in f.edges})
            bmesh.ops.bevel(self.bm, geom=es, offset=bevel, segments=1, affect="EDGES",
                            profile=0.5, clamp_overlap=True)

    def cylinder(self, radius, depth, segments, axis, loc, side_mat, cap_mat,
                 insets=(), jitter=0.0, radius_top=None):
        """Prism along axis 'X', 'Y' or 'Z'. insets: [(thickness, inner_mat), ...] on both caps."""
        r2 = radius if radius_top is None else radius_top
        before = set(self.bm.verts)
        vs = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segments,
                                   radius1=radius, radius2=r2, depth=depth)["verts"]
        if jitter > 0.0:
            # radial jitter per angle, identical on both rings so the caps stay planar
            offsets = {}
            for v in vs:
                key = round(math.atan2(v.co.y, v.co.x), 3)
                if key not in offsets:
                    offsets[key] = 1.0 + self.rnd.uniform(-jitter, jitter)
                v.co.x *= offsets[key]
                v.co.y *= offsets[key]
        self.bm.normal_update()
        fs = self._faces(vs)
        caps = [f for f in fs if abs(f.normal.z) > 0.99]
        for f in fs:
            f.material_index = self.m(side_mat)
        for c in caps:
            c.material_index = self.m(cap_mat)
            for thickness, inner_mat in insets:
                bmesh.ops.inset_individual(self.bm, faces=[c], thickness=thickness, depth=0.0,
                                           use_even_offset=True)
                c.material_index = self.m(inner_mat)
        vs = [v for v in self.bm.verts if v not in before]  # includes every inset ring
        if axis == "X":
            R = Matrix.Rotation(math.radians(90), 4, "Y")
        elif axis == "Y":
            R = Matrix.Rotation(math.radians(-90), 4, "X")
        else:
            R = Matrix()
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(Vector(loc)) @ R, verts=vs)

    def rock(self, radius, scale, loc, mat, jitter=0.14, flat=-0.35, subdiv=1):
        vs = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=radius)["verts"]
        for v in vs:
            v.co *= 1.0 + self.rnd.uniform(-jitter, jitter)
            v.co.x *= scale[0]
            v.co.y *= scale[1]
            v.co.z *= scale[2]
            floor = flat * radius * scale[2]
            if v.co.z < floor:
                v.co.z = floor
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=vs)
        for f in self._faces(vs):
            f.material_index = self.m(mat)

    def spike(self, base, radius, height, tilt_deg, yaw_deg, mat, sides=3):
        vs = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=True, segments=sides,
                                   radius1=radius, radius2=0.0, depth=height)["verts"]
        bmesh.ops.translate(self.bm, vec=Vector((0, 0, height * 0.5)), verts=vs)
        R = Matrix.Rotation(math.radians(yaw_deg), 4, "Z") @ Matrix.Rotation(math.radians(tilt_deg), 4, "X")
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(Vector(base)) @ R, verts=vs)
        for f in self._faces(vs):
            f.material_index = self.m(mat)

    def crystal(self, loc, size, mat):
        vs = bmesh.ops.create_icosphere(self.bm, subdivisions=0, radius=0.5)["verts"]
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(Vector(loc)) @
                            Matrix.Diagonal((size[0], size[1], size[2], 1.0)), verts=vs)
        for f in self._faces(vs):
            f.material_index = self.m(mat)

    def star_prism(self, x, outer, inner, thick, mat):
        """A 5-point star lying in the YZ plane, extruded along X from x to x + thick."""
        mi = self.m(mat)
        rings = []
        for xx in (x, x + thick):
            ring = []
            for k in range(10):
                a = math.pi / 2 + k * math.pi / 5
                rr = outer if k % 2 == 0 else inner
                ring.append(self.bm.verts.new((xx, math.cos(a) * rr, math.sin(a) * rr)))
            rings.append((self.bm.verts.new((xx, 0.0, 0.0)), ring))
        for c, ring in rings:
            for k in range(10):
                f = self.bm.faces.new((c, ring[k], ring[(k + 1) % 10]))
                f.material_index = mi
        a, b = rings[0][1], rings[1][1]
        for k in range(10):
            f = self.bm.faces.new((a[k], a[(k + 1) % 10], b[(k + 1) % 10], b[k]))
            f.material_index = mi

    # -- finish ----------------------------------------------------------------------
    def ground(self):
        """Move the whole part so its lowest point sits at z = 0."""
        min_z = min(v.co.z for v in self.bm.verts)
        bmesh.ops.translate(self.bm, vec=Vector((0, 0, -min_z)), verts=self.bm.verts[:])

    def finish(self, collection, display_loc=(0, 0, 0)):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts[:], dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        old = bpy.data.objects.get(self.name)
        if old is not None:
            old_mesh = old.data
            bpy.data.objects.remove(old, do_unlink=True)
            if old_mesh and old_mesh.users == 0:
                bpy.data.meshes.remove(old_mesh)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for poly in me.polygons:
            poly.use_smooth = False
        for mat_name in self.mats:
            me.materials.append(get_mat(mat_name))
        obj = bpy.data.objects.new(self.name, me)
        collection.objects.link(obj)
        obj.location = display_loc
        return obj


# --------------------------------------------------------------------------- scene

def ensure_scene():
    scn = bpy.data.scenes.get(SCENE_NAME) or bpy.data.scenes.new(SCENE_NAME)
    cols = {}
    for name in ("EC_Props", "EC_Runner"):
        col = bpy.data.collections.get(name)
        if col is None:
            col = bpy.data.collections.new(name)
        if col.name not in scn.collection.children:
            scn.collection.children.link(col)
        cols[name] = col
    for win in bpy.context.window_manager.windows:
        win.scene = scn
        break
    return scn, cols


# --------------------------------------------------------------------------- props

def revolved(part, profile, segments, axis="X", jitter=0.0):
    """Build a lathed solid with material changes between profile rings."""
    rotation = Matrix.Rotation(math.pi / 2, 3, "Z") if axis == "Y" else Matrix.Identity(3)
    noise = [1.0 + part.rnd.uniform(-jitter, jitter) for _ in range(segments)]
    rings = []
    for x, radius, material in profile:
        ring = []
        for i in range(segments):
            angle = math.tau * i / segments
            r = radius * noise[i]
            ring.append(part.bm.verts.new(rotation @ Vector((x, r * math.cos(angle), r * math.sin(angle)))))
        rings.append(ring)
    for a, b, (_, _, material) in zip(rings, rings[1:], profile):
        for i in range(segments):
            j = (i + 1) % segments
            part.bm.faces.new((a[i], a[j], b[j], b[i])).material_index = part.m(material)
    for ring, endpoint in ((rings[0], profile[0]), (rings[-1], profile[-1])):
        part.bm.faces.new(ring).material_index = part.m(endpoint[2])


def build_log(col, name, length, seed, loc, branch=False):
    p = Part(name, seed)
    half = length * 0.5
    revolved(p, [
        (-half, 0.11, "CutFace"), (-half, 0.17, "HayCore"), (-half, 0.185, "CutFace"),
        (-half, 0.23, "Bark"), (-half + 0.07, 0.27, "Bark"),
        (half - 0.06, 0.24, "Bark"), (half, 0.21, "CutFace"),
        (half, 0.16, "HayCore"), (half, 0.145, "CutFace"),
    ], 14, jitter=0.10)
    if branch:
        p.box((0.24, 0.15, 0.26), (length * 0.18, 0.03, 0.19), "Bark", bevel=0.035,
              rot=Matrix.Rotation(-0.45, 3, "Y").to_quaternion())
    p.ground()
    return p.finish(col, loc)


def build_hay(col, loc):
    p = Part("HayBale", 11)
    revolved(p, [
        (-0.55, 0.54, "HayRing"), (-0.49, 0.64, "Hay"), (-0.37, 0.67, "Hay"),
        (0.37, 0.67, "Hay"), (0.49, 0.64, "HayRing"), (0.55, 0.54, "HayRing"),
    ], 28, axis="Y", jitter=0.025)
    for side in (-1, 1):
        y = side * 0.552
        for i in range(64):
            points = []
            for j in (i, i + 1):
                t = j / 64
                angle = math.tau * 3.25 * t
                radius = 0.065 + 0.44 * t
                for edge in (-0.012, 0.012):
                    r = radius + edge
                    points.append(p.bm.verts.new((r * math.cos(angle), y, r * math.sin(angle))))
            p.bm.faces.new((points[0], points[1], points[3], points[2])).material_index = p.m("HayCore")
    p.ground()
    return p.finish(col, loc)


def build_boulder(col, name, seed, scale, loc, radius=0.55):
    p = Part(name, seed)
    p.rock(radius, scale, (0, 0, 0), "Boulder")
    p.ground()
    return p.finish(col, loc)


def build_tuft(col, name, seed, loc, flowers=3, blades=8, height=0.62):
    p = Part(name, seed)
    for i in range(blades):
        a = i / blades * 360 + p.rnd.uniform(-20, 20)
        r = p.rnd.uniform(0.05, 0.2)
        base = (math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r, 0)
        p.spike(base, p.rnd.uniform(0.045, 0.07), height * p.rnd.uniform(0.6, 1.1),
                p.rnd.uniform(14, 34), a + 90, "Leaf")
    for i in range(flowers):
        a = math.radians(i / max(1, flowers) * 360 + 30)
        x, y = math.cos(a) * 0.1, math.sin(a) * 0.1
        h = height * p.rnd.uniform(0.95, 1.25)
        p.spike((x, y, 0), 0.018, h, p.rnd.uniform(3, 10), math.degrees(a), "Leaf")
        p.crystal((x * 1.4, y * 1.4, h), (0.13, 0.13, 0.2), "Flower")
    return p.finish(col, loc)


def build_bush(col, loc):
    p = Part("Bush", 21)
    p.rock(0.6, (1.4, 1.2, 0.95), (0, 0, 0), "Bush", jitter=0.12, flat=-0.3)
    p.rock(0.38, (1.2, 1.1, 1.0), (0.5, 0.15, 0.05), "Bush", jitter=0.15, flat=-0.3)
    p.rock(0.34, (1.1, 1.2, 1.0), (-0.45, -0.1, 0.0), "Bush", jitter=0.15, flat=-0.3)
    for x, y, z in ((-0.46, -0.29, 0.36), (-0.17, -0.39, 0.47), (0.18, -0.36, 0.46),
                    (0.43, 0.23, 0.43), (0.07, 0.09, 0.57)):
        p.rock(0.085, (1.15, 1.0, 0.72), (x, y, z), "Flower", jitter=0.08, flat=-1)
    p.ground()
    return p.finish(col, loc)


def build_fence(col, loc):
    post = Part("FencePost", 31)
    post.box((0.18, 0.19, 1.24), (0, 0, 0.46), "Fence", bevel=0.024)
    post.spike((0, 0, 1.08), 0.125, 0.075, 0, 45, "Fence", sides=4)
    rail = Part("FenceRail", 32)
    rail.box((0.095, 1, 0.115), (0, 0, 0), "Fence", bevel=0.014)
    return [post.finish(col, loc), rail.finish(col, (loc[0], loc[1] + 1, 0.6))]


def build_coin(col, loc):
    p = Part("Coin", 41)
    revolved(p, [
        (-0.057, 0.274, "CoinFace"), (-0.057, 0.31, "CoinStar"),
        (-0.04, 0.34, "CoinRim"), (0.04, 0.34, "CoinStar"),
        (0.057, 0.31, "CoinStar"), (0.057, 0.274, "CoinFace"),
    ], 48)
    p.star_prism(0.057, 0.185, 0.086, 0.013, "CoinStar")
    p.star_prism(-0.07, 0.185, 0.086, 0.013, "CoinStar")
    return p.finish(col, loc)


# --------------------------------------------------------------------------- runner parts

def build_runner_parts(col, ox=0.0):
    parts = []
    p = Part("Torso", 1)
    p.box((0.56, 0.34, 0.62), (0, 0, 0), "Shirt", bevel=0.04)
    parts.append(p.finish(col, (ox, 0, 1.0)))

    p = Part("Hips", 2)
    p.box((0.5, 0.3, 0.2), (0, 0, 0), "Pants", bevel=0.03)
    parts.append(p.finish(col, (ox, 0, 0.63)))

    p = Part("Head", 3)
    p.box((0.44, 0.42, 0.44), (0, 0, 0), "Skin", bevel=0.07)
    for sx in (-1, 1):
        p.box((0.06, 0.1, 0.13), (sx * 0.235, 0.02, -0.01), "Skin", bevel=0.015)
    p.box((0.08, 0.07, 0.09), (0, -0.235, -0.03), "Skin", bevel=0.015)
    parts.append(p.finish(col, (ox, 0, 1.58)))

    # Hair styles, all relative to the head centre. Back of the head is +Y.
    def hair_base(p):
        p.box((0.48, 0.46, 0.14), (0, 0.0, 0.25), "Hair", bevel=0.03)
        p.box((0.48, 0.1, 0.32), (0, 0.2, 0.06), "Hair", bevel=0.02)

    p = Part("Hair_Spiky", 4)
    hair_base(p)
    for i, (x, y) in enumerate([(-0.14, -0.08), (0.0, -0.12), (0.14, -0.06), (-0.08, 0.1), (0.1, 0.12), (0.0, 0.02)]):
        p.spike((x, y, 0.3), 0.09, p.rnd.uniform(0.14, 0.22), p.rnd.uniform(15, 35), p.rnd.uniform(0, 360), "Hair", sides=4)
    parts.append(p.finish(col, (ox + 0.8, 0, 1.58)))

    p = Part("Hair_Pony", 5)
    hair_base(p)
    p.box((0.14, 0.14, 0.34), (0, 0.3, -0.02), "Hair", bevel=0.03, rot=Matrix.Rotation(math.radians(-25), 3, "X").to_quaternion())
    p.box((0.16, 0.08, 0.06), (0, 0.27, 0.14), "Cap", bevel=0.01)
    parts.append(p.finish(col, (ox + 1.4, 0, 1.58)))

    p = Part("Hair_Bun", 6)
    hair_base(p)
    p.rock(0.13, (1, 1, 1), (0, 0.17, 0.33), "Hair", jitter=0.05, flat=-1.0, subdiv=1)
    parts.append(p.finish(col, (ox + 2.0, 0, 1.58)))

    p = Part("Hair_Cap", 7)
    p.box((0.48, 0.1, 0.26), (0, 0.2, 0.04), "Hair", bevel=0.02)
    p.box((0.5, 0.48, 0.17), (0, 0.0, 0.25), "Cap", bevel=0.04)
    p.box((0.36, 0.24, 0.04), (0, -0.33, 0.18), "Cap", bevel=0.01)
    parts.append(p.finish(col, (ox + 2.6, 0, 1.58)))

    p = Part("Arm", 8)  # pivot = shoulder
    p.box((0.19, 0.19, 0.26), (0, 0, -0.12), "Shirt", bevel=0.025)
    p.box((0.15, 0.15, 0.26), (0, 0, -0.36), "Skin", bevel=0.02)
    p.box((0.17, 0.17, 0.15), (0, 0, -0.53), "Skin", bevel=0.03)
    parts.append(p.finish(col, (ox - 0.8, 0, 1.24)))

    p = Part("Leg", 9)  # pivot = hip joint
    p.box((0.22, 0.23, 0.32), (0, 0, -0.15), "Pants", bevel=0.025)
    p.box((0.19, 0.21, 0.26), (0, 0, -0.4), "Pants", bevel=0.02)
    p.box((0.23, 0.34, 0.12), (0, -0.05, -0.56), "Shoe", bevel=0.03)
    parts.append(p.finish(col, (ox - 1.4, 0, 0.58)))
    return parts


# --------------------------------------------------------------------------- export

def export_collection(col, filename):
    os.makedirs(MODELS_DIR, exist_ok=True)
    path = MODELS_DIR + "/" + filename
    scn = col.id_data if isinstance(col.id_data, bpy.types.Scene) else bpy.data.scenes[SCENE_NAME]
    vl = scn.view_layers[0]
    with bpy.context.temp_override(scene=scn, view_layer=vl):
        for o in scn.objects:
            o.select_set(False)
        objs = [o for o in col.objects if o.type == "MESH"]
        for o in objs:
            o.select_set(True)
        vl.objects.active = objs[0]
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={"MESH"},
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
            axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True,
            add_leaf_bones=False, bake_anim=False, use_custom_props=False, path_mode="AUTO")
    return path


def build_all(export=True):
    scn, cols = ensure_scene()
    props, runner = cols["EC_Props"], cols["EC_Runner"]
    built = []
    built.append(build_log(props, "Log_Short", 2.4, 101, (0, 0, 0)))
    built.append(build_log(props, "Log_Long", 3.8, 102, (0, 2, 0), branch=True))
    built.append(build_hay(props, (4, 0, 0)))
    built.append(build_boulder(props, "Boulder_A", 201, (1.3, 1.1, 0.95), (6, 0, 0)))
    built.append(build_boulder(props, "Boulder_B", 202, (1.1, 1.25, 0.85), (7.5, 0, 0)))
    built.append(build_boulder(props, "Boulder_C", 203, (1.5, 1.05, 1.1), (9.2, 0, 0)))
    built.append(build_boulder(props, "Rock_Small", 204, (1.2, 1.0, 0.75), (10.8, 0, 0), radius=0.3))
    built.append(build_tuft(props, "Tuft", 301, (12, 0, 0)))
    built.append(build_tuft(props, "Grass", 302, (13, 0, 0), flowers=0, blades=7, height=0.5))
    built.append(build_tuft(props, "Flower_Big", 303, (14, 0, 0), flowers=5, blades=10, height=0.85))
    built.append(build_bush(props, (16, 0, 0)))
    old_fence = props.objects.get("FenceSegment")
    if old_fence:
        bpy.data.objects.remove(old_fence, do_unlink=True)
    built.extend(build_fence(props, (18, 0, 0)))
    built.append(build_coin(props, (20, 0, 0.5)))
    # Characters are NOT modelled in Blender (decision 2026-12-03); build_runner_parts is kept unused.
    out = {"objects": [o.name for o in built],
           "tris": sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in built)}
    if export:
        out["props_fbx"] = export_collection(props, "Props.fbx")
        try:
            os.makedirs(PROJECT + "/Art", exist_ok=True)
            bpy.ops.wm.save_as_mainfile(filepath=PROJECT + "/Art/EndlessProps.blend", copy=True)
            out["blend"] = PROJECT + "/Art/EndlessProps.blend"
        except Exception as exc:  # saving is a nice-to-have
            out["blend_error"] = str(exc)
    return out


if __name__ == "__main__":
    bpy.context.preferences.filepaths.save_version = 0
    print(build_all())
