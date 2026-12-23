"""Builds every low-poly model of the game and writes one OBJ per model for Unity.

Run: blender -b -P Tools/blender/make_models.py -- [folder for villages_models.blend]
Units are metres. Models are written for Unity axes: y up, z forward, origin at the base.
Material names are the palette names in Assets/Scripts/Game/Art.cs.
"""
import math
import os
import random
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Models")

PALETTE = {
    "grass": "7FA650", "leaf": "4F7F3A", "leafLight": "6E9C46", "oak": "8A5F3C", "oakDark": "5E3F28", "cut": "D9B27C",
    "thatch": "D8B45A", "thatchDark": "B08C40", "reed": "8FA653", "clay": "9A6540", "daub": "C08A5A", "stone": "8C8F8A",
    "stoneDark": "63676A", "water": "4FA3B5", "skin": "D9A277", "hair": "4A3020", "hide": "A9794C", "linen": "D9CBA8",
    "ember": "F2B134", "flame": "F27A2B", "white": "EFE9DC", "wheat": "E3C35F", "black": "2A2420",
}

rnd = random.Random(7)


def srgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1]


def mat(name):
    m = bpy.data.materials.get(name)
    if not m:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = srgb(PALETTE[name])
        b.inputs["Roughness"].default_value = 0.9
        if name in ("flame", "ember"):
            b.inputs["Emission Color"].default_value = srgb(PALETTE[name])
            b.inputs["Emission Strength"].default_value = 3
    return m


class Model:
    """Collects flat-shaded primitives. Coordinates are Unity style (x right, y up, z forward)."""

    def __init__(self, name):
        self.name, self.bm, self.mats = name, bmesh.new(), []

    def _finish(self, verts, material, matrix, jitter):
        if material not in self.mats:
            self.mats.append(material)
        idx = self.mats.index(material)
        for v in verts:
            v.co = matrix @ v.co
            if jitter:
                v.co += Vector([rnd.uniform(-jitter, jitter) for _ in range(3)])
        for f in {f for v in verts for f in v.link_faces}:
            f.material_index = idx
        return self

    @staticmethod
    def _trs(pos, rot, scale):
        e = [math.radians(a) for a in rot]
        r = Matrix.Rotation(e[1], 4, "Y") @ Matrix.Rotation(e[0], 4, "X") @ Matrix.Rotation(e[2], 4, "Z")
        return Matrix.Translation(pos) @ r @ Matrix.Diagonal((*scale, 1))

    def box(self, material, pos, size, rot=(0, 0, 0), jitter=0.0):
        v = bmesh.ops.create_cube(self.bm, size=1)["verts"]
        return self._finish(v, material, self._trs(pos, rot, size), jitter)

    def cone(self, material, pos, r1, r2, h, n=6, rot=(0, 0, 0), jitter=0.0):
        """Cone or cylinder with its base at pos, pointing up before rotation."""
        v = bmesh.ops.create_cone(self.bm, cap_ends=True, segments=n, radius1=r1, radius2=max(r2, 0.0001), depth=h)["verts"]
        up = Matrix.Rotation(-math.pi / 2, 4, "X") @ Matrix.Translation((0, 0, h / 2))
        return self._finish(v, material, self._trs(pos, rot, (1, 1, 1)) @ up, jitter)

    def ball(self, material, pos, size, sub=1, jitter=0.0, rot=(0, 0, 0)):
        v = bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=0.5)["verts"]
        return self._finish(v, material, self._trs(pos, rot, size), jitter)

    def done(self):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(mat(m))
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def post():
    # unit post: 1 m long, 1 m thick; the game scales it to the slot
    m = Model("post")
    m.cone("oak", (0, 0, 0), 0.5, 0.44, 0.985, 7)
    m.cone("cut", (0, 0.985, 0), 0.4, 0.38, 0.015, 7)
    return m.done()


def plank():
    m = Model("plank")
    m.box("oak", (0, 0.5, 0), (0.26, 1, 0.1))
    m.box("cut", (0, 0.5, 0.052), (0.2, 0.9, 0.01))
    return m.done()


