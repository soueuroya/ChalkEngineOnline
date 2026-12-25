"""World props, the engine, HUD icons. Everything returns RGBA frames; export.py packs them."""
import numpy as np
from chalk import *

L = 0.040   # main outline
D = 0.022   # inner detail
TAU = 2 * np.pi


def union_limbs(c, limbs, k=0.05):
    X, Y = c.grid((0, c.h, 0, c.w))
    field = np.full(X.shape, 9.0)
    for points, radii in limbs:
        field = blend(field, sd_limb(X, Y, points, radii), k)
    return X, Y, field


# ------------------------------------------------------------------ tree

TREE_BOX = (-1.75, -0.08, 1.95, 4.75)
TREE_LIMBS = [  # hand-placed skeleton: (points, radii)
    ([(0.02, -0.25), (0.0, 0.5), (-0.07, 1.15), (0.03, 1.85)], [0.42, 0.235, 0.20, 0.205]),
    ([(0.0, 1.7), (-0.32, 2.25), (-0.78, 2.6), (-0.98, 3.15), (-0.92, 3.7)], [0.17, 0.13, 0.10, 0.075, 0.04]),
    ([(-0.74, 2.58), (-1.15, 2.72), (-1.38, 3.05)], [0.085, 0.065, 0.038]),
    ([(-0.95, 3.1), (-1.2, 3.4), (-1.26, 3.78)], [0.06, 0.05, 0.034]),
    ([(0.03, 1.8), (0.10, 2.5), (-0.10, 3.1), (0.02, 3.75), (-0.08, 4.4)], [0.165, 0.13, 0.10, 0.07, 0.036]),
    ([(-0.08, 3.1), (-0.40, 3.5), (-0.42, 4.02)], [0.075, 0.058, 0.035]),
    ([(0.0, 3.6), (0.30, 3.95), (0.34, 4.35)], [0.06, 0.05, 0.033]),
    ([(0.06, 1.75), (0.48, 2.2), (0.72, 2.75), (1.12, 3.1), (1.22, 3.7)], [0.165, 0.13, 0.10, 0.075, 0.038]),
    ([(0.72, 2.72), (0.68, 3.2), (0.86, 3.62)], [0.08, 0.06, 0.035]),
    ([(1.08, 3.05), (1.45, 3.2), (1.62, 3.55)], [0.065, 0.05, 0.034]),
]
TREE_BARE = [0, 1, 3, 4, 6, 7, 9]  # what is left after the first log


def sway(points, t, phase=0.0, amount=1.0):
    p = np.array(points, float)
    lift = np.clip(p[:, 1] - 0.4, 0, None) / 4.0
    gust = np.sin(TAU * t) + 0.35 * np.sin(2 * TAU * t + 0.9)
    p[:, 0] += amount * (0.085 * lift ** 1.6 * gust + 0.045 * lift ** 2 * np.sin(TAU * t - 1.1 + phase))
    p[:, 1] += amount * 0.02 * lift ** 2 * np.sin(2 * TAU * t + phase)
    return p


def tree(t, stage, seed=3):
    c = Canvas(*TREE_BOX, seed=seed)
    limbs = []
    for i, (points, radii) in enumerate(TREE_LIMBS):
        if stage and i not in TREE_BARE:
            continue
        smooth = curve(points, steps=8)
        limbs.append((sway(smooth, t, i * 0.9), radii))
    X, Y, field = union_limbs(c, limbs, 0.09)
    if stage:  # axe notch
        notch = blend(field * 0 + 9, sd_limb(X, Y, np.array([(-0.42, 0.92), (-0.20, 0.86)]), [0.16, 0.03]), 0.01)
        field = np.maximum(field, -notch)
    c.silhouette(field, L * 1.05, mask=smoothstep(0.0, 0.03, Y))
    bark = [[(-0.10, 0.22), (-0.09, 0.62), (-0.12, 0.80)], [(0.09, 0.42), (0.05, 0.95), (0.06, 1.25)],
            [(-0.07, 1.12), (-0.03, 1.55), (-0.08, 1.80)], [(0.13, 1.52), (0.20, 1.88), (0.35, 2.12)],
            [(0.05, 2.02), (0.09, 2.45), (0.0, 2.72)]]
    for line in bark[1:] if stage else bark:
        c.line(sway(curve(line), t), D, strength=0.75, taper=0.8)
    # Tone on the shaded side of the trunk.
    edge = np.array([(0.30, 0.02), (0.20, 0.5), (0.15, 1.1), (0.21, 1.7), (0.08, 1.7), (0.05, 1.1), (0.08, 0.5), (0.12, 0.02)])
    c.shade(edge, 0.42, angle=84, fade=((0.24, 0.6), (0.02, 0.6)))
    if stage:
        c.line([(-0.24, 1.03), (-0.17, 0.87), (-0.23, 0.76)], D, strength=0.0)
    return c.image()


# ------------------------------------------------------------------ bush

