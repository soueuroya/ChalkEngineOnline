"""Crew figures. Every frame is posed by hand-set keys and drawn as one clean outline."""
import numpy as np
from chalk import *

LINE = 0.036
FRAME = (-1.15, -0.12, 1.25, 2.1)  # canvas around the feet
SHOULDER_WIDTH = 0.05

# Default standing pose. Positions are in units from the point between the feet; angles in degrees.
REST = dict(hip=(0, 0.655), lean=3, head=(0.0, 0.0), squash=1.0,
            foot_f=(0.13, 0.0), foot_b=(-0.13, 0.0), toe_f=0, toe_b=0,
            hand_f=(0.21, 0.66), hand_b=(-0.16, 0.64), tool=62, hat=0, smear=None, draw=0.0, hold_b=False, food=0.0)


def pose(base=None, **changes):
    result = dict(base or REST)
    result.update(changes)
    return result


def tween(keys, frames, loop=False):
    """keys: [(time 0..1, pose)] -> smooth in-between frames. Non-numeric values snap."""
    out = []
    for i in range(frames):
        t = i / frames if loop else i / max(1, frames - 1)
        index = max(k for k, (when, _) in enumerate(keys) if when <= t + 1e-9)
        a_time, a = keys[index]
        if index + 1 < len(keys):
            b_time, b = keys[index + 1]
        elif loop:
            b_time, b = 1.0 + keys[0][0], keys[0][1]
        else:
            b_time, b = a_time + 1, a
        u = np.clip((t - a_time) / max(1e-6, b_time - a_time), 0, 1)
        u = u * u * (3 - 2 * u) if a.get("ease", True) else u
        frame = {}
        for name, value in a.items():
            other = b.get(name, value)
            if value is None or other is None or isinstance(value, (bool, str)):
                frame[name] = value
            else:
                frame[name] = tuple((1 - u) * np.asarray(value, float) + u * np.asarray(other, float)) \
                    if np.ndim(value) else (1 - u) * value + u * other
        out.append(frame)
    return out


def bend(a, c, upper, lower, direction):
    """Two-segment limb from a to c; returns a softly curved path."""
    a, c = np.asarray(a, float), np.asarray(c, float)
    d = c - a
    reach = np.clip(np.hypot(*d), 1e-4, (upper + lower) * 0.998)
    unit = d / (np.hypot(*d) + 1e-9)
    c = a + unit * reach
    x = (upper ** 2 - lower ** 2 + reach ** 2) / (2 * reach)
    y = np.sqrt(max(0, upper ** 2 - x ** 2))
    joint = a + unit * x + np.array([-unit[1], unit[0]]) * y * direction
    t = np.linspace(0, 1, 6)[:, None]
    soft = 0.72
    s1, s2 = a + (joint - a) * soft, c + (joint - c) * soft
    corner = (1 - t) ** 2 * s1 + 2 * t * (1 - t) * joint + t ** 2 * s2
    return np.vstack([a[None], corner, c[None]]), c


# ------------------------------------------------------------------ props

def hat_top(c, place, colour):
    c.shape(place(rounded([(-0.15, 0.02), (0.15, 0.02), (0.175, 0.33), (-0.175, 0.33)], [0.01, 0.01, 0.04, 0.04])), LINE, colour)
    c.shade(place([(-0.15, 0.03), (0.15, 0.03), (0.155, 0.095), (-0.155, 0.095)]), 0.75, colour)
    c.shape(place(curve([(-0.30, 0.03), (-0.15, -0.015), (0, -0.025), (0.15, -0.015), (0.30, 0.03), (0.16, 0.035), (0, 0.025), (-0.16, 0.035)], True)), LINE * 0.9, colour)


def hat_lumber(c, place, colour):
    # Trapper cap: soft crown, folded brim, ear flap at the back.
    c.shape(place(curve([(-0.22, 0.04), (-0.235, -0.12), (-0.17, -0.235), (-0.085, -0.20), (-0.06, -0.06), (-0.05, 0.05)], True)), LINE, colour)
    c.shape(place(curve([(-0.21, 0.04), (-0.20, 0.17), (-0.09, 0.255), (0.07, 0.25), (0.18, 0.16), (0.20, 0.04)], False)), LINE, colour)
    brim = rounded([(-0.235, -0.035), (0.235, -0.035), (0.245, 0.085), (-0.225, 0.085)], 0.05)
    c.shape(place(brim), LINE, colour)
    c.shade(place(brim), 0.34, colour)


