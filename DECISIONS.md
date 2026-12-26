# Decisions

Numbers live in `Assets/ChalkEngine/Data` and can be changed without code.

## Confirmed by the owner (2026-12-24)
- **Fuel:** logs burn directly in the furnace.
- **Eraser:** never pauses. It wakes when the train first departs. The Chill mode has none.
- **Game modes (2026-12-25):** Chill, Standard and Chaos, see below.
- **Speed upgrades (2026-12-25):** 10% of the initial speed each, two at most.
- **Erased or 0 health:** the player is back on the train at once, with an empty inventory. The run ends only when the train is lost.
- **Networking:** Netcode for GameObjects, host-authoritative.

- **Art style:** see [STYLE.md](STYLE.md).
- **Engine:** two storeys. Below: log pile, fuel gauge with the fire. Above: speed lever. Down drops one storey.
- **Train health:** 4, shown as the 4 cowcatcher bars (replaces the 3 in the GDD). Driving into broken track costs one bar; stop short and fix it.
- **Gathering:** one tap, one resource, no holding. Tree 2 logs, bush 2 berries, rock 1 stone + 1 iron. The Miner takes everything from a rock with one swing, the Manager everything from a bush with one search. The empty node is destroyed.
- **Actions take time:** nobody can swing several times in a flash.
- **Hits (2026-12-25):** a wolf takes 4 hits from the Lumberjack, 3 from the Miner and the Manager, 2 arrows from the Hunter. Birds always take 1. Other animals take 2, or 1 arrow.
- **Wolves strike back (2026-12-25):** the first hit throws an enemy back and stops its attack. Then it prepares its own, and further hits hurt but do not stop it. After its attack the first hit works again.
- **Animals leave (2026-12-25):** an animal that somebody has seen is gone once it is out of everybody's picture.
- **One of each (2026-12-25):** a crew never has the same class twice, so it is 4 at most. **One job** at a time.
- **Hired hands (2026-12-25):** each sticks to their own trade, see below. Shy animals are not scared by them.
- **Storage (2026-12-25):** a cart each for logs, minerals and food. Whatever is done on the train uses the bag first, then what is stored.
- **Trading (2026-12-25):** only the Manager trades, takes and hands in jobs without spending energy.
- **Miner (2026-12-25):** mends the train and broken track twice as fast as anybody else.
- **Held keys (2026-12-25):** a held key goes on with the same work, with the usual delay in between.
- **Enemies come aboard (2026-12-25).**
- **More enemies the farther it goes (2026-12-25)**, and more kinds, each with its own attack.
- **The fire is the Lumberjack's (2026-12-25):** a hired Manager never feeds it.
- **Every land has its own weather, background life and music with a combat layer (2026-12-25).**
- **Carts before the train (2026-12-25):** when the eraser reaches a cart, the train loses that cart and what is in it. The run ends when it reaches the engine.
- **Stations usually lack something (2026-12-25):** notice board with passengers, shop, or yard with carts and faster engines. Very rarely one has all three.
- **Steel is rare in shops, and a faster engine always takes steel and planks (2026-12-25).**
- **Better weapons (2026-12-25):** a weapons cart, and one hit less for whoever used it.
- **Snakes bite for 2, crows bite and steal (2026-12-25).** What a crow took can be seen below it.
- **Gusts only in the mountains, fewer leaves (2026-12-25).**
- **The Manager tidies up (2026-12-25)** what lies on the train, after everything else, and never into carts that work on goods.
- **Tumbleweeds can be hit (2026-12-25)** for a random basic resource.
- **Prices (2026-12-25)** hang below everything for sale, for all to see.
- **No food from trees, no coal for now (2026-12-25).** The coal assets are kept but not used.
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
| Fuel use [2] | Per distance. 1 log = 15.8 m, a full tank = 79 m (10% farther again since 2026-12-25). Fast burns 30% more. |
| Eraser speed | 0.5 at the start, rising smoothly to 2.4 once the train has travelled 800 m |
| Respawn penalty [4] | Instant, carried items lost, back with 3 health and 2 energy |
| Revive [5] | None |
| Train repair [6] | 2 iron for one bar, or 1 steel for two. Steel is saved for when two bars are missing, unless there is no iron. The run starts with 1 of 4 bars. |
| Stacks [7] | 5 per slot. Stone and iron 10, stew 3, gold without limit. Two stacks become one whenever that frees a slot; the one that was just used stays where it is. |
| Berry [8] | 1 health **and** 1 energy |
| Energy [10] | 1 per node, charged on the first tap; 1 per repair |
| Specialists [11] | Free, and swings are 1.5x faster; no tool durability |
| Train moves while crew is outside [12] | Yes |
| World drawn ahead [13] | 26 m past the engine; players cannot go farther |
| Class change mid-run [17] | No |
| Foraging | Free for everyone, so nobody gets stuck at 0 energy |
| Fire, lever, log pile | Free for everyone |
| Reach of the fire | About 1.5 to 4 m from the rear of the engine |
| Track repair | 2 iron + 3 stone, or 2 planks. With the front of the train within 6 m of the break (`trackRepairReach` in `Data/GameBalance`), its stores count, after the bag. From farther away it has to be carried. The segment with the break always has a tree and three rocks that a train stopped at the break does not cover. |
| First area | 4 rocks for two bars of the cowcatcher, 3 trees and a bush |
| In the way | Only the engine hides trees, rocks, bushes, doors and stands. Everything beside a cart can be used, and goes before the cart for whoever stands on the ground. Something dropped goes before a tree or bush next to it. |
| Broken track ahead | A marker with the distance at the right edge, for every break within 26 m; above the gap once it is on screen. The text comes only for the first break of a run. |
| After a crash | The lever falls back to stop, and the track must be fixed before the train can move again |
| Repairs | Hold, not tap |
| Rare drops | Gold in rocks (15%, 3 pieces) comes with the last resource |
| One tap empties it | Rocks for the Miner, bushes and other food plants for the Manager |
| Pace of work | 0.75 s between taps, 0.5 s for a specialist. Walking and jumping never wait. |
| How much there is | Rocks, bushes and animals: 15% less than before 2026-12-25 (`abundance` in `Data/Journey`). Trees are unchanged, and so are the first segment and the stone that broken track needs. |
| Engineer | The Miner repairs train and track for free, in 0.75 s instead of 1.5 s |
| Held keys | E, Q, F and the attack repeat. With a tool in hand a held E also goes on to the next tree or rock in reach. Jobs, hiring and carts always need a new press. |
| Log pile | Logs only, holds 10. Repairs, carts and the fire use the bag first, then the train. |
| Better repairs | 2 planks mend the track, 1 steel mends the train. Used before the raw materials if the crew has them. |

