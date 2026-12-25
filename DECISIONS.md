# Decisions

Numbers live in `Assets/ChalkEngine/Data` and can be changed without code.

## Confirmed by the owner (2026-12-24)
- **Fuel:** logs burn directly in the furnace.
- **Eraser:** never pauses. It wakes when the train first departs.
- **Erased or 0 health:** the player is back on the train at once, with an empty inventory. The run ends only when the train is lost.
- **Networking:** Netcode for GameObjects, host-authoritative.

- **Art style:** see [STYLE.md](STYLE.md).
- **Engine:** two storeys. Below: log pile, fuel gauge with the fire. Above: speed lever. Down drops one storey.
- **Train health:** 4, shown as the 4 cowcatcher bars (replaces the 3 in the GDD). Driving into broken track costs one bar; stop short and fix it.
- **Gathering:** one tap, one resource, no holding. Tree 2 logs, bush 2 berries, rock 1 stone + 1 iron. The Miner takes everything from a rock with one swing, the Manager everything from a bush with one search. The empty node is destroyed.
- **Actions take time:** nobody can swing several times in a flash.
- **Hits (2026-12-25):** enemies take 4 hits from the Lumberjack, 3 from the Miner and the Manager, 2 arrows from the Hunter. Birds always take 1. Other animals take 2, or 1 arrow.
- **Wolves strike back (2026-12-25):** the first hit throws an enemy back and stops its attack. Then it prepares its own, and further hits hurt but do not stop it. After its attack the first hit works again.
- **Animals leave (2026-12-25):** an animal that somebody has seen is gone once it is out of everybody's picture.
- **One of each (2026-12-25):** a crew never has the same class twice, so it is 4 at most. **One job** at a time.
- **Hired hands (2026-12-25):** each sticks to their own trade, see below. Shy animals are not scared by them.
- **Fuel** is spent only while the train moves.
- **Control stays with the player:** no automatic walking or turning. Work happens on the spot, as long as the player faces the target within reach.
- **Prompts:** nothing to do, no prompt. Possible but blocked right now, greyed out with the reason.
- **Covered by the engine:** trees, rocks and bushes behind the train cannot be used.
- **Driving view:** at the lever, Manager and Lumberjack get a wider view that pans ahead.
- **Eraser pace (2026-12-24):** starts slow and builds up gently to the same top speed as before.
- **Run over:** the screen says what went wrong and how to avoid it.

## Proposed defaults, waiting for playtesting
GDD section 18 numbers in brackets.

| Rule | Current value |
|---|---|
| Fuel use [2] | Per distance. 1 log = 12 m, tank = 60 m. Fast burns 30% more. |
| Eraser speed | 0.5 at the start, rising smoothly to 2.4 once the train has travelled 800 m |
| Respawn penalty [4] | Instant, carried items lost, back with 3 health and 2 energy |
| Revive [5] | None |
| Train repair [6] | One bar at a time: 1 log + 1 iron. The run starts with 1 of 4 bars. |
| Stacks [7] | 5 per slot (gold 99) |
| Berry [8] | 1 health **and** 1 energy |
| Energy [10] | 1 per node, charged on the first tap; 1 per repair |
| Specialists [11] | Free, and swings are 1.5x faster; no tool durability |
| Train moves while crew is outside [12] | Yes |
| World drawn ahead [13] | 26 m past the engine; players cannot go farther |
| Class change mid-run [17] | No |
| Foraging | Free for everyone, so nobody gets stuck at 0 energy |
| Fire, lever, log pile | Free for everyone |
| Track repair | 1 log + 1 stone. The segment with the break always has a tree and a rock that a train stopped at the break does not cover. |
| After a crash | The lever falls back to stop, and the track must be fixed before the train can move again |
| Repairs | Hold, not tap |
| Rare drops | Tree berry and rock gold (15%, 3 pieces) still come with the last resource, as in the GDD |
| One tap empties it | Rocks for the Miner, bushes and other food plants for the Manager |
| Pace of work | 0.75 s between taps, 0.5 s for a specialist. Walking and jumping never wait. |
| How much there is | A quarter less than in Milestone 3, for resources and animals alike. The very first segment is unchanged, because it must hold enough to rebuild the cowcatcher. |
| Engineer | The Miner also repairs train and track for free |
| Log pile | Logs only, holds 10. Repairs, carts and the fire use the bag first, then the train. |
| Better repairs | 2 planks mend the track, 1 steel mends the train. Used before the raw materials if the crew has them. |
| Coal | Burns twice as long as a log. The fire takes logs first. |

