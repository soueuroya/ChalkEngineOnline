"""Everything that makes one biome differ from the next, the station between them, and the carts it sells."""
import numpy as np
from chalk import *
from props import (BERRIES, BUSH_BOX, D, L, ROCK_BOX, TAU, TREE_BOX, TREE_LIMBS, berry, facet, ingot, leaf_at, sway, union_limbs, wheel)

GREY = np.array([0.74, 0.76, 0.75])


# ------------------------------------------------------------------ trees

PINE_BOX = (-1.45, -0.08, 1.45, 4.75)


def pine(t, stage, snow=False, seed=61):
    """Tiers of drooping boughs. The first log takes the lowest tier with it."""
    c = Canvas(*PINE_BOX, seed=seed)
    trunk = [(-0.15, 0.0), (-0.10, 1.95), (0.10, 1.95), (0.16, 0.0)]
    c.fill(trunk).shade([(0.03, 0.02), (0.15, 0.02), (0.09, 1.9), (0.02, 1.9)], 0.45, angle=84)
    c.line([trunk[0], trunk[1]], L).line([trunk[2], trunk[3]], L)
    if stage:  # axe notch
        c.fill([(-0.24, 0.50), (-0.02, 0.60), (-0.24, 0.72)]).line([(-0.14, 0.50), (-0.01, 0.60), (-0.13, 0.71)], D * 1.3, taper=0)
    tiers = [(0.72, 1.18, 1.35), (1.55, 1.00, 1.25), (2.36, 0.78, 1.15), (3.12, 0.55, 1.20)][1 if stage else 0:]
    for k, (base, half, rise) in enumerate(tiers):
        def at(points):
            return sway(np.array(points, float), t, k * 0.8, 0.8)
        teeth = []
        n = 6
        for i in range(n + 1):  # ragged lower edge
            u = -1 + 2 * i / n
            teeth.append((u * half, base + 0.16 * (1 - abs(u)) - 0.05))
            if i < n:
                teeth.append(((u + 1 / n) * half, base + 0.24 * (1 - abs(u + 1 / n)) + 0.07))
        left = curve([(-half, base - 0.05), (-half * 0.50, base + rise * 0.36), (0, base + rise)])
        right = curve([(0, base + rise), (half * 0.50, base + rise * 0.36), (half, base - 0.05)])
        shape = at(np.vstack([left, right[1:], np.array(teeth[::-1][1:-1])]))
        c.fill(shape)
        c.shade(at([(0.08 * half, base + 0.2), (half * 0.86, base + 0.02), (half * 0.44, base + rise * 0.4), (0.03, base + rise * 0.85)]), 0.42, angle=62)
        c.line(shape, L, closed=True)
        for u in (-0.42, -0.05):
            c.line(at([(u * half, base + rise * 0.30), (u * half * 1.25 - 0.02, base + rise * 0.14)]), D, strength=0.7)
        if snow:
            cap = np.vstack([curve([(-half * 0.47, base + rise * 0.40), (-half * 0.22, base + rise * 0.72), (0, base + rise)]),
                             curve([(0, base + rise), (half * 0.22, base + rise * 0.72), (half * 0.47, base + rise * 0.40)])[1:],
                             curve([(half * 0.47, base + rise * 0.40), (half * 0.28, base + rise * 0.33), (half * 0.10, base + rise * 0.47), (-half * 0.10, base + rise * 0.34),
                                    (-half * 0.28, base + rise * 0.46), (-half * 0.47, base + rise * 0.40)])[1:]])
            c.fill(at(cap)).shade(at(cap), 0.95, angle=20).line(at(cap), L * 0.85, closed=True)
    return c.image()


DRY = [0, 1, 3, 4, 7, 9]


def dry_tree(t, seed=62):
    """A short bleached trunk, good for a single log."""
    c = Canvas(-1.3, -0.08, 1.4, 3.3, seed=seed)
    limbs = [(sway(curve([(x * 0.82, y * 0.70) for x, y in points], steps=8), t, i, 0.35), [r * 0.72 for r in radii])
             for i, (points, radii) in enumerate(TREE_LIMBS) if i in DRY]
    X, Y, field = union_limbs(c, limbs, 0.05)
    c.silhouette(field, L, mask=smoothstep(0.0, 0.03, Y))
    for line in ([(-0.06, 0.15), (-0.04, 0.55), (-0.07, 0.95)], [(0.06, 0.35), (0.03, 0.8), (0.06, 1.2)]):
        c.line(sway(curve(line), t, 0, 0.35), D, strength=0.75, taper=0.8)
    c.line(ellipse(0.0, 1.02, 0.05, 0.075), D * 1.2, closed=True)
    c.shade([(0.14, 0.02), (0.12, 0.8), (0.04, 0.8), (0.06, 0.02)], 0.4, angle=84)
    return c.image()


WILLOW_BOX = (-2.0, -0.08, 2.0, 4.5)


def willow(t, stage, seed=63):
    """Swamp willow: knotted roots and hanging strands."""
    c = Canvas(*WILLOW_BOX, seed=seed)
    limbs = [([(0.05, -0.2), (0.0, 0.6), (0.12, 1.4), (0.02, 2.3)], [0.46, 0.27, 0.23, 0.22]),
             ([(-0.1, 0.35), (-0.45, 0.10), (-0.85, -0.05)], [0.17, 0.11, 0.05]), ([(0.15, 0.35), (0.5, 0.12), (0.95, -0.05)], [0.17, 0.11, 0.05]),
             ([(0.0, 2.1), (-0.5, 2.9), (-1.05, 3.25)], [0.18, 0.12, 0.06]), ([(0.05, 2.1), (0.5, 2.95), (1.1, 3.2)], [0.18, 0.12, 0.06]),
             ([(0.02, 2.2), (0.0, 3.0), (0.1, 3.7)], [0.17, 0.11, 0.05])]
    X, Y, field = union_limbs(c, [(sway(curve(p, steps=8), t, i * 0.7, 0.7), r) for i, (p, r) in enumerate(limbs)], 0.10)
    if stage:
        field = np.maximum(field, -(sd_limb(X, Y, np.array([(-0.42, 0.98), (-0.20, 0.92)]), [0.17, 0.03])))
    c.silhouette(field, L * 1.05, mask=smoothstep(0.0, 0.03, Y))
    c.shade([(0.28, 0.05), (0.2, 0.7), (0.28, 1.4), (0.2, 2.1), (0.08, 2.1), (0.14, 1.4), (0.05, 0.7), (0.1, 0.05)], 0.42, angle=84)
    for line in ([(-0.10, 0.3), (-0.08, 0.8), (0.0, 1.3)], [(0.08, 0.5), (0.06, 1.0), (0.12, 1.6)]):
        c.line(sway(curve(line), t, 0, 0.7), D, strength=0.75, taper=0.8)
    roots = [(-1.45, 2.95), (-1.15, 3.38), (-0.78, 3.70), (-0.38, 3.92), (0.02, 4.02), (0.42, 3.94), (0.80, 3.72), (1.18, 3.36), (1.46, 2.92)]
    crown = sway(np.vstack([curve([(-1.5, 2.8), *roots, (1.5, 2.78)]), curve([(1.5, 2.78), (0.9, 2.95), (0.3, 2.78), (-0.3, 2.95), (-0.9, 2.76), (-1.5, 2.8)])[1:]]), t, 0, 0.8)
    c.fill(crown).shade(crown, 0.26, angle=70, fade=((0.6, 2.8), (-0.3, 3.8))).line(crown, L, closed=True)
    rng = np.random.default_rng(64)
    for k, x in enumerate(np.linspace(-1.44, 1.44, 13)):
        if stage and k % 3 == 1:
            continue
        length = rng.uniform(0.75, 1.5) * (1.1 - 0.35 * np.cos(x))
        drift = 0.13 * np.sin(TAU * t + x * 1.6) + 0.05 * np.sin(2 * TAU * t + k)
        strand = curve([(x, 2.86), (x + drift * 0.3, 2.86 - length * 0.5), (x + drift, 2.86 - length)])
        c.line(strand, D * 1.3, strength=0.9, taper=0.6)
        for u in (0.35, 0.6, 0.85):
            p = strand[int(u * (len(strand) - 1))]
            c.line([p, p + (0.07 * (1 if k % 2 else -1), -0.08)], D, strength=0.8)
    return c.image()


