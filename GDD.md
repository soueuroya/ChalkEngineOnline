# Chalk Engine
## Game Design Document
**Version:** 1.1 (concept 0.1 brought up to date with the game as built, 2026-12-25)

This document says what the game is and where it is going. Exact numbers and the reasons behind them are in [DECISIONS.md](DECISIONS.md), the look in [STYLE.md](STYLE.md), progress in [TASKS.md](TASKS.md). Where they disagree on a number, the data in `Assets/ChalkEngine/Data` is right. The first concept is in the git history of this file.

---

# 1. Overview

**Genre:** 2D side-scrolling co-op survival, resource management and endless runner
**Players:** 1 to 4, online, or alone with a hired crew
**Engine:** Unity 6 (URP 2D). Netcode for GameObjects, one player hosts, friends join with a code
**Tone:** casual, playful, tense but readable
**Look:** white chalk line art on a blackboard, colour only where it means something

### High concept
A crew of chalk figures travels on a small train across a blackboard that is being erased behind them. The train is their moving home. They gather, feed the fire, mend train and track, fight off whatever wants a bite, trade at stations and look into secret places, and never have quite enough time for all of it.

### Fantasy
"Work together as a crew of chalk-drawn specialists, keep your little train alive, and discover what lies farther down the blackboard before the eraser catches you."

---

# 2. Pillars

1. **Teamwork:** every class is best at something. Anybody can help out, at the price of energy.
2. **The train is home:** it carries crew, goods, workshops and progress.
3. **Constant pressure forward:** fuel, repairs, secrets, jobs and loot compete for the same seconds.
4. **Readable chalk world:** simple silhouettes, clear prompts, every danger announces itself.
5. **Easy to understand, interesting to master:** few resources, clear rules, real choices.
6. **Any crew size works:** alone, with hired hands, or with up to three friends.

A new feature has to serve at least one pillar and hurt none.

---

# 3. The loop

**Every minute:** gather wood, stone, iron and food → feed the fire → drive → mend broken track → keep enemies off.
**Every five minutes:** reach a station → sell, buy, hire, take a job → choose a cart or a faster engine → a new land.
**Every run:** a longer train and a fuller crew against a faster eraser and more enemies, until the train is lost. The eraser takes the carts one by one before it gets the engine.

Everything optional costs fuel, energy, health or distance from the eraser.

---

# 4. A run

## 4.1 The start
The train stands still with 1 of 4 bars on its cowcatcher and no fuel. Right next to it are four rocks (enough for two bars), three trees and a bush. The eraser sleeps until the train leaves.

## 4.2 The train
- 4 bars of health. Driving into broken track costs one. At 0 the run is over.
- The fire burns logs. Fuel is spent per distance, only while the train moves. One log lasts about 16 m, a full tank 79 m. Every cart makes it hungrier.
- The lever has stop, slow and fast. Fast burns 30% more for each metre.
- Two storeys: log pile, fire and gauge below, lever above.

## 4.3 The crew
- 5 health and 5 energy each, 6 slots to carry things.
- Work outside one's trade costs energy. Food gives health and energy back.
- At 0 health, or when erased: back on the train at once with empty pockets.

## 4.4 The eraser
Starts slow and reaches its top speed after 800 m. It never waits, not even at stations. When it reaches the last cart, that cart is gone with all that was in it. Once it reaches the engine, the run is over. A boarded-up barricade stops it for 20 seconds.

## 4.5 Modes
| Mode | What it is for |
|---|---|
| Chill | No eraser. Look around, learn, play with children. |
| Standard | The game as described here. |
| Chaos | Twice the enemies and twice the bite, 15% less to find. |

---

# 5. Classes

| Class | Free of energy | Better at | Fights with |
|---|---|---|---|
| **Manager** | Trading, jobs | A third more for jobs, picks a bush clean in one go | Walking cane, 3 hits |
| **Lumberjack** | Cutting, sawing | Cutting trees and vines, wide view at the lever | Axe, 4 hits |
| **Miner** | Mining, repairs, forging | A rock in one blow, repairs twice as fast, breaks boulders | Pickaxe, 3 hits |
| **Hunter** | Hunting, cooking | Bow that follows the cursor, better meals | Bow, 2 arrows |

