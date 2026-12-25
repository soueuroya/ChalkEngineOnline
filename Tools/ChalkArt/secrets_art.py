"""Places off the beaten track: a hollow giant tree, a cave under the rails, their doors, the chest and the spider."""
from chalk import *

L, D = 0.040, 0.022
TAU = 2 * np.pi
SPARK = YELLOW


def ladder(c, x, y0, y1, half=0.30, strength=0.95):
    for s in (-1, 1):
        c.line([(x + s * half, y0), (x + s * half, y1)], L * 1.1, taper=0, strength=strength)
    for y in np.arange(y0 + 0.22, y1 - 0.05, 0.34):
        c.line([(x - half, y), (x + half, y + 0.015)], L, taper=0, strength=strength)


# ------------------------------------------------------------------ giant tree. Floors must match the Secret data: 6.4 and 9.6.

GIANT_BOX = (-5.4, -0.1, 5.4, 13.2)


def crown(c, x, y, r, seed):
    """A cloud of leaves with a scalloped edge."""
    rng = np.random.default_rng(seed)
    n = int(9 + r * 3)
    pts = []
    for k in range(n):
        a = TAU * k / n + rng.uniform(-0.08, 0.08)
        pts += [(x + np.cos(a) * r * 1.35, y + np.sin(a) * r), (x + np.cos(a + TAU / n / 2) * r * 1.16, y + np.sin(a + TAU / n / 2) * r * 0.86)]
    edge = curve(pts, True, steps=6)
    c.fill(edge).shade(edge, 0.42, angle=35, fade=((x + r, y - r), (x - r * 0.5, y + r * 0.5))).line(edge, L, closed=True)
    for _ in range(int(r * 7)):
        a, q = rng.uniform(0, TAU), rng.uniform(0.1, 0.75)
        p = np.array([x + np.cos(a) * r * 1.3 * q, y + np.sin(a) * r * q])
        c.line(p + curve([(-0.13, 0), (0, 0.07), (0.13, 0)]), D, strength=0.7)


def giant_tree(seed=91):
    c = Canvas(*GIANT_BOX, seed=seed)
    crown(c, -3.0, 11.2, 1.5, 1), crown(c, 2.6, 10.6, 1.8, 2), crown(c, 0.0, 11.6, 1.45, 3)
    left = curve([(-2.1, 0.0), (-1.45, 0.45), (-1.18, 1.6), (-1.02, 4.0), (-1.05, 6.2), (-0.85, 8.5), (-0.55, 11.2)], steps=10)
    right = curve([(0.55, 11.2), (0.85, 8.5), (1.10, 6.2), (1.05, 4.0), (1.22, 1.6), (1.5, 0.45), (2.2, 0.0)], steps=10)
    trunk = np.vstack([left, right])
    c.fill(trunk).shade([(0.6, 0.1), (1.62, 0.1), (1.36, 0.6), (1.18, 1.6), (1.02, 4), (1.05, 6.2), (0.8, 8.5), (0.45, 8.5), (0.62, 4)], 0.55, angle=86)
    c.line(left, L * 1.3, taper=0).line(right, L * 1.3, taper=0)
    for x, a, b in ((-0.82, 0.5, 3.2), (0.84, 2.2, 5.6), (-0.80, 4.4, 6.0), (0.55, 7.0, 9.0), (-0.3, 7.2, 8.8), (0.1, 9.9, 11.0), (-1.3, 0.1, 0.6), (1.35, 0.1, 0.9)):
        c.line(curve([(x, a), (x + 0.06, (a + b) / 2), (x - 0.03, b)]), D, strength=0.7)
    # The hollow, from the door up to the first branch.
    hollow = np.vstack([[(-0.56, 0.0), (0.56, 0.0)], curve([(0.56, 5.6), (0.42, 6.3), (0, 6.62), (-0.42, 6.3), (-0.56, 5.6)])])
    c.shape(hollow, L)
    c.shade([(0.34, 0.05), (0.53, 0.05), (0.53, 5.6), (0.34, 5.9)], 0.5, angle=88)
    ladder(c, 0.0, 0.0, 6.42)
    # Branches to walk on: flat on top.
    for x0, x1, y, root in ((-3.6, 3.4, 6.4, 0), (-4.0, 0.9, 9.6, 0)):
        under = curve([(x1, y - 0.10), (x1 * 0.6, y - 0.30), (root + 0.8, y - 0.62), (root - 0.8, y - 0.62), (x0 * 0.6, y - 0.32), (x0, y - 0.10)])
        plank = np.vstack([[(x0, y), (x1, y)], under])
        c.shape(plank, L * 1.1).shade(plank, 0.4, angle=4, fade=((0, y - 0.6), (0, y)))
        for x in np.arange(x0 + 0.35, x1 - 0.2, 0.62):
            c.line([(x, y - 0.03), (x + 0.02, y - 0.14)], D, strength=0.6)
    c.fill(box(-0.40, 6.30, 0.40, 6.52, 0.01))
    ladder(c, 0.0, 5.9, 6.42)
    ladder(c, -2.6, 6.4, 9.62)
    c.fill(box(-2.95, 9.4, -2.25, 9.58, 0.01))
    ladder(c, -2.6, 9.2, 9.62)
    crown(c, -4.1, 7.3, 0.85, 4), crown(c, 3.7, 7.3, 1.1, 5), crown(c, -4.55, 10.2, 0.6, 6)
    # A lantern up high, seen from far: somebody has been here.
    c.line([(0.55, 9.6), (0.55, 10.55), (0.22, 10.55), (0.22, 10.42)], D * 1.6, taper=0)
    lamp = rounded([(0.10, 10.08), (0.34, 10.08), (0.38, 10.42), (0.06, 10.42)], 0.02)
    c.shape(lamp, D * 1.7, SPARK).shade(lamp, 0.95, SPARK)
    for a in range(0, 360, 45):
        u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
        c.line([(0.22, 10.25) + u * 0.30, (0.22, 10.25) + u * 0.42], D * 1.3, SPARK, 0.9)
    return c.image()


