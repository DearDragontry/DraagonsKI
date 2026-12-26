"""Builds the houses of the last two epochs. Every part is modelled in its place in the building, so no two are alike.

Run: blender -b -P Tools/blender/make_buildings.py
Writes one OBJ per building with a group per part (Assets/Resources/Models/<building>.obj, its origin 0.5 m below its middle)
and the table that Plans.Baked reads: which part belongs where, in which phase, made of what (Assets/Resources/buildings.json).
Axes as in make_models.py: metres, y up, z forward. The front of every building is +z.
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_models as mm
from make_models import Model

V = Vector
own = random.Random(11)
buildings = []


def spread(ob):
    """Half extents of a part along the two directions in which it is longest."""
    p = np.array([v.co for v in ob.data.vertices])
    axes = np.linalg.eigh(np.cov((p - p.mean(0)).T))[1].T
    return sorted((a * np.ptp(p @ a) / 2 for a in axes), key=np.linalg.norm)[:0:-1]


class Building:
    def __init__(self, name):
        self.name, self.parts = name, []
        own.seed(name)
        mm.rnd.seed(name)
        buildings.append(self)

    def part(self, item, phase):
        m = Model(f"{self.name}_{len(self.parts):03}")
        self.parts.append((item, phase, m))
        return m

    def done(self):
        """Moves every part to its own origin and returns the rows of the table."""
        rows, self.obs = [], []
        for item, phase, m in self.parts:
            ob = m.done()
            lo, hi = (V([f(v.co[i] for v in ob.data.vertices) for i in range(3)]) for f in (min, max))
            at = V([round(x, 3) for x in (lo + hi) / 2 - V((0, 0.5, 0))])
            ob.data.transform(Matrix.Translation(-at))
            self.obs.append((ob, at))
            along, across = spread(ob)
            rows.append(dict(building=self.name, model=ob.name, item=item, phase=phase, x=round(at.x, 3), y=round(at.y, 3), z=round(at.z, 3), **{k + i: round(c, 2) for k, v in (("a", across), ("b", along)) for i, c in zip("xyz", v)}))
        return rows


# ---------------------------------------------------------------- pieces

def beam(m, a, b, w, d=None, material="oak", bend=0.025, side=None):
    """Hewn beam from a to b, w wide and d deep, edges broken, never quite straight."""
    a, b, d = V(a), V(b), d or w
    axis = (b - a).normalized()
    x = V(side).normalized() if side else (V((0, 0, 1)) if abs(axis.x) > 0.7 or abs(axis.y) > 0.9 else V((0, 1, 0))).cross(axis).normalized()
    y = axis.cross(x).normalized()
    rings, off = [], V((0, 0, 0))
    for i in range(4):
        t, s = i / 3, 1 + own.uniform(-0.07, 0.07)
        off = V((0, 0, 0)) if i in (0, 3) else x * own.uniform(-bend, bend) + y * own.uniform(-bend, bend)
        c = 0.36
        rings.append([a.lerp(b, t) + off + x * (px * w * s) + y * (py * d * s) for px, py in ((-.5, -c), (-c, -.5), (c, -.5), (.5, -c), (.5, c), (c, .5), (-c, .5), (-.5, c))])
    return m.solid(material, rings, axis)


def console(m, at, out, w=0.2, material="oak"):
    """Short bracket under a beam head: a block that sticks out and a curved foot under it."""
    at, out = V(at), V(out).normalized()
    beam(m, at - out * 0.08, at + out * 0.42, w, 0.2, material, 0)
    side = out.cross(V((0, 1, 0))) * (w * 0.36)
    foot = [at + out * o + V((0, y, 0)) for o, y in ((0.0, -0.08), (0.34, -0.08), (0.2, -0.17), (0.09, -0.32), (0.0, -0.46))]
    return m.solid(material, [[p + side for p in foot], [p - side for p in foot]], (0, 1, 0))


def outline(x0, x1, y0, top, n=6):
    """Wall panel between x0 and x1 from y0 up to top(x), as a list of (x, y)."""
    fine = [x0 + (x1 - x0) * i / 200 for i in range(201)]
    fine = [x for x in fine if top(x) > y0 + 0.02]
    x0, x1 = fine[0], fine[-1]
    xs = [x0 + (x1 - x0) * i / n for i in range(n + 1)]
    return [(x0, y0), (x1, y0)] + [(x, top(x)) for x in reversed(xs)]


def plate(m, material, shape, at, thick, out=0.0):
    """Flat piece with the given outline. at(x, y, out) leads into the building."""
    return m.solid(material, [[at(x, y, out + thick / 2) for x, y in shape], [at(x, y, out - thick / 2) for x, y in shape]])


def woven(m, shape, at, step=0.15):
    """Wattle that fills an outline: upright stakes, rods wound around them."""
    def span(k, q):   # where the line "coordinate k = q" runs through the outline
        hits = []
        for p, r in zip(shape, shape[1:] + shape[:1]):
            if (p[k] - q) * (r[k] - q) < 0:
                hits.append(p[1 - k] + (r[1 - k] - p[1 - k]) * (q - p[k]) / (r[k] - p[k]))
        return (min(hits), max(hits)) if len(hits) > 1 else None
    x0, x1, y0, y1 = min(p[0] for p in shape), max(p[0] for p in shape), min(p[1] for p in shape), max(p[1] for p in shape)
    n = max(2, round((x1 - x0) / 0.36))
    for i in range(n):
        x = x0 + (i + 0.5) * (x1 - x0) / n
        s = span(0, x)
        if s:
            m.tube("oakDark", [at(x, s[0], 0), at(x + own.uniform(-.02, .02), s[1], 0)], (0.03, 0.022), 4)
    y, i = y0 + step / 2, 0
    while y < y1:
        s = span(1, y)
        if s and s[1] - s[0] > 0.15:
            k = max(2, round((s[1] - s[0]) / 0.36))
            pts = [at(s[0] + (s[1] - s[0]) * j / k, y + own.uniform(-.012, .012), 0.035 * (-1) ** (i + j)) for j in range(k + 1)]
            m.tube("hide_wood" if i % 3 else "oak", pts, [0.032] * len(pts), 4)
        y += step
        i += 1
    return m


def normal(surf, u, v):
    e = 0.01
    n = (surf(u + e, v) - surf(u - e, v)).cross(surf(u, v + e) - surf(u, v - e)).normalized()
    return n if n.y > 0 else -n   # a roof looks up


def tiled(b, item, phase, surf, u0, u1, wide, courses, nu, nv, hidden=lambda p: False, colors=("tile", "tileDark", "tileLight")):
    """Clay tiles, shingles or slates in courses over surf(u, v), v from the eave (0) to the ridge (1), cut into nu x nv parts."""
    chunks = {}
    for j in range(courses):
        shift = (j % 2) * wide / 2
        n = round((u1 - u0) / wide) + (j % 2)
        for i in range(n):
            a, e = max(u0, u0 + i * wide - shift), min(u1, u0 + (i + 1) * wide - shift)
            if e - a < 0.08:
                continue
            v0, v1 = j / courses, min(1.0, (j + 1.3) / courses)
            u = (a + e) / 2
            if hidden(surf(u, (v0 + v1) / 2)):
                continue
            key = min(nu - 1, int((u - u0) / (u1 - u0) * nu)), min(nv - 1, int(j / courses * nv))
            chunks.setdefault(key, []).append((a, e, v0 + own.uniform(-.22, .1) / courses, v1))
    for key in sorted(chunks, key=lambda k: (k[1], k[0])):
        m = b.part(item, phase)
        for a, e, v0, v1 in chunks[key]:
            thick, skew, lift = own.uniform(0.06, 0.085), own.uniform(-.03, .03), own.uniform(0.06, 0.11)
            def ring(v, out, tight):
                l, r, h = a + 0.012 + tight, e - 0.012 - tight, thick
                q = surf((a + e) / 2, max(0.02, min(0.98, v))), normal(surf, (a + e) / 2, max(0.02, min(0.98, v)))
                def p(x, y):
                    return surf(x + (skew if v < v1 else 0), v) + q[1] * y
                w = r - l   # the lower edges reach under the neighbours, so no sun falls through the joints
                return [p(l - .045, out), p(r + .045, out), p(r, out + h * .55), p(r - w * .24, out + h), p(l + w * .24, out + h), p(l, out + h * .55)]
            m.solid(colors[0] if own.random() < 0.72 else own.choice(colors[1:]), [ring(v0, lift, 0.012), ring((v0 + v1) / 2, lift * 0.62, 0), ring(v1, 0.01, 0.02)], surf(a, v1) - surf(a, v0))


def reeded(b, item, phase, surf, u0, u1, nu, courses=4, thick=0.2, nv=1, bundle=0.32):
    """Reed roof over surf(u, v), one part per piece, in overlapping bundles."""
    for k in range(nv):
        for i in range(nu):
            a, e = u0 + (u1 - u0) * i / nu, u0 + (u1 - u0) * (i + 1) / nu
            lo, hi = k / nv - 0.06 * (k > 0), (k + 1) / nv   # the upper row covers the joint
            def place(x, y, out, a=a, e=e, lo=lo, hi=hi):
                u, v = a + (e - a) * x, lo + (hi - lo) * y
                return surf(u, v) + normal(surf, u, min(0.98, max(0.02, v))) * out
            b.part(item, phase).bundles(place, lambda row: max(3, round((e - a) / bundle)), courses, own, thick)


def brick(m, core, y0, y1, step, colors=("brick", "brick", "brickDark", "brickRed", "stone")):
    """Courses of stones around a tapering square body. core(y) gives the middle (x, z) and the half sizes (hx, hz)."""
    rows = round((y1 - y0) / step)
    for j in range(rows):
        lo, hi = y0 + (y1 - y0) * j / rows, y0 + (y1 - y0) * (j + 1) / rows
        for s in range(4):
            cx, cz, hx, hz = core((lo + hi) / 2)
            cx1, cz1, hx1, hz1 = core(hi)
            length, depth = (2 * hx, hz) if s % 2 == 0 else (2 * hz, hx)
            n = max(2, round(length / 0.36))
            cuts = [0.0] + sorted((i + (0.25 if j % 2 else -0.25) * (0 < i < n) + own.uniform(-.12, .12)) / n for i in range(1, n)) + [1.0]
            r = Matrix.Rotation(s * math.pi / 2, 3, "Y")
            tilt = ((hz if s % 2 == 0 else hx) - core(hi)[3 if s % 2 == 0 else 2]) * 2 / (hi - lo)
            for a, e in zip(cuts, cuts[1:]):
                out = own.uniform(0.0, 0.035)
                x0, x1 = -length / 2 + a * length + 0.007, -length / 2 + e * length - 0.007
                q = [r @ V((x, 0, z)) for x, z in ((x0, depth - 0.12), (x1, depth - 0.12), (x1, depth + out), (x0, depth + out))]
                top = [r @ V((x, 0, z - tilt * (hi - lo) / 2)) for x, z in ((x0, depth - 0.12), (x1, depth - 0.12), (x1, depth + out), (x0, depth + out))]
                low = V((cx, lo + 0.006, cz))
                m.solid(own.choice(colors), [[p + low for p in q], [p + V((cx1, hi - 0.006, cz1)) for p in top]])
    ends = []
    for y in (y0, y1):
        cx, cz, hx, hz = core(y)
        ends.append([V((cx + sx * (hx - .03), y, cz + sz * (hz - .03))) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    return m.solid("stoneDark", ends)


def fieldstones(m, a, b, y0, y1, thick, step=0.42):
    """Dry wall of field stones from a to b (x, z)."""
    a, b = V((a[0], 0, a[1])), V((b[0], 0, b[1]))
    along, length = (b - a).normalized(), (b - a).length
    turn = math.degrees(math.atan2(-along.z, along.x))
    rows = max(1, round((y1 - y0) / 0.27))
    m.box("stoneDark", tuple((a + b) / 2 + V((0, (y0 + y1) / 2, 0))), (length, y1 - y0 - 0.04, thick * 0.8), (0, turn, 0))
    for j in range(rows):
        n = max(1, round(length / step))
        h = (y1 - y0) / rows
        for i in range(n):
            w = length / n
            p = a + along * ((i + 0.5 + (0.22 if j % 2 else -0.05) * (0 < i < n - 1)) * w) + V((0, y0 + (j + 0.5) * h, 0))
            m.box(own.choice(("stone", "stone", "stoneDark", "brickDark_stone")), tuple(p), (w * own.uniform(.94, 1.06), h * own.uniform(.9, 1.0), thick * own.uniform(1.0, 1.18)), (own.uniform(-3, 3), turn + own.uniform(-4, 4), own.uniform(-3, 3)), 0.015)
    return m


def window(m, at, w, h, frame=0.09):
    """Glass with its bars. at(x, y, out), middle at 0, 0."""
    plate(m, "glass", [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], at, 0.03)
    for x0, y0, x1, y1, t in ((-w / 2, -h / 2 - .04, -w / 2, h / 2 + .04, frame), (w / 2, -h / 2 - .04, w / 2, h / 2 + .04, frame), (-w / 2, h / 2, w / 2, h / 2, frame), (-w / 2 - .06, -h / 2, w / 2 + .06, -h / 2, frame * 1.2),
                              (0, -h / 2, 0, h / 2, .045), (-w / 2, h / 6, w / 2, h / 6, .035), (-w / 2, -h / 6, w / 2, -h / 6, .035)):
        beam(m, at(x0, y0, 0.03), at(x1, y1, 0.03), t, t, "oak", 0)
    return m


# ---------------------------------------------------------------- the half-timbered house

FLOOR = 0.8


def ridge_a(z):   # high at the front, hanging in the middle
    t = (3.55 - z) / 7.1
    return 7.15 - 0.75 * t - 0.5 * math.sin(math.pi * t) * 0.8


def ridge_b(x):
    t = max(0.0, min(1.0, x / 5.05))
    return 5.35 + 0.85 * t ** 1.7


def roof_a(x, z=3.0, inset=0.0):
    t = max(0.0, 1 - abs(x + 2.1) / 2.62)
    return 2.42 + (ridge_a(z) - 2.42) * t ** 1.22 - inset


def roof_b(z, x=4.6, inset=0.0):
    t = max(0.0, 1 - abs(z + 0.9) / 2.45)
    return 2.8 + (ridge_b(x) - 2.8) * t ** 1.18 - inset


def timber():
    b = Building("timber")
    # 0: base of field stones
    for a, e in (((-4.2, 2.95), (-2.1, 2.95)), ((-2.1, 2.95), (0, 2.95)), ((-4.15, 0), (-4.15, 3)), ((-4.15, -3), (-4.15, 0)), ((-4.2, -2.95), (-2.1, -2.95)), ((-2.1, -2.95), (0, -2.95)), ((-0.05, 1), (-0.05, 3)),
                 ((0, -2.75), (2.3, -2.75)), ((2.3, -2.75), (4.6, -2.75)), ((4.55, -2.8), (4.55, -0.9)), ((4.55, -0.9), (4.55, 1)), ((2.1, 0.95), (4.6, 0.95)), ((0.0, 2.25), (2.1, 2.25)), ((2.05, 1), (2.05, 2.3))):
        fieldstones(b.part("Stone", 0), a, e, 0, FLOOR, 0.3)

    # 1: the frame
    P = lambda *a, **k: beam(b.part("Post", 1), *a, **k)
    s, top = FLOOR + 0.13, 2.92
    for a, e in (((-4.32, s, 3.06), (-2.1, s, 3.06)), ((-2.1, s, 3.06), (0.12, s, 3.06)), ((-4.24, s, -3), (-4.24, s, 3.1)), ((-4.32, s, -3.04), (0.1, s, -3.04)), ((0.04, s, 1), (0.04, s, 3)),
                 ((0, s, -2.84), (4.7, s, -2.84)), ((4.64, s, -2.9), (4.64, s, 1.1)), ((2.0, s, 1.04), (4.7, s, 1.04)), ((0.0, s, 2.33), (0.62, s, 2.33)), ((2.1, s, 1.0), (2.1, s, 2.4))):
        P(a, e, 0.27, 0.27)
    for x, z in ((-4.17, 3.0), (-0.02, 3.0), (-4.17, -2.98), (-0.02, -2.98)):
        P((x, s, z), (x, top + 0.1, z), 0.27)
    for x, z in ((4.58, 0.98), (4.58, -2.78), (2.1, 2.3), (0.1, 2.3)):
        P((x, s, z), (x, 3.2 if x > 3 else 2.85, z), 0.25)
    F = 3.05   # front of wing A
    for x in (-3.35, -2.1, -0.85):
        P((x, s, F), (x, 4.0, F), 0.19)
    P((-3.5, 4.05, F + 0.03), (-0.7, 4.05, F + 0.03), 0.25)   # ends under the tiles, as all beams along the gables
    m = b.part("Post", 1)   # braces of the ground floor
    for x0, x1 in ((-4.05, -3.45), (-0.15, -0.75)):
        beam(m, (x0, 2.75, F), (x1, 1.05, F), 0.13)
    m = b.part("Post", 1)   # twin posts and curved braces under the ridge
    for x in (-2.27, -1.93):
        beam(m, (x, 4.1, F), (x, 6.35, F), 0.15)
    for sx in (-1, 1):
        pts = [V((-2.1 + sx * o, y, F)) for o, y in ((0.75, 5.33), (0.6, 5.62), (0.38, 5.85), (0.12, 5.98))]
        for p, q in zip(pts, pts[1:]):
            beam(m, p, q, 0.12, bend=0)
    P((-2.85, 5.3, F + 0.03), (-1.35, 5.3, F + 0.03), 0.21)
    m = b.part("Post", 1)   # brackets along the front
    for x, y in ((-4.17, 2.95), (-0.02, 2.95), (-2.75, 5.3), (-1.45, 5.3), (-3.4, 4.05), (-0.8, 4.05)):
        console(m, (x, y + 0.08, F + 0.08), (0, 0, 1))
    for z, sign in ((3.32, 1), (-3.32, -1)):   # the verge follows the hanging roof
        for sx in (-1, 1):
            for lo, hi in ((0.02, 0.5), (0.5, 0.97)):
                m = b.part("Post", 1)
                pts = [V((-2.1 + sx * 2.62 * (1 - t), roof_a(-2.1 + 2.62 * (1 - t), z) - 0.12, z)) for t in [lo + (hi - lo) * i / 3 for i in range(4)]]
                for p, q in zip(pts, pts[1:]):
                    beam(m, p - (q - p).normalized() * 0.02, q + (q - p).normalized() * 0.02, 0.17, 0.24, bend=0.01)
    for z0, z1 in ((4.0, 1.7), (1.72, -0.9), (-0.88, -3.75)):
        m = b.part("Post", 1)
        zm = (z0 + z1) / 2
        beam(m, (-2.1, ridge_a(z0) + 0.16, z0), (-2.1, ridge_a(zm) + 0.16, zm), 0.36, 0.42, bend=0)
        beam(m, (-2.1, ridge_a(zm) + 0.16, zm + .03), (-2.1, ridge_a(z1) + 0.16, z1), 0.36, 0.42, bend=0)
        for z in ((3.1, 1.75) if z0 > 3 else (0.3, -0.85) if z0 > 0 else (-2.6,)):
            m.box("iron", (-2.1, ridge_a(z) + 0.16, z), (0.41, 0.47, 0.13), (6, 0, 0))
            for y in (-.13, 0, .13):
                m.ball("iron", (-1.89, ridge_a(z) + .16 + y, z), (.06, .06, .06), 1)
    for x in (-3.1, -2.1, -1.1):   # back gable, plainer
        P((x, s, -3.03), (x, 4.0 if x != -2.1 else 6.1, -3.03), 0.18)
    P((-3.3, 4.0, -3.05), (-0.9, 4.0, -3.05), 0.22)
    for z in (-1.0, 1.0):
        P((-4.2, s, z), (-4.2, top, z), 0.19)
    P((-4.22, top - 0.08, -3.1), (-4.22, top - 0.08, 3.15), 0.2)
    # wing B
    for x0, x1 in ((-0.9, 2.2), (2.2, 5.45)):
        m = b.part("Post", 1)
        beam(m, (x0, ridge_b(x0) + 0.14, -0.9), (x1, ridge_b(x1) + 0.14, -0.9), 0.34, 0.38, bend=0.01, side=(0, 0, 1))
        for x in ((1.2,) if x0 < 0 else (4.75,)):
            m.box("iron", (x, ridge_b(x) + 0.14, -0.9), (0.13, 0.44, 0.4), (0, 0, 10))
            for y in (-.13, 0, .13):
                m.ball("iron", (x, ridge_b(x) + .14 + y, -.69), (.06, .06, .06), 1)
    G = 4.64
    for z in (-1.85, -0.9, 0.05):
        P((G, s, z), (G, 3.2 if z != -0.9 else 5.5, z), 0.18)
    for y, h in ((2.05, 1.95), (3.25, 1.85), (4.4, 0.95)):
        P((G + 0.03, y, -0.9 - h), (G + 0.03, y, -0.9 + h), 0.19)
    m = b.part("Post", 1)
    for z0, z1 in ((0.9, 0.12), (-2.7, -1.92)):
        beam(m, (G, 3.1, z0), (G, 2.15, z1), 0.12)
    for z in (-2.3, 0.5):
        console(m, (G + 0.06, 3.35, z), (1, 0, 0), 0.18)
    for z in (-1.6, -0.2):
        console(m, (G + 0.06, 4.45, z), (1, 0, 0), 0.18)
    for sz in (-1, 1):
        m = b.part("Post", 1)
        pts = [V((4.92, roof_b(-0.9 + 2.45 * (1 - t), 4.92) - 0.12, -0.9 + sz * 2.45 * (1 - t))) for t in (0.02, 0.27, 0.5, 0.74, 0.97)]
        for p, q in zip(pts, pts[1:]):
            beam(m, p - (q - p).normalized() * 0.02, q + (q - p).normalized() * 0.02, 0.24, 0.17, bend=0.01, side=(0, 1, 0))
    for x in (1.5, 3.1):
        P((x, s, -2.83), (x, 3.1, -2.83), 0.18)
    P((0, 3.1, -2.85), (4.7, 3.1, -2.85), 0.19)
    P((2.0, 3.12, 1.05), (4.7, 3.12, 1.05), 0.19)
    # porch and dormer
    P((-0.05, 2.78, 2.36), (2.3, 2.78, 2.36), 0.2)
    P((2.12, 3.0, 2.45), (2.12, 3.75, 0.8), 0.16)
    m = b.part("Post", 1)
    for z in (1.2, 2.4):
        beam(m, (-0.3, 3.3, z), (-0.3, 4.75, z), 0.2)
    beam(m, (-0.3, 3.72, 1.1), (-0.3, 3.72, 2.5), 0.2)
    beam(m, (-0.3, 4.72, 1.1), (-0.3, 4.72, 2.5), 0.17)
    m = b.part("Post", 1)
    beam(m, (0.2, 5.38, 1.8), (-1.45, 5.42, 1.8), 0.17)
    for sz in (-1, 1):
        beam(m, (0.02, 4.55, 1.8 + sz * 0.95), (0.02, 5.33, 1.8 + sz * 0.05), 0.13)

    # 2 and 3: wattle in every field, then white plaster over it
    front = lambda z, d: (lambda x, y, o: V((x, y, z + d * o)))
    side = lambda x, d: (lambda z, y, o: V((x + d * o, y, z)))
    in_a, in_back, in_b = (lambda x: roof_a(x, 3.0, 0.1)), (lambda x: roof_a(x, -3.0, 0.1)), (lambda z: roof_b(z, 4.6, 0.1))
    fields = []
    for at, inside, edges in ((front(2.97, 1), in_a, (-4.2, -3.35, -2.1, -0.85, 0)), (front(-2.95, -1), in_back, (-4.2, -2.1, 0))):
        for x0, x1 in zip(edges, edges[1:]):
            fields.append((outline(x0, x1, FLOOR, lambda x: min(4.02, inside(x))), at))
        for x0, x1 in ((-4.2, -2.1), (-2.1, 0)):
            fields.append((outline(x0, x1, 4.02, inside, 10), at))
    for z0, z1 in ((-3, -1), (-1, 1), (1, 3)):
        fields.append((outline(z0, z1, FLOOR, lambda z: 2.95), side(-4.17, -1)))
    fields.append((outline(1, 3, FLOOR, lambda z: 2.95), side(-0.03, 1)))
    for x0, x1 in ((0, 1.5), (1.5, 3.1), (3.1, 4.6)):
        fields.append((outline(x0, x1, FLOOR, lambda z: 3.2), front(-2.77, -1)))
    for z0, z1 in ((-2.8, -0.9), (-0.9, 1)):
        fields.append((outline(z0, z1, FLOOR, lambda z: min(3.25, in_b(z))), side(4.57, 1)))
        fields.append((outline(z0, z1, 3.25, in_b, 10), side(4.57, 1)))
    fields.append((outline(2.1, 4.6, FLOOR, lambda z: 3.25), front(0.97, 1)))
    fields.append((outline(0, 0.62, FLOOR, lambda z: 2.8), front(2.27, 1)))
    fields.append((outline(1.72, 2.1, FLOOR, lambda z: 2.8), front(2.27, 1)))
    fields.append((outline(1, 2.3, FLOOR, lambda z: 3.45 - (z - 0.95) * 0.5), side(2.07, 1)))
    fields.append((outline(0.62, 1.72, 2.5, lambda z: 2.85), front(2.27, 1)))
    gable = [(1.2, 3.35), (2.4, 3.35), (2.4, 4.72), (1.8, 5.3), (1.2, 4.72)]
    fields.append((gable, side(-0.33, 1)))
    for z, d in ((1.23, -1), (2.37, 1)):
        fields.append(([(-0.3, 3.4), (-0.3, 4.72), (-1.25, 4.72), (-0.85, 4.3)], front(z, d)))
    for shape, at in fields:
        woven(b.part("Rods", 2), shape, at)
    for shape, at in fields:
        plate(b.part("Daub", 3), "white_plaster", shape, at, 0.13, 0.01)

    # 4: tiles
    slope_a = lambda sx: (lambda z, t: V((-2.1 + sx * 2.62 * (1 - t), roof_a(-2.1 + 2.62 * (1 - t), z), z)))
    slope_b = lambda sz: (lambda x, t: V((x, roof_b(-0.9 + 2.45 * (1 - t), x), -0.9 + sz * 2.45 * (1 - t))))
    porch = lambda x, t: V((x, 2.86 + 0.95 * t, 2.8 - 1.85 * t))
    eave = lambda sz: (lambda x, t: V((x, 4.52 + 0.84 * max(0, t) ** 1.1, 1.8 + sz * 1.0 * (1 - t))))
    under_a = lambda p: p.x < 0.6 and p.y < roof_a(p.x, p.z) - 0.12
    under_b = lambda p: p.x > -1.6 and -3.35 < p.z < 1.55 and p.y < roof_b(p.z, p.x) - 0.15
    in_dormer = lambda p: 1.25 < p.z < 2.35 and -1.2 < p.x < -0.25
    tiled(b, "Tile", 4, slope_a(-1), -3.45, 3.5, 0.43, 14, 4, 3)
    tiled(b, "Tile", 4, slope_a(1), -3.45, 3.5, 0.43, 14, 4, 3, lambda p: under_b(p) or in_dormer(p))
    tiled(b, "Tile", 4, slope_b(1), -1.4, 5.0, 0.43, 10, 3, 3, under_a)
    tiled(b, "Tile", 4, slope_b(-1), -1.4, 5.0, 0.43, 10, 3, 3, under_a)
    tiled(b, "Tile", 4, porch, 0.1, 2.35, 0.38, 6, 2, 1)
    for sz in (-1, 1):
        tiled(b, "Tile", 4, eave(sz), -1.35, 0.15, 0.36, 5, 1, 1, under_a)

    # 5: windows, bays and the door
    for cx in (-2.72, -1.48):
        m = b.part("Post", 5)
        at = front(3.42, 1)
        window(m, lambda x, y, o: at(cx + x, 2.98 + y, o), 0.56, 0.95)
        for i in range(4):   # breast of planks
            beam(m, (cx - 0.38, 1.98 + 0.14 * i, 3.45), (cx + 0.38, 1.98 + 0.14 * i, 3.45), 0.13, 0.09, "oak", 0.01)
        for sx in (-1, 1):
            shape = [(3.0, 1.9), (3.5, 1.9), (3.5, 2.5), (3.42, 2.95), (3.46, 3.35), (3.72, 3.72), (3.0, 3.85)]
            plate(m, "oak", shape, side(cx + sx * 0.41, 1), 0.09)
        for x in (-0.27, 0, 0.27):
            m.solid("oak", [[V((cx + x + k, y, z)) for z, y in ((3.0, 1.9), (3.46, 1.9), (3.3, 1.72), (3.02, 1.55))] for k in (-.05, .05)], (0, 1, 0))
        hood = lambda u, t: V((cx + u, 3.62 + 0.42 * t ** 0.7, 3.86 - 0.75 * t))
        for j in range(3):
            for i in range(3 + j % 2):
                w = 0.33
                x = -0.5 + (i + 0.5) * w - (j % 2) * w / 2
                l, r = max(-.52, x - w / 2), min(.52, x + w / 2)
                n = V((0, .86, .5))
                m.solid(own.choice(("tile", "tile", "tileDark", "tileLight")), [[hood(q, t) + n * (o + k) for q, k in ((l + .01, 0), (r - .01, 0), (r - .05, .06), (l + .05, .06))] for t, o in ((j / 3, .06), (min(1, (j + 1.3) / 3), 0.0))], (0, 0, 1))
    m = b.part("Post", 5)   # dormer
    window(m, lambda z, y, o: V((-0.24 + o, 4.22 + y, 1.8 + z)), 0.6, 0.72)
    m = b.part("Post", 5)   # right gable: upper and lower window
    window(m, lambda z, y, o: V((4.68 + o, 3.82 + y, -0.9 + z)), 0.55, 0.75)
    m = b.part("Post", 5)
    window(m, lambda x, y, o: V((-4.27 - o, 2.0 + y, x)), 0.7, 0.8)
    m = b.part("Post", 5)
    window(m, lambda x, y, o: V((2.3 + x, 2.1 + y, -2.88 - o)), 0.7, 0.8)
    m = b.part("Post", 5)   # door
    for x in (0.68, 1.68):
        beam(m, (x, FLOOR, 2.36), (x, 2.55, 2.36), 0.17, bend=0.01)
    beam(m, (0.6, 2.56, 2.37), (1.76, 2.56, 2.37), 0.17, bend=0.01)
    m = b.part("Post", 5)
    for i in range(5):
        x = 0.77 + 0.166 * i
        beam(m, (x + 0.08, FLOOR + 0.03, 2.33), (x + 0.08, 2.47, 2.33), 0.155, 0.07, "oak", 0.008)
    for y in (1.05, 1.62, 2.2):
        beam(m, (0.8, y, 2.38), (1.56, y + own.uniform(-.05, .05), 2.38), 0.13, 0.05, "oakDark_wood", 0.008)
    m.box("iron", (1.47, 1.68, 2.43), (0.1, 0.17, 0.03)).cone("iron", (1.47, 1.55, 2.44), 0.055, 0.055, 0.03, 8, (90, 0, 0))

    # 6: chimney and steps
    def core(y):
        k = 0.78 - 0.23 * min(1, y / 2.6) - 0.10 * max(0, min(1, (y - 2.6) / 1.9)) - 0.17 * max(0, min(1, (y - 4.5) / 1.6))
        return 3.35, 1.62 - 0.16 * min(1, y / 4), k, k * 0.82
    for lo, hi in ((0, 0.75), (0.75, 1.75), (1.75, 2.6), (2.6, 3.5), (3.5, 4.4), (4.4, 5.3), (5.3, 6.2)):
        m = b.part("Stone", 6)
        brick(m, core, lo, hi, 0.2)
        if lo in (0.75, 2.6 - 0.85, 4.4):
            y = lo
            cx, cz, hx, hz = core(y)
            if lo == 4.4:
                for i in range(7):
                    m.box("oak", (cx - 0.72 + 0.24 * i, y + 0.12, cz), (0.2, 0.07, 1.5), (0, own.uniform(-3, 3), 0))
                for sx in (-1, 1):
                    beam(m, (cx + sx * 0.38, y - 0.25, cz + hz), (cx + sx * 0.42, y + 0.08, cz + hz + 0.28), 0.09, bend=0)
                    beam(m, (cx + sx * hx, y - 0.25, cz), (cx + sx * (hx + 0.28), y + 0.08, cz), 0.09, bend=0)
            for sz in (-1, 1):
                beam(m, (cx - hx - 0.1, y, cz + sz * (hz + 0.03)), (cx + hx + 0.1, y, cz + sz * (hz + 0.03)), 0.16, 0.12, bend=0.01)
                beam(m, (cx + sz * (hx + 0.03), y, cz - hz - 0.1), (cx + sz * (hx + 0.03), y, cz + hz + 0.1), 0.16, 0.12, bend=0.01)
        if hi == 6.2:
            cx, cz = core(6.2)[:2]
            m.box("oak", (cx, 6.23, cz), (0.72, 0.09, 0.62))
            for dx, r, h in ((-0.12, 0.09, 0.32), (0.13, 0.1, 0.58)):
                m.cone("brickDark_plain", (cx + dx, 6.27, cz), r, r * 0.92, h, 8).cone("iron", (cx + dx, 6.27 + h - .06, cz), r * 1.18, r * 1.18, 0.07, 8).cone("black", (cx + dx, 6.27 + h + .005, cz), r * .8, r * .8, 0.012, 8)
    for i in range(6):   # wide steps of split stone, lowest first
        m = b.part("Stone", 6)
        y, z = 0.13 * (i + 1), 4.15 - 0.3 * i
        half = 1.25 - 0.045 * i
        cuts = [-half, -half * own.uniform(.3, .5), half * own.uniform(-.05, .15), half * own.uniform(.5, .65), half]
        for x0, x1 in zip(cuts, cuts[1:]):
            deep = 0.42 if i < 5 else 0.62
            m.box(own.choice(("stone", "stone", "stoneDark")), (1.2 + (x0 + x1) / 2, y - 0.07, z - deep / 2 + own.uniform(-.03, .03)), (x1 - x0 - 0.02, 0.14, deep), (own.uniform(-1.5, 1.5), own.uniform(-2, 2), own.uniform(-1.5, 1.5)), 0.012)
        m.box("stoneDark", (1.2, y / 2 - 0.07 if y > .2 else 0.02, z - 0.3), (2 * half - 0.1, max(0.03, y - 0.1), 0.3))
    return b


# ---------------------------------------------------------------- the four buildings of the craft village

def ring(a, r, y=0.0):
    return V((r * math.cos(math.radians(a)), y, r * math.sin(math.radians(a))))


def granary():
    b = Building("granary")
    for i in range(8):   # notched stones keep the floor dry and the mice away
        r = 1.25 if i else 0
        p = ring(i * 360 / 7, r)
        m = b.part("Stone", 0)
        m.lathe("stone", [(0, 0.24), (0.32, 0.19), (0.44, 0.2)], 6).box("stoneDark", (0, 0.49, 0), (0.62, 0.1, 0.58), (0, 20 * i, 0), 0.02)
        for v in m.bm.verts:
            v.co += p
    for i in range(4):
        beam(b.part("Post", 1), (-1.55 + abs(i - 1.5) * .18, 0.62, -1.2 + 0.8 * i), (1.55 - abs(i - 1.5) * .18, 0.62, -1.2 + 0.8 * i), 0.17)
    for i in range(8):   # floor
        x = -1.54 + 0.44 * i
        h = math.sqrt(max(0.1, 1.82 ** 2 - x * x))
        beam(b.part("Post", 1), (x, 0.75, -h), (x, 0.75, h), 0.42, 0.09, "oak", 0.01, (1, 0, 0))
    n = 9
    for k, (y0, y1) in enumerate(((0.79, 1.65), (1.65, 2.74))):
        for i in range(n):
            a0, a1 = 90 - 20 + i * 360 / n, 90 - 20 + (i + 1) * 360 / n
            if k == 1 and i == 0:
                continue   # the hatch
            m = b.part("Daub", 2)
            belly = lambda y: 1.6 + 0.1 * math.sin(math.pi * (y - 0.79) / 1.75)
            steps = 3
            for s in range(steps):
                q0, q1 = a0 + (a1 - a0) * s / steps, a0 + (a1 - a0) * (s + 1) / steps
                ys = [y0, (y0 + y1) / 2, y1]
                rings = [[ring(q0, belly(y), y), ring(q1, belly(y), y), ring(q1, belly(y) - 0.2, y), ring(q0, belly(y) - 0.2, y)] for y in ys]
                m.solid("daub", rings)
    cone = lambda u, v: ring(-u, 2.35 * (1 - v) + 0.02, 2.33 + 1.35 * v)
    reeded(b, "Thatch", 3, lambda u, v: cone(u, v * 0.56), 0, 360, 9, 3, 0.17, 1, 9)
    reeded(b, "Thatch", 3, lambda u, v: cone(u, 0.5 + v * 0.5), 0, 360, 5, 3, 0.17, 1, 15)
    return b


def pen():
    b = Building("pen")
    X, Z = 4.2, 4.0
    posts = [(-X + 1.4 * i, Z) for i in range(7) if i not in (3,)] + [(X, Z - 1.333 * i) for i in range(1, 7)] + [(X - 1.4 * i, -Z) for i in range(1, 7)] + [(-X, -Z + 1.333 * i) for i in range(1, 6)]
    for x, z in posts:
        b.part("Post", 0).trunk("oakDark", ((x, 0, z, 0.1), (x + own.uniform(-.03, .03), 0.7, z, 0.09), (x, 1.32, z, 0.075)), 6).cone("cut", (x, 1.32, z), 0.07, 0.01, 0.1, 6)
    def fence(x0, z0, x1, z1):
        a, e = V((x0, 0, z0)), V((x1, 0, z1))
        d, out = (e - a), (e - a).normalized().cross(V((0, 1, 0)))
        woven(b.part("Rods", 1), outline(0, d.length, 0.04, lambda x: 1.05), lambda x, y, o: a + d.normalized() * x + V((0, y, 0)) + out * o, 0.11)
    for i in range(6):
        if i not in (2, 3):   # the gate, see d_pen
            fence(-X + 1.4 * i, Z, -X + 1.4 * (i + 1), Z)
        fence(-X + 1.4 * i, -Z, -X + 1.4 * (i + 1), -Z)
        for x in (-X, X):
            fence(x, -Z + 1.333 * i, x, -Z + 1.333 * (i + 1))
    # the shelter along the back
    for x in (-3.4, 0, 3.4):
        beam(b.part("Post", 2), (x, 0, -3.5), (x, 1.75, -3.5), 0.19)
        beam(b.part("Post", 2), (x, 0, -1.1), (x, 2.45, -1.1), 0.2)
        beam(b.part("Post", 2), (x, 1.7, -3.9), (x, 2.62, -0.7), 0.15, side=(1, 0, 0))
    for x0, x1 in ((-3.75, 0), (0, 3.75)):
        beam(b.part("Post", 2), (x0, 1.78, -3.5), (x1, 1.78, -3.5), 0.16)
        beam(b.part("Post", 2), (x0, 2.45, -1.1), (x1, 2.45, -1.1), 0.17)
    reeded(b, "Thatch", 3, lambda u, v: V((u, 1.78 + 1.0 * v, -4.05 + 3.6 * v)), -3.9, 3.9, 5, 3, 0.2, 2)
    return b


def workshop():
    b = Building("workshop")
    frames = (-3.0, -1.0, 1.0, 3.0)
    slope = lambda sz: (lambda x, v: V((x, 1.75 + 2.0 * v, -1.5 + sz * 2.35 * (1 - v))))
    for x in frames:
        beam(b.part("Post", 0), (x, 0, -3.35), (x, 1.95, -3.35), 0.2)
        beam(b.part("Post", 0), (x, 0, 0.35), (x, 1.95, 0.35), 0.21)
        m = b.part("Post", 0)
        beam(m, (x, 1.98, -3.45), (x, 1.98, 0.45), 0.17)
        beam(m, (x, 2.0, -1.5), (x, 3.65, -1.5), 0.15)
    for z, y in ((-3.35, 1.95), (0.35, 1.95), (-1.5, 3.68)):
        beam(b.part("Post", 0), (-3.35, y + .1, z), (3.35, y + .1, z), 0.17)
    reeded(b, "Thatch", 1, slope(1), -3.5, 3.5, 5, 4, 0.2)
    reeded(b, "Thatch", 1, slope(-1), -3.5, 3.5, 5, 4, 0.2)
    for x0, x1 in zip(frames, frames[1:]):
        woven(b.part("Rods", 2), outline(x0, x1, 0.03, lambda x: 1.95), lambda x, y, o: V((x, y, -3.35 + o)))
    for sx in (-1, 1):
        for z0, z1 in ((-3.35, -1.5), (-1.5, 0.35)) if sx < 0 else ((-3.35, -1.5),):
            woven(b.part("Rods", 2), outline(z0, z1, 0.03, lambda z: 1.95), lambda z, y, o: V((sx * 3.0 + o, y, z)))
    # the kiln: stone foot, fire below, two rings of clay, a neck
    c = V((1.25, 0, 2.2))
    for i in range(6):
        a = 90 + 30 + i * 300 / 6
        m = b.part("Stone", 3)
        for k in range(2):
            for j in range(2):
                p = c + ring(a + 25 * k + 12, 1.05, 0.13 + 0.25 * j)
                m.box(own.choice(("stone", "stoneDark", "brickDark_stone")), tuple(p), (0.46, 0.25, 0.36), (own.uniform(-4, 4), 90 - (a + 25 * k + 12), own.uniform(-4, 4)), 0.02)
    dome = [(0.48, 1.08), (0.85, 1.05), (1.2, 0.86), (1.5, 0.56), (1.68, 0.34)]
    for lo, hi, n in ((0, 1, 6), (1, 3, 5)):
        for i in range(n):
            a0, a1 = 90 + 20 + i * (320 / n), 90 + 20 + (i + 1) * (320 / n)
            if lo:
                a0, a1 = 90 + i * 360 / n, 90 + (i + 1) * 360 / n
            m = b.part("Daub", 3)
            for s in range(3):
                q0, q1 = a0 + (a1 - a0) * s / 3, a0 + (a1 - a0) * (s + 1) / 3
                m.solid("daub" if (i + lo) % 2 else "clay_daub", [[c + ring(q0, r, y), c + ring(q1, r, y), c + ring(q1, r - .17, y), c + ring(q0, r - .17, y)] for y, r in dome[lo:hi + 1]])
    m = b.part("Daub", 3)
    for i in range(8):
        m.solid("clay_daub", [[c + ring(45 * i, r, y), c + ring(45 * i + 45, r, y), c + ring(45 * i + 45, r - .13, y), c + ring(45 * i, r - .13, y)] for y, r in ((1.5, 0.58), (1.72, 0.33), (2.05, 0.27), (2.1, 0.31))])
    return b


def hall():
    b = Building("hall")
    W, L = 2.95, 3.3
    slope = lambda sx: (lambda z, v: V((sx * 3.65 * (1 - v), 1.72 + 3.6 * max(0, v) ** 0.95 + 3.6 * min(0, v), z)))
    # 0: carved stones, the ancestors at the entrance and at the sides
    def stele(x, z, h, turn, face=True):
        m = b.part("Stone", 0)
        body = [(-.36, 0), (.36, 0), (.4, h * .55), (.34, h * .7), (.2, h * .76), (.22, h * .9), (.12, h), (-.12, h), (-.22, h * .9), (-.2, h * .76), (-.34, h * .7), (-.4, h * .55)]
        r = Matrix.Rotation(math.radians(turn), 3, "Y")
        at = lambda u, y, o: V((x, 0, z)) + r @ V((u, y, o))
        plate(m, "marble", body, at, 0.3)
        if face:
            nose = h * .87
            plate(m, "marble", [(-.025, nose - .12), (.025, nose - .12), (.02, nose), (-.02, nose)], at, 0.05, 0.17)
            for s in (-1, 1):
                plate(m, "marble", [(s * .03, nose + .02), (s * .17, nose + .035), (s * .17, nose - .005), (s * .03, nose - .02)], at, 0.04, 0.16)
                plate(m, "stoneDark_plain", [(s * .05, nose - .03), (s * .11, nose - .03), (s * .11, nose - .07), (s * .05, nose - .07)], at, 0.02, 0.152)
                arm = [(s * .33, h * .66), (s * .39, h * .62), (s * .3, h * .43), (s * .06, h * .36), (s * .06, h * .41), (s * .25, h * .47)]
                plate(m, "marble", arm, at, 0.05, 0.17)
            for i in range(5):   # collar of beads
                t = math.pi * (0.15 + 0.7 * i / 4)
                p = at(.2 * math.cos(t), h * .72 - .09 * math.sin(t), 0.16)
                m.ball("linen_plain", tuple(p), (.05, .05, .04), 1)
        for y in (.12, .24):   # zigzag at the foot
            for i in range(6):
                u = -.3 + .1 * i
                q = ((u, h * y), (u + .1, h * y + .06)) if i % 2 else ((u, h * y + .06), (u + .1, h * y))
                plate(m, "stoneDark_plain", [q[0], q[1], (q[1][0], q[1][1] + .035), (q[0][0], q[0][1] + .035)], at, 0.02, 0.15)
        for i in range(3):
            m.ball("stoneDark", (x + .4 * math.cos(i * 2.1 + x), 0.05, z + .3 * math.sin(i * 2.1 + x)), (.36, .24, .3), 1, .02)
    for x, z, h, t in ((-2.35, 4.0, 2.15, 12), (2.35, 4.0, 2.05, -12), (-3.9, 2.0, 1.6, -90), (3.9, 2.0, 1.55, 90), (-3.9, -1.6, 1.45, -90), (3.9, -1.6, 1.5, 90)):
        stele(x, z, h, t)
    # 1: carved oak columns and the frame
    def column(x, z, h, thick=0.27):
        m = b.part("Post", 1)
        m.lathe("stoneDark", [(0, .4), (.14, .36), (.2, .3)], 8)
        prof = [(.18, .21), (.34, .23), (.4, .17)]
        k = h - .9
        for i in range(4):
            y = .45 + k * i / 4
            prof += [(y, .19), (y + k * .1, .2), (y + k * .14, .145), (y + k * .2, .19)]
        prof += [(h - .4, .18), (h - .28, .3), (h - .1, .3), (h, .2)]
        m.lathe("oak", prof, 8)
        for i in range(8):   # painted collar of notches
            a = i * 45 + 22
            m.box("ochre" if i % 2 else "linen_plain", tuple(ring(a, .29, h - .2)), (.13, .13, .05), (0, 90 - a, 0))
        for s in (-1, 1):   # a pair of horns
            m.tube("linen_plain", [V((s * .1, h - .55, .2)), V((s * .26, h - .5, .27)), V((s * .32, h - .33, .3))], (.045, .035, .008), 5)
        for v in m.bm.verts:
            v.co += V((x, 0, z))
    for x, z, h in ((-1.05, 3.25, 3.35), (1.05, 3.25, 3.35), (0, -1.1, 4.95), (0, 1.2, 4.95)):
        column(x, z, h)
    for sx in (-1, 1):
        for z in (-3.2, -1.1, 1.1, 3.25):
            beam(b.part("Post", 1), (sx * W, 0, z), (sx * W, 2.15, z), 0.22)
        beam(b.part("Post", 1), (sx * W, 2.2, -3.6), (sx * W, 2.2, 3.7), 0.2)
    for z in (-3.2, 3.25):
        m = b.part("Post", 1)
        beam(m, (-W - .2, 2.32, z), (W + .2, 2.32, z), 0.2) if z < 0 else beam(m, (-W * .72, 3.4, z), (W * .72, 3.4, z), 0.22)
        for sx in (-1, 1):
            beam(m, (sx * 3.5, 1.75, z + (.35 if z > 0 else -.3)), (-sx * .28, 5.62, z + (.35 if z > 0 else -.3)), 0.15, bend=0)
    beam(b.part("Post", 1), (0, -.0, -3.2), (0, 5.0, -3.2), 0.22)
    for z0, z1 in ((-3.75, 0), (0, 3.85)):
        beam(b.part("Post", 1), (0, 5.08, z0), (0, 5.08, z1), 0.21)
    # 2: roof, 3 and 4: walls
    for sx in (-1, 1):
        reeded(b, "Thatch", 2, slope(sx), -3.7, 3.7, 4, 3, 0.2, 2)
    walls = []
    for sx in (-1, 1):
        for z0, z1 in ((-3.2, -1.1), (-1.1, 1.1), (1.1, 3.25)):
            walls.append((outline(z0, z1, 0.02, lambda z: 2.12), (lambda s: lambda z, y, o: V((s * (W + o), y, z)))(sx), sx))
        inside = lambda x: 1.72 + 3.6 * (1 - abs(x) / 3.65) ** 0.95 - .06
        walls.append((outline(min(0, sx * W), max(0, sx * W), 0.02, inside), lambda x, y, o: V((x, y, -3.2 - o)), 0))
        walls.append((outline(min(sx * 1.3, sx * W), max(sx * 1.3, sx * W), 0.02, lambda x: min(3.3, inside(x))), lambda x, y, o: V((x, y, 3.25 + o)), 0))
    for shape, at, _ in walls:
        woven(b.part("Rods", 3), shape, at)
    for shape, at, sx in walls:
        m = b.part("Daub", 4)
        plate(m, "daub", shape, at, 0.17)
        x0, x1 = min(p[0] for p in shape), max(p[0] for p in shape)
        n = max(3, round((x1 - x0) / .34) // 2 * 2 + 1)
        for i in range(n):   # painted band: white triangles over red ones
            a, e = x0 + (x1 - x0) * (i + .06) / n, x0 + (x1 - x0) * (i + .94) / n
            plate(m, "white_plain", [(a, 1.0), (e, 1.0), ((a + e) / 2, 1.3)], at, .015, .09)
            plate(m, "ochre", [(a, .93), (e, .93), ((a + e) / 2, .63)], at, .015, .09)
        plate(m, "ochre", [(x0, .04), (x1, .04), (x1, .36), (x0, .36)], at, .012, .088)
        if x1 - x0 > 1.9:   # the sun, a spiral of dots
            for i in range(16):
                r, t = .06 + .021 * i, i * .72
                p = [((x0 + x1) / 2 + r * math.cos(t) + dx, 1.72 + r * math.sin(t) * .95 + dy) for dx, dy in ((-.035, -.035), (.035, -.035), (.035, .035), (-.035, .035))]
                if max(q[1] for q in p) < 2.1:
                    plate(m, "white_plain", p, at, .015, .09)
    return b


# ---------------------------------------------------------------- what stands around, one model each

def turned(m, material, profile, n, at):
    """Turned body like Model.lathe, but anywhere."""
    return m.solid(material, [[ring((k + .5) * 360 / n, r, y) + V(at) for k in range(n)] for y, r in profile], (0, 1, 0))


def lantern(m, p, chain=0.3):
    """Iron lantern on a chain; p is where the chain is tied."""
    x, y, z = p
    for i in range(int(chain / 0.06)):
        m.box("iron", (x, y - .03 - .06 * i, z), (.035, .06, .012), (0, 90 * (i % 2), 0))
    y -= chain
    m.cone("iron", (x, y - .2, z), .23, .05, .2, 6).cone("iron", (x, y - .24, z), .24, .24, .04, 6).cone("lantern", (x, y - .47, z), .1, .16, .23, 6).cone("iron", (x, y - .53, z), .14, .14, .06, 6)
    for i in range(6):
        q = ring(i * 60, 1)
        m.tube("iron", [V((x, y - .49, z)) + q * .125, V((x, y - .22, z)) + q * .195], (.014, .014), 4)


def barrel(m, at, axis, h=0.8, r=0.3):
    at, axis = V(at), V(axis).normalized()
    turn = V((0, 1, 0)).rotation_difference(axis)
    for i in range(10):
        q0, q1 = ring(36 * i + 1.2, 1), ring(36 * i + 34.8, 1)
        m.solid("oak" if i % 3 else "cut", [[at + turn @ (q * k * r * f + V((0, t * h, 0))) for q, k in ((q0, 1), (q1, 1), (q1, .82), (q0, .82))] for t, f in ((0, .82), (.3, .98), (.7, .98), (1, .82))], axis)
    for t, f in ((.06, .87), (.28, 1.0), (.72, 1.0), (.94, .87)):
        ends = [[at + turn @ (ring(36 * i, r * f * 1.035) + V((0, (t + d) * h, 0))) for i in range(10)] for d in (-.03, .03)]
        m.solid("iron", ends)
    for t in (.05, .95):
        m.solid("oak", [[at + turn @ (ring(36 * i, r * .8) + V((0, (t + d) * h, 0))) for i in range(10)] for d in (-.01, .01)])


def wheel(m, at, turn, r=0.55, tilt=12):
    rot = Matrix.Rotation(math.radians(turn), 3, "Y") @ Matrix.Rotation(math.radians(-tilt), 3, "X")
    p = lambda a, k, o: V(at) + V((0, r, 0)) + rot @ V((k * math.cos(a), k * math.sin(a), o))
    for i in range(12):
        a, e = math.tau * i / 12, math.tau * (i + 1) / 12
        m.solid("oakDark_wood", [[p(t, r, -.035), p(t, r, .035), p(t, r - .08, .035), p(t, r - .08, -.035)] for t in (a, e)])
        if i % 2 == 0:
            m.tube("oak", [p(a, .05, 0), p(a, r - .05, 0)], (.03, .022), 5)
    m.solid("oakDark_wood", [[p(math.tau * i / 8, .09, o) for i in range(8)] for o in (-.08, .1)])


def planter(m, a, b, flowers, n):
    """Box of flowers from a to b."""
    a, b = V(a), V(b)
    d = (b - a).normalized()
    side = V((-d.z, 0, d.x))
    m.solid("tileDark_clay", [[p + side * w + V((0, y, 0)) for w, y in ((-.17, 0), (.17, 0), (.21, .3), (-.21, .3))] for p in (a, b)])
    m.box("oakDark_plain", tuple((a + b) / 2 + V((0, .3, 0))), ((b - a).length * .96, .02, .34), (0, math.degrees(math.atan2(-d.z, d.x)), 0))
    for i in range(n):
        p = a.lerp(b, (i + .5) / n) + side * own.uniform(-.1, .1) + V((0, .28, 0))
        t = own.uniform(0, math.pi)
        for k in range(2):
            c = V((math.cos(t + k * 1.5), 0, math.sin(t + k * 1.5)))
            m.card("leafLight_blade", p, V((own.uniform(-.08, .08), own.uniform(.28, .4), own.uniform(-.08, .08))), c * .5, UP)
            m.card(own.choice(flowers), p, V((own.uniform(-.12, .12), own.uniform(.5, .85), own.uniform(-.12, .12))), c * own.uniform(.42, .6), UP)


UP = V((0, 1, 0))


def ivy(m, start, up, side, out, high, wide, n):
    """Ivy that climbs a wall: small cards of leaves that lie on it, thinner towards the top."""
    start, up, side, out = V(start), V(up).normalized(), V(side).normalized(), V(out).normalized()
    for i in range(n):
        t = own.random() ** 1.3
        p = start + up * (t * high) + side * (own.uniform(-.5, .5) * wide * (1.1 - .75 * t)) + out * own.uniform(.03, .1)
        a, size = own.uniform(-.8, .8), own.uniform(.38, .6) * (1.1 - .35 * t)
        u = (up * math.cos(a) + side * math.sin(a) + out * own.uniform(.05, .3)).normalized()
        m.card(own.choice(("leaf_ivy", "leaf_ivy", "leafLight_ivy")), p, u * size, u.cross(out).normalized() * size, out + UP * .4)


def sparrow(m, p, turn):
    r = Matrix.Rotation(math.radians(turn), 3, "Y")
    at = lambda x, y, z: tuple(V(p) + r @ V((x, y, z)))
    m.ball("white_fur", at(0, .1, 0), (.11, .13, .2), 1, 0, (-32, turn, 0)).ball("oak_fur", at(0, .13, -.03), (.115, .09, .21), 1, 0, (-32, turn, 0))
    m.ball("oak_fur", at(0, .2, .09), (.09, .085, .1), 1).cone("beak", at(0, .195, .13), .016, .001, .04, 4, (90, turn, 0)).box("oakDark_plain", at(0, .04, -.15), (.045, .012, .14), (28, turn, 0))


def loose():
    own.seed("loose")
    mm.rnd.seed("loose")
    m = Model("i_stone").ball("stone", (0, 0, 0), (.42, .28, .34), 1, .02).ball("stoneDark", (.1, .1, .08), (.24, .18, .2), 1, .01)
    m.done()
    m = Model("i_tile")
    for i in range(3):
        m.solid(("tile", "tileDark", "tileLight")[i], [[V((x + .02 * i, y + .055 * i, z)) for x, y in ((-.15, 0), (.15, 0), (.15, .03), (.07, .055), (-.07, .055), (-.15, .03))] for z in (-.2, .2)], (0, 0, 1))
    m.done()
    m = Model("s_kiln")   # moulds, wet tiles on a table, dried ones wait on boards
    for x in (-.95, .95):
        for z in (-.35, .35):
            m.cone("oakDark", (x, 0, z), .06, .05, .74, 6)
    for i in range(3):
        beam(m, (-1.2, .77, -.32 + .32 * i), (1.2, .77, -.32 + .32 * i), .07, .3, "oak", .008)
    for x in (-.75, -.25):   # frames for forming
        for dz, w in ((-.21, .4), (.21, .4)):
            m.box("cut", (x, .84, dz), (w, .06, .05))
        for dx in (-.18, .18):
            m.box("cut", (x + dx, .84, 0), (.05, .06, .42))
        m.box("clay", (x, .83, 0), (.32, .04, .38))
    m.ball("clay", (.55, .9, -.05), (.46, .3, .4), 2, .012).cone("daub", (.98, .81, .2), .09, .14, .16, 8).cone("oak", (.2, .84, .25), .025, .025, .42, 6, (90, 60, 0))
    for y in (.16, .52):
        m.box("oak", (0, y, -1.0), (2.3, .05, .4), (0, 0, own.uniform(-1, 1)))
    for x in (-1.05, 0, 1.05):
        m.box("oakDark_wood", (x, .3, -1.0), (.09, .6, .42))
    m.done()
    m = Model("quarry")   # loose field stones to pick up
    for i in range(11):
        a, r = i * 2.4, .33 * math.sqrt(i)
        s = own.uniform(.5, .95)
        m.ball(own.choice(("stone", "stone", "stoneDark", "brickDark_stone")), (r * math.cos(a), .14 + .2 * (i < 3), r * math.sin(a)), (.75 * s, .5 * s, .62 * s), 1, .045, (own.uniform(-20, 20), own.uniform(0, 180), 0))
    m.done()
    m = Model("basket_fire")   # fire basket on a pole
    m.trunk("oakDark", ((0, 0, 0, .075), (.02, .7, 0, .065), (0, 1.35, 0, .06)), 6)
    m.lathe("clay", [(1.3, .1), (1.4, .24), (1.58, .28), (1.6, .22)], 8).cone("lamp", (0, 1.53, 0), .2, .14, .06, 7).cone("lamp", (0, 1.56, 0), .14, 0, .42, 6, (4, 0, 3))
    for i in range(5):
        q = ring(72 * i, .28)
        m.tube("oakDark", [V((q.x * .3, 1.25, q.z * .3)), V((q.x, 1.5, q.z)), V((q.x * 1.1, 1.72, q.z * 1.1))], (.025, .02, .015), 5)
    m.done()
    m = Model("banner")   # linen on a crossbar, stands with its foot at the origin and looks to +z
    m.trunk("oak", ((0, 0, 0, .07), (.03, 1.9, 0, .06), (0, 3.9, 0, .045)), 6).cone("ochre", (0, 3.88, 0), .06, .02, .16, 6)
    m.tube("oak", [V((-.62, 3.55, .08)), V((.62, 3.58, .08))], (.032, .028), 5)
    m.card("ochre_banner", V((0, 3.56, .09)), V((0, -1.9, 0)), V((1.05, 0, 0)), V((0, .4, 1)))
    m.card("linen_sign", V((0, 3.5, .115)), V((0, -1.7, 0)), V((.95, 0, 0)), V((0, .4, 1)))
    m.card("linen_sign", V((0, 3.5, .065)), V((0, -1.7, 0)), V((-.95, 0, 0)), V((0, .4, -1)))
    m.done()
    # hen: body with the origin at the feet, head from the neck, leg from the hip
    m = Model("hen")
    ball = [(-.26, .30, .015), (-.2, .33, .07), (-.06, .26, .125), (.08, .27, .115), (.17, .36, .06), (.2, .42, .035)]
    m.solid("white_plain", [[V((r * math.cos(a), y + r * 1.05 * math.sin(a), z)) for a in [k * math.tau / 7 + .3 for k in range(7)]] for z, y, r in ball])
    m.solid("white_plain", [[V((x, .3, -.18)), V((x, .4, -.12)), V((x * .6, .52, -.33)), V((x * .6, .4, -.34))] for x in (-.045, .045)])
    for s in (-1, 1):
        m.solid("linen_plain", [[V((s * x, .32, .08)), V((s * x, .35, -.04)), V((s * x * .9, .3, -.2)), V((s * x, .22, -.05))] for x in (.105, .135)])
    m.done()
    m = Model("hen_head")
    m.ball("white_plain", (0, .06, .02), (.085, .13, .1), 1).cone("beak", (0, .065, .06), .02, .001, .06, 4, (95, 0, 0)).ball("red", (0, .015, .065), (.02, .045, .02), 1)
    for i in range(3):
        m.ball("red", (0, .13 - .008 * abs(i - 1), .05 - .032 * i), (.016, .05, .036), 1)
    for s in (-1, 1):
        m.box("black", (s * .037, .075, .045), (.012, .018, .018))
    m.done()
    m = Model("hen_leg").cone("beak", (0, -.19, 0), .011, .016, .19, 5)
    for a in (-32, 0, 32):
        m.box("beak", (.03 * math.sin(math.radians(a)), -.185, .032 * math.cos(math.radians(a))), (.014, .012, .075), (0, a, 0))
    m.done()

    m = Model("d_granary")   # shutter, ladder, sacks, a pot
    belly = 1.72
    m.box("oak", (.02, 2.05, belly - .2), (.95, .72, .06), (-3, 0, 0)).box("oakDark_wood", (.02, 1.85, belly - .16), (.9, .08, .05)).box("oakDark_wood", (.02, 2.22, belly - .16), (.9, .08, .05))
    for x in (-.24, .24):
        m.tube("oak", [V((x, 0, 2.75)), V((x * .9, 1.78, 1.8))], (.04, .032), 6)
    for i in range(6):
        t = (i + .6) / 6.4
        m.tube("oak", [V((-.3, 1.78 * t, 2.75 - .95 * t)), V((.3, 1.78 * t + .02, 2.75 - .95 * t))], (.026, .024), 5)
    for x, z, k in ((1.45, 1.55, 1), (1.8, 1.2, .85), (-1.55, 1.5, .9)):
        turned(m, "linen", [(h * k, r * k) for h, r in ((0, .2), (.16, .27), (.4, .22), (.5, .1), (.6, .15))], 8, (x, 0, z))
    m.cone("wheat", (1.1, 0, 2.05), .3, .02, .16, 9)
    m.done()

    m = Model("d_pen")   # gate, trough, hay and straw
    for y in (.3, .62, .94):
        beam(m, (-1.35, y, 3.98), (.02, y + .03, 4.2), .09, .06, "oak", .01)
    beam(m, (-1.3, .2, 4.0), (0, 1.0, 4.18), .08, .05, "oak", .01)
    m.solid("oak", [[V((x, y, z)) for y, z in ((.12, 1.2), (.42, 1.0), (.42, 1.08), (.2, 1.28), (.2, 1.42), (.42, 1.62), (.42, 1.7), (.12, 1.5))] for x in (1.6, 3.1)], (1, 0, 0))
    for x in (1.75, 2.95):
        m.box("oakDark_wood", (x, .1, 1.35), (.12, .2, .6))
    m.box("water", (2.35, .33, 1.35), (1.42, .02, .42))
    for x, z, r in ((-2.6, -2.7, .85), (-1.5, -3.0, .6), (1.8, -2.9, .5)):
        m.ball("straw", (x, .1, z), (r * 1.8, r * 1.15, r * 1.5), 2, .05)
        for i in range(12):
            a = own.uniform(0, math.tau)
            m.box("wheat_straw", (x + r * 1.05 * math.cos(a), .03, z + r * .9 * math.sin(a)), (.34, .014, .02), (0, own.uniform(0, 180), 0))
    m.done()

    m = Model("d_workshop")   # bench with tools, pots on a shelf, glowing kiln, firewood
    kx, kz = 1.25, 2.2
    m.ball("black", (kx, .25, kz + .72), (.62, .85, .3), 2)
    for i in range(7):
        m.ball("ember" if i % 2 else "flame", (kx - .24 + .08 * i, .09, kz + .82 + .04 * (i % 3)), (.11, .09, .1), 1)
    for i in range(7):
        t = math.pi * i / 6
        m.ball("stone" if i % 2 else "stoneDark", (kx + .4 * math.cos(t), .12 + .55 * math.sin(t), kz + 1.0), (.24, .22, .26), 1, 0, (0, 0, i * 30))
    m.cone("black", (kx, 2.05, kz), .2, .2, .012, 8)
    for i in range(9):
        m.cone("oak", (kx + 1.25 + .16 * (i % 3) + .05 * (i // 3), .08 + .15 * (i // 3), kz - .1), .078, .072, .7, 6, (90, 0, 0))
    for i in range(3):
        beam(m, (-2.6, .8, -2.55 + .24 * i), (.1, .8, -2.55 + .24 * i), .07, .22, "oak", .008)
    for x in (-2.4, -.1):
        for z in (-2.5, -2.15):
            m.cone("oakDark", (x, 0, z), .06, .05, .78, 6)
    m.ball("stone", (-2.2, .92, -2.3), (.3, .16, .22), 1, .01).ball("stoneDark", (-1.7, .88, -2.2), (.1, .08, .26), 1).box("linen_plain", (-1.3, .86, -2.35), (.05, .04, .34), (0, 35, 0))
    m.cone("oak", (-.85, .87, -2.5), .022, .022, .5, 6, (90, 70, 0)).ball("stone", (-.42, .9, -2.33), (.1, .13, .24), 1, 0, (0, 70, 0))
    for y in (1.0, 1.5):
        m.box("oak", (1.9, y, -3.05), (1.9, .06, .38))
    for i, (x, y, k) in enumerate(((1.2, 1.03, .7), (1.75, 1.03, .85), (2.35, 1.03, .65), (1.35, 1.53, .6), (1.9, 1.53, .55), (2.45, 1.53, .7))):
        prof = [(0, .14), (.25, .27), (.42, .16), (.47, .2)]
        turned(m, ("daub", "clay_daub", "tile_daub")[i % 3], [(y + h * k, r * k) for h, r in prof], 8, V((x, 0, -3.05)))
    turned(m, "daub", [(0, .17), (.32, .33), (.55, .2), (.62, .25)], 9, V((-2.2, 0, 1.4)))
    m.done()

    m = Model("d_hall")   # hearth in the middle, logs around it, the ancestors' gifts at the back, horns over the door
    mm.hearth(m, 0, .05, .55)
    m.cone("flame", (0, .08, .05), .17, 0, .5, 6).cone("ember", (.06, .08, .1), .1, 0, .34, 5)
    for a in (0, 180, 215, -35):
        p, d = ring(a, 1.75, .2), ring(a + 90, .62)
        m.tube("oakDark", [p - d, p + d], (.17, .16), 7)
        m.solid("cut", [[p + d + (d.normalized().cross(UP) * math.cos(t) + UP * math.sin(t)) * .13 + d.normalized() * o for t in [k * math.tau / 7 for k in range(7)]] for o in (0, .012)])
    m.box("stone", (0, .38, -2.6), (1.5, .16, .6), (0, 1, 0), .015).box("stoneDark", (-.5, .15, -2.6), (.26, .32, .46), (0, 4, 0), .02).box("stoneDark", (.5, .15, -2.6), (.26, .32, .46), (0, -4, 0), .02)
    for x, k in ((-.45, .5), (.42, .6)):
        turned(m, "ochre_daub", [(.46 + h * k, r * k) for h, r in ((0, .14), (.25, .27), (.42, .16), (.47, .2))], 8, V((x, 0, -2.6)))
    m.box("white_plain", (0, 3.45, 3.42), (.24, .4, .12), (-6, 0, 0)).box("white_plain", (0, 3.17, 3.44), (.15, .22, .12), (-6, 0, 0))
    for s in (-1, 1):
        m.tube("stoneDark_plain", [V((s * x, y, z)) for x, y, z in ((.1, 3.56, 3.42), (.42, 3.6, 3.48), (.62, 3.84, 3.54), (.56, 4.08, 3.58))], (.075, .065, .04, .008), 6)
        m.box("black", (s * .07, 3.46, 3.485), (.055, .07, .02))
    for i in range(12):   # stones laid as a path to the door
        z = 3.9 + .28 * (i // 2)
        m.ball("stone" if i % 3 else "stoneDark", ((-.4 if i % 2 else .4) + own.uniform(-.12, .12), 0, z), (.7, .12, .36), 1, .02)
    m.done()

    m = Model("d_timber")
    for p, c in (((-4.17, 2.98, 3.42), .2), ((-.02, 2.98, 3.42), .2), ((5.02, 3.38, .5), .25), ((5.02, 3.38, -2.3), .25)):
        lantern(m, p, c)
    # barrel on its stand, water runs into a bucket
    barrel(m, (-3.75, .98, 4.6), (1, 0, 0), 1.05, .37)
    for x in (-3.55, -2.9):
        beam(m, (x, 0, 4.2), (x, 1.05, 5.02), .1, .08, "oakDark_wood", 0)
        beam(m, (x + .09, 0, 5.02), (x + .09, 1.05, 4.2), .1, .08, "oakDark_wood", 0)
    m.tube("oak", [V((-2.72, .78, 4.6)), V((-2.52, .76, 4.6))], (.03, .025), 5).tube("water", [V((-2.52, .75, 4.6)), V((-2.47, .55, 4.6)), V((-2.46, .28, 4.6))], (.018, .016, .02), 5)
    turned(m, "oak", [(0, .17), (.36, .23)], 9, (-2.46, 0, 4.6)).cone("water", (-2.46, .355, 4.6), .2, .2, .012, 9)
    # firewood with a block and an axe
    for row in range(3):
        for i in range(4 - row):
            z = 1.9 + .37 * i + .185 * row
            m.cone("oakDark", (-5.75, .18 + .32 * row, z), .185, .17, 1.35, 8, (0, 0, -90)).cone("cut", (-4.41, .18 + .32 * row, z), .15, .15, .012, 8, (0, 0, -90)).cone("cut", (-5.76, .18 + .32 * row, z), .15, .15, .012, 8, (0, 0, -90))
    m.cone("oakDark", (-5.0, 0, 3.75), .27, .25, .42, 8).cone("cut", (-5.0, .42, 3.75), .23, .23, .012, 8).cone("oak", (-5.0, .42, 3.75), .024, .03, .72, 6, (20, 0, 36)).box("iron", (-5.02, .5, 3.77), (.05, .15, .27), (20, 0, 36))
    for x, z in ((5.45, 1.5), (5.5, -.9), (5.55, -1.65)):
        barrel(m, (x, 0, z), UP, .85, .32)
    barrel(m, (5.1, .28, 2.3), (.3, 0, 1), .8, .28)
    wheel(m, (4.55, 0, 2.05), 15)
    wheel(m, (5.0, 0, .35), 90, .6)
    planter(m, (-3.75, 0, 3.55), (-2.3, 0, 3.55), ("wheat_bloom", "white_bloom"), 7)
    planter(m, (-1.95, 0, 3.55), (-.35, 0, 3.55), ("white_bloom",), 8)
    planter(m, (2.72, 0, 3.4), (2.72, 0, 2.6), ("white_bloom",), 5)
    # picket fence along the back and the left side
    line = [(-5.9 + .37 * i, -3.9) for i in range(32)] + [(-5.95, -3.6 + .37 * i) for i in range(14)]
    for i, (x, z) in enumerate(line):
        turn, h = (0 if i < 32 else 90), own.uniform(.95, 1.4)
        r = Matrix.Rotation(math.radians(turn), 3, "Y")
        m.solid("oakDark_wood", [[V((x, 0, z)) + r @ V((u, y, o)) for u, y in ((-.075, 0), (.075, 0), (.08, h - .22), (0, h), (-.08, h - .22))] for o in (-.025, .025)], UP)
    for y in (.35, .78):
        beam(m, (-6.0, y, -3.85), (5.7, y + .03, -3.85), .08, .06, "oakDark_wood", .02)
        beam(m, (-5.9, y, -3.8), (-5.9, y, 1.35), .08, .06, "oakDark_wood", .02)
    for i in range(46):   # stepping stones
        a = i * 2.4
        k = math.sqrt(i / 46)
        x, z = 1.0 + 3.9 * k * math.cos(a) - .8 * k, 4.75 + .95 * k * math.sin(a)
        if -3.9 < x < -1.8 and z < 5.0:
            continue
        m.ball(own.choice(("brickDark_stone", "stone", "brick_stone")), (x, 0, z), (own.uniform(.4, .75), .13, own.uniform(.32, .5)), 1, .015, (0, own.uniform(0, 180), 0))
    for z, t in ((2.4, 70), (.2, 110), (-.35, 60), (-2.2, 100)):   # sparrows on the ridges
        sparrow(m, (-2.1, ridge_a(z) + .36, z), t)
    for x, t in ((2.2, 20), (4.9, 60)):
        sparrow(m, (x, ridge_b(x) + .32, -.9), t)
    sparrow(m, (-3.3, 1.34, 4.6), 40)
    ivy(m, (-4.27, .1, 2.1), UP, (0, 0, 1), (-1, 0, 0), 2.7, 1.9, 46)
    ivy(m, (-3.95, .1, 3.14), UP, (1, 0, 0), (0, 0, 1), 2.5, .8, 18)
    ivy(m, (4.75, .1, -2.3), UP, (0, 0, 1), (1, 0, 0), 3.4, 1.5, 44)
    ivy(m, (2.52, .1, 1.5), UP, (0, 0, 1), (-1, 0, 0), 2.4, .9, 18)
    m.done()

    m = Model("d_mill")   # the door stands open, boards above it, inside stones and flour
    into = V((-.3, 0, -.95)).normalized()
    for i in range(4):
        a, x = V((1.08, .06, -3.08)) + into * (.27 * i), 1.02 - .285 * i
        m.solid("oak", [[a + V((0, y, 0)), a + into * .26 + V((0, y, 0)), a + into * .26 + V((.05, y, 0)), a + V((.05, y, 0))] for y in (0, 1.84 + own.uniform(-.03, .03))], UP)
        m.solid("oak" if i % 2 else "oakDark_wood", [[V((x + u, y - .02 * abs(u), z)) for u, z in ((-.138, -3.03), (.138, -3.03), (.138, -2.98), (-.138, -2.98))] for y in (1.98, 4.72 - 1.32 * x)], UP)
    for y in (.4, 1.5):
        beam(m, V((1.02, y, -3.08)), V((1.02, y, -3.08)) + into * 1.06, .11, .05, "oakDark_wood", 0)
        m.solid("iron", [[V((1.14, y + h, -3.08)) + into * d for d in (0, .5)] + [V((1.15, y + h, -3.08)) + into * d for d in (.5, 0)] for h in (.02, .08)], UP)
    for y, r, c in ((0, .82, "stoneDark"), (.34, .78, "stone"), (.62, .16, "oak")):
        m.cone(c, (-.55, y, .2), r, r * .97, .27, 12)
    m.cone("oak", (-.55, 1.0, .2), .14, .5, .42, 4, (0, 45, 0)).cone("linen_plain", (-.55, 1.39, .2), .44, .3, .06, 4, (0, 45, 0))
    for x, z, h in ((1.45, -1.9, .62), (1.5, -1.3, .55), (.95, -1.55, .6), (1.4, -1.6, 1.1)):
        m.ball("linen", (x, h - .3, z), (.5, .62, .46), 1, .03).cone("linen", (x, h - .03, z), .07, .12, .1, 6)
    m.done()


ALL = (granary, pen, workshop, hall, timber)


def export(name, obs):
    """One OBJ with a group per object. x is mirrored as in make_models.main, because Unity mirrors it back."""
    bpy.ops.object.select_all(action="DESELECT")
    kept = []
    for ob, _ in obs:
        ob.select_set(True)
        kept.append((ob, ob.data.copy()))
        ob.data.transform(Matrix.Diagonal((-1, 1, 1, 1)))
        ob.data.flip_normals()
    path = os.path.join(mm.OUT, name + ".obj")
    bpy.ops.wm.obj_export(filepath=path, export_selected_objects=True, forward_axis="Y", up_axis="Z", export_uv=True, export_materials=True, export_triangulated_mesh=True)
    text = open(path).read()
    open(path, "w").write("".join(l.replace("o ", "g ", 1) if l.startswith("o ") else l for l in text.splitlines(True)))   # Unity cuts at groups
    for ob, data in kept:
        ob.data = data


def main():
    import make_epochs   # it builds on this file
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rows = []
    for f in ALL + make_epochs.ALL:
        b = f()
        r = b.done()
        rows += r
        print(b.name, len(r), "parts", sum(len(p.vertices) - 2 for ob, _ in b.obs for p in ob.data.polygons), "triangles", {k: sum(1 for x in r if x["item"] == k) for k in {x["item"] for x in r}})
    for b in buildings:
        export(b.name, b.obs)
    parts = set(bpy.data.objects)
    for f in (loose,) + make_epochs.DETAILS:
        f()
    for ob in set(bpy.data.objects) - parts:
        mm.write(ob)
    with open(os.path.join(mm.ROOT, "Assets", "Resources", "buildings.json"), "w") as f:
        f.write('{"parts":[\n' + ",\n".join(json.dumps(r) for r in rows) + "\n]}\n")


if __name__ == "__main__":
    import make_buildings   # the same module that make_epochs imports, not a second copy with its own list of buildings
    make_buildings.main()
