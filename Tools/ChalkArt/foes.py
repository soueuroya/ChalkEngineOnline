"""Enemies of the later miles: crows and eagles share one parametric raptor, the snake is a tube along a curve."""
from chalk import *

L, D = 0.040, 0.022
TAU = 2 * np.pi


class Raptor:
    def __init__(self, box, size, body, tail, wing, head, beak, seed, tone, pale=False):
        self.box, self.size, self.body, self.tail, self.wing, self.head, self.beak = box, size, body, tail, wing, head, beak
        self.seed, self.tone, self.pale = seed, tone, pale

    def quill(self, angle, sweep, scale):
        """A wing that points along the angle, with fingers at its tip. sweep folds the tip backwards."""
        n, w = self.wing * scale, self.body
        front = curve([(0.0, w * 0.55), (n * 0.45, w * 0.95), (n * 0.86, w * 0.55)], steps=6)
        fingers = []
        for i in range(4):
            t = i / 3
            fingers += [(n * (1.02 - 0.13 * t), w * (0.42 - 0.62 * t)), (n * (0.80 - 0.09 * t), w * (0.18 - 0.52 * t))]
        back = [(n * 0.46, -w * 0.62), (n * 0.30, -w * 0.50), (n * 0.20, -w * 0.72), (0.0, -w * 0.45)]
        p = np.vstack([front, fingers, back])
        p[:, 1] -= sweep * np.square(np.clip(p[:, 0] / n, 0, 1)) * n
        return transform(p, angle, 1, (-w * 0.1, w * 0.35))

    def draw(self, y, tilt=0.0, wing=None, sweep=0.0, gape=0.0, legs="stand", neck=0.0, x=0.0, folded=True):
        c = Canvas(*self.box, seed=self.seed)
        X, Y = c.grid((0, c.h, 0, c.w))
        s = self.size
        at = lambda p: transform(np.asarray(p, float) * s, tilt, 1, (x, y))
        b = self.body * s
        horn = YELLOW if self.pale else CHALK
        if legs == "stand":
            for dx in (-0.05, 0.06):
                c.line([(x + dx * s, y - b * 0.6), (x + dx * s + 0.02, 0.0)], L * 0.9, horn, taper=0)
                c.line([(x + dx * s - 0.05, 0.008), (x + dx * s + 0.10, 0.008)], L * 0.9, horn, taper=0.2)
        elif legs == "strike":
            for dx in (0.02, 0.12):
                knee, foot = at([(dx, -self.body * 0.7)])[0], at([(dx + 0.10, -self.body * 1.9)])[0]
                c.line([knee, foot], L, horn, taper=0)
                for a in (-75, -45, -12):
                    c.line([foot, foot + 0.11 * s * np.array([np.cos(np.radians(a + tilt)), np.sin(np.radians(a + tilt))])], L * 0.8, horn, taper=0.6)
        if wing is not None:
            far = transform(self.quill(wing - 14, sweep, 0.9) * s, tilt, 1, (x + 0.06 * s, y))
            c.shape(far, L * 0.7, strength=0.7).shade(far, self.tone * 0.7, angle=30)
        t = self.tail
        tail = at([(-0.14, 0.05), (-0.20 - t * 0.7, 0.07), (-0.20 - t, 0.10), (-0.17 - t, 0.02), (-0.21 - t, -0.03), (-0.16 - t, -0.07), (-0.14, -0.08)])
        c.shape(tail, L * 0.85).shade(tail, self.tone, angle=10 + tilt)
        head = at([(0.25, 0.13 + neck)])[0]
        trunk = sd_limb(X, Y, at([(-0.17, 0.0), (0.02, -0.01), (0.15, 0.04)]), [b * 0.6, b, b * 0.85])
        throat = sd_limb(X, Y, np.vstack([at([(0.12, 0.04)]), [head]]), [b * 0.75, self.head * s])
        c.silhouette(blend(trunk, throat, 0.05), L)
        c.shade(at(ellipse(-0.03, -0.01, 0.20, self.body * 0.8)), self.tone, angle=12 + tilt)
        a = np.radians(tilt)
        u = np.array([np.cos(a), np.sin(a)])
        v = np.array([-u[1], u[0]])
        r, k = self.head * s, self.beak * s
        if self.pale:  # the white head of an eagle
            c.shade(ellipse(*head, r * 1.05, r * 1.0), 1.1)
            for f in (0.5, 0.9):
                c.line([head - u * r * 0.9 * f - v * r * 0.4, head - u * r * (0.9 * f + 0.7) - v * r * 0.9], D * 1.2, taper=0.6)
        hook = v * -k * 0.35 if self.pale else v * -k * 0.08
        up, down = u * np.cos(gape * 0.45) + v * np.sin(gape * 0.45), u * np.cos(gape * 0.6) - v * np.sin(gape * 0.6)
        c.shape([head + u * r * 0.7 - v * r * 0.45, head + u * r * 0.7 + down * k * 0.8 - v * r * 0.3, head + u * r * 0.75 - v * r * 0.05], L * 0.7, horn)
        c.shape(curve([head + u * r * 0.65 + v * r * 0.45, head + u * r * 0.8 + up * k * 0.75 + v * r * 0.3, head + u * r * 0.8 + up * k + hook, head + u * r * 0.75 - v * r * 0.10], True, 4), L * 0.75, horn)
        c.fill(ellipse(*(head + u * r * 0.25 + v * r * 0.15), r * 0.38), BOARD).fill(ellipse(*(head + u * r * 0.28 + v * r * 0.15), r * 0.26), RED)
        c.line([head - u * r * 0.15 + v * r * 0.75, head + u * r * 0.75 + v * r * 0.35], D * 1.5, taper=0.3)
        if wing is not None:
            near = transform(self.quill(wing, sweep, 1.0) * s, tilt, 1, (x, y))
            c.shape(near, L * 0.95).shade(near, self.tone, angle=wing + tilt)
        elif folded:
            fold = at(curve([(0.12, 0.07), (-0.04, 0.075), (-0.30, 0.03), (-0.34, -0.01), (-0.10, -0.08), (0.08, -0.05)], True, 5))
            c.shape(fold, L * 0.75).shade(fold, self.tone, angle=8 + tilt)
        return c.image()