DOOR_BOX = (-1.45, -0.1, 1.45, 2.35)


def vines(stage, seed=92):
    """Three stages: a thick curtain, half of it cut, stumps."""
    c = Canvas(*DOOR_BOX, seed=seed)
    rng = np.random.default_rng(12)
    xs = np.linspace(-0.62, 0.62, 9)
    order = [0, 2, 1, 2, 0, 1, 2, 1, 0]  # the stage at which each strand is gone
    if stage < 3:
        for k, x in enumerate(xs):
            low = 0.0 if order[k] >= stage else 1.35 + 0.12 * (k % 3)
            sway = rng.uniform(-0.12, 0.12)
            strand = curve([(x * 0.8, 2.12), (x + sway, 1.5), (x - sway, 0.8), (x + sway * 0.6, 0.0)], steps=10)
            strand = strand[strand[:, 1] >= low]
            c.line(strand, L * 2.1, BOARD, taper=0).line(strand, L * 1.2, GREEN, taper=0.2)
            for i in range(3 + k % 2, len(strand) - 2, 6):
                side = 1 if (i // 6 + k) % 2 else -1
                leaf = curve([(0, 0), (0.09, 0.065), (0.19, 0), (0.09, -0.065)], True, steps=6)
                c.shape(transform(leaf, -35 if side > 0 else 215, 1, strand[i]), D * 1.4, GREEN)
        rope = curve([(-0.8, 1.55), (-0.3, 1.25), (0.3, 1.4), (0.82, 1.2)])
        if stage < 2:
            c.line(rope, L * 2.1, BOARD, taper=0).line(rope, L * 1.2, GREEN)
        if stage < 1:
            c.line(rope - (0, 0.72), L * 2.1, BOARD, taper=0).line(rope - (0, 0.72), L * 1.2, GREEN)
    return c.image()


def plug(stage, seed=93):
    """The boulder in front of the cave: whole, cracked, split."""
    c = Canvas(*DOOR_BOX, seed=seed)
    stone = rounded([(-0.98, 0.0), (-1.12, 0.62), (-0.86, 1.32), (-0.30, 1.72), (0.38, 1.66), (0.92, 1.22), (1.10, 0.55), (0.96, 0.0)], 0.12)
    c.fill(stone).shade([(0.25, 0.02), (0.36, 1.6), (0.9, 1.2), (1.08, 0.55), (0.94, 0.02)], 0.6, angle=35).line(stone, L * 1.2, closed=True)
    c.line([(-0.86, 1.30), (-0.32, 1.12), (0.36, 1.18), (0.90, 1.20)], D, strength=0.7).line([(0.36, 1.18), (0.26, 0.3)], D, strength=0.6)
    cracks = [[(-0.05, 1.68), (0.06, 1.30), (-0.12, 1.02), (0.04, 0.70)], [(0.04, 0.70), (-0.20, 0.42), (-0.12, 0.02)], [(0.04, 0.70), (0.42, 0.52), (0.60, 0.05)], [(-0.12, 1.02), (-0.55, 0.88), (-1.05, 0.66)]]
    for k, crack in enumerate(cracks[:(1, 2, 4)[stage]]):
        c.line(crack, L * (0.9 if stage else 0.6), SPARK if stage else CHALK, taper=0.4)
    return c.image()


# ------------------------------------------------------------------ cave. Floors must match the Secret data: -4.2 and -7.4.

CAVE_BOX = (-6.1, -8.0, 6.1, 3.0)


def ragged(points, seed, amount=0.10, step=0.45):
    rng = np.random.default_rng(seed)
    p = np.asarray(points, float)
    out = []
    for a, b in zip(p, np.roll(p, -1, 0)):
        n = max(1, int(np.hypot(*(b - a)) / step))
        flat = abs(a[1] - b[1]) < 1e-6 and a[0] < b[0]  # floors run left to right and stay even
        for k in range(n):
            q = a + (b - a) * k / n
            out.append(q if flat or k == 0 else q + rng.uniform(-amount, amount, 2))
    return np.array(out)


def cave(seed=94):
    c = Canvas(*CAVE_BOX, seed=seed)
    # Rock around the rooms: hatching that fades out.
    rooms = [(-4.8, 4.8, -4.2, -1.75), (-5.4, 5.0, -7.4, -4.9)]
    rng = np.random.default_rng(5)
    for x0, x1, y0, y1 in rooms:
        for _ in range(60):
            side = rng.integers(0, 3)
            p = (rng.uniform(x0, x1), y1 + rng.uniform(0.08, 0.32)) if side == 0 else (x0 - rng.uniform(0.08, 0.42), rng.uniform(y0, y1)) if side == 1 \
                else (x1 + rng.uniform(0.08, 0.42), rng.uniform(y0, y1))
            c.line([p, np.add(p, (0.10, 0.13))], D * 1.1, strength=rng.uniform(0.3, 0.75))
    for x in np.arange(-5.3, 5.0, 0.3):
        c.line([(x, -7.52), (x + 0.12, -7.70 - 0.1 * rng.random())], D * 1.1, strength=0.55)
    for k, (x0, x1, y0, y1) in enumerate(rooms):
        outline = ragged([(x0, y0), (x1, y0), (x1 - 0.05, y1 - 0.6), (x1 - 0.7, y1), (x0 + 0.8, y1), (x0 + 0.05, y1 - 0.7)], 20 + k)
        c.shape(outline, L * 1.25)
        c.shade([(x0 + 0.2, y0 + 0.02), (x1 - 0.2, y0 + 0.02), (x1 - 0.2, y0 + 0.4), (x0 + 0.2, y0 + 0.4)], 0.30, angle=3, fade=((0, y0), (0, y0 + 0.42)))
        for x in rng.uniform(x0 + 1.2, x1 - 1.2, 5):  # stalactites
            if min(abs(x - 0.0), abs(x - 4.0)) > 0.9:
                h = rng.uniform(0.25, 0.6)
                c.shape([(x - 0.12, y1 + 0.02), (x + 0.02, y1 - h), (x + 0.14, y1 + 0.02)], D * 1.6)
        for x in rng.uniform(x0 + 0.5, x1 - 0.5, 4):
            c.shape(curve([(x - 0.12, y0 + 0.01), (x - 0.05, y0 + 0.10), (x + 0.07, y0 + 0.11), (x + 0.13, y0 + 0.01)]), D * 1.3)
    # Shafts and their ladders.
    for x, y0, y1 in ((0.0, -1.9, 0.0), (4.0, -5.1, -4.2)):
        c.fill([(x - 0.5, y0), (x + 0.5, y0), (x + 0.5, y1), (x - 0.5, y1)])
        for s in (-1, 1):
            c.line(ragged([(x + s * 0.5, y0 + 0.05), (x + s * 0.5, y1)], 40, 0.03)[:-1], L * 1.1, taper=0)
            c.line([(x + s * 0.5, y0 + 0.06), (x + s * 0.5, y1)], L, taper=0)
    ladder(c, 0.0, -4.2, 0.0)
    ladder(c, 4.0, -7.4, -4.2)
    # Mushrooms and a cobweb, and gold in the wall that gives the place away.
    for x, y in ((-4.2, -4.2), (-3.9, -4.2), (2.4, -7.4)):
        c.line([(x, y), (x, y + 0.18)], L).shape(np.vstack([curve([(x - 0.14, y + 0.17), (x, y + 0.33), (x + 0.14, y + 0.17)]), [(x - 0.14, y + 0.17)]]), D * 1.5, BLUE)
    for corner, s in (((4.65, -2.2), -1), ((-5.2, -5.3), 1)):
        o = np.array(corner)
        rays = [np.array([s * np.cos(a), -np.sin(a)]) for a in np.radians([2, 30, 60, 88])]
        for r in rays:
            c.line([o, o + r * 0.95], D, strength=0.8)
        for q in (0.35, 0.6, 0.85):
            for a, b in zip(rays, rays[1:]):
                c.line(curve([o + a * q, o + (a + b) * q * 0.45, o + b * q]), D * 0.9, strength=0.8)
    for x, y in ((-2.7, -2.4), (2.9, -5.6), (-0.9, -5.5), (-3.3, -5.7)):
        for dx, dy, r in ((0, 0, 0.09), (0.17, 0.07, 0.06), (0.06, -0.14, 0.05)):
            gem = transform([(-1, -0.4), (-0.4, 0.8), (0.6, 0.7), (1, -0.2), (0.2, -0.9)], 20, r, (x + dx, y + dy))
            c.shape(np.vstack([gem, gem[:1]]), D * 1.3, SPARK).shade(gem, 0.8, SPARK)
    # The mound on the surface.
    mound = np.vstack([curve([(-2.6, 0.0), (-2.2, 0.7), (-1.65, 1.35), (-1.0, 2.05), (0.0, 2.45), (0.95, 2.15), (1.7, 1.45), (2.3, 0.65), (2.7, 0.0)], steps=8)])
    c.fill(mound).shade([(1.0, 0.03), (1.2, 1.9), (1.7, 1.4), (2.3, 0.6), (2.6, 0.03)], 0.55, angle=40).line(mound, L * 1.3, taper=0)
    for a, b in (((-2.0, 0.75), (-1.35, 0.55)), ((-1.35, 1.6), (-1.1, 1.1)), ((1.2, 1.75), (1.45, 0.9)), ((1.45, 0.9), (2.2, 0.5)), ((-0.3, 2.35), (-0.1, 2.05))):
        c.line([a, b], D * 1.2, strength=0.75)
    mouth = np.vstack([[(-0.82, 0.0), (0.82, 0.0)], curve([(0.82, 0.9), (0.62, 1.5), (0.0, 1.78), (-0.62, 1.5), (-0.82, 0.9)])])
    c.fill(mouth).shade(mouth, 0.35, angle=88, fade=((0, 1.8), (0, 0.4))).line(mouth[1:], L * 1.1, taper=0)
    ladder(c, 0.0, 0.0, 0.62)
    # A sign: somebody dug here.
    c.line([(-1.62, 0.0), (-1.60, 0.95)], L * 1.2, taper=0)
    arrow = transform([(-0.34, 0.12), (0.18, 0.12), (0.36, 0.0), (0.18, -0.12), (-0.34, -0.12)], -6, 1, (-1.55, 0.98))
    c.shape(np.vstack([arrow, arrow[:1]]), L * 0.9, SPARK)
    c.line(transform([(-0.22, 0.0), (0.16, 0.0)], -6, 1, (-1.55, 0.98)), D * 1.4, SPARK)
    return c.image()


# ------------------------------------------------------------------ chest

CHEST_BOX = (-0.66, -0.08, 0.66, 1.24)


def chest(opened, seed=95):
    c = Canvas(*CHEST_BOX, seed=seed)
    body = box(-0.48, 0.0, 0.48, 0.42, 0.03)
    if opened:
        lid = np.vstack([[(-0.48, 0.44), (0.48, 0.44)], curve([(0.52, 0.72), (0.30, 0.88), (-0.30, 0.88), (-0.52, 0.72)])])
        c.shape(np.vstack([lid, lid[:1]]), L)
        c.shade(ellipse(0, 0.44, 0.42, 0.10), 0.5, angle=0)
        for x, y in ((-0.25, 0.46), (0.05, 0.48), (0.28, 0.45)):
            c.shape(ellipse(x, y, 0.08, 0.045), D * 1.4, SPARK)
        c.shape(body, L)
    else:
        c.shape(body, L)
        lid = np.vstack([[(-0.51, 0.42), (0.51, 0.42)], curve([(0.51, 0.52), (0.38, 0.72), (0, 0.78), (-0.38, 0.72), (-0.51, 0.52)])])
        c.shape(np.vstack([lid, lid[:1]]), L).shade([(0.1, 0.44), (0.48, 0.44), (0.36, 0.70), (0.1, 0.75)], 0.5, angle=30)
        for a in (40, 65, 90, 115, 140):
            u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
            c.line([(0, 0.42) + u * 0.52, (0, 0.42) + u * 0.68], D * 1.4, SPARK, 0.9)
    for x in (-0.32, 0.32):
        c.line([(x, 0.02), (x, 0.40)], D * 1.8, SPARK, taper=0)
    c.shape(box(-0.09, 0.24, 0.09, 0.46, 0.02), L * 0.8, SPARK).line([(0, 0.36), (0, 0.30)], D * 1.6, taper=0)
    c.shade([(0.12, 0.02), (0.46, 0.02), (0.46, 0.38), (0.12, 0.38)], 0.35, angle=2)
    return c.image()


# ------------------------------------------------------------------ spider

SPIDER_BOX = (-1.0, -0.06, 1.0, 0.98)


def spider(step=None, lift=0.0, pitch=0.0, rear=0.0, spread=0.0, seed=96):
    """step: phase of the walk, or None. rear raises the front legs."""
    c = Canvas(*SPIDER_BOX, seed=seed)
    at = lambda p: transform(p, pitch, 1, (0, 0.34 + lift))
    joints = [(0.20, 0.00), (0.10, -0.02), (-0.02, -0.02), (-0.12, 0.0)]
    stand = [0.62 + spread, 0.30 + spread * 0.4, -0.30 - spread * 0.4, -0.66 - spread]
    for near in (False, True):
        if near:
            abdomen = at(ellipse(-0.27, 0.10, 0.30, 0.235, tilt=14))
            c.fill(abdomen).shade(abdomen, 0.55, angle=35, fade=((0.0, 0.1), (-0.5, 0.6))).line(abdomen, L, closed=True)
            for k, y in enumerate((0.20, 0.10, 0.0)):  # markings
                mark = at([(-0.38 + 0.02 * k, y + 0.04), (-0.27 + 0.02 * k, y - 0.03), (-0.16 + 0.02 * k, y + 0.045)])
                c.line(mark, 0.03, RED, taper=0.3)
            head = at(ellipse(0.13, 0.03, 0.17, 0.145))
            c.shape(head, L)
            for x, y, r in ((0.20, 0.08, 0.030), (0.26, 0.035, 0.022), (0.14, 0.10, 0.018)):
                c.fill(at(ellipse(x, y, r)), RED, 0.95)
            for x in (0.22, 0.28):
                c.line(at([(x, -0.06), (x + 0.03, -0.14), (x - 0.01, -0.18)]), L * 0.8, taper=0.5)
        for k, (joint, foot) in enumerate(zip(joints, stand)):
            shift = 0.0 if near else 0.10
            swing = up = 0.0
            if step is not None:
                p = (step + (k % 2) * 0.5 + (0 if near else 0.5)) % 1
                swing = 0.13 * (1 - 4 * abs(p - 0.5)) if p else 0
                up = 0.12 * max(0.0, np.sin(TAU * p))
            tip = np.array([foot + shift + swing, max(0.0, up + lift * 0.9)])
            if k < 2 and rear:
                tip = np.array([0.52 + 0.16 * k + shift, 0.42 + 0.32 * rear - 0.18 * k])
            root = at([joint])[0]
            knee = (root + tip) / 2 + np.array([0.06 * np.sign(foot), 0.27 + 0.05 * (k in (1, 2))])
            leg = curve([root, knee, tip], steps=8)
            c.line(leg, L * 2.0, BOARD, taper=0).line(leg, L * (1.25 if near else 0.95), strength=1.0 if near else 0.7, taper=0.35)
    return c.image()


def spider_idle(i, n=12):
    t = i / n
    return spider(lift=0.018 * np.sin(TAU * t))


def spider_walk(i, n=10):
    return spider(step=i / n, lift=0.012 * np.sin(2 * TAU * i / n))


def spider_windup(i, n=5):
    t = smoothstep(0, 0.6, i / (n - 1))
    return spider(lift=-0.05 * t + 0.01 * (-1) ** i, pitch=16 * t, rear=t)


def spider_strike(i, n=6):
    lift, pitch, spread = [(0.20, 10, 0.0), (0.26, -4, 0.10), (0.16, -14, 0.14), (0.03, -10, 0.10), (-0.04, -3, 0.05), (0, 0, 0)][i]
    return spider(lift=lift, pitch=pitch, spread=spread, rear=0.6 if i < 2 else 0.0)


SPIDER = (SPIDER_BOX, [(spider_idle, 12), (spider_walk, 10), (spider_windup, 5), (spider_strike, 6)])
