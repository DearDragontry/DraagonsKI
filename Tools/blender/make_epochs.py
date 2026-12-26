"""The buildings of the epochs from the lake village to the free town, one function each. make_buildings.py builds and writes them.

Axes and names as there: metres, y up, z forward, the front of every building is +z. Sources of the shapes: design/game-brief.md.
"""
import math

from mathutils import Matrix, Vector

import make_models as mm
from make_buildings import Building, barrel, beam, brick, console, fieldstones, ivy, lantern, normal, outline, own, planter, plate, reeded, ring, tiled, turned, wheel, window, woven
from make_models import Model

V, UP = Vector, Vector((0, 1, 0))
SHINGLE, SLATE = ("oak_wood", "oakDark_wood", "hide_wood"), ("slate", "slateDark", "slateLight")
front = lambda z, d=1: (lambda x, y, o: V((x, y, z + d * o)))   # a wall that looks along z
side = lambda x, d=1: (lambda z, y, o: V((x + d * o, y, z)))   # and one that looks along x


# ---------------------------------------------------------------- pieces

def slope(sx, half, eave, ridge, cx=0.0, across=False, sag=0.0):
    """One side of a gabled roof as surf(u, v): u along the ridge, v from the eave to the ridge."""
    def surf(u, v):
        a, y = cx + sx * half * (1 - v), eave + (ridge - eave) * v - sag * math.sin(math.pi * max(0, min(1, v)))
        return V((u, y, a)) if across else V((a, y, u))
    return surf


def halves(a, e, n=2, grow=.15):
    """Cuts a wall from a to e into n pieces. The outer ones reach round the corner."""
    return [(a + (e - a) * i / n - grow * (i == 0), a + (e - a) * (i + 1) / n + grow * (i == n - 1)) for i in range(n)]


def spire(cx, cz, r, y0, y1, n, k, turn=.5):
    """Side k of a pointed roof with n sides: surf(u, v), u from 0 to 1 across the side."""
    def surf(u, v):
        a0, a1 = (k + turn) * 360 / n + 90, (k + 1 + turn) * 360 / n + 90
        p = ring(a0, r).lerp(ring(a1, r), u) * max(0.0, 1 - v)
        return V((cx + p.x, y0 + (y1 - y0) * v, cz + p.z))
    return surf