One of each in a crew. Hits are for a wolf; other enemies take fewer.

### Hired hands
Playing alone, one class can be hired at each station, and Tab switches between the crew. Hands play by the same rules as people and each sticks to their trade:
- **Manager** drives: slows down for broken track and weak bridges, stops before it, hurries when the eraser is near, stores gold, forages while the train stands. With nothing better to do, tidies up what lies on the train. Never touches the fire.
- **Lumberjack** cuts trees, fills the log pile, feeds the fire, saws.
- **Miner** mends track first, then the train, then mines and forges.
- **Hunter** shoots enemies and animals first, then cooks and forages.

Only the Hunter fights. The others dodge.

---

# 6. Resources and work

| Resource | From | For |
|---|---|---|
| Log | Trees, tumbleweeds | Fuel, planks, carts |
| Stone | Rocks | Track, carts |
| Iron | Rocks, iron veins | Train, track, steel, abandoned carts |
| Plank | Workshop cart (1 log = 2) | Track (2 instead of 2 iron and 3 stone), bridges, abandoned carts, barricades, faster engine, weapons |
| Steel | Forge cart (2 iron), rarely in a shop | Train (two bars instead of one), faster engine, weapons |
| Food | Bushes, cactus, mushrooms, animals | Health and energy |
| Gold | Rare in rocks, selling, jobs, secrets | Stations |

Goods stack. Work uses the bag first, then what is stored on the train. What lies on the floor has to be picked up first.

---

# 7. Carts

| Cart | What it does |
|---|---|
| Log, mineral, food | Storage, 20 of each kind |
| Kitchen | Raw meat and something green become stew |
| Workshop | Logs become planks |
| Forge | Iron becomes steel |
| Weapons | Makes the weapon of one player better for the rest of the run (2 steel + 2 planks each): everything takes one hit less |

A station with a yard offers two, or one and a **faster engine** (10%, twice at most, always for steel and planks). A longer train burns more and brings its tail closer to the eraser.

---

# 8. The world

Drawn ahead in segments of 24 m from a seed, the same for everybody in the crew. A new land begins behind every station, about every 6 to 9 segments.

| Land | To find | Enemies | In the air | Passing by | Music |
|---|---|---|---|---|---|
| **Forest** | Trees, rocks, berries | Wolf, later snake and crows | A few falling leaves | Swifts, butterflies | The first tune, D major |
| **Desert** | Dead trees, sandstone with gold, cactus fruit | Wolf, snakes, eagle | Blowing sand, dust | Dust devils, vultures; tumbleweeds that can be hit for a log, stone, iron or fruit | Oud, flute and frame drum |
| **Swamp** | Willows, rocks, mushrooms | Wolf, snake, flocks of crows | Drizzle, mist, fireflies | Dragonflies, bats | Marimba, wood and frogs |
| **Rocky mountains** | Pines, iron veins, rocks, berries | Wolf, eagle, snake | Rock dust, low clouds | Swifts, a hot-air balloon | Picked strings and a whistle |
| **Ice mountains** | Snowy pines, frozen rocks, berries | More wolves, eagle, crows | Falling snow | Geese in formation, northern lights | Bells and cold air |

Gusts of wind belong to the two mountain lands and take snow and dust along. Now and then somebody's paper plane sails by.

**Fair play:** every segment has wood, and wherever track breaks there is what it takes to mend it.

## Secrets
At most one between two stations, in the forest and the rocky mountains. The Lumberjack cuts the vines of a giant tree, the Miner breaks the boulder of a cave; others need longer. Three kinds of each, all with chests and one treasure that lies in the open. Any notice board pays for a treasure.

## Places along the line
One or two in every land, always with a choice to make.

