"""Build the reusable orchard meshes in metres and export them for Unity."""
from pathlib import Path
import math
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

import bpy
from mathutils import Vector
from ec_kit import PALETTE, Part, ensure_scene, export_collection

PALETTE.update({
    "OrchardBark": "815032", "OrchardWood": "B77442", "OrchardCut": "DAA266",
    "OrchardGold": "F5AF32", "OrchardAmber": "DC8027", "OrchardRusset": "C55B2F",
    "OrchardApple": "C83D2D", "OrchardLeaf": "76853B",
})


def limb(part, start, end, base, tip):
    start, end = Vector(start), Vector(end)
    axis = end - start
    before = set(part.bm.verts)
    part.cylinder(base, axis.length, 6, "Z", (0, 0, 0), "OrchardBark",
                  "OrchardCut", radius_top=tip)
    turn = axis.to_track_quat("Z", "Y")
    for vertex in part.bm.verts:
        if vertex not in before:
            vertex.co = turn @ vertex.co + (start + end) * 0.5


def apple(part, x, y, z, size):
    part.rock(size, (1, 0.96, 0.94), (x, y, z), "OrchardApple", subdiv=2, flat=-1)
    part.cylinder(size * 0.10, size * 0.43, 4, "Z",
                  (x, y, z + size * 0.92), "OrchardBark", "OrchardBark")
    part.crystal((x + size * 0.30, y, z + size), (size, size * 0.42, size * 0.20), "OrchardLeaf")


def tree(collection, name, seed, light, dark):
    part = Part(name, seed)
    limb(part, (0, 0, -0.18), (0.14, 0.02, 1.86), 0.32, 0.20)
    for angle in (0.2, 1.8, 3.4, 5.0):
        x, y = math.cos(angle), math.sin(angle)
        limb(part, (0, 0, 0.06), (x * 0.51, y * 0.51, -0.10), 0.15, 0.075)
        elbow = (x * 0.69, y * 0.57, 2.15)
        tip = (x * 1.16, y * 0.91, 3.10 + part.rnd.uniform(-0.38, 0.38))
        limb(part, (0.14, 0.02, 1.47), elbow, 0.16, 0.115)
        limb(part, elbow, tip, 0.115, 0.050)
        part.rock(1.12, (1.06, 0.95, 0.80), tip, light if x < 0.32 else dark, subdiv=2, flat=-0.94)
        for offset in (-0.40, 0.35):
            apple(part, tip[0] + x * 0.37 - y * offset, tip[1] + y * 0.37 + x * offset,
                  tip[2] - 0.68 + part.rnd.uniform(-0.12, 0.17), part.rnd.uniform(0.12, 0.17))
    part.rock(1.11, (1, 0.93, 0.91), (0, 0.12, 3.58), light, subdiv=2, flat=-0.97)
    # Buried roots stay below the Unity pivot on uneven terrain.
    part.finish(collection)


def crate(collection):
    part = Part("Orchard_AppleCrate", 65)
    for x in (-0.46, 0.46):
        for y in (-0.41, 0.41):
            part.box((0.11, 0.11, 0.71), (x, y, 0.355), "OrchardCut", bevel=0.012)
    part.box((0.99, 0.88, 0.095), (0, 0, 0.07), "OrchardBark")
    for row in range(3):
        z = 0.18 + 0.20 * row
        for sign in (-1, 1):
            part.box((0.94, 0.075, 0.161), (0, sign * 0.422, z), "OrchardWood", bevel=0.008)
            part.box((0.075, 0.80, 0.161), (sign * 0.472, 0, z), "OrchardWood", bevel=0.008)
    for x in (-0.27, 0.0, 0.27):
        for y in (-0.22, 0.02, 0.25):
            apple(part, x + part.rnd.uniform(-0.03, 0.03), y, part.rnd.uniform(0.53, 0.63), 0.139)
    part.ground()
    part.finish(collection)


def branch(collection):
    part = Part("Orchard_FallenBranch", 17)
    fork = (0.25, -0.01, 0.21)
    limb(part, (-1.00, 0, 0.16), (-0.44, 0.03, 0.19), 0.16, 0.147)
    limb(part, (-0.44, 0.03, 0.19), fork, 0.147, 0.112)
    limb(part, fork, (0.94, -0.11, 0.13), 0.112, 0.05)
    limb(part, fork, (0.76, 0.26, 0.39), 0.085, 0.025)
    limb(part, (-0.17, 0.01, 0.21), (0.21, -0.19, 0.36), 0.069, 0.025)
    for location in ((0.71, 0.23, 0.39), (0.62, 0.17, 0.41), (0.26, -0.18, 0.36), (0.91, -0.08, 0.16)):
        part.crystal(location, (0.26, 0.14, 0.07), "OrchardGold")
    part.ground()
    part.finish(collection)


_, collections = ensure_scene()
props = collections["EC_Props"]
tree(props, "Orchard_AmberTree", 46, "OrchardGold", "OrchardAmber")
tree(props, "Orchard_RussetTree", 71, "OrchardRusset", "OrchardAmber")
crate(props)
branch(props)
print(export_collection(props, "AutumnOrchardProps.fbx"))