CROW = Raptor((-0.95, -0.55, 0.95, 1.05), 1.0, 0.135, 0.22, 0.62, 0.088, 0.17, 66, 0.62)
EAGLE = Raptor((-1.75, -0.75, 1.75, 2.45), 1.75, 0.150, 0.24, 0.78, 0.082, 0.12, 67, 0.42, pale=True)


def crow_idle(i, n=12):
    t = i / n
    dip = np.exp(-((t - 0.35) / 0.07) ** 2) + np.exp(-((t - 0.6) / 0.07) ** 2)
    return CROW.draw(0.27 - 0.03 * dip, 12 - 40 * dip, gape=0.6 * (t > 0.82))


def crow_fly(i, n=8):
    beat = np.cos(TAU * i / n)
    return CROW.draw(0.27 - 0.05 * beat, 4, wing=112 + 62 * beat, sweep=0.14 * beat, legs=None)


def crow_hover(i, n=8):
    """Flaps on the spot and shouts: the warning."""
    beat = np.cos(TAU * i * 2 / n)
    return CROW.draw(0.27 - 0.04 * beat, 26, wing=96 + 58 * beat, sweep=0.12 * beat, legs="strike", gape=1.0)


def crow_swoop(i, n=4):
    return CROW.draw(0.27, -20 + 3 * i, wing=158 + 4 * i, sweep=-0.20, legs="strike", gape=0.7)


def eagle_idle(i, n=8):
    """On the ground with its wings half open, winded."""
    pant = np.sin(TAU * i / n)
    return EAGLE.draw(0.46 + 0.012 * pant, 8, wing=196 + 4 * pant, sweep=-0.10, gape=0.5 + 0.4 * pant, neck=-0.03)


def eagle_fly(i, n=12):
    """Two beats, then a glide."""
    t = i / n
    beat = np.cos(TAU * t * 2) if t < 0.5 else 1 - 0.55 * np.sin(np.pi * (t - 0.5) * 2)
    return EAGLE.draw(0.50 - 0.06 * beat, 3, wing=122 + 46 * beat, sweep=0.10 * beat, legs=None)


def eagle_hover(i, n=8):
    beat = np.cos(TAU * i / n)
    return EAGLE.draw(0.52 - 0.06 * beat, 22, wing=100 + 50 * beat, sweep=0.12 * beat, legs="strike", gape=1.0)


def eagle_stoop(i, n=4):
    """Straight down, wings pulled in."""
    return EAGLE.draw(0.62, [-30, -58, -66, -68][i], wing=172, sweep=-0.10, legs="strike", gape=0.3)


# ------------------------------------------------------------------ snake

SNAKE_BOX = (-0.95, -0.06, 1.35, 1.0)


