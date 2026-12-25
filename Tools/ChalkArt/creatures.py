"""Wildlife. One parametric quadruped (deer, rabbit, wolf) and one bird, posed by a few numbers per frame."""
from chalk import *

L, D = 0.040, 0.022
TAU = 2 * np.pi


def bend(hip, foot, upper, lower, side):
    """Knee of a two-part leg. side=+1 bends forwards, -1 backwards."""
    hip, foot = np.asarray(hip, float), np.asarray(foot, float)
    d = foot - hip
    reach = min(np.hypot(*d), (upper + lower) * 0.998)
    u = d / (np.hypot(*d) + 1e-9)
    a = (upper ** 2 - lower ** 2 + reach ** 2) / (2 * reach)
    h = np.sqrt(max(0.0, upper ** 2 - a ** 2))
    return hip + u * a + np.array([-u[1], u[0]]) * h * side, hip + u * reach


class Beast:
    """Proportions in units, facing right, feet on y = 0."""

    def __init__(self, box, back, length, chest, waist, rump, neck, head, leg, foot, seed, skull=None, belly=0.42):
        self.skull, self.belly = skull or (head * 0.36, head * 0.20), belly
        self.box, self.back, self.length = box, back, length
        self.chest, self.waist, self.rump = chest, waist, rump
        self.neck, self.head, self.leg, self.foot, self.seed = neck, head, leg, foot, seed

    def draw(self, feet, lift=0.0, pitch=0.0, stretch=0.0, neck=60, look=-20, details=None, **more):
        """feet: near fore, far fore, near hind, far hind as (x, y) relative to where they stand."""
        c = Canvas(*self.box, seed=self.seed)
        X, Y = c.grid((0, c.h, 0, c.w))
        half = self.length / 2 + stretch
        tilt = np.sin(np.radians(pitch)) * half
        shoulder = np.array([half, self.back + lift + tilt])
        hip = np.array([-half, self.back + lift - tilt])
        up = np.array([np.cos(np.radians(neck)), np.sin(np.radians(neck))])
        nape = shoulder + up * self.neck
        ahead = np.array([np.cos(np.radians(look)), np.sin(np.radians(look))])
        nose = nape + ahead * self.head

        def leg(at, stand, step, hind):
            foot = np.array([stand + step[0], step[1]])
            total = self.back - self.chest * 0.35
            start = at + np.array([0.0, -self.chest * 0.35])
            knee, end = bend(start, foot, total * 0.54, total * 0.54, -1 if hind else 1)
            toe = end + np.array([self.foot, 0.0])
            r = self.leg
            thigh = r * (2.1 if hind else 1.6)
            return blend(sd_limb(X, Y, [start, knee], [thigh, r]), blend(
                sd_limb(X, Y, [knee, end], [r, r * 0.78]), sd_limb(X, Y, [end, toe], [r * 0.85, r * 0.7]), 0.015), 0.02)

        ground = smoothstep(-0.005, 0.02, Y)
        far = np.minimum(leg(shoulder - (0.02, 0), half + 0.10, feet[1], False), leg(hip + (0.05, 0), -half + 0.12, feet[3], True))
        if details:
            details(c, "behind", dict(nape=nape, nose=nose, ahead=ahead, shoulder=shoulder, hip=hip, X=X, Y=Y, **more))
        c.silhouette(far, L * 0.8, mask=ground)
        middle = (shoulder + hip) / 2 + np.array([0, 0.02])
        body = sd_limb(X, Y, curve([hip, middle, shoulder], steps=6), [self.rump, self.waist, self.chest])
        throat = sd_limb(X, Y, [shoulder, nape], [self.chest * 0.78, self.skull[0] * 0.95])
        skull = sd_limb(X, Y, [nape, nose], list(self.skull))
        field = blend(blend(body, throat, 0.07), skull, 0.03)
        near = np.minimum(leg(shoulder, half, feet[0], False), leg(hip, -half, feet[2], True))
        field = blend(field, near, 0.045)
        c.silhouette(field, L, mask=ground)
        # Belly tone.
        a, b = hip + (0.02, -self.rump * 0.35), shoulder + (0.0, -self.chest * 0.35)
        c.shade([a, b, b - (0, self.chest * 0.55), middle - (0, self.waist * 0.92), a - (0, self.rump * 0.5)], self.belly, angle=8)
        if details:
            details(c, "front", dict(nape=nape, nose=nose, ahead=ahead, shoulder=shoulder, hip=hip, X=X, Y=Y, **more))
        return c.image()


def on(at, ahead, forward, up):
    side = np.array([-ahead[1], ahead[0]])
    return np.asarray(at) + ahead * forward + side * up


