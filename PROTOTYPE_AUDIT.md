# Prototype audit

Source: `C:\ChalkEngineOnline` (Unity 2022.3 manifest, Netcode for GameObjects 1.7.1). Read-only reference; it was not modified.

The project is Unity's **Galactic Kittens** sample with the train game added on top. Boss, enemy, meteor, ship and lobby code belongs to the sample.

## How it works
| Area | Prototype behaviour |
|---|---|
| Movement | A/D run at 5.15, W jump at 6.5, gravity 1, S slams down. No air control limits. |
| Interaction | Trigger overlap picks the nearest target. E = use / take / faster, Q = put back / slower. |
| Classes | Keys 1-4 switch class mid-run. A class **cannot** do other classes' work at all. |
| Resources | One item per slot, no stacks. Class also restricts which items can be picked up. |
| Train | Physics wheels with motors. Lever with 3 positions (0 / 450 / 900). Furnace burns logs from a 10-log stack. |
| Fuel | Burn rate scales with train speed, so it is effectively per distance. |
| Eraser | Starts on first departure and never stops. Steps forward while sweeping up and down; speeds up as the train travels. |
| Death | Touching the eraser reloads the scene. |
| Storage | One chest per resource; HUD counts the chest contents. |
| Camera | Follows the player and zooms out at the lever. |

## Kept
Run speed, E/Q lever, logs-to-furnace, fuel per distance, eraser grace period and constant pressure, lever zoom-out, nearest-target prompts, shared storage. The hand-drawn hats, tools and icons were used in the first slice and have since been redrawn in the final style.

## Left behind
- `PlayerShipMovement` (1,666 lines): input, class rules, UI and networking in one class, with five near-identical `Resolve*` methods.
- Singletons for train, fire, logs, eraser and inventory; these block more than one player inventory.
- Wheel-motor train physics: speed depends on friction and would be hard to synchronise.
- Coloured train, bush, rock and tree art, which conflicts with the chalk style. Its origin and licence are also unclear.
- The animation pack characters (multi-coloured rig, licence not included in the project).

## Conflicts with the GDD
| Topic | Prototype | GDD | Built |
|---|---|---|---|
| Off-class work | Impossible | Costs energy | GDD |
| Class switching mid-run | Keys 1-4 | Open question | Off; 1-6 select inventory slots |
| Stacks | None | Suggested | Stacks of 5 |
| Pickup | Press E | Not specified | Automatic for loot, E for items a player dropped |
| Death | Restart | Open question | Respawn at the train (owner decision) |