def palisade():
    m = Model("palisade")
    for i in range(6):
        h = 0.84 + rnd.uniform(0, 0.08)
        x = -0.417 + i / 6
        m.cone("oak" if i % 2 else "oakDark", (x, 0, 0), 0.08, 0.075, h, 6)
        m.cone("cut", (x, h, 0), 0.075, 0.004, 0.1, 6)
    m.box("thatchDark", (0, 0.55, 0.085), (1, 0.03, 0.03))
    return m.done()


def thatch():
    # 1 m wide, 1 m along the slope, outside is +z
    m = Model("thatch")
    for row in range(3):
        for i in range(5):
            w = 0.2
            m.box("thatch" if (row + i) % 3 else "thatchDark", (-0.4 + i * w, 0.18 + row * 0.32, 0.03 + rnd.uniform(0, 0.03)),
                  (w * 1.02, 0.42 + rnd.uniform(0, 0.05), 0.1), (5, 0, 0))
    return m.done()


def wattle():
    m = Model("wattle")
    for i in range(5):
        m.cone("oakDark", (-0.42 + i * 0.21, 0, 0), 0.025, 0.022, 1, 5)
    for row in range(11):
        for i in range(4):
            s = 0.03 if (row + i) % 2 else -0.03
            m.box("hide" if row % 3 else "oak", (-0.375 + i * 0.25, 0.05 + row * 0.09, s), (0.26, 0.06, 0.025), (0, 0, 0))
    return m.done()


def daub():
    m = Model("daub")
    for i in range(3):
        for j in range(3):
            m.box("daub", (-0.333 + i * 0.333, 0.167 + j * 0.333, 0), (0.345, 0.345, 0.2 + rnd.uniform(0, 0.03)))
    for _ in range(5):
        m.box("thatch", (rnd.uniform(-.4, .4), rnd.uniform(.1, .9), 0.115), (0.12, 0.012, 0.01), (0, 0, rnd.uniform(0, 180)))
    return m.done()


def goods():
    m = Model("i_log")
    m.cone("oakDark", (0, 0, -0.5), 0.11, 0.1, 1, 7, (90, 0, 0)).cone("cut", (0, 0, 0.5), 0.085, 0.085, 0.01, 7, (90, 0, 0))
    m.done()
    m = Model("i_post")
    m.box("oak", (0, 0, 0), (0.16, 0.16, 1.1)).box("cut", (0, 0.082, 0), (0.13, 0.01, 1.05))
    m.done()
    m = Model("i_rods")
    for i in range(7):
        m.cone("hide" if i % 2 else "oak", (rnd.uniform(-.07, .07), rnd.uniform(-.05, .05), -0.55), 0.018, 0.01, 1.1, 5, (90 + rnd.uniform(-3, 3), rnd.uniform(-3, 3), 0))
    m.box("thatch", (0, 0, 0), (0.18, 0.14, 0.05))
    m.done()
    for name, c in (("i_clay", "clay"), ("i_daub", "daub")):
        m = Model(name)
        m.cone("thatchDark", (0, -0.12, 0), 0.15, 0.22, 0.2, 8).ball(c, (0, 0.08, 0), (0.4, 0.22, 0.4), 1, 0.01)
        m.done()
    for name, c in (("i_reed", "reed"), ("i_thatch", "thatch")):
        m = Model(name)
        m.cone(c, (0, 0, -0.5), 0.07, 0.13, 1, 7, (90, 0, 0)).cone("oakDark", (0, 0, -0.05), 0.115, 0.115, 0.05, 7, (90, 0, 0))
        m.done()