### Game modes
Chosen on the class screen (click or M), by the host in co-op. The choice stays for the next runs until the game is closed. A new mode is a new `GameModeDefinition`, listed in `ProjectBuilder`.

| Mode | What is different |
|---|---|
| Chill | No eraser. The world is still forgotten 46 m behind the last of the crew. |
| Standard | Nothing |
| Chaos | Twice as many enemies along the track, 15% fewer trees, rocks, bushes and shy animals, and every bite hurts twice as much. There is always a tree in a segment and what broken track needs. Guards of a secret are as many as ever, and station prices stay. |

### Food, combat and wildlife
| Rule | Current value |
|---|---|
| Meat [9] | Deer 2, rabbit 1, bird 1, wolf 1 |
| Raw meat | 2 health and 2 energy |
| Cooked meat | 3 health and 3 energy |
| Cooking | One piece per tap (Q) at the burning furnace. 1 energy, free for the Hunter. Stew from the kitchen cart is worth 5 health and energy. |
| Attack | Left mouse or R. Free for everyone, so nobody is defenceless. The Hunter shoots; the others strike with their tool at arm's length, the Manager with a walking cane. |
| Pace of attacks | One a second. A press up to 0.35 s early still counts. The host refuses anything faster. |
| Bow | One arrow kills any animal, at most two any enemy. No ammunition. The Hunter turns to the cursor and shoots at its angle; gravity bends the way of the arrow, so aim higher for what is far away. With a gamepad there is no cursor, and arrows rise or dip by themselves to reach the nearest animal ahead. |
| Shy animals | Rabbit, bird and deer run from any player on foot, faster than the crew, but ignore people on the train and hired hands. |
| Wolf | First enemy, from the fourth segment on. It crouches and growls for 0.9 s, then leaps and bites for 1 health. |
| A quick wolf | A wolf that was not hit leaps after 0.25 s instead of 0.9 s, 25% of the time. A hit in time stops that too. |
| Escaping a wolf | Hit it once and back off, jump over the leap, or outrun it |
| Enemies aboard | They jump on to the train after the crew, one floor at a time, and down again. The jump does not bite, and they wait half a second after it. They ride along, never damage the train, and what they drop goes to whoever is closest. Guards of a secret stay there. |
| Crow | Forest from the sixth segment on, swamp, ice. Up to 3 together. Shouts for 0.7 s, then swoops at the spot where its prey stood. Bites for 1, takes one piece of gold, or of the last slot, and flees with it hanging from its feet. One hit, and it drops the loot. |
| Eagle | Desert, both mountains. Hangs above its prey for 1.1 s with a red shadow on the ground, then drops for 2 health. Sits winded for 2.2 s afterwards. Three quarters of the hits of a wolf. |
| Snake | Everywhere but the ice. Rattles for 0.6 s, strikes 1.7 m far for 2 health and 1 energy. Never follows and never comes aboard. Half the hits of a wolf. |
| Tumbleweed | Desert. Lies still until somebody comes within 13 m, then rolls towards the train at 2 to 3 m/s. One hit: a log, stone, iron or berries. It harms nobody, and hired hands leave it alone. |
| Better weapon | One hit less for every enemy and animal, at least one. Stays with the crew member for the run, also after losing everything. All numbers are in [GDD.md](GDD.md), section 10. |
| A roof | Whoever stands on the lower floor of the engine is safe from crows and eagles |
| More with distance | From the seventh segment on 3.5% more enemies with each, up to 2.5 times (`calmSegments`, `enemyGrowth`, `mostEnemies` in `Data/Journey`). Shy animals stay the same. |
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
| Forest (start) | Tree, rock, bush | Rabbit, birds, deer, wolf, snake, crows | 35% |
| Desert | Dead tree (1 log), sandstone (gold 35%), cactus fruit | Rabbit, bird, wolf, snakes, eagle | 35% |
| Swamp | Willow, rock, mushrooms | Birds, deer, wolf, snake, crows | 50% |
| Rocky mountains | Pine, iron vein (2 iron), rock, bush | Rabbit, bird, deer, wolf, eagle, snake | 45% |
| Ice mountains | Snowy pine, frozen rock, rock, bush | Rabbit, deer, more wolves, eagle, crows | 40% |