BUSH_BOX = (-1.05, -0.08, 1.05, 1.42)
LOBES = [(-0.62, 0.30, 0.27), (-0.52, 0.66, 0.26), (-0.20, 0.92, 0.27), (0.20, 0.95, 0.26), (0.52, 0.70, 0.27), (0.64, 0.32, 0.27), (0.0, 0.42, 0.52)]
LEAVES = [(-0.55, 0.62, 130), (-0.62, 0.30, 160), (-0.18, 0.98, 100), (0.22, 0.95, 70), (0.55, 0.66, 40), (0.62, 0.28, 15), (-0.18, 0.55, 120), (0.22, 0.30, 50), (-0.28, 0.22, 150), (0.30, 0.62, 60)]
BERRIES = [(-0.36, 0.44), (0.06, 0.68), ]


def leaf(size=0.13):
    return curve([(0, 0), (size * 0.45, size * 0.33), (size, 0), (size * 0.45, -size * 0.33)], True)


def berry(c, at, r=0.095, colour=RED):
    c.line(curve([(at[0] - 0.01, at[1] + r * 0.8), (at[0] + 0.01, at[1] + r * 1.5), (at[0] + 0.05, at[1] + r * 1.9)]), D * 1.1)
    ball = ellipse(*at, r, r * 1.02)
    c.fill(ball)
    c.shade(ball, 0.75, colour, 35, fade=((at[0] + r, at[1] - r), (at[0] - r * 0.6, at[1] + r * 0.7)))
    c.line(ball, 0.032, colour, closed=True)
    c.line(ellipse(at[0], at[1], r * 0.55, start=115, end=165, n=6), D * 0.8, CHALK, 0.9)


def bush(push, wobble, berries, seed=5):
    """push leans the whole plant; wobble ripples through the leaves."""
    c = Canvas(*BUSH_BOX, seed=seed)

    def move(x, y, k):
        return x + push * y * 0.32 + 0.035 * wobble * np.sin(k * 2.1) * y, y + 0.03 * wobble * np.cos(k * 1.7) * y
    X, Y = c.grid((0, c.h, 0, c.w))
    field = np.full(X.shape, 9.0)
    for k, (x, y, r) in enumerate(LOBES):
        mx, my = move(x, y, k)
        lobe = np.hypot(X - mx, Y - my) - r
        # Scalloped leafy edge: small points around every lobe.
        angle = np.arctan2(Y - my, X - mx)
        lobe -= 0.030 * np.abs(np.sin(angle * 4.5 + k)) if k < 6 else 0
        field = np.minimum(field, lobe)
    field = np.maximum(field, -(Y + 0.02))
    c.silhouette(field, L, mask=smoothstep(0.0, 0.035, Y))
    base = np.array([(-0.8, 0.02), (0.82, 0.02), (0.74, 0.34), (0.3, 0.2), (-0.3, 0.2), (-0.74, 0.3)])
    c.shade(base, 0.36, angle=20, fade=((0, 0.02), (0, 0.36)))
    for k, (x, y, a) in enumerate(LEAVES):
        mx, my = move(x, y, k + 0.5)
        shape = transform(leaf(), a + 14 * wobble * np.sin(k * 2.6) - push * 14, 1, (mx, my))
        c.line(shape, D, strength=0.8, closed=True)
        c.line(transform([(0.01, 0), (0.10, 0)], a + 14 * wobble * np.sin(k * 2.6) - push * 14, 1, (mx, my)), D * 0.7, strength=0.6)
    for k, (x, y) in enumerate(BERRIES[:berries]):
        berry(c, move(x, y, k + 3))
    return c.image()


# ------------------------------------------------------------------ rock

ROCK_BOX = (-1.1, -0.08, 1.1, 1.62)


def facet(c, outline, ridges, dark, density=0.55, colour=CHALK):
    c.fill(outline)
    if dark is not None:
        c.shade(dark, density, colour, angle=55)
    for r in ridges:
        c.line(r, D * 1.15, colour, 0.85, taper=0.6)
    c.line(outline, L, colour, closed=True)


def ore(c, x, y, s=1.0, tilt=0):
    chunk = transform([(-0.09, -0.03), (-0.04, 0.06), (0.05, 0.065), (0.095, -0.01), (0.03, -0.065)], tilt, s, (x, y))
    c.fill(chunk).shade(chunk, 0.65, BLUE, 40).line(chunk, 0.028, BLUE, closed=True)