def snake(body, head, look=0.0, gape=0.0, tongue=0.0, rattle=0.0, coil=0.0, radius=0.075, seed=68):
    """body: the curve from tail to neck. head: where it ends. coil: how much of it lies in rings."""
    c = Canvas(*SNAKE_BOX, seed=seed)
    X, Y = c.grid((0, c.h, 0, c.w))
    ground = smoothstep(-0.005, 0.02, Y)
    path = curve([*body, head], steps=12)
    tail = path[0]
    # The rattle stands up behind.
    tip = tail + np.array([-0.10 + rattle * 0.05, 0.20])
    c.line(curve([tail + (0.06, -0.03), tail + (-0.05, 0.04), tip]), L * 1.6, taper=0.2)
    for k in range(3):
        p = tip + np.array([-0.005 * k + rattle * 0.03, 0.045 * k])
        c.shape(ellipse(*p, 0.038 - 0.007 * k, 0.026), D * 1.3, YELLOW)
    if coil > 0:
        for k, (w, y) in enumerate(((0.40, 0.075), (0.32, 0.19), (0.22, 0.295))):
            ring = sd_limb(X, Y, [(-w * coil - 0.08, y), (w * coil - 0.08, y)], [radius * 1.05, radius * 1.05])
            c.silhouette(ring, L * 0.95, mask=ground)
            for q in np.linspace(-w, w, 6 - k):
                c.line([(q - 0.12, y + 0.045), (q - 0.08, y - 0.01), (q - 0.04, y + 0.045)], D * 1.2, GREEN, 0.9)
    field = sd_limb(X, Y, path, [radius * 0.45, radius, radius * 1.05, radius * 0.9])
    c.silhouette(field, L, mask=ground)
    # Diamonds along the back.
    d = np.gradient(path, axis=0)
    d /= np.linalg.norm(d, axis=1)[:, None] + 1e-9
    side = np.stack([-d[:, 1], d[:, 0]], 1)
    for k in range(6, len(path) - 5, 5):
        p = path[k]
        c.line([p - d[k] * 0.035 + side[k] * 0.05, p - side[k] * 0.005, p + d[k] * 0.035 + side[k] * 0.05], D * 1.2, GREEN, 0.9, taper=0.2)
    a = np.radians(look)
    u = np.array([np.cos(a), np.sin(a)])
    v = np.array([-u[1], u[0]])
    head = np.asarray(head, float)
    if tongue > 0:
        root = head + u * 0.22 - v * 0.02
        end = root + u * 0.10 * tongue
        c.line([root, end], D * 1.3, RED, taper=0)
        for q in (-1, 1):
            c.line([end, end + u * 0.05 + v * 0.035 * q], D * 1.2, RED, taper=0.4)
    low = u * np.cos(gape * 0.7) - v * np.sin(gape * 0.7)
    if gape > 0.05:
        c.shape(curve([head - u * 0.04 - v * 0.05, head + low * 0.13 - v * 0.05, head + low * 0.23, head + low * 0.12 + v * 0.01], True, 5), L * 0.8)
    high = u * np.cos(gape * 0.35) + v * np.sin(gape * 0.35)
    w = np.array([-high[1], high[0]])
    c.shape(curve([head - high * 0.09 + w * 0.03, head + high * 0.02 + w * 0.105, head + high * 0.17 + w * 0.06, head + high * 0.24 - w * 0.01, head + high * 0.10 - w * 0.05, head - high * 0.07 - w * 0.06], True, 6), L * 0.95)
    if gape > 0.05:
        for f in (0.15, 0.20):
            p = head + high * f - w * 0.03
            c.line([p, p - w * 0.075], D * 1.5, CHALK, taper=0.7)
    c.fill(ellipse(*(head + high * 0.075 + w * 0.045), 0.028), RED)
    c.line([head + high * 0.02 + w * 0.10, head + high * 0.13 + w * 0.05], D * 1.4, taper=0.3)
    return c.image()


def snake_idle(i, n=12):
    """Coiled up and nearly invisible, but for the tongue."""
    t = i / n
    breath = 0.008 * np.sin(TAU * t)
    return snake([(-0.42, 0.07), (0.05, 0.30), (0.0, 0.40 + breath)], (0.12, 0.42 + breath), look=-6, tongue=1.0 if i in (3, 4, 7, 8) else 0.0, coil=1.0)


def snake_windup(i, n=8):
    t = smoothstep(0, 0.5, i / (n - 1))
    shake = (-1) ** i
    return snake([(-0.45, 0.07), (-0.02, 0.32), (0.13 - 0.05 * t, 0.42 + 0.10 * t), (-0.10 - 0.08 * t, 0.50 + 0.17 * t)],
                 (0.10 - 0.14 * t + 0.006 * shake, 0.48 + 0.24 * t), look=-10 * t, gape=0.9 * t, tongue=1 - t, rattle=shake, coil=1.0)


def snake_strike(i, n=5):
    out = [0.55, 1.0, 1.0, 0.75, 0.3][i]
    return snake([(-0.45, 0.07), (-0.10, 0.22), (0.20, 0.42), (0.30 + 0.25 * out, 0.42)], (0.45 + 0.52 * out, 0.42 - 0.06 * out), look=-6, gape=[1, 1, 0.3, 0.1, 0][i], coil=0.8)


def snake_slither(i, n=10):
    t = TAU * i / n
    x = np.linspace(-0.62, 0.38, 9)
    return snake([(q, 0.085 + 0.055 * (1 + np.sin(q * 11 - t)) * 0.6) for q in x], (0.52, 0.16), look=0, tongue=float(i % 5 < 2))


SHEETS = dict(
    Crow=(CROW.box, [(crow_idle, 12), (crow_fly, 8), (crow_hover, 8), (crow_swoop, 4)]),
    Eagle=(EAGLE.box, [(eagle_idle, 8), (eagle_fly, 12), (eagle_hover, 8), (eagle_stoop, 4)]),
    Snake=(SNAKE_BOX, [(snake_idle, 12), (snake_slither, 10), (snake_windup, 8), (snake_strike, 5)]),
)
