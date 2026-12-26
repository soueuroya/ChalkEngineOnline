"""What is in the air: weather, and whatever passes by behind the track. None of it can be touched."""
from chalk import *
from chalk import _TOOTH, _wrap

L, D = 0.036, 0.020
TAU = 2 * np.pi

# ------------------------------------------------------------------ weather, all on one sheet

FLECK_BOX = (-0.20, -0.20, 0.20, 0.20)
FLECKS = ("flake", "star", "clump", "oak", "birch", "willow", "grain", "drop", "glow", "mote", "chip", "ember")


def fleck(kind):
    c = Canvas(*FLECK_BOX, seed=120 + FLECKS.index(kind))
    if kind == "flake":
        c.fill(ellipse(0, 0, 0.075), CHALK, 0.9)
    elif kind == "clump":
        c.shade(curve([(-0.12, 0), (-0.03, 0.11), (0.10, 0.07), (0.12, -0.05), (0.0, -0.12)], True), 1.1)
    elif kind == "star":
        for a in range(0, 180, 60):
            u = np.array([np.cos(np.radians(a)), np.sin(np.radians(a))])
            c.line([-u * 0.16, u * 0.16], 0.030, taper=0.2)
            for s in (-1, 1):
                for q in (-40, 40):
                    b = np.radians(a + q)
                    c.line([u * 0.09 * s, u * 0.09 * s + np.array([np.cos(b), np.sin(b)]) * 0.055 * s], 0.022, taper=0.3)
    elif kind in ("oak", "birch", "willow"):
        colour, wide = dict(oak=(ORANGE, 0.085), birch=(YELLOW, 0.10), willow=(GREEN, 0.05))[kind]
        shape = curve([(-0.13, 0), (-0.02, wide), (0.16, 0), (-0.02, -wide)], True)
        c.fill(shape).shade(shape, 0.75, colour, 30).line(shape, 0.030, colour, closed=True)
        c.line([(-0.19, -0.02), (0.13, 0)], 0.020, colour, taper=0.3)
    elif kind == "grain":
        c.line([(-0.19, 0), (0.19, 0)], 0.026, ORANGE, 0.9, taper=0.9)
    elif kind == "drop":
        c.line([(0, -0.19), (0, 0.19)], 0.026, BLUE, 0.9, taper=0.8)
    elif kind == "glow":
        X, Y = c.grid((0, c.h, 0, c.w))
        r = np.hypot(X, Y)
        c.over((0, c.h, 0, c.w), YELLOW, np.clip(0.55 * np.exp(-(r / 0.075) ** 2) + smoothstep(0.045, 0.02, r), 0, 1))
    elif kind == "mote":
        c.fill(ellipse(0, 0, 0.05), CHALK, 0.7)
    elif kind == "chip":
        c.shape([(-0.10, -0.06), (-0.04, 0.09), (0.09, 0.05), (0.07, -0.08)], 0.030)
    else:
        c.shade(ellipse(0, 0, 0.10, 0.06), 0.8, VIOLET)
    return c.image()


# ------------------------------------------------------------------ things with wings

SMALL_BOX = (-0.40, -0.32, 0.40, 0.36)


def swift(i, n=6):
    """Seen from far away: two strokes and a dot."""
    beat = np.cos(TAU * i / n)
    c = Canvas(*SMALL_BOX, seed=130)
    for s in (-1, 1):
        c.line(curve([(0, 0), (s * 0.16, 0.10 * beat + 0.05), (s * 0.34, 0.20 * beat - 0.03)]), 0.050, taper=0.6)
    c.line([(-0.07, -0.015), (0.10, 0.01)], 0.055, taper=0.4)
    return c.image()


