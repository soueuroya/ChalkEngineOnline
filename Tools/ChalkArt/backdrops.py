"""What lies behind the track. Every biome has three layers that scroll at their own pace, all 4096 px wide but drawn
at a different scale, so they never line up the same way twice. One layer of clouds hangs over all of them.

Everything is drawn at full strength and then toned down, because a layer has to hide what is behind it.
"""
from chalk import *

TAU = 2 * np.pi
WIDTH = 4096
#        pixels per unit, height, how much of the chalk is left
LAYERS = dict(Far=(100, 5.8, 0.25), Mid=(110, 4.4, 0.31), Near=(120, 3.2, 0.36))
SKY = (80, 6.4, 0.20)
BIOMES = ("Forest", "Desert", "Swamp", "RockyMountains", "IceMountains")
D = 0.026


def layer_box(ppu, height):
    return 0, 0, WIDTH / ppu, height


class Scene:
    """A canvas whose left and right edge meet."""

    def __init__(self, ppu, height, seed):
        self.c = Canvas(*layer_box(ppu, height), ppu=ppu, seed=seed)
        self.w = WIDTH / ppu
        self.rng = np.random.default_rng(seed)

    def finish(self, tone):
        image = self.c.image().astype(float)
        board = BOARD * 255
        image[..., :3] = board + (image[..., :3] - board) * tone
        return (image + 0.5).astype(np.uint8)

    def at(self, x, reach, draw):
        """Calls draw(x) wherever it has to appear, also across the seam."""
        x = x % self.w
        for shift in (-self.w, 0, self.w):
            if -reach < x + shift < self.w + reach:
                draw(x + shift)

    def wave(self, base, *parts):
        """Rolling ground that closes: (height, how many over the whole width, phase)."""
        return lambda x: base + sum(a * np.sin(TAU * k * np.asarray(x) / self.w + p) for a, k, p in parts)

    def rough(self, seed, amount, detail=0.35):
        """Small unevenness that closes as well."""
        n = int(self.w / detail)
        values = np.random.default_rng(seed).uniform(-1, 1, n)
        return lambda x: amount * np.interp(np.asarray(x) % self.w, np.arange(n + 1) * self.w / n, np.append(values, values[0]))

    def ridge(self, height, strength=0.8, density=0.35, depth=0.8, angle=0, width=0.042, colour=CHALK):
        """Land up to this height: hides what is behind, with tone hanging from the edge."""
        x = np.linspace(-0.5, self.w + 0.5, int(self.w * 9))
        line = np.stack([x, height(x)], 1)
        for k in range(0, len(x) - 1, 16):  # in pieces, which is much faster than all at once
            piece = line[k:k + 17]
            self.c.fill(np.vstack([piece, [(piece[-1, 0], -1), (piece[0, 0], -1)]]))
        for k in range(0, len(x) - 1, 4):
            piece = line[k:k + 5]
            mid = piece[len(piece) // 2]
            self.c.shade(np.vstack([piece, piece[::-1] - (0, depth)]), density, colour, angle, fade=(tuple(mid), (mid[0], mid[1] - depth)))
        for k in range(0, len(x) - 1, 16):
            self.c.line(line[k:k + 17], width, colour, strength, taper=0)

    def groups(self, count, members, spread, apart=1.0):
        """Positions in loose groups with open ground in between."""
        out = []
        for i in range(count):
            centre = (i + self.rng.uniform(0.1, 0.9) * apart) * self.w / count
            n = self.rng.integers(members[0], members[1] + 1)
            out += list(centre + (np.arange(n) - (n - 1) / 2) * spread * self.rng.uniform(0.8, 1.25, n))
        return out


# ------------------------------------------------------------------ things that stand around

def pine(c, x, y, h, snow=False):
    w = h * 0.30
    left, right = [], []
    for i in range(4):
        t = i / 4
        reach, inner = w * (0.36 + 0.21 * i), w * (0.18 + 0.17 * i)
        bottom = y + h * (0.76 - 0.205 * i)
        left += [(x - reach, bottom), (x - inner, bottom + h * 0.035)]
        right += [(x + reach, bottom), (x + inner, bottom + h * 0.035)]
    c.fill([(x - h * 0.03, y - 0.3), (x + h * 0.03, y - 0.3), (x + h * 0.03, y + h * 0.2), (x - h * 0.03, y + h * 0.2)])
    c.line([(x - h * 0.028, y - 0.3), (x - h * 0.028, y + h * 0.17)], D).line([(x + h * 0.028, y - 0.3), (x + h * 0.028, y + h * 0.17)], D)
    outline = np.array([(x, y + h), *left[:-1], *right[:-1][::-1]])
    c.shape(outline, 0.034)
    c.shade([(x, y + h * 0.95), *right[:-1], (x + w * 0.1, y + h * 0.15)], 0.55, angle=60)
    if snow:
        for i in range(3):
            top, reach = y + h * (0.80 - 0.205 * i), w * (0.25 + 0.19 * i)
            c.shade([(x - reach, top - h * 0.035), (x, top + h * 0.13), (x + reach * 0.5, top), (x - reach * 0.2, top - h * 0.02)], 0.95, angle=20)


def leafy(c, x, y, h, seed):
    rng = np.random.default_rng(seed)
    c.fill([(x - h * 0.05, y - 0.3), (x + h * 0.05, y - 0.3), (x + h * 0.035, y + h * 0.6), (x - h * 0.035, y + h * 0.6)])
    c.line([(x - h * 0.05, y - 0.3), (x - h * 0.03, y + h * 0.5)], D).line([(x + h * 0.055, y - 0.3), (x + h * 0.03, y + h * 0.5)], D)
    n = 9
    a = np.linspace(0, TAU, n, endpoint=False) + rng.uniform(0, 1)
    points = []
    for angle in a:
        for d, r in ((0, 1.0), (TAU / n * 0.5, 0.86)):
            points.append((x + np.cos(angle + d) * h * 0.30 * r * rng.uniform(0.94, 1.08), y + h * 0.68 + np.sin(angle + d) * h * 0.31 * r))
    crown = curve(points, True, 5)
    c.shape(crown, 0.034)
    c.shade(curve([(x + h * 0.05, y + h * 0.44), (x + h * 0.25, y + h * 0.55), (x + h * 0.27, y + h * 0.75), (x + h * 0.14, y + h * 0.66)], True, 6), 0.55, angle=50)
    for dx, dy in ((-0.12, 0.78), (0.03, 0.86), (-0.10, 0.60)):
        c.line(ellipse(x + dx * h, y + dy * h, h * 0.06, h * 0.045, 20, 160, 8), D * 0.9, strength=0.8)


def dead(c, x, y, h, lean=0.0, moss=False, seed=0):
    """A bare trunk with a few arms."""
    rng = np.random.default_rng(seed)
    top = (x + lean * h, y + h)
    side = h * 0.045
    c.fill([(x - side * 1.6, y - 0.3), (top[0] - side * 0.5, top[1]), (top[0] + side * 0.5, top[1] - 0.06), (x + side * 1.8, y - 0.3)])
    for s in (-1, 1):
        c.line(curve([(x + s * side * 1.8, y - 0.3), (x + s * side + lean * h * 0.4, y + h * 0.45), (top[0] + s * side * 0.5, top[1])]), 0.034)
    for s, t, size in ((1, 0.62, 0.24), (-1, 0.74, 0.20), (1, 0.86, 0.13)):
        bx, by = x + lean * h * t, y + h * t
        end = (bx + s * h * size, by + h * size * 0.75)
        c.line(curve([(bx, by), (bx + s * h * size * 0.6, by + h * size * 0.25), end]), 0.032, taper=0.6)
        c.line([(bx + s * h * size * 0.6, by + h * size * 0.25), (bx + s * h * size * 1.1, by + h * size * 0.3)], D, taper=0.7)
        if moss:
            for q in (0.35, 0.6, 0.9):
                mx, my = bx + s * h * size * q, by + h * size * 0.75 * q * q
                c.line(curve([(mx, my), (mx + 0.03, my - 0.16), (mx - 0.01, my - rng.uniform(0.25, 0.55))]), D * 0.9, strength=0.8, taper=0.7)


def saguaro(c, x, y, h, flip=1):
    r = h * 0.085
    def arm(points, radius):
        p = curve(points)
        d = np.gradient(p, axis=0)
        n = np.stack([-d[:, 1], d[:, 0]], 1) / np.linalg.norm(d, axis=1)[:, None] * radius
        cap = p[-1] + d[-1] / np.linalg.norm(d[-1]) * radius
        c.shape(np.vstack([p + n, [cap], (p - n)[::-1]]), 0.032)
    arm([(x, y + h * 0.35), (x + flip * h * 0.24, y + h * 0.37), (x + flip * h * 0.27, y + h * 0.68)], r * 0.75)
    arm([(x, y + h * 0.5), (x - flip * h * 0.2, y + h * 0.51), (x - flip * h * 0.22, y + h * 0.74)], r * 0.7)
    c.shape([(x - r, y - 0.3), *ellipse(x, y + h - r, r, r, 180, 0, 9), (x + r, y - 0.3)], 0.034)
    for dx in (-0.3, 0.35):
        c.line([(x + dx * r, y), (x + dx * r, y + h * 0.9)], D * 0.8, strength=0.7, taper=0.6)


def stone(c, x, y, s, snow=False):
    outline = rounded([(x - s, y - 0.3), (x - s * 0.9, y + s * 0.5), (x - s * 0.35, y + s * 0.95), (x + s * 0.3, y + s * 0.8), (x + s * 0.95, y + s * 0.3), (x + s, y - 0.3)], 0.05)
    c.shape(outline, 0.034).shade([(x + s * 0.1, y - 0.2), (x + s * 0.05, y + s * 0.5), (x + s * 0.3, y + s * 0.76), (x + s * 0.92, y + s * 0.28), (x + s * 0.95, y - 0.2)], 0.5, angle=60)
    c.line([(x - s * 0.88, y + s * 0.48), (x + s * 0.05, y + s * 0.45), (x + s * 0.3, y + s * 0.78)], D, strength=0.8)
    if snow:
        c.shade([(x - s * 0.9, y + s * 0.5), (x - s * 0.35, y + s * 0.95), (x + s * 0.3, y + s * 0.8), (x, y + s * 0.6), (x - s * 0.4, y + s * 0.65)], 0.95, angle=20)


def spire(c, x, y, h, w, lean, colour=CHALK):
    """A splinter of ice, or a needle of rock."""
    top = (x + lean, y + h)
    c.shape([(x - w, y - 0.3), (x - w * 0.7, y + h * 0.55), top, (x + w * 0.75, y + h * 0.6), (x + w, y - 0.3)], 0.034, colour)
    c.shade([(x + w * 0.1, y - 0.2), (x + w * 0.1, y + h * 0.5), top, (x + w * 0.72, y + h * 0.6), (x + w * 0.95, y - 0.2)], 0.5, colour, 62)
    c.line([top, (x + w * 0.1, y + h * 0.5), (x + w * 0.1, y - 0.2)], D, colour, strength=0.8)


def cabin(c, x, y, s, snow=False, stilts=False):
    if stilts:
        for dx in (-0.42, -0.1, 0.4):
            c.line([(x + dx * s, y - 0.5), (x + dx * s, y + 0.5 * s)], 0.036)
        y += 0.45 * s
    c.shape([(x - 0.5 * s, y - (0 if stilts else 0.3)), (x - 0.5 * s, y + 0.5 * s), (x + 0.5 * s, y + 0.5 * s), (x + 0.5 * s, y - (0 if stilts else 0.3))], 0.034)
    for k in (0.17, 0.34):
        c.line([(x - 0.48 * s, y + k * s), (x + 0.48 * s, y + k * s)], D * 0.8, strength=0.55)
    c.shape([(x + 0.22 * s, y + 0.6 * s), (x + 0.22 * s, y + 1.05 * s), (x + 0.36 * s, y + 1.05 * s), (x + 0.36 * s, y + 0.6 * s)], 0.03)
    roof = [(x - 0.66 * s, y + 0.46 * s), (x - 0.1 * s, y + 0.95 * s), (x + 0.1 * s, y + 0.95 * s), (x + 0.66 * s, y + 0.46 * s)]
    c.shape(roof, 0.036).shade(roof, 0.9 if snow else 0.45, angle=35)
    window = box(x - 0.30 * s, y + 0.14 * s, x - 0.08 * s, y + 0.36 * s, 0.01)
    c.shape(window, D).shade(window, 0.95, YELLOW)
    c.shape(box(x + 0.10 * s, y - (0 if stilts else 0.1), x + 0.30 * s, y + 0.36 * s, 0.01), D)
    smoke = [(x + 0.29 * s + 0.10 * s * np.sin(k * 1.3) * k * 0.4 + 0.05 * s * k, y + 1.08 * s + 0.16 * s * k) for k in range(6)]
    c.line(curve(smoke), 0.04, strength=0.6, taper=0.8)


def peak_row(scene, points, strength, seed, snow=0.0, width=0.044, density=0.45):
    """Jagged mountains. points: (x, height) of summits and saddles in turn, over the whole width."""
    c, w = scene.c, scene.w
    wrapped = [(px + shift, py) for shift in (-w, 0, w) for px, py in points]
    xs, ys = np.array(wrapped).T
    rough, rougher = scene.rough(seed, 0.10, 0.45), scene.rough(seed + 1, 0.05, 0.16)
    height = lambda x: np.interp(x, xs, ys) + rough(x) + rougher(x)
    x = np.linspace(-0.5, w + 0.5, int(w * 11))
    line = np.stack([x, height(x)], 1)
    for k in range(0, len(x) - 1, 16):
        piece = line[k:k + 17]
        c.fill(np.vstack([piece, [(piece[-1, 0], -1), (piece[0, 0], -1)]]))
    rng = np.random.default_rng(seed + 2)
    for i, (px, _) in enumerate(wrapped):
        if i % 2 or not -4 < px < w + 4:
            continue
        rng = np.random.default_rng(seed + 10 + i % len(points))
        lx, rx = wrapped[i - 1][0] if i else px - 1, wrapped[i + 1][0] if i + 1 < len(wrapped) else px + 1
        py, ny = float(height(px)), float(height(rx))
        drop = py - ny
        # The shaded face, from the summit down a crooked spine.
        spine = [(px, py), (px - 0.10, py - drop * 0.30), (px + 0.14, py - drop * 0.62), (px + rng.uniform(-0.1, 0.1), py - drop * 1.05)]
        slope = np.linspace(px, rx, 12)
        edge = np.stack([slope, height(slope)], 1)
        middle = ((px + rx) / 2, (py + ny) / 2)
        c.shade(np.vstack([edge, [(rx - 0.2, ny - 0.4)], spine[::-1]]), density, angle=62, fade=((middle[0], middle[1]), (middle[0] - 0.5, middle[1] - drop * 0.75 - 0.3)))
        c.line(spine, 0.03, strength=0.75)
        for f in (0.35, 0.6):  # gullies on the lit face
            gx = px + (lx - px) * f
            gy = float(height(gx))
            c.line([(gx, gy - 0.06), (gx + 0.10, gy - drop * 0.16), (gx + 0.04, gy - drop * rng.uniform(0.25, 0.4))], D, strength=0.6, taper=0.7)
        if snow:
            f = snow * rng.uniform(0.85, 1.15)
            cap_x = np.linspace(px + (lx - px) * f, px + (rx - px) * f, 14)
            top = np.stack([cap_x, height(cap_x)], 1)
            low = min(top[0, 1], top[-1, 1])
            u = np.linspace(0.94, 0.06, 7)
            hem = np.stack([top[0, 0] + (top[-1, 0] - top[0, 0]) * u, low + np.where(np.arange(7) % 2, 0.16, -0.10) * min(1, drop) + (py - low) * 0.18 * np.sin(u * np.pi)], 1)
            c.shade(np.vstack([top, hem]), 0.85, angle=30)
            c.line(np.vstack([top[-1:], hem, top[:1]]), D * 1.2, strength=0.85, taper=0.1)
    for k in range(0, len(x) - 1, 16):
        c.line(line[k:k + 17], width, strength=strength, taper=0)
    return height


def mesa(c, x, y, half, h, seed):
    rng = np.random.default_rng(seed)
    r = lambda: rng.uniform(-0.05, 0.05)
    outline = [(x - half * 1.3 - 0.35, y - 0.4), (x - half * 1.12, y + h * 0.42 + r()), (x - half * 1.02, y + h * 0.5), (x - half, y + h * 0.95 + r()), (x - half * 0.86, y + h),
               (x + half * 0.3, y + h + r()), (x + half * 0.9, y + h * 0.99), (x + half * 0.99, y + h * 0.93), (x + half * 1.04, y + h * 0.5), (x + half * 1.15, y + h * 0.4 + r()), (x + half * 1.35 + 0.4, y - 0.4)]
    c.fill(outline).shade([(x + half * 0.35, y - 0.3), (x + half * 0.3, y + h * 0.97), *outline[6:]], 0.45, angle=88)
    c.line(outline, 0.044)
    for t in (0.80, 0.64):
        c.line(curve([(x - half * 1.0, y + h * t), (x - half * 0.3, y + h * t + 0.03), (x + half * 0.25, y + h * t)]), D, strength=0.65)
    for dx in np.arange(-half * 0.8, half * 0.2, 0.42):
        c.line([(x + dx, y + h * 0.60), (x + dx + 0.03, y + h * rng.uniform(0.42, 0.52))], D, strength=0.5, taper=0.7)


def dunes(scene, base, height, waves, phase):
    """Long windward slopes with a steep far side, no two of the same length."""
    edges = np.cumsum(scene.rng.uniform(0.6, 1.5, waves))
    edges = np.concatenate([[0], edges / edges[-1]]) * scene.w
    tall = scene.rng.uniform(0.55, 1.0, waves) * height
    def profile(x):
        x = (np.asarray(x) + phase) % scene.w
        i = np.clip(np.searchsorted(edges, x, "right") - 1, 0, waves - 1)
        u = (x - edges[i]) / (edges[i + 1] - edges[i])
        rise = np.sin(np.clip(u / 0.7, 0, 1) * np.pi / 2) ** 1.5
        fall = np.cos(np.clip((u - 0.7) / 0.3, 0, 1) * np.pi / 2) ** 1.3
        return base + tall[i] * np.where(u < 0.7, rise, fall)
    return profile


# ------------------------------------------------------------------ the biomes

def forest(scene, depth):
    c, rng = scene.c, scene.rng
    if depth == "Far":
        peak_row(scene, [(3.0, 4.7), (6.2, 3.1), (8.4, 3.9), (12.5, 2.4), (18.5, 2.7), (21.0, 2.3), (25.2, 4.2), (27.6, 3.2), (30.0, 5.0), (34.5, 2.6), (37.6, 3.4), (39.6, 2.9)], 0.75, 201, 0.16)
        scene.ridge(scene.wave(2.35, (0.42, 2, 0.4), (0.30, 5, 2.1), (0.10, 11, 0.3)), 0.8, 0.32)
        scene.ridge(scene.wave(1.55, (0.30, 3, 3.4), (0.26, 4, 1.0), (0.07, 13, 2.0)), 0.85, 0.35)
    elif depth == "Mid":
        ground = scene.wave(1.35, (0.32, 2, 1.4), (0.24, 5, 0.2), (0.06, 12, 1.0))
        back = scene.wave(1.95, (0.30, 3, 0.2), (0.22, 4, 2.6), (0.05, 14, 1.0))
        for x in scene.groups(9, (2, 6), 0.55):
            scene.at(x, 1, lambda at: pine(c, at, float(back(at)), rng.uniform(0.9, 1.55)))
        scene.ridge(back, 0.75, 0.3)
        for i, x in enumerate(scene.groups(7, (1, 5), 0.8)):
            h = rng.uniform(1.0, 1.7)
            scene.at(x, 1.5, (lambda at: leafy(c, at, float(ground(at)), h, 220 + i)) if i % 3 else lambda at: pine(c, at, float(ground(at)), h * 1.15))
        scene.at(24.6, 2, lambda at: cabin(c, at, float(ground(at)), 1.15))
        scene.ridge(ground, 0.9, 0.35)
    else:
        ground = scene.wave(0.62, (0.16, 2, 0.4), (0.12, 5, 2.0), (0.04, 11, 0.6))
        for i, x in enumerate(scene.groups(7, (1, 4), 0.95)):
            h = rng.uniform(1.3, 2.3)
            scene.at(x, 1.5, (lambda at: pine(c, at, float(ground(at)), h)) if i % 5 in (0, 1, 3) else lambda at: leafy(c, at, float(ground(at)), h, 240 + i))
        for x in (6.1, 6.9, 7.7, 8.5, 9.3, 10.1):  # a bit of fence
            scene.at(x, 1, lambda at: (c.line([(at, ground(at) - 0.3), (at + 0.02, ground(at) + 0.42)], 0.05),
                                       [c.line([(at, ground(at) + dy), (at + 0.8, ground(at + 0.8) + dy)], 0.03) for dy in (0.15, 0.32)] if x < 10 else None))
        scene.ridge(ground, 0.95, 0.4, 0.5)


def desert(scene, depth):
    c, rng = scene.c, scene.rng
    if depth == "Far":
        base = scene.wave(1.9, (0.2, 2, 0.4), (0.14, 5, 2.1))
        for i, (x, half, h) in enumerate(((3.6, 1.7, 2.6), (6.3, 0.55, 1.9), (12.4, 0.8, 1.5), (19.8, 2.5, 2.3), (23.6, 0.45, 2.9), (24.9, 0.3, 2.2), (31.2, 1.2, 1.7), (36.6, 0.9, 3.0))):
            scene.at(x, 5, lambda at: mesa(c, at, float(base(at)) - 0.1, half, h, 300 + i))
        scene.ridge(base, 0.75, 0.3)
        scene.ridge(dunes(scene, 1.1, 0.6, 8, 1.0), 0.8, 0.3, 0.7, 8)
    elif depth == "Mid":
        def arch(x):
            y = 1.2
            outer = curve([(x - 1.5, y - 0.4), (x - 1.35, y + 1.1), (x - 0.6, y + 2.0), (x + 0.6, y + 2.05), (x + 1.45, y + 1.2), (x + 1.7, y - 0.4)])
            hole = curve([(x + 0.8, y - 0.4), (x + 0.75, y + 0.7), (x + 0.15, y + 1.3), (x - 0.5, y + 1.15), (x - 0.75, y + 0.5), (x - 0.8, y - 0.4)])
            c.fill(np.vstack([outer, hole])).shade(np.vstack([outer[42:], hole[:20]]), 0.45, angle=70)
            c.line(outer, 0.042).line(hole, 0.036)
            for k in (0.55, 1.0):
                c.line(curve([(x - 1.35, y + k), (x - 1.05, y + k + 0.05), (x - 0.78, y + k * 0.8)]), D, strength=0.6)
        back = dunes(scene, 1.35, 0.85, 6, 2.0)
        for x, h in ((3.2, 1.0), (4.0, 0.7), (20.5, 0.9), (30.2, 1.1), (31.4, 0.65)):
            scene.at(x, 1, lambda at: saguaro(c, at, float(back(at)), h, 1 if h > 0.8 else -1))
        scene.ridge(back, 0.75, 0.3, 0.7, 8)
        scene.at(12.6, 2.5, arch)
        for x, h, w in ((25.0, 1.5, 0.25), (25.7, 1.0, 0.22), (34.6, 1.2, 0.25)):
            scene.at(x, 1, lambda at: spire(c, at, 1.0, h, w, 0.05))
        scene.ridge(dunes(scene, 0.75, 0.75, 7, 0.0), 0.9, 0.35, 0.7, 8)
    else:
        ground = dunes(scene, 0.35, 0.55, 8, 0.5)
        for x, h, flip in ((2.4, 1.9, 1), (3.5, 1.1, -1), (10.9, 1.5, -1), (18.2, 2.2, 1), (24.8, 1.2, 1), (25.7, 1.7, -1), (31.3, 1.4, 1)):
            scene.at(x, 1.2, lambda at: saguaro(c, at, float(ground(at)), h, flip))
        for x, s in ((6.6, 0.5), (7.4, 0.3), (14.2, 0.6), (21.6, 0.4), (28.6, 0.65), (29.6, 0.35)):
            scene.at(x, 1, lambda at: stone(c, at, float(ground(at)) - 0.05, s))
        scene.ridge(ground, 0.95, 0.4, 0.55, 8)
        for x in rng.uniform(0, scene.w, 26):  # ripples in the sand
            scene.at(x, 1, lambda at: c.line(curve([(at, 0.22), (at + 0.25, 0.26), (at + 0.5, 0.22)]), D, strength=0.6, taper=0.6))


def swamp(scene, depth):
    c, rng = scene.c, scene.rng

    def water(levels):
        for y, strength in levels:
            for x in np.arange(rng.uniform(0, 1.5), scene.w, 1.9):
                w = rng.uniform(0.35, 1.0)
                scene.at(x + rng.uniform(-0.4, 0.4), 1.2, lambda at: c.line([(at, y), (at + w, y + 0.01)], D * 1.4, strength=strength, taper=0.6))

    if depth == "Far":
        back = scene.wave(2.5, (0.26, 2, 0.4), (0.18, 5, 2.1), (0.05, 14, 0.4))
        for i, x in enumerate(scene.groups(9, (2, 5), 0.7)):
            h = rng.uniform(1.0, 2.3)
            scene.at(x, 1.5, lambda at: dead(c, at, float(back(at)), h, rng.uniform(-0.1, 0.1), False, 400 + i))
        scene.ridge(back, 0.7, 0.28)
        for i, x in enumerate(scene.groups(6, (1, 4), 1.1)):
            h = rng.uniform(1.4, 2.2)
            scene.at(x, 1.5, lambda at: leafy(c, at, 1.6, h, 430 + i))
        scene.ridge(scene.wave(1.7, (0.16, 3, 1.4), (0.12, 7, 0.1)), 0.8, 0.32)
    elif depth == "Mid":
        shore = scene.wave(1.25, (0.10, 3, 0.4), (0.07, 8, 2.1))
        for i, x in enumerate(scene.groups(7, (1, 3), 1.5)):
            h = rng.uniform(1.6, 2.9)
            scene.at(x, 2, lambda at: dead(c, at, 1.15, h, 0.06 * (-1) ** i, True, 440 + i))
        scene.at(27.0, 2, lambda at: cabin(c, at, 1.15, 1.3, stilts=True))
        scene.ridge(shore, 0.85, 0.32, 0.4)
        water(((0.98, 0.8), (0.76, 0.75), (0.52, 0.65)))
    else:
        for i, (x, h, lean) in enumerate(((2.2, 2.5, 0.08), (9.6, 1.6, -0.25), (14.8, 2.7, -0.05), (22.4, 2.0, 0.2), (28.9, 2.6, 0.06))):
            scene.at(x, 2, lambda at: dead(c, at, 0.45, h, lean, True, 460 + i))
            scene.at(x, 2, lambda at: [c.line(curve([(at, 0.75), (at + s * 0.3, 0.55), (at + s * 0.5, 0.2)]), 0.036) for s in (-1, 1)])
        scene.ridge(scene.wave(0.42, (0.07, 3, 0.4), (0.05, 8, 2.1)), 0.9, 0.38, 0.3)
        for x in scene.groups(12, (3, 7), 0.22):  # reeds and cattails
            h, bend_by = rng.uniform(0.5, 1.15), rng.uniform(-0.05, 0.16)
            def reed(at):
                c.line(curve([(at, 0.3), (at + bend_by * 0.3, 0.3 + h * 0.5), (at + bend_by, 0.3 + h)]), D * 1.3, taper=0.5)
                if h > 0.8:
                    c.shape(transform(ellipse(0, 0, 0.05, 0.14), -8, 1, (at + bend_by, 0.26 + h)), D * 1.2)
            scene.at(x, 1, reed)
        water(((0.20, 0.8),))
        for x in rng.uniform(0, scene.w, 9):  # lily pads
            scene.at(x, 1, lambda at: c.shape(ellipse(at, 0.14, 0.24, 0.05, 25, 335, 20), D * 1.1))


def rocky(scene, depth):
    c, rng = scene.c, scene.rng
    if depth == "Far":
        peak_row(scene, [(2.0, 4.9), (4.6, 3.0), (6.4, 4.0), (8.8, 2.7), (12.0, 5.4), (15.6, 3.2), (17.4, 4.1), (19.0, 3.3), (22.6, 4.6), (25.4, 2.6), (28.0, 3.7), (29.8, 3.0), (33.2, 5.2), (37.4, 2.9), (38.8, 3.8), (40.2, 3.3)], 0.8, 501, 0.2)
        peak_row(scene, [(4.0, 2.9), (7.2, 1.6), (10.2, 2.5), (13.2, 1.5), (18.6, 3.1), (22.0, 1.7), (25.2, 2.4), (28.6, 1.4), (31.6, 2.9), (35.4, 1.6), (37.8, 2.3), (40.0, 1.7)], 0.85, 503)
    elif depth == "Mid":
        height = peak_row(scene, [(3.0, 3.2), (6.0, 1.5), (8.0, 2.3), (10.4, 1.3), (15.0, 3.6), (18.6, 1.7), (20.2, 2.4), (22.6, 1.4), (27.4, 2.9), (30.0, 1.5), (33.8, 3.3), (36.4, 1.6)], 0.9, 511, 0, 0.044, 0.5)
        ground = scene.wave(1.0, (0.18, 3, 0.4), (0.12, 7, 1.7), (0.04, 15, 0.0))
        for x in scene.groups(9, (2, 5), 0.5):
            h = rng.uniform(0.7, 1.35)
            scene.at(x, 1, lambda at: pine(c, at, float(ground(at)), h))
        scene.ridge(ground, 0.9, 0.35, 0.6)
    else:
        ground = scene.wave(0.45, (0.12, 2, 1.4), (0.10, 5, 0.2), (0.04, 13, 2.0))
        for x, h, w in ((3.2, 2.2, 0.55), (4.3, 1.4, 0.45), (13.6, 1.7, 0.6), (21.4, 2.5, 0.6), (22.5, 1.5, 0.5), (30.2, 1.8, 0.55)):  # needles of rock
            scene.at(x, 1.5, lambda at: spire(c, at, float(ground(at)), h, w, 0.12))
        for x in scene.groups(6, (1, 3), 0.8):
            h = rng.uniform(1.2, 2.0)
            scene.at(x, 1, lambda at: pine(c, at, float(ground(at)), h))
        for x in scene.groups(8, (1, 3), 0.75):
            s = rng.uniform(0.22, 0.6)
            scene.at(x, 1, lambda at: stone(c, at, float(ground(at)) - 0.05, s))
        scene.ridge(ground, 0.95, 0.4, 0.45)


def ice(scene, depth):
    c, rng = scene.c, scene.rng
    if depth == "Far":
        peak_row(scene, [(1.8, 4.2), (4.2, 2.8), (7.6, 5.4), (11.2, 3.0), (13.0, 3.9), (14.8, 3.1), (18.0, 4.8), (21.4, 2.7), (23.4, 3.6), (25.4, 2.9), (29.4, 5.3), (33.2, 3.1), (35.4, 4.4), (39.0, 2.8)], 0.8, 601, 0.5)
        peak_row(scene, [(4.4, 3.0), (7.4, 1.6), (12.2, 2.6), (15.2, 1.5), (20.0, 2.9), (24.0, 1.6), (26.8, 2.3), (29.6, 1.5), (33.6, 3.0), (38.0, 1.6)], 0.85, 603, 0.36)
    elif depth == "Mid":
        back = scene.wave(1.9, (0.34, 2, 0.2), (0.24, 5, 2.6))
        for x, h, w, lean in ((5.2, 1.5, 0.35, 0.2), (6.1, 2.0, 0.42, 0.1), (6.9, 1.2, 0.3, -0.15), (19.4, 1.7, 0.4, -0.2), (20.3, 1.1, 0.3, 0.15), (32.0, 1.9, 0.42, 0.15)):
            scene.at(x, 1.5, lambda at: spire(c, at, float(back(at)) - 0.1, h, w, lean, BLUE))
        scene.ridge(back, 0.75, 0.5, 0.6)
        ground = scene.wave(1.15, (0.22, 3, 1.4), (0.14, 5, 0.2))
        for x in scene.groups(8, (2, 5), 0.6):
            h = rng.uniform(0.9, 1.6)
            scene.at(x, 1, lambda at: pine(c, at, float(ground(at)), h, True))
        scene.at(12.2, 2, lambda at: cabin(c, at, float(ground(at)), 1.1, True))
        scene.ridge(ground, 0.9, 0.55, 0.6)
    else:
        ground = scene.wave(0.55, (0.16, 3, 0.4), (0.12, 5, 2.0))
        for x in scene.groups(6, (1, 3), 0.9):
            h = rng.uniform(1.3, 2.2)
            scene.at(x, 1, lambda at: pine(c, at, float(ground(at)), h, True))
        for x, h, w, lean in ((3.4, 1.4, 0.3, 0.2), (4.1, 0.9, 0.24, -0.1), (17.2, 1.6, 0.34, -0.2), (17.9, 1.0, 0.26, 0.2), (27.4, 1.2, 0.3, 0.1)):
            scene.at(x, 1, lambda at: spire(c, at, float(ground(at)) - 0.05, h, w, lean, BLUE))
        for x in scene.groups(6, (1, 3), 0.8):
            s = rng.uniform(0.2, 0.5)
            scene.at(x, 1, lambda at: stone(c, at, float(ground(at)) - 0.05, s, True))
        scene.ridge(ground, 0.95, 0.7, 0.5)


PAINTERS = dict(Forest=forest, Desert=desert, Swamp=swamp, RockyMountains=rocky, IceMountains=ice)


def layer(biome, depth):
    ppu, height, tone = LAYERS[depth]
    scene = Scene(ppu, height, 100 + 10 * BIOMES.index(biome) + list(LAYERS).index(depth))
    PAINTERS[biome](scene, depth)
    return scene.finish(tone)


def sky():
    """Clouds of all sizes, long wisps and a few birds far away."""
    ppu, height, tone = SKY
    scene = Scene(ppu, height, 90)
    c, rng = scene.c, scene.rng

    def cloud(x, y, w, seed):
        r = np.random.default_rng(seed)
        n = max(3, int(w * 1.7))
        t = np.linspace(0, 1, n)
        lumps = [(x + (t[i] - 0.5) * w, y + 0.10 + 0.30 * w ** 0.5 * np.sin(np.pi * (0.12 + 0.76 * t[i])) * r.uniform(0.75, 1.15)) for i in range(n)]
        path = [np.array([(x - w * 0.62, y)])]
        for i, (lx, ly) in enumerate(lumps):
            size = w / n * 0.72
            path.append(ellipse(lx, ly - size * 0.35, size, size * r.uniform(0.85, 1.05), 165 if i else 200, 25 if i < n - 1 else -20, 12))
        path.append(np.array([(x + w * 0.62, y)]))
        outline = curve(np.vstack(path)[::2], False, 5)
        c.fill(outline).shade([(x - w * 0.5, y + 0.02), (x - w * 0.3, y + 0.28), (x + w * 0.35, y + 0.28), (x + w * 0.52, y + 0.02)], 0.5, fade=((x, y), (x, y + 0.4)))
        c.line(outline, 0.045, taper=0.5).line([(x - w * 0.5, y - 0.02), (x + w * 0.2, y)], 0.035, strength=0.7, taper=0.7)

    for i, (x, y, w) in enumerate(((3.0, 1.1, 2.6), (8.6, 3.6, 3.6), (13.4, 0.8, 1.7), (17.8, 2.4, 2.9), (22.0, 4.7, 2.0), (26.4, 1.5, 3.9), (32.2, 3.3, 2.2),
                                   (36.4, 0.7, 2.4), (40.6, 4.2, 3.4), (45.2, 2.0, 1.8), (48.9, 3.5, 2.7))):
        scene.at(x, 4, lambda at: cloud(at, y, w, 700 + i))
    for x in np.linspace(1, scene.w - 1, 17) + rng.uniform(-0.8, 0.8, 17):
        y, w = rng.uniform(0.4, 5.6), rng.uniform(1.0, 2.6)
        scene.at(x, 3, lambda at: c.line(curve([(at, y), (at + w * 0.4, y + 0.07), (at + w, y + 0.02)]), 0.05, strength=0.45, taper=0.9))
    for x, y in ((11.2, 1.9), (11.8, 2.2), (12.5, 1.8), (29.6, 4.4), (30.3, 4.7), (43.0, 1.0)):
        scene.at(x, 1, lambda at: c.line(curve([(at - 0.24, y + 0.10), (at - 0.10, y + 0.12), (at, y), (at + 0.12, y + 0.13), (at + 0.26, y + 0.09)]), 0.035, taper=0.6))
    return scene.finish(tone)