def nature():
    m = Model("tree1")
    m.cone("oakDark", (0, 0, 0), 0.3, 0.18, 2.6, 7)
    m.cone("oakDark", (0, 1.7, 0), 0.09, 0.05, 1.3, 5, (0, 0, 50)).cone("oakDark", (0, 1.9, 0), 0.09, 0.05, 1.2, 5, (0, 90, 45))
    for p, s, c in (((0, 3.9, 0), 2.7, "leaf"), ((1.0, 3.2, 0.3), 1.7, "leafLight"), ((-1.1, 3.3, -0.2), 1.8, "leaf"), ((0.1, 3.1, -1.1), 1.6, "leafLight"), ((0.2, 4.9, 0.1), 1.6, "leafLight")):
        m.ball(c, p, (s, s * 0.8, s), 1, 0.1)
    m.done()
    m = Model("tree2")
    m.cone("white", (0, 0, 0), 0.16, 0.09, 3.6, 6)
    for i in range(5):
        m.box("black", (0.1 * math.cos(i * 2), 0.5 + i * 0.55, 0.1 * math.sin(i * 2)), (0.12, 0.05, 0.12))
    for p, s in (((0, 3.4, 0), 1.6), ((0.35, 4.3, 0.1), 1.35), ((-0.25, 5.1, 0), 1.0)):
        m.ball("leafLight", p, (s, s * 1.15, s), 1, 0.08)
    m.done()
    m = Model("pine")
    m.cone("oakDark", (0, 0, 0), 0.2, 0.14, 1.2, 6)
    for i in range(4):
        m.cone("leaf", (0, 0.9 + i * 1.05, 0), 1.6 - i * 0.36, 0.1, 1.7, 7, (0, i * 23, 0), 0.05)
    m.done()
    m = Model("stump")
    m.cone("oakDark", (0, 0, 0), 0.34, 0.24, 0.4, 7).cone("cut", (0, 0.4, 0), 0.22, 0.22, 0.02, 7)
    m.done()
    m = Model("hazel")
    for i in range(11):
        m.cone("hide", (rnd.uniform(-.15, .15), 0, rnd.uniform(-.15, .15)), 0.03, 0.012, 2.3, 5, (rnd.uniform(4, 22), i * 33, 0))
    for i in range(7):
        a = i * 0.9
        m.ball("leafLight" if i % 2 else "leaf", (0.65 * math.cos(a), 1.5 + (i % 3) * 0.35, 0.65 * math.sin(a)), (0.75, 0.6, 0.75), 1, 0.05)
    m.done()
    m = Model("reeds")
    for i in range(26):
        x, z, h = rnd.uniform(-.7, .7), rnd.uniform(-.7, .7), rnd.uniform(1.5, 2.3)
        r = (rnd.uniform(-7, 7), 0, rnd.uniform(-7, 7))
        m.cone("reed" if i % 3 else "leafLight", (x, 0, z), 0.03, 0.006, h, 4, r)
        if i % 3 == 0:
            m.cone("hide", (x - math.sin(math.radians(r[2])) * h * .85, h * 0.85, z + math.sin(math.radians(r[0])) * h * .85), 0.045, 0.04, 0.24, 5, r)
    m.done()
    m = Model("rock")
    m.ball("stone", (0, 0.3, 0), (1.3, 0.9, 1.1), 1, 0.09).ball("stoneDark", (0.6, 0.15, 0.3), (0.6, 0.45, 0.5), 1, 0.04)
    m.done()
    m = Model("tuft")
    for i in range(7):
        m.cone("leafLight" if i % 2 else "leaf", (rnd.uniform(-.15, .15), 0, rnd.uniform(-.15, .15)), 0.035, 0.002, rnd.uniform(.22, .42), 3, (rnd.uniform(-22, 22), i * 50, rnd.uniform(-22, 22)))
    m.done()
    m = Model("wheat")
    for i in range(12):
        x, z = rnd.uniform(-.45, .45), rnd.uniform(-.45, .45)
        m.cone("wheat", (x, 0, z), 0.018, 0.012, 0.75, 4).cone("wheat", (x, 0.7, z), 0.05, 0.01, 0.22, 5)
    m.done()
    m = Model("hill")
    m.ball("leaf", (0, 0, 0), (60, 22, 40), 2, 1.1).ball("leafLight", (22, 0, 6), (44, 15, 34), 2, 0.9)
    m.done()
    m = Model("claypit")
    for i in range(11):
        a = i * math.tau / 11
        m.ball("clay" if i % 2 else "daub", (2.1 * math.cos(a), 0.05, 2.1 * math.sin(a)), (1.3, 0.6 + (i % 3) * 0.15, 1.1), 1, 0.07)
    m.cone("clay", (0, 0.02, 0), 2.1, 2.0, 0.05, 11)
    m.ball("clay", (0.3, 0.15, 0.2), (1.5, 0.8, 1.3), 1, 0.08)
    m.done()