def butterfly(i, n=8):
    beat = 0.25 + 0.75 * abs(np.cos(np.pi * i / n))
    c = Canvas(*SMALL_BOX, seed=131)
    for s, tone in ((-0.75, 0.6), (1, 1.0)):
        top = curve([(0, 0.01), (s * 0.10 * beat, 0.24), (s * 0.27 * beat, 0.22), (s * 0.20 * beat, 0.04)], True)
        low = curve([(0, 0), (s * 0.19 * beat, 0.01), (s * 0.17 * beat, -0.16), (s * 0.05 * beat, -0.14)], True)
        for wing in (low, top):
            c.fill(wing).shade(wing, 0.5, VIOLET, 40).line(wing, 0.030, VIOLET, tone, closed=True)
    c.line([(0, -0.12), (0, 0.11)], 0.040, taper=0.3)
    for s in (-1, 1):
        c.line(curve([(0, 0.10), (s * 0.03, 0.19), (s * 0.07, 0.22)]), D * 0.9, taper=0.2)
    return c.image()


def dragonfly(i, n=4):
    c = Canvas(*SMALL_BOX, seed=132)
    lift = (0.06, -0.02, -0.07, 0.01)[i]
    for x, a in ((0.08, 70), (0.02, 108)):
        for s, tone in ((1, 0.9), (-0.55, 0.55)):
            tip = np.array([np.cos(np.radians(a)) * 0.28, s * (0.25 + lift)])
            wing = curve([(x, 0), (x + tip[0] * 0.5 - 0.035, tip[1] * 0.6), (x + tip[0], tip[1]), (x + tip[0] * 0.5 + 0.045, tip[1] * 0.6)], True)
            c.line(wing, 0.022, CHALK, tone, closed=True)
    c.line([(-0.36, -0.02), (0.12, 0)], 0.045, BLUE, taper=0.4).fill(ellipse(0.15, 0.005, 0.045), BLUE, 0.95)
    return c.image()


def bat(i, n=6):
    beat = np.cos(TAU * i / n)
    c = Canvas(*SMALL_BOX, seed=133)
    for s in (-1, 1):
        tip = (s * 0.36, 0.16 * beat)
        wing = np.vstack([curve([(s * 0.04, 0.05), (s * 0.17, 0.12 + 0.10 * beat), tip]), curve([tip, (s * 0.27, 0.02 + 0.07 * beat), (s * 0.24, -0.08 + 0.04 * beat)]),
                          curve([(s * 0.17, 0.0 + 0.03 * beat), (s * 0.13, -0.10), (s * 0.04, -0.06)])])
        c.fill(wing).shade(wing, 0.7, angle=20).line(wing, 0.028, closed=True)
    c.shape(ellipse(0, 0, 0.055, 0.085), 0.030)
    for s in (-1, 1):
        c.shape([(s * 0.01, 0.07), (s * 0.045, 0.14), (s * 0.055, 0.05)], 0.022)
    return c.image()


GOOSE_BOX = (-0.60, -0.45, 0.60, 0.50)


def goose(i, n=8):
    beat = np.cos(TAU * i / n)
    c = Canvas(*GOOSE_BOX, seed=134)
    def wing(scale, tone):
        shape = curve([(0.06, 0.03), (0.02, 0.22 * beat * scale), (-0.16, 0.42 * beat * scale), (-0.18, 0.16 * beat * scale), (-0.14, 0.0)], True, 6)
        c.fill(shape).shade(shape, 0.5, angle=60).line(shape, 0.030, CHALK, tone, closed=True)
    wing(0.85, 0.6)
    c.shape(curve([(-0.34, 0.03), (-0.10, 0.075), (0.10, 0.05), (0.30, 0.075), (0.46, 0.085), (0.46, 0.05), (0.30, 0.03), (0.10, -0.05), (-0.12, -0.06)], True, 5), 0.034)
    c.line([(0.44, 0.066), (0.55, 0.055)], 0.036, ORANGE, taper=0.5)
    wing(1.0, 1.0)
    return c.image()


VULTURE_BOX = (-0.95, -0.35, 0.95, 0.42)