def eye(c, p, r, colour=CHALK):
    c.fill(ellipse(*p, r, r), colour, 0.95)


def point(c, p, ahead, angle, length, base, line=L * 0.8):
    """A stiff, pointed ear."""
    turn = np.degrees(np.arctan2(ahead[1], ahead[0])) + angle
    c.fill(transform([(-0.03, -base), (length, 0), (-0.03, base)], turn, 1, p))
    c.line(transform([(0, -base), (length * 0.55, -base * 0.62), (length, 0), (length * 0.5, base * 0.55), (0, base)], turn, 1, p), line, taper=0.1)


def ear(c, p, ahead, angle, length, width=0.4, colour=CHALK, line=L * 0.8):
    base = np.degrees(np.arctan2(ahead[1], ahead[0]))
    shape = curve([(0, -length * width * 0.4), (length * 0.5, -length * width * 0.6), (length, 0), (length * 0.5, length * width * 0.6), (0, length * width * 0.4)], steps=6)
    c.shape(transform(shape, base + angle, 1, p), line, colour)


# ------------------------------------------------------------------ deer

DEER = Beast((-1.15, -0.06, 1.35, 2.25), back=0.98, length=0.86, chest=0.235, waist=0.20, rump=0.225, neck=0.50, head=0.34, leg=0.046, foot=0.045, seed=61)


def deer_details(c, when, k):
    nape, nose, ahead = k["nape"], k["nose"], k["ahead"]
    if when == "behind":
        ear(c, on(nape, ahead, -0.02, 0.08), ahead, 128, 0.20)
        return
    flick = k.get("ear", 0)
    # Antlers: one swept beam with three tines, and a paler one behind it.
    for shift, strength, width in ((0.055, 0.6, 0.026), (0.0, 1.0, 0.034)):
        root = on(nape, ahead, 0.03 + shift, 0.10)
        beam = curve([root, root + (-0.10, 0.17), root + (-0.07, 0.36), root + (0.07, 0.50)], steps=8)
        c.line(beam, width, strength=strength, taper=0.5)
        for i, tip in ((8, (0.13, 0.10)), (15, (0.15, 0.09)), (19, (-0.09, 0.12))):
            c.line(curve([beam[i], beam[i] + np.multiply(tip, (0.6, 0.35)), beam[i] + tip], steps=5), width * 0.85, strength=strength, taper=0.6)
    ear(c, on(nape, ahead, -0.05, 0.05), ahead, 150 + flick, 0.21)
    eye(c, on(nape, ahead, 0.10, 0.035), 0.022)
    c.fill(ellipse(*on(nose, ahead, 0.045, 0.012), 0.028, 0.024), CHALK, 0.9)
    tail = k["hip"] + (-0.21, 0.08)
    wag = k.get("tail", 0)
    c.shape(transform(curve([(0, 0.05), (-0.13, 0.03), (-0.17, -0.09), (-0.05, -0.08)], True), wag, 1, tail), L * 0.75)
    for dx, dy in ((-0.30, 0.09), (-0.14, 0.12), (0.03, 0.10), (-0.22, -0.01), (-0.05, 0.01)):
        p = (k["shoulder"] + k["hip"]) / 2 + (dx * 1.05, dy)
        c.line(ellipse(*p, 0.013, n=8), 0.018, strength=0.75, closed=True)


# ------------------------------------------------------------------ wolf

WOLF = Beast((-1.35, -0.06, 1.35, 1.55), back=0.76, length=0.76, chest=0.255, waist=0.155, rump=0.175, neck=0.30, head=0.30, leg=0.050, foot=0.075, seed=62, skull=(0.135, 0.058))