# ------------------------------------------------------------------ plants to forage

CACTUS_BOX = (-1.0, -0.08, 1.0, 2.25)


def cactus(push, wobble, fruits, seed=65):
    c = Canvas(*CACTUS_BOX, seed=seed)
    lean = lambda p: np.array([(x + push * 0.12 * y + 0.012 * wobble * y, y) for x, y in p])
    limbs = [(lean([(0, -0.2), (0, 0.9), (0.02, 1.72)]), [0.23, 0.25, 0.20]),
             (lean(curve([(-0.1, 0.72), (-0.50, 0.72), (-0.60, 0.92), (-0.60, 1.32)], steps=6)), [0.13, 0.145, 0.14, 0.125]),
             (lean(curve([(0.1, 0.98), (0.44, 0.98), (0.55, 1.15), (0.55, 1.45)], steps=6)), [0.12, 0.13, 0.13, 0.11])]
    X, Y, field = union_limbs(c, limbs, 0.04)
    c.silhouette(field, L, mask=smoothstep(0.0, 0.03, Y))
    c.shade(lean([(0.08, 0.02), (0.23, 0.02), (0.25, 0.9), (0.19, 1.7), (0.08, 1.75)]), 0.42, angle=82)
    for x in (-0.09, 0.05):
        c.line(lean([(x, 0.08), (x, 0.9), (x * 0.8 + 0.01, 1.76)]), D, strength=0.65, taper=0.5)
    c.line(lean([(-0.60, 0.88), (-0.60, 1.36)]), D, strength=0.6).line(lean([(0.55, 1.12), (0.55, 1.48)]), D, strength=0.6)
    for k, (x, y) in enumerate([(-0.24, 0.35), (0.25, 0.55), (-0.23, 1.15), (0.21, 1.42), (-0.75, 1.1), (0.68, 1.3), (-0.02, 0.62), (-0.02, 1.25)]):
        for a in (55, 90, 125):
            u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))]) * 0.055
            p = lean([(x, y)])[0]
            c.line([p, p + u], D * 0.8, strength=0.85, taper=0.2)
    for k, (x, y) in enumerate([(-0.61, 1.47), (0.03, 1.95)][:fruits]):
        fruit(c, lean([(x, y)])[0], 0.115)
    return c.image()


def fruit(c, at, r):
    """Prickly pear: egg shaped with a flat crown."""
    body = np.array(at) + curve([(-r * 0.55, r * 0.95), (-r * 0.95, 0.1 * r), (-r * 0.5, -r), (r * 0.5, -r), (r * 0.95, 0.1 * r), (r * 0.55, r * 0.95), (0, r * 1.02)], True)
    c.fill(body).shade(body, 0.75, RED, 38).line(body, 0.03 if r < 0.15 else 0.028, RED, closed=True)
    for dx, dy in ((-0.35, 0.2), (0.2, 0.35), (0.05, -0.35)):
        c.line([(at[0] + dx * r, at[1] + dy * r), (at[0] + dx * r, at[1] + dy * r + 0.012)], 0.02, taper=0)


MUSHROOM_BOX = (-0.95, -0.08, 0.95, 1.2)


def mushroom(c, x, h, r, tilt, colour=CHALK):
    t = lambda p: transform(p, tilt, 1, (x, 0))
    c.shape(t(np.vstack([curve([(-r * 0.24, -0.02), (-r * 0.17, h * 0.5), (-r * 0.2, h)]), curve([(r * 0.2, h), (r * 0.17, h * 0.5), (r * 0.26, -0.02)])])), L * 0.9)
    cap = t(np.vstack([curve([(-r, h * 0.93), (-r * 0.82, h + r * 0.45), (0, h + r * 0.82), (r * 0.82, h + r * 0.45), (r, h * 0.93)]),
                       curve([(r, h * 0.93), (0, h * 0.93 - r * 0.16), (-r, h * 0.93)])[1:]]))
    c.fill(cap).shade(cap, 0.55, colour, 40, fade=(t([(r, h)])[0], t([(-r * 0.4, h + r * 0.5)])[0])).line(cap, L, colour, closed=True)
    for dx, dy, s in ((-0.42, 0.30, 0.10), (0.10, 0.48, 0.12), (0.52, 0.22, 0.08)):
        c.line(t(ellipse(dx * r, h + dy * r, s * r, s * r * 0.8, n=12)), D, strength=0.9, closed=True)


def mushrooms(push, wobble, count, seed=66):
    c = Canvas(*MUSHROOM_BOX, seed=seed)
    log = rounded([(-0.85, 0.0), (0.80, 0.0), (0.80, 0.25), (-0.85, 0.28)], 0.10)
    if count > 1:
        mushroom(c, 0.33, 0.66, 0.31, -push * 16 - 7 + wobble, RED)
    mushroom(c, -0.28, 0.52, 0.27, -push * 14 + 6 - wobble, RED)
    c.shape(log, L).shade([(-0.8, 0.02), (0.78, 0.02), (0.78, 0.13), (-0.8, 0.13)], 0.45, angle=2)
    c.shape(ellipse(0.80, 0.125, 0.065, 0.125), L * 0.8).line(ellipse(0.80, 0.125, 0.03, 0.06), D, closed=True)
    c.line([(-0.6, 0.19), (-0.1, 0.18)], D, strength=0.7).line([(0.1, 0.11), (0.55, 0.12)], D, strength=0.6)
    for x, h in ((-0.72, 0.2), (-0.65, 0.27), (0.60, 0.22), (0.68, 0.30)):
        c.line(curve([(x, 0.0), (x + 0.01, h * 0.6), (x + 0.05 + push * 0.1, h)]), D, strength=0.8)
    return c.image()


# ------------------------------------------------------------------ rocks

def lump(c, x, y, s, tilt, colour, density):
    chunk = transform([(-0.10, -0.04), (-0.05, 0.065), (0.055, 0.07), (0.10, -0.01), (0.03, -0.075)], tilt, s, (x, y))
    c.fill(chunk).shade(chunk, density, colour, 40).line(chunk, 0.028, colour, closed=True)


ROCKS = dict(  # colour of what is inside, how dark it is, how many lumps
    Sandstone=(BLUE, 0.75, [(-0.22, 0.78, 1.0, 10), (0.18, 0.20, 0.9, -20)]),
    IronVein=(BLUE, 0.75, [(-0.26, 0.72, 1.5, 10), (0.12, 1.12, 1.1, 40), (0.16, 0.22, 1.35, -20), (-0.72, 0.18, 1.0, 5)]),
    CoalSeam=(GREY, 1.0, [(-0.26, 0.72, 1.6, 10), (0.14, 1.14, 1.2, 40), (0.18, 0.22, 1.5, -20), (-0.70, 0.18, 1.15, 5)]),
    IceRock=(BLUE, 0.7, [(-0.2, 0.62, 1.1, 10), (0.18, 0.18, 0.95, -20)]),
)


