"""The forest: animals and what lies on its floor. Animals come in parts that move against each other, see Assets/Scripts/Game/Wild.cs.

Run: blender -b -P Tools/blender/make_nature.py
Origins: a body at the feet, a head at the root of the neck, a leg at the hip, a shin at the knee, a wing at the shoulder, a tail at its root. Axes as in make_models.py.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_models as mm
from make_models import Model


def along(m, material, rings, n=8):
    """Body through (y, z, half width, half height) rings from tail to chest."""
    return m.solid(material, [[Vector((w * math.cos((k + 0.5) * math.tau / n), y + h * math.sin((k + 0.5) * math.tau / n), z)) for k in range(n)] for y, z, w, h in rings], (0, 0, 1))


def eyes(m, x, y, z, size):
    for s in (-1, 1):
        m.box("black", (s * x, y, z), (size * 0.6, size, size))


def ears(m, material, x, y, z, long, wide, out, back):
    for s in (-1, 1):
        m.cone(material, (s * x, y, z), wide, wide * 0.15, long, 5, (back, 0, -s * out))


def antlers(m):
    for s in (-1, 1):
        main = [Vector((s * x, y, z)) for x, y, z in ((0.05, 0.5, 0.2), (0.15, 0.66, 0.1), (0.25, 0.86, 0.06), (0.27, 1.06, 0.14), (0.22, 1.2, 0.24))]
        m.tube("cut", main, (0.028, 0.024, 0.02, 0.016, 0.005), 5)
        for i, d in ((1, (0.02, 0.1, 0.2)), (2, (0.05, 0.12, 0.17)), (3, (0.1, 0.14, 0.02))):
            m.tube("cut", [main[i], main[i] + Vector((s * d[0], d[1], d[2]))], (0.016, 0.004), 4)


def deer():
    m = Model("deer")
    along(m, "hide_fur", ((1.0, -0.62, 0.05, 0.08), (1.0, -0.54, 0.16, 0.2), (0.98, -0.32, 0.2, 0.25), (0.97, 0.0, 0.19, 0.24), (0.98, 0.28, 0.19, 0.27), (1.03, 0.46, 0.13, 0.2), (1.08, 0.54, 0.06, 0.1)), 9)
    m.ball("white_fur", (0, 0.99, -0.575), (0.2, 0.22, 0.12), 1).cone("hide_fur", (0, 1.06, -0.6), 0.04, 0.015, 0.16, 5, (-150, 0, 0))
    m.done()
    for name in ("deer_head", "stag_head"):
        m = Model(name)
        m.cone("hide_fur", (0, -0.12, -0.06), 0.145, 0.075, 0.56, 8, (32, 0, 0))
        m.ball("hide_fur", (0, 0.42, 0.26), (0.17, 0.19, 0.24), 2).cone("hide_fur", (0, 0.42, 0.32), 0.075, 0.042, 0.23, 7, (106, 0, 0)).box("black", (0, 0.365, 0.545), (0.06, 0.05, 0.03), (16, 0, 0))
        eyes(m, 0.08, 0.45, 0.31, 0.034)
        ears(m, "hide_fur", 0.07, 0.48, 0.2, 0.2, 0.045, 62, -20)
        if name == "stag_head":
            antlers(m)
        m.done()
    m = Model("deer_leg")
    m.cone("hide_fur", (0, -0.42, 0), 0.042, 0.1, 0.5, 7)
    m.done()
    m = Model("deer_shin")
    m.cone("hide_fur", (0, -0.45, 0), 0.024, 0.042, 0.47, 6).cone("black", (0, -0.5, 0.012), 0.042, 0.028, 0.07, 6)
    m.done()


def hare():
    m = Model("hare")
    along(m, "hide_fur", ((0.17, -0.2, 0.03, 0.05), (0.19, -0.15, 0.09, 0.12), (0.2, -0.02, 0.1, 0.13), (0.18, 0.12, 0.07, 0.09), (0.19, 0.17, 0.04, 0.05)), 8)
    m.ball("white_fur", (0, 0.2, -0.21), (0.08, 0.08, 0.07), 1)
    m.done()
    m = Model("hare_head")
    m.ball("hide_fur", (0, 0.06, 0.05), (0.1, 0.11, 0.15), 2).box("black", (0, 0.05, 0.125), (0.02, 0.014, 0.012))
    eyes(m, 0.047, 0.08, 0.07, 0.022)
    for s in (-1, 1):
        m.ball("hide_fur", (s * 0.03, 0.17, -0.02), (0.036, 0.15, 0.045), 1, 0, (-20, 0, -s * 10))
    m.done()
    m = Model("hare_leg")
    m.cone("hide_fur", (0, -0.12, 0), 0.02, 0.045, 0.15, 6).box("hide_fur", (0, -0.12, 0.03), (0.036, 0.025, 0.1))
    m.done()


def fox():
    m = Model("fox")
    along(m, "tile_fur", ((0.38, -0.3, 0.05, 0.06), (0.38, -0.22, 0.09, 0.1), (0.38, 0.0, 0.09, 0.105), (0.38, 0.2, 0.1, 0.12), (0.4, 0.29, 0.06, 0.08)), 8)
    m.ball("white_fur", (0, 0.35, 0.23), (0.14, 0.18, 0.16), 1)
    m.done()
    m = Model("fox_head")
    m.cone("tile_fur", (0, -0.05, -0.04), 0.075, 0.055, 0.17, 7, (45, 0, 0)).ball("tile_fur", (0, 0.1, 0.1), (0.17, 0.14, 0.16), 2)
    m.cone("white_fur", (0, 0.075, 0.13), 0.05, 0.012, 0.15, 6, (98, 0, 0)).box("black", (0, 0.055, 0.28), (0.024, 0.02, 0.02))
    eyes(m, 0.055, 0.125, 0.16, 0.022)
    ears(m, "tile_fur", 0.055, 0.14, 0.08, 0.11, 0.04, 16, -8)
    for s in (-1, 1):
        m.cone("black", (s * 0.083, 0.23, 0.065), 0.013, 0.002, 0.025, 5, (-8, 0, -s * 16))
    m.done()
    m = Model("fox_leg")
    m.cone("tile_fur", (0, -0.2, 0), 0.026, 0.05, 0.24, 6).cone("black", (0, -0.34, 0), 0.02, 0.026, 0.15, 6).box("black", (0, -0.33, 0.018), (0.04, 0.03, 0.07))
    m.done()
    m = Model("fox_tail")
    along(m, "tile_fur", ((0, 0.03, 0.02, 0.02), (-0.03, -0.1, 0.05, 0.055), (-0.06, -0.26, 0.065, 0.07), (-0.07, -0.36, 0.05, 0.055)), 7)
    m.cone("white_fur", (0, -0.07, -0.35), 0.052, 0.006, 0.13, 7, (-92, 0, 0))
    m.done()


def dog():
    """The small village dog of the lake dwellers: pricked ears, a pale chest, the tail curled over the back."""
    m = Model("dog")
    along(m, "hide_fur", ((0.4, -0.29, 0.05, 0.06), (0.41, -0.22, 0.1, 0.11), (0.41, 0.0, 0.1, 0.11), (0.41, 0.17, 0.12, 0.14), (0.43, 0.28, 0.07, 0.09)), 8)
    m.ball("white_fur", (0, 0.38, 0.2), (0.17, 0.22, 0.2), 1).ball("oakDark_fur", (0, 0.49, -0.04), (0.15, 0.08, 0.4), 1)
    m.done()
    m = Model("dog_head")
    m.cone("hide_fur", (0, -0.06, -0.05), 0.095, 0.075, 0.19, 7, (42, 0, 0)).ball("hide_fur", (0, 0.11, 0.1), (0.19, 0.17, 0.18), 2)
    m.cone("white_fur", (0, 0.08, 0.13), 0.065, 0.036, 0.13, 7, (96, 0, 0)).ball("black", (0, 0.082, 0.265), (0.042, 0.034, 0.034), 1)
    eyes(m, 0.06, 0.14, 0.165, 0.024)
    ears(m, "oakDark_fur", 0.062, 0.17, 0.07, 0.1, 0.04, 14, -6)
    m.done()
    m = Model("dog_leg")
    m.cone("hide_fur", (0, -0.2, 0), 0.034, 0.06, 0.24, 6).cone("white_fur", (0, -0.35, 0), 0.03, 0.034, 0.16, 6).box("white_fur", (0, -0.345, 0.02), (0.06, 0.035, 0.085))
    m.done()
    m = Model("dog_tail")
    along(m, "hide_fur", ((0, 0.03, 0.028, 0.03), (0.09, -0.04, 0.042, 0.045), (0.18, -0.02, 0.045, 0.05), (0.21, 0.07, 0.036, 0.04)), 7)
    m.ball("white_fur", (0, 0.2, 0.1), (0.07, 0.08, 0.09), 1)
    m.done()


def boar():
    m = Model("boar")
    along(m, "oakDark_fur", ((0.5, -0.5, 0.06, 0.09), (0.5, -0.42, 0.16, 0.2), (0.52, -0.15, 0.2, 0.25), (0.56, 0.14, 0.21, 0.29), (0.55, 0.34, 0.17, 0.24), (0.52, 0.42, 0.1, 0.14)), 9)
    for i in range(9):   # the comb on the back
        z = -0.34 + i * 0.085
        m.cone("black", (0, 0.66 + 0.1 * math.sin((i + 1) / 9 * 2.6), z), 0.035, 0.004, 0.1, 4, (-32, 0, 0))
    m.cone("oakDark_fur", (0, 0.55, -0.5), 0.02, 0.008, 0.22, 5, (-165, 0, 0))
    m.done()
    m = Model("boar_head")
    m.cone("oakDark_fur", (0, 0, -0.05), 0.2, 0.075, 0.5, 8, (100, 0, 0)).cone("clay", (0, -0.085, 0.44), 0.075, 0.07, 0.03, 8, (100, 0, 0))
    eyes(m, 0.11, 0.06, 0.2, 0.028)
    ears(m, "oakDark_fur", 0.11, 0.1, 0.05, 0.16, 0.06, 28, -10)
    for s in (-1, 1):
        m.cone("white", (s * 0.07, -0.09, 0.34), 0.016, 0.003, 0.1, 5, (-18, 0, -s * 24))
    m.done()
    m = Model("boar_leg")
    m.cone("oakDark_fur", (0, -0.24, 0), 0.045, 0.09, 0.3, 7).cone("black", (0, -0.42, 0), 0.034, 0.045, 0.2, 6)
    m.done()


def birds():
    m = Model("duck")   # swims with the water line at y 0
    along(m, "stone_fur", ((0.1, -0.27, 0.02, 0.02), (0.07, -0.18, 0.09, 0.07), (0.05, 0.0, 0.12, 0.1), (0.06, 0.13, 0.09, 0.09), (0.09, 0.19, 0.04, 0.05)), 8)
    for s in (-1, 1):
        m.ball("hide", (s * 0.092, 0.08, -0.07), (0.06, 0.085, 0.3), 1, 0, (5, s * 9, 0))
    m.done()
    m = Model("duck_head")
    m.cone("leaf_plain", (0, -0.02, 0), 0.034, 0.026, 0.13, 7, (12, 0, 0)).cone("white", (0, 0.02, 0.006), 0.034, 0.032, 0.016, 7, (12, 0, 0))
    m.ball("leaf_plain", (0, 0.13, 0.045), (0.076, 0.076, 0.1), 2).box("beak", (0, 0.12, 0.11), (0.036, 0.014, 0.065), (8, 0, 0))
    eyes(m, 0.034, 0.143, 0.064, 0.012)
    m.done()
    for name, coat, breast, size in (("crow", "black", "black", 1.0), ("finch", "hide", "tile", 0.6)):
        m = Model(name)
        along(m, coat, [(y * size, z * size, w * size, h * size) for y, z, w, h in ((0.1, -0.2, 0.034, 0.012), (0.1, -0.1, 0.036, 0.03), (0.11, 0.0, 0.06, 0.06), (0.13, 0.08, 0.045, 0.05), (0.16, 0.12, 0.03, 0.035))], 7)
        m.ball(breast, (0, 0.1 * size, 0.05 * size), tuple(k * size for k in (0.09, 0.09, 0.1)), 1).ball(coat, (0, 0.19 * size, 0.13 * size), tuple(k * size for k in (0.08, 0.08, 0.09)), 1)
        m.cone("beak" if name == "finch" else "stoneDark", (0, 0.185 * size, 0.165 * size), 0.02 * size, 0.003 * size, 0.07 * size, 5, (95, 0, 0))
        for s in (-1, 1):
            m.cone("oakDark", (s * 0.02 * size, 0, 0), 0.006 * size, 0.006 * size, 0.06 * size, 4)
        m.done()
        for wing, s in ((name + "_wing_r", 1), (name + "_wing_l", -1)):
            m = Model(wing)
            pts = [(0, 0, 0.06), (0.16, 0.01, 0.07), (0.33, 0, 0.0), (0.3, 0, -0.07), (0.14, 0, -0.1), (0, 0, -0.08)]
            for lift in (0.006, -0.006):
                q = [Vector((s * x * size, (y + lift) * size, z * size)) for x, y, z in pts]
                m.face(coat, q if (s > 0) == (lift < 0) else q[::-1])
            m.done()


def fish():
    m = Model("fish")
    along(m, "stone", ((0, -0.17, 0.008, 0.02), (0, -0.1, 0.022, 0.04), (0, 0.02, 0.036, 0.062), (0, 0.12, 0.03, 0.05), (0, 0.19, 0.008, 0.014)), 7)
    m.ball("white", (0, -0.018, 0.03), (0.062, 0.09, 0.26), 1)
    for y in (-1, 1):
        m.box("stoneDark", (0, y * 0.035, -0.205), (0.008, 0.055, 0.09), (y * 32, 0, 0))
    m.box("stoneDark", (0, 0.07, 0.0), (0.008, 0.045, 0.1), (-14, 0, 0))
    eyes(m, 0.026, 0.012, 0.13, 0.014)
    m.done()


def moss(m, own, path, radius, share):
    """Cushions of moss on the upper side of a trunk."""
    for i in range(int(46 * share)):
        t = own.uniform(0.03, 0.97) * (len(path) - 1)
        k = min(int(t), len(path) - 2)
        p, r, a = path[k].lerp(path[k + 1], t - k), radius[k] + (radius[k + 1] - radius[k]) * (t - k), own.uniform(-0.95, 0.95)
        size = own.uniform(0.16, 0.42)
        m.ball("moss", p + Vector((math.sin(a) * r * 0.9, math.cos(a) * r * 0.9, 0)), (size * 0.85, 0.17, size * 1.35), 1, 0.012, (own.uniform(-8, 8), own.uniform(-20, 20), -math.degrees(a)))


def shroom(m, own, at, size, cap):
    lean = (own.uniform(-10, 10), 0, own.uniform(-10, 10))
    m.cone("white", at, 0.022 * size, 0.016 * size, 0.1 * size, 6, lean)
    m.cone(cap, at + Vector((0, 0.085 * size, 0)), 0.06 * size, 0.034 * size, 0.03 * size, 8, lean).cone(cap, at + Vector((0, 0.114 * size, 0)), 0.034 * size, 0.006 * size, 0.018 * size, 8, lean)


def bracket(m, own, at, side):
    """A shelf of fungus on the flank of a trunk."""
    for i in range(3):
        m.cone(own.choice(("cut", "daub")), at + Vector((side * 0.03, 0.075 * i, own.uniform(-0.05, 0.05))), 0.09 - i * 0.014, 0.05, 0.03, 7)


def card(m, material, root, yaw, lean, width, height):
    up = Vector((math.sin(yaw) * math.sin(lean), math.cos(lean), math.cos(yaw) * math.sin(lean))) * height
    m.card(material, root, up, Vector((math.cos(yaw), 0, -math.sin(yaw))) * width, Vector((0, 1, 0)))


def logs():
    """Fallen giants along z, half sunk, with a torn root plate, stubs of branches, moss, fungi and fern."""
    for name, long, r, roots in (("mosslog", 5.4, 0.36, True), ("mosslogb", 4.2, 0.27, False), ("mosslogc", 6.6, 0.42, True)):
        own, m = random.Random(name), Model(name)
        n = 6
        path = [Vector((0.16 * math.sin(i * 1.3 + r * 9), r * 0.38 + 0.05 * math.sin(i * 2.1), (i / n - 0.5) * long)) for i in range(n + 1)]
        radius = [r * (1.08 - 0.42 * i / n) for i in range(n + 1)]
        m.tube("oakDark", path, radius, 9)
        end, d = path[-1], (path[-1] - path[-2]).normalized()
        for i in range(5):   # splinters where it broke
            a = i * math.tau / 5
            m.cone("cut", end + Vector((math.cos(a), math.sin(a), 0)) * radius[-1] * 0.5 - d * 0.04, radius[-1] * 0.34, 0.01, own.uniform(0.12, 0.34), 4, (90, 0, 0))
        if roots:
            for i in range(9):
                a = i * math.tau / 9 + own.uniform(-0.2, 0.2)
                out = Vector((math.cos(a), math.sin(a), 0))
                far = r * own.uniform(2.1, 3)
                q = [path[0] + Vector((0, 0, 0.12)), path[0] + out * far * 0.5 + Vector((0, 0, -0.1)), path[0] + out * far + Vector((0, 0, -0.1 + own.uniform(-0.25, 0.2)))]
                if q[2].y > -0.3:
                    m.tube("oakDark", q, (r * 0.42, r * 0.22, 0.02), 5)
            m.ball("clay", path[0] + Vector((0, 0.03, -0.05)), (r * 3, r * 3, 0.34), 1, 0.06)
        for i in range(3):
            k, s = own.randint(1, n - 1), own.choice((-1, 1))
            q = path[k]
            m.tube("oakDark", [q, q + Vector((s * r * 1.5, r * 1.1, 0.2)), q + Vector((s * r * own.uniform(2, 3), r * own.uniform(1.4, 2.6), 0.5))], (r * 0.3, r * 0.2, 0.02), 5)
        moss(m, own, path, radius, long / 5)
        for i in range(2):
            k, s = own.randint(1, n - 2), own.choice((-1, 1))
            bracket(m, own, path[k] + Vector((s * radius[k] * 0.95, -0.03, 0)), s)
        for i in range(4):
            shroom(m, own, Vector((own.choice((-1, 1)) * own.uniform(r * 1.2, r * 1.7), 0, own.uniform(-0.4, 0.4) * long)), own.uniform(0.9, 1.5), "tile")
        for i in range(6):
            root, turn = Vector((own.choice((-1, 1)) * r * own.uniform(1.0, 1.5), 0, own.uniform(-0.45, 0.45) * long)), own.uniform(0, 6.28)
            for k in range(3):
                card(m, "leaf_fern", root, turn + k * 2.1, 0.55, 0.42, 0.5)
        m.done()
    own, m = random.Random("mossstump"), Model("mossstump")
    m.trunk("oakDark", ((0, -0.05, 0, 0.44), (0, 0.18, 0, 0.32), (0.02, 0.5, 0, 0.28)), 9)
    for i in range(6):
        a = i * math.tau / 6
        m.tube("oakDark", [Vector((0, 0.18, 0)), Vector((math.cos(a) * 0.42, 0.06, math.sin(a) * 0.42)), Vector((math.cos(a) * 0.75, -0.06, math.sin(a) * 0.75))], (0.12, 0.08, 0.02), 5)
        m.cone("cut", (math.cos(a) * 0.15, 0.47, math.sin(a) * 0.15), 0.1, 0.01, own.uniform(0.08, 0.28), 4)
    for i in range(9):
        a, y = own.uniform(0, 6.28), own.uniform(0.05, 0.5)
        m.ball("moss", (math.cos(a) * (0.36 - y * 0.2), y, math.sin(a) * (0.36 - y * 0.2)), (0.24, 0.2, 0.24), 1, 0.015)
    bracket(m, own, Vector((0.3, 0.22, 0.05)), 1)
    m.done()
    for name, cap, count in (("shrooms", "tile", 6), ("shroomsb", "oak", 4), ("shroomsc", "red", 3)):
        own, m = random.Random(name), Model(name)
        for i in range(count):
            a, d = own.uniform(0, 6.28), own.uniform(0.02, 0.24)
            at, size = Vector((math.cos(a) * d, -0.01, math.sin(a) * d)), own.uniform(1, 2.1)
            shroom(m, own, at, size, cap)
            if cap == "red":
                for k in range(4):
                    m.box("white", at + Vector((math.cos(k * 1.7) * 0.034 * size, 0.117 * size, math.sin(k * 1.7) * 0.034 * size)), (0.012 * size,) * 3)
        m.done()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for f in (deer, hare, fox, dog, boar, birds, fish, logs):
        f()
    for ob in list(bpy.context.scene.objects):
        mm.write(ob)


if __name__ == "__main__":
    main()