def hat_miner(c, place, colour):
    c.shape(place(curve([(-0.225, 0.0), (-0.20, 0.13), (-0.10, 0.225), (0.03, 0.235), (0.14, 0.17), (0.205, 0.0)])), LINE, colour)
    c.line(place(curve([(-0.07, 0.215), (-0.04, 0.12), (-0.04, 0.03)])), LINE * 0.6, colour)
    c.shape(place(rounded([(-0.255, -0.025), (0.285, -0.025), (0.27, 0.03), (-0.245, 0.03)], 0.02)), LINE * 0.9, colour)
    c.shape(place(rounded([(0.15, 0.06), (0.25, 0.05), (0.265, 0.165), (0.165, 0.175)], 0.03)), LINE * 0.85, colour)
    c.shade(place(rounded([(0.17, 0.08), (0.24, 0.07), (0.25, 0.145), (0.18, 0.15)], 0.02)), 0.9, colour)


def hat_hunter(c, place, colour):
    # Felt hat with a feather.
    c.line(place(curve([(-0.10, 0.09), (-0.20, 0.23), (-0.245, 0.36)])), LINE * 0.8, colour)
    c.line(place(curve([(-0.10, 0.09), (-0.125, 0.24), (-0.245, 0.36)])), LINE * 0.8, colour)
    c.shape(place(curve([(-0.16, 0.0), (-0.15, 0.13), (-0.07, 0.205), (0.0, 0.17), (0.075, 0.205), (0.145, 0.12), (0.16, 0.0)])), LINE, colour)
    c.shade(place([(-0.16, 0.02), (0.16, 0.02), (0.155, 0.07), (-0.155, 0.07)]), 0.7, colour)
    c.shape(place(curve([(-0.31, 0.0), (-0.16, -0.03), (0.02, -0.03), (0.19, -0.025), (0.325, -0.05), (0.18, 0.025), (0.0, 0.03), (-0.16, 0.03)], True)), LINE * 0.9, colour)


def tool_axe(c, place, colour):
    c.shape(place(curve([(-0.17, -0.022), (0.2, -0.012), (0.62, -0.02), (0.62, 0.02), (0.2, 0.022), (-0.17, 0.022)], False)), LINE * 0.7, colour)
    head = rounded([(0.475, 0.035), (0.615, 0.035), (0.665, -0.20), (0.40, -0.215)], [0.01, 0.02, 0.03, 0.03])
    head = np.vstack([curve([(0.485, 0.045), (0.605, 0.045)]), curve([(0.605, -0.03), (0.64, -0.13), (0.70, -0.20)]),
                      curve([(0.55, -0.245), (0.39, -0.21)]), curve([(0.455, -0.13), (0.485, -0.03)])])
    c.shape(place(head), LINE * 0.9, colour)
    c.shade(place(np.vstack([curve([(0.665, -0.155), (0.70, -0.20), (0.55, -0.245), (0.39, -0.21), (0.42, -0.165), (0.55, -0.19)])])), 0.8, colour)


def tool_pickaxe(c, place, colour):
    c.shape(place([(-0.17, -0.022), (0.60, -0.022), (0.60, 0.022), (-0.17, 0.022)]), LINE * 0.7, colour)
    head = np.vstack([curve([(0.40, 0.36), (0.56, 0.19), (0.625, 0.0), (0.56, -0.19), (0.40, -0.36)]),
                      curve([(0.40, -0.36), (0.505, -0.17), (0.53, 0.0), (0.505, 0.17), (0.40, 0.36)])])
    c.shape(place(head), LINE * 0.9, colour)


