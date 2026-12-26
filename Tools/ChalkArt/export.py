"""Renders every sprite and a manifest that the Unity builder reads.

    python export.py <output folder>               everything (about three minutes)
    python export.py <output folder> Tree Puff     just these
"""
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor

from PIL import Image

import atmosphere
import backdrops
import character
import foes
import props
from backdrops import layer, sky
from character import ANIMATIONS, CARRY, CLASSES, FRAME, draw
from atmosphere import *
from atmosphere import AURORA_BOX, AURORA_PPU, FLECK_BOX, FLECKS
from creatures import SHEETS, creature
from props import *
from scenery import *
from scenery import ICONS2
from secrets_art import *
from secrets_art import SPIDER

SHEETS["Spider"] = SPIDER
SHEETS.update(foes.SHEETS)

SWAY, RUSTLE, FLAMES = 16, 10, 10
BREEZE = 12  # frames for the trees of the later biomes
MAX_WIDTH = 4096


def rustle_push(i):
    t = i / RUSTLE
    return 0.62 * np.sin(TAU * 1.5 * t) * (1 - t) ** 1.3, 1.6 * np.sin(TAU * 3 * t) * (1 - t)


def single(name, function, args, box, ppu=PPU, border=0, tiled=False):
    return dict(name=name, calls=[(function, args)], box=box, ppu=ppu, border=border, tiled=tiled)


def sheet(name, calls, box):
    return dict(name=name, calls=calls, box=box, ppu=PPU, border=0, tiled=False)