def rock(stage, seed=9):
    c = Canvas(*ROCK_BOX, seed=seed)
    left = rounded([(-0.98, 0.0), (-0.92, 0.36), (-0.66, 0.60), (-0.34, 0.55), (-0.16, 0.28), (-0.14, 0.0)], 0.035)
    right = rounded([(-0.10, 0.0), (-0.02, 0.40), (0.30, 0.66), (0.66, 0.60), (0.96, 0.28), (1.0, 0.0)], 0.035)
    if not stage:
        top = rounded([(-0.62, 0.42), (-0.54, 0.94), (-0.22, 1.36), (0.20, 1.42), (0.54, 1.10), (0.60, 0.58), (0.30, 0.36), (-0.2, 0.30)], 0.035)
        facet(c, top, [[(-0.54, 0.94), (-0.16, 1.02), (0.24, 0.90), (0.54, 1.10)], [(-0.16, 1.02), (-0.22, 1.36)], [(0.24, 0.90), (0.26, 0.42)]],
              [(0.25, 0.88), (0.53, 1.08), (0.59, 0.58), (0.30, 0.38)], 0.62)
        ore(c, -0.22, 0.76, 1.15, 10)
    facet(c, left, [[(-0.92, 0.36), (-0.60, 0.33), (-0.34, 0.55)], [(-0.60, 0.33), (-0.56, 0.02)]], [(-0.58, 0.31), (-0.35, 0.52), (-0.17, 0.28), (-0.15, 0.01), (-0.55, 0.01)], 0.5)
    facet(c, right, [[(-0.02, 0.40), (0.34, 0.36), (0.66, 0.60)], [(0.34, 0.36), (0.40, 0.02)]], [(0.36, 0.35), (0.66, 0.57), (0.94, 0.27), (0.98, 0.01), (0.41, 0.01)], 0.62)
    ore(c, 0.16, 0.20, 0.95, -20)
    return c.image()


# ------------------------------------------------------------------ track

def track():
    """One clean rail with sparse ties; the ground is only dust. Tiles every 4 units."""
    c = Canvas(0, -1.7, 4, 0.25, seed=0)
    pad = 0.6
    for i in range(-1, 5):
        c.line([(i + 0.34, -0.115), (i + 0.66, -0.115)], 0.05, strength=0.38, taper=0.25)
    c.line([(-pad, 0.045), (4 + pad, 0.045)], 0.058, taper=0)
    h, w = c.h, c.w
    Y = c.y0 + (np.arange(h) + 0.5)[:, None] / c.ppu
    streak = gaussian_filter(np.random.default_rng(8).standard_normal((h, w)), (1.6, 60), mode=("nearest", "wrap"))
    streak /= streak.std()
    grain = np.random.default_rng(9).random((h, w))
    level = np.clip(0.5 + streak * 0.35, 0, 1) * smoothstep(-0.20, -0.36, Y) * smoothstep(-1.68, -0.7, Y)
    c.over((0, h, 0, w), CHALK, level * (0.035 + 0.085 * (grain > 0.45)))
    return c.image()


def broken_track():
    c = Canvas(-1.0, -0.42, 1.0, 0.85, seed=2)
    c.fill([(-0.62, -0.25), (0.62, -0.25), (0.62, 0.12), (-0.62, 0.12)])
    left = np.vstack([curve([(-0.66, 0.045), (-0.46, 0.05), (-0.30, 0.13), (-0.17, 0.30)])])
    right = np.vstack([curve([(0.66, 0.045), (0.50, 0.04), (0.34, -0.03), (0.20, -0.17)])])
    c.line(left, 0.062, RED, taper=0.1).line(right, 0.062, RED, taper=0.1)
    c.shape(transform(box(-0.17, -0.05, 0.17, 0.05, 0.02), 24, 1, (-0.05, -0.17)), D * 1.2, strength=0.8)
    c.shape(transform(box(-0.09, -0.045, 0.09, 0.045, 0.02), -38, 1, (0.33, -0.27)), D * 1.2, strength=0.8)
    for a, b in (((-0.02, 0.10), (0.03, 0.22)), ((0.10, 0.06), (0.20, 0.14)), ((-0.08, 0.02), (-0.06, 0.06))):
        c.line([a, b], D, RED, 0.8)
    return c.image()


def marker():
    """Tells where the next broken track is, as long as it is outside the picture."""
    c = Canvas(-0.60, -0.60, 0.60, 0.60, seed=5)
    ring = ellipse(0, 0, 0.52)
    c.fill(ring, np.array([0.062, 0.082, 0.076]), 0.92).line(ring, 0.05, RED, closed=True)
    left = curve([(-0.40, -0.06), (-0.27, -0.05), (-0.17, 0.02), (-0.09, 0.17)])
    right = curve([(0.40, -0.06), (0.28, -0.07), (0.19, -0.13), (0.12, -0.27)])
    c.line(left, 0.062, RED, taper=0.1).line(right, 0.062, RED, taper=0.1)
    for x in (-0.31, 0.31):
        c.line([(x, -0.12), (x, -0.23)], 0.05, strength=0.8)
    for a, b in (((0.01, 0.04), (0.05, 0.17)), ((0.11, 0.0), (0.21, 0.09)), ((-0.03, -0.12), (0.01, -0.03))):
        c.line([a, b], 0.04, RED, 0.9)
    return c.image()


def pointer():
    """Turns around its own middle, so it can point anywhere."""
    c = Canvas(-0.24, -0.24, 0.24, 0.24, seed=6)
    head = rounded([(-0.12, 0.17), (0.18, 0), (-0.12, -0.17)], 0.03)
    c.fill(head, np.array([0.062, 0.082, 0.076]), 0.92).shade(head, 0.8, RED, 40).line(head, 0.045, RED, closed=True)
    return c.image()


def warning():
    c = Canvas(-0.42, -0.06, 0.42, 0.74, seed=4)
    c.shape(rounded([(-0.34, 0.02), (0.34, 0.02), (0, 0.62)], 0.06), L, RED)
    c.line([(0, 0.44), (0, 0.25)], 0.06, RED, taper=0.2).line([(0, 0.145), (0, 0.14)], 0.065, RED, taper=0)
    return c.image()