def tool_cane(c, place, colour):
    """Held at the bottom of the shaft when it is swung, so the crook does the hitting."""
    shaft = [(-0.10, -0.02), (0.60, -0.02), (0.60, 0.02), (-0.10, 0.02)]
    c.shape(place(shaft), LINE * 0.7, colour)
    crook = curve([(0.58, 0.0), (0.70, -0.01), (0.77, -0.09), (0.73, -0.19), (0.63, -0.20)])
    c.line(place(crook), LINE * 2.1, colour, taper=0).line(place(crook[1:-1]), LINE * 0.7, BOARD, taper=0)


def tool_stick(c, place, colour):
    """The same cane on a walk: the hand on the crook, the tip near the ground."""
    c.shape(place([(-0.02, -0.02), (0.62, -0.02), (0.62, 0.02), (-0.02, 0.02)]), LINE * 0.7, colour)
    crook = curve([(0.0, 0.0), (-0.11, -0.01), (-0.17, -0.09), (-0.13, -0.18), (-0.04, -0.19)])
    c.line(place(crook), LINE * 2.1, colour, taper=0).line(place(crook[1:-1]), LINE * 0.7, BOARD, taper=0)


def tool_hammer(c, place, colour):
    c.shape(place([(-0.12, -0.02), (0.34, -0.02), (0.34, 0.02), (-0.12, 0.02)]), LINE * 0.7, colour)
    c.shape(place(box(0.30, -0.13, 0.43, 0.13, 0.025)), LINE * 0.9, colour)


def bow(c, place, colour, pull):
    limb = curve([(-0.13, 0.44), (0.0, 0.28), (0.045, 0.0), (0.0, -0.28), (-0.13, -0.44)])
    c.line(place([(-0.13, 0.44), (-0.13 - pull, 0.0), (-0.13, -0.44)]), LINE * 0.38, CHALK, 0.9, taper=0)
    c.line(place(limb), LINE * 1.15, colour, taper=0.3)
    if pull > 0.04:
        c.line(place([(-0.13 - pull, 0.0), (0.36 - pull * 0.35, 0.0)]), LINE * 0.6, CHALK, taper=0)
        tip = 0.40 - pull * 0.35
        c.line(place([(tip - 0.08, 0.05), (tip, 0), (tip - 0.08, -0.05)]), LINE * 0.7, CHALK, taper=0)


CLASSES = {
    "Manager": (hat_top, "stick", VIOLET),
    "Lumberjack": (hat_lumber, "axe", ORANGE),
    "Miner": (hat_miner, "pickaxe", YELLOW),
    "Hunter": (hat_hunter, "bow", GREEN),
}
def hat_bowler(c, place, colour):
    c.shape(place(curve([(-0.17, 0.02), (-0.16, 0.15), (0.0, 0.24), (0.16, 0.15), (0.17, 0.02)])), LINE, colour)
    c.shade(place([(-0.165, 0.03), (0.165, 0.03), (0.165, 0.085), (-0.165, 0.085)]), 0.75, colour)
    c.shape(place(curve([(-0.28, 0.045), (-0.15, -0.005), (0, -0.015), (0.15, -0.005), (0.28, 0.045), (0.15, 0.04), (0, 0.03), (-0.15, 0.04)], True)), LINE * 0.9, colour)


def tool_suitcase(c, place, colour):
    c.line(place([(0.0, -0.07), (0.05, -0.07), (0.05, 0.07), (0.0, 0.07)]), LINE * 0.8, colour, taper=0)
    case = box(0.05, -0.21, 0.36, 0.21, 0.03)
    c.shape(place(case), LINE * 0.9, colour).line(place([(0.05, -0.12), (0.36, -0.12)]), LINE * 0.6, colour).line(place([(0.05, 0.12), (0.36, 0.12)]), LINE * 0.6, colour)


# Not part of the crew: only stands and waits.
GUESTS = {"Passenger": (hat_bowler, "suitcase", BLUE)}
TOOLS = {"axe": tool_axe, "pickaxe": tool_pickaxe, "hammer": tool_hammer, "cane": tool_cane, "stick": tool_stick, "suitcase": tool_suitcase}


# ------------------------------------------------------------------ figure