def jobs():
    out = [
        single("Track", "track", (), (0, -1.7, 4, 0.25), tiled=True),
        single("Sky", "sky", (), backdrops.layer_box(*backdrops.SKY[:2]), backdrops.SKY[0], tiled=True),
        *[single(biome + depth, "layer", (biome, depth), backdrops.layer_box(ppu, height), ppu, tiled=True)
          for biome in backdrops.BIOMES for depth, (ppu, height, _) in backdrops.LAYERS.items()],
        single("Board", "board", (), (0, 0, 20.48, 20.48), 50, tiled=True),
        single("Erased", "erased", (), (0, -3, 10, 12), 100, tiled=True),
        single("BrokenTrack", "broken_track", (), (-1.0, -0.42, 1.0, 0.85)),
        single("Warning", "warning", (), (-0.42, -0.06, 0.42, 0.74)),
        single("Marker", "marker", (), (-0.60, -0.60, 0.60, 0.60)),
        single("Pointer", "pointer", (), (-0.24, -0.24, 0.24, 0.24)),
        single("Engine", "engine", (), (-0.25, 0.25, 6.75, 5.55)),
        single("Wheel", "wheel", (), (-0.55, -0.55, 0.55, 0.55)),
        single("Rod", "rod", (), (-1.75, -0.12, 1.75, 0.12)),
        single("Needle", "needle", (), (-0.75, -0.12, 0.12, 0.12)),
        single("Lever", "lever", (), (-0.2, -0.1, 0.2, 1.12)),
        single("LeverBase", "lever_base", (), (-0.62, -0.05, 0.62, 0.62)),
        single("Duster", "duster", (), (-0.75, -1.5, 0.75, 1.5)),
        single("ChalkStick", "chalk_stick", (), (-0.1, -0.1, 0.62, 0.72)),
        single("Puff", "puff", (35,), (-0.32, -0.32, 0.32, 0.32)),
        single("Chip", "chip", (), (-0.09, -0.09, 0.09, 0.09)),
        single("Arrow", "arrow", (), (-0.62, -0.1, 0.1, 0.1)),
        single("Frame", "frame", (), (-0.32, -0.32, 0.32, 0.32), border=20),
        single("Train", "icon", ("icon_train", -0.56, -0.32, 0.6, 0.4), (-0.56, -0.32, 0.6, 0.4), ICON),
        sheet("LogEnd", [("log_end", (17 + i,)) for i in range(3)], (-0.25, -0.25, 0.25, 0.25)),
        sheet("Bars", [("bar", (i, broken)) for broken in (False, True) for i in range(4)], (6.38, 0.0, 7.72, 1.56)),
        sheet("Flames", [("flames", (i / FLAMES,)) for i in range(FLAMES)], (-0.92, -0.02, 0.92, 0.84)),
        sheet("Rock", [("rock", (0,)), ("rock", (1,))], ROCK_BOX),
        sheet("Tree", [("tree", (i / SWAY, stage)) for stage in (0, 1) for i in range(SWAY)], TREE_BOX),
        # Per stage: a gentle breeze loop, then the shake when somebody brushes past.
        sheet("Bush", [("bush", call) for berries in (2, 1) for call in
                       [(0.045 * np.sin(TAU * i / 12), 0.35 * np.sin(TAU * i / 12 + 1), berries) for i in range(12)]
                       + [(*rustle_push(i), berries) for i in range(RUSTLE)]], BUSH_BOX),
        # Other biomes
        sheet("Pine", [("pine", (i / BREEZE, stage)) for stage in (0, 1) for i in range(BREEZE)], PINE_BOX),
        sheet("SnowPine", [("pine", (i / BREEZE, stage, True)) for stage in (0, 1) for i in range(BREEZE)], PINE_BOX),
        sheet("Willow", [("willow", (i / BREEZE, stage)) for stage in (0, 1) for i in range(BREEZE)], WILLOW_BOX),
        sheet("DeadTree", [("dry_tree", (i / BREEZE,)) for i in range(BREEZE)], (-1.3, -0.08, 1.4, 3.3)),
        *[sheet(name, [(function, call) for left in (2, 1) for call in
                       [(0.03 * np.sin(TAU * i / 12), 0.35 * np.sin(TAU * i / 12 + 1), left) for i in range(12)]
                       + [(*rustle_push(i), left) for i in range(RUSTLE)]], box)
          for name, function, box in (("Cactus", "cactus", CACTUS_BOX), ("Mushrooms", "mushrooms", MUSHROOM_BOX))],
        *[sheet(kind, [("boulder", (kind, 0)), ("boulder", (kind, 1))], ROCK_BOX) for kind in ROCKS],
        sheet("Decor", [("decor", (i,)) for i in range(10)], DECOR_BOX),
        # Secrets
        single("GiantTree", "giant_tree", (), GIANT_BOX),
        single("Cave", "cave", (), CAVE_BOX),
        single("TreeHouse", "tree_house", (), TREE_HOUSE_BOX),
        single("TwinTrees", "twin_trees", (), TWIN_BOX),
        single("OldMine", "old_mine", (), MINE_BOX),
        single("Grotto", "grotto", (), GROTTO_BOX),
        sheet("Relic", [("relic", (kind,)) for kind in RELICS], RELIC_BOX),
        *[sheet("Vines" + tree, [("vines", (tree, i)) for i in range(3)], vines_box(tree)) for tree in VINES],
        sheet("Plug", [("plug", (i,)) for i in range(3)], DOOR_BOX),
        sheet("Chest", [("chest", (False,)), ("chest", (True,))], CHEST_BOX),
        sheet("Passenger", [("figure", ("Passenger", "Idle", i)) for i in range(12)], FRAME),
        # In the air
        sheet("Weather", [("fleck", (kind,)) for kind in FLECKS], FLECK_BOX),
        *[sheet(name, [(function, (i,)) for i in range(count)], getattr(atmosphere, box + "_BOX")) for name, function, count, box in (
            ("Swift", "swift", 6, "SMALL"), ("Butterfly", "butterfly", 8, "SMALL"), ("Dragonfly", "dragonfly", 4, "SMALL"),
            ("Bat", "bat", 6, "SMALL"), ("Goose", "goose", 8, "GOOSE"), ("Vulture", "vulture", 8, "VULTURE"),
            ("Gust", "gust", 12, "GUST"), ("DustDevil", "dust_devil", 8, "DEVIL"))],
        single("Tumbleweed", "tumbleweed", (), atmosphere.WEED_BOX),
        single("PaperPlane", "paper_plane", (), atmosphere.PLANE_BOX),
        single("Balloon", "balloon", (), atmosphere.BALLOON_BOX),
        single("Aurora", "aurora", (), AURORA_BOX, AURORA_PPU),
        single("Mist", "mist", (), MIST_BOX, MIST_PPU),
        single("Shadow", "shadow", (), atmosphere.SHADOW_BOX),
        # Station and carts
        single("House", "house", (), HOUSE_BOX),
        single("Stall", "stall", (), STALL_BOX),
        single("Stand", "stand", (), STAND_BOX),
        single("Easel", "easel", (), EASEL_BOX),
        single("Notice", "notice", (), BOARD_BOX),
        single("FasterEngine", "faster_engine", (), FASTER_BOX),
        *[single(kind + "Cart", "cart", (kind,), CART_BOX) for kind in ("Kitchen", "Workshop", "Forge", "Log", "Mineral", "Food", "Weapons")],
        sheet("Bridge", [("bridge", (i,)) for i in range(3)], BRIDGE_BOX),
        sheet("Wreck", [("wreck", (i,)) for i in range(3)], WRECK_BOX),
        sheet("Barricade", [("barricade", (i,)) for i in range(3)], BARRICADE_BOX),
        sheet("LeaningPlank", [("leaning_plank", (i,)) for i in range(3)], PLANK_BOX),
    ]
    out += [single(name, "icon", (name,), (-0.32, -0.32, 0.32, 0.32), ICON) for name in (*ICONS, *ICONS2)]
    for name, (box, motions) in SHEETS.items():
        out.append(sheet(name, [("creature", (name, m, i)) for m, (_, count) in enumerate(motions) for i in range(count)], box))
    for crew in CLASSES:
        calls = [("figure", (crew, name, i)) for name in clips(crew) for i in range(len(ANIMATIONS[name][0](crew)))]
        out.append(sheet(crew, calls, FRAME))
        out.append(single(crew + "Portrait", "portrait", (crew,), PORTRAIT, 220))
    return out