The biome changes behind every station, never to the same one twice in a row. Every segment outside stations has wood, and wherever track breaks there is wood and enough stone and iron to mend it.

### Secrets [14]
| Rule | Current value |
|---|---|
| Where | At most one per stretch between stations. The first stretch always has one, later ones 80%. Only forest and rocky mountains have them so far. |
| Variety | Three kinds of giant tree in the forest, three kinds of cave in the mountains. All three turn up, in any order, before one comes back. |
| Getting in | The Lumberjack cuts the vines of a tree, the Miner breaks the boulder of a cave, each with one free blow. Anybody else needs 3 blows and 1 energy for each. |
| Vines | Hide the whole first ladder, so that nobody takes it for a way in from the roof of the train |
| From the train | Jumping off a passing train never lands inside a tree. Only the ladder leads in. |
| Climbing | Hold up or down at a ladder. A step to the side or a jump lets go. |
| Giant tree | Two floors, a chest with gold, berries and logs, and the golden acorn (16 gold) |
| Tree house | A hut on a branch, chests with gold, planks and berries, and the golden egg in a nest on the roof (16 gold) |
| Twin trees | Two trees with a bridge, chests with gold, logs and berries, and a drop of amber (18 gold) |
| Cave | Two rooms, two spiders, chests with gold, stone and iron, and the crystal heart (24 gold) |
| Old mine | A gallery with a shaft at either end, two spiders, chests with gold, stone and iron, and the giant nugget (24 gold) |
| Grotto | Three rooms one below the other, three spiders, chests with gold, stone and iron, and the golden fossil (28 gold) |
| Spider | Takes as many hits as a wolf and strikes back like one, bites for 1 health, hisses before it leaps, drops 2 gold. It stays on its floor. |
| Treasure | Lies in the open, not in a chest. In front of a giant tree the view goes up as far as the treasure. Belongs to the whole crew and takes no slot. Any station pays for it. |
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
| Everybody, on their own | Works within 15 m of the train whenever it stands: stopped, out of fuel or held by broken track. While it rolls at the first notch, they run ahead for what is in front of the engine and never for what lies behind; at full speed only the Miner and the Lumberjack do, for broken track and for what is running out. Eats. Goods go into the storage cart for them. If there is none or it is full, they go on a pile on top of the engine, and into the cart once there is room. Miner and Lumberjack keep only two pieces of food on them, so that a bag full of food never stops their work. Logs always go on the log pile in the engine first, and into the log cart once that is full. Backs away from an enemy on the train. |
| Goods on the floor | Ride along with the train, and the same goods make one pile. They have to be picked up before they can be used. |
| Lumberjack | Cuts trees, up to 6 logs a trip or 3 while there are fewer than 6 aboard, and puts them on the log pile in the engine before doing anything else. Aboard, feeds the fire from three quarters down until it is four fifths full. Outside, comes back when the fire is below a quarter. Below a quarter even the logs in the workshop cart burn. With fewer than 6 logs aboard, wood comes before anything else, up to 26 m ahead and also at full speed. Then saws the logs that lie in the workshop cart. Never fights. |
| Miner | Broken track comes first, up to 26 m ahead and at any speed, then the train, also on the way, and what is missing for either is mined next, enough for two broken tracks. Always carries the iron and stone for one. Only then come other rocks and the forge. Fetches what a repair takes from the piles and the stores, makes steel from the iron in the forge cart. Never feeds the fire or fights. |
| Manager | Keeps the train moving. Slows down once for each broken track in sight, so that the Miner can mend it before the train is there, and for a damaged train if the Miner has what it takes. Stops before broken track that is not mended, goes on as soon as it is mended, whoever is still outside, and goes full speed while the eraser is within 12 m until it is 24 m away. If the player stops the train, it goes on after 15 s with the player aboard, 30 s with the player outside and 45 s with the player at a station. Never feeds the fire. Forages while the train stands, stores gold. After all that, picks up whatever lies on the train and stores it where it belongs, but not in kitchen, workshop or forge. Never fights. |
| Danger | An enemy does not keep Miner, Lumberjack or Manager with more than 2 health from saving the train. |
| Hunter | Walks up to animals and enemies along the train and shoots them before anything else, then cooks what lies in the kitchen cart and forages. |
| Friends join | Hired hands leave when a run is opened for co-op. What they carried stays on the train. |