# ------------------------------------------------------------------ engine

FLOOR, UPPER, ROOF = 0.92, 3.02, 5.12
WALL = 3.25


def engine():
    c = Canvas(-0.25, 0.25, 6.75, 5.55, seed=1)
    # Smokestack, dome and lamp stand behind the boiler line.
    stack = np.vstack([curve([(4.62, UPPER - 0.05), (4.64, 3.45), (4.58, 3.78), (4.36, 4.14)]), curve([(5.50, 4.14), (5.28, 3.78), (5.22, 3.45), (5.24, UPPER - 0.05)])])
    c.fill(stack).shade([(4.98, 3.0), (5.21, 3.0), (5.21, 3.5), (5.27, 3.78), (5.44, 4.08), (5.05, 4.08)], 0.5, angle=88, fade=((5.35, 3.5), (4.92, 3.5)))
    c.line(stack, L, taper=0)
    c.shape(box(4.28, 4.12, 5.58, 4.28, 0.05), L)
    c.shape(box(4.52, UPPER - 0.02, 5.34, UPPER + 0.13, 0.04), L * 0.9)
    dome = np.vstack([[(3.62, UPPER)], curve([(3.62, 3.20), (3.70, 3.38), (3.86, 3.45), (4.02, 3.38), (4.10, 3.20)]), [(4.10, UPPER)]])
    c.shape(dome, L * 0.9)

    # Boiler with a rounded nose.
    boiler = rounded([(WALL, FLOOR), (6.30, FLOOR), (6.30, UPPER), (WALL, UPPER)], [0.02, 0.22, 0.34, 0.02], 10)
    c.fill(boiler)
    c.shade([(WALL + 0.05, FLOOR + 0.03), (5.92, FLOOR + 0.03), (5.92, FLOOR + 0.34), (WALL + 0.05, FLOOR + 0.34)], 0.42, angle=2, fade=((4, FLOOR), (4, FLOOR + 0.36)))
    c.line(boiler, L * 1.1, closed=True)
    c.line([(5.94, FLOOR + 0.04), (5.94, UPPER - 0.04)], D * 1.2, strength=0.9, taper=0.1)
    # Firebox window frame. The flames are drawn separately in front of it.
    c.shape(box(3.60, 1.42, 5.62, 2.50, 0.09), L)
    c.shape(box(3.71, 1.53, 5.51, 2.39, 0.05), D, strength=0.8)
    # Grate
    c.shape(rounded([(3.80, 1.06), (5.42, 1.06), (5.34, 1.24), (3.88, 1.24)], 0.03), D * 1.1, strength=0.85)
    for x in np.linspace(4.05, 5.17, 6):
        c.line([(x, 1.09), (x, 1.21)], D * 0.9, strength=0.7, taper=0)
    # Head lamp
    c.shape(rounded([(6.24, 2.40), (6.44, 2.34), (6.44, 2.74), (6.24, 2.68)], 0.03), L * 0.85)
    c.shape(ellipse(6.45, 2.54, 0.055, 0.20), D * 1.2)

    # Lower room, open to the crew.
    room = rounded([(0.0, FLOOR), (WALL, FLOOR), (WALL, UPPER), (0.0, UPPER)], [0.03, 0.02, 0.02, 0.03])
    c.shape(room, L * 1.1)
    c.shade([(0.06, UPPER - 0.05), (WALL - 0.05, UPPER - 0.05), (WALL - 0.05, UPPER - 0.30), (0.06, UPPER - 0.30)], 0.30, angle=1, fade=((1, UPPER), (1, UPPER - 0.32)))

    # Fuel gauge on the room's front wall: needle pivots at the wall, F over E.
    px, py = WALL - 0.12, 1.98
    c.line(ellipse(px, py, 0.78, start=118, end=242, n=30), D * 1.3, taper=0.15)
    for i, a in enumerate(np.linspace(122, 238, 7)):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        inner = 0.60 if i % 3 == 0 else 0.68
        c.line([np.array([px, py]) + u * inner, np.array([px, py]) + u * 0.77], D * (1.5 if i % 3 == 0 else 1.0), RED if i == 6 else CHALK, taper=0)
    for strokes, at in ((([(0, 0.2), (0, 0)], [(0, 0.2), (0.115, 0.2)], [(0, 0.11), (0.09, 0.11)]), (px - 0.20, py + 0.64)),
                        (([(0, 0.2), (0, 0)], [(0, 0.2), (0.115, 0.2)], [(0, 0.10), (0.09, 0.10)], [(0, 0), (0.115, 0)]), (px - 0.20, py - 0.84))):
        for s in strokes:
            c.line(np.add(s, at), 0.032, taper=0)

    # Upper cab with one big window.
    cab = np.vstack([[(0.12, UPPER), (WALL - 0.08, UPPER)], curve([(WALL - 0.08, UPPER), (WALL - 0.16, 3.9), (WALL - 0.22, ROOF - 0.12)]), [(0.12, ROOF - 0.12)]])
    c.shape(cab, L * 1.1)
    c.shape(rounded([(0.42, 3.86), (2.80, 3.86), (2.74, 4.82), (0.42, 4.82)], 0.10), L * 0.9)
    c.line([(0.60, 4.20), (0.94, 4.62)], D, strength=0.45, taper=0.7).line([(0.60, 4.02), (1.12, 4.66)], D, strength=0.35, taper=0.7)
    roof = np.vstack([[(-0.12, ROOF - 0.12)], curve([(-0.12, ROOF - 0.02), (0.6, ROOF + 0.07), (1.55, ROOF + 0.10), (2.5, ROOF + 0.07), (3.24, ROOF - 0.02)]), [(3.24, ROOF - 0.12)]])
    c.shape(roof, L)
    c.shade([(0.17, ROOF - 0.15), (3.0, ROOF - 0.15), (3.0, ROOF - 0.27), (0.17, ROOF - 0.27)], 0.4, angle=0, fade=((1, ROOF - 0.13), (1, ROOF - 0.29)))

    # Frame the wheels tuck behind.
    c.shape(box(-0.12, FLOOR - 0.20, 6.42, FLOOR, 0.05), L * 1.05)
    for x in np.linspace(0.12, 6.2, 9):
        c.line(ellipse(x, FLOOR - 0.10, 0.012, n=8), D * 0.9, strength=0.7, closed=True)
    return c.image()