def wolf_details(c, when, k):
    nape, nose, ahead = k["nape"], k["nose"], k["ahead"]
    if when == "behind":
        point(c, on(nape, ahead, 0.02, 0.10), ahead, 88 + k.get("ears", 0), 0.19, 0.055)
        t = k["hip"] + (-0.10, 0.03)
        a = np.radians(k.get("tail", 205))
        u = np.array([np.cos(a), np.sin(a)])
        side = np.array([-u[1], u[0]])
        c.shape(curve([t + side * 0.06, t + u * 0.24 + side * 0.12, t + u * 0.56, t + u * 0.26 - side * 0.10, t - side * 0.05], steps=7), L * 0.85)
        return
    point(c, on(nape, ahead, -0.045, 0.095), ahead, 102 + k.get("ears", 0), 0.21, 0.065)
    # Ruff under the throat.
    for f in (0.15, 0.45, 0.75):
        p = k["shoulder"] + (0.17, -0.10) + (nape - k["shoulder"] + (-0.05, -0.02)) * f
        c.line([p, p + (-0.05, -0.085)], D * 1.1, strength=0.8, taper=0.6)
    # Raised hackles, in the colour of danger.
    raised = k.get("hackles", 0.5)
    a, b = k["shoulder"] + (-0.36, 0.20), nape + (-0.13, 0.03)
    for t in np.linspace(0.0, 1.0, 6):
        p = a + (b - a) * t + (0, 0.045 * np.sin(np.pi * t))
        c.line([p, p + np.array([-0.085, 0.055]) * (0.6 + raised)], 0.030, RED, taper=0.7)
    brow = on(nape, ahead, 0.10, 0.045)
    eye(c, brow, 0.026, RED)
    c.line([on(brow, ahead, -0.045, 0.055), on(brow, ahead, 0.045, 0.018)], 0.024, taper=0.3)
    gape = k.get("jaw", 0.0)
    if gape > 0.05:
        hinge = on(nape, ahead, 0.10, -0.055)
        lower = hinge + transform([(0.25, 0.0)], np.degrees(np.arctan2(ahead[1], ahead[0])) - 38 * gape)[0]
        upper = on(nose, ahead, 0.03, -0.055)
        c.fill([hinge, upper, lower])
        c.line([hinge, lower], L, taper=0.2)
        for f in (0.45, 0.72, 0.95):
            p = hinge + (upper - hinge) * f
            c.line([p, p + (lower - upper) * 0.30], 0.026, RED, taper=0.7)
    else:
        c.line([on(nose, ahead, 0.04, -0.035), on(nape, ahead, 0.15, -0.045)], D, strength=0.8)
    c.fill(ellipse(*on(nose, ahead, 0.055, 0.025), 0.034, 0.028), CHALK, 0.9)


# ------------------------------------------------------------------ rabbit

RABBIT = Beast((-0.62, -0.06, 0.62, 0.95), back=0.215, length=0.20, chest=0.125, waist=0.165, rump=0.175, neck=0.17, head=0.085, leg=0.036, foot=0.07, seed=63, skull=(0.088, 0.058), belly=0.0)


def rabbit_details(c, when, k):
    nape, nose, ahead = k["nape"], k["nose"], k["ahead"]
    lean = k.get("ears", 0)
    if when == "behind":
        ear(c, on(nape, ahead, 0.0, 0.07), ahead, 98 + lean, 0.30, 0.24, line=L * 0.75)
        return
    ear(c, on(nape, ahead, -0.045, 0.06), ahead, 118 + lean, 0.31, 0.26, line=L * 0.8)
    eye(c, on(nape, ahead, 0.035, 0.025), 0.021)
    c.fill(ellipse(*on(nose, ahead, 0.028, 0.006), 0.016, 0.014), CHALK, 0.9)
    tuft = k["hip"] + (-0.185, 0.02)
    c.shape(ellipse(*tuft, 0.062, 0.058), L * 0.75).shade(ellipse(*tuft, 0.05, 0.05), 0.5, angle=40)
    c.line(curve([k["hip"] + (0.02, 0.09), k["hip"] + (0.115, 0.0), k["hip"] + (0.06, -0.10)]), D, strength=0.8)


# ------------------------------------------------------------------ motions

STILL = [(0, 0)] * 4


def graze(i, n=20):
    """Head down, two bites, then a look around."""
    t = i / n
    down = smoothstep(0.0, 0.14, t) * (1 - smoothstep(0.58, 0.72, t))
    chew = np.sin(TAU * t * 5) * (1 if 0.16 < t < 0.56 else 0.25)
    return DEER.draw([(0.0, 0), (0.05, 0), (0.0, 0), (0.02, 0)], lift=-0.01 * down, neck=66 - 112 * down + 2.0 * chew, look=-18 - 38 * down + 3 * chew,
                     details=deer_details, ear=16 * np.sin(TAU * t * 2) * (1 - down), tail=22 * max(0, np.sin(TAU * t * 3)) * (t > 0.7))


def stride(phase, length, height, duty=0.62):
    """Foot path of a walk or trot: on the ground for part of the cycle, then swung forward."""
    p = phase % 1
    if p < duty:
        return length * (0.5 - p / duty), 0.0
    s = (p - duty) / (1 - duty)
    return length * (-0.5 + s * s * (3 - 2 * s)), height * np.sin(np.pi * s)


def deer_walk(i, n=12):
    t = i / n
    feet = [stride(t + o, 0.40, 0.13) for o in (0.0, 0.5, 0.75, 0.25)]
    return DEER.draw(feet, lift=0.012 * np.sin(2 * TAU * t), neck=56 + 3 * np.sin(TAU * t), look=-22, details=deer_details)