def vulture(i, n=8):
    """Hardly moves a feather."""
    rock = 0.05 * np.sin(TAU * i / n)
    c = Canvas(*VULTURE_BOX, seed=135)
    for s in (-1, 1):
        shape = np.vstack([curve([(0, 0.05), (s * 0.35, 0.17 + rock * s), (s * 0.70, 0.20 + rock * 2 * s)]),
                           [(s * 0.90, 0.24 + rock * 2.4 * s), (s * 0.76, 0.12 + rock * 2 * s), (s * 0.86, 0.10 + rock * 2 * s), (s * 0.68, 0.05 + rock * 2 * s)],
                           curve([(s * 0.40, 0.0 + rock * s), (s * 0.12, -0.08)])])
        c.fill(shape).shade(shape, 0.6, angle=10).line(shape, 0.032, closed=True)
    c.shape(curve([(-0.09, 0.02), (0, 0.10), (0.09, 0.02), (0.06, -0.22), (-0.06, -0.22)], True, 5), 0.032).fill(ellipse(0.05, 0.11, 0.04), RED, 0.8)
    return c.image()


# ------------------------------------------------------------------ things without

WEED_BOX = (-0.46, -0.46, 0.46, 0.46)


def tumbleweed():
    c = Canvas(*WEED_BOX, seed=136)
    rng = np.random.default_rng(136)
    c.fill(ellipse(0, 0, 0.36), alpha=0.6)
    for _ in range(15):
        a, r = rng.uniform(0, 360), rng.uniform(0.18, 0.40)
        c.line(transform(ellipse(0, 0, r, r * rng.uniform(0.55, 1.0), 0, rng.uniform(150, 300), 18), a), 0.026, ORANGE, rng.uniform(0.6, 1), taper=0.5)
    return c.image()


PLANE_BOX = (-0.52, -0.32, 0.52, 0.34)


def paper_plane():
    c = Canvas(*PLANE_BOX, seed=137)
    c.shape([(0.46, 0.0), (-0.42, 0.24), (-0.24, 0.02)], L)
    c.shape([(0.46, 0.0), (-0.24, 0.02), (-0.20, -0.20)], L * 0.9).shade([(0.46, 0.0), (-0.24, 0.02), (-0.20, -0.20)], 0.55, angle=20)
    c.line([(-0.24, 0.02), (-0.36, -0.10), (-0.13, -0.10)], L * 0.8)
    return c.image()


BALLOON_BOX = (-1.0, -1.7, 1.0, 1.25)


def balloon():
    c = Canvas(*BALLOON_BOX, seed=138)
    bag = curve([(0, 1.12), (0.62, 0.92), (0.88, 0.35), (0.62, -0.28), (0.20, -0.78), (-0.20, -0.78), (-0.62, -0.28), (-0.88, 0.35), (-0.62, 0.92)], True, 8)
    c.fill(bag)
    for k, colour in ((-0.62, RED), (0.0, YELLOW), (0.62, RED)):
        gore = np.vstack([curve([(k * 0.1 - 0.02, 1.10), (k - 0.16, 0.35), (k * 0.3 - 0.05, -0.76)]), curve([(k * 0.3 + 0.05, -0.76), (k + 0.16, 0.35), (k * 0.1 + 0.02, 1.10)])])
        c.shade(gore, 0.6, colour, 70)
    for k in (-0.46, -0.16, 0.16, 0.46):
        c.line(curve([(k * 0.1, 1.10), (k * 1.25, 0.35), (k * 0.4, -0.76)]), D * 1.3, strength=0.8)
    c.line(bag, L * 1.2, closed=True)
    for x in (-0.17, 0.17):
        c.line([(x, -0.78), (x * 0.9, -1.22)], D * 1.2, taper=0)
    c.shape(box(-0.21, -1.58, 0.21, -1.22, 0.04), L)
    for y in (-1.33, -1.45):
        c.line([(-0.18, y), (0.18, y)], D, strength=0.8, taper=0)
    c.shape(ellipse(0.02, -1.10, 0.07), D * 1.4)  # somebody is looking down
    return c.image()


GUST_BOX = (-1.8, -0.45, 1.8, 0.65)