BAR_X = [6.46, 6.76, 7.06, 7.36]
BAR_TOP = [1.42, 1.12, 0.82, 0.52]


def bar(i, broken):
    """One slat of the cowcatcher. Four slats, four points of train health."""
    c = Canvas(6.38, 0.0, 7.72, 1.56, seed=10 + i)
    x, top = BAR_X[i], BAR_TOP[i]
    w, drop = 0.235, 0.20
    slat = rounded([(x, 0.10), (x + w, 0.10), (x + w, top - drop), (x, top)], 0.018)
    if not broken:
        c.fill(slat).shade([(x + w * 0.45, 0.11), (x + w, 0.11), (x + w, top - drop), (x + w * 0.45, top - drop * 0.45)], 0.42, angle=86, fade=((x + w, 0), (x + w * 0.3, 0)))
        c.line(slat, L, closed=True)
        return c.image()
    dash = np.vstack([slat, slat[:1]])
    lengths = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(dash, axis=0), axis=1))])
    at = lambda s: np.stack([np.interp(s, lengths, dash[:, 0]), np.interp(s, lengths, dash[:, 1])], 1)
    for s in np.arange(0, lengths[-1], 0.15):
        c.line(at(np.linspace(s, s + 0.07, 4)), D, strength=0.38, taper=0)
    h = 0.10 + 0.16 * (1 - i * 0.12)
    stub = [(x, 0.10), (x + w, 0.10), (x + w, h - 0.05), (x + w * 0.66, h + 0.0), (x + w * 0.54, h - 0.05), (x, h + 0.10)]
    c.shape(stub, L * 0.9, RED)
    return c.image()


def wheel(r=0.47):
    c = Canvas(-0.55, -0.55, 0.55, 0.55, seed=12)
    c.shape(ellipse(0, 0, r, n=60), L * 1.05).line(ellipse(0, 0, r - 0.075, n=50), D, strength=0.8, closed=True)
    for a in range(0, 360, 45):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        c.line([u * 0.11, u * (r - 0.08)], D * 1.2, strength=0.85, taper=0)
    c.shape(ellipse(0, 0, 0.10), L * 0.8)
    return c.image()


def rod():
    c = Canvas(-1.75, -0.12, 1.75, 0.12, seed=13)
    c.shape(box(-1.62, -0.045, 1.62, 0.045, 0.04), L * 0.75)
    for x in (-1.60, 1.60):
        c.shape(ellipse(x, 0, 0.075), L * 0.75)
    return c.image()


def needle():
    c = Canvas(-0.75, -0.12, 0.12, 0.12, seed=14)
    c.shape([(0, 0.045), (-0.66, 0.0), (0, -0.045)], 0.026, ORANGE)
    c.shape(ellipse(0, 0, 0.065), 0.03, ORANGE)
    return c.image()


def lever():
    c = Canvas(-0.2, -0.1, 0.2, 1.12, seed=15)
    c.shape(box(-0.028, 0, 0.028, 0.88, 0.02), L * 0.75)
    ball = ellipse(0, 0.95, 0.105)
    c.fill(ball).shade(ball, 0.6, ORANGE, 40, fade=((0.1, 0.85), (-0.06, 1.02))).line(ball, L, ORANGE, closed=True)
    return c.image()


def lever_base():
    c = Canvas(-0.62, -0.05, 0.62, 0.62, seed=16)
    plate = np.vstack([[(-0.46, 0.0), (0.46, 0.0)], ellipse(0, 0.02, 0.46, start=18, end=162, n=26)])
    c.shape(plate, L * 0.9)
    for a in (125, 90, 55):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        c.line([u * 0.34 + (0, 0.02), u * 0.45 + (0, 0.02)], D * 1.3, taper=0)
    return c.image()