def spired(b, item, phase, cx, cz, r, y0, y1, n, courses, colors, wide=0.34, nv=1, sides=None, turn=.5):
    """Pointed roof whose courses get shorter towards the tip, r to its corners. Only some of its sides, where it leans on a wall."""
    for lo in range(nv):
        m = b.part(item, phase)
        for k in sides or range(n):
            surf = spire(cx, cz, r, y0, y1, n, k, turn)
            for j in range(courses * lo // nv, courses * (lo + 1) // nv):
                v0, v1 = j / courses, min(1.0, (j + 1.25) / courses)
                w = 2 * r * math.sin(math.pi / n) * (1 - v0)
                c = max(1, round(w / wide))
                out = normal(surf, .5, .5)
                for i in range(c):
                    a, e, h = i / c, (i + 1) / c, own.uniform(.04, .06)
                    low, up = own.uniform(-.12, .05) / courses, own.uniform(.04, .08)
                    foot = [surf(a, v0 + low) + out * up, surf(e, v0 + low) + out * up, surf(e, v0 + low) + out * (up + h), surf(a, v0 + low) + out * (up + h)]
                    top = [surf(a, v1), surf(e, v1), surf(e, v1) + out * h, surf(a, v1) + out * h]
                    m.solid(colors[0] if own.random() < .7 else own.choice(colors[1:]), [foot, top], surf(.5, 1) - surf(.5, 0))
            if not sides or k - 1 in sides:   # the courses of two sides leave a gap between them
                v0, v1, out = lo / nv - (.05 / courses if lo == 0 else 0), (lo + 1) / nv, (surf(0, 0) - V((cx, y0, cz))).normalized() * .03 + UP * .05
                m.tube(colors[1], [surf(0, v1) + out, surf(0, v0) + out], (.35 * wide * (1 - .6 * v1), .35 * wide * (1 - .6 * v0)), 6)   # downwards, a tube is open where it begins


def boards(m, at, shape_top, x0, x1, y0, w=0.26, thick=0.07, colors=("oak", "oak", "oakDark_wood")):
    """Upright boards from y0 up to shape_top(x)."""
    n = max(1, round((x1 - x0) / w))
    for i in range(n):
        a, e = x0 + (x1 - x0) * i / n + .008, x0 + (x1 - x0) * (i + 1) / n - .008
        o = own.uniform(0, .025)
        plate(m, own.choice(colors), [(a, y0), (e, y0), (e, max(y0 + .02, shape_top(e))), (a, max(y0 + .02, shape_top(a)))], at, thick, o)
    return m


def masonry(m, at, x0, x1, y0, y1, thick=0.3, step=0.6, row=0.34, colors=("stone", "stone", "stoneDark", "marble_stone"), holes=(), top=None):
    """Courses of cut stones before a core. holes are (x0, y0, x1, y1), top(x) cuts a gable."""
    rows, over = max(1, round((y1 - y0) / row)), top or (lambda x: y1)
    plate(m, "stoneDark", outline(x0, x1, y0, lambda x: min(y1, over(x)) - .02, 12 if top else 1), at, thick * .7, -.02)
    for j in range(rows):
        lo, hi = y0 + (y1 - y0) * j / rows, y0 + (y1 - y0) * (j + 1) / rows
        free = [(x0, x1)]
        for a, b, c, d in holes:
            if b < (lo + hi) / 2 < d:
                free = [q for p, r in free for q in ((p, min(r, a)), (max(p, c), r)) if q[1] - q[0] > .06]
        for p, r in free:
            n = max(1, round((r - p) / step))
            for i in range(n):
                shift = (.24 if j % 2 else -.24) / n
                a = p + (r - p) * (i / n + shift * (i > 0)) + .009
                e = p + (r - p) * ((i + 1) / n + shift * (i < n - 1)) - .009
                if over((a + e) / 2) < (lo + hi) / 2 or min(over(a), over(e)) < lo + .04:
                    continue
                plate(m, own.choice(colors), [(a, lo + .008), (e, lo + .008), (e, min(hi, over(e)) - .008), (a, min(hi, over(a)) - .008)], at, thick, own.uniform(0, .03))
    return m


def corners(m, places, y0, y1, w, row=.27):
    """Heavy stones where the runs of a base meet, else the corner stays open."""
    rows = max(1, round((y1 - y0) / row))
    for x, z in places:
        for j in range(rows):
            h = (y1 - y0) / rows
            m.box(("stone", "stoneDark", "brickDark_stone")[own.randrange(3)], (x, y0 + (j + .5) * h, z), (w * 1.14, h * .97, w * 1.14), (0, own.uniform(-3, 3), 0), .01)


def arch(w, h, n=6, pointed=False):
    """Outline of an opening of width w, h high in the middle, its foot at 0, 0."""
    r = w / 2
    if pointed:
        pts = [(r - r * (1 - math.cos(t)) * 1.0, h - r * 1.7 + r * 1.7 * math.sin(t)) for t in [math.pi / 2 * i / n for i in range(n + 1)]]
        return [(-r, 0), (r, 0)] + pts + [(-x, y) for x, y in reversed(pts[:-1])]
    return [(-r, 0), (r, 0)] + [(r * math.cos(math.pi * i / n), h - r + r * math.sin(math.pi * i / n)) for i in range(n + 1)]


def opening(m, at, x, y, w, h, fill="glass", frame="marble_stone", pointed=False, bars=0, deep=0.1):
    """An arched window or door on a wall: the frame of stones and what fills it."""
    inner, outer = arch(w, h, 6, pointed), arch(w + .34, h + .17, 6, pointed)
    plate(m, fill, [(x + p, y + q) for p, q in inner], at, .05, deep * .3)
    for (a, c), (e, d) in zip(zip(inner[1:], outer[1:]), zip(inner[2:] + inner[:1], outer[2:] + outer[:1])):
        q = [(x + p, y + r) for p, r in (a, c, d, e)]
        if max(abs(q[0][0] - q[3][0]), abs(q[0][1] - q[3][1])) > .01:
            plate(m, frame, q, at, deep, deep * .5)
    for i in range(bars):
        k = -w / 2 + w * (i + 1) / (bars + 1)
        beam(m, at(x + k, y + .02, deep * .4), at(x + k, y + h - (w / 2 - math.sqrt(w * w / 4 - k * k) if not pointed else w * .4), deep * .4), .035, .035, "iron", 0)
    if bars:
        plate(m, frame, [(x - w / 2 - .23, y - .13), (x + w / 2 + .23, y - .13), (x + w / 2 + .23, y + .02), (x - w / 2 - .23, y + .02)], at, deep + .08, deep * .5 + .03)   # sill
        beam(m, at(x - w / 2, y + h * .5, deep * .4), at(x + w / 2, y + h * .5, deep * .4), .035, .035, "iron", 0)
    return m


def door(m, at, x, y, w=0.95, h=1.95, frame="oak", leaf=("oak", "oakDark_wood")):
    """Plank door between two posts, set on a wall."""
    for s in (-1, 1):
        beam(m, at(x + s * (w / 2 + .08), y, .08), at(x + s * (w / 2 + .08), y + h + .04, .08), .17, .16, frame, .008)
    beam(m, at(x - w / 2 - .2, y + h + .1, .09), at(x + w / 2 + .2, y + h + .1, .09), .18, .17, frame, .008)
    n = max(3, round(w / .2))
    for i in range(n):
        q = x - w / 2 + w * (i + .5) / n
        plate(m, leaf[i % 2 if i % 3 else 0], [(q - w / n / 2 + .006, y + .02), (q + w / n / 2 - .006, y + .02), (q + w / n / 2 - .006, y + h), (q - w / n / 2 + .006, y + h)], at, .06, .05)
    for q in (.22, .78):
        plate(m, "iron", [(x - w / 2 + .03, y + h * q), (x + w * .32, y + h * q + .02), (x + w * .32, y + h * q + .06), (x - w / 2 + .03, y + h * q + .08)], at, .02, .09)
    m.ball("iron", tuple(at(x + w * .36, y + h * .5, .11)), (.07, .07, .07), 1)
    return m


def shutters(m, at, x, y, w=0.6, h=0.75, color="oakDark_wood"):
    """A window with an open shutter on each side."""
    window(m, lambda a, c, o: at(x + a, y + c, o + .03), w, h, .08)
    for s in (-1, 1):
        plate(m, color, [(x + s * q, y + r) for q, r in ((w / 2 + .07, -h / 2), (w * .98 + .07, -h / 2), (w * .98 + .07, h / 2), (w / 2 + .07, h / 2))], at, .05, .07)
    return m


def storey(b, x0, x1, z0, z1, y0, y1, nx, nz, phases=(1, 2, 3), thick=0.2, rail=True, brace=True, faces="fblr", color="white_plaster", bare=()):
    """One storey of a timber frame: sills, posts, plates, braces, then rods and plaster in every field. Returns the four walls. bare names fields that stay open."""
    frame, rods, coat = phases
    P = lambda a, e, w, d=None: beam(b.part("Post", frame), a, e, w, d)
    h = thick / 2
    walls = dict(f=(front(z1 - h, 1), x0, x1, nx), b=(front(z0 + h, -1), x0, x1, nx), l=(side(x0 + h, -1), z0, z1, nz), r=(side(x1 - h, 1), z0, z1, nz))
    for x in (x0 + h, x1 - h):
        for z in (z0 + h, z1 - h):
            P((x, y0, z), (x, y1, z), thick * 1.15)
    for f in faces:
        at, a, e, n = walls[f]
        for y in (y0 + h, y1 - h):
            P(at(a, y, .03), at(e, y, .03), thick)
        for i in range(1, n):
            q = a + (e - a) * i / n
            P(at(q, y0 + thick, .01), at(q, y1 - thick, .01), thick * .8)
        if rail or brace:
            m = b.part("Post", frame)
            mid = y0 + (y1 - y0) * .52
            if rail:
                for i in range(n):
                    p, q = a + (e - a) * i / n, a + (e - a) * (i + 1) / n
                    if (f, i) not in bare:
                        beam(m, at(p, mid, .02), at(q, mid, .02), thick * .65, None, "oak", .008)
            if brace:
                w = min((e - a) / n * .8, 1.0)
                for s, q in ((1, a + h), (-1, e - h)):
                    beam(m, at(q, y1 - thick * 1.6, .025), at(q + s * w, y0 + thick, .025), thick * .6, None, "oak", .01)
        for i in range(n):
            if (f, i) in bare:
                continue
            p, q = max(a + (e - a) * i / n, a + h / 2), min(a + (e - a) * (i + 1) / n, e - h / 2)   # ends inside the corner posts
            shape = outline(p, q, y0 + h, lambda x: y1 - h, 1)
            woven(b.part("Rods", rods), shape, lambda x, y, o, at=at: at(x, y, o - .06))
            plate(b.part("Daub", coat), color, shape, at, .12, -.045)
    return walls


def gable(b, at, x0, x1, y0, top, phases=(1, 2, 3), thick=0.18, posts=3, color="white_plaster", parts=2):
    """The triangle under a roof: posts and a collar, rods and plaster. top(x) is the underside of the roof."""
    frame, rods, coat = phases
    m = b.part("Post", frame)
    for i in range(1, posts + 1):
        x = x0 + (x1 - x0) * i / (posts + 1)
        beam(m, at(x, y0, .01), at(x, top(x) - .04, .01), thick * .85, None, "oak", .008)
    ys = y0 + (top((x0 + x1) / 2) - y0) * .5
    in_ = [x0 + (x1 - x0) * i / 100 for i in range(101) if top(x0 + (x1 - x0) * i / 100) > ys + thick]
    beam(m, at(in_[0], ys, .03), at(in_[-1], ys, .03), thick, None, "oak", .008)
    for i in range(parts):
        p, q = x0 + (x1 - x0) * i / parts, x0 + (x1 - x0) * (i + 1) / parts
        shape = outline(p, q, y0, top, 6)
        woven(b.part("Rods", rods), shape, lambda x, y, o: at(x, y, o - .06))
        plate(b.part("Daub", coat), color, shape, at, .12, -.045)


def verge(b, item, phase, half, eave, ridge, z, cx=0.0, across=False, w=0.2, sag=0.0):
    """The boards along the two edges of a gable, one part."""
    m = b.part(item, phase)
    for s in (-1, 1):
        surf = slope(s, half, eave, ridge, cx, across, sag)
        for v0, v1 in ((0, .5), (.5, 1)):
            beam(m, surf(z, v0) - UP * .09, surf(z, v1) - UP * .09, .12, w, "oak", .008, (0, 0, 1) if not across else (1, 0, 0))


def ridgebeam(b, item, phase, a, e, w=0.26, parts=2, material="oak"):
    a, e = V(a), V(e)
    for i in range(parts):
        beam(b.part(item, phase), a.lerp(e, i / parts), a.lerp(e, (i + 1) / parts), w, None, material, .01)


def ridgetiles(b, phase, a, e, r=0.17, colors=("tile", "tileDark", "tileLight"), item="Tile", step=0.42):
    """A row of round tiles over the ridge, one part."""
    a, e = V(a), V(e)
    d, n = (e - a).normalized(), max(1, round((e - a).length / step))
    s = d.cross(UP).normalized()
    m = b.part(item, phase)
    for i in range(n):
        p, q, k = a.lerp(e, i / n), a.lerp(e, (i + 1.12) / n), own.uniform(1.0, 1.1)
        m.solid(own.choice(colors), [[c + s * (r * f * k * math.cos(t)) + UP * (r * f * k * math.sin(t) - .03) for t in [math.pi * j / 6 for j in range(7)]] for c, f in ((p, 1.05), (q, .9))], d)


def merlons(m, at, x0, x1, y, w=0.5, h=0.5, colors=("stone", "stoneDark"), thick=0.3):
    n = max(1, round((x1 - x0) / (2 * w)))
    for i in range(n):
        a = x0 + (x1 - x0) * (i + .25) / n
        plate(m, own.choice(colors), [(a, y), (a + (x1 - x0) / n / 2, y), (a + (x1 - x0) / n / 2, y + h), (a, y + h)], at, thick)


def ladder(m, a, e, w=0.5):
    """Two rails and rungs from a up to e."""
    a, e = V(a), V(e)
    s = (e - a).cross(UP).normalized() * (w / 2)
    for k in (-1, 1):
        m.tube("oak", [a + s * k, e + s * k], (.045, .036), 6)
    n = max(2, round((e - a).length / .34))
    for i in range(n):
        p = a.lerp(e, (i + .6) / n)
        m.tube("oak", [p - s * 1.15, p + s * 1.15], (.028, .026), 5)


def logs(m, p, n=4, long=1.2, axis=0, r=0.1):
    """A stack of firewood with its foot at p."""
    for row in range(n):
        for i in range(n - row):
            q = V(p) + (V((0, 0, 1)) if axis == 0 else V((1, 0, 0))) * ((i + row / 2 - n / 2) * r * 2.05) + UP * (r + row * r * 1.75)
            turn = (0, 0, -90) if axis == 0 else (90, 0, 0)
            off = V((long / 2, 0, 0)) if axis == 0 else V((0, 0, long / 2))
            m.cone("oakDark", tuple(q - off), r, r * .93, long, 7, turn).cone("cut", tuple(q + off), r * .85, r * .85, .012, 7, turn)


def fire(m, p, k=1.0):
    x, y, z = p
    m.cone("flame", (x, y, z), .17 * k, 0, .5 * k, 6).cone("ember", (x + .07 * k, y, z + .05 * k), .1 * k, 0, .34 * k, 5)
    for i in range(3):
        d = ring(120 * i + 20, .3 * k)
        m.tube("oakDark", [V((x, y + .03, z)) + d, V((x, y + .12 * k, z)) - d * .3], (.05 * k, .04 * k), 5)


# ---------------------------------------------------------------- the village on the lake, around 3900 BC

def pile():
    """House on piles: a platform in front, clay walls, a reed roof (Unteruhldingen, Hornstaad)."""
    b = Building("pile")
    F, X, Z0, Z1 = 1.25, 2.35, -3.7, 1.5   # floor, half width, back and front wall
    for z in (-3.6, -1.2, 1.4, 3.7):   # 0: piles
        for x in (-2.4, 0, 2.4):
            b.part("Log", 0).trunk("oakDark", ((x + own.uniform(-.06, .06), 0, z + own.uniform(-.06, .06), .15), (x, F - .1, z, .13)), 7)
    for x in (-2.4, 0, 2.4):   # 1: platform
        for z0, z1 in ((-3.95, 0), (0, 4.05)):
            beam(b.part("Post", 1), (x, F - .1, z0), (x, F - .1, z1), .2)
    for i in range(10):
        z = -3.6 + .8 * i
        m = b.part("Post", 1)
        for d in (-.27, 0, .27):
            beam(m, (-2.85 + own.uniform(-.08, .08), F + .04, z + d), (2.85 + own.uniform(-.08, .08), F + .04, z + d), .255, .09, "oak", .008, (0, 0, 1))
    wall, ridge, half = F + 1.75, F + 4.05, 2.95   # 2: frame
    for x in (-X, X):
        for z in (Z0, (Z0 + Z1) / 2, Z1):
            beam(b.part("Post", 2), (x, F, z), (x, wall - .05, z), .19)
        beam(b.part("Post", 2), (x, wall - .07, Z0 - .35), (x, wall - .07, Z1 + .45), .17)
    for z in (Z0, Z1):
        beam(b.part("Post", 2), (0, F if z < 0 else wall - .1, z), (0, ridge - .15, z), .25)   # the door is below the front one
        beam(b.part("Post", 2), (-X - .05, wall - .1, z), (X + .05, wall - .1, z), .24)
    ridgebeam(b, "Post", 2, (0, ridge - .14, Z0 - .5), (0, ridge - .14, Z1 + .85), .2)
    under = lambda x: wall - .58 + (ridge - wall + .5) * (1 - abs(x) / half)   # just under the reed
    fields = [(outline(Z0, (Z0 + Z1) / 2, F, lambda z: wall, 1), side(s * X, s)) for s in (-1, 1)] + [(outline((Z0 + Z1) / 2, Z1, F, lambda z: wall, 1), side(s * X, s)) for s in (-1, 1)]
    fields += [(outline(-X, 0, F, under, 4), front(Z0, -1)), (outline(0, X, F, under, 4), front(Z0, -1)), (outline(-X, -.55, F, under, 4), front(Z1)), (outline(.55, X, F, under, 4), front(Z1)), (outline(-.55, .55, F + 1.65, under, 4), front(Z1))]
    for shape, at in fields:
        woven(b.part("Rods", 3), shape, at)
    for shape, at in fields:
        plate(b.part("Daub", 4), "daub", shape, at, .16)
    for s in (-1, 1):   # 5: reed
        surf = slope(s, half, wall - .5, ridge)
        reeded(b, "Thatch", 5, lambda u, v: surf(u, v), Z0 - .75, Z1 + 1.1, 4, 3, .2, 2)
    for x, z in ((-2.7, 1.9), (-2.7, 3.85), (-.75, 3.85), (.75, 3.85), (2.7, 3.85), (2.7, 1.9)):   # 6: rail and ladder
        b.part("Log", 6).trunk("oakDark", ((x, F - .1, z, .07), (x, F + .95, z, .055)), 6)
    for a, e in (((-2.7, 1.8), (-2.7, 3.95)), ((-2.8, 3.85), (-.68, 3.85)), ((.68, 3.85), (2.8, 3.85)), ((2.7, 3.95), (2.7, 1.8))):
        m = b.part("Log", 6)
        for y in (.5, .92):
            m.tube("oakDark", [V((a[0], F + y, a[1])), V((e[0], F + y + own.uniform(-.03, .03), e[1]))], (.05, .042), 6)
    ladder(b.part("Log", 6), (0, 0, 4.75), (0, F + .12, 4.0), .95)
    return b


def d_pile():
    m = Model("d_pile")   # nets, a paddle, pots and fish on the platform
    F = 1.34
    for x in (-2.0, -.95):
        m.trunk("oakDark", ((x, F, 2.35, .05), (x, F + 1.35, 2.35, .04)), 5)
    m.tube("oak", [V((-2.2, F + 1.3, 2.35)), V((-.75, F + 1.3, 2.35))], (.035, .03), 5)
    for i in range(8):   # net
        x = -1.95 + .14 * i
        m.tube("linen_plain", [V((x, F + 1.28, 2.36)), V((x + .05, F + .65, 2.42)), V((x - .03, F + .2 + .06 * (i % 3), 2.38))], (.012, .012, .01), 3)
    for i in range(4):
        m.tube("linen_plain", [V((-1.95, F + 1.05 - .22 * i, 2.4)), V((-.97, F + 1.02 - .22 * i, 2.41))], (.011, .011), 3)
    for x, z, k in ((1.9, 1.95, 1), (1.45, 2.1, .75), (2.1, 2.45, .6)):
        turned(m, "clay_daub", [(h * k, r * k) for h, r in ((0, .12), (.22, .24), (.42, .17), (.48, .21))], 9, (x, F, z))
    m.box("oak", (2.0, F + .75, 1.68), (.09, 1.5, .05), (0, 0, 8)).box("oak", (1.86, F + 1.55, 1.68), (.22, .42, .04), (0, 0, 8))
    m.box("oakDark_wood", (0, F + .8, 1.59), (1.2, 1.54, .05), (0, 0, 0))
    for y in (.35, 1.2):   # the ledges of the plank door
        m.box("oak", (0, F + y, 1.62), (1.08, .12, .04))
    m.ball("linen_plain", (-2.3, F + .14, 3.2), (.5, .28, .42), 1, .02)
    m.done()


def jetty():
    """Landing stage on the shore. It begins on land at -z and ends over deep water."""
    b = Building("jetty")
    top, X = .55, .95
    for z in (-1.6, 1.2, 4.0, 6.6):
        for s in (-1, 1):
            b.part("Log", 0).trunk("oakDark", ((s * X, -1.6 if z > 0 else -.3, z, .14), (s * X + own.uniform(-.03, .03), top + (.5 if z in (1.2, 6.6) else 0), z, .115)), 7)
    for s in (-1, 1):
        for z0, z1 in ((-2.3, 1.2), (1.1, 4.0), (3.9, 7.0)):
            beam(b.part("Post", 1), (s * X * .8, top - .04 - (.22 if z0 < -2 else 0), z0), (s * X * .8, top - .04, z1), .17)
    for i in range(14):
        z = -3.0 + .715 * i
        y = top + .09 if z > -1.4 else top + .09 - (-1.4 - z) * .36
        m = b.part("Post", 2)
        for d in (-.235, 0, .235):
            beam(m, (-X - .18 + own.uniform(-.06, .06), y + (d * .36 if z < -1.4 else 0), z + d), (X + .18 + own.uniform(-.06, .06), y + (d * .36 if z < -1.4 else 0), z + d), .215, .085, "oak", .008, (0, 0, 1))
    m = b.part("Log", 3)   # a dugout beside it
    ribs = []
    for i in range(9):
        t = i / 8
        z, w = -.6 + 5.6 * t, .43 * math.sin(math.pi * (.09 + .82 * t)) ** .55
        k = .12 * (2 * t - 1) ** 4
        ribs.append([V((2.05 + w * x, -.2 + k * 2 + y, z)) for x, y in ((-1, .36), (-.86, .06), (-.42, -.12), (.42, -.12), (.86, .06), (1, .36), (.78, .35), (.6, .1), (-.6, .1), (-.78, .35))])
    m.solid("oakDark_wood", ribs, (0, 0, 1))
    m = b.part("Log", 3)
    for z in (1.0, 3.2):
        beam(m, (1.7, .1, z), (2.4, .1, z), .2, .05, "oak", 0, (0, 0, 1))
    m.tube("oak", [V((1.85, .13, .6)), V((2.15, .22, 2.4))], (.03, .025), 5)
    m.box("oak", (2.2, .24, 2.62), (.16, .03, .46), (-5, 9, 0))
    for _, _, part in b.parts:   # the plan wants the middle of the deck at zero
        for v in part.bm.verts:
            v.co.z -= 1.825
    return b


def smokehouse():
    """Small hut of split boards with a smoke hole under the ridge, racks full of fish beside it."""
    b = Building("smokehouse")
    X, Z, H, R = 1.25, 1.4, 1.75, 3.15
    for a, e in (((-X, Z), (X, Z)), ((X, Z), (X, -Z)), ((X, -Z), (-X, -Z)), ((-X, -Z), (-X, Z))):
        fieldstones(b.part("Stone", 0), a, e, 0, .3, .3)
    for x in (-X, X):
        for z in (-Z, Z):
            beam(b.part("Post", 1), (x, .25, z), (x, H - .05, z), .18)
        beam(b.part("Post", 1), (x, H - .04, -Z - .3), (x, H - .04, Z + .3), .16)
    ridgebeam(b, "Post", 1, (0, R - .12, -Z - .4), (0, R - .12, Z + .5), .17, 1)
    under = lambda x: H - .48 + (R - H + .42) * (1 - abs(x) / 1.75)   # just under the reed
    for s in (-1, 1):
        for z0, z1 in ((-Z, 0), (0, Z)):
            boards(b.part("Post", 2), side(s * X, s), lambda z: H, z0, z1, .28)
    for x0, x1 in ((-X, 0), (0, X)):
        boards(b.part("Post", 2), front(-Z, -1), under, x0, x1, .28)
    for x0, x1, y in ((-X, -.42, .28), (.42, X, .28), (-.42, .42, 1.75)):
        boards(b.part("Post", 2), front(Z), lambda x: min(under(x), 2.45), x0, x1, y)
    for s in (-1, 1):
        reeded(b, "Thatch", 3, slope(s, 1.75, H - .42, R), -Z - .55, Z + .65, 2, 3, .18, 2)
    for z in (-1.0, 1.0):   # 4: racks
        m = b.part("Log", 4)
        for s in (-1, 1):
            m.tube("oakDark", [V((2.25 + s * .42, 0, z)), V((2.25 - s * .08, 1.75, z))], (.05, .04), 6)
    m = b.part("Log", 4)
    m.tube("oak", [V((2.25, 1.66, -1.25)), V((2.25, 1.66, 1.25))], (.04, .035), 6)
    for s in (-1, 1):
        m.tube("oak", [V((2.25 + s * .22, .95, -1.2)), V((2.25 + s * .22, .97, 1.2))], (.032, .028), 5)
    return b


def fish(m, p, k=1.0, color="slateLight"):
    """A fish hung up by its tail."""
    x, y, z = p
    m.ball(color, (x, y - .17 * k, z), (.1 * k, .3 * k, .055 * k), 1).cone(color, (x, y - .04 * k, z), .012, .05 * k, .07 * k, 4)


def d_smokehouse():
    m = Model("d_smokehouse")
    for i in range(9):
        fish(m, (2.25, 1.64, -1.02 + .25 * i), 1.15, "slateLight" if i % 2 else "bronze_plain")
    for s in (-1, 1):
        for i in range(8):
            fish(m, (2.25 + s * .22, .94, -.95 + .27 * i), .95, "slateLight" if (i + s) % 3 else "bronze_plain")
    m.box("black", (0, 1.0, 1.35), (.84, 1.45, .04))
    fire(m, (0, .28, .7), .7)
    for y in (1.5, 1.85):
        m.tube("oak", [V((-1.1, y, .3)), V((1.1, y, .3))], (.03, .03), 5)
    logs(m, (-2.0, 0, .2), 4, 1.0, 0, .09)
    turned(m, "oak", [(0, .2), (.4, .27)], 9, (.95, 0, 2.05)).cone("water", (.95, .36, 2.05), .24, .24, .012, 9)
    m.done()


# ---------------------------------------------------------------- the Bronze Age, around 1500 BC

def stall():
    """Three-aisled house in which people and cattle live under one roof, hipped at both ends."""
    b = Building("stall")
    X, L, H, E, R = 2.9, 5.9, 1.75, 1.15, 4.7
    for i in range(6):   # 0: the inner posts carry the roof
        z = -5.0 + 2.0 * i
        for s in (-1, 1):
            beam(b.part("Post", 0), (s * 1.35, 0, z), (s * 1.35, 3.0, z), .24)
        m = b.part("Post", 0)
        beam(m, (-1.55, 3.05, z), (1.55, 3.05, z), .2)
        for s in (-1, 1):
            beam(m, (s * X, H, z), (s * .1, R - .25, z), .14, bend=0)
    for s in (-1, 1):
        for z0, z1 in ((-5.3, 0), (0, 5.3)):
            beam(b.part("Post", 0), (s * 1.35, 3.2, z0), (s * 1.35, 3.2, z1), .19)
        for z0, z1 in ((-L, 0), (0, L)):
            beam(b.part("Post", 0), (s * X, H - .05, z0), (s * X, H - .05, z1), .17)
    ridgebeam(b, "Post", 0, (0, R - .16, -4.2), (0, R - .16, 4.2), .2)
    hip = 2.1
    for s in (-1, 1):   # 1: thatch
        surf = lambda u, v, s=s: V((s * 3.6 * (1 - v), E + (R - E) * v, (u * 2 - 1) * (L + .75 - hip * v)))
        reeded(b, "Thatch", 1, lambda u, v, f=surf: f(u, v), 0, 1, 7, 3, .22, 2, .024)
        end = lambda u, v, s=s: V(((u * 2 - 1) * 3.6 * (1 - v), E + (R - E) * v, s * (L + .75 - hip * v)))
        low = .36 if s > 0 else 0   # half a hip over the door
        reeded(b, "Thatch", 1, lambda u, v, f=end: f(u, min(.98, low + v * (.53 - low))), 0, 1, 3, 3 if s < 0 else 1, .22, 1, .045)
        reeded(b, "Thatch", 1, lambda u, v, f=end: f(u, min(.98, .46 + v * .53)), 0, 1, 1, 3, .22, 1, .09)
    over = lambda x: min(2.5, E + (R - E) * (1 - abs(x) / 3.6))
    walls = []
    for s in (-1, 1):
        for i in range(4):
            z0, z1 = -L + 2.95 * i, -L + 2.95 * (i + 1)
            walls.append((outline(z0, z1, 0, lambda z: H - .1, 1), side(s * X, s)))
    walls += [(outline(-X, 0, 0, lambda x: H - .1, 1), front(-L, -1)), (outline(0, X, 0, lambda x: H - .1, 1), front(-L, -1)), (outline(-X, -.72, 0, over, 4), front(L)), (outline(.72, X, 0, over, 4), front(L)), (outline(-.72, .72, 1.95, over, 1), front(L))]
    for shape, at in walls:
        woven(b.part("Rods", 2), shape, at)
    for shape, at in walls:
        plate(b.part("Daub", 3), "daub", shape, at, .17)
    for s in (-1, 1):   # 4: boxes for the cattle in the back half
        for z in (-5.0, -3.2, -1.4):
            m = b.part("Log", 4)
            for y in (.35, .75, 1.1):
                m.tube("oakDark", [V((s * 1.35, y, z)), V((s * (X - .1), y + .03, z))], (.05, .045), 6)
    for s in (-1, 1):
        beam(b.part("Post", 4), (s * .74, 0, L + .02), (s * .74, 2.0, L + .02), .18)
    return b


def cow(m, p, turn, color="hide"):
    r = Matrix.Rotation(math.radians(turn), 3, "Y")
    at = lambda x, y, z: tuple(V(p) + r @ V((x, y, z)))
    m.box(color, at(0, .82, 0), (.52, .55, 1.25), (0, turn, 0), .02).box(color, at(0, 1.12, .8), (.27, .34, .5), (18, turn, 0), .01).box("linen_plain", at(0, 1.0, 1.02), (.2, .18, .14), (18, turn, 0))
    for sx in (-1, 1):
        for z in (-.48, .48):
            m.cone(color, at(sx * .18, 0, z), .06, .085, .6, 5)
        m.tube("linen_plain", [V(at(sx * .1, 1.28, .7)), V(at(sx * .3, 1.34, .74)), V(at(sx * .34, 1.5, .8))], (.035, .028, .006), 5)
    m.tube(color, [V(at(0, 1.0, -.62)), V(at(0, .75, -.72)), V(at(0, .42, -.7))], (.03, .02, .035), 4)


def d_stall():
    m = Model("d_stall")   # cows at the back, hearth in front
    cow(m, (2.05, 0, -4.1), -90)
    cow(m, (-2.05, 0, -2.3), 90, "oakDark_fur")
    cow(m, (2.05, 0, -2.3), -90, "white_fur")
    for x, z in ((-2, -4.2), (2.2, -.7), (-2.2, -.5)):
        m.ball("straw", (x, .05, z), (1.2, .4, 1.0), 2, .04)
    mm.hearth(m, 0, 2.6, .5)
    fire(m, (0, .1, 2.6), .8)
    for z in (1.2, 3.9):
        m.box("oak", (-2.3, .32, z), (.95, .1, 1.7)).box("hide", (-2.3, .42, z), (.9, .1, 1.55), (0, 2, 0), .02)
    for x, k in ((2.3, 1), (2.0, .8), (2.45, .7)):
        turned(m, "clay_daub", [(h * k, r * k) for h, r in ((0, .14), (.28, .28), (.5, .17), (.56, .21))], 9, (x, 0, 4.5 - k))
    for i in range(10):
        m.ball("stone" if i % 3 else "stoneDark", ((-.35 if i % 2 else .35) + own.uniform(-.1, .1), 0, 6.3 + .34 * (i // 2)), (.6, .1, .34), 1, .015)
    m.done()


def foundry():
    """Open roof over the pit of a bronze caster: furnace, bellows, moulds of stone."""
    b = Building("foundry")
    c = V((-.2, 0, -.9))
    for i in range(8):   # 0: ring of stones around the pit
        a, m = i * 45 + 22, b.part("Stone", 0)
        for k in range(3):
            p = V((.75, 0, .75)) + ring(a + 15 * k - 15, 1.0, .1)
            m.box(own.choice(("stone", "stoneDark", "brickDark_stone")), tuple(p), (.34, .26, .3), (own.uniform(-6, 6), -a - 15 * k, own.uniform(-6, 6)), .02)
    X, Z = 2.4, 2.4
    for x in (-X, X):   # 1: posts and roof
        for z in (-Z, Z):
            beam(b.part("Post", 1), (x, 0, z), (x, 2.55 if z > 0 else 2.55, z), .22)
        beam(b.part("Post", 1), (x, 2.6, -Z - .35), (x, 2.6, Z + .35), .19)
    for z in (-Z, 0, Z):
        m = b.part("Post", 1)
        beam(m, (-X - .1, 2.62, z), (X + .1, 2.62, z), .17)
        for s in (-1, 1):
            beam(m, (s * (X + .35), 2.4, z), (s * -.05, 4.2, z), .13, bend=0)
    ridgebeam(b, "Post", 1, (0, 4.2, -Z - .4), (0, 4.2, Z + .4), .18, 1)
    for s in (-1, 1):
        reeded(b, "Thatch", 2, slope(s, 3.05, 2.2, 4.42), -Z - .5, Z + .5, 4, 3, .19, 2)
    # 3: the furnace, a chimney of clay as high as a man
    prof = [(0, .72), (.5, .68), (1.0, .55), (1.45, .42), (1.8, .36)]
    for lo, hi, n in ((0, 2, 5), (2, 4, 3)):
        for i in range(n):
            a0, a1 = 90 + (28 if lo == 0 else 0) + i * ((304 if lo == 0 else 360) / n), 90 + (28 if lo == 0 else 0) + (i + 1) * ((304 if lo == 0 else 360) / n)
            m = b.part("Daub", 3)
            for s in range(3):
                q0, q1 = a0 + (a1 - a0) * s / 3, a0 + (a1 - a0) * (s + 1) / 3
                m.solid("daub" if (i + lo) % 2 else "clay_daub", [[c + ring(q0, r, y), c + ring(q1, r, y), c + ring(q1, r - .16, y), c + ring(q0, r - .16, y)] for y, r in prof[lo:hi + 1]])
    for x, z, t in ((1.9, -1.6, 0), (1.9, -.9, 0)):   # 4: work stones
        m = b.part("Stone", 4)
        m.box("stone", (x, .32, z), (.75, .64, .52), (0, own.uniform(-6, 6), 0), .025).box("stoneDark", (x, .68, z), (.6, .1, .42), (0, own.uniform(-6, 6), 0), .01)
    return b


def d_foundry():
    m = Model("d_foundry")
    x, z = -.2, -.9
    m.ball("black", (x, .22, z + .62), (.5, .62, .24), 2)
    for i in range(6):
        m.ball("ember" if i % 2 else "flame", (x - .2 + .08 * i, .1, z + .7 + .04 * (i % 3)), (.12, .1, .11), 1)
    m.cone("ember", (x, 1.72, z), .24, .22, .03, 9)
    for s in (-1, 1):   # bellows of hide with a pipe of clay
        m.ball("hide", (x - 1.35, .22, z + .25 + s * .3), (.62, .4, .46), 2, .015).box("oak", (x - 1.35, .43, z + .25 + s * .3), (.42, .04, .32), (0, 0, 4))
        m.tube("clay", [V((x - 1.05, .16, z + .25 + s * .26)), V((x - .6, .13, z + .12))], (.07, .05), 6)
    m.cone("black", (.75, .02, .75), .85, .85, .02, 12)
    for i in range(7):
        m.ball("ember", (.75 + .4 * math.cos(i * 2.4) * (i / 7) ** .5, .05, .75 + .4 * math.sin(i * 2.4) * (i / 7) ** .5), (.16, .1, .16), 1)
    turned(m, "clay_daub", [(0, .13), (.16, .2), (.2, .19)], 9, (.75, .08, .75)).cone("lamp", (.75, .27, .75), .16, .16, .015, 9)
    m.box("bronze", (1.9, .755, -1.6), (.06, .03, .36), (0, 30, 0)).box("bronze", (1.9, .755, -.9), (.26, .03, .16)).box("stone", (2.0, .78, -1.75), (.2, .1, .14))
    for i in range(3):   # finished blades and rings on a board
        m.box("bronze", (-2.0 + .3 * i, .74, 1.7), (.05, .025, .52), (0, 8 * i, 0))
    m.box("oak", (-1.7, .68, 1.7), (1.3, .07, .7))
    for x in (-2.2, -1.2):
        m.cone("oakDark", (x, 0, 1.7), .1, .09, .65, 7)
    m.cone("oakDark", (1.6, 0, 1.9), .24, .22, .5, 8).cone("cut", (1.6, .5, 1.9), .2, .2, .012, 8).box("stone", (1.6, .6, 1.9), (.12, .12, .24), (0, 40, 0)).cone("oak", (1.6, .62, 1.9), .02, .02, .4, 5, (90, 130, 0))
    turned(m, "clay_daub", [(0, .2), (.3, .33), (.5, .24), (.56, .28)], 9, (-1.9, 0, -2.0)).cone("ore", (-1.9, .5, -2.0), .23, .05, .14, 7)
    m.done()


def barrow():
    """Burial mound with a ring of stones, an entrance and a stone figure on top (Hirschlanden, Anderlingen)."""
    b = Building("barrow")
    R = 4.3
    for i in range(18):   # 0: ring of stones, open in front
        a = 90 + i * 20
        if i == 0:
            continue
        m = b.part("Stone", 0)
        p = ring(a, R)
        h = own.uniform(.7, 1.05) + (.45 if i in (1, 17) else 0)
        m.box(own.choice(("stone", "stone", "stoneDark")), (p.x, h / 2 - .06, p.z), (.95, h, .42), (own.uniform(-5, 5), 90 - a, own.uniform(-5, 5)), .05)
    for s in (-1, 1):   # 1: the chamber
        for z in (.6, 2.0, 3.4):
            b.part("Stone", 1).box(own.choice(("stone", "stoneDark")), (s * .85, .8, z), (.42, 1.6, 1.36), (0, own.uniform(-3, 3), own.uniform(-3, 3)), .04)
    for z in (.7, 2.2, 3.6):
        b.part("Stone", 1).box("stone", (0, 1.75, z), (2.25, .36, 1.4), (0, own.uniform(-4, 4), own.uniform(-2, 2)), .05)
    b.part("Stone", 1).box("stoneDark", (0, .8, -.2), (1.6, 1.6, .4), (0, 3, 0), .03)
    # 2: the mound of earth and turf, in rings
    prof = [(-.05, 4.05), (.75, 3.75), (1.5, 3.05), (2.15, 2.1), (2.6, 1.05), (2.72, .0)]
    for k, n in ((0, 10), (1, 8), (2, 6), (3, 4)):
        for i in range(n):
            a0, a1 = 90 + (i + .5 * (k > 0)) * 360 / n, 90 + (i + 1 + .5 * (k > 0)) * 360 / n
            steps = max(2, round((a1 - a0) / 14))
            cut = lambda q: k < 2 and abs((q - 90 + 180) % 360 - 180) < 17
            pieces = [q for q in ((a0 + (a1 - a0) * s / steps, a0 + (a1 - a0) * (s + 1) / steps) for s in range(steps)) if not cut(sum(q) / 2)]
            if not pieces:
                continue
            m = b.part("Clay", 2)
            for q0, q1 in pieces:
                y0, r0, y1, r1 = *prof[k], *prof[k + 1]
                j = lambda q, y, r: ring(q, r + .07 * math.sin(q * .21 + y * 3), y + .05 * math.sin(q * .13 + 2 * y))
                low = .6 if k < 2 else 0
                m.solid(own.choice(("turf", "turf", "turfDark")), [[j(q0, y0, r0), j(q1, y0, r0), j(q1, y1, r1), j(q0, y1, r1)], [ring(q0, r0 - .5, y0), ring(q1, r0 - .5, y0), ring(q1, max(.02, r1 - .5), y1 - .3), ring(q0, max(.02, r1 - .5), y1 - .3)]])
    top = b.part("Clay", 2)
    top.lathe("turf", [(2.3, 1.3), (2.62, 1.12), (2.74, .5), (2.75, .1)], 12)
    m = b.part("Stone", 3)   # 3: the figure
    body = [(-.24, 2.6), (.24, 2.6), (.3, 3.3), (.36, 3.75), (.3, 3.98), (.12, 4.05), (.17, 4.25), (.14, 4.45), (0, 4.62), (-.14, 4.45), (-.17, 4.25), (-.12, 4.05), (-.3, 3.98), (-.36, 3.75), (-.3, 3.3)]
    plate(m, "marble", body, front(0), .26)
    plate(m, "marble", [(-.3, 3.62), (.22, 3.72), (.22, 3.62), (-.28, 3.5)], front(0), .05, .15)
    plate(m, "marble", [(.3, 3.4), (-.2, 3.52), (-.2, 3.42), (.28, 3.28)], front(0), .05, .15)
    plate(m, "bronze", [(-.2, 3.98), (.2, 3.98), (.16, 3.92), (-.16, 3.92)], front(0), .05, .15)
    return b


def d_barrow():
    m = Model("d_barrow")
    m.box("black", (0, .75, 3.2), (1.3, 1.5, .04))
    for s in (-1, 1):
        turned(m, "clay_daub", [(0, .14), (.25, .28), (.45, .16), (.5, .2)], 9, (s * 1.35, 0, 4.7))
        m.trunk("oakDark", ((s * 2.0, 0, 4.9, .07), (s * 2.0, 1.4, 4.9, .055)), 6)
        turned(m, "clay", [(1.35, .08), (1.46, .2), (1.6, .23), (1.62, .18)], 8, (s * 2.0, 0, 4.9)).cone("flame", (s * 2.0, 1.58, 4.9), .13, 0, .34, 6)
    m.box("bronze", (-1.35, .55, 4.7), (.05, .3, .02), (0, 0, 12))
    for i in range(16):
        m.ball("stone" if i % 3 else "stoneDark", ((-.4 if i % 2 else .4) + own.uniform(-.12, .12), 0, 4.2 + .34 * (i // 2)), (.68, .11, .38), 1, .02)
    for i in range(26):   # flowers in the turf
        a, k = own.uniform(0, 360), own.uniform(.25, .9)
        if abs((a - 90 + 180) % 360 - 180) < 25:
            continue
        p = ring(a, 3.9 * k, 2.72 - 2.5 * k ** 2.4 + .05)
        m.card(own.choice(("white_bloom", "wheat_bloom")), p, UP * .42, ring(a + 90, .4), UP)
    m.done()


# ---------------------------------------------------------------- the Celtic village, around 600 BC

def loghouse():
    """House of notched logs under a shingle roof weighed down with stones."""
    b = Building("loghouse")
    X, Z, H, R, h = 2.6, 3.1, 2.3, 4.6, .27
    for x0, z0, x1, z1 in ((-X, Z, X, Z), (X, Z, X, -Z), (X, -Z, -X, -Z), (-X, -Z, -X, Z)):
        for k in range(2):
            a, e = V((x0, z0)).lerp(V((x1, z1)), k / 2), V((x0, z0)).lerp(V((x1, z1)), (k + 1) / 2)
            fieldstones(b.part("Stone", 0), a, e, 0, .36, .42)
    rows = round((H - .36) / h)
    for j in range(rows):   # 1: logs, those along x and those along z lie half a log apart
        y, r = .36 + h * (j + .5), h * .54
        gap = j < rows - 1
        for s in (-1, 1):
            def log(a, e):
                b.part("Log", 1).tube("oak" if (j + s) % 3 else "oak_wood", [V(a), V(a).lerp(V(e), .5) + V((0, own.uniform(-.012, .012), 0)), V(e)], (r, r * .98, r * .95), 8)
                b.parts[-1][2].tube("cut", [V(e), V(e) + (V(e) - V(a)).normalized() * .012], (r * .8, r * .8), 8).tube("cut", [V(a), V(a) + (V(a) - V(e)).normalized() * .012], (r * .8, r * .8), 8)
            if s > 0 and gap:   # the door
                log((-X - .35, y, Z), (-.62, y, Z))
                log((.62, y, Z), (X + .35, y, Z))
            else:
                log((-X - .35, y, s * Z), (X + .35, y, s * Z))
            log((s * X, y + h / 2, -Z - .35), (s * X, y + h / 2, Z + .35))
    under = lambda x: H + .06 + (R - H - .1) * (1 - abs(x) / X)
    for s in (-1, 1):   # 2: gables and rafters
        for x0, x1 in ((-X, 0), (0, X)):
            boards(b.part("Post", 2), front(s * Z, s), lambda x: under(x) - .1, x0, x1, H - .05, .3)
        m = b.part("Post", 2)
        for k in (-1, 1):
            beam(m, (k * (X + .75), H - .55, s * (Z + .72)), (-k * .22, R + .32, s * (Z + .72)), .12, .2, "oak", 0)
    ridgebeam(b, "Post", 2, (0, R - .12, -Z - .7), (0, R - .12, Z + .7), .2)
    for s in (-1, 1):
        beam(b.part("Post", 2), (s * X * .5, (H + R) / 2 - .12, -Z - .65), (s * X * .5, (H + R) / 2 - .12, Z + .65), .17)
        tiled(b, "Post", 3, slope(s, X + .75, H - .52, R + .02), -Z - .7, Z + .7, .3, 9, 4, 2, colors=SHINGLE)
    for s in (-1, 1):   # stones on poles keep the shingles down
        m = b.part("Stone", 4)
        for i in range(7):
            m.ball(own.choice(("stone", "stoneDark")), (s * 2.15, H + .62, -3.2 + 1.05 * i), (.34, .24, .3), 1, .02)
    m = b.part("Post", 5)
    door(m, front(Z + .1), 0, .4, 1.0, 1.7)
    for x in (-1.6, 1.6):
        m = b.part("Post", 5)
        shutters(m, front(Z + .12), x, 1.45, .5, .5)
    m = b.part("Stone", 5)
    m.box("stone", (0, .1, Z + .62), (1.7, .2, .85), (0, 1, 0), .02).box("stoneDark", (0, .27, Z + .42), (1.4, .18, .45), (0, -2, 0), .015)
    return b


def d_loghouse():
    m = Model("d_loghouse")
    logs(m, (3.3, 0, -.6), 5, 1.3, 1, .1)
    m.trunk("oakDark", ((-1.05, 0, 4.0, .06), (-1.05, 1.75, 4.0, .045)), 6).box("marble", (-1.05, 1.86, 4.0), (.22, .3, .2))   # a skull on a pole guards the door
    for s in (-1, 1):
        m.tube("linen_plain", [V((-1.05 + s * .1, 1.98, 4.0)), V((-1.05 + s * .32, 2.06, 4.03)), V((-1.05 + s * .36, 2.24, 4.06))], (.045, .035, .008), 5)
        m.box("black", (-1.05 + s * .055, 1.88, 4.1), (.05, .06, .02))
    for x, z, k in ((1.2, 3.75, 1), (1.65, 3.7, .75)):
        turned(m, "clay", [(h * k, r * k) for h, r in ((0, .13), (.2, .27), (.42, .2), (.5, .12), (.58, .19))], 10, (x, 0, z))
    m.box("oak", (-2.0, .42, 3.65), (1.3, .08, .36)).box("oakDark_wood", (-2.5, .2, 3.65), (.09, .4, .3)).box("oakDark_wood", (-1.5, .2, 3.65), (.09, .4, .3))
    wheel(m, (3.05, 0, 2.2), 90, .62)
    m.done()


def smithy():
    """The smith's open workshop beside a bloomery furnace in which ore turns into iron."""
    b = Building("smithy")
    X, Z0, Z1 = 2.6, -2.5, .9
    for a, e in (((-X, Z0), (0, Z0)), ((0, Z0), (X, Z0)), ((-X, Z0), (-X, Z1)), ((X, Z0), (X, Z1))):
        fieldstones(b.part("Stone", 0), a, e, 0, .75, .4)
    for x in (-X, 0, X):   # 1
        beam(b.part("Post", 1), (x, .7, Z0), (x, 2.45, Z0), .2)
        beam(b.part("Post", 1), (x, 0 if x == 0 else .7, Z1), (x, 2.45, Z1), .22)
        m = b.part("Post", 1)
        beam(m, (x, 2.48, Z0 - .1), (x, 2.48, Z1 + .1), .17)
        for s, z in ((-1, Z0), (1, Z1)):
            beam(m, (x, 2.32, z + s * .35), (x, 4.12, -.8 - s * .05), .13, bend=0)
    for z in (Z0, Z1):
        beam(b.part("Post", 1), (-X - .3, 2.62, z), (X + .3, 2.62, z), .18)
    ridgebeam(b, "Post", 1, (-X - .4, 4.1, -.8), (X + .4, 4.1, -.8), .18, 1)
    for s in (-1, 1):
        tiled(b, "Post", 2, slope(s, 2.35, 2.32, 4.28, -.8, True), -X - .5, X + .5, .3, 8, 3, 2, colors=SHINGLE)
    for x0, x1 in ((-X, 0), (0, X)):
        boards(b.part("Post", 3), front(Z0, -1), lambda x: 2.55, x0, x1, .75)
    for s in (-1, 1):
        boards(b.part("Post", 3), side(s * X, s), lambda z: 2.5 + 1.5 * (1 - abs(z + .8) / 1.7), Z0, Z1, .75)
    # 4: forge with its hood of clay, and the furnace outside
    m = b.part("Stone", 4)
    brick(m, lambda y: (-1.3, -1.75, .75, .55), 0, .85, .2, ("stone", "stoneDark", "brickDark"))
    prof = [(1.75, .72), (2.4, .45), (3.4, .27), (4.75, .24)]
    for lo in range(3):
        m = b.part("Daub", 4)
        for i in range(8):
            m.solid("clay_daub" if lo % 2 else "daub", [[V((-1.3, 0, -1.8)) + ring(45 * i, r, y), V((-1.3, 0, -1.8)) + ring(45 * i + 45, r, y), V((-1.3, 0, -1.8)) + ring(45 * i + 45, r - .1, y), V((-1.3, 0, -1.8)) + ring(45 * i, r - .1, y)] for y, r in prof[lo:lo + 2]])
    c = V((1.65, 0, 2.3))
    prof = [(0, .62), (.45, .6), (.95, .46), (1.35, .33), (1.5, .35)]
    for lo, hi, n in ((0, 2, 4), (2, 4, 2)):
        for i in range(n):
            span, start = (300, 120) if lo == 0 else (360, 90)
            m = b.part("Daub", 4)
            for s in range(3):
                q0, q1 = start + span * (i + s / 3) / n, start + span * (i + (s + 1) / 3) / n
                m.solid("daub" if (i + lo) % 2 else "clay_daub", [[c + ring(q0, r, y), c + ring(q1, r, y), c + ring(q1, r - .14, y), c + ring(q0, r - .14, y)] for y, r in prof[lo:hi + 1]])
    m = b.part("Metal", 5)   # anvil on its block, tools at the wall
    m.solid("iron", [[V((.45 + x, y, .05 + z)) for x, z in ((-w, -d), (w, -d), (w * 1.0, d), (-w, d))] for y, w, d in ((.62, .2, .13), (.7, .12, .09), (.8, .24, .12), (.92, .32, .13))])
    m.cone("iron", (.75, .86, .05), .1, .01, .3, 6, (0, 0, -90))
    m = b.part("Log", 5)
    m.cone("oakDark", (.45, 0, .05), .32, .28, .62, 9)
    m = b.part("Metal", 5)
    for i in range(5):
        x = .3 + .42 * i
        m.box("iron", (x, 1.95, Z0 + .14), (.035, .6, .03), (0, 0, own.uniform(-4, 4))).box("iron", (x, 1.66, Z0 + .15), (.14 if i % 2 else .06, .12, .05), (0, 0, own.uniform(-10, 10)))
    return b


def d_smithy():
    m = Model("d_smithy")
    m.box("black", (-1.3, .86, -1.75), (1.2, .03, .8))
    for i in range(8):
        m.ball("ember" if i % 2 else "flame", (-1.55 + .08 * i, .9, -1.7 + .07 * (i % 3)), (.14, .1, .13), 1)
    m.cone("flame", (-1.3, .9, -1.75), .15, 0, .42, 6)
    m.ball("hide", (-2.15, 1.15, -1.2), (.4, .42, .75), 2, .012).box("oak", (-2.15, 1.36, -1.2), (.3, .05, .6), (6, 0, 0)).tube("iron", [V((-2.1, 1.1, -1.55)), V((-1.75, 1.0, -1.75))], (.05, .035), 6)
    x, z = 1.65, 2.3
    m.ball("black", (x, .2, z + .5), (.42, .5, .22), 2)
    for i in range(6):
        m.ball("ember" if i % 2 else "flame", (x - .18 + .07 * i, .08, z + .62 + .04 * (i % 3)), (.11, .09, .1), 1)
    m.cone("ember", (x, 1.44, z), .2, .2, .03, 8)
    for i in range(14):   # ore, charcoal and slag
        a = i * 2.4
        m.ball("ore" if i % 4 else "stoneDark", (.35 + .1 * i ** .5 * math.cos(a), .1 + .1 * (i < 5), 2.6 + .1 * i ** .5 * math.sin(a)), (.24, .2, .22), 1, .02)
        m.ball("black", (2.75 + .09 * i ** .5 * math.cos(a), .06 + .08 * (i < 5), 2.6 + .1 * i ** .5 * math.sin(a)), (.17, .13, .15), 1, .015)
    turned(m, "oak", [(0, .28), (.5, .33)], 10, (-.55, 0, .35)).cone("water", (-.55, .46, .35), .3, .3, .012, 10)
    m.box("iron", (.42, .95, .06), (.34, .04, .06), (0, 25, 0)).box("ember", (.6, .953, -.02), (.12, .045, .065), (0, 25, 0))
    m.box("oak", (.2, 1.02, .28), (.36, .035, .035), (0, 70, 0)).box("iron", (.26, 1.02, .1), (.1, .1, .18), (0, 70, 0))
    wheel(m, (-2.95, 0, .3), -90, .55)
    for i in range(3):
        m.box("iron", (-1.5 + .25 * i, .5, .62), (.12, .05, .5), (0, 6 * i, 0))
    m.box("oak", (-1.25, .44, .62), (1.1, .06, .6)).box("oakDark_wood", (-1.7, .22, .62), (.09, .44, .5)).box("oakDark_wood", (-.8, .22, .62), (.09, .44, .5))
    m.done()


def store():
    """Store on four posts with flat stones against the mice."""
    b = Building("store")
    X, F = 1.15, 1.5
    for x in (-X, X):
        for z in (-X, X):
            b.part("Stone", 0).cone("stoneDark", (x, -.05, z), .36, .3, .18, 7)
            b.part("Post", 1).trunk("oak", ((x, .1, z, .17), (x, F - .16, z, .14)), 8)
            b.part("Stone", 1).cone("stone", (x, F - .18, z), .3, .36, .1, 9)
    for s in (-1, 1):
        beam(b.part("Post", 1), (-X - .5, F + .02, s * X), (X + .5, F + .02, s * X), .2)
    for i in range(6):
        x = -1.4 + .56 * i
        beam(b.part("Post", 1), (x, F + .15, -1.6), (x, F + .15, 1.95), .54, .08, "oak", .008, (1, 0, 0))
    H, R, W = F + 1.75, F + 3.2, 1.3
    under = lambda x: H + .05 + (R - H - .2) * (1 - abs(x) / W)
    for x in (-W, W):
        for z in (-W, W):
            beam(b.part("Post", 2), (x, F + .18, z), (x, H, z), .16)
        beam(b.part("Post", 2), (x, H + .05, -W - .35), (x, H + .05, W + .45), .15)
    for s in (-1, 1):
        boards(b.part("Post", 2), side(s * W, s), lambda z: H, -W, W, F + .18, .3)
        for x0, x1 in ((-W, -.4), (.4, W)) if s > 0 else ((-W, 0), (0, W)):
            boards(b.part("Post", 2), front(s * W, s), under, x0, x1, F + .18, .3)
        reeded(b, "Thatch", 3, slope(s, 1.95, H - .5, R + .05), -W - .5, W + .7, 2, 3, .18, 2)
    m = b.part("Post", 2)
    boards(m, front(W), under, -.4, .4, F + 1.55, .3)
    ladder(b.part("Log", 4), (0, 0, 2.55), (0, F + .2, 1.95), .7)
    return b


def d_store():
    m = Model("d_store")
    m.box("oakDark_wood", (0, 2.45, 1.36), (.76, 1.35, .05)).box("oak", (0, 2.15, 1.4), (.7, .1, .04)).box("oak", (0, 2.75, 1.4), (.7, .1, .04))
    for x, z, k in ((1.75, .9, 1), (2.0, .3, .85), (-1.8, .8, .95)):
        turned(m, "linen", [(h * k, r * k) for h, r in ((0, .2), (.16, .28), (.4, .23), (.5, .1), (.6, .15))], 8, (x, 0, z))
    turned(m, "clay_daub", [(0, .18), (.35, .34), (.65, .24), (.72, .29)], 10, (-1.75, 0, -.2))
    m.ball("wheat", (1.0, 1.78, 1.6), (.5, .3, .4), 1, .02)
    m.done()


def mudwall():
    """A piece of the white wall of the Heuneburg with one of its towers: foot of stone, clay bricks, a roofed walk."""
    b = Building("mudwall")
    L, H = 4.72, 3.1
    for x0, x1 in ((-L, -2.36), (-2.36, 0), (0, 2.36), (2.36, L)):
        fieldstones(b.part("Stone", 0), (x0, 0), (x1, 0), 0, .7, .95, .46)
    for j in range(3):   # 1: bricks of clay
        for i in range(4):
            x0, x1 = -L + 2.36 * i, -L + 2.36 * (i + 1)
            m = b.part("Daub", 1)
            for k in range(2):
                y0 = .7 + .8 * j + .4 * k
                n = 4
                for q in range(n):
                    a, e = x0 + (x1 - x0) * q / n + .012, x0 + (x1 - x0) * (q + 1) / n - .012
                    m.box("daub" if own.random() < .6 else "clay_daub", ((a + e) / 2, y0 + .2, 0), (e - a, .385, .76 + own.uniform(-.02, .02)))
    for s in (-1, 1):   # the tower in front of it
        for j in range(2):
            m = b.part("Daub", 1)
            for k in range(3):
                y0 = .7 + 1.15 * j + .385 * k
                for q in range(2):
                    m.box("daub" if own.random() < .6 else "clay_daub", (s * 1.2, y0 + .19, .62 + .55 * q), (.6, .37, .53))
            m = b.part("Daub", 1)
            for k in range(3):
                y0 = .7 + 1.15 * j + .385 * k
                m.box("daub" if (j + k) % 2 else "clay_daub", (s * .46, y0 + .19, 1.5), (.9, .37, .42))
    m = b.part("Stone", 0)
    fieldstones(m, (-1.5, 1.45), (1.5, 1.45), 0, .7, .55)
    for s in (-1, 1):
        fieldstones(b.part("Stone", 0), (s * 1.25, .4), (s * 1.25, 1.45), 0, .7, .5)
    # 2: white coat
    for i in range(4):
        x0, x1 = -L + 2.36 * i, -L + 2.36 * (i + 1)
        m = b.part("Clay", 2)
        for s in (-1, 1):
            plate(m, "white_plaster", [(x0, .68), (x1, .68), (x1, H + .02), (x0, H + .02)], front(s * .37, s), .06, .02)
        if i in (0, 3):
            plate(m, "white_plaster", [(-.4, .68), (.4, .68), (.4, H + .02), (-.4, H + .02)], side(x0 + .03 if i == 0 else x1 - .03), .05)
    m = b.part("Clay", 2)
    plate(m, "white_plaster", [(-1.56, .68), (1.56, .68), (1.56, H + .02), (-1.56, H + .02)], front(1.71), .06, .02)
    for s in (-1, 1):
        plate(m, "white_plaster", [(.35, .68), (1.7, .68), (1.7, H + .02), (.35, H + .02)], side(s * 1.5, s), .06, .02)
    # 3: walk, parapet and roof
    for i in range(4):
        x0, x1 = -L + 2.36 * i, -L + 2.36 * (i + 1)
        m = b.part("Post", 3)
        for d in (-.3, 0, .3, -.6):
            beam(m, (x0, H + .06, d), (x1, H + .06, d), .29, .09, "oak", .006, (0, 0, 1))
        if i in (0, 3):
            boards(m, front(.42), lambda x: H + 1.0, x0, x1, H + .08, .34)
        for x in (x0 + .2, x1 - .2):
            if abs(x) < 1:   # under the roof of the tower
                continue
            beam(m, (x, H, -.62), (x, H + 2.13, -.62), .13)
            beam(m, (x, H, .36), (x, H + 2.13, .36), .13)
    for x in (-1.45, 1.45):
        beam(b.part("Post", 3), (x, H, 1.62), (x, H + 2.85, 1.62), .17)
        beam(b.part("Post", 3), (x, H, -.6), (x, H + 2.85, -.6), .17)
    m = b.part("Post", 3)
    boards(m, front(1.72), lambda x: H + 1.05, -1.55, 1.55, H + .02, .31)
    for s in (-1, 1):
        boards(b.part("Post", 3), side(s * 1.56, s), lambda z: H + 1.05, .4, 1.75, H + .02, .3)
    m = b.part("Post", 3)
    for z in (.1, .5, .9, 1.3):
        beam(m, (-1.5, H + .06, z + .15), (1.5, H + .06, z + .15), .38, .09, "oak", .006, (0, 0, 1))
    for s, (x0, x1) in ((-1, (-L, -1.5)), (1, (1.5, L))):
        for d in (-1, 1):
            tiled(b, "Post", 4, slope(d, 1.0, H + 1.78, H + 2.45, -.13, True), x0, x1, .32, 4, 1, 1, colors=SHINGLE)
    spired(b, "Post", 4, 0, .52, 2.75, H + 2.42, H + 4.2, 4, 7, SHINGLE, .32, 3)
    return b


# ---------------------------------------------------------------- Rome, around AD 150

ROMAN = ("tile", "tileDark", "tileLight")


def painted(m, at, x0, x1, y0, y1, band=.75):
    """Roman wall paint: a red foot under a thin line on the white plaster."""
    plate(m, "white_plaster", [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], at, .05, .02)
    plate(m, "ochre", [(x0, y0), (x1, y0), (x1, y0 + band), (x0, y0 + band)], at, .02, .05)
    plate(m, "ochre", [(x0, y0 + band + .08), (x1, y0 + band + .08), (x1, y0 + band + .12), (x0, y0 + band + .12)], at, .02, .05)


def rtiles(b, phase, surf, u0, u1, courses, nu, nv, wide=.42):
    """Roman roof: flat tiles with a row of round ones over every joint."""
    tiled(b, "Tile", phase, surf, u0, u1, wide, courses, nu, nv, colors=ROMAN)
    parts = b.parts[-nu * nv:]
    n = round((u1 - u0) / wide)
    for i in range(n + 1):
        u = u0 + (u1 - u0) * i / n
        for k in range(nv):
            m = parts[min(nu - 1, int(i / n * nu)) + nu * k][2]
            a, e = surf(u, k / nv), surf(u, (k + 1) / nv)
            out, d = normal(surf, u, .5), (e - a).normalized()
            s = d.cross(out).normalized()
            m.solid(own.choice(("tileDark", "tile", "tile")), [[c + s * (.07 * math.cos(t)) + out * (.06 + .08 * math.sin(t)) for t in [math.pi * j / 4 for j in range(5)]] for c in (a, e)], d)


def pillar(m, x, z, y0, y1, r=.17, material="marble"):
    m.solid("marble", [[V((x + a, y, z + c)) for a, c in ((-q, -q), (q, -q), (q, q), (-q, q))] for y, q in ((y0, r * 1.5), (y0 + .12, r * 1.5))])
    turned(m, material, [(y0 + .12, r * 1.2), (y0 + .22, r), (y1 - .26, r * .86), (y1 - .18, r * 1.2), (y1 - .1, r * 1.35)], 10, (x, 0, z))
    m.solid("marble", [[V((x + a, y, z + c)) for a, c in ((-q, -q), (q, -q), (q, q), (-q, q))] for y, q in ((y1 - .1, r * 1.55), (y1, r * 1.55))])


def striphouse():
    """Long narrow house of a Roman roadside town: shop and porch at the street, rooms behind."""
    b = Building("striphouse")
    X, Z0, Z1, H = 2.4, -5.2, 3.6, 3.0
    runs = [((-X, Z1), (X, Z1)), ((-X, Z0), (X, Z0))] + [((s * X, a), (s * X, a + 2.93)) for s in (-1, 1) for a in (Z0, Z0 + 2.93, Z0 + 5.87)]
    for a, e in runs:
        fieldstones(b.part("Stone", 0), a, e, 0, .55, .42)
    for i in range(3):
        m = b.part("Stone", 0)
        m.box(own.choice(("stone", "marble_stone")), (-1.6 + 1.6 * i, .12, 4.55), (1.58, .24, 1.6), (0, own.uniform(-.6, .6), 0), .012)
    storey(b, -X, X, Z0, Z1, .55, H, 3, 4, rail=False, bare=(("f", 0), ("f", 1), ("f", 2)))
    R = 4.75
    under = lambda x: H - .05 + (R - H - .1) * (1 - abs(x) / X)
    for z, d in ((Z1 - .1, 1), (Z0 + .1, -1)):
        gable(b, front(z, d), -X, X, H, under)
    # 4: the shop front, open over a counter, painted walls
    m = b.part("Post", 4)
    door(m, front(Z1 - .06), 1.55, .55, .95, 1.95)
    m = b.part("Stone", 4)
    masonry(m, front(Z1 - .12), -X + .15, .8, .55, 1.35, .3, .5, .27, ("marble_stone", "stone"))
    beam(m, (-X + .1, 1.42, Z1 + .02), (.85, 1.42, Z1 + .02), .55, .1, "marble", .004, (0, 0, 1))
    m = b.part("Daub", 4)
    for a, e in ((-X + .17, -X + .35), (.62, .95), (2.12, X - .17)):
        plate(m, "white_plaster", [(a, .6), (e, .6), (e, H - .2), (a, H - .2)], front(Z1 - .1), .12)
    plate(m, "white_plaster", [(.95, 2.6), (2.15, 2.6), (2.15, H - .2), (.95, H - .2)], front(Z1 - .1), .12)
    m = b.part("Daub", 4)
    for s in (-1, 1):
        for i in range(4):
            a, e = Z0 + .1 + 2.2 * i, Z0 + 2.2 * (i + 1) - .06
            plate(m, "ochre", [(a + .1, .68), (e - .05, .68), (e - .05, 1.35), (a + .1, 1.35)], side(s * X, s), .03, -.02)
    # 5: roof and porch
    for s in (-1, 1):
        rtiles(b, 5, slope(s, X + .5, H - .32, R + .05), Z0 - .35, Z1 + .4, 7, 4, 2)
    ridgetiles(b, 5, (0, R + .08, Z0 - .4), (0, R + .08, Z1 + .45), colors=ROMAN)
    for x in (-2.2, -.73, .73, 2.2):
        pillar(b.part("Stone", 6), x, 5.1, .24, 2.35, .13)
    m = b.part("Post", 6)
    beam(m, (-2.55, 2.44, 5.1), (2.55, 2.44, 5.1), .2)
    beam(m, (-2.55, 2.88, Z1 + .06), (2.55, 2.88, Z1 + .06), .14)
    porch = lambda u, v: V((u, 2.42 + .58 * v, 5.5 - 1.85 * v))
    rtiles(b, 6, porch, -2.6, 2.6, 4, 2, 1)
    for s, z in ((1, 1.4), (1, -1.6), (-1, 1.4), (-1, -1.6)):
        shutters(b.part("Post", 6), side(s * X, s), z, 2.0, .6, .65, "ochre")
    return b


def d_striphouse():
    m = Model("d_striphouse")
    for i in range(5):   # goods on the counter, a sign, amphoras
        k = (.55, .7, .45, .62, .5)[i]
        turned(m, ("tile_daub", "clay_daub", "daub")[i % 3], [(1.47 + h * k, r * k) for h, r in ((0, .13), (.2, .25), (.36, .15), (.42, .2))], 9, (-1.95 + .55 * i, 0, 3.62))
    for i, (x, z) in enumerate(((-2.3, 4.2), (-1.95, 4.05), (-1.6, 4.2))):
        turned(m, "tileLight_clay" if i % 2 else "tile_clay", [(.26, .05), (.45, .15), (.85, .19), (1.1, .1), (1.3, .065), (1.36, .09)], 9, (x, 0, z))
        for s in (-1, 1):
            m.tube("tile_clay", [V((x + s * .07, 1.28, z)), V((x + s * .18, 1.22, z)), V((x + s * .15, 1.02, z))], (.022, .022, .02), 4)
    m.box("black", (-.8, 2.05, 3.35), (2.8, 1.2, .04))
    m.tube("iron", [V((2.35, 2.2, 5.15)), V((2.35, 2.2, 5.75))], (.025, .02), 5).box("oak", (2.35, 1.93, 5.5), (.05, .42, .5)).ball("ochre", (2.39, 1.93, 5.5), (.03, .24, .24), 1)
    barrel(m, (2.85, 0, -1.0), UP, .85, .32)
    logs(m, (-2.95, 0, -2.4), 4, 1.1, 1, .09)
    planter(m, (2.72, 0, .4), (2.72, 0, 2.0), ("white_bloom", "red_bloom"), 7)
    m.done()


def villa():
    """The main house of a Roman estate: a porch of columns between two corner towers."""
    b = Building("villa")
    st = ("marble_stone", "stone", "marble_stone", "stoneDark")
    W, D = 4.4, 3.4   # hall between the towers, half sizes
    T, tx, tz = 1.75, 5.7, 1.35   # towers: half size and place
    for a, e in (((-W, -D), (0, -D)), ((0, -D), (W, -D)), ((-W, 1.6), (0, 1.6)), ((0, 1.6), (W, 1.6)), ((-W, -D), (-W, 1.6)), ((W, -D), (W, 1.6))):
        fieldstones(b.part("Stone", 0), a, e, 0, .5, .55)
    for s in (-1, 1):
        for a, e in (((s * tx - T, tz + T), (s * tx + T, tz + T)), ((s * tx - T, tz - T), (s * tx + T, tz - T)), ((s * tx - T, tz - T), (s * tx - T, tz + T)), ((s * tx + T, tz - T), (s * tx + T, tz + T))):
            fieldstones(b.part("Stone", 0), a, e, 0, .5, .5)
        corners(b.parts[-1][2], [(s * tx + i * T, tz + j * T) for i in (-1, 1) for j in (-1, 1)], 0, .5, .5)
    for i in range(3):   # steps
        b.part("Stone", 0).box("marble_stone", (0, .09 + .16 * i, 4.25 - .32 * i), (3.0 - .2 * i, .17, .5), (0, 0, 0), .01)
    m = b.part("Stone", 0)
    m.box("marble_stone", (0, .42, 2.5), (7.46, .16, 2.2), (0, 0, 0), .01)
    fieldstones(m, (-3.7, 3.42), (3.7, 3.42), 0, .35, .26)
    # 1: walls of cut stone
    H, TH = 3.7, 5.4
    for x0, x1 in ((-W, 0), (0, W)):
        masonry(b.part("Stone", 1), front(-D, -1), x0, x1, .5, H, .35, .7, .36, st)
        for y0, y1 in ((.5, 2.1), (2.1, H + .3)):
            masonry(b.part("Stone", 1), front(1.6), x0, x1, y0, y1, .35, .7, .36, st)
    for s in (-1, 1):
        over = lambda z: H + 1.75 * (1 - abs(z + .9) / 2.5) + .1
        for z0, z1 in ((-D, -.9), (-.9, 1.6)):
            masonry(b.part("Stone", 1), side(s * W, s), z0, z1, .5, H + 1.8, .35, .7, .36, st, top=over)
        for y0, y1 in ((.5, 2.9), (2.9, TH)):
            masonry(b.part("Stone", 1), front(tz + T), s * tx - T, s * tx + T, y0, y1, .3, .7, .36, st)
            masonry(b.part("Stone", 1), front(tz - T, -1), s * tx - T, s * tx + T, y0, y1, .3, .7, .36, st)
            for d in (-1, 1):
                masonry(b.part("Stone", 1), side(s * tx + d * T, d), tz - T, tz + T, y0, y1, .3, .7, .36, st)
    # 2: plaster and paint
    for x0, x1 in ((-W + .1, 0), (0, W - .1)):
        painted(b.part("Daub", 2), front(1.78), x0, x1, .5, H + .27)
        painted(b.part("Daub", 2), front(-D - .18, -1), x0 - .32 * (x0 < 0), x1 + .32 * (x1 > 0), .5, H + .2)
    m, roof = b.parts[-1][2], lambda z: H + 1.9 * (1 - abs(z + .9) / 2.95)   # just under the tiles
    for s in (-1, 1):   # the sides of the hall behind the towers
        plate(m, "white_plaster", outline(-D - .22, tz - T, .5, roof, 8), side(s * (W + .18), s), .05, .02)
        for y0, y1 in ((.5, 1.25), (1.33, 1.37)):
            plate(m, "ochre", [(-D - .22, y0), (tz - T, y0), (tz - T, y1), (-D - .22, y1)], side(s * (W + .18), s), .02, .05)
    for s in (-1, 1):
        painted(b.part("Daub", 2), front(tz + T + .16), s * tx - T - .2, s * tx + T + .2, .5, TH)
        painted(b.part("Daub", 2), front(tz - T - .16, -1), s * tx - T - .2, s * tx + T + .2, .5, TH)
        for d in (-1, 1):
            painted(b.part("Daub", 2), side(s * tx + d * (T + .16), d), tz - T - .2, tz + T + .2, .5, TH)
    # 3: columns
    for i in range(6):
        pillar(b.part("Stone", 3), -3.25 + 1.3 * i, 3.3, .5, 2.9, .17)
    for x0, x1 in ((-3.72, 0), (0, 3.72)):
        beam(b.part("Post", 3), (x0, 3.0, 3.3), (x1, 3.0, 3.3), .26, None, "oak", .006)
    # 4: roofs
    for z0, z1, sz in ((None, None, 1), (None, None, -1)):
        rtiles(b, 4, slope(sz, 2.95, H + .05, H + 1.95, -.9, True), -W + .1 if sz > 0 else -W - .3, W - .1 if sz > 0 else W + .3, 7, 4, 2)
    ridgetiles(b, 4, (-W - .3, H + 1.98, -.9), (W + .3, H + 1.98, -.9), colors=ROMAN)
    rtiles(b, 4, lambda u, v: V((u, 2.98 + .85 * v, 3.75 - 1.95 * v)), -3.72, 3.72, 5, 3, 1)
    for s in (-1, 1):
        b.parts[-1][2].box("oak", (s * tx, TH - .02, tz), (2 * T + .62, .18, 2 * T + .62))   # wall plate, closes the eaves
        spired(b, "Tile", 4, s * tx, tz, (T + .75) * 2 ** .5, TH - .2, TH + 1.4, 4, 8, ROMAN, .42, 4)
    # 5: doors and windows
    door(b.part("Post", 5), front(1.8), 0, .5, 1.3, 2.1)
    for x in (-2.6, 2.6):
        opening(b.part("Metal", 5), front(1.82), x, 1.35, .7, 1.15, bars=2)
        opening(b.parts[-1][2], front(-D - .22, -1), x, 1.55, .7, 1.15, bars=2)
    for s in (-1, 1):
        for y in (1.35, 3.75):
            opening(b.part("Metal", 5), front(tz + T + .2), s * tx, y, .8, 1.2, bars=2)
        opening(b.part("Metal", 5), side(s * (tx + T + .2), s), tz, 3.75, .8, 1.2, bars=2)
    return b


def d_villa():
    m = Model("d_villa")
    for s in (-1, 1):
        planter(m, (s * 2.1, 0, 4.35), (s * 3.7, 0, 4.35), ("white_bloom", "red_bloom", "wheat_bloom"), 8)
        turned(m, "tile_clay", [(0, .24), (.45, .32), (.5, .36)], 10, (s * 1.75, 0, 5.0))   # slim trees in tubs
        turned(m, "leaf", [(.44, .3), (.46, .08), (.62, .09), (.66, .24), (.95, .33), (1.6, .3), (2.3, .16), (2.75, .02)], 9, (s * 1.75, 0, 5.0))
        lantern(m, (s * 1.0, 3.45, 2.05), .4)
    turned(m, "marble", [(0, .5), (.12, .5), (.16, .2), (.62, .16), (.72, .55), (.86, .6), (.87, .52)], 12, (0, 0, 5.7)).cone("water", (0, .8, 5.7), .53, .53, .012, 12)
    for i in range(12):   # slabs around the basin
        m.box(own.choice(("marble_stone", "stone")), ((-.95 if i % 2 else .95) + own.uniform(-.03, .03), -.07, 4.75 + (i // 2) * .42), (.6, .28, .39), (0, own.uniform(-2, 2), 0), .006)
    ivy(m, (7.65, .4, .6), UP, (0, 0, 1), (1, 0, 0), 3.2, 1.7, 46)
    ivy(m, (-6.6, .4, 3.3), UP, (1, 0, 0), (0, 0, 1), 2.3, 1.0, 26)
    m.done()


def bath():
    """Bath house: warm room with an apse, a furnace behind it, thick walls and small windows."""
    b = Building("bath")
    st = ("stone", "marble_stone", "brick_stone", "stone")
    X, Z0, Z1, H = 3.5, -2.0, 2.2, 3.0
    for a, e in (((-X, Z1), (0, Z1)), ((0, Z1), (X, Z1)), ((-X, Z0), (0, Z0)), ((0, Z0), (X, Z0)), ((-X, Z0), (-X, Z1)), ((X, Z0), (X, Z1))):
        fieldstones(b.part("Stone", 0), a, e, 0, .45, .6)
    corners(b.parts[-1][2], [(x, z) for x in (-X, X) for z in (Z0, Z1)], 0, .45, .6)
    layers = ("brickRed", "brickRed", "tileDark_stone")
    for y0, y1, c in ((.45, 1.5, st), (1.5, 1.75, layers), (1.75, H, st)):   # 1: stone with bands of brick
        for x0, x1 in halves(-X, X):
            masonry(b.part("Stone", 1), front(Z1), x0, x1, y0, y1, .35, .5, .26, c)
            masonry(b.part("Stone", 1), front(Z0, -1), x0, x1, y0, y1, .35, .5, .26, c)
        for s in (-1, 1):
            masonry(b.part("Stone", 1), side(s * X, s), Z0 - .15, Z1 + .15, y0, y1, .35, .5, .26, c)
    for i in range(5):   # the apse on the left
        a0 = 90 + 36 * i
        for y0, y1 in ((0, 1.35), (1.35, 2.5)):
            m = b.part("Stone", 1)
            for j in range(4):
                lo, hi = y0 + (y1 - y0) * j / 4, y0 + (y1 - y0) * (j + 1) / 4
                for k in range(2):
                    q0, q1 = a0 + 18 * k + .4, a0 + 18 * (k + 1) - .4
                    o = own.uniform(0, .03)
                    m.solid(own.choice(st), [[V((-X, 0, .1)) + ring(q, r, y) for q, r in ((q0, 1.62 + o), (q1, 1.62 + o), (q1, 1.3), (q0, 1.3))] for y in (lo + .008, hi - .008)])
    m = b.part("Daub", 2)   # plaster under the eaves
    R, zm = 4.5, (Z0 + Z1) / 2
    top = lambda z: H - .17 + (R + .25 - H) * (1 - abs(z - zm) / 2.75)   # just under the tiles
    for s in (-1, 1):
        plate(b.part("Daub", 2), "white_plaster", outline(Z0 - .1, Z1 + .1, H - .02, top, 8), side(s * (X - .1), s), .3)
    m = b.parts[-3][2]
    for at in (front(Z1 + .14), front(Z0 - .14, -1)):
        plate(m, "white_plaster", [(-X - .15, H - .3), (X + .15, H - .3), (X + .15, top(Z1 + .2)), (-X - .15, top(Z1 + .2))], at, .1)
    for s in (-1, 1):   # 3: roof
        rtiles(b, 3, slope(s, 2.75, H - .15, R + .1, zm, True), -X - .6, X + .6, 6, 4, 2)
    ridgetiles(b, 3, (-X - .65, R + .12, zm), (X + .65, R + .12, zm), colors=ROMAN)
    spired(b, "Tile", 3, -X, .1, 1.95, 2.45, 3.6, 10, 5, ROMAN, .4, 3, range(5), 0)
    # 4: furnace, chimney, door and windows
    m = b.part("Stone", 4)
    brick(m, lambda y: (2.2, Z0 - .75, .8, .65), 0, 1.35, .2, layers)
    for y0, y1 in ((1.35, 3.2), (3.2, 5.0)):
        brick(b.part("Stone", 4), lambda y: (2.2, Z0 - .45, .42 - .02 * y, .4 - .02 * y), y0, y1, .2, layers)
    door(b.part("Post", 4), front(Z1 + .2), 1.6, .2, 1.05, 2.0)
    for x in (-2.4, -.9):
        opening(b.part("Metal", 4), front(Z1 + .2), x, 1.5, .62, .95, bars=1)
    opening(b.part("Metal", 4), side(X + .2, 1), .1, 1.5, .62, .95, bars=1)
    m = b.part("Stone", 4)
    m.box("marble_stone", (1.6, .1, Z1 + .75), (1.8, .2, .95), (0, 0, 0), .01)
    return b


def d_bath():
    m = Model("d_bath")
    x, z = 2.2, -3.4
    m.ball("black", (x, .3, z), (.6, .7, .12), 2)
    fire(m, (x, .05, z - .02), .75)
    logs(m, (.6, 0, -3.1), 5, 1.2, 0, .1)
    m.box("marble_stone", (-.9, .42, 3.05), (1.7, .12, .45)).box("stone", (-1.5, .2, 3.05), (.2, .4, .4)).box("stone", (-.3, .2, 3.05), (.2, .4, .4))
    m.box("linen", (-1.35, .52, 3.05), (.42, .1, .34)).box("ochre", (-1.35, .6, 3.05), (.4, .07, .32))
    turned(m, "tile_clay", [(0, .1), (.2, .22), (.5, .12), (.62, .16)], 9, (.05, 0, 3.0))
    turned(m, "marble", [(0, .42), (.1, .42), (.14, .14), (.5, .12), (.58, .42), (.72, .47), (.73, .4)], 12, (3.1, 0, 3.2)).cone("water", (3.1, .67, 3.2), .41, .41, .012, 12)
    m.done()


def watchtower():
    """Stone tower of the Roman frontier with a gallery of wood under its roof."""
    b = Building("watchtower")
    st = ("stone", "stone", "marble_stone", "stoneDark")
    T, H = 1.9, 5.4
    for s in range(4):
        r = Matrix.Rotation(math.radians(90 * s), 3, "Y")
        at = lambda x, y, o, r=r: r @ V((x, y, T + o))
        for k in range(2):
            a, e = r @ V((-T - .1 + 2.1 * k, 0, T)), r @ V((-T - .1 + 2.1 * (k + 1), 0, T))
            fieldstones(b.part("Stone", 0), (a.x, a.z), (e.x, e.z), 0, .5, .6)
        for y0, y1 in ((.5, 2.1), (2.1, 3.75), (3.75, H)):
            masonry(b.part("Stone", 1), at, -T - .15, T + .15, y0, y1, .32, .6, .33, st)
        m = b.part("Daub", 2)   # white with red lines that look like large stones
        plate(m, "white_plaster", [(-T - .2, .5), (T + .2, .5), (T + .2, H), (-T - .2, H)], at, .05, .18)
        for j in range(8):
            y = .85 + .58 * j
            plate(m, "ochre", [(-T - .2, y), (T + .2, y), (T + .2, y + .035), (-T - .2, y + .035)], at, .012, .206)
            for i in range(4):
                x = -T + .5 + (i + (.5 if j % 2 else 0)) * 1.0
                if x < T and y + .58 < H:
                    plate(m, "ochre", [(x, y), (x + .035, y), (x + .035, y + .58), (x, y + .58)], at, .012, .206)
        # 3: gallery
        m = b.part("Post", 3)
        for x in (-1.5, 0, 1.5):
            beam(m, at(x, H - .06, -.4), at(x, H - .06, .95), .16)
            beam(m, at(x, H - .75, .2), at(x, H - .1, .8), .11, bend=0)
        m = b.part("Post", 3)
        for d in (.35, .62, .89):
            beam(m, at(-T - d, H + .06, d), at(T + d, H + .06, d), .26, .08, "oak", .006)
        m = b.part("Post", 3)
        for y in (H + .55, H + 1.0):
            beam(m, at(-T - .92, y, .92), at(T + .92, y, .92), .09)
        for x in (-T - .92, -.95, .95):
            beam(m, at(x, H, .92), at(x, H + 1.05 if abs(x) < 1 else H + 2.1, .92), .13)
        for i in range(8):
            x = -2.6 + .68 * i
            beam(m, at(x - .3, H + .12, .92), at(x + .3, H + .98, .92), .05, bend=0)
        masonry(b.part("Stone", 4), at, -T - .14, T + .14, H, H + 2.1, .3, .6, .35, st, holes=((-.5, H, .5, H + 1.85),) if s == 0 else ())
    spired(b, "Tile", 5, 0, 0, 3.15 * 2 ** .5, H + 2.0, H + 3.95, 4, 8, ROMAN, .42, 8)
    m = b.part("Post", 6)
    door(m, front(T + .2), 0, .5, .95, 1.8)
    m = b.part("Post", 6)
    for i in range(3):
        m.box("stone", (0, .09 + .16 * i, T + 1.25 - .3 * i), (1.5, .18, .4), (0, 0, 0), .01)
    for s in (1, 2, 3):
        r = Matrix.Rotation(math.radians(90 * s), 3, "Y")
        opening(b.part("Metal", 6), lambda x, y, o, r=r: r @ V((x, y, T + .2 + o)), 0, 3.1, .36, .8, "black")
    return b


def d_watchtower():
    m = Model("d_watchtower")
    H = 5.4
    m.box("black", (0, H + .95, 2.02), (.96, 1.8, .03))
    m.tube("oakDark", [V((2.7, H + .15, 2.7)), V((3.55, H + 1.0, 3.55))], (.05, .04), 6)   # the signal torch
    turned(m, "iron", [(H + .9, .08), (H + 1.08, .2), (H + 1.1, .17)], 8, (3.55, 0, 3.55)).cone("flame", (3.55, H + 1.05, 3.55), .15, 0, .45, 6)
    logs(m, (-1.4, 0, 2.9), 4, 1.2, 0, .1)
    for i in range(3):
        m.cone("straw", (2.6, 0, .9 - .75 * i), .42, .02, .85, 8)
    m.box("oak", (1.25, .75, 2.35), (.05, 1.5, .05), (-14, 0, 8)).cone("iron", (1.15, 1.46, 2.17), .05, .001, .25, 4, (-14, 0, 8))
    m.solid("ochre", [[V((1.75, .5, 2.42)) + V((math.cos(t) * .38, math.sin(t) * .48, z - .1 * math.cos(t) ** 2)) for t in [math.tau * k / 10 for k in range(10)]] for z in (-.02, .03)], (0, 0, 1))
    m.ball("bronze", (1.75, .5, 2.42), (.2, .2, .14), 1)
    m.done()


# ---------------------------------------------------------------- the village below the castle, around AD 1050

def motte():
    """Castle of wood on a mound: palisade below, a stair, a tower on top (Bayeux Tapestry, Lütjenburg)."""
    b = Building("motte")
    M, top = 5.6, 3.0
    prof = [(-.05, M), (.9, 4.95), (1.95, 4.1), (top, 3.35)]
    for k, n in ((0, 12), (1, 10), (2, 8)):   # 0: the mound
        for i in range(n):
            a0, a1 = 90 + (i - .5) * 360 / n, 90 + (i + .5) * 360 / n
            m, steps = b.part("Clay", 0), 3
            for s in range(steps):
                q0, q1 = a0 + (a1 - a0) * s / steps, a0 + (a1 - a0) * (s + 1) / steps
                y0, r0, y1, r1 = *prof[k], *prof[k + 1]
                j = lambda q, y, r: ring(q, r + .1 * math.sin(q * .17 + y * 3), y)
                m.solid(own.choice(("turf", "turf", "turfDark")), [[j(q0, y0, r0), j(q1, y0, r0), j(q1, y1, r1), j(q0, y1, r1)], [ring(q0, r0 - 1.2, y0), ring(q1, r0 - 1.2, y0), ring(q1, r1 - 1.2, y1 - .06), ring(q0, r1 - 1.2, y1 - .06)]])
    b.part("Clay", 0).lathe("turfDark", [(1.9, 3.3), (top - .06, 3.35), (top, 3.28)], 20)
    for i in range(24):   # 1: palisade on the rim, open where the stair comes up
        a = 90 + i * 15
        if i == 0:
            continue
        if i % 2:
            m = b.part("Log", 1)
        for d in (-5, 0, 5):
            p, h = ring(a + d, 3.12), own.uniform(1.0, 1.25)
            m.trunk("oakDark" if own.random() < .7 else "oak_oakDark", ((p.x, top - .5, p.z, .14), (p.x, top + h, p.z, .125)), 6, own.uniform(0, 1))
            m.trunk("cut", ((p.x, top + h, p.z, .125), (p.x, top + h + .25, p.z, .015)), 6)
    T, F, H = 1.55, top + .1, 4.3   # 2: the tower, its half size, floor and height of the wall
    for x in (-T, T):
        for z in (-T, T):
            beam(b.part("Post", 2), (x, top - .3, z), (x, F + H + 3.0, z), .3)
    for s in range(4):
        r = Matrix.Rotation(math.radians(90 * s), 3, "Y")
        at = lambda x, y, o, r=r: r @ V((x, y, T + o))
        for y in (F + .15, F + H * .5, F + H):
            beam(b.part("Post", 2), at(-T - .25, y, .05), at(T + .25, y, .05), .22)
        m = b.part("Post", 2)
        for d in (-1, 1):
            beam(m, at(d * T, F + H * .5, .1), at(d * .1, F + H, .1), .13)
        for x0, x1 in ((-T, 0), (0, T)):   # 3: boards
            boards(b.part("Post", 3), at, lambda x: F + H, x0, x1, F + .1, .28)
        m = b.part("Post", 4)   # 4: gallery
        for d in (.22, .5, .78):
            beam(m, at(-T - d, F + H + .16, d), at(T + d, F + H + .16, d), .27, .09, "oak", .006)
        for x in (-T, 0, T):
            beam(m, at(x, F + H - .7, .05), at(x, F + H + .05, .75), .12, bend=0)
        boards(b.part("Post", 4), lambda x, y, o, r=r: r @ V((x, y, T + .85 + o)), lambda x: F + H + 1.15, -T - .85, T + .85, F + H + .1, .3)
    for x in (-T - .8, T + .8):
        for z in (-T - .8, T + .8):
            beam(b.part("Post", 4), (x, F + H + .1, z), (x, F + H + 2.25, z), .17)
    spired(b, "Post", 5, 0, 0, 2.8 * 2 ** .5, F + H + 2.2, F + H + 4.3, 4, 9, SHINGLE, .32, 6)
    door(b.part("Post", 6), front(T + .1), 0, F + .1, .95, 1.8)
    n = 11
    for i in range(n):   # stair up the mound
        m = b.part("Post", 6) if i % 2 == 0 else m
        t = (i + .5) / n
        beam(m, (-.85, (top + .1) * t + .05, 7.0 - 3.9 * t), (.85, (top + .1) * t + .05, 7.0 - 3.9 * t), .4, .1, "oak", .006, (0, 0, 1))
    for s in (-1, 1):
        beam(b.part("Post", 6), (s * .8, -.05, 7.1), (s * .8, top, 3.0), .2)
        m = b.part("Post", 6)
        for t in (0, .33, .66, 1):
            beam(m, (s * .92, top * t, 7.0 - 3.9 * t), (s * .92, top * t + .95, 7.0 - 3.9 * t), .1)
        beam(m, (s * .92, .95, 7.05), (s * .92, top + .95, 3.05), .09)
    return b


def d_motte():
    m = Model("d_motte")
    top, F, H, T = 3.0, 3.1, 4.3, 1.55
    m.trunk("oak", ((0, F + H + 4.1, 0, .06), (0, F + H + 6.2, 0, .04)), 6)
    m.card("red_banner", V((.75, F + H + 6.1, 0)), V((0, -.8, 0)), V((1.5, 0, 0)), V((0, .4, 1)))
    for s in (-1, 1):
        m.card("red_banner", V((s * 1.05, F + 3.6, T + .3)), V((0, -1.7, 0)), V((.6, 0, 0)), V((0, .4, 1)))
        m.box("oak", (s * 1.05, F + 3.6, T + .27), (.75, .06, .06))
        m.trunk("oakDark", ((s * 1.4, 0, 7.2, .07), (s * 1.4, 1.5, 7.2, .055)), 6)
        turned(m, "iron", [(1.45, .08), (1.6, .2), (1.62, .17)], 8, (s * 1.4, 0, 7.2)).cone("flame", (s * 1.4, 1.58, 7.2), .14, 0, .4, 6)
    logs(m, (-2.2, top, .3), 4, 1.0, 0, .09)
    barrel(m, (2.2, top, 1.2), UP, .8, .28)
    for i in range(30):   # grass and flowers on the slope
        a, k = own.uniform(0, 360), own.uniform(0, 1)
        if abs((a - 90 + 180) % 360 - 180) < 16:
            continue
        p = ring(a, 5.45 - 2.2 * k, .1 + 2.75 * k)
        m.card(own.choice(("white_bloom", "wheat_bloom", "leafLight_blade")), p, UP * .4, ring(a + 90, .4), UP)
    m.done()


def church():
    """First church of the village: posts and upright boards, a steep shingle roof, a small ridge turret."""
    b = Building("church")
    X, Z0, Z1, H, R = 2.3, -3.4, 3.4, 2.9, 6.6
    c, cz = 1.45, -5.6   # the choir: half width, back wall
    for a, e in (((-X, Z1), (X, Z1)), ((-X, 0), (-X, Z1)), ((X, 0), (X, Z1)), ((-X, Z0), (-X, 0)), ((X, Z0), (X, 0)), ((-X, Z0), (X, Z0)), ((-c, cz), (c, cz)), ((-c, cz), (-c, Z0)), ((c, cz), (c, Z0))):
        fieldstones(b.part("Stone", 0), a, e, 0, .4, .4)
    for x in (-X, X):   # 1: frame
        for z in (Z0, -1.13, 1.13, Z1):
            beam(b.part("Post", 1), (x, .4, z), (x, H + .1, z), .26)
        for z0, z1 in ((Z0 - .3, 0), (0, Z1 + .35)):
            beam(b.part("Post", 1), (x, H + .1, z0), (x, H + .1, z1), .2)
    for x in (-c, c):
        beam(b.part("Post", 1), (x, .4, cz), (x, 2.4, cz), .22)
        beam(b.part("Post", 1), (x, 2.42, cz - .25), (x, 2.42, Z0), .17)
    for z in (Z0, 0, Z1):
        m = b.part("Post", 1)
        beam(m, (-X - .1, H, z), (X + .1, H, z), .2)
        for s in (-1, 1):
            beam(m, (s * (X + .3), H - .25, z), (s * -.05, R - .1, z), .15, bend=0)
    ridgebeam(b, "Post", 1, (0, R - .1, Z0 - .4), (0, R - .1, Z1 + .5), .2)
    under = lambda x: H + .02 + (R - H - .2) * (1 - abs(x) / X)
    for s in (-1, 1):   # 2: boards
        for z0, z1 in ((Z0, -1.13), (-1.13, 1.13), (1.13, Z1)):
            boards(b.part("Post", 2), side(s * X, s), lambda z: H + .05, z0, z1, .38, .3)
        for x0, x1 in ((-X, 0), (0, X)):
            boards(b.part("Post", 2), front(s * Z1, s), under, x0, x1, .38, .3)
        boards(b.part("Post", 2), side(s * c, s), lambda z: 2.4, cz, Z0, .38, .3)
    boards(b.part("Post", 2), front(cz, -1), lambda x: 2.4 + 1.9 * (1 - abs(x) / c), -c, c, .38, .3)
    for s in (-1, 1):   # 3: shingles
        tiled(b, "Post", 3, slope(s, X + .65, H - .75, R + .06, sag=.22), Z0 - .45, Z1 + .55, .32, 13, 4, 3, colors=SHINGLE)
        tiled(b, "Post", 3, slope(s, c + .5, 1.95, 4.45), cz - .4, Z0 - .02, .32, 8, 1, 2, colors=SHINGLE)
    verge(b, "Post", 3, X + .7, H - .72, R + .06, Z1 + .62, sag=.22)
    # 4: ridge turret with the bell
    q, ty = .62, R - .75
    for x in (-q, q):
        beam(b.part("Post", 4), (x, ty, 1.7 - q), (x, ty + 2.2, 1.7 - q), .15)
        beam(b.part("Post", 4), (x, ty, 1.7 + q), (x, ty + 2.2, 1.7 + q), .15)
    m = b.part("Post", 4)
    for s in range(4):
        r = Matrix.Rotation(math.radians(90 * s), 3, "Y")
        at = lambda x, y, o, r=r: V((0, 0, 1.7)) + r @ V((x, y, q + o))
        boards(m, at, lambda x: ty + 1.15, -q, q, ty + .1, .25)
        beam(m, at(-q - .1, ty + 1.2, .04), at(q + .1, ty + 1.2, .04), .13)
        beam(m, at(-q - .1, ty + 2.2, .04), at(q + .1, ty + 2.2, .04), .13)
    spired(b, "Post", 4, 0, 1.7, 1.35, ty + 2.2, ty + 4.6, 4, 9, SHINGLE, .28, 2)
    m = b.part("Metal", 5)
    turned(m, "bronze", [(ty + 1.45, .27), (ty + 1.52, .24), (ty + 1.75, .16), (ty + 1.95, .12), (ty + 2.0, .03)], 10, (0, 0, 1.7))
    m.box("iron", (0, ty + 5.0, 1.7), (.06, 1.0, .06)).box("iron", (0, ty + 5.15, 1.7), (.5, .06, .06))
    m = b.part("Post", 5)
    at = front(Z1 + .06)
    door(m, at, 0, .4, 1.15, 2.05)
    for s in (-1, 1):   # carved snakes on the door posts
        m.tube("cut", [V((s * (.75 + .06 * (-1) ** i), .6 + .24 * i, Z1 + .26)) for i in range(8)], (.035,) * 8, 5)
    for s in (-1, 1):
        for z in (-2.2, 0, 2.2):
            opening(b.part("Post", 5), side(s * (X + .08), s), z, 1.55, .34, .85, frame="oak")
    opening(b.part("Post", 5), front(Z1 + .08), 0, 3.6, .5, 1.0, frame="oak")
    m = b.part("Stone", 5)
    m.box("stone", (0, .1, Z1 + .75), (2.0, .2, 1.0), (0, 1, 0), .02).box("stoneDark", (0, .27, Z1 + .5), (1.6, .18, .5), (0, -1, 0), .015)
    return b


def d_church():
    m = Model("d_church")
    own.seed("d_church")
    for x, z, h in ((-3.4, 2.6, .8), (-3.7, 1.0, .65), (-3.3, -.8, .75), (3.5, -1.6, .7), (3.8, .2, .6)):   # old graves
        m.box("stone", (x, h / 2 - .05, z), (.5, h, .13), (own.uniform(-6, 6), own.uniform(-15, 15), own.uniform(-5, 5)), .015).box("turfDark", (x, .03, z + .65), (.6, .14, 1.1), (0, 0, 0), .03)
    m.trunk("oak", ((1.9, 0, 4.7, .09), (1.9, 1.7, 4.7, .08)), 6).box("oak", (1.9, 1.35, 4.7), (.8, .13, .12))
    lantern(m, (-.95, 2.75, 3.85), .15)
    m.tube("iron", [V((-.95, 2.75, 3.4)), V((-.95, 2.75, 3.9))], (.025, .02), 5)
    for i in range(12):
        m.ball("stone" if i % 3 else "stoneDark", ((-.4 if i % 2 else .4) + own.uniform(-.12, .12), 0, 4.95 + .34 * (i // 2)), (.68, .11, .36), 1, .02)
    ivy(m, (2.42, .3, 2.5), UP, (0, 0, 1), (1, 0, 0), 2.2, 1.2, 26)
    m.done()


def pithouse():
    """Weaving hut sunk into the ground: a roof of reed that almost touches the grass."""
    b = Building("pithouse")
    X, Z, R, W = 1.5, 1.9, 2.75, .8
    for a, e in (((-X, -Z), (-X, Z)), ((X, -Z), (X, Z)), ((-X, -Z), (X, -Z)), ((-X, Z), (-.5, Z)), ((.5, Z), (X, Z))):   # 0: rim of the pit
        m = b.part("Clay", 0)
        a, e = V((a[0], 0, a[1])), V((e[0], 0, e[1]))
        n = max(1, round((e - a).length / .8))
        for i in range(n):
            p = a.lerp(e, (i + .5) / n)
            m.ball(own.choice(("turf", "clay", "turfDark")), (p.x, .06, p.z), (1.0, .5, .9), 2, .03)
    for z in (-Z, Z):   # 1
        beam(b.part("Post", 1), (0 if z < 0 else -.52, 0, z), (0 if z < 0 else -.52, R - .1 if z < 0 else 1.7, z), .19)
    beam(b.part("Post", 1), (.52, 0, Z), (.52, 1.7, Z), .19)
    m = b.part("Post", 1)
    beam(m, (-.75, 1.75, Z), (.75, 1.75, Z), .17)
    beam(m, (0, 1.8, Z), (0, R - .1, Z), .15)
    ridgebeam(b, "Post", 1, (0, R - .08, -Z - .4), (0, R - .08, Z + .5), .17, 1)
    for s in (-1, 1):
        m = b.part("Post", 1)
        for z in (-Z, 0, Z):
            beam(m, (s * (X + .35), .12, z), (s * -.08, R - .02, z), .12, bend=0)
    under = lambda x: .3 + (R - .5) * (1 - abs(x) / (X + .25))
    fields = [(outline(-X, 0, .05, under, 4), front(-Z, -1)), (outline(0, X, .05, under, 4), front(-Z, -1)), (outline(-X, -.52, .05, under, 4), front(Z)), (outline(.52, X, .05, under, 4), front(Z)), (outline(-.52, .52, 1.75, under, 4), front(Z))]
    for shape, at in fields:
        woven(b.part("Rods", 2), shape, at)
    for shape, at in fields:
        plate(b.part("Daub", 3), "daub", shape, at, .15)
    for s in (-1, 1):
        reeded(b, "Thatch", 4, slope(s, X + .7, .12, R + .06), -Z - .5, Z + .7, 3, 3, .2, 2)
    return b


def d_pithouse():
    m = Model("d_pithouse")
    m.box("black", (0, .85, Z := 1.84), (1.0, 1.7, .04))
    for x in (1.95, 3.15):   # a loom outside, with weights of clay
        m.trunk("oak", ((x, 0, 2.6, .05), (x, 1.75, 2.35, .04)), 6)
    m.tube("oak", [V((1.8, 1.68, 2.38)), V((3.3, 1.68, 2.38))], (.045, .04), 6)
    m.solid("ochre_linen", [[V((2.1, y, z)), V((3.0, y, z)), V((3.0, y, z + .02)), V((2.1, y, z + .02))] for y, z in ((1.64, 2.42), (1.0, 2.52))], UP)
    for i in range(10):
        x = 2.13 + .094 * i
        m.tube("linen_plain", [V((x, 1.0, 2.53)), V((x, .38, 2.62))], (.008, .008), 3)
        if i % 2:
            m.cone("clay", (x, .24, 2.62), .07, .05, .15, 6)
    turned(m, "hide_straw", [(0, .2), (.18, .29), (.34, .31), (.36, .27)], 10, (-1.3, 0, 2.75))
    for i, c in enumerate(("linen", "ochre", "linen", "wheat")):
        m.ball(c, (-1.4 + .14 * (i % 2), .37 + .02 * i, 2.68 + .13 * (i // 2)), (.19, .17, .19), 1)
    m.done()


# ---------------------------------------------------------------- the free town, around AD 1500

def townhall():
    """Town hall after Michelstadt: open hall of oak posts, a timber-framed storey, a steep roof, two oriels with spires."""
    b = Building("townhall")
    X, Z0, Z1, F, H, R = 3.3, -4.3, 3.6, 2.75, 5.35, 10.4
    for i in range(6):   # 0: floor of slabs and feet
        m = b.part("Stone", 0)
        for k in range(4):
            m.box(own.choice(("stone", "marble_stone", "stone")), (-2.75 + 1.83 * k, .06, Z0 + .66 + 1.32 * i), (1.8, .16, 1.28), (0, own.uniform(-.5, .5), 0), .01)
    for a, e in (((-X, Z0), (0, Z0)), ((0, Z0), (X, Z0)), ((-X, Z0), (-X, -1.7)), ((X, Z0), (X, -1.7))):   # the back of the hall is stone
        masonry(b.part("Stone", 0), (side(a[0], 1 if a[0] > 0 else -1) if a[0] == e[0] else front(Z0, -1)), min(a[0], e[0]) if a[0] != e[0] else a[1], max(a[0], e[0]) if a[0] != e[0] else e[1], .1, F - .1, .35, .55, .3)
    posts = [(-X, Z1), (-1.15, Z1), (1.15, Z1), (X, Z1), (-X, .95), (X, .95), (-X, -1.7), (X, -1.7)]
    for x, z in posts:   # 1: the posts of oak
        m = b.part("Post", 1)
        turned(m, "stoneDark", [(.1, .32), (.3, .29), (.38, .22)], 8, (x, 0, z))
        turned(m, "oak", [(.36, .19), (.6, .21), (.72, .16), (1.9, .16), (2.0, .21), (2.16, .21), (2.2, .16), (F, .17)], 8, (x, 0, z))
    for a, e in (((-X - .1, F, Z1), (0, F, Z1)), ((0, F, Z1), (X + .1, F, Z1)), ((-X, F, Z0), (-X, F, -.3)), ((-X, F, -.3), (-X, F, Z1 + .1)), ((X, F, Z0), (X, F, -.3)), ((X, F, -.3), (X, F, Z1 + .1)), ((-X, F, Z0), (X, F, Z0))):
        beam(b.part("Post", 1), a, e, .32)
    for z in (-1.7, .95):
        beam(b.part("Post", 1), (-X, F, z), (X, F, z), .26)
    m = b.part("Post", 1)   # curved braces
    for x, z in posts[:4]:
        for s in (-1, 1):
            if abs(x + s * .7) < X:
                beam(m, (x, F - .75, z), (x + s * .7, F - .12, z), .13, .15, "oak", .01)
    m = b.part("Post", 1)
    for x in (-X, X):
        for z, s in ((Z1, -1), (.95, 1), (.95, -1), (-1.7, 1)):
            beam(m, (x, F - .75, z), (x, F - .12, z + s * .7), .13, .15, "oak", .01)
    storey(b, -X - .15, X + .15, Z0, Z1 + .15, F + .1, H, 4, 5, (2, 3, 4), .19)
    m = b.part("Post", 2)
    for x in (-X, -1.15, 1.15, X):
        console(m, (x, F + .05, Z1 + .05), (0, 0, 1), .18)
    under = lambda x: H + (R - H - .25) * (1 - abs(x) / (X + .15))
    for z, d in ((Z1 + .05, 1), (Z0 + .1, -1)):   # tall gables in two steps
        at = front(z, d)
        gable(b, at, -X - .1, X + .1, H, under, (2, 3, 4), .17, 5)
        m = b.part("Post", 2)
        for y in (H + 1.15, H + 3.55):
            w = (X + .15) * (1 - (y - H + .3) / (R - H - .25))
            beam(m, at(-w, y, .03), at(w, y, .03), .15, None, "oak", .006)
        for s in (-1, 1):
            beam(m, at(s * 1.9, H + .15, .03), at(s * 1.2, H + 1.1, .03), .12, None, "oak", .01)
            beam(m, at(s * .15, H + 2.6, .03), at(s * .75, H + 3.5, .03), .1, None, "oak", .01)
    inside = lambda p: p.z > Z1 - .35 and abs(p.x) > X - .75 and p.y < H + 1.9   # no tiles within the oriels
    for s in (-1, 1):   # 5: roof of tiles
        tiled(b, "Tile", 5, slope(s, X + .5, H - .29, R, sag=.12), Z0 - .3, Z1 + .5, .36, 19, 4, 4, inside)
    ridgetiles(b, 5, (0, R + .03, Z0 - .35), (0, R + .03, Z1 + .55))
    verge(b, "Post", 5, X + .54, H - .27, R, Z1 + .58, sag=.12)
    for s in (-1, 1):   # 6: the two oriels
        cx, cz, q = s * (X - .1), Z1 + .35, .78
        m = b.part("Post", 6)
        m.solid("oak", [[V((cx + x * k, y, cz + z * k)) for x, z in ((-q, -q), (q, -q), (q, q), (-q, q))] for y, k in ((F - .55, .15), (F - .1, .75), (F + .2, 1.0))], UP)
        for f in range(4):
            r = Matrix.Rotation(math.radians(90 * f), 3, "Y")
            at = lambda x, y, o, r=r: V((cx, 0, cz)) + r @ V((x, y, q + o))
            if f == 2:
                continue
            m = b.part("Post", 6)
            for x in (-q + .06, q - .06):
                beam(m, at(x, F + .2, -.04), at(x, H + .9, -.04), .16)
            for y in (F + .25, F + 1.15, H - .15, H + .85):
                beam(m, at(-q, y, .02), at(q, y, .02), .13)
            if f != 2 - s:   # the eaves run along the outer side
                window(m, lambda x, y, o, at=at: at(x, F + 1.95 + y * .95, o), .85, 1.25)
            m = b.part("Daub", 6)
            plate(m, "white_plaster", [(-q, F + .25), (q, F + .25), (q, H + .85), (-q, H + .85)], at, .1, -.08)
        m.box("oak", (cx, H + .93, cz), (1.92, .08, 1.92))   # else the roof tiles show through under the spire
        spired(b, "Tile", 7, cx, cz, 1.42, H + .85, H + 4.6, 4, 13, ("slate", "slateDark", "slateLight"), .27, 4)
        m = b.part("Metal", 7)
        m.cone("bronze", (cx, H + 4.45, cz), .05, .03, .55, 6).ball("bronze", (cx, H + 4.75, cz), (.18, .18, .18), 1)
        m.solid("bronze", [[V((cx + x, y, cz + o)) for x, y in ((0, H + 4.98), (.34, H + 5.06), (0, H + 5.16))] for o in (-.012, .012)])
    for z in (-2.9, -1.1, .8):   # windows of the council room
        for s in (-1, 1):
            shutters(b.part("Post", 8), side(s * (X + .17), s), z + .18, 4.4, .62, .85)
    for x, y in ((-.95, 4.35), (.95, 4.35), (0, H + 1.85)):
        shutters(b.part("Post", 8), front(Z1 + .18), x, y, .6, .85)
    m = b.part("Metal", 8)   # clock
    at = front(Z1 + .2)
    plate(m, "white_plain", [(.62 * math.cos(math.tau * i / 16), H + 3.0 + .62 * math.sin(math.tau * i / 16)) for i in range(16)], at, .06, .06)
    for i in range(12):
        t = math.tau * i / 12
        plate(m, "bronze", [(.52 * math.cos(t) + x, H + 3.0 + .52 * math.sin(t) + y) for x, y in ((-.035, -.035), (.035, -.035), (.035, .035), (-.035, .035))], at, .03, .1)
    beam(m, at(0, H + 3.0, .13), at(.2, H + 3.25, .13), .05, .03, "iron", 0)
    beam(m, at(0, H + 3.0, .13), at(-.1, H + 3.44, .13), .04, .03, "iron", 0)
    door(b.part("Post", 8), front(-1.72 - 2.4), 0, .12, 1.2, 2.1)
    return b


def d_townhall():
    m = Model("d_townhall")
    for x in (-1.15, 1.15):
        lantern(m, (x, 2.6, 2.6), .35)
    for z in (-2.6, -.6, 1.4):   # benches and a table for the scales
        for s in (-1, 1):
            m.box("oak", (s * 2.75, .5, z), (.42, .08, 1.5)).box("oakDark_wood", (s * 2.75, .3, z - .55), (.34, .36, .1)).box("oakDark_wood", (s * 2.75, .3, z + .55), (.34, .36, .1))
    m.box("oak", (0, .95, -.6), (1.7, .09, .8))
    for x in (-.7, .7):
        for z in (-.9, -.3):
            m.cone("oakDark", (x, .12, z), .06, .05, .8, 6)
    m.cone("bronze", (0, 1.0, -.6), .12, .03, .1, 8).tube("bronze", [V((0, 1.05, -.6)), V((0, 1.65, -.6))], (.025, .02), 6).tube("bronze", [V((-.4, 1.6, -.6)), V((.4, 1.64, -.6))], (.02, .02), 5)
    for s in (-1, 1):
        m.cone("bronze", (s * .4, 1.2, -.6), .04, .17, .06, 9).tube("iron", [V((s * .4, 1.25, -.6)), V((s * .4, 1.61, -.6))], (.008, .008), 3)
    for x, z, h in ((2.0, -3.3, .3), (1.5, -3.5, .3), (1.8, -3.4, .75)):
        m.ball("linen", (x, h + .1, z), (.52, .55, .46), 1, .03)
    for s in (-1, 1):
        m.card("red_banner", V((s * 1.9, 5.15, 4.05)), V((0, -1.9, 0)), V((.62, 0, 0)), V((0, .4, 1)))
    planter(m, (-1.2, 3.32, 4.12), (1.2, 3.32, 4.12), ("red_bloom", "white_bloom"), 10)
    m.done()


SAILS = V((0, 6.0, 2.2))   # the axle of the wings of the post mill, Plans.Sails


def postmill():
    """Windmill whose whole house turns on one post."""
    b = Building("postmill")
    for a in (45, 135, 225, 315):   # 0: feet of stone
        p = ring(a, 2.6)
        m = b.part("Stone", 0)
        brick(m, lambda y: (p.x, p.z, .38, .38), 0, .6, .2, ("stone", "stoneDark", "brickDark_stone"))
    for a in (45, 135):   # 1: the cross, the post and its braces
        beam(b.part("Post", 1), ring(a, 2.95, .74), ring(a + 180, 2.95, .74), .3)
    b.part("Post", 1).trunk("oak", ((0, .85, 0, .36), (0, 3.4, 0, .3)), 10)
    for a in (45, 135, 225, 315):
        beam(b.part("Post", 1), ring(a, 2.4, .85), ring(a, .2, 2.75), .24)
    X, Z, F, H, R = 1.6, 1.85, 3.0, 6.1, 7.9   # 2: the house
    for s in (-1, 1):
        beam(b.part("Post", 2), (s * .5, F - .1, -Z - .3), (s * .5, F - .1, Z + .1), .26)
        beam(b.part("Post", 2), (-X, F + .1, s * Z), (X, F + .1, s * Z), .22)
        for z in (-Z, Z):
            beam(b.part("Post", 2), (s * X, F, z), (s * X, H, z), .2)
        beam(b.part("Post", 2), (s * X, H, -Z - .2), (s * X, H, Z + .2), .18)
    m = b.part("Post", 2)
    for i in range(6):
        beam(m, (-X, F + .12, -Z + .31 + .62 * i), (X, F + .12, -Z + .31 + .62 * i), .6, .08, "oak", .006, (0, 0, 1))
    under = lambda x: H + (R - H - .1) * math.sqrt(max(0, 1 - (abs(x) / (X + .1)) ** 1.7))
    for s in (-1, 1):   # 3: boards, with laths over the joints
        for y0, y1 in ((F + .1, (F + H) / 2), ((F + H) / 2, H)):
            boards(b.part("Post", 3), side(s * X, s), lambda z: y1, -Z, Z, y0, .27)
        for x0, x1 in ((-X, 0), (0, X)):
            boards(b.part("Post", 3), front(s * Z, s), under, x0, x1, F + .1, .27)
    for s in (-1, 1):   # 4: the bent roof
        surf = lambda u, v, s=s: V((s * (X + .3) * (1 - v), H - .22 + (R + .2 - H) * (1 - max(0, 1 - v) ** 1.9), u))
        tiled(b, "Post", 4, surf, -Z - .3, Z + .3, .3, 8, 2, 2, colors=SHINGLE)
    ridgebeam(b, "Post", 4, (0, R + .02, -Z - .35), (0, R + .02, Z + .35), .16, 1)
    m = b.part("Post", 5)   # 5: tail pole and stair at the back
    beam(m, (0, F + .2, -Z), (0, .7, -Z - 3.1), .2)
    for s in (-1, 1):
        beam(b.part("Post", 5), (s * .48, F + .1, -Z - .25), (s * .48, .0, -Z - 2.6), .13, .2)
    m = b.part("Post", 5)
    for i in range(9):
        t = (i + .5) / 9
        beam(m, (-.45, (F + .1) * (1 - t), -Z - .25 - 2.35 * t), (.45, (F + .1) * (1 - t), -Z - .25 - 2.35 * t), .24, .06, "oak", 0, (0, 0, 1))
    m = b.part("Post", 5)
    boards(m, front(-Z - .06, -1), lambda x: F + 1.95, -.45, .45, F + .15, .3, colors=("oakDark_wood",))
    # 6: the axle and the four wings, all around SAILS
    m = b.part("Post", 6)
    beam(m, SAILS - V((0, 0, 1.2)), SAILS + V((0, 0, .35)), .3, bend=0)
    m.ball("iron", tuple(SAILS + V((0, 0, .3))), (.42, .42, .3), 1)
    for k in range(4):
        r = Matrix.Rotation(math.radians(45 + 90 * k), 3, "Z")
        at = lambda x, y, o, r=r: SAILS + r @ V((x, y, .12 + o))
        m = b.part("Post", 6)
        beam(m, at(0, 0, 0), at(0, 4.6, 0), .15, None, "oak", .01)
        for x in (.78, .4):
            beam(m, at(x, .9, .02), at(x, 4.5, .02), .055, None, "oak", .008)
        for i in range(10):
            beam(m, at(-.12, .9 + .4 * i, .02), at(.8, .9 + .4 * i, .02), .05, None, "oak", 0)
        m = b.part("Rods", 6)
        plate(m, "linen", [(.05, 1.0), (.74, 1.0), (.74, 4.42), (.05, 4.42)], lambda x, y, o, at=at: at(x, y, o), .02, .08)
    return b


def d_postmill():
    m = Model("d_postmill")
    for x, z, h in ((2.1, .4, .3), (2.35, -.15, .3), (2.2, .15, .72), (-2.2, .3, .3)):
        m.ball("linen", (x, h, z), (.52, .56, .46), 1, .03).cone("linen", (x, h + .24, z), .07, .12, .1, 6)
    m.cone("stone", (-2.45, .0, -.6), .62, .6, .22, 12, (0, 0, 12)).cone("black", (-2.5, .22, -.6), .12, .12, .012, 8, (0, 0, 12))
    for x in (-.8, .8):
        window(m, lambda a, y, o: V((x + a, 4.4 + y, 1.93 + o)), .4, .5)
    m.ball("straw", (2.4, .1, -1.3), (1.0, .5, .9), 1, .04)
    m.done()


def stonechurch():
    """Parish church of cut stone with a tower, pointed windows and buttresses."""
    b = Building("stonechurch")
    st = ("stone", "marble_stone", "stone", "brick_stone")
    X, Z0, Z1, H, R = 2.9, -5.2, 3.2, 4.6, 8.4
    T, tz, TH = 1.75, 4.95, 9.2   # tower: half size, middle, height
    for a, e in [((s * X, z), (s * X, z + 2.8)) for s in (-1, 1) for z in (Z0, Z0 + 2.8, Z0 + 5.6)] + [((-X, Z1), (-T, Z1)), ((T, Z1), (X, Z1))]:
        fieldstones(b.part("Stone", 0), a, e, 0, .5, .75, .6)
    for a, e in (((-T, tz + T), (T, tz + T)), ((-T, tz - T), (-T, tz + T)), ((T, tz - T), (T, tz + T))):
        fieldstones(b.part("Stone", 0), a, e, 0, .5, .7, .6)
    apse = [ring(q, X) + V((0, 0, Z0)) for q in (180, 225, 270, 315, 360)]
    for p, q in zip(apse, apse[1:]):
        fieldstones(b.part("Stone", 0), (p.x, p.z), (q.x, q.z), 0, .5, .7, .6)
    for y0, y1 in ((.5, 2.5), (2.5, H)):   # 1: walls
        for s in (-1, 1):
            for z in (Z0, Z0 + 2.8, Z0 + 5.6):
                masonry(b.part("Stone", 1), side(s * X, s), z, z + 2.8 + (.15 if z > 0 else 0), y0, y1, .4, .7, .34, st)
        for p, q in zip(apse, apse[1:]):
            d = (q - p).normalized()
            o = V((d.z, 0, -d.x))
            o = o if o.dot((p + q) / 2 - V((0, 0, Z0))) > 0 else -o
            masonry(b.part("Stone", 1), lambda x, y, k, p=p, d=d, o=o: p + d * x + UP * y + o * k, -.08, (q - p).length + .08, y0, y1, .4, .65, .34, st)
    over = lambda x: H + (R - H) * (1 - abs(x) / (X + .1)) - .12
    for x0, x1 in ((-X - .15, 0), (0, X + .15)):
        masonry(b.part("Stone", 1), front(Z1), x0, x1, .5, H, .4, .7, .34, st)
        masonry(b.part("Stone", 1), front(Z1), x0, x1, H, R, .4, .6, .34, st, top=over)
        masonry(b.part("Stone", 1), front(Z0, -1), x0, x1, H, R, .3, .6, .34, st, top=over)
    walls = [(front(tz + T), 0), (side(-T, -1), tz), (side(T, 1), tz)]
    levels = ((.5, 2.4), (2.4, 4.4), (4.4, 6.4), (6.4, TH))
    for y0, y1 in levels:   # 2: the tower
        for at, mid in walls + ([(front(tz - T, -1), 0)] if y0 > 4 else []):
            masonry(b.part("Stone", 2), at, mid - T - .17, mid + T + .17, y0, y1, .4, .7, .35, st)
        m = b.part("Stone", 2)
        for at, mid in walls:
            beam(m, at(mid - T - .28, y1, .16), at(mid + T + .28, y1, .16), .2, None, "marble_stone", 0)
    m = b.part("Stone", 2)
    for at, mid in walls + [(front(tz - T, -1), 0)]:
        merlons(m, at, mid - T - .15, mid + T + .15, TH + .05, .38, .42, ("marble_stone", "stone"), .3)
    for s in (-1, 1):   # buttresses
        for z in (Z0, Z0 + 2.8, Z0 + 5.6):
            m = b.part("Stone", 3)
            for y0, y1, d in ((0, 1.6, .85), (1.6, 3.6, .55)):
                n = round((y1 - y0) / .4)
                for i in range(n):
                    m.box(own.choice(st), (s * (X + .2 + d / 2), y0 + (y1 - y0) * (i + .5) / n, z + (.25 if z == Z0 else 0)), (d, (y1 - y0) / n - .012, .5), (0, own.uniform(-.8, .8), 0))
                m.solid("slate", [[V((s * (X + .2), y1 + .38, z + o + (.25 if z == Z0 else 0))), V((s * (X + .2 + d + .06), y1, z + o + (.25 if z == Z0 else 0))), V((s * (X + .2), y1, z + o + (.25 if z == Z0 else 0)))] for o in (-.29, .29)])
    for s in (-1, 1):   # 4: roof of slate
        surf = slope(s, X + .5, H - .3, R + .05)
        tiled(b, "Stone", 4, surf, Z0, Z1 + .12, .36, 14, 4, 3, colors=SLATE)
    spired(b, "Stone", 4, 0, Z0, X + .5, H - .3, R + .02, 8, 11, SLATE, .36, 3, range(2, 6), 0)
    ridgetiles(b, 4, (0, R + .05, Z0), (0, R + .05, tz - T), .15, SLATE, "Stone")
    spired(b, "Stone", 5, 0, tz, 2.05, TH + .1, TH + 6.6, 8, 18, SLATE, .3, 6)   # 5: the spire
    m = b.part("Metal", 5)
    m.ball("bronze", (0, TH + 6.65, tz), (.34, .34, .34), 1).box("bronze", (0, TH + 7.25, tz), (.07, 1.1, .07)).box("bronze", (0, TH + 7.4, tz), (.6, .07, .07))
    for s in (-1, 1):   # 6: windows and the portal
        for z in (Z0 + 1.45, Z0 + 4.2):
            opening(b.part("Metal", 6), side(s * (X + .22), s), z, 1.5, .85, 2.3, pointed=True, bars=2)
    for i in (1, 2):
        p, q = apse[i], apse[i + 1]
        d = (q - p).normalized()
        o = V((d.z, 0, -d.x))
        o = o if o.z < 0 else -o
        opening(b.part("Metal", 6), lambda x, y, k, c=(p + q) / 2, d=d, o=o: c + d * x + UP * y + o * (k + .22), 0, 1.5, .7, 2.3, pointed=True, bars=1)
    for at, mid in walls + [(front(tz - T, -1), 0)]:
        opening(b.part("Metal", 6), lambda x, y, o, at=at: at(x, y, o + .22), mid, 7.0, .9, 1.7, "black", pointed=True, bars=0)
    m = b.part("Stone", 6)
    at = front(tz + T + .2)
    for k in range(3):
        inner, outer = arch(1.5 + .3 * k, 2.75 + .15 * k, 6, True), arch(1.8 + .3 * k, 2.9 + .15 * k, 6, True)
        for (a, c), (e, d) in zip(zip(inner[1:], outer[1:]), zip(inner[2:] + inner[:1], outer[2:] + outer[:1])):
            if max(abs(a[0] - e[0]), abs(a[1] - e[1])) > .01:
                plate(m, "marble_stone", [(x, .25 + y) for x, y in (a, c, d, e)], at, .12, .06 + .1 * k)
    m = b.part("Post", 6)
    shape = arch(1.5, 2.75, 6, True)
    plate(m, "oakDark_wood", [(x, .25 + y) for x, y in shape], at, .08, .04)
    for x in (-.55, -.3, .3, .55):
        beam(m, at(x, .3, .1), at(x, 1.9, .1), .07, .03, "oak", 0)
    beam(m, at(0, .3, .1), at(0, 2.9, .1), .06, .05, "iron", 0)
    for y in (.8, 1.8):
        beam(m, at(-.7, y, .12), at(.7, y, .12), .09, .03, "iron", 0)
    m = b.part("Metal", 6)   # round window over the portal
    c = 5.35
    plate(m, "glass", [(.6 * math.cos(math.tau * i / 14), c + .6 * math.sin(math.tau * i / 14)) for i in range(14)], at, .05, .03)
    for i in range(14):
        t0, t1 = math.tau * i / 14, math.tau * (i + 1) / 14
        plate(m, "marble_stone", [(k * math.cos(t), c + k * math.sin(t)) for k, t in ((.58, t0), (.8, t0), (.8, t1), (.58, t1))], at, .14, .06)
    for i in range(6):
        t = math.tau * i / 6
        beam(m, at(.1 * math.cos(t), c + .1 * math.sin(t), .07), at(.58 * math.cos(t), c + .58 * math.sin(t), .07), .06, .05, "marble_stone", 0)
    m = b.part("Stone", 6)
    for i in range(2):
        m.box("stone", (0, .07 + .13 * i, tz + T + .95 - .35 * i), (2.9 - .4 * i, .15, .75), (0, 0, 0), .01)
    return b


def d_stonechurch():
    m = Model("d_stonechurch")
    own.seed("d_stonechurch")
    for x, z, h in ((-4.6, 1.5, .85), (-4.9, -.4, .7), (-4.5, -2.2, .9), (4.7, -1.2, .8), (4.9, -3.0, .7)):
        m.box("stone", (x, h / 2 - .05, z), (.55, h, .15), (own.uniform(-5, 5), own.uniform(-12, 12), own.uniform(-5, 5)), .012).ball("stone", (x, h - .08, z), (.55, .42, .15), 1).box("turfDark", (x, .03, z + .7), (.65, .14, 1.2), (0, 0, 0), .03)
    turned(m, "bronze", [(7.35, .5), (7.45, .46), (7.85, .3), (8.3, .22), (8.4, .05)], 12, (0, 0, 4.95))
    ivy(m, (3.15, .4, -1.0), UP, (0, 0, 1), (1, 0, 0), 3.4, 1.3, 38)
    ivy(m, (-3.15, .4, 2.2), UP, (0, 0, 1), (-1, 0, 0), 2.6, 1.2, 28)
    for s in (-1, 1):
        m.trunk("iron", ((s * 1.75, 0, 7.6, .05), (s * 1.75, 2.1, 7.6, .04)), 6)
        lantern(m, (s * 1.75, 2.5, 7.6), .1)
    m.done()


def printing():
    """House of a printer: workshop of stone below, two storeys of timber frame that jut out over the street."""
    b = Building("printing")
    X, Z0, Z1, F, S, H, R = 2.4, -2.9, 2.5, 2.7, 5.0, 5.0, 8.3
    for y0, y1 in ((0, 1.4), (1.4, F)):   # 0: stone storey
        for s in (-1, 1):
            for x0, x1 in halves(-X, X):
                masonry(b.part("Stone", 0), front(Z1 if s > 0 else Z0, s), x0, x1, y0, y1, .36, .6, .3, ("stone", "marble_stone", "brick_stone"))
                masonry(b.part("Stone", 0), side(s * X, s), (Z0 + Z1) / 2 + x0 * 1.125, (Z0 + Z1) / 2 + x1 * 1.125, y0, y1, .36, .6, .3, ("stone", "marble_stone", "brick_stone"))
    J = .38
    storey(b, -X - .15, X + .15, Z0 - .1, Z1 + J, F, S, 4, 4, (1, 2, 3), .19)
    m = b.part("Post", 1)
    for x in (-2.2, -.75, .75, 2.2):
        console(m, (x, F + .02, Z1 + .14), (0, 0, 1), .17)
    under = lambda x: S + (R - S - .22) * (1 - abs(x) / (X + .15))
    for z, d in ((Z1 + J - .1, 1), (Z0, -1)):
        at = front(z, d)
        gable(b, at, -X - .1, X + .1, S, under, (1, 2, 3), .17, 3)
    for s in (-1, 1):   # 4: roof
        tiled(b, "Tile", 4, slope(s, X + .6, S - .42, R, sag=.1), Z0 - .4, Z1 + J + .4, .37, 13, 3, 3)
    ridgetiles(b, 4, (0, R + .03, Z0 - .42), (0, R + .03, Z1 + J + .42))
    verge(b, "Post", 4, X + .65, S - .4, R, Z1 + J + .46, sag=.1)
    # 5: door, the wide window of the workshop, sign, windows above, chimney
    door(b.part("Post", 5), front(Z1 + .2), -1.35, .06, 1.0, 2.05)
    m = b.part("Post", 5)
    at = front(Z1 + .2)
    for i in range(3):
        window(m, lambda a, y, o, i=i: at(.35 + .72 * i + a, 1.65 + y, o), .62, 1.15)
    beam(m, at(-.1, 1.0, .14), at(2.2, 1.0, .14), .36, .09, "oak", .004, (0, 0, 1))
    m = b.part("Post", 5)
    for i in range(6):
        beam(m, at(-.0 + .42 * i, 2.42, .08), at(-.0 + .42 * i, 2.18, .75), .4, .05, "oak", 0, (1, 0, 0))
    for x in (-1.2, 0, 1.2):
        shutters(b.part("Post", 5), front(Z1 + J + .04), x, 4.05, .52, .85, "ochre")
    shutters(b.part("Post", 5), front(Z1 + J + .04), 0, S + 1.05, .55, .75, "ochre")
    for s in (-1, 1):
        shutters(b.part("Post", 5), side(s * (X + .18), s), -.6, 4.05, .55, .85, "ochre")
    for y0, y1 in ((S + .6, 7.4), (7.4, 9.3)):
        brick(b.part("Stone", 5), lambda y: (1.35, -1.6, .36, .36), y0, y1, .2, ("brickRed", "brickRed", "brickDark", "tileDark_stone"))
    m = b.part("Metal", 5)   # the sign, an open book
    m.tube("iron", [V((-2.35, 2.95, Z1 + .3)), V((-2.35, 3.0, Z1 + 1.5))], (.035, .025), 6)
    for s in (-1, 1):
        m.solid("bronze", [[V((-2.35 + o, 2.3 + y, Z1 + 1.0 + z)) for z, y in ((0, 0), (s * .42, .07), (s * .42, .52), (0, .45))] for o in (-.03, .03)])
        m.solid("white_plain", [[V((-2.35 + o, 2.34 + y, Z1 + 1.0 + z)) for z, y in ((s * .03, 0), (s * .37, .06), (s * .37, .44), (s * .03, .38))] for o in (-.045, .045)])
        m.tube("iron", [V((-2.35, 2.98, Z1 + 1.0 + s * .25)), V((-2.35, 2.75, Z1 + 1.0 + s * .25))], (.012, .012), 4)
    return b


def d_printing():
    m = Model("d_printing")
    own.seed("d_printing")
    m.box("oak", (1.3, .82, 3.45), (1.9, .08, .7))   # a table with prints, more hang on a line
    for x in (.5, 2.1):
        for z in (3.2, 3.7):
            m.cone("oakDark", (x, 0, z), .05, .045, .8, 6)
    for i in range(4):
        x = .6 + .45 * i
        for k in range(3 if i % 2 else 5):
            m.box("white_plain", (x, .87 + .02 * k, 3.45), (.34, .016, .46), (0, own.uniform(-8, 8), 0))
        for k in range(5):
            m.box("black", (x, .885 + .02 * (2 if i % 2 else 4), 3.3 + .07 * k), (.24, .004, .022))
    for x in (3.3, 3.3):
        for z in (-1.8, 1.4):
            m.trunk("oakDark", ((3.5, 0, z, .055), (3.5, 1.9, z, .045)), 6)
        break
    m.tube("linen_plain", [V((3.5, 1.8, -1.8)), V((3.5, 1.68, -.2)), V((3.5, 1.8, 1.4))], (.012, .012, .012), 4)
    for i in range(7):
        z = -1.45 + .42 * i
        y = 1.69 + .1 * (abs(z + .2) / 1.6) ** 2
        m.box("white_plain", (3.5, y - .24, z), (.012, .46, .33), (0, 0, own.uniform(-6, 6)))
        for k in range(5):
            m.box("black", (3.51, y - .1 - .07 * k, z), (.012, .018, .23), (0, 0, 0))
    barrel(m, (-2.95, 0, 1.6), UP, .85, .32)
    logs(m, (-3.0, 0, -.6), 4, 1.2, 1, .09)
    lantern(m, (-.62, 2.55, 3.05), .15)
    planter(m, (-1.5, 2.98, 3.12), (1.5, 2.98, 3.12), ("red_bloom", "white_bloom"), 9)
    m.done()


def fountain():
    """Market fountain: a basin with eight sides, a column and a knight on it."""
    b = Building("fountain")
    for y, r, n in ((0, 2.35, 8), (.17, 1.95, 8)):   # 0: two steps
        for i in range(n):
            a0, a1 = 22.5 + i * 45, 22.5 + (i + 1) * 45
            if i % 2 == 0:
                m = b.part("Stone", 0)
            m.solid(own.choice(("stone", "marble_stone")), [[ring(a0 + .3, r, y + h), ring(a1 - .3, r, y + h), ring(a1 - .3, .9, y + h), ring(a0 + .3, .9, y + h)] for h in (0, .17)])
    for i in range(8):   # 1: the basin
        a0, a1 = 22.5 + i * 45, 22.5 + (i + 1) * 45
        m = b.part("Stone", 1)
        m.solid("marble_stone" if i % 2 else "marble", [[ring(a0, r, y), ring(a1, r, y), ring(a1, r - .2, y), ring(a0, r - .2, y)] for y, r in ((.34, 1.5), (1.0, 1.55))])
        m.solid("marble", [[ring(a0, r, y), ring(a1, r, y), ring(a1, r2, y), ring(a0, r2, y)] for y, r, r2 in ((1.0, 1.66, 1.28), (1.12, 1.66, 1.28))])
        a = (a0 + a1) / 2   # a shield on every side
        q = Matrix.Rotation(math.radians(90 - a), 3, "Y")
        at = lambda x, y, o: q @ V((x, y, 1.41 + o))
        plate(m, ("ochre", "bronze", "slate")[i % 3], [(-.17, .88), (.17, .88), (.17, .66), (0, .46), (-.17, .66)], at, .05, .02)
    m = b.part("Stone", 2)   # 2: the column
    turned(m, "marble", [(.3, .42), (.9, .4), (1.05, .3), (1.2, .22), (2.3, .19), (2.4, .28), (2.5, .28)], 8, (0, 0, 0))
    m = b.part("Stone", 2)
    turned(m, "marble", [(2.5, .3), (2.62, .42), (2.78, .44), (2.8, .36)], 8, (0, 0, 0))
    m = b.part("Metal", 3)   # 3: spouts and the knight
    for i in range(4):
        d = ring(45 + 90 * i, 1)
        m.tube("bronze", [d * .18 + UP * 1.75, d * .5 + UP * 1.82, d * .62 + UP * 1.72], (.05, .045, .04), 6)
        m.ball("bronze", tuple(d * .24 + UP * 1.76), (.24, .26, .24), 1)
    m = b.part("Metal", 3)
    for s in (-1, 1):
        m.tube("iron", [V((s * .12, 2.78, .02)), V((s * .11, 3.1, .04)), V((s * .08, 3.45, 0))], (.075, .07, .1), 6)
    turned(m, "iron", [(3.38, .18), (3.55, .16), (3.85, .23), (4.0, .16), (4.05, .07)], 8, (0, 0, 0))
    m.ball("iron", (0, 4.18, 0), (.24, .3, .26), 1).box("black", (0, 4.2, .12), (.17, .03, .03)).cone("red", (0, 4.3, -.02), .04, .01, .22, 5, (-15, 0, 0))
    m.tube("iron", [V((.2, 3.92, 0)), V((.4, 3.72, .06)), V((.33, 3.62, .17))], (.07, .06, .05), 6).tube("oak", [V((.33, 2.76, .18)), V((.33, 4.75, .18))], (.022, .02), 5).cone("bronze", (.33, 4.72, .18), .04, .001, .24, 4)
    m.tube("iron", [V((-.2, 3.92, 0)), V((-.38, 3.65, .06)), V((-.3, 3.45, .2))], (.07, .06, .05), 6)
    plate(m, "red", [(-.52, 3.55), (-.14, 3.55), (-.14, 3.2), (-.33, 2.92), (-.52, 3.2)], front(.28), .05)
    plate(m, "white_plain", [(-.37, 3.5), (-.29, 3.5), (-.29, 3.0), (-.37, 3.0)], front(.31), .015)
    return b


def d_fountain():
    m = Model("d_fountain")
    m.solid("water", [[ring(22.5 + 45 * i, 1.3, y) for i in range(8)] for y in (.5, .9)])
    for i in range(4):
        d = ring(45 + 90 * i, 1)
        m.tube("water", [d * .62 + UP * 1.71, d * .74 + UP * 1.5, d * .8 + UP * .9], (.03, .032, .045), 5)
    turned(m, "oak", [(0, .17), (.36, .23)], 9, (1.95, .34, .4)).cone("water", (1.95, .66, .4), .2, .2, .012, 9)
    for a, c in ((200, "white_bloom"), (300, "red_bloom")):
        p = ring(a, 2.0)
        turned(m, "tile_clay", [(0, .16), (.3, .24), (.34, .22)], 8, (p.x, .17, p.z))
        for k in range(3):
            m.card(c, p + V((.06 * k - .06, .45, 0)), V((0, .5, 0)), ring(60 * k, .45), UP)
    m.done()


def loose():
    """Goods, workplace and find spot of the metal chain."""
    own.seed("ore")
    mm.rnd.seed("ore")
    m = Model("i_ore").ball("ore_stone", (0, 0, 0), (.4, .28, .33), 1, .025).ball("stoneDark", (-.09, .08, -.06), (.24, .2, .22), 1, .015)
    m.ball("bronze", (.12, .1, .06), (.1, .08, .1), 1).ball("bronze", (.02, .02, .15), (.09, .1, .06), 1)
    m.done()
    m = Model("i_metal")   # three cast bars
    for x, y, t in ((-.1, 0, 4), (.11, 0, -5), (0, .085, 12)):
        r = Matrix.Rotation(math.radians(t), 3, "Y")
        m.solid("bronze", [[V((x, y, 0)) + r @ V((u * k, v, z)) for u, v in ((-.085, 0), (.085, 0), (.055, .08), (-.055, .08))] for z, k in ((-.24, .85), (-.2, 1), (.2, 1), (.24, .85))], (0, 0, 1))
    m.done()
    m = Model("s_smelt")   # clay furnace with a glowing mouth, bellows behind it, charcoal, a bench for the bars
    turned(m, "clay_daub", [(0, .62), (.35, .66), (.9, .5), (1.45, .36), (1.6, .4)], 11, (-.55, 0, 0))
    m.cone("black", (-.55, 1.585, 0), .3, .3, .02, 9).cone("ember", (-.55, 1.6, 0), .2, .14, .03, 8)
    m.ball("black", (-.55, .24, .5), (.44, .52, .34), 2)
    for i in range(6):
        m.ball("ember" if i % 2 else "flame", (-.72 + .07 * i, .1, .62 + .03 * (i % 3)), (.11, .09, .1), 1)
    for i in range(7):
        t = math.pi * i / 6
        m.ball("stone" if i % 2 else "stoneDark", (-.55 + .3 * math.cos(t), .1 + .4 * math.sin(t), .62), (.2, .18, .22), 1, 0, (0, 0, i * 30))
    m.tube("clay", [V((-1.55, .22, -.35)), V((-1.05, .2, -.15))], (.05, .07), 7)   # nozzle
    m.solid("hide", [[V((-1.62 - .8 * k, y, -.38 - .3 * k + z * w)) for y, z in ((.12, -.05), (.12, .05), (.16 + .4 * k, .05), (.16 + .4 * k, -.05))] for k, w in ((0, 1), (.3, 3), (1, 5))])
    m.solid("oak", [[V((-1.6 - .85 * k, .2 + .44 * k + o, -.38 - .32 * k + z)) for z in (-.08 - .22 * k, .08 + .22 * k)] + [V((-1.6 - .85 * k, .24 + .44 * k + o, -.38 - .32 * k + z)) for z in (.08 + .22 * k, -.08 - .22 * k)] for k, o in ((0, 0), (1, 0))])
    for i in range(16):   # charcoal
        a, r = i * 2.4, .13 * math.sqrt(i)
        m.ball("black" if i % 3 else "stoneDark", (-1.1 + r * math.cos(a), .06 + .16 * (i < 6), 1.05 + r * math.sin(a)), (.19, .14, .16), 1, .01, (0, i * 50, 0))
    m.box("cut", (1.0, .5, 0), (1.15, .1, .62), (0, 0, 0))
    for x in (.55, 1.45):
        m.trunk("oakDark", ((x, 0, 0, .13), (x, .46, 0, .12)), 7)
    m.ball("stoneDark", (.75, .22, -.95), (.62, .46, .5), 1, .02).cone("oak", (.98, .47, -.95), .022, .025, .42, 6, (90, 40, 0)).ball("stone", (.72, .5, -1.1), (.18, .13, .14), 1)
    m.done()
    m = Model("lode")   # a vein of ore in broken rock
    lie = []
    for i in range(9):
        a, r, s = i * 2.4, .34 * math.sqrt(i), own.uniform(.55, 1)
        lie.append((r * math.cos(a), -.09 + .16 * (i < 3), r * math.sin(a), s))
        m.ball(("ore_stone", "stoneDark", "ore_stone", "stone")[i % 4], (r * math.cos(a), -.09 + .16 * (i < 3), r * math.sin(a)), (.85 * s, .68 * s, .7 * s), 1, .05, (own.uniform(-20, 20), own.uniform(0, 180), 0))
    for i in range(7):
        a, (x, y, z, s) = i * 2.4 + 1, lie[i]   # each lump sits half in a stone
        m.ball("bronze", (x + .16 * s * math.cos(a), y + .22 * s, z + .13 * s * math.sin(a)), (.18, .14, .17), 1)
    m.done()


ALL = (pile, jetty, smokehouse, stall, foundry, barrow, loghouse, smithy, store, mudwall, striphouse, villa, bath, watchtower, motte, church, pithouse, townhall, postmill, stonechurch, printing, fountain)
DETAILS = (d_pile, d_smokehouse, d_stall, d_foundry, d_barrow, d_loghouse, d_smithy, d_store, d_striphouse, d_villa, d_bath, d_watchtower, d_motte, d_church, d_pithouse, d_townhall, d_postmill, d_stonechurch, d_printing, d_fountain, loose)