### Comfort
| Rule | Current value |
|---|---|
| Pause (Esc) | Stops the world when playing alone. In co-op it only opens the settings. |
| Settings | Volume of everything, music, effects, train and surroundings, through an audio mixer. Camera shake, repairs with one tap instead of holding. Kept on the computer. |
| Music | One tune for every land, cross-fading over 4 s. Its combat layer joins on the same beat while an enemy within 13 m is on the attack, and leaves 3.5 s later. All of it steps back when the eraser gets close. |

### Stations and carts
| Rule | Current value |
|---|---|
| Where | First at the end of the 7th segment, then every 6 to 9. No track breaks right in front of one. |
| The eraser | Does not wait at stations. How long to shop is the crew's own risk. |
| Parts | One of board, shop and yard is missing, never the same twice in a row. 8% of the stations have all of them (`completeStation` in `Data/Journey`). Hired hands are at every station. |
| Shops | Lumber yard, quarry, food stall, smithy. All four turn up before one repeats. |
| Steel | One in four of the shops that deal in it has some (`rareGoodChance`) |
| Logs | For sale at every shop, 2 to 4 gold |
| Prices | Other goods cost 100-150% of their worth. Every shop takes anything for 2 gold, or for 1 if it sells the same. A shop that sells what something is made of counts as selling it, so planks bring 1: bought logs sawn into planks would make gold out of nothing. |
| Manager | Gets a third more for jobs. Buys, hires and sells at the same prices as anybody else. |
| Cart choice | Two of the seven at each yard, or one and a faster engine. All seven within five yards. One of each kind. |
| Faster engine | At one of every two yards, in place of the second cart. About 20 gold + 2 steel + 4 planks. 10% of the initial speed, twice at most; after that the cart stands there instead. |
| Energy | 1 for each purchase, sale, cart, and job taken or handed in. A whole stack sold is one sale. Hiring is free, and so is everything for the Manager. |
| Log cart | About 8 gold + 3 logs. Logs and planks, 20 of each. |
| Mineral cart | About 8 gold + 2 logs + 2 stone. Stone, iron and steel, 20 of each, and any amount of gold. |
| Food cart | About 8 gold + 3 logs. Everything to eat, 20 of each. |
| Goods in a cart | Are drawn in it, and shown with their number above it to whoever stands there. A click or Q takes one, E stores all of the selected slot. |
| Kitchen cart | About 18 gold + 2 iron. Raw meat + berry, mushroom or fruit = stew. |
| Workshop cart | About 18 gold + 2 iron. 1 log = 2 planks, which stay in the cart (up to 10) and can be used from there. The logs that wait to be sawn lie in it for all to see. |
| Forge cart | About 24 gold + 4 stone. 2 iron = steel. |
| Weapons cart | About 20 gold + 4 planks. E at the grindstone: 2 steel + 2 planks make the weapon of that crew member better, once. |
| Work on carts | 1 energy. Free: Hunter cooks, Lumberjack saws, Miner forges. E works, Q puts ingredients into the cart, up to 10 of each. Hired hands use only those. |
| Selling | Out of the selected slot only. Q sells the whole stack in that slot, E sells one. Other slots are never touched. |
| A longer train | Each cart burns 8% more fuel and brings the tail closer to the eraser |