def boulder(kind, stage, seed=67):
    c = Canvas(*ROCK_BOX, seed=seed)
    colour, density, lumps = ROCKS[kind]
    if kind == "Sandstone":  # layered slabs
        slabs = [(0.0, 0.42, 0.98), (0.40, 0.80, 0.80), (0.78, 1.16, 0.60)][:1 if stage else 3]
        for k, (y0, y1, half) in enumerate(slabs):
            shift = (0.0, 0.07, -0.05)[k]
            slab = rounded([(-half + shift, y0), (half + shift, y0), (half - 0.06 + shift, y1), (-half + 0.09 + shift, y1)], 0.07)
            c.fill(slab).shade([(half * 0.25 + shift, y0 + 0.02), (half - 0.02 + shift, y0 + 0.02), (half - 0.08 + shift, y1 - 0.03), (half * 0.3 + shift, y1 - 0.03)], 0.5, angle=2)
            c.line([(-half + 0.14 + shift, (y0 + y1) / 2), (half * 0.35 + shift, (y0 + y1) / 2 + 0.02)], D, strength=0.6).line(slab, L, closed=True)
    elif kind == "IceRock":  # splinters of ice
        spikes = [(-0.62, 0.72, 0.34, -14), (0.60, 0.80, 0.34, 13)] + ([] if stage else [(-0.05, 1.45, 0.42, -2)])
        for x, h, w, tilt in spikes:
            t = lambda p: transform(p, -tilt, 1, (x, 0))
            c.fill(t([(-w, 0), (-w * 0.8, h * 0.62), (0, h), (w * 0.8, h * 0.7), (w, 0)]))
            c.shade(t([(0.08 * w, 0.01), (0.14 * w, h * 0.58), (0, h * 0.96), (w * 0.78, h * 0.68), (w * 0.96, 0.01)]), 0.5, BLUE, 60)
            c.line(t([(-w * 0.8, h * 0.62), (0.14 * w, h * 0.55), (w * 0.8, h * 0.7)]), D, strength=0.8).line(t([(0.14 * w, h * 0.55), (0.08 * w, 0.02)]), D, strength=0.8)
            c.line(t([(-w, 0), (-w * 0.8, h * 0.62), (0, h), (w * 0.8, h * 0.7), (w, 0)]), L)
        base = rounded([(-0.9, 0.0), (-0.72, 0.26), (-0.25, 0.36), (0.3, 0.34), (0.75, 0.24), (0.92, 0.0)], 0.05)
        c.shape(base, L).shade([(0.2, 0.01), (0.3, 0.32), (0.74, 0.22), (0.9, 0.01)], 0.6, angle=30)
    else:
        left = rounded([(-0.98, 0.0), (-0.95, 0.42), (-0.70, 0.66), (-0.36, 0.55), (-0.16, 0.28), (-0.14, 0.0)], 0.025)
        right = rounded([(-0.16, 0.0), (-0.08, 0.44), (0.26, 0.70), (0.70, 0.56), (0.98, 0.24), (1.0, 0.0)], 0.025)
        if not stage:
            top = rounded([(-0.66, 0.42), (-0.60, 1.02), (-0.30, 1.30), (0.06, 1.50), (0.42, 1.30), (0.60, 0.92), (0.58, 0.5), (0.2, 0.34), (-0.2, 0.30)], 0.02)
            facet(c, top, [[(-0.60, 1.02), (-0.08, 1.0), (0.24, 0.84), (0.60, 0.92)], [(-0.08, 1.0), (0.06, 1.50)], [(0.24, 0.84), (0.22, 0.4)]],
                  [(0.25, 0.82), (0.59, 0.90), (0.57, 0.52), (0.24, 0.38)], 0.66)
        facet(c, left, [[(-0.95, 0.42), (-0.60, 0.36), (-0.36, 0.55)]], [(-0.58, 0.34), (-0.37, 0.52), (-0.17, 0.28), (-0.15, 0.01), (-0.55, 0.01)], 0.5)
        facet(c, right, [[(-0.08, 0.44), (0.34, 0.40), (0.70, 0.56)]], [(0.36, 0.38), (0.70, 0.54), (0.96, 0.23), (0.98, 0.01), (0.41, 0.01)], 0.62)
    for x, y, s, tilt in lumps:
        if not stage or y < 0.3:
            lump(c, x, y, s, tilt, colour, density)
    if kind == "Sandstone":  # a glint of what might be inside
        lump(c, -0.52, 0.22, 0.65, 30, YELLOW, 0.75)
    return c.image()


# ------------------------------------------------------------------ little things on the ground, two per biome

DECOR_BOX = (-0.6, -0.08, 0.6, 0.72)


def decor(i, seed=72):
    c = Canvas(*DECOR_BOX, seed=seed + i)
    blades = lambda items, w=D * 1.3: [c.line(curve([(x, 0.02), (x + b * 0.4, h * 0.6), (x + b, h)]), w, strength=0.7, taper=0.6) for x, b, h in items]
    if i == 0:
        blades([(-0.2, -0.12, 0.24), (-0.12, -0.03, 0.34), (-0.05, 0.08, 0.28), (0.18, 0.05, 0.2), (0.24, 0.12, 0.16)])
    elif i == 1:  # fern
        for a, h in ((-0.3, 0.3), (0.02, 0.42), (0.32, 0.3)):
            stem = curve([(0, 0.02), (a * 0.5, h * 0.75), (a, h)])
            c.line(stem, D * 1.2, strength=0.75)
            for k in range(3, len(stem) - 1, 3):
                for s in (-1, 1):
                    c.line([stem[k], stem[k] + (s * 0.05, 0.035)], D, strength=0.65)
    elif i == 2:  # skull of a cow
        c.shape(curve([(-0.13, 0.27), (0.13, 0.27), (0.09, 0.12), (0.05, 0.02), (-0.05, 0.02), (-0.09, 0.12)], True), D * 1.5, strength=0.85)
        for s in (-1, 1):
            c.line(curve([(s * 0.12, 0.26), (s * 0.27, 0.29), (s * 0.31, 0.42)]), D * 1.5, strength=0.85, taper=0.5)
            c.line(ellipse(s * 0.055, 0.19, 0.022, 0.028, n=10), D * 1.2, closed=True)
    elif i == 3:  # ripples in the sand
        for y, a, b in ((0.05, -0.45, 0.2), (0.11, -0.2, 0.42), (0.17, -0.3, 0.05)):
            c.line(curve([(a, y), ((a + b) / 2, y + 0.03), (b, y)]), D * 1.2, strength=0.6, taper=0.6)
    elif i == 4:  # reeds
        blades([(-0.18, -0.05, 0.55), (-0.05, 0.03, 0.66), (0.10, 0.09, 0.50), (0.2, 0.16, 0.36)])
        c.shape(ellipse(-0.02, 0.56, 0.035, 0.09), D * 1.3).shape(ellipse(-0.225, 0.48, 0.03, 0.08), D * 1.3)
    elif i == 5:  # puddle
        c.line(ellipse(0, 0.06, 0.48, 0.055), D * 1.3, strength=0.75, closed=True).line([(-0.2, 0.07), (0.05, 0.075)], D, strength=0.6)
        blades([(0.42, 0.06, 0.24), (0.47, 0.11, 0.18)])
    elif i == 6:  # pebbles
        for x, r in ((-0.26, 0.10), (-0.02, 0.15), (0.24, 0.08)):
            stone = rounded([(x - r, 0.0), (x - r * 0.7, r * 0.9), (x + r * 0.3, r * 1.2), (x + r, r * 0.5), (x + r * 0.95, 0.0)], 0.02)
            c.shape(stone, D * 1.5, strength=0.8).shade([(x + r * 0.1, 0.01), (x + r * 0.3, r), (x + r * 0.9, r * 0.45), (x + r * 0.9, 0.01)], 0.45, angle=50)
    elif i == 7:
        blades([(-0.1, -0.10, 0.18), (-0.04, 0.02, 0.24), (0.03, 0.10, 0.17)])
        c.shape(rounded([(0.15, 0.0), (0.2, 0.1), (0.36, 0.12), (0.42, 0.0)], 0.02), D * 1.4, strength=0.8)
    elif i == 8:  # snow drift
        drift = np.vstack([curve([(-0.55, 0.0), (-0.3, 0.12), (0.0, 0.20), (0.3, 0.10), (0.55, 0.0)])])
        c.fill(drift).shade(drift, 0.5, angle=4, fade=((0.2, 0), (0, 0.2))).line(drift, D * 1.7, strength=0.9)
    else:  # icicle shards
        for x, h, b in ((-0.14, 0.26, -0.05), (0.0, 0.40, 0.02), (0.14, 0.22, 0.07)):
            c.shape([(x - 0.05, 0), (x + b, h), (x + 0.06, 0)], D * 1.4, BLUE, 0.8)
    return c.image()