def log_end(seed=17):
    """A stacked log seen from its cut face."""
    c = Canvas(-0.25, -0.25, 0.25, 0.25, seed=seed)
    ring = np.random.default_rng(seed)
    wob = lambda r, n=9: curve([(np.cos(a) * r * (1 + ring.uniform(-.05, .05)), np.sin(a) * r * (1 + ring.uniform(-.05, .05))) for a in np.linspace(0, TAU, n, endpoint=False)], True)
    face = wob(0.195)
    c.fill(face).shade(face, 0.34, angle=30, fade=((0.16, -0.16), (-0.05, 0.05))).line(face, L * 0.85, closed=True)
    c.line(wob(0.115), D * 0.9, strength=0.75, closed=True).line(wob(0.045, 6), D * 0.9, strength=0.75, closed=True)
    return c.image()


def flames(t):
    c = Canvas(-0.92, -0.02, 0.92, 0.84, seed=18)
    for layer, (count, height, colour, width) in enumerate(((5, 0.60, ORANGE, 0.036), (4, 0.32, YELLOW, 0.028))):
        span = 1.62 - layer * 0.36
        pts = [(-span / 2, 0.02)]
        for k in range(count):
            x = -span / 2 + span * (k + 0.5) / count
            w = span / count / 2
            h = height * (0.78 + 0.22 * np.sin(TAU * (t + k * 0.37)) + 0.12 * np.sin(TAU * (2 * t + k * 0.21)))
            lean = 0.05 * np.sin(TAU * (t + k * 0.29))
            pts += [(x - w * 0.55, h * 0.45), (x - w * 0.12 + lean, h * 0.80), (x + lean * 1.6, h), (x + w * 0.22 + lean, h * 0.62), (x + w * 0.62, h * 0.34)]
            if k < count - 1:
                pts += [(x + w, 0.12 * (1 - layer * 0.4))]
        pts += [(span / 2, 0.02)]
        path = curve(pts, steps=5)
        c.fill(path).shade(path, 0.55 if layer == 0 else 0.4, colour, 85, fade=((0, 0), (0, height * 0.9))).line(path, width, colour, taper=0.1)
    return c.image()


# ------------------------------------------------------------------ backdrop

def tile_blobs(size, sigma, seed, threshold, soft):
    return smoothstep(threshold - soft, threshold + soft, _uniform(size, sigma, seed))


def _uniform(size, sigma, seed):
    n = gaussian_filter(np.random.default_rng(seed).standard_normal((size, size)), sigma, mode="wrap")
    return n.ravel().argsort().argsort().reshape(n.shape) / (n.size - 1.0)


def board(size=1024):
    """Slate with the soft swipes a duster leaves. Tiles; shown at 50 px per unit."""
    tone = 0.020 * tile_blobs(size, 70, 21, 0.60, 0.06) + 0.016 * tile_blobs(size, 95, 22, 0.66, 0.05) - 0.016 * tile_blobs(size, 80, 23, 0.62, 0.06)
    swipe = gaussian_filter(np.random.default_rng(24).standard_normal((size, size)), (3, 90), mode="wrap")
    tone += 0.0028 * swipe / swipe.std() + 0.006 * (np.random.default_rng(25).random((size, size)) - 0.5)
    rgb = np.clip(BOARD + tone[..., None], 0, 1)
    return (np.dstack([rgb, np.ones((size, size))]) * 255 + 0.5).astype(np.uint8)


def erased(w=1000, h=1500):
    """What the duster leaves behind: smeared, streaky, cloudy."""
    rng = np.random.default_rng(31)
    streak = gaussian_filter(rng.standard_normal((h, w)), (150, 5), mode="wrap")
    cloud = gaussian_filter(rng.standard_normal((h, w)), (110, 60), mode="wrap")
    tone = 0.035 + 0.022 * streak / streak.std() * 0.6 + 0.022 * cloud / cloud.std()
    rgb = np.clip(BOARD + np.clip(tone, 0, 0.12)[..., None], 0, 1)
    return (np.dstack([rgb, np.ones((h, w))]) * 255 + 0.5).astype(np.uint8)


def duster():
    c = Canvas(-0.75, -1.5, 0.75, 1.5, seed=32)
    felt = rounded([(-0.12, -1.32), (0.52, -1.30), (0.55, 1.30), (-0.12, 1.32)], 0.09)
    c.shape(felt, L * 1.1).shade(felt, 0.5, angle=90, fade=((0.55, 0), (-0.1, 0)))
    c.shape(rounded([(-0.55, -1.38), (-0.10, -1.38), (-0.10, 1.38), (-0.55, 1.38)], 0.12), L * 1.1)
    for x in (-0.42, -0.30):
        c.line([(x, -1.1), (x, 1.1)], D, strength=0.5, taper=0.5)
    for y in np.linspace(-1.0, 1.0, 5):
        c.line([(0.10, y), (0.40, y + 0.02)], D, strength=0.55, taper=0.5)
    return c.image()