def places():
    m = Model("s_split")
    for z in (-0.6, 0.6):
        m.cone("oakDark", (-0.45, 0, z), 0.07, 0.06, 0.8, 6, (0, 0, -25)).cone("oakDark", (0.45, 0, z), 0.07, 0.06, 0.8, 6, (0, 0, 25))
    m.cone("oak", (0, 0.72, -1.1), 0.17, 0.15, 2.2, 7, (90, 0, 0))
    m.cone("oakDark", (1.3, 0, 0.3), 0.32, 0.28, 0.5, 8).cone("cut", (1.3, 0.5, 0.3), 0.26, 0.26, 0.02, 8)
    for i in range(9):
        m.box("cut", (rnd.uniform(-1.3, 1.3), 0.02, rnd.uniform(-1.2, 1.2)), (0.16, 0.03, 0.06), (0, rnd.uniform(0, 180), 0))
    m.done()
    m = Model("s_mix")
    m.cone("clay", (0, 0, 0), 1.45, 1.35, 0.1, 10).cone("daub", (0, 0.1, 0), 1.15, 1.1, 0.06, 10)
    for i in range(10):
        a = i * math.tau / 10
        m.ball("stone", (1.4 * math.cos(a), 0.1, 1.4 * math.sin(a)), (0.45, 0.32, 0.4), 1, 0.03)
    for i in range(10):
        m.box("thatch", (rnd.uniform(-.8, .8), 0.17, rnd.uniform(-.8, .8)), (0.3, 0.015, 0.02), (0, rnd.uniform(0, 180), 0))
    m.done()
    m = Model("s_rack")
    for x in (-1.3, 1.3):
        m.cone("oakDark", (x, 0, -0.35), 0.06, 0.05, 2.0, 6, (10, 0, 0)).cone("oakDark", (x, 0, 0.35), 0.06, 0.05, 2.0, 6, (-10, 0, 0))
    for y in (0.75, 1.3, 1.85):
        m.cone("oak", (1.5, y, 0), 0.045, 0.045, 3.0, 6, (0, 0, 90))
    m.done()
    m = Model("fire")
    for i in range(9):
        a = i * math.tau / 9
        m.ball("stone" if i % 2 else "stoneDark", (0.8 * math.cos(a), 0.12, 0.8 * math.sin(a)), (0.36, 0.28, 0.32), 1, 0.02)
    for i in range(5):
        m.cone("oakDark", (0.5 * math.cos(i * 1.257), 0.02, 0.5 * math.sin(i * 1.257)), 0.07, 0.05, 0.85, 6, (0, -math.degrees(i * 1.257), 55))
    m.cone("ember", (0, 0.02, 0), 0.4, 0.3, 0.06, 8)
    m.done()
    m = Model("flame")
    m.cone("flame", (0, 0, 0), 0.26, 0.0, 0.85, 6, (0, 0, 0), 0.02).cone("ember", (0.05, 0, 0.05), 0.15, 0.0, 0.55, 5)
    m.done()
    m = Model("pot")
    m.cone("daub", (0, 0, 0), 0.14, 0.27, 0.25, 8).cone("daub", (0, 0.25, 0), 0.27, 0.17, 0.2, 8).cone("clay", (0, 0.45, 0), 0.19, 0.2, 0.05, 8)
    m.done()
    m = Model("seat")
    m.cone("oakDark", (0.8, 0.2, 0), 0.2, 0.18, 1.6, 7, (0, 0, 90)).cone("cut", (-0.8, 0.2, 0), 0.15, 0.15, 0.01, 7, (0, 0, 90))
    m.done()