# ------------------------------------------------------------------ station

HOUSE_BOX = (-3.4, -0.08, 3.4, 5.0)


def house(seed=74):
    c = Canvas(*HOUSE_BOX, seed=seed)
    c.shape(box(-2.3, 0.0, 2.3, 2.75, 0.02), L)
    c.shade([(-2.25, 2.7), (2.25, 2.7), (2.25, 2.35), (-2.25, 2.35)], 0.4, angle=0, fade=((0, 2.72), (0, 2.35)))
    for y in np.arange(0.35, 2.4, 0.33):
        for a, b in ((-2.24, -1.95), (1.92, 2.24)):
            c.line([(a, y), (b, y)], D, strength=0.45)
    gable = [(-1.0, 3.3), (0, 4.55), (1.0, 3.3)]
    c.shape(gable, L)
    roof = [(-3.1, 2.62), (-2.35, 3.5), (2.35, 3.5), (3.1, 2.62)]
    c.shape(roof + roof[:1], L * 1.1)
    for x in np.linspace(-2.6, 2.6, 14):
        c.line([(x * 0.88, 3.42), (x * 1.05, 2.72)], D, strength=0.4)
    c.shape(np.array(gable) * (1, 1), L).line([(-1.0, 3.3), (1.0, 3.3)], L)
    c.shape(ellipse(0, 3.78, 0.30), L * 0.9).line([(0, 3.78), (0, 3.98)], D * 1.6, taper=0).line([(0, 3.78), (0.14, 3.72)], D * 1.6, taper=0)
    for a in range(0, 360, 90):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        c.line([(0, 3.78) + u * 0.22, (0, 3.78) + u * 0.27], D, taper=0)
    c.shape(np.vstack([[(-0.45, 0.0), (0.45, 0.0)], curve([(0.45, 1.6), (0.32, 1.92), (0, 2.03), (-0.32, 1.92), (-0.45, 1.6)])]), L)
    c.line([(0, 0.02), (0, 2.0)], D * 1.2).line([(-0.10, 0.92), (-0.10, 1.04)], 0.035, taper=0)
    for x in (-1.45, 1.45):
        c.shape(box(x - 0.42, 0.95, x + 0.42, 1.95, 0.03), L * 0.9).line([(x, 0.97), (x, 1.93)], D * 1.2).line([(x - 0.4, 1.48), (x + 0.4, 1.48)], D * 1.2)
        glow = box(x - 0.37, 1.0, x + 0.37, 1.9, 0.01)
        c.shade(glow, 0.32, YELLOW, 50)
    for x in (-2.85, 2.85):  # posts under the eaves
        c.line([(x, 0.0), (x, 2.66)], L * 1.2, taper=0).line([(x, 2.2), (x * 0.86, 2.64)], D * 1.5)
    lamp = 2.85
    c.line([(lamp, 2.5), (lamp + 0.22, 2.5), (lamp + 0.22, 2.36)], D * 1.5, taper=0)
    c.shape(rounded([(lamp + 0.13, 2.10), (lamp + 0.31, 2.10), (lamp + 0.35, 2.36), (lamp + 0.09, 2.36)], 0.02), D * 1.6).shade(box(lamp + 0.14, 2.12, lamp + 0.30, 2.33, 0.01), 0.9, YELLOW)
    return c.image()


STALL_BOX = (-1.3, -0.08, 1.3, 2.9)


def stall(seed=75):
    """A counter with an awning; the keeper leans on it."""
    c = Canvas(*STALL_BOX, seed=seed)
    for x in (-1.0, 1.0):
        c.shape(box(x - 0.035, 0.0, x + 0.035, 2.3, 0.01), L * 0.8)
    # Keeper: head, shoulders and apron behind the counter.
    c.shape(curve([(-0.36, 0.8), (-0.32, 1.22), (-0.12, 1.40), (0.12, 1.40), (0.32, 1.22), (0.36, 0.8)]), L)
    c.shape(ellipse(0, 1.62, 0.20), L)
    c.shape(np.vstack([curve([(-0.21, 1.70), (-0.15, 1.85), (0.0, 1.88), (0.15, 1.85), (0.21, 1.70)]), [(0.36, 1.69), (0.21, 1.66)]]), L * 0.9)
    c.line(curve([(-0.09, 1.55), (-0.03, 1.525), (0.02, 1.55), (0.07, 1.525), (0.13, 1.55)]), D * 1.4)
    c.line([(-0.16, 1.38), (-0.13, 0.95)], D * 1.2).line([(0.16, 1.38), (0.13, 0.95)], D * 1.2)
    counter = box(-1.12, 0.0, 1.12, 0.86, 0.02)
    c.shape(counter, L).shape(box(-1.2, 0.84, 1.2, 0.97, 0.03), L)
    c.shade([(-1.08, 0.82), (1.08, 0.82), (1.08, 0.60), (-1.08, 0.60)], 0.45, angle=0, fade=((0, 0.84), (0, 0.58)))
    for x in (-0.56, 0.0, 0.56):
        c.line([(x, 0.04), (x, 0.80)], D, strength=0.55)
    # Scales and a pile of coins.
    c.line([(0.62, 0.97), (0.62, 1.36)], D * 1.6, taper=0).line([(0.40, 1.32), (0.84, 1.36)], D * 1.6, taper=0)
    for x, y in ((0.40, 1.32), (0.84, 1.36)):
        c.line([(x, y), (x - 0.08, y - 0.20)], D * 0.9).line([(x, y), (x + 0.08, y - 0.20)], D * 0.9)
        c.shape(curve([(x - 0.10, y - 0.20), (x, y - 0.26), (x + 0.10, y - 0.20)]), D * 1.4)
    for k in range(4):
        c.shape(ellipse(-0.70 + 0.012 * (k % 2), 1.00 + 0.045 * k, 0.095, 0.035), D * 1.5, YELLOW)
    # Striped awning with a scalloped edge.
    top, low = 2.62, 2.18
    n = 6
    for k in range(n):
        a, b = -1 + 2 * k / n, -1 + 2 * (k + 1) / n
        strip = np.vstack([[(a * 0.95, top), (b * 0.95, top)], curve([(b * 1.22, low), ((a + b) / 2 * 1.22, low - 0.14), (a * 1.22, low)])])
        c.fill(strip)
        if k % 2 == 0:
            c.shade(strip, 0.7, angle=80)
        c.line(np.vstack([strip, strip[:1]]), L * 0.9)
    return c.image()


STAND_BOX = (-0.85, -0.08, 0.85, 1.35)