def draw(p, crew, tool="class", bounds=FRAME, ppu=PPU):
    hat, own_tool, accent = CLASSES.get(crew) or GUESTS[crew]
    tool = own_tool if tool == "class" else tool
    c = Canvas(*bounds, ppu=ppu)
    X, Y = c.grid((0, c.h, 0, c.w))

    q = p["squash"]
    hip = np.array([p["hip"][0], p["hip"][1] * q])
    lean = np.radians(p["lean"])
    up = np.array([np.sin(lean), np.cos(lean)])
    side = np.array([up[1], -up[0]])
    neck = hip + up * 0.44 * q
    shoulder = neck - up * 0.055
    head = neck + up * 0.215 + np.asarray(p["head"])
    facing_f, facing_b = shoulder + side * 0.015, shoulder - side * 0.02

    leg_b, ankle_b = bend(hip - side * 0.045, np.add(p["foot_b"], (0, 0.055)), 0.31, 0.31, 1)
    leg_f, ankle_f = bend(hip + side * 0.045, np.add(p["foot_f"], (0, 0.055)), 0.31, 0.31, 1)
    arm_b, wrist_b = bend(facing_b, p["hand_b"], 0.235, 0.235, -1)
    arm_f, wrist_f = bend(facing_f, p["hand_f"], 0.235, 0.235, -1)

    def foot(ankle, toe):
        a = np.radians(toe)
        return np.array([ankle - np.array([np.cos(a), np.sin(a)]) * 0.02, ankle + np.array([np.cos(a), np.sin(a)]) * 0.105])

    def leg(path, ankle, toe):
        return blend(sd_limb(X, Y, path, [0.100, 0.082, 0.066]), sd_limb(X, Y, foot(ankle, toe), [0.064, 0.050]), 0.03)

    # Anything carried by the back hand sits behind the body.
    c.silhouette(blend(sd_limb(X, Y, arm_b, [0.066, 0.058, 0.054]), sd_limb(X, Y, np.array([wrist_b, wrist_b + 1e-3]), [0.060]), 0.02), LINE)
    c.silhouette(leg(leg_b, ankle_b, p["toe_b"]), LINE)

    torso = sd_limb(X, Y, np.array([hip, hip + up * 0.2, shoulder - up * 0.02]), [0.118, 0.118, 0.140])
    c.silhouette(blend(torso, leg(leg_f, ankle_f, p["toe_f"]), 0.045), LINE)

    # Smear behind the tool head on the fastest frames.
    if p["smear"] is not None:
        start, end, radius = p["smear"]
        centre = wrist_f
        for k, (r, s) in enumerate([(radius, 0.75), (radius - 0.11, 0.5), (radius - 0.2, 0.3)]):
            arc = ellipse(*centre, r, start=start + k * 9, end=end, n=26)
            c.line(arc, 0.05 - 0.01 * k, accent if tool == own_tool else CHALK, s, taper=0.95)

    c.shape(ellipse(*head, 0.195, 0.20), LINE)

    tilt = -p["lean"] * 0.6 + p["hat"]
    hat(c, lambda pts: transform(pts, tilt, 1.0, head + np.array([-np.sin(np.radians(tilt)), np.cos(np.radians(tilt))]) * 0.075), accent)

    def held(pts):
        return transform(pts, p["tool"], 1.0, wrist_f)

    if tool == "bow":
        bow(c, held, accent, p["draw"])
    elif tool in TOOLS:
        TOOLS[tool](c, held, accent if tool in (own_tool, "cane") else CHALK)

    if p["hold_b"] and np.hypot(*(wrist_b - wrist_f)) < 0.24:  # second hand on the shaft, in front of the tool
        c.silhouette(sd_limb(X, Y, np.array([wrist_b, wrist_b + 1e-3]), [0.058]), LINE)
    if p["food"] > 0.05:  # held between the fingers, so the hand is drawn over its lower half
        size = 0.092 * p["food"]
        berry = wrist_f + np.array([0.02, 0.055 + size * 0.55])
        c.shape(ellipse(*berry, size, size), LINE * 0.85, RED)
        c.line(np.array([berry + (0, size), berry + (0.03, size + 0.05)]), LINE * 0.7, CHALK)
    arm = blend(sd_limb(X, Y, arm_f, [0.066, 0.058, 0.054]), sd_limb(X, Y, np.array([wrist_f, wrist_f + 1e-3]), [0.060]), 0.02)
    open_shoulder = smoothstep(0.100, 0.112, np.hypot(X - facing_f[0], Y - facing_f[1]))
    c.silhouette(arm, LINE, mask=open_shoulder)
    return c.image()