### Food, combat and wildlife
| Rule | Current value |
|---|---|
| Meat [9] | Deer 2, rabbit 1, bird 1, wolf 1 |
| Raw meat | 2 health and 2 energy |
| Cooked meat | 3 health and 3 energy |
| Cooking | One piece per tap (Q) at the burning furnace. 1 energy, free for the Hunter. Stew from the kitchen cart is worth 5 health and energy. |
| Attack | Left mouse or R. Free for everyone, so nobody is defenceless. The Hunter shoots; the others strike with their tool at arm's length, the Manager with a walking cane. |
| Pace of attacks | One a second. A press up to 0.35 s early still counts. The host refuses anything faster. |
| Bow | One arrow kills any animal, two any enemy. No ammunition. Arrows rise or dip by themselves to reach the nearest animal ahead, but do not lead a moving one. |
| Shy animals | Rabbit, bird and deer run from any player on foot, faster than the crew, but ignore people on the train and hired hands. |
| Wolf | First enemy, from the fourth segment on. It crouches and growls for 0.9 s, then leaps and bites for 1 health. |
| A quick wolf | A wolf that was not hit leaps after 0.25 s instead of 0.9 s, 25% of the time. A hit in time stops that too. |
| Escaping a wolf | Hit it once and back off, jump over the leap, outrun it, or climb aboard. Wolves never board or damage the train. |
| Being hurt | A red flash and a sound, 1 s without further harm. Never takes the controls away. |
| At 0 health | The same as being erased |

### Movement
| Rule | Current value |
|---|---|
| Jump | A tap is a hop, holding the key goes up to the old full height |
| Skid | Turning round at full speed slides for up to 0.24 s with dust first. A jump cuts it short. |
| Prompts | Q is always on the left, E on the right |
| Inventory slots | Wheel, number keys or a click |

### Biomes
| Biome | Resources | Animals | Broken track |
|---|---|---|---|
| Forest (start) | Tree, rock, bush | Rabbit, birds, deer, wolf | 35% |
| Desert | Dead tree (1 log), sandstone (gold 35%), cactus fruit | Rabbit, bird, wolf | 35% |
| Swamp | Willow, rock, mushrooms | Birds, deer, wolf | 50% |
| Rocky mountains | Pine, iron vein (2 iron), coal seam, bush | Rabbit, bird, deer, wolf | 45% |
| Ice mountains | Snowy pine, frozen rock, coal seam, bush | Rabbit, deer, more wolves | 40% |

The biome changes behind every station, never to the same one twice in a row. Every segment outside stations has wood, and wherever track breaks there is wood and stone.

### Secrets [14]
| Rule | Current value |
|---|---|
| Where | At most one per stretch between stations. The first stretch always has one, later ones 80%. Only forest and rocky mountains have them so far. |
| Getting in | The Lumberjack cuts the vines of the giant tree, the Miner breaks the boulder of the cave, each with one free blow. Anybody else needs 3 blows and 1 energy for each. |
| Climbing | Hold up or down at a ladder. A step to the side or a jump lets go. |
| Giant tree | Two floors, a chest with gold, berries and logs, and the golden acorn |
| Cave | Two rooms, two spiders, chests with gold, coal and iron, and the crystal heart |
| Spider | Takes as many hits as a wolf and strikes back like one, bites for 1 health, hisses before it leaps, drops 2 gold. It stays on its floor. |
| Treasure | Belongs to the whole crew and takes no slot. Any station pays: 16 gold for the acorn, 24 for the heart. |
| The eraser | Does not wait for anybody in a tree or cave |

### Jobs
| Rule | Current value |
|---|---|
| Offers | Two different ones on every notice board. Q turns to the next note, E takes one. |
| Delivery | Materials the next land has, for the next station. Pays more than the shops. |
| Hunt | Animals of the next land. Any station pays. |
| Passenger | Rides along to the next station. Gets off if the train crashes. |
| At most | 1 job at a time, treasures not counted. The whole crew shares it. |
| Missed | A station lost to the eraser takes its job with it. A missed job costs nothing else. |

### Hired hands [16]
| Rule | Current value |
|---|---|
| Who | One at each station, never a class the crew already has. Only when playing alone, up to a crew of 4. |
| Price | 9 to 14 gold, once |
| Tab | Switches between them. The others look after themselves. |
| Everybody, on their own | Works within 15 m of the train while it stands, eats, and boards as soon as the train moves. Keeps goods in the storage cart; without one, up to 5 of a kind in the bag. Never uses the log pile on the engine for storage. |
| Lumberjack | Cuts trees, feeds a low fire, saws the logs that lie in the workshop cart. Never fights. |
| Miner | Mines rocks, mends the train and track, makes steel from the iron in the forge cart. Never feeds the fire or fights. |
| Manager | Forages, stores gold, and stops the train before broken track. Never fights. |
| Hunter | Hunts animals and enemies, cooks what lies in the kitchen cart. |
| Friends join | Hired hands leave when a run is opened for co-op. What they carried stays on the train. |