def stand(seed=76):
    """A barrel that shows what is for sale; the goods are drawn on top by the game."""
    c = Canvas(*STAND_BOX, seed=seed)
    barrel = np.vstack([curve([(-0.34, 0.0), (-0.43, 0.42), (-0.34, 0.84)]), curve([(0.34, 0.84), (0.43, 0.42), (0.34, 0.0)])])
    c.fill(barrel).shade([(0.12, 0.02), (0.33, 0.02), (0.41, 0.42), (0.33, 0.8), (0.12, 0.8)], 0.5, angle=86).line(np.vstack([barrel, barrel[:1]]), L)
    for y, w in ((0.17, 0.385), (0.66, 0.39)):
        c.line(curve([(-w, y), (0, y - 0.03), (w, y)]), D * 1.8, taper=0)
    for x in (-0.13, 0.10):
        c.line(curve([(x, 0.04), (x * 1.2, 0.42), (x, 0.80)]), D, strength=0.6)
    c.shape(ellipse(0, 0.84, 0.34, 0.06), L * 0.9)
    c.shape(rounded([(-0.72, 0.0), (-0.45, 0.0), (-0.45, 0.30), (-0.72, 0.30)], 0.02), L * 0.8).line([(-0.70, 0.02), (-0.47, 0.28)], D, strength=0.7)
    return c.image()


EASEL_BOX = (-1.3, -0.08, 1.3, 2.35)


def easel(seed=77):
    """A drawing of a cart on a board: order here."""
    c = Canvas(*EASEL_BOX, seed=seed)
    c.line([(-0.72, 0.0), (-0.42, 0.9)], L * 1.1, taper=0).line([(0.72, 0.0), (0.42, 0.9)], L * 1.1, taper=0)
    c.shape(box(-1.15, 0.72, 1.15, 2.2, 0.05), L * 1.1).line(box(-1.06, 0.81, 1.06, 2.11, 0.03), D, strength=0.7, closed=True)
    c.shape(box(-1.0, 0.62, 1.0, 0.72, 0.02), L * 0.8)
    c.shape(transform(box(-0.09, -0.02, 0.09, 0.02, 0.01), 12, 1, (0.6, 0.76)), D * 1.3)
    return c.image()


FASTER_BOX = (-1.0, -0.6, 1.0, 0.6)


def faster_engine(seed=81):
    """The picture on the easel when the engine can be made faster: a driving wheel in a hurry."""
    c = Canvas(*FASTER_BOX, seed=seed)
    r, at = 0.46, np.array([-0.12, 0.0])
    c.shape(ellipse(*at, r, n=60), L * 1.2).line(ellipse(*at, r - 0.085, n=50), D * 1.3, strength=0.85, closed=True)
    for a in range(10, 370, 45):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        c.line([at + u * 0.11, at + u * (r - 0.09)], D * 1.4, strength=0.9, taper=0)
    c.shape(ellipse(*at, 0.11), L)
    for y, x in ((0.30, -0.62), (0.08, -0.72), (-0.14, -0.70), (-0.36, -0.58)):
        c.line([(x, y), (x - 0.24, y)], L, taper=0.4)
    for x in (0.46, 0.70):
        c.line([(x, 0.26), (x + 0.2, 0.0), (x, -0.26)], L * 1.7, YELLOW, taper=0)
    return c.image()


BOARD_BOX = (-1.0, -0.08, 1.0, 2.5)


def notice(seed=78):
    c = Canvas(*BOARD_BOX, seed=seed)
    for x in (-0.7, 0.7):
        c.shape(box(x - 0.045, 0.0, x + 0.045, 2.1, 0.01), L * 0.85)
    c.shape(box(-0.82, 0.85, 0.82, 1.95, 0.03), L)
    c.shape([(-0.95, 1.95), (0, 2.38), (0.95, 1.95), (-0.95, 1.95)], L)
    for x, y, w, h, a in ((-0.44, 1.42, 0.24, 0.32, 5), (0.10, 1.36, 0.20, 0.26, -6), (0.52, 1.5, 0.17, 0.24, 8)):
        t = lambda p: transform(p, a, 1, (x, y))
        c.shape(t(box(-w, -h, w, h, 0.01)), D * 1.6)
        for k in range(3):
            c.line(t([(-w * 0.65, h * (0.5 - k * 0.4)), (w * (0.65 - 0.2 * (k == 2)), h * (0.5 - k * 0.4))]), D, strength=0.7)
        c.shape(t(ellipse(0, h * 0.86, 0.022, n=8)), D, RED)
    return c.image()


# ------------------------------------------------------------------ carts. The origin is the rear end; they are CART units long.

CART = 4.8
CART_BOX = (-0.2, 0.25, 5.0, 4.2)
FLOOR = 0.92


