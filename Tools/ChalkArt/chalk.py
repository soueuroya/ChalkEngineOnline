"""Chalk renderer: vector paths and silhouettes in, chalk-on-blackboard sprites out.

Units are world units with Y up. Shapes are always filled with the board colour, so whatever is drawn
later hides what is behind it and no outline ever shows through another outline.
"""
import numpy as np
from scipy.ndimage import gaussian_filter

PPU = 150
BOARD = np.array([0.105, 0.135, 0.125])
CHALK = np.array([0.95, 0.95, 0.92])
ORANGE = np.array([1.0, 0.62, 0.36])
RED = np.array([1.0, 0.45, 0.40])
YELLOW = np.array([1.0, 0.85, 0.42])
GREEN = np.array([0.62, 0.92, 0.66])
VIOLET = np.array([0.80, 0.72, 1.0])
BLUE = np.array([0.66, 0.86, 1.0])


# ------------------------------------------------------------------ board texture

def _tile_noise(size, sigma, seed):
    noise = gaussian_filter(np.random.default_rng(seed).standard_normal((size, size)), sigma, mode="wrap")
    order = noise.ravel().argsort().argsort().reshape(noise.shape)
    return order / (noise.size - 1.0)  # uniform in 0..1


_SIZE = 1024
# The tooth of the board: fine grain plus slightly larger pits, fixed in space so frames do not buzz.
_TOOTH = 0.62 * _tile_noise(_SIZE, 0.75, 1) + 0.38 * _tile_noise(_SIZE, 1.9, 2)
_PRESSURE = _tile_noise(_SIZE, 26, 3)
_STREAK = gaussian_filter(np.random.default_rng(4).standard_normal((_SIZE, _SIZE)), (1.0, 14), mode="wrap")
_STREAK = _STREAK.ravel().argsort().argsort().reshape(_STREAK.shape) / (_STREAK.size - 1.0)


def _wrap(texture, height, width, oy=0, ox=0):
    return texture[np.ix_((np.arange(height) + oy) % _SIZE, (np.arange(width) + ox) % _SIZE)]


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ paths

def curve(points, closed=False, steps=14):
    """Centripetal-ish Catmull-Rom through the points."""
    p = np.asarray(points, float)
    n = len(p)
    if n < 3 and not closed:
        return p
    out = []
    for i in range(n if closed else n - 1):
        p1, p2 = p[i], p[(i + 1) % n]
        p0 = p[(i - 1) % n] if closed or i > 0 else 2 * p1 - p2
        p3 = p[(i + 2) % n] if closed or i + 2 < n else 2 * p2 - p1
        t = np.linspace(0, 1, steps, endpoint=False)[:, None]
        out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2
                          + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    if not closed:
        out.append(p[-1:])
    return np.vstack(out)


def rounded(points, radius, steps=7):
    """Closed polygon with rounded corners. radius may be one value or one per corner."""
    p = np.asarray(points, float)
    n = len(p)
    radii = np.broadcast_to(radius, (n,))
    out = []
    for i in range(n):
        a, b, c = p[i - 1], p[i], p[(i + 1) % n]
        u, v = a - b, c - b
        r = min(radii[i], np.linalg.norm(u) * 0.49, np.linalg.norm(v) * 0.49)
        s, e = b + u / np.linalg.norm(u) * r, b + v / np.linalg.norm(v) * r
        t = np.linspace(0, 1, steps)[:, None]
        out.append((1 - t) ** 2 * s + 2 * t * (1 - t) * b + t ** 2 * e)
    return np.vstack(out)


def box(x0, y0, x1, y1, radius=0.05):
    return rounded([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], radius)


def ellipse(cx, cy, rx, ry=None, start=0, end=360, n=40, tilt=0):
    a = np.radians(np.linspace(start, end, n, endpoint=(end - start) % 360 != 0))
    x, y = np.cos(a) * rx, np.sin(a) * (ry or rx)
    c, s = np.cos(np.radians(tilt)), np.sin(np.radians(tilt))
    return np.stack([cx + x * c - y * s, cy + x * s + y * c], 1)


def transform(points, angle=0, scale=1, at=(0, 0)):
    """Rotate (degrees), scale, then move."""
    p = np.asarray(points, float) * scale
    c, s = np.cos(np.radians(angle)), np.sin(np.radians(angle))
    return np.stack([p[:, 0] * c - p[:, 1] * s + at[0], p[:, 0] * s + p[:, 1] * c + at[1]], 1)


# ------------------------------------------------------------------ canvas