def creatures():
    m = Model("v_body")   # origin at the feet, limbs are separate so the game can swing them
    m.cone("hide", (0, 0.68, 0), 0.26, 0.17, 0.68, 7).cone("oakDark", (0, 0.92, 0), 0.235, 0.225, 0.07, 7)
    m.ball("skin", (0, 1.54, 0.01), (0.3, 0.34, 0.3), 1)
    m.ball("hair", (0, 1.62, -0.04), (0.35, 0.3, 0.33), 1, 0.01)
    m.box("skin", (0, 1.52, 0.16), (0.05, 0.07, 0.06)).box("black", (-0.065, 1.57, 0.145), (0.035, 0.045, 0.02)).box("black", (0.065, 1.57, 0.145), (0.035, 0.045, 0.02))
    m.done()
    m = Model("v_leg")
    m.cone("linen", (0, -0.62, 0), 0.07, 0.09, 0.64, 6).box("oakDark", (0, -0.66, 0.05), (0.13, 0.11, 0.26))
    m.done()
    m = Model("v_arm")
    m.cone("linen", (0, -0.28, 0), 0.065, 0.075, 0.3, 6).cone("skin", (0, -0.52, 0), 0.045, 0.055, 0.26, 6).ball("skin", (0, -0.55, 0), (0.12, 0.12, 0.12), 1)
    m.done()
    m = Model("goat")
    m.ball("white", (0, 0.62, 0), (0.42, 0.45, 0.85), 1, 0.02).ball("white", (0, 0.92, 0.5), (0.22, 0.26, 0.36), 1)
    for x in (-1, 1):
        for z in (-0.27, 0.27):
            m.cone("oakDark", (x * 0.13, 0, z), 0.035, 0.05, 0.5, 5)
        m.cone("stoneDark", (x * 0.06, 1.02, 0.44), 0.035, 0.005, 0.26, 5, (-35, 0, 0))
    m.cone("white", (0, 0.76, 0.6), 0.05, 0.005, 0.16, 5, (180, 0, 0))
    m.done()


def tools():
    m = Model("axe")   # grip at the origin, head at the top, blade towards +z
    m.cone("oak", (0, -0.12, 0), 0.028, 0.034, 0.68, 6)
    m.box("stone", (0, 0.47, 0.06), (0.05, 0.1, 0.24)).box("stoneDark", (0, 0.47, 0.2), (0.025, 0.14, 0.06))
    m.box("thatch", (0, 0.47, 0), (0.085, 0.12, 0.085))
    m.done()
    m = Model("hand")
    m.box("skin", (0, 0, 0), (0.09, 0.07, 0.12)).box("skin", (0.055, 0.01, 0.0), (0.03, 0.04, 0.07)).cone("linen", (0, 0, -0.04), 0.05, 0.075, 0.4, 6, (-90, 0, 0))
    m.done()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for f in (post, plank, palisade, thatch, wattle, daub, goods, nature, places, creatures, tools):
        f()
    os.makedirs(OUT, exist_ok=True)
    faces = 0
    for ob in bpy.context.scene.objects:
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        faces += len(ob.data.polygons)
        # Unity mirrors x when it reads an OBJ, so x is mirrored here once to cancel that out
        keep = ob.data.copy()
        ob.data.transform(Matrix.Diagonal((-1, 1, 1, 1)))
        ob.data.flip_normals()
        bpy.ops.wm.obj_export(filepath=os.path.join(OUT, ob.name + ".obj"), export_selected_objects=True, forward_axis="Y", up_axis="Z",
                              export_uv=False, export_materials=True, export_triangulated_mesh=True)
        ob.data = keep
    print("models", len(bpy.context.scene.objects), "faces", faces)
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args:
        for i, ob in enumerate(bpy.context.scene.objects):   # side by side, turned upright for Blender
            ob.matrix_world = Matrix.Translation(((i % 8) * 4, (i // 8) * 5, 0)) @ Matrix.Rotation(math.pi / 2, 4, "X")
        os.makedirs(args[0], exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.abspath(args[0]), "villages_models.blend"))


if __name__ == "__main__":
    main()