def gallop(beast, details, i, n, reach, height, bound, neck, look, **more):
    """Gathered under the body, push off, stretched in the air, land in front."""
    t = i / n
    fore, hind = np.cos(TAU * t), np.cos(TAU * t + 2.6)
    up = lambda s: height * max(0.0, s)
    feet = [(reach * fore, up(np.sin(TAU * t + 0.2) * -1)), (reach * np.cos(TAU * t - 0.45), up(-np.sin(TAU * t - 0.25))),
            (reach * hind, up(-np.sin(TAU * t + 2.6))), (reach * np.cos(TAU * t + 2.2), up(-np.sin(TAU * t + 2.2)))]
    rise = bound * (0.5 - 0.5 * np.cos(TAU * t + 0.9))
    feet = [(x, y + rise * 0.8) for x, y in feet]
    return beast.draw(feet, lift=rise, pitch=7 * np.sin(TAU * t + 0.4), stretch=0.045 * np.cos(TAU * t + 0.4), neck=neck + 6 * np.sin(TAU * t), look=look, details=details, **more)


def deer_run(i, n=10):
    return gallop(DEER, deer_details, i, n, 0.46, 0.34, 0.20, 44, -14, tail=-60)


def rabbit_idle(i, n=16):
    t = i / n
    sniff = np.sin(TAU * t * 4) * (t < 0.6)
    return RABBIT.draw([(0.03, 0), (0.06, 0), (0.05, 0), (0.08, 0)], lift=0.004 * np.sin(TAU * t), neck=56, look=-14 + 5 * sniff,
                       details=rabbit_details, ears=14 * max(0, np.sin(TAU * (t - 0.6) * 2.5)) * (t > 0.6))


def rabbit_run(i, n=10):
    return gallop(RABBIT, rabbit_details, i, n, 0.16, 0.10, 0.20, 34, -12, ears=38)


def wolf_idle(i, n=12):
    t = i / n
    return WOLF.draw([(0.02, 0), (0.08, 0), (0, 0), (0.05, 0)], lift=0.010 * np.sin(TAU * t), neck=24 + 4 * np.sin(TAU * t), look=-12, details=wolf_details,
                     tail=226 + 7 * np.sin(TAU * t), ears=7 * np.sin(TAU * t), hackles=0.3)


def wolf_walk(i, n=12):
    t = i / n
    feet = [stride(t + o, 0.38, 0.10) for o in (0.0, 0.5, 0.75, 0.25)]
    return WOLF.draw(feet, lift=-0.02 + 0.012 * np.sin(2 * TAU * t), neck=8, look=-14, details=wolf_details, tail=218, hackles=0.4)


def wolf_run(i, n=10):
    return gallop(WOLF, wolf_details, i, n, 0.42, 0.24, 0.13, 20, -6, tail=184, ears=30, hackles=0.8, jaw=0.35)


def wolf_windup(i, n=5):
    """Crouch right down with the hackles up: the moment to jump."""
    t = smoothstep(0, 0.6, i / (n - 1))
    shake = 0.008 * (-1) ** i
    return WOLF.draw([(0.10 * t + shake, 0), (0.18 * t, 0), (0.10 * t, 0), (0.16 * t, 0)], lift=-0.21 * t, pitch=-13 * t, neck=20 + 8 * t, look=-6,
                     details=wolf_details, tail=205 - 45 * t, ears=36 * t, hackles=0.6 + 0.9 * t, jaw=0.6 * t)


def wolf_strike(i, n=6):
    key = [(0.10, 14, 0.09, 1.0), (0.17, 6, 0.13, 1.0), (0.12, -4, 0.10, 0.1), (0.04, -8, 0.04, 0.0), (0.0, -3, 0.0, 0.0), (0, 0, 0, 0)][i]
    lift, pitch, stretch, jaw = key
    air = lift * 1.2
    a = stretch / 0.13
    return WOLF.draw([(0.34 * a, air * 1.5), (0.26 * a, air * 1.2), (-0.36 * a, air * 0.5), (-0.30 * a, air * 0.4)], lift=lift, pitch=pitch, stretch=stretch, neck=14, look=-6,
                     details=wolf_details, tail=176, ears=36, hackles=1.2, jaw=jaw)


# ------------------------------------------------------------------ bird

BIRD_BOX = (-0.62, -0.42, 0.62, 0.62)


