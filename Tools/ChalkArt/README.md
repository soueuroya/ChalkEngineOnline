# Chalk art renderer

Draws every sprite in `Assets/ChalkEngine/Art/Sprites`. Needs Python 3 with `numpy scipy pillow`.

    python export.py ../../Assets/ChalkEngine/Art/Sprites              everything, about three minutes
    python export.py ../../Assets/ChalkEngine/Art/Sprites Tree Miner   just these

Then run `Chalk Engine > Rebuild Prefabs and Scene` in Unity if sizes or frame counts changed.

| File | Contents |
|---|---|
| `chalk.py` | Strokes, fills, shading, body outlines |
| `character.py` | Crew poses, hats, tools and animation timing |
| `props.py` | Nodes, engine, track, icons |
| `backdrops.py` | Clouds and the three layers behind every biome |
| `scenery.py` | Biome nodes, station, carts, trade goods |
| `secrets_art.py` | Giant trees, caves, their doors, chest, treasures and spider |
| `creatures.py` | Deer, rabbit, bird and wolf, and their animation timing |
| `foes.py` | Crow, eagle and snake |
| `atmosphere.py` | Weather, mist, wind and whatever passes by in the background |
| `export.py` | Sheets and `manifest.json` (sizes, pivots, timing) |
| `review.py` | Contact sheets; `python character.py` writes one per motion to `out/` |

A new pose is a few numbers: positions of hip, hands and feet, plus lean and tool angle.