def gust(i, n=12):
    """A breath of wind that draws itself, curls up and is gone."""
    c = Canvas(*GUST_BOX, seed=139)
    t = i / (n - 1)
    a = np.linspace(-90, 230, 26)
    for dy, start, r in ((0.0, -1.7, 0.24), (-0.26, -1.2, 0.0)):
        x = np.linspace(start, 0.95, 40)
        path = np.stack([x, dy + 0.05 * np.sin(x * 3)], 1)
        if r:
            centre = path[-1] + (0, r)
            path = np.vstack([path, np.stack([centre[0] + np.cos(np.radians(a)) * r * np.linspace(1, 0.45, 26), centre[1] + np.sin(np.radians(a)) * r * np.linspace(1, 0.45, 26)], 1)])
        k = len(path)
        head, tail = int(k * min(1, t * 1.7)), int(k * max(0, t * 1.7 - 0.7))
        if head - tail > 3:
            c.line(path[tail:head], 0.034, strength=0.8, taper=0.9)
    return c.image()


DEVIL_BOX = (-0.9, -0.05, 0.9, 2.6)


def dust_devil(i, n=8):
    c = Canvas(*DEVIL_BOX, seed=140)
    t = i / n
    for k in range(9):
        f = k / 8
        w, y = 0.12 + 0.60 * f ** 1.4, 0.10 + 2.3 * f
        x = 0.10 * np.sin(TAU * (t + f * 1.1))
        start = 360 * (t + k * 0.37)
        c.line(ellipse(x, y, w, w * 0.22, start, start + 250, 24), 0.034, ORANGE, 0.9 - 0.4 * f, taper=0.7)
    return c.image()


AURORA_BOX = (0, 0, 16, 5)
AURORA_PPU = 50


def aurora():
    c = Canvas(*AURORA_BOX, ppu=AURORA_PPU, seed=141)
    X, Y = c.grid((0, c.h, 0, c.w))
    edge = np.clip(np.minimum(X, 16 - X) / 3.5, 0, 1)
    tooth = _wrap(_TOOTH, c.h, c.w)
    for colour, base, phase, size in ((GREEN, 1.3, 0.0, 2.6), (VIOLET, 2.2, 2.0, 2.0), (BLUE, 0.9, 4.1, 1.8)):
        foot = base + 0.55 * np.sin(X * 0.75 + phase) + 0.20 * np.sin(X * 1.9 + phase * 2)
        up = Y - foot
        rays = 0.62 + 0.38 * np.sin(X * 9 + 3 * np.sin(X * 0.9 + phase))
        veil = smoothstep(-0.10, 0.12, up) * np.exp(-np.clip(up, 0, None) / size * 1.8) * rays * edge * smoothstep(5.0, 4.0, Y)
        c.over((0, c.h, 0, c.w), colour, np.clip(veil * 0.75 * smoothstep(0.1, 0.7, tooth + veil * 0.6), 0, 1))
    return c.image()


SHADOW_BOX = (-0.9, -0.16, 0.9, 0.16)


def shadow():
    """Where an eagle is about to strike."""
    c = Canvas(*SHADOW_BOX, seed=142)
    c.shade(ellipse(0, 0, 0.72, 0.10), 0.8, RED, 4)
    c.line(ellipse(0, 0, 0.80, 0.12), 0.030, RED, closed=True)
    return c.image()


MIST_BOX, MIST_PPU = (0, 0, 6, 1.6), 64


def mist():
    """A long bank of haze: chalk rubbed flat with the side of the hand, without an outline."""
    c = Canvas(*MIST_BOX, ppu=MIST_PPU, seed=143)
    X, Y = c.grid((0, c.h, 0, c.w))
    haze = np.zeros_like(X)
    for x, y, wide, high, much in ((3.0, 0.75, 2.0, 0.34, 0.8), (1.9, 0.60, 1.2, 0.24, 0.6), (4.2, 0.95, 1.1, 0.22, 0.6), (3.4, 1.10, 0.9, 0.16, 0.4)):
        haze = np.maximum(haze, much * np.exp(-((X - x) / wide) ** 2 * 1.6 - ((Y - y) / high) ** 2))
    edge = smoothstep(0, 1.0, np.minimum(X, 6 - X)) * smoothstep(0, 0.25, np.minimum(Y, 1.6 - Y))
    streaks = 0.75 + 0.25 * np.sin(Y * 34 + 1.4 * np.sin(X * 1.3))
    c.over((0, c.h, 0, c.w), CHALK, np.clip(haze * edge * streaks * (0.65 + 0.35 * _wrap(_TOOTH, c.h, c.w)), 0, 1))
    return c.image()