# ------------------------------------------------------------------ animations

def idle(crew):
    low = pose(CARRY[crew], hip=(0.0, 0.635), lean=4.5)
    low["hand_f"] = tuple(np.add(low["hand_f"], (0.004, -0.022)))
    low["hand_b"] = tuple(np.add(low["hand_b"], (-0.004, -0.02)))
    low["tool"] = low["tool"] - 2.5
    low["head"] = (0.006, -0.008)
    return tween([(0, CARRY[crew]), (0.5, low)], 12, loop=True)


def run(crew):
    """Contact, down, passing, up - twice, with the legs swapped."""
    c = CARRY[crew]
    steps = [  # hip y, lean, lead foot, lead toe, trail foot, trail toe
        (0.635, 15, (0.34, 0.03), 18, (-0.36, 0.17), -62),
        (0.575, 17, (0.20, 0.0), 0, (-0.42, 0.33), -80),
        (0.640, 14, (-0.06, 0.0), 0, (-0.10, 0.27), -48),
        (0.700, 12, (-0.27, 0.05), -34, (0.24, 0.27), -8),
    ]
    swing = [((0.13, 0.62), (0.17, 0.86)), ((0.10, 0.63), (0.12, 0.76)), ((0.17, 0.66), (-0.05, 0.62)), ((0.27, 0.74), (-0.24, 0.68))]
    keys = []
    for half in range(2):
        for k, (height, lean, near, near_toe, far, far_toe) in enumerate(steps):
            hand_a, hand_b = swing[k]
            if half:
                hand_a, hand_b = [((0.27, 0.80), (-0.27, 0.72)), ((0.27, 0.77), (-0.24, 0.68)), ((0.20, 0.69), (-0.02, 0.62)), ((0.14, 0.64), (0.14, 0.78))][k]
            f, b = ((near, near_toe), (far, far_toe)) if not half else ((far, far_toe), (near, near_toe))
            keys.append(((half * 4 + k) / 8, pose(c, hip=(0.0, height), lean=lean, foot_f=f[0], toe_f=f[1], foot_b=b[0], toe_b=b[1],
                        hand_f=hand_a, hand_b=hand_b, tool=max(c["tool"], -52) - 14 + 9 * np.sin((half * 4 + k) / 8 * 2 * np.pi),
                        head=(0.02, 0.0), hat=2 * np.cos((half * 4 + k) / 4 * 2 * np.pi), ease=False)))
    return tween(keys, 12, loop=True)


def jump(crew):
    c = CARRY[crew]
    crouch = pose(c, hip=(0, 0.50), lean=16, hand_f=(0.10, 0.50), hand_b=(-0.30, 0.55), head=(0.01, -0.02))
    launch = pose(c, hip=(0.02, 0.74), lean=6, foot_f=(0.05, 0.02), toe_f=-58, foot_b=(-0.16, 0.06), toe_b=-66,
                  hand_f=(0.33, 1.12), hand_b=(-0.02, 1.02), tool=c["tool"] + 12)
    rise = pose(c, hip=(0, 0.72), lean=8, foot_f=(0.18, 0.30), toe_f=-22, foot_b=(-0.20, 0.10), toe_b=-62,
                hand_f=(0.34, 1.06), hand_b=(-0.27, 0.92), hat=-3)
    return tween([(0, crouch), (0.28, launch), (1, rise)], 6)