### Places along the line
| Rule | Current value |
|---|---|
| Where | One or two per stretch between stations, never next to a secret, a station or broken track; in the first stretch from the fourth segment on. All kinds turn up before one repeats. |
| Weak bridge | 9 m long. Crossing it faster than the first notch, with any part of the train, costs a bar once. 3 planks brace it. A banner says how far it is. |
| Abandoned cart | A kitchen, workshop, forge or weapons cart. 5 planks + 3 iron hang it on the train, wherever the train is, unless the crew has one or the eraser is too close. Or it is taken apart (Q): 2 planks + 2 iron. |
| Barricade | 4 planks, only once the whole train is through. Stops the eraser for 20 s, once. Not in Chill. |
| Work | Held like a repair, 1 energy, free and twice as fast for the Miner |
| Hired hands | The Manager crosses weak bridges slowly and goes back to the old speed. The Miner braces a bridge if there are planks. The other places are left to the player. |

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
- `RebuildReminder` offers to rebuild prefabs, data and scene when the code that builds them has changed, after compiling and before Play.
- `RunSession.Raiders` holds the attacks from above and out of hiding. What an enemy does is its `AttackStyle`; numbers and advice are in its `CreatureDefinition`.
- `RunSession.Places` holds the rules for bridges, abandoned carts and barricades. Each is a `PlaceDefinition`; where they are follows from the seed, and what happened to them travels as one number each.
- `Atmosphere` draws weather, gusts and whatever passes by, from the `weather` and `passers` of a biome. It is only for show and never travels over the network.
- `HandBrain` plays a hired hand through the same input a person uses, so both follow the same rules.
- `WorldView` reuses nodes, pickups, arrows, animals and decoration through `Pool<T>`. Stations and secrets are rare and built anew.
- `GameAudio` plays sounds; clips, volumes and pitch variation are in `Data/SoundBank`.
- `Tools/ChalkArt`: draws every sprite (Python). See its README.
- `Tools/ChalkMusic`: composes the music and the voices of crow, eagle and snake (Python). Both layers of a tune must keep the same length.