def chalk_stick():
    c = Canvas(-0.1, -0.1, 0.62, 0.72, seed=33)
    t = lambda p: transform(p, 48, 1, (0.02, 0.02))
    body = rounded([(0.0, -0.045), (0.10, -0.075), (0.72, -0.075), (0.72, 0.075), (0.10, 0.075), (0.0, 0.045)], 0.025)
    c.shape(t(body), L).shade(t([(0.1, -0.07), (0.7, -0.07), (0.7, 0.0), (0.1, 0.0)]), 0.6, angle=48)
    return c.image()


def puff(seed):
    c = Canvas(-0.32, -0.32, 0.32, 0.32, seed=seed)
    rng = np.random.default_rng(seed)
    n = 6
    X, Y = c.grid((0, c.h, 0, c.w))
    field = np.hypot(X, Y) - 0.15
    for k in range(n):
        a = TAU * k / n + rng.uniform(-.2, .2)
        field = blend(field, np.hypot(X - np.cos(a) * 0.14, Y - np.sin(a) * 0.14) - rng.uniform(0.085, 0.12), 0.015)
    c.silhouette(field, L * 0.8)
    c.line(ellipse(0.03, -0.03, 0.14, start=285, end=380, n=10), D, strength=0.55)
    return c.image()


def chip():
    c = Canvas(-0.09, -0.09, 0.09, 0.09, seed=36)
    c.shape(rounded([(-0.05, -0.03), (0.0, 0.05), (0.055, -0.02)], 0.01), 0.028)
    return c.image()


def arrow():
    c = Canvas(-0.62, -0.1, 0.1, 0.1, seed=37)
    c.line([(-0.55, 0), (0.0, 0)], 0.03, taper=0).line([(-0.09, 0.05), (0.02, 0), (-0.09, -0.05)], 0.032, taper=0)
    for x in (-0.55, -0.49, -0.43):
        c.line([(x, 0.0), (x - 0.05, 0.05)], D, GREEN, taper=0).line([(x, 0.0), (x - 0.05, -0.05)], D, GREEN, taper=0)
    return c.image()


# ------------------------------------------------------------------ icons (drawn at twice the resolution)

ICON = 300


def icon(draw, x0=-0.32, y0=-0.32, x1=0.32, y1=0.32, seed=40):
    c = Canvas(x0, y0, x1, y1, ppu=ICON, seed=seed)
    draw(c)
    return c.image()


def leaf_at(c, at, angle, size, width=0.018):
    c.shape(transform(leaf(size), angle, 1, at), width)
    c.line(transform([(size * 0.1, 0), (size * 0.8, 0)], angle, 1, at), width * 0.6, strength=0.8)


def icon_log(c):
    top, bottom = 0.10, -0.155
    leaf_at(c, (0.10, top - 0.01), 62, 0.18)
    c.shape(np.vstack([[(-0.17, bottom), (0.20, bottom + 0.005)], curve([(0.20, bottom + 0.005), (0.255, -0.02), (0.20, top)]), [(-0.17, top)]]), 0.026)
    c.shade([(-0.1, bottom + 0.01), (0.2, bottom + 0.01), (0.235, -0.02), (-0.06, -0.02)], 0.55, angle=3, fade=((0, bottom), (0, 0.02)))
    c.line([(-0.02, 0.045), (0.12, 0.05)], 0.015, strength=0.75).line([(0.02, -0.01), (0.19, -0.005)], 0.015, strength=0.75)
    face = ellipse(-0.17, (top + bottom) / 2, 0.085, 0.13)
    c.shape(face, 0.026).line(ellipse(-0.17, (top + bottom) / 2, 0.048, 0.075), 0.014, strength=0.8, closed=True).line(ellipse(-0.17, (top + bottom) / 2, 0.015, 0.026), 0.014, strength=0.8, closed=True)


def icon_stone(c):
    out = rounded([(-0.27, -0.13), (-0.21, 0.05), (-0.03, 0.17), (0.13, 0.13), (0.27, -0.04), (0.23, -0.17), (-0.05, -0.20)], 0.02)
    ridge = [(-0.21, 0.05), (-0.02, 0.03), (0.13, 0.13)]
    c.fill(out).shade([(-0.02, 0.03), (0.13, 0.13), (0.265, -0.04), (0.225, -0.165), (0.03, -0.185)], 0.66, angle=62)
    c.line(ridge, 0.017, strength=0.9).line([(-0.02, 0.03), (0.03, -0.18)], 0.017, strength=0.9)
    c.line(out, 0.027, closed=True)


def ingot(c, at, colour, s=1.0):
    t = lambda p: transform(p, 0, s, at)
    front = [(-0.13, -0.10), (0.06, -0.10), (0.02, 0.04), (-0.09, 0.04)]
    side = [(0.06, -0.10), (0.17, -0.03), (0.13, 0.09), (0.02, 0.04)]
    top = [(-0.09, 0.04), (0.02, 0.04), (0.13, 0.09), (0.02, 0.09)]
    c.shape(t(side), 0.022, colour).shade(t(side), 0.72, colour, 65)
    c.shape(t(top), 0.022, colour).shape(t(front), 0.024, colour)


def icon_ingots(colour):
    def draw(c):
        ingot(c, (0.10, -0.06), colour, 1.05)
        ingot(c, (-0.10, -0.07), colour, 1.05)
        ingot(c, (0.0, 0.10), colour, 1.05)
    return draw