def fall(crew):
    c = CARRY[crew]
    a = pose(c, hip=(0, 0.72), lean=-2, foot_f=(0.20, 0.16), toe_f=-14, foot_b=(-0.14, 0.08), toe_b=-34,
             hand_f=(0.36, 1.02), hand_b=(-0.38, 1.10), tool=c["tool"] + 14, hat=5, head=(0, 0.004))
    b = pose(a, hand_f=(0.37, 1.08), hand_b=(-0.37, 1.16), foot_f=(0.21, 0.13), foot_b=(-0.15, 0.11), hat=8, head=(0, 0.012))
    return tween([(0, a), (0.5, b)], 6, loop=True)


def land(crew):
    c = CARRY[crew]
    squash = pose(c, tool=max(c["tool"], -48), hip=(0, 0.46), lean=20, squash=0.96, foot_f=(0.19, 0), foot_b=(-0.17, 0), hand_f=(0.30, 0.48),
                  hand_b=(-0.30, 0.58), head=(0.02, -0.03), hat=-5)
    over = pose(c, hip=(0, 0.68), lean=1, head=(0, 0.008), hat=2)
    return tween([(0, squash), (0.2, squash), (0.7, over), (1, c)], 6)


def swing(ready, high, strike, recoil, smear, crew):
    """Anticipate, hang, smear, impact, settle. Uneven timing is what gives the blow its weight."""
    c = WORK.get(crew, CARRY[crew])
    keys = [(0.0, pose(c, hold_b=False)), (0.14, ready), (0.30, high), (0.40, pose(high, hip=tuple(np.add(high["hip"], (-0.015, 0.012))))),
            (0.50, pose(strike, smear=smear)), (0.58, pose(strike, smear=None)), (0.70, recoil), (1.0, pose(c, hold_b=False))]
    return tween(keys, 14)


def chop(crew):
    base = pose(WORK.get(crew, CARRY[crew]), hold_b=True, foot_f=(0.24, 0), foot_b=(-0.22, 0))
    ready = pose(base, hip=(-0.05, 0.62), lean=-4, hand_f=(0.02, 0.92), hand_b=(-0.09, 0.80), tool=118)
    high = pose(base, hip=(-0.10, 0.63), lean=-15, hand_f=(-0.24, 1.17), hand_b=(-0.22, 1.02), tool=158, hat=-6)
    strike = pose(base, hip=(0.10, 0.575), lean=23, hand_f=(0.50, 0.82), hand_b=(0.36, 0.74), tool=6, toe_b=-30, foot_b=(-0.24, 0.03), hat=6)
    recoil = pose(strike, hip=(0.08, 0.59), lean=18, hand_f=(0.44, 0.86), hand_b=(0.31, 0.77), tool=17, smear=None)
    return swing(ready, high, strike, recoil, (120, 14, 0.62), crew)


def mine(crew):
    base = pose(WORK.get(crew, CARRY[crew]), hold_b=True, foot_f=(0.23, 0), foot_b=(-0.21, 0))
    ready = pose(base, hip=(-0.03, 0.62), lean=-3, hand_f=(0.06, 1.02), hand_b=(0.0, 0.88), tool=104)
    high = pose(base, hip=(-0.05, 0.665), lean=-12, hand_f=(-0.02, 1.43), hand_b=(-0.06, 1.29), tool=140, toe_f=-18, foot_f=(0.21, 0.02), hat=-6)
    strike = pose(base, hip=(0.06, 0.53), lean=36, hand_f=(0.50, 0.60), hand_b=(0.38, 0.66), tool=-22, toe_b=-30, foot_b=(-0.23, 0.03), hat=8)
    recoil = pose(strike, hip=(0.05, 0.55), lean=30, hand_f=(0.47, 0.68), hand_b=(0.35, 0.72), tool=-8)
    return swing(ready, high, strike, recoil, (104, -14, 0.60), crew)


