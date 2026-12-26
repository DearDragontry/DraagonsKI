"""Builds the low-poly models of the game and writes one OBJ per model for Unity. The houses of the last epochs are in make_buildings.py, rocks in make_rocks.py.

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
    "thatch": "D8B45A", "thatchDark": "B08C40", "straw": "C8A24C", "reed": "8FA653", "clay": "9A6540", "daub": "C08A5A", "stone": "8C8F8A",
    "stoneDark": "63676A", "water": "4FA3B5", "skin": "D9A277", "hair": "4A3020", "hide": "A9794C", "linen": "D9CBA8",
    "ember": "F2B134", "flame": "F27A2B", "white": "EFE9DC", "wheat": "E3C35F", "black": "2A2420",
    "tile": "C2663F", "tileDark": "A24E31", "tileLight": "D07F55", "brick": "A08C96", "brickDark": "7F7480", "brickRed": "B0796C", "iron": "3B3D42", "glass": "B9CBD2", "marble": "C9C3B6", "ochre": "A8472E", "red": "C2352B", "lamp": "F7B24A", "lantern": "F7B24A", "beak": "E0A03A", "moss": "6C8A36",
    "slate": "5B6670", "slateDark": "49525C", "slateLight": "6E7A83", "turf": "6F9149", "turfDark": "658743", "ore": "8B4F38", "bronze": "B88242",
}

rnd = random.Random(7)
VARIANTS = ("", "b", "c")   # the game picks one of them per tree or roof panel, Art.Variant
UP = Vector((0, 1, 0))


def srgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1]


def mat(name):
    m = bpy.data.materials.get(name)
    if not m:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = srgb(PALETTE[name.split("_")[0]])
        b.inputs["Roughness"].default_value = 0.9
        if name in ("flame", "ember", "lamp", "lantern"):
            b.inputs["Emission Color"].default_value = srgb(PALETTE[name.split("_")[0]])
            b.inputs["Emission Strength"].default_value = 3
    return m


class Model:
    """Collects flat-shaded primitives. Coordinates are Unity style (x right, y up, z forward)."""

    def __init__(self, name):
        self.name, self.bm, self.mats = name, bmesh.new(), []
        self.uv, self.lit = self.bm.loops.layers.uv.new("UVMap"), self.bm.verts.layers.float_vector.new("lit")
        self.cards = 0

    def grain(self, faces, axis):
        """Writes the long direction of a part into the uv for the patterns of the shader; on the cut ends the place around their middle, moved by 10."""
        axis = Vector(axis).normalized()
        side = axis.orthogonal().normalized()
        up = axis.cross(side)
        flat = axis / sum(abs(x) for x in axis) * (-1 if axis.y < 0 else 1)
        for f in faces:
            f.normal_update()
            end, middle = abs(f.normal.dot(axis)) > 0.95, f.calc_center_median()
            for loop in f.loops:
                d = loop.vert.co - middle
                loop[self.uv].uv = (10 + d.dot(side), 10 + d.dot(up)) if end else (flat.x, flat.z)

    def _finish(self, verts, material, matrix, jitter, axis=None):
        if material not in self.mats:
            self.mats.append(material)
        idx = self.mats.index(material)
        for v in verts:
            v.co = matrix @ v.co
            if jitter:
                v.co += Vector([rnd.uniform(-jitter, jitter) for _ in range(3)])
        for f in {f for v in verts for f in v.link_faces}:
            f.material_index = idx
        if axis:
            self.grain({f for v in verts for f in v.link_faces}, matrix.to_3x3() @ Vector(axis))
        return self

    @staticmethod
    def _trs(pos, rot, scale):
        e = [math.radians(a) for a in rot]
        r = Matrix.Rotation(e[1], 4, "Y") @ Matrix.Rotation(e[0], 4, "X") @ Matrix.Rotation(e[2], 4, "Z")
        return Matrix.Translation(pos) @ r @ Matrix.Diagonal((*scale, 1))

    def box(self, material, pos, size, rot=(0, 0, 0), jitter=0.0):
        v = bmesh.ops.create_cube(self.bm, size=1)["verts"]
        return self._finish(v, material, self._trs(pos, rot, size), jitter, [float(x == size.index(max(size))) for x in range(3)])

    def cone(self, material, pos, r1, r2, h, n=6, rot=(0, 0, 0), jitter=0.0):
        """Cone or cylinder with its base at pos, pointing up before rotation."""
        v = bmesh.ops.create_cone(self.bm, cap_ends=True, segments=n, radius1=r1, radius2=max(r2, 0.0001), depth=h)["verts"]
        up = Matrix.Rotation(-math.pi / 2, 4, "X") @ Matrix.Translation((0, 0, h / 2))
        return self._finish(v, material, self._trs(pos, rot, (1, 1, 1)) @ up, jitter, (0, 0, 1))

    def ball(self, material, pos, size, sub=1, jitter=0.0, rot=(0, 0, 0)):
        v = bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=0.5)["verts"]
        return self._finish(v, material, self._trs(pos, rot, size), jitter)

    def card(self, material, root, up, side, normal):
        """Cut-out card "colour_mask" from its root along up. It is lit by the given normal on both sides, see Masks.cs for the shapes."""
        if material not in self.mats:
            self.mats.append(material)
        corners = ((-0.5, 0), (0.5, 0), (0.5, 1), (-0.5, 1))
        verts = [self.bm.verts.new(root + side * x + up * y) for x, y in corners]
        f = self.bm.faces.new(verts)
        f.material_index = self.mats.index(material)
        self.cards += 1
        for v, loop, (x, y) in zip(verts, f.loops, corners):
            v[self.lit] = normal.normalized()
            loop[self.uv].uv = (x + 0.5, y)

    def tube(self, material, points, radii, sides, flat=1.0):
        """Tapering tube along points, open at the base, which always starts inside the parent or the ground. Flat below 1 makes it thinner in z."""
        if material not in self.mats:
            self.mats.append(material)
        idx, rings = self.mats.index(material), []
        for i, p in enumerate(points):
            d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            q = UP.rotation_difference(d)
            rings.append([self.bm.verts.new(p + q @ Vector((math.cos(k * math.tau / sides), 0, math.sin(k * math.tau / sides) * flat)) * radii[i]) for k in range(sides)])
        faces = [(a[k], b[k], b[(k + 1) % sides], a[(k + 1) % sides]) for a, b in zip(rings, rings[1:]) for k in range(sides)]
        for i, f in enumerate(faces + [rings[-1]]):
            face = self.bm.faces.new(f)
            face.material_index = idx
            k = min(i // sides, len(points) - 2)
            self.grain([face], points[k + 1] - points[k])
        return self

    def solid(self, material, rings, axis=None):
        """Closed shape through rings of the same number of points."""
        if material not in self.mats:
            self.mats.append(material)
        rings = [[self.bm.verts.new(p) for p in ring] for ring in rings]
        n = len(rings[0])
        faces = [self.bm.faces.new((a[k], b[k], b[(k + 1) % n], a[(k + 1) % n])) for a, b in zip(rings, rings[1:]) for k in range(n)]
        faces += [self.bm.faces.new(rings[0]), self.bm.faces.new(rings[-1])]
        for f in faces:
            f.material_index = self.mats.index(material)
        if axis:
            self.grain(faces, axis)
        return self

    def bundles(self, place, count, courses, own, thick):
        """A coat of reed in overlapping courses. place(u, v, out) gives the point at u across, v up the slope (both 0 to 1) and out metres above it.
        Every bundle is thick and ragged at its lower end, where the dark cut stalks show, and runs flat under the course above."""
        self.mats += [m for m in ("thatch", "straw", "thatchDark") if m not in self.mats]
        for row in range(courses):
            n = count(row)
            low, high = row / courses, min(1.0, (row + 1.45) / courses)
            for i in range(n):
                a, b = i / n, (i + 1) / n
                v = low + own.uniform(-0.2, 0.06) / courses
                fat, color = thick * own.uniform(0.7, 1.15), "straw" if own.random() < 0.35 else "thatch"
                def ring(at, up, tuck=0.0):   # tucked in at the very end, like cut stalks
                    top, l, r = up * fat, a + (b - a) * tuck, b - (b - a) * tuck
                    return [place(x, at, y) for x, y in ((l, -0.03), (r, -0.03), (r, top * 0.72), (l + (r - l) * 0.68, top), (l + (r - l) * 0.32, top), (l, top * 0.72))]
                foot, top = ring(v, 0.62, own.uniform(0.08, 0.24)), ring(high, 0.12)
                self.solid(color, [foot, ring(v + 0.2 / courses, 1), top], place(a, high, 0) - place(a, v, 0))
                self.bm.faces.ensure_lookup_table()
                self.bm.faces[-2].material_index = self.mats.index("thatchDark")   # the cut ends of the stalks
        return self

    def slab(self, material, top, n, depth, own, low="clay"):
        """Wall of rammed or thrown clay, 1 m wide around z 0. top(x) is its upper edge. Uneven inside, straight at the edges, so neighbours meet."""
        xs = [-0.5 + i / n for i in range(n + 1)]
        rows = [0, 0.1, 0.36, 0.68, 1]
        for side in (1, -1):
            grid = [[Vector((x + (own.uniform(-0.05, 0.05) if 0 < i < n and 0 < j < 4 else 0), y * top(x),
                             side * (depth * (1.12 if j < 2 else 1) + (own.uniform(-0.018, 0.022) if 0 < i < n and j < 4 else 0)))) for i, x in enumerate(xs)] for j, y in enumerate(rows)]
            for j in range(4):
                for i in range(n):
                    q = grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]
                    for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + j) % 2 else ((q[0], q[1], q[3]), (q[1], q[2], q[3])):
                        self.face(low if j == 0 else material, t if side > 0 else t[::-1])
        edge = lambda i, y: [Vector((xs[i], y * top(xs[i]), z * depth * (1.12 if y < 0.2 else 1))) for z in (1, -1)]
        for i in range(n):
            a, b = edge(i, 1), edge(i + 1, 1)
            self.face(material, (a[0], b[0], b[1], a[1]))
        for i in (0, n):
            for y0, y1 in zip(rows, rows[1:]):
                a, b = edge(i, y0), edge(i, y1)
                self.face(material, (a[0], b[0], b[1], a[1]))
        return self

    def face(self, material, points):
        if material not in self.mats:
            self.mats.append(material)
        self.bm.faces.new([self.bm.verts.new(p) for p in points]).material_index = self.mats.index(material)

    def trunk(self, material, rings, n=7, turn=0.0):
        """Upright trunk through (x, y, z, radius) rings. They stay level, because the game stretches a post and would turn tilted ends into splinters."""
        return self.solid(material, [[Vector((x + r * math.cos(turn + k * math.tau / n), y, z + r * math.sin(turn + k * math.tau / n))) for k in range(n)] for x, y, z, r in rings], (0, 1, 0))

    def lathe(self, material, profile, n=8, flat=1.0):
        """Closed body through (height, radius) rings around the y axis; flat below 1 makes it thinner from front to back."""
        return self.solid(material, [[Vector((r * math.cos((k + 0.5) * math.tau / n), y, r * flat * math.sin((k + 0.5) * math.tau / n))) for k in range(n)] for y, r in profile], (0, 1, 0))

    def stretch(self, x, y, z):
        """For parts that the game scales to their slot: they are built in metres and divided by that scale here."""
        for v in self.bm.verts:
            v.co = Vector((v.co.x / x, v.co.y / y, v.co.z / z))
        return self

    def done(self):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(mat(m))
        ob = bpy.data.objects.new(self.name, me)
        ob["cards"] = self.cards
        bpy.context.scene.collection.objects.link(ob)
        return ob


def post():
    # unit post: 1 m long, 1 m thick; the game scales it to the slot. Grown, not turned: a little bent, with straight ends
    m = Model("post")
    m.trunk("oak", ((0, 0, 0, 0.5), (0.05, 0.3, -0.04, 0.48), (-0.04, 0.66, 0.05, 0.46), (0, 0.985, 0, 0.44)))
    m.cone("cut", (0, 0.985, 0), 0.4, 0.38, 0.015, 7)
    return m.done()


def plank():
    m = Model("plank")
    m.box("oak", (0, 0.5, 0), (0.26, 1, 0.1))
    m.box("cut", (0, 0.5, 0.052), (0.2, 0.9, 0.01))
    return m.done()


def wheel():
    """An eighth of the mill wheel around the x axis: two rims, the sole between them and two paddles. It stands on top, y is outwards."""
    m = Model("wheel")
    at = lambda a, r, x: Vector((x, math.cos(a) * r, math.sin(a) * r))
    step = math.tau / 16
    for k in (-1, 0):
        a, b = k * step, (k + 1) * step
        for x in (-0.45, 0.45):
            for lo, hi, half, color in ((1.36, 1.64, 0.04, "oak"),):
                c = [at(t, r, x + d) for d in (-half, half) for t, r in ((a, lo), (b, lo), (b, hi), (a, hi))]
                for q in ((0, 1, 2, 3), (7, 6, 5, 4), (3, 2, 6, 7), (4, 5, 1, 0)):
                    m.face(color, [c[i] for i in q])
        m.face("oakDark", [at(a, 1.4, -0.42), at(a, 1.4, 0.42), at(b, 1.4, 0.42), at(b, 1.4, -0.42)])
        m.face("oakDark", [at(b, 1.39, -0.42), at(b, 1.39, 0.42), at(a, 1.39, 0.42), at(a, 1.39, -0.42)])
        mid = (a + b) / 2
        m.box("cut" if k else "oak", at(mid, 1.58, 0), (0.86, 0.42, 0.05), (math.degrees(mid), 0, 0))
    m.done()


def palisade():
    # six trunks in the bark, pointed with the axe, no two alike, tied with withies; scaled to 2.36 x 2.7 m in the game
    m = Model("palisade")
    for i in range(6):
        x, h, r = (-0.417 + i / 6) * 2.36, 2.36 + rnd.uniform(-0.14, 0.16), rnd.uniform(0.168, 0.2)
        lean, back = rnd.uniform(-0.05, 0.05), rnd.uniform(-0.035, 0.035)
        bark = "oak_oakDark" if i in (1, 4) else "oakDark"
        turn, top = rnd.uniform(0, 1), (x + lean * 0.5, h, back, r * 0.88)
        m.trunk(bark, ((x, 0, back, r), (x + lean, h * 0.5, back + rnd.uniform(-0.03, 0.03), r * 0.96), top), 7, turn)
        m.trunk("cut", (top, (top[0] + rnd.uniform(-0.03, 0.03), h + rnd.uniform(0.3, 0.4), back + rnd.uniform(-0.03, 0.03), r * 0.12)), 7, turn)
    for y, z in ((0.75, 1), (0.8, -1), (1.72, -1), (1.78, 1)):
        m.tube("hide_wood", [Vector((-1.18 + k * 0.3933, y + 0.03 * (-1) ** k, z * (0.13 + 0.09 * (k % 2)))) for k in range(7)], (0.032,) * 7, 4)
    return m.stretch(2.36, 2.7, 1).done()


HUT = 2.4, 3.4   # radius and height, Plans.Hut


def thatch():
    # 1 m wide, 1 m along the slope, outside is +z; about 1.56 x 2.7 m in the game
    for v in VARIANTS:
        own = random.Random("thatch" + v)
        Model("thatch" + v).bundles(lambda u, t, out: Vector((u - 0.5, t, out)), lambda row: 9 + row % 2, 3, own, 0.1).done()
    # the cone of a hut: a ring of ten and above it one of five, each a piece of the cone itself, so they close without gaps
    r, h = HUT
    apex = Vector((0, h, 0))
    for name, angle, low, high, up in (("thatchLow", 36, 0.03, 0.56, 0.12), ("thatchTop", 72, 0.5, 0.97, 0.2)):
        foot, own = Vector((0, 0, r)), random.Random(name)
        slope = (apex - foot).normalized()
        normal = slope.cross(foot.cross(slope)).normalized() * -1
        normal = normal if normal.z > 0 else -normal
        size, start = (apex - foot).length * (high - low), foot.lerp(apex, low) + normal * up
        side = slope.cross(normal)

        def place(u, t, out):
            a, k = math.radians((u - 0.5) * angle), low + (high - low) * t
            d = Vector((math.sin(a), 0, math.cos(a)))
            n = Vector((d.x * normal.z, normal.y, d.z * normal.z))
            p = d * r * (1 - k) + UP * h * k + n * (up + out) - start
            return Vector((p.dot(side), p.dot(slope) / size, p.dot(normal)))
        Model(name).bundles(place, lambda row: angle // 6 - row * (angle // 36), 3, own, 0.1).done()


# Upper edges of the wall panels in 0 to 1. A and B climb with the roof towards the ridge, B leaves a hole for the smoke under it. Heights in Plans.Longhouse.
TOPS = {"": lambda x: 1, "A": lambda x: 0.576 + 0.424 * (x + 0.5), "B": lambda x: min(0.7 + 0.298 * (x + 0.5), 0.9)}


def wattle():
    for name, top in TOPS.items():
        m = Model("wattle" + name)
        for i in range(5):
            x = -0.42 + i * 0.21
            m.cone("oakDark", (x, 0, 0), 0.025, 0.022, top(x), 5)
        rows, bend = 17 if name else 11, {-0.5: 0, -0.42: 1, -0.21: -1, 0: 1, 0.21: -1, 0.42: 1, 0.5: 0}
        for row in range(rows):   # rods run in front of one stake and behind the next
            y = (row + 0.5) / rows
            xs = [x for x in bend if top(x) >= y + 0.03]
            if len(xs) > 1:
                m.tube("hide_wood" if row % 3 else "oak", [Vector((x, y, bend[x] * (1 if row % 2 else -1) * 0.034)) for x in xs], (0.42 / rows,) * len(xs), 4)
        m.done()


def daub():
    for name, top in TOPS.items():
        own, tall = random.Random("daub" + name), {"": 1.9, "A": 3.3, "B": 4.7}[name]
        m = Model("daub" + name).slab("daub", top, 4, 0.1, own)
        for i in range(4):   # chopped straw shows in the clay
            x = own.uniform(-0.4, 0.4)
            m.box("straw", (x, own.uniform(0.2, 0.85) * top(x), 0.112), (0.1, 0.018 / tall * 1.9, 0.012), (0, 0, own.uniform(-25, 25)))
        m.done()
    # The dome of the oven: seven pieces around, four on top. Origin of a piece at its lower edge, outside is +z.
    for name, angle, profile in (("daubLow", 360 / 7, ((0, 1.1), (0.28, 1.07), (0.55, 0.98), (0.76, 0.86))), ("daubTop", 90, ((0.72, 0.89), (0.94, 0.72), (1.1, 0.48), (1.19, 0.14)))):
        own, m, n = random.Random(name), Model(name), 4 if angle < 60 else 5
        y0, r0 = profile[0]
        grid = [[Vector((math.sin(a) * k, y - y0, math.cos(a) * k - r0)) for i in range(n + 1) for a, k in ((math.radians(angle * (i / n - 0.5)), r + (own.uniform(-0.025, 0.025) if 0 < i < n else 0)),)] for y, r in profile]
        inside = lambda p: Vector((p.x * 0.86, p.y - 0.02, (p.z + r0) * 0.86 - r0))
        for j in range(3):
            for i in range(n):
                q = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
                m.face("clay" if j == 0 and name == "daubLow" else "daub", q)
                m.face("clay", [inside(p) for p in q][::-1])
        rim = [row[0] for row in grid] + grid[-1][1:] + [row[-1] for row in grid[-2::-1]]
        for a, b in zip(rim, rim[1:]):
            m.face("daub", (a, b, inside(b), inside(a)))
        m.stretch(1, 0.5, 1).done()


def goods():
    m = Model("i_log")
    m.cone("oakDark", (0, 0, -0.5), 0.11, 0.1, 1, 7, (90, 0, 0)).cone("cut", (0, 0, 0.5), 0.085, 0.085, 0.01, 7, (90, 0, 0))
    m.done()
    m = Model("i_post")
    m.box("oak", (0, 0, 0), (0.16, 0.16, 1.1)).box("cut", (0, 0.082, 0), (0.13, 0.01, 1.05))
    m.done()
    m = Model("i_rods")
    for i in range(7):
        m.cone("hide_wood" if i % 2 else "oak", (rnd.uniform(-.07, .07), rnd.uniform(-.05, .05), -0.55), 0.018, 0.01, 1.1, 5, (90 + rnd.uniform(-3, 3), rnd.uniform(-3, 3), 0))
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
    m, own = Model("i_grain"), random.Random(4)   # a sheaf, its ears at one end
    m.cone("thatch", (0, 0, -0.5), 0.12, 0.06, 0.45, 7, (90, 0, 0)).cone("thatch", (0, 0, -0.05), 0.06, 0.12, 0.35, 7, (90, 0, 0)).cone("oakDark", (0, 0, -0.08), 0.075, 0.075, 0.05, 7, (90, 0, 0))
    for i in range(12):
        a, far = i * 2.4, 0.115 * math.sqrt((i + 0.5) / 12)
        m.cone("wheat", (far * math.cos(a), far * math.sin(a), 0.24), 0.034, 0.008, own.uniform(0.24, 0.34), 5, (90 - 70 * far * math.sin(a), 70 * far * math.cos(a), 0))
    m.done()


def nature():
    m = Model("stump")
    m.cone("oakDark", (0, 0, 0), 0.34, 0.24, 0.4, 7).cone("cut", (0, 0.4, 0), 0.22, 0.22, 0.02, 7)
    m.done()
    m = Model("reeds")
    for i in range(26):
        x, z, h = rnd.uniform(-.7, .7), rnd.uniform(-.7, .7), rnd.uniform(1.5, 2.3)
        r = (rnd.uniform(-7, 7), 0, rnd.uniform(-7, 7))
        m.cone("reed" if i % 3 else "leafLight", (x, 0, z), 0.03, 0.006, h, 4, r)
        if i % 3 == 0:
            m.cone("hide", (x - math.sin(math.radians(r[2])) * h * .85, h * 0.85, z + math.sin(math.radians(r[0])) * h * .85), 0.045, 0.04, 0.24, 5, r)
    own = random.Random(3)
    for i in range(14):   # leaves cut out of cards between the stalks
        a, lean = own.uniform(0, math.tau), Vector((own.uniform(-.2, .2), 1, own.uniform(-.2, .2)))
        m.card("reed_blade" if i % 3 else "leafLight_blade", Vector((own.uniform(-.65, .65), 0, own.uniform(-.65, .65))), lean * own.uniform(1.3, 1.9),
               Vector((math.cos(a), 0, math.sin(a))) * 0.6, UP * 0.8 + Vector((lean.x, 0, lean.z)))
    m.done()
    m = Model("wheat")
    for i in range(12):
        x, z = rnd.uniform(-.45, .45), rnd.uniform(-.45, .45)
        for k in range(2):   # three stalks with their ears on every card
            a = i * 1.3 + k * 1.5
            m.card("wheat_wheat", Vector((x, 0, z)), Vector((math.sin(i * 2) * 0.06, 0.86 + (i % 4) * 0.05, math.cos(i * 2) * 0.06)), Vector((math.cos(a), 0, math.sin(a))) * 0.42, UP)
    m.done()
    m = Model("claypit")
    m.cone("clay", (0, 0.01, 0), 2.0, 1.9, 0.04, 12).cone("oakDark_daub", (0.1, 0.05, 0.1), 1.25, 1.2, 0.015, 9).cone("stoneDark_plain", (0.35, 0.065, 0.2), 0.55, 0.52, 0.01, 7)
    for i in range(15):
        a, big = i * math.tau / 15, (0.75, 1.15, 0.95, 1.25, 0.8)[i % 5]
        m.ball("daub" if i % 3 == 1 else "clay", ((2.0 + 0.12 * (i % 2)) * math.cos(a), 0.02, (2.0 + 0.12 * (i % 2)) * math.sin(a)), (1.05 * big, 0.62 * big, 0.8 * big), 2, 0, (0, -math.degrees(a) + 90, 0))
    m.ball("daub", (-0.95, 0.08, -0.5), (0.9, 0.5, 0.75), 2).ball("clay", (-0.55, 0.08, -0.95), (0.6, 0.36, 0.55), 2)
    m.cone("oak", (-0.95, 0.1, -0.45), 0.03, 0.024, 1.15, 6, (14, 20, -16)).box("oakDark", (-0.95, 0.22, -0.45), (0.13, 0.26, 0.035), (14, 20, -16))
    m.cone("thatchDark", (1.05, 0.05, -0.75), 0.2, 0.29, 0.28, 9).cone("thatch", (1.05, 0.31, -0.75), 0.3, 0.3, 0.035, 9).ball("clay", (1.05, 0.33, -0.75), (0.5, 0.26, 0.5), 1)
    m.done()


# One rule per species. A branch of level n splits into smaller copies of itself: (place along the branch, angle to it in degrees, length ratio, radius ratio).
# "sides", "bends" (pieces per branch) and "wild" (how crooked) go by level, "droop" pulls the direction down (below 0: up), "twist" turns the copies around the branch.
OAK = dict(levels=4, length=2.95, trunk=1.18, radius=0.34, taper=0.72, sides=(7, 5, 4, 3, 3), bends=(3, 2, 2, 1, 1), wild=(5, 13, 16, 16, 16), twist=137, droop=(0, -0.12, -0.28, -0.22, -0.1),
           copies=((1, 20, 0.74, 0.74), (0.97, 50, 0.62, 0.66), (0.84, 60, 0.58, 0.58)), bark=("oakDark",) * 5,
           leaf=(1.05, 0.8, 1.05), colors=("leaf", "leaf", "leafLight"), height=5.5, clear=1.83)
BIRCH = dict(levels=4, length=3.1, radius=0.17, taper=0.8, sides=(6, 5, 3, 3, 3), bends=(2, 2, 1, 1, 1), wild=(2, 4, 8, 10, 10), twist=180, droop=(0, 0, 0, 0.12, 0.4),
             copies=((1, 6, 0.64, 0.8), (0.97, 36, 0.38, 0.5), (0.86, 42, 0.36, 0.45)), bark=("white_birch", "white_birch", "white_birch", "oakDark", "oakDark"),
             leaf=(0.78, 1.0, 0.78), colors=("leafLight", "leafLight", "leaf"), height=5.7, clear=1.85)
HAZEL = dict(levels=3, length=1.0, radius=0.035, taper=0.75, sides=(4, 3, 3, 3), bends=(2, 1, 1, 1), wild=(5, 8, 10, 10), twist=120, droop=(0, 0, 0, 0.1),
             copies=((1, 14, 0.72, 0.8), (0.9, 38, 0.66, 0.7)), bark=("hide_wood",) * 4,
             leaf=(0.56, 0.44, 0.56), colors=("leafLight", "leaf"), height=2.5, clear=0)


def turned(d, angle, around):
    """d tilted by an angle, the tilt direction turned around d; both in degrees."""
    side = d.orthogonal().normalized()
    side.rotate(Matrix.Rotation(math.radians(around), 3, d))
    return (d * math.cos(math.radians(angle)) + side * math.sin(math.radians(angle))).normalized()


class Fractal(Model):
    """A model that grows by one rule used again on every branch. Its tips are where the foliage sits."""

    def __init__(self, name, seed):
        super().__init__(name)
        self.rnd, self.tips = random.Random(seed), []
        self.far, self.balls = Model(name + "_far"), 0   # the same tree for far away: thick wood, and a third of the foliage in bigger pieces

    def tube(self, material, points, radii, sides, flat=1.0):
        if sides > 4:
            self.far.tube(material, points, radii, max(sides - 2, 4), flat)
        return super().tube(material, points, radii, sides, flat)

    def card(self, material, root, up, side, normal):
        super().card(material, root, up, side, normal)
        if self.cards % 3 == 0:
            self.far.card(material, root - up * 0.15, up * 1.35, side * 1.4, normal)

    def ball(self, material, pos, size, *rest):
        self.balls += 1
        if self.balls % 3 == 0:
            self.far.ball(material, pos, [x * 1.5 for x in size], *rest)
        return super().ball(material, pos, size, *rest)

    def branch(self, s, pos, d, length, radius, level=0, turn=0.0):
        r, n = self.rnd, s["bends"][level]
        points, last = [pos], level == s["levels"]
        for i in range(n):
            d = turned(d, r.uniform(0.3, 1) * s["wild"][level], r.uniform(0, 360))
            d = (d - UP * s["droop"][level]).normalized()
            points.append(points[-1] + d * length / n * (s.get("trunk", 1) if level == 0 else 1))
        end = radius * (0.35 if last else s["taper"])
        if last and s.get("bough"):   # the last split is the needles themselves
            self.needles("leafLight" if len(self.tips) % 5 == 0 else "leaf", pos.lerp(points[-1], 0.5), d, length * 0.62 + 0.07)
            self.tips.append((points[-1], d))
            return
        self.tube(s["bark"][level], points, [radius + (end - radius) * i / n for i in range(n + 1)], s["sides"][level])
        if last:
            self.tips.append((points[-1], d))
            return
        for k, (at, angle, longer, thicker) in enumerate(s["copies"]):
            x = at * n
            i = min(int(x), n - 1)
            start = points[i].lerp(points[i + 1], x - i) - d * radius * 0.35 * (at == 1)
            self.branch(s, start, turned(d, angle * r.uniform(0.85, 1.15), turn + k * s["twist"] + r.uniform(-18, 18)),
                        length * longer * r.uniform(0.88, 1.12), radius * thicker, level + 1, turn + 80)

    def foliage(self, s):
        """Leaf cards around every tip, and a small faceted core in every second one, so the crown stays full."""
        r, middle = self.rnd, sum((p for p, _ in self.tips), Vector()) / len(self.tips)
        floor = min(p.y for p, _ in self.tips) - 0.1   # nothing hangs into the player's view
        for i, (p, d) in enumerate(self.tips):
            k, color = r.uniform(0.85, 1.2), s["colors"][i % len(s["colors"])]
            if i % 2:
                self.ball(color, p, [x * k * 0.52 for x in s["leaf"]], 1, 0, (r.uniform(-20, 20), r.uniform(0, 360), r.uniform(-20, 20)))
            for c in range(5):
                out = turned(d, r.uniform(20, 100), c * 72 + r.uniform(-30, 30))
                if out.y < 0.1:
                    out = Vector((out.x, 0.1 - out.y, out.z)).normalized()
                side = turned(out, 90, r.uniform(0, 360))
                side.y *= 0.4
                size = s["leaf"][0] * k * r.uniform(0.85, 1.05)
                root = p - out * size * 0.15
                root.y = max(root.y, floor + abs(side.y) * size / 2)
                self.card((color if c else "leafLight") + "_broad", root, out * size, side * size, root + out * size - middle + UP * 0.4)

    def needles(self, material, p, d, size):
        """A flat bough: two cut-out twigs of needles, and in every second one a slim core of eight faces."""
        side = d.cross(UP).normalized() if abs(d.y) < 0.95 else Vector((1, 0, 0))
        up = side.cross(d) * self.rnd.uniform(0.35, 0.5)
        a, b = d * 1.0, side * 0.45
        for k, across in enumerate((side, (side * 0.5 + side.cross(d)).normalized())):
            self.card(material + "_needle", p - d * size * 1.2, d * size * 2.7, across * size * 1.7, Vector((p.x, 0, p.z)).normalized() + UP * 0.9)
        if len(self.tips) % 2:
            return
        ring = [self.bm.verts.new(p + v * size * self.rnd.uniform(0.85, 1.15)) for v in (a, b, -a, -b)]
        ends = [self.bm.verts.new(p + v * size) for v in (up, -up)]
        if material not in self.mats:
            self.mats.append(material)
        for e in ends:
            for k in range(4):
                self.bm.faces.new((ring[k], ring[(k + 1) % 4], e)).material_index = self.mats.index(material)

    def fit(self, height, clear):
        """Scales the tree to its height and checks that no branch hangs at eye height beside the trunk."""
        k = height / max(v.co.y for v in self.bm.verts)
        for v in (*self.bm.verts, *self.far.bm.verts):
            v.co *= k
        low = min((v.co.y for v in self.bm.verts if v.co.xz.length > 0.5), default=height)
        faces = sum(len(f.verts) - 2 for f in self.bm.faces)
        assert low >= clear and faces <= 3000, (self.name, low, faces)
        print(self.name, "triangles", faces, "tips", len(self.tips), "lowest branch", round(low, 2), "far", sum(len(f.verts) - 2 for f in self.far.bm.faces))
        if clear:   # bushes are small enough
            self.far.done()
        return self.done()


def pine(name, seed):
    """Whorls: the top of a pine is a smaller pine. Every limb of a whorl splits twice more."""
    m = Fractal(name, seed)
    r = m.rnd
    limb = dict(levels=2, taper=0.7, sides=(4, 3, 3), bends=(2, 1, 1), wild=(4, 6, 8), twist=180, droop=(0.08, 0.04, 0.03),
                copies=((0.95, 6, 0.72, 0.75), (0.55, 46, 0.72, 0.6), (0.53, 46, 0.72, 0.6)), bark=("oakDark",) * 3, bough=True)

    def top(base, length, radius, turn, level):
        tip = base + turned(UP, r.uniform(0, 2), r.uniform(0, 360)) * length
        m.tube("oakDark", [base, tip], [radius, radius * 0.78], 6 if level < 2 else 4)
        if level == 6:
            m.cone("leaf", tip - UP * 0.45, 0.2, 0, 0.75, 5)
            return
        n = (0, 6, 5, 5, 5, 4)[level]
        if level:
            for i in range(n):
                m.branch(limb, base, turned(UP, r.uniform(68, 78), turn + i * 360 / n + r.uniform(-9, 9)), (0, 1.0, 0.84, 0.68, 0.51, 0.34)[level] * r.uniform(0.9, 1.1), radius * 0.45)
        top(tip - UP * radius * 0.3, length * (0.19 if level == 0 else 0.93 if level < 5 else 0.55), radius * 0.8, turn + 31, level + 1)

    top(Vector((0, 0, 0)), 3.7, 0.2, r.uniform(0, 360), 0)
    return m.fit(5.75, 1.85)


def trees():
    for i, v in enumerate(VARIANTS):
        for name, s, stems in (("tree1", OAK, 1), ("tree2", BIRCH, 1), ("hazel", HAZEL, 7)):
            m = Fractal(name + v, 100 * i + len(name) + stems + s["levels"] * (name[-1] == "1"))
            for k in range(stems):   # hazel splits at the root already
                d = UP if stems == 1 else turned(UP, m.rnd.uniform(10, 32), k * 360 / stems + m.rnd.uniform(-15, 15))
                m.branch(s, d * Vector((1, 0, 1)) * 0.2, d, s["length"], s["radius"], 0, m.rnd.uniform(0, 360))
            m.foliage(s)
            m.fit(s["height"], s["clear"])
        pine("pine" + v, 40 + i)


def places():
    m = Model("s_split")
    for z in (-0.6, 0.6):
        m.cone("oakDark", (-0.45, 0, z), 0.07, 0.06, 0.8, 6, (0, 0, -25)).cone("oakDark", (0.45, 0, z), 0.07, 0.06, 0.8, 6, (0, 0, 25))
    m.cone("oak", (0, 0.72, -1.1), 0.17, 0.15, 2.2, 7, (90, 0, 0))
    m.cone("oakDark", (1.3, 0, 0.3), 0.32, 0.28, 0.5, 8).cone("cut", (1.3, 0.5, 0.3), 0.26, 0.26, 0.02, 8)
    for i in range(9):
        m.box("cut", (rnd.uniform(-1.3, 1.3), 0.02, rnd.uniform(-1.2, 1.2)), (0.16, 0.03, 0.06), (0, rnd.uniform(0, 180), 0))
    m.box("black", (0.02, 0.885, -0.15), (0.03, 0.03, 1.9))   # the split, two wedges in it
    for z in (-0.75, -0.3):
        m.box("cut", (0.02, 0.95, z), (0.05, 0.16, 0.13), (0, 0, 6))
    m.cone("oak", (1.3, 0.53, 0.3), 0.022, 0.03, 0.62, 6, (0, 30, -38)).ball("stone", (1.33, 0.55, 0.32), (0.07, 0.2, 0.26), 1, 0, (20, 30, -38))   # an axe left in the block
    m.cone("oak", (-1.25, 0.05, 0.75), 0.035, 0.03, 0.4, 6, (90, 35, 0)).cone("oakDark", (-1.03, 0.09, 1.0), 0.1, 0.1, 0.24, 8, (90, 35, 0))   # mallet
    for i in range(14):
        a, r = i * 2.4, 0.25 + 0.05 * i
        m.box("cut" if i % 3 else "oak", (1.25 + r * math.cos(a), 0.015 + 0.012 * (i % 3), 0.45 + r * math.sin(a)), (0.17 - 0.006 * i, 0.02, 0.05), (i * 7 % 20 - 10, i * 67, 0))
    m.done()
    m = Model("s_mix")
    m.cone("clay", (0, 0, 0), 1.45, 1.35, 0.1, 10).cone("daub", (0, 0.1, 0), 1.15, 1.1, 0.06, 10)
    for i in range(10):
        a = i * math.tau / 10
        m.ball("stone", (1.4 * math.cos(a), 0.1, 1.4 * math.sin(a)), (0.45, 0.32, 0.4), 1, 0.03)
    for i in range(10):
        m.box("thatch", (rnd.uniform(-.8, .8), 0.17, rnd.uniform(-.8, .8)), (0.3, 0.015, 0.02), (0, rnd.uniform(0, 180), 0))
    for i in range(7):   # trodden by feet: wet hollows
        a = i * 2.4
        m.cone("clay_plain", (0.33 * math.sqrt(i) * math.cos(a), 0.155, 0.33 * math.sqrt(i) * math.sin(a)), 0.13, 0.11, 0.012, 7)
    m.cone("daub", (1.75, 0, 1.0), 0.12, 0.23, 0.21, 8).cone("daub", (1.75, 0.21, 1.0), 0.23, 0.16, 0.16, 8).cone("clay", (1.75, 0.37, 1.0), 0.175, 0.185, 0.04, 8).cone("stoneDark_plain", (1.75, 0.405, 1.0), 0.14, 0.14, 0.01, 8)   # water
    for i in range(3):   # straw in sheaves
        m.cone("thatch", (-1.75 + 0.3 * (i % 2), 0, 0.75 + 0.3 * i), 0.15, 0.07, 0.42, 7, (0, i * 50, 7)).cone("wheat", (-1.75 + 0.3 * (i % 2) - 0.05, 0.4, 0.75 + 0.3 * i), 0.07, 0.17, 0.26, 7, (0, i * 50, 7)).cone("oakDark", (-1.75 + 0.3 * (i % 2) - 0.05, 0.37, 0.75 + 0.3 * i), 0.082, 0.082, 0.035, 7, (0, i * 50, 7))
    m.cone("oak", (0.55, 0.12, -0.35), 0.03, 0.026, 1.35, 6, (28, 60, 0)).box("oak", (0.6, 0.2, -0.32), (0.2, 0.34, 0.035), (28, 60, 0))   # paddle
    m.done()
    m = Model("s_rack")
    for x in (-1.3, 1.3):
        m.cone("oakDark", (x, 0, -0.35), 0.06, 0.05, 2.0, 6, (10, 0, 0)).cone("oakDark", (x, 0, 0.35), 0.06, 0.05, 2.0, 6, (-10, 0, 0))
    for y in (0.75, 1.3, 1.85):
        m.cone("oak", (1.5, y, 0), 0.045, 0.045, 3.0, 6, (0, 0, 90))
        for x in (-1.3, 1.3):   # tied, not nailed
            m.box("thatch", (x, y, 0), (0.11, 0.05, 0.15), (0, 0, 38)).box("thatch", (x, y, 0), (0.11, 0.05, 0.15), (0, 0, -38))
    for x in (-1.3, 1.3):
        m.cone("thatch", (x, 1.88, 0), 0.075, 0.075, 0.1, 7)
    for i in range(3):   # reed that waits its turn, tied in bundles, leaning on the end
        m.cone("reed", (1.62 + 0.17 * i, 0, 0.35 - 0.3 * i), 0.1, 0.06, 1.3 - 0.1 * i, 7, (-8, 10 * i, 9)).cone("thatchDark", (1.55 + 0.17 * i, 0.5, 0.28 - 0.3 * i), 0.09, 0.088, 0.05, 7, (-8, 10 * i, 9))
    for i in range(8):
        m.box("reed" if i % 2 else "thatchDark", (-1.0 + 0.3 * i, 0.012, 0.35 * math.sin(i * 2.4)), (0.5, 0.014, 0.018), (0, i * 53, 0))
    m.done()
    # What makes a finished oven and well complete. The buildings themselves are made of parts, see Plans.cs.
    m = Model("d_oven")   # the mouth is where the seventh of the ring is missing
    m.ball("clay_daub", (0, 0.16, 0), (1.76, 2.0, 1.76), 2)
    m.cone("clay_daub", (0, 1.1, 0), 0.36, 0.2, 0.36, 8).cone("black", (0, 1.455, 0), 0.14, 0.14, 0.012, 8)   # smoke hole
    a = math.radians(5 * 360 / 7)
    out, side, turn = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a))), math.degrees(math.atan2(math.cos(a), math.sin(a)))
    at = lambda o, s, y: tuple(out * o + side * s + Vector((0, y, 0)))
    m.ball("black", at(0.83, 0, 0.1), (0.68, 0.98, 0.24), 2, 0, (0, turn, 0))   # soot and dark
    for i in range(7):   # arch of stones
        t = math.pi * i / 6
        m.ball("stone" if i % 2 else "stoneDark", at(0.93 - 0.1 * math.sin(t), 0.41 * math.cos(t), 0.1 + 0.55 * math.sin(t)), (0.24, 0.21, 0.26), 1, 0, (0, turn, i * 30))
    m.box("stone", at(1.02, 0, 0.04), (0.8, 0.09, 0.36), (0, turn, 0))   # hearth stone with embers
    for i in range(6):
        m.ball("ember" if i % 2 else "flame", at(0.95 + 0.05 * (i % 3), -0.23 + 0.092 * i, 0.105), (0.1, 0.07, 0.09), 1)
    for i in range(3):
        m.cone("oakDark", at(0.93, -0.16 + 0.16 * i, 0.12), 0.035, 0.03, 0.34, 6, (72, turn + 24 * (i - 1), 0))
    for i in range(6):   # firewood
        m.cone("oak", at(0.72 + 0.17 * (i % 3) + 0.08 * (i // 3), 0.8, 0.075 + 0.14 * (i // 3)), 0.075, 0.07, 0.5, 6, (90, turn + 90, 0))
    m.cone("oak", at(1.12, -0.62, 0), 0.024, 0.024, 1.25, 6, (-24, turn, 0)).box("cut", at(0.61, -0.62, 1.17), (0.26, 0.3, 0.03), (-24, turn, 0))   # peel for the bread
    m.done()
    m = Model("d_well")
    m.cone("stoneDark_plain", (0, 0.42, 0), 0.8, 0.8, 0.02, 8)   # dark water
    m.cone("thatch", (-0.16, 2.4, 0), 0.128, 0.128, 0.32, 9, (0, 0, -90))   # rope around the beam
    m.cone("thatch", (0.1, 1.66, 0), 0.02, 0.02, 0.78, 6)
    def bucket(x, y, z, turn):
        m.cone("oak", (x, y, z), 0.15, 0.19, 0.3, 9, (0, turn, 0)).cone("cut", (x, y + 0.298, z), 0.165, 0.165, 0.008, 9, (0, turn, 0)).cone("stoneDark_plain", (x, y + 0.302, z), 0.15, 0.15, 0.008, 9)
        for h, r in ((0.05, 0.163), (0.21, 0.186)):
            m.cone("thatchDark", (x, y + h, z), r, r + 0.004, 0.035, 9, (0, turn, 0))
    bucket(0.1, 1.27, 0, 0)
    for s in (-1, 1):
        m.cone("thatch", (0.1 + s * 0.18, 1.55, 0), 0.014, 0.014, 0.21, 5, (0, 0, s * 58))
    bucket(0.45, 0, 1.22, 20)
    m.box("oakDark", (-0.35, 0.05, 1.3), (0.8, 0.1, 0.3), (0, 6, 0))   # step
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
    m.cone("daub", (0, 0, 0), 0.14, 0.27, 0.25, 8).cone("daub", (0, 0.25, 0), 0.27, 0.17, 0.2, 8).cone("clay", (0, 0.45, 0), 0.19, 0.2, 0.05, 8).cone("black", (0, 0.497, 0), 0.155, 0.155, 0.006, 8)
    m.done()
    m = Model("seat")
    m.cone("oakDark", (0.8, 0.2, 0), 0.2, 0.18, 1.6, 7, (0, 0, 90)).cone("cut", (-0.8, 0.2, 0), 0.15, 0.15, 0.01, 7, (0, 0, 90))
    m.done()


def hearth(m, x, z, r):
    for i in range(8):
        a = i * math.tau / 8
        m.ball("stone" if i % 3 else "stoneDark", (x + r * math.cos(a), 0.05, z + r * math.sin(a)), (0.24, 0.2, 0.22), 1, 0.012)
    m.cone("stoneDark_plain", (x, 0, z), r * 0.85, r * 0.8, 0.03, 8)
    for i in range(3):
        m.cone("oakDark", (x + 0.22 * math.cos(i * 2.1), 0.05, z + 0.22 * math.sin(i * 2.1)), 0.04, 0.035, 0.42, 5, (0, -math.degrees(i * 2.1), 62))
        m.ball("ember", (x + 0.09 * math.cos(i * 2.1 + 1), 0.05, z + 0.09 * math.sin(i * 2.1 + 1)), (0.11, 0.07, 0.1), 1)


def homes():
    # What moves in when a house is finished, see SiteView.MoveIn. Lengths follow Plans.Longhouse: bays of 3 m, ridge at 4.85, walls at 3 m.
    m = Model("d_bay")   # origin in the middle of a bay
    for i in range(4):   # the ridge: rolls of reed, held down by crossed sticks
        z = -1.5 + 0.75 * i
        m.cone("thatch" if i % 2 else "straw", (rnd.uniform(-.02, .02), 4.98, z - 0.03), 0.23, 0.21, 0.81, 7, (90, 0, 0))
        for s in (-1, 1):
            low, high = Vector((s * 0.62, 4.5, z + 0.36 + s * 0.05)), Vector((-s * 0.2, 5.42 + rnd.uniform(-.06, .06), z + 0.36 + s * 0.05))
            m.tube("oakDark", [low, high], (0.035, 0.028), 5)
    for s in (-1, 1):   # beds along both walls
        for x in (2.0, 2.75):
            for z in (-1.15, 1.15):
                m.cone("oakDark", (s * x, 0, z), 0.05, 0.045, 0.4, 5)
        for i in range(4):
            m.box("oak", (s * (1.98 + 0.25 * i), 0.42, 0), (0.23, 0.05, 2.75 + 0.1 * (i % 2)))
        m.box("hide_fur" if s > 0 else "oak_fur", (s * 2.36, 0.47, -0.25), (0.86, 0.05, 1.7), (0, s * 4, 0)).box("hide_fur" if s > 0 else "oak_fur", (s * 1.93, 0.36, -0.3), (0.04, 0.26, 1.5), (0, s * 4, 0))
        m.ball("linen", (s * 2.4, 0.55, 0.95), (0.6, 0.18, 0.34), 1)
    m.done()

    m = Model("d_home")   # origin on the ground in the middle of the gable with the door, which is between x 0 and 1.5; outside is -z
    m.solid("daub", [[Vector((x, y, z)) for x, y in ((0.02, 2.2), (1.5, 2.2), (1.5, 3.3), (0.52, 4.23), (0.02, 4.23))] for z in (0.1, -0.1)])
    m.box("oak", (0.75, 2.12, 0), (1.72, 0.17, 0.3))
    for i in range(4):   # the hide in front of the door, drawn aside
        m.box("hide_fur" if i % 2 else "hide", (1.42 - 0.12 * i, 1.12 + 0.03 * i, -0.17 - 0.035 * (i % 2)), (0.135, 1.84 - 0.07 * i, 0.03), (0, 24 * (-1) ** i, -1.5 * i))
    m.box("thatchDark", (1.24, 1.05, -0.19), (0.54, 0.05, 0.12), (0, 0, 4))
    m.box("white_plain", (0.75, 2.62, -0.14), (0.17, 0.3, 0.09), (-6, 0, 0)).box("white_plain", (0.75, 2.43, -0.16), (0.11, 0.18, 0.09), (-6, 0, 0))   # skull and horns of an aurochs
    for s in (-1, 1):
        m.tube("stoneDark_plain", [Vector((0.75 + s * x, y, z)) for x, y, z in ((0.07, 2.72, -0.14), (0.3, 2.74, -0.18), (0.42, 2.92, -0.24), (0.38, 3.08, -0.27))], (0.05, 0.043, 0.027, 0.006), 5)
        m.box("black", (0.75 + s * 0.05, 2.62, -0.187), (0.04, 0.05, 0.02), (-6, 0, 0))
    for row in range(4):   # firewood
        for i in range(5 - row):
            x = 1.86 + 0.225 * i + 0.1125 * row
            m.cone("oakDark" if (row + i) % 3 else "white_birch", (x, 0.11 + 0.19 * row, -0.62), 0.11, 0.105, 0.5, 6, (90, 0, rnd.uniform(0, 60))).cone("cut", (x, 0.11 + 0.19 * row, -0.63), 0.09, 0.09, 0.012, 6, (90, 0, 0))
    m.cone("oak", (-2.5, 0.36, -0.42), 0.16, 0.15, 1.7, 7, (0, 0, -90))   # a log to sit on
    for x in (-2.2, -1.1):
        m.cone("oakDark", (x, 0, -0.42), 0.14, 0.12, 0.26, 6)
    m.ball("stone", (-0.35, 0.08, -0.62), (0.62, 0.2, 0.36), 1, 0.01).ball("stoneDark", (-0.33, 0.2, -0.62), (0.17, 0.12, 0.3), 1).ball("wheat", (-0.52, 0.175, -0.62), (0.2, 0.05, 0.2), 1)   # quern with grain
    hearth(m, 0.75, 4.5, 0.42)
    m.done()
    Model("d_basket").lathe("thatchDark", [(0, 0.15), (0.13, 0.22), (0.3, 0.19)]).lathe("straw", [(0.29, 0.21), (0.335, 0.205)]).ball("wheat", (0, 0.31, 0), (0.34, 0.16, 0.34), 1).done()

    m = Model("d_hut")   # the door is at +z
    slope = lambda a, k, out: Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a)))) * (HUT[0] * (1 - k) + out) + UP * HUT[1] * k
    for i in range(3):   # the hide of the door, laid back over the reed
        a0, a1 = 107 + i * 7, 114.5 + i * 7
        o0, o1 = 0.3 + 0.05 * (i % 2), 0.3 + 0.05 * ((i + 1) % 2)
        ring = [slope(a0, 0.02 + 0.02 * i, o0), slope(a1, 0.04 + 0.02 * i, o1), slope(a1, 0.44, o1), slope(a0, 0.47, o0)]
        m.solid("hide_fur" if i % 2 else "hide", [ring, [p * 0.985 for p in ring]])
    m.tube("oakDark", [slope(68, 0.49, 0.3), slope(112, 0.49, 0.3)], (0.045, 0.04), 5)
    hearth(m, 0, 0, 0.36)
    for s in (-1, 1):
        m.box("hide_fur" if s > 0 else "oak_fur", (s * 1.25, 0.07, -0.35), (0.75, 0.1, 1.6), (0, s * 18, 0)).ball("linen", (s * 1.55, 0.16, -1.05), (0.5, 0.16, 0.3), 1)
    for i, x in enumerate((1.02, 1.2)):   # two spears against the hut
        m.tube("oak", [Vector((x + 0.1 * i, 0, 2.62)), Vector((x * 0.72, 2.15 + 0.1 * i, 1.32))], (0.022, 0.017), 5).cone("stoneDark", (x * 0.72, 2.13 + 0.1 * i, 1.33), 0.045, 0.004, 0.2, 4, (-28, 0, 9))
    m.done()


def roads():
    """Half a piece of a way: 1.5 m long, 1.6 m wide, along x."""
    m, own = Model("roadStone"), random.Random("road")
    for i in range(5):   # flat stones in rows, small ones in the joints
        for k in range(5):
            x, z = -0.6 + 0.3 * i + own.uniform(-.05, .05), -0.62 + 0.31 * k + (0.08 if i % 2 else -0.08) + own.uniform(-.04, .04)
            r, h, n, turn = own.uniform(0.15, 0.2), own.uniform(0.045, 0.075), own.choice((5, 6, 7)), own.uniform(0, 6)
            ring = lambda y, s: [Vector((x + s * r * math.cos(turn + a * math.tau / n), y, z + s * r * 0.92 * math.sin(turn + a * math.tau / n))) for a in range(n)]
            m.solid(own.choice(("stone", "stone", "stoneDark")), [ring(-0.02, 1.05), ring(h * 0.7, 1), ring(h, 0.78)])
    for i in range(26):
        m.cone(own.choice(("stone", "stoneDark")), (own.uniform(-.75, .75), -0.01, own.uniform(-.82, .82)), own.uniform(0.04, 0.07), 0.02, own.uniform(0.03, 0.05), 5, (0, own.uniform(0, 70), 0))
    m.done()
    m, own = Model("roadPlank"), random.Random("road plank")
    for s in (-1, 1):
        m.box("oakDark", (0, 0.02, s * 0.5), (1.5, 0.08, 0.14))
    for i in range(5):
        m.box("oak" if i % 3 else "oakDark", (-0.6 + 0.3 * i, 0.085 + own.uniform(-.006, .006), own.uniform(-.04, .04)), (0.265, 0.055, 1.58), (0, own.uniform(-2.5, 2.5), 0))
    m.done()


def lofts():
    """The dormer of a loft room for a roof that rises 1 m per metre. The origin is the foot of its front on the roof, outside is +z; the game squeezes z for steeper roofs."""
    wide, wall, ridge, over = 0.7, 0.8, 1.35, 0.22   # half the width, height of the cheeks and of the ridge, overhang
    low = wall - (ridge - wall) * over / wide   # height of the lower edges of the roof
    for end, coat, sunk in (("", "daub", -0.1), ("White", "white", -0.35)):   # not through the thatch into the room below
        m = Model("loftFront" + end)
        both = lambda points: [[Vector((x, y, z)) for x, y in points] for z in (0, -0.1)]
        for s in (-1, 1):   # around a window 0.56 m wide
            m.solid(coat, both([(s * 0.28, sunk), (s * wide, sunk), (s * wide, wall), (s * 0.28, ridge - (ridge - wall) * 0.28 / wide), (s * 0.28, 0.75)]))
        m.solid(coat, both([(-0.28, sunk), (0.28, sunk), (0.28, 0.2), (-0.28, 0.2)])).solid(coat, both([(-0.28, 0.75), (0.28, 0.75), (0.28, 1.13), (0, ridge), (-0.28, 1.13)]))
        m.box("glass", (0, 0.475, -0.05), (0.56, 0.55, 0.02)).box("oak", (0, 0.475, 0), (0.05, 0.55, 0.05)).box("oak", (0, 0.5, 0), (0.56, 0.05, 0.05))
        m.box("oak", (0, 0.17, 0.02), (0.74, 0.08, 0.14)).box("oak", (0, 0.79, 0.02), (0.7, 0.08, 0.1))
        for s in (-1, 1):
            m.box("oak", (s * 0.31, 0.48, 0.01), (0.07, 0.6, 0.08))
            if end:
                m.box("oakDark", (s * 0.64, 0.25, 0.01), (0.12, 1.1, 0.06))
            else:
                m.box("oakDark", (s * 0.49, 0.48, 0.03), (0.27, 0.56, 0.035), (0, s * -9, 0))   # shutters
        m.done()
        Model("loftCheek" + end).solid(coat, [[Vector((x, y, z)) for y, z in ((sunk, 0), (wall, 0), (wall, -wall + sunk), (wall + sunk, -wall + sunk))] for x in (0.05, -0.05)]).done()
    for name, s in (("L", -1), ("R", 1)):
        out = Vector((s * (ridge - low), wide + over, 0)).normalized()
        at = lambda u, t, up, deep=0.45: Vector((s * (wide + over) * (1 - t), low + (ridge - low) * t, over - u * (over + low + (ridge - low) * t + deep))) + out * up
        Model("loftReed" + name).bundles(lambda u, t, up: at(u, t, up, 0), lambda row: 5 + row % 2, 3, random.Random("loft" + name), 0.13).done()
        m, own = Model("loftTile" + name), random.Random("loft tile" + name)
        for row in range(4):
            n = 6 + row
            for i in range(n):
                a, b, t0, t1 = (i + 0.03) / n, (i + 0.97) / n, max(0, row / 4 - own.uniform(0, 0.04)), min(1, (row + 1.2) / 4)
                m.solid("tile" if own.random() < 0.72 else own.choice(("tileDark", "tileLight")), [[at(u, t, up) for u, up in ((a, 0), (b, 0), (b, high), (a, high))] for t, high in ((t0, 0.11), (t1, 0.05))])
        m.done()
    m = Model("loftLadder")   # 2.75 m long
    for s in (-1, 1):
        m.tube("oak", [Vector((s * 0.24, 0, 0)), Vector((s * 0.21, 2.75, 0))], (0.045, 0.035), 6)
    for i in range(8):
        m.tube("oakDark", [Vector((-0.27, 0.3 + 0.3 * i, 0)), Vector((0.27, 0.3 + 0.3 * i, 0))], (0.026, 0.026), 5)
    m.done()


def creatures():
    # Villagers: one of three bodies, a head with hair, and swinging limbs. The game dyes "hide", "linen", "skin" and "hair", see Villager.Dress.
    def body(name, cloth, hem, wide):   # origin at the feet
        m = Model(name).lathe(cloth, [(hem, wide), (0.95, 0.178), (1.17, 0.21), (1.31, 0.165), (1.38, 0.07)], 10, 0.84)
        for i in range(7):   # shells on a string, the treasure of the time
            a = math.radians(30 + 20 * i)
            m.ball("white_plain", (0.125 * math.cos(a), 1.33 - 0.065 * math.sin(a), 0.03 + 0.125 * math.sin(a)), (0.03, 0.034, 0.022), 1)
        return m.lathe("oakDark_hide", [(0.92, 0.195), (0.985, 0.193)], 10, 0.86).box("oak_hide", (0.13, 0.88, 0.125), (0.085, 0.1, 0.05), (0, 38, 0))
    body("v_body", "hide", 0.62, 0.265).done()
    body("v_dress", "hide", 0.34, 0.33).lathe("linen", [(0.325, 0.34), (0.38, 0.326)], 10, 0.84).done()
    m = Model("v_lap")   # the dress of somebody who sits: over the thighs and down in front of the shins
    m.cone("hide", (0, 0.6, -0.01), 0.225, 0.19, 0.35, 8).cone("hide", (0, 0.95, 0), 0.19, 0.205, 0.35, 8).cone("hide", (0, 1.3, 0), 0.205, 0.075, 0.08, 8).cone("oakDark_hide", (0, 0.92, 0), 0.206, 0.203, 0.06, 8)
    m.box("hide", (0, 0.7, 0.19), (0.38, 0.19, 0.4), (4, 0, 0)).box("hide", (0, 0.575, 0.375), (0.39, 0.32, 0.075), (-4, 0, 0)).box("linen", (0, 0.41, 0.385), (0.4, 0.05, 0.085), (-4, 0, 0))
    m.done()
    m = body("v_vest", "linen", 0.76, 0.225)
    m.lathe("hide", [(0.985, 0.195), (1.17, 0.222), (1.31, 0.177), (1.36, 0.1)], 10, 0.84).done()
    m = Model("v_cloak")
    m.lathe("white_fur", [(1.25, 0.225), (1.3, 0.24), (1.38, 0.12)], 9, 0.9).box("oak_fur", (0, 0.99, -0.225), (0.28, 0.62, 0.025), (8, 0, 0))
    for x in (-1, 1):
        m.box("oak_fur", (x * 0.19, 1.0, -0.165), (0.2, 0.6, 0.025), (8, x * -40, 0))
    m.done()
    m = Model("v_head")   # origin at the neck
    m.cone("skin", (0, -0.03, 0), 0.066, 0.06, 0.08, 7).ball("skin", (0, 0.18, 0.01), (0.28, 0.34, 0.29), 2)
    m.cone("skin", (0, 0.145, 0.148), 0.027, 0.009, 0.075, 4, (-10, 45, 0)).box("clay_plain", (0, 0.105, 0.139), (0.055, 0.011, 0.012))
    for x in (-1, 1):
        m.box("black", (x * 0.053, 0.2, 0.134), (0.026, 0.036, 0.014), (0, x * 22, 0)).box("skin", (x * 0.148, 0.18, 0), (0.024, 0.055, 0.04))
    m.done()

    def hair(name, cap=True):
        m = Model(name)
        if cap:
            m.ball("hair", (0, 0.235, -0.025), (0.32, 0.3, 0.315), 2)
        for x in (-1, 1):
            m.box("hair", (x * 0.053, 0.234, 0.131), (0.046, 0.011, 0.014), (0, x * 22, 0))
        return m
    hair("h_short").done()
    hair("h_long").ball("hair", (0, 0.08, -0.085), (0.3, 0.42, 0.18), 2).done()
    hair("h_bun").ball("hair", (0, 0.36, -0.12), (0.15, 0.13, 0.15), 1).done()
    m = hair("h_braids")
    for x in (-1, 1):
        m.cone("hair", (x * 0.135, -0.18, 0.06), 0.02, 0.036, 0.34, 6, (-6, 0, x * 3)).box("wheat_linen", (x * 0.135, -0.16, 0.06), (0.045, 0.02, 0.045))
    m.done()
    hair("h_bald", False).ball("hair", (0, 0.16, -0.04), (0.325, 0.2, 0.28), 2).done()
    m = Model("b_short")
    m.ball("hair", (0, 0.065, 0.062), (0.24, 0.135, 0.18), 2).box("hair", (0, 0.123, 0.146), (0.085, 0.016, 0.016))
    m.done()
    m = Model("b_long")
    m.ball("hair", (0, 0.065, 0.062), (0.24, 0.135, 0.18), 2).box("hair", (0, 0.123, 0.146), (0.085, 0.016, 0.016)).cone("hair", (0, 0.05, 0.085), 0.085, 0.015, 0.23, 6, (170, 0, 0))
    m.done()
    m = Model("v_band")
    m.cone("wheat_linen", (0, 0.262, -0.02), 0.167, 0.163, 0.03, 12)
    m.done()
    # Limbs hang from hip and shoulder; shin and forearm hang from knee and elbow, 0.33 and 0.29 further down.
    m = Model("v_leg")
    m.cone("linen", (0, -0.33, 0), 0.074, 0.095, 0.37, 7).ball("linen", (0, -0.33, 0), (0.136, 0.136, 0.136), 1)
    m.done()
    m = Model("v_shin")
    m.cone("linen", (0, -0.27, 0), 0.058, 0.072, 0.27, 7).cone("oakDark_hide", (0, -0.34, 0), 0.066, 0.07, 0.14, 7).box("oakDark_hide", (0, -0.335, 0.045), (0.115, 0.07, 0.24))
    m.done()
    m = Model("v_arm")
    m.ball("hide", (0, -0.05, 0), (0.145, 0.2, 0.155), 2).cone("linen", (0, -0.29, 0), 0.054, 0.064, 0.25, 8).ball("linen", (0, -0.29, 0), (0.098, 0.098, 0.098), 1)
    m.done()
    m = Model("v_fore")
    m.cone("linen", (0, -0.075, 0), 0.05, 0.053, 0.075, 8).cone("skin", (0, -0.235, 0), 0.03, 0.043, 0.19, 7)
    m.box("skin", (0, -0.275, 0.005), (0.044, 0.1, 0.074)).box("skin", (0, -0.255, 0.05), (0.024, 0.055, 0.026), (20, 0, 0))
    m.done()
    # Goat: body with the origin at the feet, neck and head from the withers, legs from the hip. The game dyes "white".
    m = Model("goat")
    m.ball("white_fur", (0, 0.66, -0.05), (0.38, 0.42, 0.86), 2).ball("white_fur", (0, 0.68, 0.24), (0.33, 0.44, 0.4), 2)
    m.cone("white_fur", (0, 0.76, -0.42), 0.05, 0.012, 0.17, 5, (-48, 0, 0))
    m.done()
    m = Model("g_head")
    m.cone("white_fur", (0, -0.08, -0.04), 0.135, 0.08, 0.36, 7, (42, 0, 0)).ball("white_fur", (0, 0.23, 0.26), (0.17, 0.2, 0.25), 2)
    m.cone("white_fur", (0, 0.225, 0.3), 0.08, 0.05, 0.19, 7, (108, 0, 0)).box("black", (0, 0.178, 0.487), (0.06, 0.035, 0.02), (18, 0, 0))
    m.cone("white_fur", (0, 0.13, 0.36), 0.035, 0.004, 0.15, 5, (175, 0, 0))
    for x in (-1, 1):
        m.box("white_fur", (x * 0.13, 0.26, 0.2), (0.13, 0.022, 0.06), (0, x * 20, x * -18)).box("black", (x * 0.077, 0.25, 0.32), (0.016, 0.03, 0.03))
        m.cone("stoneDark", (x * 0.045, 0.3, 0.23), 0.03, 0.022, 0.15, 5, (-28, 0, x * -8)).cone("stoneDark", (x * 0.066, 0.43, 0.16), 0.023, 0.004, 0.17, 5, (-68, 0, x * -10))
    m.done()
    m = Model("g_leg")
    m.cone("white_fur", (0, -0.24, 0), 0.036, 0.075, 0.3, 6).cone("white_fur", (0, -0.46, 0), 0.027, 0.034, 0.23, 6).cone("black", (0, -0.5, 0.005), 0.04, 0.03, 0.05, 6)
    m.done()


def hand():
    """The open hand of the player, seen from close by: like v_fore, but with fingers."""
    m = Model("palm")
    m.cone("linen", (0, -0.075, 0), 0.05, 0.053, 0.075, 8).cone("skin", (0, -0.24, 0), 0.027, 0.043, 0.2, 7)
    m.box("skin", (0, -0.262, 0), (0.03, 0.062, 0.08)).box("skin", (0, -0.268, 0.05), (0.02, 0.066, 0.021), (-32, 0, 0))
    for k, long in enumerate((0.044, 0.054, 0.058, 0.05)):   # from the little finger to the forefinger
        m.box("skin", (0, -0.29 - long / 2, -0.03 + 0.02 * k), (0.021, long, 0.0165), ((k - 1.5) * -5, 0, 0))
    m.done()
    m = Model("reedpipe")   # a pipe of elder wood, the mouthpiece at the origin
    m.cone("thatch", (0, 0, -0.01), 0.013, 0.015, 0.34, 7, (90, 0, 0)).cone("oak", (0, 0, 0.29), 0.018, 0.019, 0.02, 7, (90, 0, 0))
    for z in (0.12, 0.155, 0.19, 0.225):
        m.box("black", (0, 0.014, z), (0.008, 0.004, 0.012))
    m.done()
    m = Model("stick")   # what the dog brings back, along z
    m.cone("oak", (0, 0, -0.24), 0.02, 0.016, 0.28, 6, (90, 0, 0)).cone("oak", (0, 0, 0.03), 0.017, 0.011, 0.24, 6, (84, 0, 0)).cone("oak", (0.01, 0.005, 0.06), 0.009, 0.004, 0.09, 5, (62, 40, 0))
    m.done()


def tools():
    m = Model("axe")   # grip at the origin, head at the top, blade towards +z
    m.cone("oak", (0, -0.13, -0.012), 0.036, 0.029, 0.33, 7, (3, 0, 0)).cone("oak", (0, 0.195, 0.004), 0.029, 0.035, 0.37, 7, (-1, 0, 0))
    m.ball("stone", (0, 0.47, 0.06), (0.075, 0.13, 0.3), 1).ball("linen_plain", (0, 0.47, 0.18), (0.036, 0.175, 0.15), 1)   # knapped flint, thin and wide at the edge
    for y in (0.4, 0.437, 0.503, 0.54):
        m.cone("thatch", (0, y - 0.013, 0), 0.047, 0.047, 0.026, 7)
    for t in (-26, 26):
        m.box("thatch", (0, 0.47, 0.004), (0.09, 0.024, 0.098), (t, 0, 0))
    m.done()
    m = Model("sickle")   # a bow of wood with flints set into its inner edge, as the first farmers had it
    m.cone("oak", (0, -0.13, 0), 0.026, 0.024, 0.28, 7)
    bow = [(0.15, 0), (0.25, -0.03), (0.34, 0.0), (0.4, 0.08), (0.42, 0.18), (0.4, 0.27)]
    for i, ((y, z), (y2, z2)) in enumerate(zip(bow, bow[1:])):
        t, far = math.degrees(math.atan2(z2 - z, y2 - y)), math.hypot(y2 - y, z2 - z)
        m.cone("oak", (0, y, z), 0.026 - 0.003 * i, 0.023 - 0.003 * i, far + 0.012, 6, (t, 0, 0))
        if i > 0:   # the edge looks to the inside of the bow
            c = math.radians(t)
            m.box("linen_plain" if i % 2 else "stone", (0, (y + y2) / 2 - math.sin(c) * 0.034, (z + z2) / 2 + math.cos(c) * 0.034), (0.011, far * 0.94, 0.05), (t, 0, 0))
    m.cone("thatch", (0, 0.125, 0), 0.032, 0.032, 0.04, 7)
    m.done()
    m = Model("knife")   # a blade of flint in a short grip, bound with withies
    m.cone("oak", (0, -0.12, 0), 0.026, 0.03, 0.2, 7).cone("thatch", (0, 0.062, 0), 0.036, 0.034, 0.036, 7)
    m.ball("stone", (0, 0.19, 0.0), (0.03, 0.27, 0.085), 1).ball("linen_plain", (0, 0.195, 0.022), (0.016, 0.26, 0.07), 1)
    m.done()
    m = Model("spade")   # split from one oak plank, the blade at the top like the heads of the others
    m.cone("oak", (0, -0.42, 0), 0.027, 0.03, 0.95, 7).box("oak", (0, -0.42, 0), (0.15, 0.035, 0.035))
    m.box("oakDark", (0, 0.55, 0), (0.2, 0.1, 0.034)).box("oak", (0, 0.69, 0.0), (0.21, 0.22, 0.028)).box("cut", (0, 0.815, 0.0), (0.19, 0.05, 0.018))
    m.done()
    m = Model("pick")   # an antler on a shaft of ash
    m.cone("oak", (0, -0.16, 0), 0.032, 0.03, 0.62, 7)
    m.cone("daub_plain", (0, 0.43, -0.09), 0.036, 0.04, 0.14, 6, (90, 0, 0)).cone("daub_plain", (0, 0.43, 0.04), 0.038, 0.027, 0.13, 6, (100, 0, 0)).cone("linen_plain", (0, 0.41, 0.16), 0.027, 0.005, 0.15, 6, (118, 0, 0))
    m.cone("daub_plain", (0, 0.445, 0.05), 0.022, 0.005, 0.1, 5, (38, 0, 0))
    for y in (0.385, 0.455):
        m.cone("thatch", (0, y, 0), 0.041, 0.041, 0.03, 7)
    m.done()
    m = Model("mallet")   # a head of oak on a shaft
    m.cone("oak", (0, -0.15, 0), 0.028, 0.03, 0.56, 7).cone("oakDark", (0, 0.42, -0.13), 0.078, 0.078, 0.26, 8, (90, 0, 0))
    m.cone("cut", (0, 0.42, -0.136), 0.066, 0.066, 0.272, 8, (90, 0, 0)).cone("cut", (0, 0.49, 0), 0.026, 0.02, 0.025, 6)
    m.done()
    m = Model("hand")   # right hand around the grip: knuckles in front, fingertips and thumb on the left, forearm towards the eye, so long that no blow shows its end
    m.box("skin", (0.036, 0.0, -0.028), (0.05, 0.115, 0.085))
    for i in range(4):
        y, w = -0.044 + 0.0295 * i, 1 - 0.08 * abs(i - 2)
        m.box("skin", (0.044, y, 0.022), (0.03, 0.027, 0.05 * w), (0, -12, 0)).box("skin", (0.012, y, 0.047), (0.07 * w, 0.026, 0.028)).box("skin", (-0.036, y, 0.024), (0.024, 0.025, 0.05 * w), (0, -14, 0))
    m.box("skin", (0.004, 0.052, -0.044), (0.064, 0.03, 0.032), (0, 0, 12)).box("skin", (-0.036, 0.054, -0.018), (0.026, 0.028, 0.062), (0, 10, 0))
    m.cone("skin", (0.034, -0.004, -0.05), 0.042, 0.036, 0.13, 7, (-90, 0, 0)).cone("linen", (0.034, -0.004, -0.135), 0.056, 0.125, 1.25, 8, (-90, 0, 0)).cone("hide", (0.034, -0.004, -0.13), 0.06, 0.061, 0.035, 8, (-90, 0, 0))
    m.done()

def write(ob):
    """One model as one OBJ."""
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    # Unity mirrors x when it reads an OBJ, so x is mirrored here once to cancel that out
    keep = ob.data.copy()
    ob.data.transform(Matrix.Diagonal((-1, 1, 1, 1)))
    ob.data.flip_normals()
    if ob["cards"]:
        lit = [Vector((-n.vector.x, n.vector.y, n.vector.z)) for n in ob.data.attributes["lit"].data]
        ob.data.normals_split_custom_set([lit[v] if lit[v].length > 0.5 else p.normal for p in ob.data.polygons for v in p.vertices])
    bpy.ops.wm.obj_export(filepath=os.path.join(OUT, ob.name + ".obj"), export_selected_objects=True, forward_axis="Y", up_axis="Z",
                          export_uv=True, export_materials=True, export_triangulated_mesh=True)
    ob.data = keep


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for f in (post, plank, wheel, palisade, thatch, wattle, daub, goods, nature, trees, places, homes, roads, lofts, creatures, hand, tools):
        rnd.seed(f.__name__)   # so a change in one group leaves the others as they are
        f()
    os.makedirs(OUT, exist_ok=True)
    faces = sum(len(ob.data.polygons) for ob in bpy.context.scene.objects)
    for ob in bpy.context.scene.objects:
        write(ob)
    print("models", len(bpy.context.scene.objects), "faces", faces)
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args:
        for i, ob in enumerate(bpy.context.scene.objects):   # side by side, turned upright for Blender
            ob.matrix_world = Matrix.Translation(((i % 8) * 4, (i // 8) * 5, 0)) @ Matrix.Rotation(math.pi / 2, 4, "X")
        os.makedirs(args[0], exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.abspath(args[0]), "villages_models.blend"))


if __name__ == "__main__":
    main()