class Canvas:
    def __init__(self, x0, y0, x1, y1, ppu=PPU, seed=0):
        self.x0, self.y0, self.ppu = x0, y0, ppu
        self.w, self.h = int(round((x1 - x0) * ppu)), int(round((y1 - y0) * ppu))
        self.rgb = np.zeros((self.h, self.w, 3))  # premultiplied
        self.a = np.zeros((self.h, self.w))
        self.ox, self.oy = (seed * 131) % _SIZE, (seed * 71) % _SIZE

    # -- helpers
    def grid(self, window):
        r0, r1, c0, c1 = window
        return np.meshgrid(self.x0 + (np.arange(c0, c1) + 0.5) / self.ppu,
                           self.y0 + (np.arange(r0, r1) + 0.5) / self.ppu)

    def window(self, points, pad):
        lo, hi = np.min(points, 0) - pad, np.max(points, 0) + pad
        c0, c1 = int((lo[0] - self.x0) * self.ppu), int((hi[0] - self.x0) * self.ppu) + 2
        r0, r1 = int((lo[1] - self.y0) * self.ppu), int((hi[1] - self.y0) * self.ppu) + 2
        return max(0, r0), min(self.h, max(0, r1)), max(0, c0), min(self.w, max(0, c1))

    def over(self, window, colour, alpha):
        r0, r1, c0, c1 = window
        keep = (1 - alpha)
        self.rgb[r0:r1, c0:c1] = colour * alpha[..., None] + self.rgb[r0:r1, c0:c1] * keep[..., None]
        self.a[r0:r1, c0:c1] = alpha + self.a[r0:r1, c0:c1] * keep

    def chalk_alpha(self, window, profile, strength):
        """profile: 1 at the core of a stroke, 0 at its nominal edge, negative outside."""
        r0, r1, c0, c1 = window
        h, w = r1 - r0, c1 - c0
        tooth = _wrap(_TOOTH, h, w, r0 + self.oy, c0 + self.ox)
        body = smoothstep(-0.10, 0.34, profile - 0.62 * (tooth - 0.42))
        body *= 0.80 + 0.20 * smoothstep(0.95, 0.55, tooth)
        dust = 0.10 * np.exp(-np.square(np.clip(0.9 - profile, 0, None) * 0.95)) * (tooth < 0.45)
        return np.clip(np.maximum(body, dust), 0, 1) * strength

    # -- drawing
    def fill(self, points, colour=BOARD, alpha=1.0):
        window = self.window(points, 0.02)
        if window[0] >= window[1] or window[2] >= window[3]:
            return self
        self.over(window, colour, inside(points, *self.grid(window), self.ppu) * alpha)
        return self

    def erase(self, points):
        window = self.window(points, 0.02)
        r0, r1, c0, c1 = window
        keep = 1 - inside(points, *self.grid(window), self.ppu)
        self.rgb[r0:r1, c0:c1] *= keep[..., None]
        self.a[r0:r1, c0:c1] *= keep
        return self

    def line(self, points, width=0.045, colour=CHALK, strength=1.0, closed=False, taper=0.35, clip=None):
        """Stroke. Open ends taper off; the shadow side (lower right) of every form is drawn heavier."""
        p = np.asarray(points, float)
        if closed:
            p = np.vstack([p, p[:1]])
        window = self.window(p, width * 2.2)
        if window[0] >= window[1] or window[2] >= window[3]:
            return self
        X, Y = self.grid(window)
        distance, along, nx, ny = polyline_distance(X, Y, p)
        total = along.max() if along.size else 1
        length = np.linalg.norm(np.diff(p, axis=0), axis=1).sum()
        half = 0.5 * width * self._pressure(window)
        if closed:
            half = half * (1 + 0.20 * self._light(p, nx, ny))
        elif taper > 0:
            reach = min(max(width * 5, 0.08), length * 0.5)
            ends = np.minimum(along, length - along)
            half = half * (1 - taper * (1 - smoothstep(0, reach, ends)))
        profile = 1 - np.square(distance / half)
        alpha = self.chalk_alpha(window, np.maximum(profile, -3), strength)
        if clip is not None:
            alpha = alpha * inside(clip, X, Y, self.ppu)
        self.over(window, colour, alpha)
        return self

    def _light(self, p, nx, ny):
        area = 0.5 * np.sum(p[:-1, 0] * p[1:, 1] - p[1:, 0] * p[:-1, 1])
        sign = 1 if area > 0 else -1
        return sign * (nx * 0.55 - ny * 0.83)

    def _pressure(self, window):
        r0, r1, c0, c1 = window
        return 0.90 + 0.22 * _wrap(_PRESSURE, r1 - r0, c1 - c0, r0 + self.oy, c0 + self.ox)

    def shape(self, points, width=0.045, colour=CHALK, strength=1.0):
        """Board-filled form with an outline."""
        return self.fill(points).line(points, width, colour, strength, closed=True)

    def shade(self, points, density=0.4, colour=CHALK, angle=0, fade=None):
        """Side-of-the-chalk tone. fade=((x0,y0),(x1,y1)) runs from full to nothing."""
        window = self.window(points, 0.02)
        r0, r1, c0, c1 = window
        if r0 >= r1 or c0 >= c1:
            return self
        X, Y = self.grid(window)
        tooth = _wrap(_TOOTH, r1 - r0, c1 - c0, r0 + self.oy, c0 + self.ox)
        c, s = np.cos(np.radians(angle)), np.sin(np.radians(angle))
        u = ((X * c + Y * s) * self.ppu).astype(int) % _SIZE
        v = ((-X * s + Y * c) * self.ppu).astype(int) % _SIZE
        streak = _STREAK[v, u]
        level = np.full(X.shape, density)
        if fade is not None:
            a, b = np.asarray(fade[0], float), np.asarray(fade[1], float)
            t = ((X - a[0]) * (b - a)[0] + (Y - a[1]) * (b - a)[1]) / np.dot(b - a, b - a)
            level = density * (1 - np.clip(t, 0, 1))
        alpha = smoothstep(-0.12, 0.12, level - (0.55 * tooth + 0.45 * streak)) * 0.62
        self.over(window, colour, alpha * inside(points, X, Y, self.ppu))
        return self

    def silhouette(self, field, width=0.045, colour=CHALK, mask=None):
        """Fill and outline the zero contour of a signed distance field sampled on the whole canvas."""
        window = (0, self.h, 0, self.w)
        self.over(window, BOARD, smoothstep(0.7, -0.7, field * self.ppu))
        gy, gx = np.gradient(field)
        norm = np.hypot(gx, gy) + 1e-9
        half = 0.5 * width * self._pressure(window) * (1 + 0.20 * (gx * 0.55 - gy * 0.83) / norm)
        # Dividing by the gradient keeps the line an even width where shapes blend.
        distance = np.abs(field) / np.clip(norm * self.ppu, 0.5, 1.5)
        alpha = self.chalk_alpha(window, np.maximum(1 - np.square(distance / half), -3), 1.0)
        self.over(window, colour, alpha if mask is None else alpha * mask)
        return self

    def image(self):
        """Straight-alpha RGBA, top row first."""
        a = np.clip(self.a, 0, 1)
        rgb = np.where(a[..., None] > 1e-4, self.rgb / np.maximum(a, 1e-4)[..., None], BOARD)
        return (np.clip(np.dstack([rgb, a]), 0, 1)[::-1] * 255 + 0.5).astype(np.uint8)