def cane(crew):
    """A fencer's cut: one hand, the other held out for balance, a long step into it."""
    base = pose(WORK[crew], foot_f=(0.20, 0), foot_b=(-0.20, 0))
    ready = pose(base, hip=(-0.04, 0.62), lean=-3, hand_f=(0.04, 1.02), hand_b=(-0.26, 0.86), tool=112)
    high = pose(base, hip=(-0.08, 0.635), lean=-12, hand_f=(-0.14, 1.26), hand_b=(0.20, 0.98), tool=150, hat=-6)
    strike = pose(base, hip=(0.11, 0.56), lean=24, hand_f=(0.42, 0.90), hand_b=(-0.30, 0.98), tool=4, toe_b=-34, foot_f=(0.34, 0), foot_b=(-0.26, 0.03), hat=8)
    recoil = pose(strike, hip=(0.08, 0.59), lean=16, hand_f=(0.38, 0.94), tool=20)
    return swing(ready, high, strike, recoil, (118, 12, 0.66), crew)


def hammer(crew):
    base = pose(hip=(-0.02, 0.46), lean=20, foot_f=(0.20, 0), foot_b=(-0.24, 0.02), toe_b=-30, hand_b=(0.20, 0.52), hand_f=(0.26, 0.72), tool=70)
    high = pose(base, lean=10, hand_f=(0.08, 1.06), tool=122, hip=(-0.05, 0.50))
    strike = pose(base, lean=27, hand_f=(0.42, 0.56), tool=-6, hip=(0.0, 0.44))
    return tween([(0, base), (0.28, high), (0.38, high), (0.5, pose(strike, smear=(112, 10, 0.36))), (0.58, strike),
                  (0.70, pose(strike, hand_f=(0.40, 0.63), tool=10)), (1, base)], 12)


def gather(crew):
    c = pose(tool=60)
    reach = pose(c, hip=(0.04, 0.575), lean=24, hand_f=(0.50, 0.72), hand_b=(-0.12, 0.60), foot_f=(0.18, 0), foot_b=(-0.18, 0))
    grab = pose(reach, hand_f=(0.53, 0.76), lean=25)
    pull = pose(c, hip=(-0.03, 0.625), lean=2, hand_f=(0.22, 0.98), hand_b=(-0.18, 0.66), head=(0.0, 0.004), hat=-4)
    return tween([(0, c), (0.35, reach), (0.48, grab), (0.68, pull), (1, c)], 10)


def eat(crew):
    """Up to the mouth, bite, chew, second bite, a happy nod. The tool is put away meanwhile."""
    c = pose(tool=60, hand_b=(-0.15, 0.65))
    show = pose(c, hand_f=(0.36, 0.98), lean=2, food=1.0)
    near = pose(c, hand_f=(0.27, 1.13), lean=7, head=(0.02, -0.012), food=1.0)
    bite = pose(near, lean=11, head=(0.045, -0.03), hat=-3, food=0.62)
    chew_up = pose(c, hand_f=(0.33, 1.02), lean=1, head=(-0.005, 0.014), hat=2, food=0.62)
    chew_down = pose(chew_up, lean=3, head=(0.008, -0.016), hat=-1)
    last = pose(bite, food=0.0)
    glad = pose(c, hand_f=(0.24, 0.86), lean=-4, head=(-0.01, 0.018), hat=3)
    return tween([(0, show), (0.14, near), (0.22, bite), (0.34, chew_up), (0.42, chew_down), (0.50, chew_up), (0.58, near | dict(food=0.62)),
                  (0.66, last), (0.76, glad), (0.84, pose(glad, head=(0.01, -0.012))), (0.92, glad), (1, c)], 20)


def climb(crew):
    """Hand over hand, with the opposite leg following."""
    keys = []
    for half in range(2):
        up, low, step, stand = (0.20, 1.40), (0.18, 0.98), (0.20, 0.36), (0.15, 0.04)
        mid_a, mid_b = (0.21, 1.20), (0.21, 1.20)
        a = pose(hip=(-0.05, 0.66), lean=7, hand_f=up if half == 0 else low, hand_b=low if half == 0 else up,
                 foot_f=stand if half == 0 else step, foot_b=step if half == 0 else stand, toe_f=12, toe_b=12, head=(0.0, 0.01), ease=False)
        b = pose(a, hip=(-0.06, 0.69), hand_f=mid_a, hand_b=mid_b, foot_f=(0.10, 0.20), foot_b=(0.10, 0.20), hat=2, ease=False)
        keys += [(half * 0.5, a), (half * 0.5 + 0.25, b)]
    return tween(keys, 8, loop=True)