def cart(kind, seed=80):
    c = Canvas(*CART_BOX, seed=seed)
    left, right, top = 0.12, CART - 0.22, 3.02
    if kind not in ("Log", "Mineral", "Food"):
        c.shape(rounded([(left, FLOOR), (right, FLOOR), (right, top), (left, top)], 0.03), L * 1.1)
        c.shade([(left + 0.05, top - 0.05), (right - 0.05, top - 0.05), (right - 0.05, top - 0.3), (left + 0.05, top - 0.3)], 0.30, angle=1, fade=((1, top), (1, top - 0.32)))
        roof = np.vstack([[(left - 0.16, top)], curve([(left - 0.16, top + 0.08), (1.4, top + 0.24), (2.4, top + 0.27), (3.4, top + 0.24), (right + 0.16, top + 0.08)]), [(right + 0.16, top)]])
        c.shape(np.vstack([roof, roof[:1]]), L)
    if kind == "Kitchen":
        chimney(c, 3.55, top + 0.18)
        c.shape(box(2.75, FLOOR, 4.25, 1.72, 0.03), L).shape(box(2.65, 1.70, 4.35, 1.80, 0.02), L * 0.9)
        c.shape(rounded([(3.0, 1.06), (3.7, 1.06), (3.7, 1.52), (3.0, 1.52)], 0.05), L * 0.8).shade(box(3.05, 1.10, 3.65, 1.47, 0.02), 0.75, ORANGE, 80)
        c.shape(ellipse(3.98, 1.42, 0.05), D * 1.5).shape(ellipse(3.98, 1.20, 0.05), D * 1.5)
        pot = rounded([(3.12, 1.80), (3.86, 1.80), (3.92, 2.22), (3.06, 2.22)], [0.1, 0.1, 0.02, 0.02])
        c.shape(pot, L).shade([(3.55, 1.83), (3.84, 1.83), (3.88, 2.18), (3.58, 2.18)], 0.55, angle=85).shape(ellipse(3.49, 2.22, 0.43, 0.05), L * 0.8)
        for x in (3.35, 3.58):
            c.line(curve([(x, 2.36), (x - 0.05, 2.47), (x + 0.03, 2.58), (x - 0.02, 2.70)]), D * 1.4, strength=0.7, taper=0.7)
        c.line([(0.5, 2.62), (1.9, 2.62)], D * 1.6, taper=0)
        for x, r in ((0.72, 0.17), (1.18, 0.20), (1.64, 0.14)):  # hanging pans
            c.line([(x, 2.62), (x, 2.40)], D * 1.6, taper=0).shape(ellipse(x, 2.40 - r, r), L * 0.8).line(ellipse(x, 2.40 - r, r * 0.7), D, strength=0.6, closed=True)
    elif kind == "Workshop":
        c.shape([(2.6, 1.62), (4.3, 1.62), (4.3, 1.74), (2.6, 1.74), (2.6, 1.62)], L)
        for x in (2.75, 4.15):
            c.shape(box(x - 0.05, FLOOR, x + 0.05, 1.62, 0.01), L * 0.8)
        teeth = 18
        angles = np.linspace(8, 172, teeth * 2)
        saw = [(3.45 + (0.50 if k % 2 else 0.42) * np.cos(np.radians(a)), 1.74 + (0.50 if k % 2 else 0.42) * np.sin(np.radians(a))) for k, a in enumerate(angles)]
        c.shape(np.vstack([saw, saw[:1]]), L * 0.85).line(ellipse(3.45, 1.76, 0.12, start=0, end=180), D * 1.5)
        c.shape(box(2.35, 1.74, 3.10, 1.86, 0.01), L * 0.8).line([(2.45, 1.80), (2.98, 1.80)], D, strength=0.6)
        c.line([(1.55, 2.5), (1.55, 2.1)], D * 1.8, taper=0).shape([(1.42, 2.1), (1.68, 2.1), (1.68, 1.98), (1.42, 1.98), (1.42, 2.1)], L * 0.8)
    elif kind == "Forge":
        chimney(c, 3.7, top + 0.18)
        hearth = [(3.15, FLOOR), (4.35, FLOOR), (4.35, 1.62), (3.15, 1.62), (3.15, FLOOR)]
        c.shape(hearth, L)
        for y in (1.15, 1.38):
            c.line([(3.18, y), (4.32, y)], D, strength=0.7)
        for x, y in ((3.5, 0.92), (3.95, 0.92), (3.35, 1.15), (3.75, 1.15), (4.12, 1.15), (3.55, 1.38), (3.98, 1.38)):
            c.line([(x, y + 0.02), (x, y + 0.22)], D, strength=0.7, taper=0)
        hood = [(3.0, 2.25), (4.45, 2.25), (3.95, top - 0.05), (3.48, top - 0.05), (3.0, 2.25)]
        c.shape(hood, L).shade([(3.8, 2.28), (4.38, 2.28), (3.93, top - 0.08), (3.75, top - 0.08)], 0.55, angle=75)
        fire = curve([(3.3, 1.64), (3.38, 1.88), (3.48, 1.76), (3.62, 2.08), (3.76, 1.80), (3.90, 2.0), (4.0, 1.78), (4.12, 1.9), (4.2, 1.64)], steps=5)
        c.fill(fire).shade(fire, 0.7, ORANGE, 85).line(fire, 0.034, ORANGE)
        anvil = [(1.85, 1.62), (2.72, 1.62), (2.62, 1.46), (2.36, 1.40), (2.40, 1.22), (2.55, 1.14), (1.98, 1.14), (2.12, 1.22), (2.15, 1.40), (1.98, 1.46), (1.62, 1.60), (1.85, 1.62)]
        c.shape(box(1.95, FLOOR, 2.58, 1.14, 0.02), L * 0.9).shape(anvil, L).shade([(2.3, 1.16), (2.5, 1.16), (2.36, 1.24), (2.36, 1.4), (2.6, 1.48), (2.68, 1.6), (2.3, 1.6)], 0.6, angle=60)
        c.line([(0.5, 2.55), (1.5, 2.55)], D * 1.6, taper=0)
        for x in (0.68, 1.0, 1.32):  # tongs and hammers on the wall
            c.line([(x, 2.55), (x, 2.0)], D * 1.8, taper=0)
        c.shape(box(0.57, 1.88, 0.79, 2.02, 0.02), L * 0.75).shape(box(1.20, 1.90, 1.44, 2.02, 0.02), L * 0.75).line(ellipse(1.0, 1.93, 0.07), D * 1.5, closed=True)
    elif kind == "Weapons":  # A grindstone, and a rack with a bow, an axe and a pick
        for x in (2.65, 3.55):
            c.line([(3.1, 1.62), (x, FLOOR)], 0.06, taper=0)
        c.shape(ellipse(3.1, 1.66, 0.50), L * 1.1).line(ellipse(3.1, 1.66, 0.36), D, strength=0.6, closed=True).shape(ellipse(3.1, 1.66, 0.08), L * 0.9)
        c.shade(ellipse(3.1, 1.66, 0.47), 0.35, angle=40)
        c.line([(3.1, 1.66), (3.72, 1.50), (3.72, 1.34)], 0.045, taper=0)
        for a, b in (((3.52, 2.02), (3.78, 2.24)), ((3.58, 1.94), (3.90, 2.04)), ((3.44, 2.10), (3.56, 2.38))):
            c.line([a, b], D * 1.4, ORANGE, taper=0.5)
        for y in (1.35, 2.55):
            c.shape(box(0.35, y, 2.25, y + 0.10, 0.02), L * 0.8)
        bow = curve([(0.62, 1.12), (0.98, 1.50), (1.02, 1.95), (0.98, 2.40), (0.62, 2.78)])
        c.line(bow, 0.055, YELLOW, taper=0.2).line([(0.62, 1.12), (0.62, 2.78)], D, taper=0)
        c.line([(1.42, 1.10), (1.42, 2.72)], 0.055, taper=0)
        c.shape([(1.38, 2.72), (1.38, 2.36), (1.12, 2.26), (1.10, 2.80), (1.38, 2.72)], L * 0.9).shade([(1.25, 2.68), (1.12, 2.74), (1.13, 2.32), (1.25, 2.38)], 0.6, angle=70)
        c.line([(1.95, 1.10), (1.95, 2.72)], 0.055, taper=0).line(curve([(1.62, 2.46), (1.80, 2.66), (1.95, 2.72), (2.10, 2.66), (2.28, 2.46)]), 0.07, taper=0.5)
    elif kind == "Log":  # Stakes hold the pile on the left, planks lean on the right
        for y in (1.45, 2.05):
            c.line([(left, y), (right, y)], D * 1.4, strength=0.6, taper=0)
        for x in (left, 2.86, right):
            c.shape(box(x - 0.05, FLOOR, x + 0.05, 2.62, 0.01), L * 0.9)
    elif kind == "Mineral":  # Four bins, one for each kind
        edges = np.linspace(left, right, 5)
        for a, b in zip(edges, edges[1:]):
            c.shape(box(a, FLOOR, b, FLOOR + 1.05, 0.02), L * 0.95).line([(a + 0.05, FLOOR + 0.92), (b - 0.05, FLOOR + 0.92)], D, strength=0.6)
            c.shade([(a + 0.05, FLOOR + 0.94), (b - 0.05, FLOOR + 0.94), (b - 0.05, FLOOR + 1.02), (a + 0.05, FLOOR + 1.02)], 0.45, angle=80)
        for x in edges:
            c.shape(box(x - 0.045, FLOOR, x + 0.045, FLOOR + 1.22, 0.01), L * 0.85)
    elif kind == "Food":  # Two shelves with three places each
        edges = np.linspace(left, right, 4)
        for y in (FLOOR + 0.92, FLOOR + 1.80):
            c.shape(box(left, y - 0.08, right, y, 0.02), L * 0.9)
        for x in edges:
            c.shape(box(x - 0.05, FLOOR, x + 0.05, FLOOR + 1.90, 0.01), L * 0.9)
        for a, b in zip(edges, edges[1:]):
            c.line([(a + 0.08, FLOOR + 0.62), (b - 0.08, FLOOR + 0.62)], D, strength=0.35)
    else:
        raise ValueError(kind)
    c.shape(box(0.0, FLOOR - 0.20, CART - 0.12, FLOOR, 0.05), L * 1.05)
    c.line([(CART - 0.14, FLOOR - 0.10), (CART + 0.14, FLOOR - 0.10)], 0.06, taper=0)  # coupling
    return c.image()


PLANK_BOX = (-0.04, -0.03, 0.36, 1.72)