### Comfort
| Rule | Current value |
|---|---|
| Pause (Esc) | Stops the world when playing alone. In co-op it only opens the settings. |
| Settings | Volume of everything, music, effects, train and surroundings, through an audio mixer. Camera shake, repairs with one tap instead of holding. Kept on the computer. |
| Music | One quiet tune that steps back when the eraser gets close |

### Stations and carts
| Rule | Current value |
|---|---|
| Where | First at the end of the 7th segment, then every 6 to 9. No track breaks right in front of one. |
| The eraser | Does not wait at stations. How long to shop is the crew's own risk. |
| Shops | Lumber yard, quarry, food stall, smithy. All four turn up before one repeats. |
| Prices | Goods cost 100-150% of their worth, the keeper pays 45-80%. A shop does not buy what it sells, nor what a cart could make from that alone. |
| Manager | Pays a quarter less and gets a third more |
| Cart choice | Two of the four at each station, all four within two stations. One of each kind. |
| Storage cart | About 10 gold + 4 logs. Has a store of its own for anything, 20 of each. |
| Kitchen cart | About 18 gold + 2 iron. Raw meat + berry, mushroom or fruit = stew. |
| Workshop cart | About 18 gold + 2 iron. 1 log = 2 planks. |
| Forge cart | About 24 gold + 4 stone. Iron + coal, or 2 iron = steel. |
| Work on carts | 1 energy. Free: Hunter cooks, Lumberjack saws, Miner forges. E works, Q puts ingredients into the cart, up to 10 of each. Hired hands use only those. |
| Selling | Out of the selected slot only. Q sells the whole stack in that slot, E sells one. Other slots are never touched. |
| A longer train | Each cart burns 8% more fuel and brings the tail closer to the eraser |

### Co-op
| Rule | Current value |
|---|---|
| Crew size | 1 to 4, each class once. Classes that are taken cannot be picked. |
| Joining | With a short code, from anywhere, through Unity Relay. If the service cannot be reached, the run opens on the local network instead and friends join with the address shown (port 7777, UDP). |
| Late joining | At any moment. The class is picked first, then the player appears on the train. |
| Inventory | Everybody has their own. Sharing goes through the log pile, or by dropping (G) and picking up (E). |
| Loose loot | Belongs to whoever touches it first; the host decides ties |
| Guest leaves [15] | The run goes on. What they carried goes to train storage, and what does not fit lies on the ground. |
| Host leaves [15] | No host migration. Each guest plays on alone in the same run, from the same spot. |
| New run | Only the host can start it. Guests follow and everybody picks a class again. |
| Animals and hits | The host moves the animals and decides every hit and bite |
| Cheating | The host checks costs, room and stock, but trusts guests about where they stand. Fine among friends. |

## Still open
Run length [18], meta-progression [19], target platforms [20].

## Architecture
- `ChalkEngine.Core`: rules and state with no scene objects. `RunSession` holds a run. Every action is a `RunCommand`: `Check` says whether it would work, `Execute` does it.
- `ChalkEngine.Online`: the only part that knows Netcode. Solo play never creates a `NetworkManager`.
  - `CoopSession` hosts, joins and handles disconnects.
  - `Relay` gets and finds join codes. Players are signed in anonymously. The project is linked under Edit > Project Settings > Services.
  - `RunLink` (one per run) sends the host's run to the guests. A guest holds a replica `RunSession` that only the host's messages change.
  - `CrewLink` (one per player) carries position and animation from its owner, and health, energy and inventory from the host. Aboard, positions are relative to the train.
- Movement runs on the player's own machine. A guest sees and hears an action at once, and the host decides what it yields.
- Wildlife lives in `RunSession.Wildlife`. Animals keep a steady speed until they change their mind, so only decisions travel over the network. Each kind is a `CreatureDefinition`, and the biome says how often it appears.
- `ChalkEngine.Game`: input, movement, views and HUD. Reads the session, holds no rules.
- `WorldGenerator` is a pure function of seed and segment index, so host and clients build the same world.
- `ChalkEngine.Editor`: imports the art, builds data, prefabs and the scene.
- `JourneyDefinition` (`Data/Journey`) lists biomes, shops, carts and price ranges. What a station offers follows from the seed, so only bought carts travel over the network. `RunSession.Trade` holds the rules.
- `RunSession.Secrets` and `RunSession.Quests` hold the rules for hidden places, jobs and hiring. Each secret is a `SecretDefinition`: picture, floors, ladders, chests and guards, so a new one needs no code. Where they are and what boards offer follows from the seed; doors, chests and jobs travel as one number each.
- `HandBrain` plays a hired hand through the same input a person uses, so both follow the same rules.
- `WorldView` reuses nodes, pickups, arrows, animals and decoration through `Pool<T>`. Stations and secrets are rare and built anew.
- `GameAudio` plays sounds; clips, volumes and pitch variation are in `Data/SoundBank`.
- `Tools/ChalkArt`: draws every sprite (Python). See its README.