PORTRAIT = (-0.42, 0.98, 0.42, 1.92)


def clips(crew):
    own = {"Shoot": "Hunter", "Cane": "Manager"}
    return [name for name in ANIMATIONS if own.get(name, crew) == crew]


def figure(crew, name, i):
    builder, tool, *_ = ANIMATIONS[name]
    return draw(builder(crew)[i], crew, tool)


def portrait(crew):
    return draw(CARRY[crew], crew, None, PORTRAIT, 220)


def call(job):
    function, args = job
    if function == "icon":
        target = getattr(props, args[0]) if hasattr(props, args[0]) else {**ICONS, **ICONS2}[args[0]]
        return icon(target, *args[1:])
    return globals()[function](*args)


def main(folder, only):
    os.makedirs(folder, exist_ok=True)
    everything = jobs()
    todo = [job for job in everything if not only or job["name"] in only]
    flat = [c for job in todo for c in job["calls"]]
    with ProcessPoolExecutor(10) as pool:
        images = iter(list(pool.map(call, flat, chunksize=3)))
    entries = []
    for job in todo:
        frames = [next(images) for _ in job["calls"]]
        h, w = frames[0].shape[:2]
        if job["name"] in CLASSES or job["name"] in ("Tree", "Bush", "Flames", "Pine", "SnowPine", "Willow", "DeadTree", "Cactus", "Mushrooms", *SHEETS):
            for k, f in enumerate(frames):
                spill = max(f[0, :, 3].max(), f[:, 0, 3].max(), f[:, -1, 3].max())
                if spill > 40:
                    print("clipped:", job["name"], k, spill)
        # Block compression needs multiples of four; pad to the right and on top.
        cw, ch = -(-w // 4) * 4, -(-h // 4) * 4
        columns = min(len(frames), MAX_WIDTH // cw)
        while len(frames) > 1 and columns > 1 and columns * cw > 1.3 * -(-len(frames) // columns) * ch:
            columns -= 1
        rows = -(-len(frames) // columns)
        page = np.zeros((rows * ch, columns * cw, 4), np.uint8)
        page[..., :3] = (BOARD * 255 + 0.5).astype(np.uint8)
        for k, f in enumerate(frames):
            y, x = (k // columns) * ch + ch - h, k % columns * cw
            page[y:y + h, x:x + w] = f
        Image.fromarray(page).save(os.path.join(folder, job["name"] + ".png"), optimize=True)
        x0, y0, x1, y1 = job["box"]
        entries.append(dict(name=job["name"], width=cw, height=ch, columns=columns, count=len(frames), pixelsPerUnit=job["ppu"],
                            pivotX=-x0 * job["ppu"] / cw, pivotY=-y0 * job["ppu"] / ch, border=job["border"], tiled=job["tiled"]))
    animations = []
    for crew in CLASSES:
        first = 0
        for name in clips(crew):
            builder, _, fps, loop, hit = ANIMATIONS[name]
            count = len(builder(crew))
            animations.append(dict(sheet=crew, motion=name, first=first, count=count, framesPerSecond=fps, loop=loop, hitFrame=hit))
            first += count
    path = os.path.join(folder, "manifest.json")
    if only:  # keep the entries that were not redrawn
        with open(path) as f:
            fresh = {e["name"]: e for e in entries}
            entries = [fresh.pop(e["name"], e) for e in json.load(f)["sprites"]] + list(fresh.values())
    with open(path, "w") as f:
        json.dump(dict(sprites=entries, clips=animations), f, indent=1)
    print(len(entries), "textures,", len(flat), "drawings")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