def leaning_plank(k):
    """One of the planks that the crew has made. They lean against a wall, each a little different."""
    c = Canvas(*PLANK_BOX, seed=60 + k)
    h = (1.62, 1.50, 1.56)[k]
    c.shape([(0.0, 0.02), (0.17, 0.02), (0.30, h - 0.03), (0.13, h), (0.0, 0.02)], L * 0.85)
    c.line([(0.09, 0.2), (0.18, h - 0.35 - 0.2 * k)], D, strength=0.6)
    return c.image()


BRIDGE_BOX = (-5.2, -3.2, 5.2, 0.4)


def bridge(stage, seed=91):
    """A gorge, and a trestle across it: cracked, braced or broken."""
    c = Canvas(*BRIDGE_BOX, seed=seed)
    left = curve([(-4.6, -0.03), (-4.35, -0.5), (-4.42, -1.0), (-3.95, -1.6), (-3.85, -2.3), (-3.4, -3.1)])
    right = curve([(4.6, -0.03), (4.3, -0.6), (4.36, -1.1), (3.9, -1.7), (3.95, -2.4), (3.5, -3.1)])
    c.fill(np.vstack([left, right[::-1]]))
    c.line(left, L).line(right, L)
    for x, y, w in ((-4.3, -0.75, -0.35), (-4.05, -1.45, -0.4), (-3.8, -2.2, -0.35), (4.3, -0.85, 0.35), (4.0, -1.5, 0.4), (3.95, -2.2, 0.35)):
        c.line([(x, y), (x + w, y - 0.06)], D, strength=0.6)
    legs = (-2.7, -0.9, 0.9, 2.7)
    for i, x in enumerate(legs):
        gone = stage == 0 and i == 2 or stage == 2 and i in (1, 2)
        for lean in (-0.28, 0.28):
            end = -1.0 - 0.25 * (lean > 0) if gone else -3.0
            foot = x + lean * (-end) / 3.0
            c.shape([(x - 0.05, -0.18), (x + 0.05, -0.18), (foot + 0.05, end), (foot - 0.05, end), (x - 0.05, -0.18)], L * 0.8)
            if gone:
                c.line([(foot - 0.09, end - 0.02), (foot - 0.02, end - 0.13), (foot + 0.03, end + 0.02), (foot + 0.09, end - 0.10)], D * 1.4, RED)
        if not gone:
            c.line([(x - 0.18, -1.7), (x + 0.18, -1.7)], L * 0.8, taper=0)
    if stage == 0:
        c.line([(-2.7, -0.35), (-0.9, -1.6)], L * 0.8, strength=0.8, taper=0).line([(2.7, -0.4), (2.0, -0.95)], L * 0.8, strength=0.8)
    if stage == 1:  # New planks across the legs
        for a, b in zip(legs, legs[1:]):
            for y0, y1 in ((-0.35, -1.65), (-1.65, -0.35)):
                d = np.array([b - a, y1 - y0]); n = np.array([-d[1], d[0]]) / np.hypot(*d) * 0.075
                p, q = np.array([a, y0]), np.array([b, y1])
                c.shape([p + n, q + n, q - n, p - n, p + n], L * 0.8, YELLOW)
    c.shape(box(-4.75, -0.22, 4.75, -0.08, 0.02), L * 0.9)
    for i in range(11):
        x = -4.3 + i * 0.86
        c.line([(x, -0.20), (x, -0.10)], D, strength=0.6, taper=0)
    if stage != 1:
        for x, k in ((0.75, 1), (1.05, -1), (-1.4, 1)):
            c.line([(x, -0.06), (x + 0.07 * k, -0.13), (x - 0.03 * k, -0.18), (x + 0.05 * k, -0.27)], D * 1.6, RED)
    c.line([(-5.4, 0.045), (5.4, 0.045)], 0.058, taper=0)
    return c.image()


WRECK_BOX = (-3.0, -0.08, 3.0, 1.9)


def wreck(stage, seed=92):
    """What lies around an abandoned cart, and what is left of it once it has been taken apart."""
    c = Canvas(*WRECK_BOX, seed=seed)
    def wheel(x, y, r, tilt):
        ring = transform(ellipse(0, 0, r, r * 0.96), tilt, 1, (x, y))
        c.shape(ring, L).line(transform(ellipse(0, 0, r * 0.78), tilt, 1, (x, y)), D, strength=0.7, closed=True).shape(ellipse(x, y, r * 0.18), L * 0.8)
        for a in range(0, 360, 60):
            c.line(transform([(r * 0.2, 0), (r * 0.76, 0)], a + tilt, 1, (x, y)), D * 1.4, taper=0)
    wheel(-1.3, 0.46, 0.44, 10)
    wheel(2.25, 0.42, 0.40, 24)
    for x, a, n in ((-2.4, 14, 1.0), (0.5, -9, 1.3)):
        c.shape(transform(box(-n * 0.6, -0.07, n * 0.6, 0.07, 0.01), a, 1, (x, 0.16)), L * 0.85)
    for x in (-2.75, -0.35, 1.35, 2.75):
        for k in range(4):
            c.line(curve([(x + 0.05 * k, 0.02), (x + 0.03 * k - 0.04, 0.2), (x + 0.13 * (k - 1.5), 0.32 + 0.05 * (k % 2))]), D * 1.3, strength=0.8, taper=0.7)
    if stage == 2:
        for x, y, a in ((-0.2, 0.42, 4), (0.15, 0.62, -13), (0.0, 0.25, -3)):
            c.shape(transform(box(-0.95, -0.08, 0.95, 0.08, 0.01), a, 1, (x, y)), L * 0.85)
    return c.image()


BARRICADE_BOX = (-1.5, -0.08, 1.9, 3.3)


def barricade(stage, seed=93):
    """A gate across the track: open with its boards beside it, boarded up, or cracked."""
    c = Canvas(*BARRICADE_BOX, seed=seed)
    for x in (-0.95, 0.95):
        c.shape(box(x - 0.10, 0.0, x + 0.10, 2.7, 0.03), L).shape(box(x - 0.15, 2.68, x + 0.15, 2.8, 0.02), L * 0.8)
        c.line([(x - 0.02, 0.4), (x, 2.3)], D, strength=0.45)
    c.shape(box(-1.2, 2.32, 1.2, 2.5, 0.03), L * 0.95)
    if stage == 0:
        for k, x in enumerate((1.18, 1.34, 1.50)):
            c.shape([(x, 0.02), (x + 0.15, 0.02), (x + 0.05, 1.5 - 0.1 * k), (x - 0.10, 1.5 - 0.1 * k), (x, 0.02)], L * 0.8)
        sign = transform(box(-0.52, -0.2, 0.52, 0.2, 0.03), -5, 1, (0, 1.95))
        c.line([(-0.4, 2.32), (-0.4, 2.12)], D * 1.3, taper=0).line([(0.4, 2.32), (0.4, 2.06)], D * 1.3, taper=0)
        c.shape(sign, L * 0.9, YELLOW).line([(-0.3, 1.99), (0.3, 1.93)], 0.05, YELLOW, taper=0)
        c.line([(-0.3, 1.99), (-0.15, 2.08)], 0.045, YELLOW).line([(-0.3, 1.99), (-0.17, 1.88)], 0.045, YELLOW)
    else:
        for i, (y, a) in enumerate(((0.28, 2), (0.72, -3), (1.16, 3), (1.60, -2), (2.02, 2))):
            c.shape(transform(box(-1.18, -0.16, 1.18, 0.16, 0.02), a, 1, (0, y)), L * 0.95)
            for x in (-0.95, 0.95):
                c.shape(ellipse(x, y + np.radians(a) * x, 0.03), D)
        c.shape(transform(box(-1.42, -0.12, 1.42, 0.12, 0.02), 52, 1, (0, 1.15)), L * 0.95)
    if stage == 2:
        for x, y in ((-0.45, 0.72), (0.42, 1.55), (-0.2, 1.98), (0.5, 0.3)):
            c.line([(x - 0.05, y + 0.18), (x + 0.06, y + 0.05), (x - 0.05, y - 0.04), (x + 0.05, y - 0.17)], D * 1.7, RED)
    return c.image()


