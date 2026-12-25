"""Rocks from signed distance fields: boxes and balls melted into one body, cut into ledges and cracks by noise, then meshed.

Run: blender -b -P Tools/blender/make_rocks.py
Writes rock, rockb, rockc, cliff, cliffb, cliffc, hill, hillb and fall (the sheet of the waterfall on cliff) to Assets/Resources/Models. Axes as in make_models.py.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_models as mm
from make_buildings import ivy


# ---------------------------------------------------------------- distance fields; p is an array of points (..., 3)

def noise(p, seed):
    """Value noise from 0 to 1 with smooth steps."""
    i = np.floor(p).astype(np.int64)
    f = p - i
    f = f * f * (3 - 2 * f)
    def h(dx, dy, dz):
        n = (i[..., 0] + dx) * 374761393 + (i[..., 1] + dy) * 668265263 + (i[..., 2] + dz) * 2147483647 + seed * 1274126177
        n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
        return ((n ^ (n >> 16)) & 0xFFFF) / 65535
    x, y, z = f[..., 0], f[..., 1], f[..., 2]
    a = [[h(0, b, c) * (1 - x) + h(1, b, c) * x for c in (0, 1)] for b in (0, 1)]
    return (a[0][0] * (1 - y) + a[1][0] * y) * (1 - z) + (a[0][1] * (1 - y) + a[1][1] * y) * z


def block(p, at, half, turn=0.0, lean=0.0, soft=0.3):
    """Rounded box, turned around y, its front leaning back."""
    q = p - np.array(at)
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    q = np.stack((q[..., 0] * c - q[..., 2] * s, q[..., 1], q[..., 0] * s + q[..., 2] * c), -1)
    q[..., 2] += q[..., 1] * math.tan(math.radians(lean))
    d = np.abs(q) - (np.array(half) - soft)
    return np.linalg.norm(np.maximum(d, 0), axis=-1) + np.minimum(d.max(-1), 0) - soft


def egg(p, at, half):
    q = (p - np.array(at)) / np.array(half)
    return (np.linalg.norm(q, axis=-1) - 1) * min(half)


def melt(ds, k):
    """Smooth union."""
    d = ds[0]
    for e in ds[1:]:
        h = np.clip(0.5 + 0.5 * (e - d) / k, 0, 1)
        d = e * (1 - h) + d * h - k * h * (1 - h)
    return d


def rocky(p, d, ledge, deep, crack, size, seed):
    """Turns a smooth body into rock: layers that stick out by turns, upright cracks, rough faces."""
    y = p[..., 1] + 0.35 * ledge * (noise(p / (4 * ledge), seed) - 0.5) + 0.08 * p[..., 0]
    layer = np.floor(y / ledge)
    share = y / ledge - layer
    out = noise(np.stack((layer * 7.3, layer * 1.7, layer * 0 + seed), -1), seed + 1) - 0.5
    flat = np.stack((p[..., 0] / size, p[..., 1] / (size * 2.6), p[..., 2] / size), -1)
    big = np.abs(noise(flat, seed + 2) - 0.5) * 2
    return d - deep * (1.5 * out - 0.5 * np.clip((share - 0.78) / 0.22, 0, 1)) + crack * np.clip(1 - big / 0.16, 0, 1) - deep * 0.9 * (noise(p / (size * 0.7), seed + 3) - 0.5)


# ---------------------------------------------------------------- mesh

def surface(field, lo, hi, cell):
    """Surface nets: one corner per cell that the surface crosses, one quad per grid edge."""
    axes = [np.arange(a, b + cell, cell) for a, b in zip(lo, hi)]
    d = field(np.stack(np.meshgrid(*axes, indexing="ij"), -1).astype(np.float64))
    inside = d < 0
    n = tuple(s - 1 for s in d.shape)
    total, count = np.zeros(n + (3,)), np.zeros(n)
    corners = [(a, b, c) for a in (0, 1) for b in (0, 1) for c in (0, 1)]
    pick = lambda c: tuple(slice(o, o + m) for o, m in zip(c, n))
    for a in corners:
        for k in range(3):
            if a[k]:
                continue
            b = tuple(1 if i == k else a[i] for i in range(3))
            da, db = d[pick(a)], d[pick(b)]
            cross = (da < 0) != (db < 0)
            t = np.where(cross, da / np.where(da == db, 1, da - db), 0)
            for i in range(3):
                total[..., i] += cross * (a[i] + (t if i == k else 0))
            count += cross
    used = count > 0
    index = np.full(n, -1)
    index[used] = np.arange(used.sum())
    where = np.argwhere(used)
    verts = np.array(lo) + (where + total[used] / count[used][:, None]) * cell
    faces = []
    for k in range(3):
        u, v = (k + 1) % 3, (k + 2) % 3
        step = [0, 0, 0]; step[k] = 1
        a = inside[tuple(slice(0, s - q) for s, q in zip(inside.shape, step))]
        b = inside[tuple(slice(q, None) for q in step)]
        for g in np.argwhere(a != b):
            if g[u] == 0 or g[v] == 0 or g[u] >= n[u] or g[v] >= n[v] or g[k] >= n[k]:
                continue
            def at(du, dv):
                q = g.copy(); q[u] -= du; q[v] -= dv
                return index[tuple(q)]
            quad = [at(0, 0), at(1, 0), at(1, 1), at(0, 1)]
            faces.append(quad if a[tuple(g)] else quad[::-1])
    return verts, faces


def rock(name, field, lo, hi, cell, count, color, extra=None):
    """Meshes a field, thins it out to about count triangles and colours every face by where it looks."""
    verts, faces = surface(field, lo, hi, cell)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts.tolist(), [], faces)
    ob = bpy.data.objects.new(name + "_raw", me)
    bpy.context.scene.collection.objects.link(ob)
    if 2 * len(faces) > count:
        mod = ob.modifiers.new("thin", "DECIMATE")
        mod.ratio = count / (2 * len(faces))
    thin = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    m = mm.Model(name)
    vs = [m.bm.verts.new(v.co) for v in thin.vertices]
    for p in thin.polygons:
        c, n = p.center, p.normal
        tone = color(c, n)
        if tone not in m.mats:
            m.mats.append(tone)
        try:
            m.bm.faces.new([vs[i] for i in p.vertices]).material_index = m.mats.index(tone)
        except ValueError:
            pass   # the thinning left the same triangle twice
    if extra:
        extra(m)
    done = m.done()
    bpy.data.objects.remove(ob)
    print(name, len(done.data.polygons), "faces, from", [round(min(v.co[i] for v in done.data.vertices), 1) for i in range(3)], "to", [round(max(v.co[i] for v in done.data.vertices), 1) for i in range(3)])
    return done


def tone(c, n, green=0.72, low=-9.0):
    if n.y > green and c.y > low:
        return "leafLight" if (c.x * 1.7 + c.z) % 5 < 2 else "leaf"
    return "stoneDark" if noise(np.array([[c.x * .5, c.y * 1.6, c.z * .5]]), 4)[0] > 0.56 else "stone"




def cliffs():
    def small(p):
        return rocky(p, melt([block(p, (0, .28, 0), (.62, .42, .5), 20, 8, .12), block(p, (.55, .12, .3), (.32, .26, .28), -25, 5, .1), block(p, (-.35, .1, .35), (.28, .2, .22), 40, 0, .08)], .08), .24, .05, .05, .55, 3)
    rock("rock", small, (-1.2, -.35, -1.1), (1.3, 1.0, 1.1), .06, 300, lambda c, n: tone(c, n, 2))
    def slab(p):   # low and wide, one layer slid off the other
        return rocky(p, melt([block(p, (-.08, .06, 0), (.85, .26, .6), -12, 4, .08), block(p, (.16, .4, -.06), (.58, .17, .44), 14, 10, .06), block(p, (-.62, .08, .5), (.26, .2, .22), 35, 0, .07)], .05), .17, .06, .05, .5, 11)
    rock("rockb", slab, (-1.3, -.35, -1.1), (1.3, 1.0, 1.1), .055, 460, lambda c, n: tone(c, n, 2))
    def split(p):   # upright, cracked in two, with a chip at its foot
        return rocky(p, melt([block(p, (-.24, .4, -.05), (.34, .66, .44), 10, 9, .09), block(p, (.36, .24, .04), (.27, .46, .4), -8, -7, .08), block(p, (.2, .04, .56), (.3, .17, .2), 25, 0, .06)], .04), .26, .05, .07, .5, 14)
    rock("rockc", split, (-1.0, -.35, -1.0), (1.1, 1.3, 1.1), .055, 460, lambda c, n: tone(c, n, 2))

    # the cliff at the end of the lake: face to +z, a notch in the middle where the water comes over
    def big(p):
        body = melt([block(p, (0, 3, -5), (12, 6.2, 6), 0, 6, .8), block(p, (-10, 3.4, -2.5), (4.6, 7.6, 5), 18, 8, .8), block(p, (10.2, 2.2, -2.6), (4.4, 5.4, 4.8), -14, 9, .8), block(p, (-4.4, 1.5, -.6), (2.4, 3.6, 2.6), 10, 5, .5),
                     block(p, (5, .8, .4), (2.3, 2.5, 2.4), -20, 6, .5), block(p, (-15, 1, -4), (4, 4, 4), 30, 10, .8), block(p, (15, .6, -5), (4, 3.4, 4), 12, 10, .8), block(p, (0, -.8, 2.8), (2.6, 1.7, 1.4), 5, 0, .4)], .7)
        cut = block(p, (0, 9.7, -4), (1.75, 1.0, 9), 0, 0, .3)
        return np.maximum(rocky(p, body, 1.3, .55, .5, 2.6, 5), -cut)
    def green(m):
        for x, y, z, w, n in ((-7.5, 1.2, 1.6, 3, 40), (6.6, .8, 2.5, 2.4, 30), (10.5, 1.5, 2.6, 3, 40)):
            ivy(m, (x, y, z), (0, 1, -.12), (1, 0, 0), (0, 0, 1), 5, w, n)
    rock("cliff", big, (-21, -3, -13), (21, 13, 6), .42, 3600, lambda c, n: tone(c, n, .7, 1.5), green)

    def crag(seed, blocks, lo, hi, name):
        rock(name, lambda p: rocky(p, melt([block(p, *b) for b in blocks], .5), .95, .4, .4, 2, seed), lo, hi, .3, 1100, lambda c, n: tone(c, n, .72, .8))
    crag(8, (((0, 1.2, 0), (3, 3, 2.4), 15, 8, .5), ((-2.8, .5, .6), (2, 2, 1.8), -20, 6, .4), ((2.9, .2, .4), (1.7, 1.5, 1.6), 30, 5, .4)), (-6, -1.5, -4), (6, 5.5, 4), "cliffb")
    crag(9, (((0, .8, 0), (2.2, 2.4, 2), -25, 10, .5), ((2.2, .2, -.4), (2, 1.4, 1.7), 10, 6, .4)), (-4, -1.5, -4), (6, 4.5, 4), "cliffc")

    # the hills on the horizon: green on top, rock where they are steep
    def far(p):
        return rocky(p, melt([egg(p, (0, -3, 0), (32, 14, 21)), egg(p, (22, -2, 6), (23, 10, 17)), block(p, (-10, 2, -6), (13, 9, 9), 20, 12, 3), block(p, (14, 1, 12), (9, 6, 6), -25, 14, 2)], 4), 3.2, 1.5, 1.2, 9, 6)
    rock("hill", far, (-36, -3, -26), (48, 16, 28), 1.3, 2200, lambda c, n: tone(c, n, .62, 0))
    def ridge(p):   # two summits with a saddle between them
        return rocky(p, melt([egg(p, (-12, -3, 2), (24, 16, 17)), egg(p, (24, -3, -2), (22, 12, 18)), block(p, (-14, 4, -3), (8, 9, 8), -15, 14, 3), block(p, (27, 1, 6), (10, 7, 7), 25, 12, 2), block(p, (6, -1, 10), (9, 5, 7), 10, 16, 2)], 4), 3.2, 1.5, 1.2, 9, 12)
    rock("hillb", ridge, (-38, -3, -24), (48, 17, 28), 1.3, 2200, lambda c, n: tone(c, n, .62, 0))

    # sheet of the falling water: v runs from the lip (0) to the foot (1), a little ahead of the rock
    m = mm.Model("fall")
    path = [(9.05, -6.5), (9.0, -2), (8.95, .2), (8.7, 1.5), (7.8, 2.6), (6.2, 3.4), (4.2, 3.95), (2.0, 4.35), (0, 4.6), (-.9, 4.7)]
    long = [0.0]
    for a, b in zip(path, path[1:]):
        long.append(long[-1] + math.dist(a, b))
    m.mats.append("water")
    wide = lambda i: 1.45 + .55 * long[i] / long[-1]
    grid = [[m.bm.verts.new((wide(i) * (k / 4 - 1), y, z + .22 * math.cos((k / 4 - 1) * 4.5 + i))) for k in range(9)] for i, (y, z) in enumerate(path)]
    for i in range(len(path) - 1):
        for k in range(8):
            f = m.bm.faces.new((grid[i][k], grid[i][k + 1], grid[i + 1][k + 1], grid[i + 1][k]))
            for loop, (u, v) in zip(f.loops, ((k, i), (k + 1, i), (k + 1, i + 1), (k, i + 1))):
                loop[m.uv].uv = (u / 8, long[v])   # v in metres, so the shader knows how fast it falls
    m.done()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cliffs()
    for ob in list(bpy.context.scene.objects):
        mm.write(ob)


if __name__ == "__main__":
    main()