| Place | The choice |
|---|---|
| **Weak bridge** | Brace it with 3 planks and cross at full speed, or go slow until the last cart is across while the eraser catches up. Too fast costs one bar. |
| **Abandoned cart** | Repair it for 5 planks and 3 iron and hang it on, or take it apart for 2 planks and 2 iron. |
| **Barricade** | A gate that can be boarded up with 4 planks, but only once the whole train is through. Somebody stays behind to do it, and the eraser stands still for 20 seconds. Not in Chill. |

---

# 9. Stations

A station has three parts: **notice board** with passengers, **shop**, and **yard** with carts and faster engines. Usually one of them is missing, never the same one twice in a row. Only about one station in twelve has all three. The sign ahead of it says what is missing.

- **Shop:** lumber yard, quarry, food stall or smithy. All sell logs. They pay 2 for anything, 1 for what they sell themselves.
- **Notice board:** two jobs, one at a time. Deliver, hunt or take a passenger along.
- **Hiring**, when playing alone.
- **Carts and faster engine.**

Prices hang under the goods. Buying and selling costs energy, except for the Manager.

---

# 10. Enemies

Every enemy asks for a different answer, and announces its attack by look and sound. The first of each kind comes with a line of advice.

| Enemy | Attack | Answer | Hits (Lumberjack / Miner, Manager / Hunter) |
|---|---|---|---|
| **Wolf** | Hunts on foot, crouches, leaps. Jumps aboard. | Hit it as it crouches, jump over it, or run | 4 / 3 / 2 |
| **Crow** | Comes in flocks, shouts, swoops at where you stand. Bites, takes one thing out of your pockets and flees with it hanging from its feet. | Step aside, stay under a roof, or hit it. It drops the loot. | 1 / 1 / 1 |
| **Snake** | Lies in wait, rattles, strikes for 2 health. Venom costs energy too. | Step back or jump. It never follows. | 2 / 2 / 1 |
| **Eagle** | Hangs above you with a red shadow, then drops. 2 health. | Get out of the shadow, hit it while it is winded. A roof keeps it off. | 3 / 2 / 2 |
| **Spider** | Guards caves, hisses, leaps | Like the wolf | 4 / 3 / 2 |

**The farther, the more:** the first segments are safe. From the seventh on there are 3.5% more enemies with each segment, up to two and a half times as many after a little over a kilometre. Shy animals stay as common as they were.

### Health and damage
Everybody in the crew has 5 health. *Hits × damage of each hit*, with the plain weapon → with the better one. Damage depends on who hits what: it is the health divided by the hits it should take, rounded up. In Chaos bites count twice.

| Enemy or animal | Health | Its bite | Lumberjack: axe | Manager: cane | Miner: pick | Hunter: bow |
|---|---|---|---|---|---|---|
| Wolf | 12 | 1 | 4 × 3 → **3 × 4** | 3 × 4 → **2 × 6** | 3 × 4 → **2 × 6** | 2 × 6 → **1 × 12** |
| Spider | 12 | 1 | 4 × 3 → **3 × 4** | 3 × 4 → **2 × 6** | 3 × 4 → **2 × 6** | 2 × 6 → **1 × 12** |
| Eagle | 12 | 2 | 3 × 4 → **2 × 6** | 2 × 6 → **1 × 12** | 2 × 6 → **1 × 12** | 2 × 6 → **1 × 12** |
| Snake | 12 | 2, and 1 energy | 2 × 6 → **1 × 12** | 2 × 6 → **1 × 12** | 2 × 6 → **1 × 12** | 1 × 12 |
| Crow | 1 | 1, and takes 1 thing | 1 × 1 | 1 × 1 | 1 × 1 | 1 × 1 |
| Deer | 2 | - | 2 × 1 → **1 × 2** | 2 × 1 → **1 × 2** | 2 × 1 → **1 × 2** | 1 × 2 |
| Rabbit | 2 | - | 2 × 1 → **1 × 2** | 2 × 1 → **1 × 2** | 2 × 1 → **1 × 2** | 1 × 2 |
| Bird, tumbleweed | 1 | - | 1 × 1 | 1 × 1 | 1 × 1 | 1 × 1 |