def icon_berry(c):
    leaf_at(c, (0.01, 0.11), 35, 0.2)
    leaf_at(c, (0.0, 0.11), 118, 0.17)
    ball = ellipse(-0.02, -0.075, 0.165, 0.168, n=60)
    c.fill(ball).shade(ball, 0.8, RED, 40, fade=((0.12, -0.22), (-0.1, 0.03))).line(ball, 0.028, RED, closed=True)
    c.line(curve([(-0.01, 0.055), (0.0, 0.10), (0.02, 0.14)]), 0.02)
    c.line(ellipse(-0.02, -0.075, 0.105, start=115, end=165, n=8), 0.02)


def drumstick(c, colour, density):
    """Bone first, so that the meat covers its upper end."""
    t = lambda q: transform(q, 38, 1, (-0.015, -0.01))
    c.shape(t(box(-0.27, -0.028, -0.02, 0.028, 0.02)), 0.022)
    c.shape(t(ellipse(-0.275, 0.034, 0.042)), 0.022).shape(t(ellipse(-0.275, -0.034, 0.042)), 0.022)
    c.fill(t(box(-0.262, -0.017, -0.10, 0.017, 0.01)))
    meat = t(curve([(-0.13, 0.0), (-0.05, 0.105), (0.10, 0.15), (0.235, 0.09), (0.27, -0.02), (0.20, -0.13), (0.05, -0.145), (-0.07, -0.085)], True))
    c.fill(meat).shade(meat, density, colour, 42, fade=((0.17, -0.12), (-0.05, 0.16))).line(meat, 0.028, colour, closed=True)
    c.line(t(curve([(0.03, 0.095), (0.12, 0.105), (0.19, 0.06)])), 0.018)


def icon_meat(c):
    drumstick(c, RED, 0.62)


def icon_roast(c):
    drumstick(c, ORANGE, 0.95)
    for x in (-0.12, -0.03):
        c.line(curve([(x, 0.10), (x - 0.03, 0.155), (x + 0.012, 0.205), (x - 0.018, 0.265)]), 0.018, strength=0.8, taper=0.7)


def icon_heart(c):
    half = [(0, -0.21), (0.13, -0.09), (0.235, 0.04), (0.235, 0.145), (0.15, 0.205), (0.055, 0.18), (0, 0.105)]
    right = curve(half, steps=8)
    out = np.vstack([right, right[::-1] * (-1, 1)])
    c.fill(out).shade(out, 0.85, angle=50, fade=((0.16, -0.12), (-0.18, 0.16))).line(out, 0.032, closed=True)


def icon_energy(c):
    out = rounded([(0.045, 0.27), (-0.155, -0.035), (-0.015, -0.035), (-0.06, -0.27), (0.155, 0.065), (0.015, 0.065)], 0.012)
    c.fill(out).shade(out, 0.8, angle=60, fade=((0.05, -0.2), (-0.05, 0.25))).line(out, 0.028, closed=True)


def icon_train(c):
    for x in (-0.33, -0.10, 0.12, 0.28):
        c.shape(ellipse(x, -0.19, 0.075), 0.022)
    c.shape([(0.40, -0.02), (0.54, -0.22), (0.36, -0.22)], 0.022)
    c.shape([(0.18, 0.08), (0.12, 0.27), (0.34, 0.27), (0.28, 0.08)], 0.024)
    c.shape(rounded([(-0.12, -0.15), (0.40, -0.15), (0.40, 0.10), (-0.12, 0.10)], [0, 0, 0.06, 0]), 0.026)
    c.shape(box(-0.45, -0.15, -0.10, 0.30, 0.02), 0.026).shape(box(-0.38, 0.08, -0.17, 0.22, 0.02), 0.018)
    c.shape(box(-0.49, 0.28, -0.06, 0.34, 0.015), 0.022)


def icon_bar(c):
    """HUD mark for one point of train health: a slat."""
    slat = rounded([(-0.10, -0.25), (0.10, -0.25), (0.10, 0.12), (-0.10, 0.26)], 0.015)
    c.fill(slat).shade(slat, 0.55, angle=86, fade=((0.1, 0), (-0.08, 0))).line(slat, 0.03, closed=True)


def frame(size=96, inset=9):
    c = Canvas(0, 0, size / 150, size / 150, seed=50)
    i, s = inset / 150, size / 150
    r = box(i, i, s - i, s - i, 0.035)
    c.fill(r, np.array([0.062, 0.082, 0.076]), 0.88).line(r, 0.027, closed=True)
    return c.image()


def keycap():
    c = Canvas(0, 0, 0.64, 0.64, seed=51)
    c.shape(box(0.07, 0.07, 0.57, 0.57, 0.09), 0.032)
    return c.image()


ICONS = dict(Log=icon_log, Stone=icon_stone, Iron=icon_ingots(BLUE), Gold=icon_ingots(YELLOW), Berry=icon_berry, Meat=icon_meat, Roast=icon_roast,
             Heart=icon_heart, Energy=icon_energy, Slat=icon_bar)