def chimney(c, x, y):
    c.shape(box(x - 0.13, y - 0.1, x + 0.13, y + 0.52, 0.02), L).shape(box(x - 0.2, y + 0.5, x + 0.2, y + 0.62, 0.03), L * 0.9)


# ------------------------------------------------------------------ icons

def icon_coal(c):
    for x, y, s, a in ((0.11, -0.07, 1.45, 10), (-0.12, -0.08, 1.5, -25), (0.0, 0.10, 1.45, 35)):
        chunk = transform([(-0.10, -0.045), (-0.055, 0.065), (0.05, 0.075), (0.105, -0.005), (0.035, -0.08)], a, s, (x, y))
        c.fill(chunk).shade(chunk, 1.0, GREY, 40).line(chunk, 0.026, closed=True)
        c.line(transform([(-0.05, 0.06), (0.0, 0.0), (0.10, -0.005)], a, s, (x, y)), 0.016).line(transform([(0.0, 0.0), (0.03, -0.075)], a, s, (x, y)), 0.016)


def icon_plank(c):
    for k, (y, x) in enumerate(((-0.14, 0.02), (0.0, -0.02), (0.14, 0.03))):
        t = lambda p: transform(p, 8, 1, (x, y))
        c.shape(t(box(-0.25, -0.058, 0.25, 0.058, 0.012)), 0.026).line(t([(-0.18, 0.012), (0.04, 0.018)]), 0.015, strength=0.8).line(t([(0.05, -0.02), (0.2, -0.016)]), 0.015, strength=0.7)
        c.shade(t([(-0.24, -0.05), (0.24, -0.05), (0.24, -0.01), (-0.24, -0.01)]), 0.5, angle=8)


def icon_steel(c):
    beam = [(-0.25, -0.17), (0.09, -0.17), (0.09, -0.10), (-0.045, -0.085), (-0.045, 0.075), (0.09, 0.09), (0.09, 0.16), (-0.25, 0.16), (-0.25, 0.09), (-0.115, 0.075), (-0.115, -0.085), (-0.25, -0.10)]
    back = np.array([0.16, 0.085])
    c.shape([(0.09, 0.16), tuple(back + (0.09, 0.16)), tuple(back + (-0.25, 0.16)), (-0.25, 0.16), (0.09, 0.16)], 0.024, BLUE)
    side = [(0.09, -0.17), tuple(back + (0.09, -0.17)), tuple(back + (0.09, 0.16)), (0.09, 0.16), (0.09, -0.17)]
    c.shape(side, 0.024, BLUE).shade(side, 0.7, BLUE, 60)
    c.fill(beam).line(beam, 0.028, BLUE, closed=True)


def icon_mushroom(c):
    c.shape(np.vstack([curve([(-0.075, -0.24), (-0.06, -0.1), (-0.07, 0.02)]), curve([(0.07, 0.02), (0.06, -0.1), (0.085, -0.24)]), [(-0.075, -0.24)]]), 0.026)
    cap = np.vstack([curve([(-0.25, -0.02), (-0.2, 0.13), (0, 0.24), (0.2, 0.13), (0.25, -0.02)]), curve([(0.25, -0.02), (0, -0.07), (-0.25, -0.02)])[1:]])
    c.fill(cap).shade(cap, 0.8, RED, 40, fade=((0.22, -0.05), (-0.12, 0.16))).line(cap, 0.028, RED, closed=True)
    for x, y, r in ((-0.1, 0.07, 0.03), (0.03, 0.14, 0.035), (0.13, 0.04, 0.025)):
        c.shape(ellipse(x, y, r, r * 0.85), 0.017)


def icon_fruit(c):
    fruit(c, (-0.01, -0.03), 0.215)
    for a in (60, 90, 120):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        c.line([(-0.01, 0.15) + u * 0.02, (-0.01, 0.15) + u * 0.09], 0.02)


def icon_stew(c):
    bowl = np.vstack([[(-0.25, 0.0), (0.25, 0.0)], curve([(0.25, 0.0), (0.18, -0.16), (0.08, -0.215), (-0.08, -0.215), (-0.18, -0.16), (-0.25, 0.0)])[1:]])
    c.fill(bowl).shade([(0.02, -0.2), (0.1, -0.2), (0.18, -0.14), (0.24, -0.02), (0.05, -0.02)], 0.6, angle=60).line(bowl, 0.028, closed=True)
    broth = ellipse(0, 0.0, 0.25, 0.062)
    c.fill(broth).shade(broth, 0.85, ORANGE, 10).line(broth, 0.026, ORANGE, closed=True)
    c.shape(ellipse(-0.08, 0.015, 0.045, 0.028), 0.016, RED).shape(ellipse(0.07, -0.005, 0.05, 0.028), 0.016)
    for x in (-0.1, 0.0, 0.1):
        c.line(curve([(x, 0.09), (x - 0.025, 0.14), (x + 0.015, 0.19), (x - 0.015, 0.25)]), 0.018, strength=0.8, taper=0.7)


ICONS2 = dict(Coal=icon_coal, Plank=icon_plank, Steel=icon_steel, Mushroom=icon_mushroom, Fruit=icon_fruit, Stew=icon_stew)

if __name__ == "__main__":
    from concurrent.futures import ProcessPoolExecutor
    from PIL import Image
    from props import icon
    shots = [(pine, (0.1, 0)), (pine, (0.1, 1)), (pine, (0.4, 0, True)), (dry_tree, (0.2,)), (willow, (0.2, 0)), (willow, (0.6, 1)),
             (cactus, (0, 0, 2)), (cactus, (0.4, 1, 1)), (mushrooms, (0, 0, 2)), (mushrooms, (0.4, 1, 1))]
    shots += [(boulder, (k, s)) for k in ROCKS for s in (0, 1)] + [(house, ()), (stall, ()), (stand, ()), (easel, ()), (notice, ())]
    shots += [(cart, (k,)) for k in ("Kitchen", "Workshop", "Forge", "Log", "Mineral", "Food")] + [(decor, (i,)) for i in range(10)]
    with ProcessPoolExecutor(10) as pool:
        futures = [pool.submit(f, *a) for f, a in shots]
        back = [pool.submit(backdrop, k) for k in ("Dunes", "Marsh", "Peaks", "IcePeaks")]
        icons = [pool.submit(icon, f) for f in ICONS2.values()]
        images = [f.result() for f in futures]
        back, icons = [f.result() for f in back], [f.result() for f in icons]

    def page(items, name, width=2000, scale=1.0):
        out, x, y, row = Image.new("RGB", (width, 6000), tuple(int(v * 255) for v in BOARD)), 0, 0, 0
        for a in items:
            im = Image.fromarray(a)
            im = im.resize((int(im.width * scale), int(im.height * scale)))
            if x + im.width > width:
                x, y, row = 0, y + row, 0
            out.paste(im, (x, y), im)
            x, row = x + im.width, max(row, im.height)
        out.crop((0, 0, width, y + row)).save(name)
    page(images[:18], "out_nodes.png", scale=0.8)
    page(images[18:], "out_station.png", scale=0.8)
    page(back, "out_back.png", 1600)
    page(icons, "out_icons2.png", 1200)