Enemies never damage the train. Combat stays light: one button, one blow a second, no ammunition.

---

# 11. Look and sound

- Look: [STYLE.md](STYLE.md). All art is drawn by `Tools/ChalkArt`.
- Background life stays behind the track, dim and slow, so that it is never taken for something to react to. Enemies are bright and make a sound.
- **Music:** every land has a calm layer and a combat layer on the same beat. The combat layer fades in while an enemy near the player is on the attack, and out a few seconds later. Lands cross-fade at the border. The tune steps back when the eraser gets close. All of it is composed by `Tools/ChalkMusic`, except the first forest tune.

---

# 12. Interface

- **Top:** cowcatcher bars, fuel, goods aboard, distance, eraser.
- **Bottom:** portrait, energy, health, six slots.
- **In the world:** a prompt over what can be done. Nothing to do, no prompt; not possible right now, grey with the reason.
- **Edge of the screen:** a marker with the distance for broken track ahead.
- **End of a run:** what went wrong and how to avoid it.

---

# 13. Co-op

The host's computer runs the run; guests see their own actions at once and the host decides what comes of them. Friends join at any moment with a code. If a guest leaves, their goods stay. If the host leaves, everybody plays on alone from the same spot.

---

# 14. Next steps

The systems of the first concept are all in the game. What is missing is proof that people enjoy it, and a reason to come back. **This order is a proposal; the owner decides.**

### Step 1: Play it (now)
Balance has been checked by bots only.
- Five to ten runs with real people, alone and in pairs, in Standard and in Chill.
- For each run note: distance, what ended it, what was never used, what was not understood.
- A small log file per run (distance, cause, time per station, deaths by enemy) would make this comparable.
- Co-op between two computers in two homes.
- Listen to the music and the new sounds, and set the volumes by ear.

**Done when** a new player reaches the first station without help, and the usual run length is known.

### Step 2: Give a run a shape
- **Milestones:** something happens at 500, 1000 and 2000 m, for example a great bridge, a night or a storm.
- **More track hazards** next to weak bridges: falling rocks in the mountains, ice, flooded track in the swamp.
- **One large enemy per land** at the end of a stretch, one that the whole crew has to answer.
- **Secrets for desert, swamp and ice**, so that Manager and Hunter get a door of their own too.

### Step 3: A reason to come back
- Best distance and a short table of runs.
- A few things to unlock: hats, train colours, modes, a different starting cart. Nothing that makes the eraser easier.
- A daily seed, the same run for everybody.

### Step 4: Ready for strangers
- A first run that teaches itself, step by step.
- Keys that can be changed, gamepad all the way through, text size, colour-blind check.
- Title screen, credits, icon, a build for the chosen store.
- Languages.

### Not now
Host migration, dedicated servers, equipment and skill trees, a story. Each would cost more than it adds to the loop.

---

# 15. Questions for the owner

1. **How long should a good run be?** Proposal: 20 to 30 minutes, which sets the pace of eraser and enemies.
2. **Does anything carry over between runs?** Proposal: looks and modes, never strength.
3. **Where will it be sold or shared?** Proposal: PC first, then decide on consoles.
4. **Should hired hands enter secrets?** Now they do not.
5. **Coal** is kept in the project but unused. Bring it back as a late fuel, or remove it?
6. **Crows bite and take one thing.** Annoying in the right way, or too much?
7. **Should hired hands improve their weapon by themselves?** Now the player switches to them (Tab) and does it, so that steel and planks go where the player wants.

---

# 16. Working on it

1. Read this file and DECISIONS.md first. Do not replace a confirmed rule without asking.
2. Rules live in `ChalkEngine.Core` without scene objects; new content is data wherever possible.
3. The world stays a pure function of the seed, or co-op breaks.
4. Every rule gets a test. All tests have to pass before a round is finished.
5. After each round update DECISIONS.md and TASKS.md, and this file if the design changed.