def bird(body, tilt, wing=None, peck=0.0, legs=True, folded=True):
    """body: height of the breast. wing: angle in degrees while flying."""
    c = Canvas(*BIRD_BOX, seed=64)
    X, Y = c.grid((0, c.h, 0, c.w))
    at = lambda p: transform(p, tilt, 1, (0, body))
    if legs:
        for x in (-0.03, 0.05):
            c.line([(x, body - 0.09), (x + 0.015, 0.0)], 0.022, taper=0).line([(x - 0.03, 0.005), (x + 0.075, 0.005)], 0.022, taper=0.2)
    if wing is not None:  # far wing
        c.shape(at(feathers(wing * 0.8 + 8, 0.9)), L * 0.7, strength=0.7)
    c.shape(at([(-0.15, 0.03), (-0.40, 0.075), (-0.41, -0.005), (-0.15, -0.05)]), L * 0.75)
    head = at([(0.17 + 0.03 * peck, 0.115 - 0.10 * peck)])[0]
    trunk = sd_limb(X, Y, at([(-0.13, 0.0), (0.02, -0.01), (0.10, 0.02)]), [0.075, 0.125, 0.11])
    field = blend(trunk, np.hypot(X - head[0], Y - head[1]) - 0.082, 0.05)
    c.silhouette(field, L * 0.9)
    beak = np.radians(tilt - 60 * peck)
    u = np.array([np.cos(beak), np.sin(beak)])
    s = np.array([-u[1], u[0]])
    c.shape([head + u * 0.07 + s * 0.028, head + u * 0.165, head + u * 0.07 - s * 0.028], 0.024, YELLOW)
    eye(c, head + u * 0.022 + s * 0.022, 0.017)
    if wing is not None:
        c.shape(at(feathers(wing, 1.0)), L * 0.85)
        w = feathers(wing, 1.0)
        for f in (0.45, 0.65):
            c.line(at([w[0] + (w[len(w) // 2] - w[0]) * f, w[-1] + (w[len(w) // 2] - w[-1]) * f]), D * 0.9, strength=0.7)
    elif folded:
        c.line(at(curve([(0.05, 0.06), (-0.06, -0.055), (-0.24, 0.02)])), D * 1.2, strength=0.9)
        c.line(at(curve([(0.02, 0.0), (-0.08, -0.02), (-0.20, 0.025)])), D, strength=0.7)
    return c.image()


def feathers(angle, size):
    """A wing pointing along the angle, wide at the root."""
    shape = curve([(0.0, 0.07), (0.20, 0.10), (0.42, 0.03), (0.30, -0.055), (0.14, -0.085), (0.0, -0.075)], steps=6) * size
    return transform(shape, angle, 1, (-0.02, 0.05))


def bird_peck(i, n=16):
    t = i / n
    dip = max(np.exp(-((t - 0.25) / 0.05) ** 2), np.exp(-((t - 0.42) / 0.05) ** 2))
    return bird(0.225 - 0.03 * dip, 14 - 44 * dip, peck=0.5 * dip)


def bird_fly(i, n=8):
    t = i / n
    beat = np.cos(TAU * t)
    return bird(0.03 - 0.035 * beat, 12, wing=178 - 78 * beat, legs=False)


SHEETS = dict(
    Deer=(DEER.box, [(graze, 20), (deer_walk, 12), (deer_run, 10)]),
    Rabbit=(RABBIT.box, [(rabbit_idle, 16), (rabbit_run, 10)]),
    Wolf=(WOLF.box, [(wolf_idle, 12), (wolf_walk, 12), (wolf_run, 10), (wolf_windup, 5), (wolf_strike, 6)]),
    Bird=(BIRD_BOX, [(bird_peck, 16), (bird_fly, 8)]),
)


def creature(name, motion, i):
    return SHEETS[name][1][motion][0](i)


if __name__ == "__main__":
    import sys
    from concurrent.futures import ProcessPoolExecutor
    from PIL import Image
    pick = sys.argv[1:] or list(SHEETS)
    with ProcessPoolExecutor(10) as pool:
        for name in pick:
            rows = []
            for m, (_, count) in enumerate(SHEETS[name][1]):
                shown = np.unique(np.linspace(0, count - 1, 8).astype(int))
                rows.append(list(pool.map(creature, [name] * len(shown), [m] * len(shown), shown)))
            h, w = rows[0][0].shape[:2]
            page = Image.new("RGB", (w * 8, h * len(rows)), tuple(int(v * 255) for v in BOARD))
            for r, row in enumerate(rows):
                for k, f in enumerate(row):
                    tile = Image.fromarray(f)
                    page.paste(tile, (k * w, r * h), tile)
            page.thumbnail((2000, 2000))
            page.save(f"out_{name}.png")