def skid(crew):
    """Heels dug in, leaning back against the slide, arms out for balance. Still faces the way it was going."""
    c = CARRY[crew]
    tool = max(c["tool"], -62)
    a = pose(c, hip=(-0.13, 0.52), lean=-19, foot_f=(0.33, 0.015), toe_f=26, foot_b=(0.09, 0.0), toe_b=14,
             hand_f=(0.30, 0.98), hand_b=(-0.46, 0.92), tool=tool, head=(0.03, -0.012), hat=9)
    b = pose(a, hip=(-0.14, 0.505), lean=-21, foot_f=(0.345, 0.02), hand_f=(0.31, 1.02), hand_b=(-0.47, 0.97), tool=tool + 6, hat=13)
    return tween([(0, a), (0.5, b)], 4, loop=True)


def shoot(crew):
    c = CARRY[crew]
    aim = pose(c, hip=(-0.01, 0.635), lean=-3, foot_f=(0.22, 0), foot_b=(-0.20, 0), hand_f=(0.47, 1.05), hand_b=(0.26, 1.02), tool=0, draw=0.05)
    full = pose(aim, hip=(-0.04, 0.625), lean=-6, hand_f=(0.48, 1.06), hand_b=(-0.02, 1.07), draw=0.33)
    loose = pose(aim, hip=(-0.03, 0.63), lean=-7, hand_f=(0.48, 1.07), hand_b=(-0.20, 1.10), draw=0.0, hat=-4)
    return tween([(0, c), (0.2, aim), (0.52, full), (0.68, full), (0.73, loose), (0.85, loose), (1, c)], 16)


CARRY = {
    "Manager": pose(hand_f=(0.31, 0.69), tool=-80),
    "Lumberjack": pose(tool=58),
    "Miner": pose(tool=58),
    "Hunter": pose(hand_f=(0.24, 0.70), tool=-8),
    "Passenger": pose(hand_f=(0.20, 0.64), tool=-88),
}
# How the shaft of a tool is held where that differs from how it is carried.
WORK = {"Manager": pose()}
# name -> (builder, tool override, frames per second, loops, frame index where the blow lands)
ANIMATIONS = {
    "Idle": (idle, "class", 10, True, -1),
    "Run": (run, "class", 24, True, -1),
    "Jump": (jump, "class", 18, False, -1),
    "Fall": (fall, "class", 12, True, -1),
    "Land": (land, "class", 20, False, -1),
    "Chop": (chop, "axe", 24, False, 7),
    "Mine": (mine, "pickaxe", 24, False, 7),
    "Gather": (gather, None, 24, False, 4),
    "Hammer": (hammer, "hammer", 24, False, 6),
    "Eat": (eat, None, 20, False, 4),
    "Shoot": (shoot, "bow", 24, False, 11),
    "Cane": (cane, "cane", 24, False, 7),
    "Climb": (climb, None, 14, True, -1),
    "Skid": (skid, "class", 16, True, -1),
}


def render(crew, name):
    builder, tool, *_ = ANIMATIONS[name]
    return [draw(p, crew, tool) for p in builder(crew)]


if __name__ == "__main__":
    import sys
    from concurrent.futures import ProcessPoolExecutor
    from review import sheet
    jobs = [("Lumberjack", "Idle"), ("Lumberjack", "Run"), ("Lumberjack", "Jump"), ("Lumberjack", "Fall"), ("Lumberjack", "Land"), ("Lumberjack", "Chop"),
            ("Miner", "Mine"), ("Manager", "Gather"), ("Miner", "Hammer"), ("Hunter", "Shoot"), ("Miner", "Eat")]
    with ProcessPoolExecutor(6) as pool:
        frames = list(pool.map(render, *zip(*jobs)))
    for (crew, name), images in zip(jobs, frames):
        sheet(images, f"out/{name}.png", 7 if len(images) > 12 else 6, 0.75)
    sheet([images[0] for images in frames[:1]] + [draw(CARRY[k], k) for k in CLASSES], "out/crew.png", 5, 1.0)