def polyline_distance(X, Y, p):
    best = np.full(X.shape, np.inf)
    along = np.zeros(X.shape)
    nx, ny = np.zeros(X.shape), np.zeros(X.shape)
    travelled = 0.0
    for a, b in zip(p[:-1], p[1:]):
        d = b - a
        length = np.hypot(*d)
        if length < 1e-9:
            continue
        t = np.clip(((X - a[0]) * d[0] + (Y - a[1]) * d[1]) / length ** 2, 0, 1)
        distance = np.square(X - a[0] - t * d[0]) + np.square(Y - a[1] - t * d[1])
        near = distance < best
        best[near] = distance[near]
        along[near] = travelled + t[near] * length
        nx[near], ny[near] = d[1] / length, -d[0] / length
        travelled += length
    return np.sqrt(best), along, nx, ny


def inside(points, X, Y, ppu):
    """Antialiased coverage of a polygon (even-odd)."""
    p = np.asarray(points, float)
    total = np.zeros(X.shape)
    offsets = [(-0.25, -0.25), (0.25, -0.25), (-0.25, 0.25), (0.25, 0.25)]
    for ox, oy in offsets:
        x, y = X[0] + ox / ppu, Y[:, 0] + oy / ppu
        hit = np.zeros(X.shape, bool)
        for (ax, ay), (bx, by) in zip(p, np.roll(p, -1, 0)):
            rows = (ay > y) != (by > y)
            if rows.any():
                cross = (bx - ax) * (y[rows] - ay) / (by - ay) + ax
                hit[rows] ^= x[None, :] < cross[:, None]
        total += hit
    return total / len(offsets)


# ------------------------------------------------------------------ signed distance shapes

def sd_limb(X, Y, points, radii):
    """Tapered tube through the points."""
    p = np.asarray(points, float)
    r = np.interp(np.linspace(0, 1, len(p)), np.linspace(0, 1, len(radii)), radii)
    best = np.full(X.shape, np.inf)
    for i in range(len(p) - 1):
        d = p[i + 1] - p[i]
        t = np.clip(((X - p[i, 0]) * d[0] + (Y - p[i, 1]) * d[1]) / (np.dot(d, d) + 1e-12), 0, 1)
        best = np.minimum(best, np.hypot(X - p[i, 0] - t * d[0], Y - p[i, 1] - t * d[1])
                          - (r[i] + t * (r[i + 1] - r[i])))
    return best


def blend(a, b, k=0.05):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)
