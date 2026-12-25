# Chalk Engine
## Game Design Document & Implementation Brief
**Version:** 0.1 — concept consolidation  
**Purpose:** Give a human developer or Claude Code a clear, source-of-truth design brief for rebuilding the game in a fresh Unity project.

---

# 1. Project Overview

**Working title:** Chalk Engine  
**Genre:** 2D side-scrolling online co-op survival / resource-management / endless-runner adventure  
**Players:** 1–4 online co-op players  
**Platform / engine:** Unity; target platform and networking solution are to be confirmed  
**Tone:** Casual, playful, tense-but-readable survival adventure  
**Visual identity:** A world drawn on a blackboard. Most art is white chalk linework; a small number of important objects, resources, UI elements, and hazards may use accent colors.

### High concept
Players are stick-figure chalk characters travelling aboard a small train across a blackboard that is being erased behind them. The train is their moving base. They must gather resources, fuel and repair the train, survive threats, explore occasional secret areas, complete station quests, and upgrade their train while keeping ahead of the giant eraser.

The world is continuously drawn ahead as the train advances. The erased / unfinished world behind the train becomes unsafe, so players must stay near the train and keep moving. If the eraser catches the train or erases a player, the run ends.

### Core player fantasy
“Work together as a crew of chalk-drawn specialists, keep your little train alive, and discover what lies farther down the blackboard before the eraser catches you.”

---

# 2. Design Pillars

1. **Co-op teamwork:** Each class has a useful specialty. Players can help outside their specialty, but doing so costs energy.
2. **The train is home:** It carries the crew, resources, crafting stations, upgrades, and progression.
3. **Constant forward pressure:** Fuel, repairs, exploration, quests, and loot compete with the time available before the eraser catches up.
4. **Readable chalk world:** Simple silhouettes, chalk outlines, limited visual noise, clear interactive objects.
5. **Easy to understand, interesting to master:** A small number of resources and clear rules create meaningful group decisions.
6. **Flexible party size:** The game supports solo play, online groups up to four, and solo players recruiting NPC crew at stations.

---

# 3. Core Gameplay Loop

1. Train advances into newly drawn blackboard territory.
2. Players scout nearby terrain and identify resources, hazards, stations, and secrets.
3. Crew gathers wood/chalk, iron, food, and optional gold.
4. Players spend energy on non-specialist actions, combat, repairs, crafting, and exploration.
5. The crew feeds the engine with chalk fuel and repairs train health when needed.
6. Players decide whether to continue forward, stop for a short detour, explore a secret, or visit a station.
7. At stations, players may accept quests, recruit NPCs, trade, and buy train carts/upgrades.
8. The train resumes moving and the eraser pressure continues increasing.
9. Progress through changing biomes, increasingly difficult encounters, and longer-distance milestones.
10. Run ends if the train or a player is erased / destroyed, according to final game-over rules.

**Primary tension:** Every optional activity has a cost in fuel, energy, health, time, or distance from the train.

---

# 4. Starting State and Survival Rules

## 4.1 Initial run
- Start with a single front engine cart; no additional carts.
- Train starts with **1 / 3 health**.
- Engine starts with **0 fuel**.
- Initial inventory/resources should be minimal; exact starting quantities are a balancing decision.
- The nearby starting area must contain enough accessible resources for a new player to learn the basics and recover from the fragile start.
- The first moments should teach: gather fuel material, feed the engine, gather repair material, repair the train, and stay ahead of the eraser.

## 4.2 Train
- Train health: **maximum 3** by default.
- Train must have fuel to keep moving.
- Fuel is consumed over time / distance. Exact rate is a balancing parameter.
- Train can be damaged by hazards or events. Exact damage sources and rates are to be implemented as tunable data.
- Train health can be repaired using the appropriate materials at a repair interaction.
- If train health reaches 0, the run ends.
- The train is the crew's mobile base and should remain close enough to players to support quick inventory, crafting, and regrouping.

## 4.3 Player health
- Player health: proposed maximum **5**.
- If a player is erased or reaches 0 health, treat as a downed / eliminated player first; final behavior (revive, respawn, permanent elimination, or run-ending) needs a design decision.
- Health can be restored by food and other future healing sources.
- Damage can come from enemies, hazards, or eraser exposure; exact sources are tunable.

## 4.4 Energy
- Player energy: maximum **5 points**.
- Gathering or performing actions outside a character's specialty consumes energy.
- The class specialty action is free of energy cost, subject to any future rate/time limitations.
- Eating replenishes energy.
- Berries restore **1 energy** each.
- Better cooked food restores more energy and may restore health.
- Energy should be shown clearly in the HUD and should not create excessive bookkeeping.

## 4.5 Eraser pressure
- The eraser is the central advancing threat.
- HUD displays distance / pressure from the eraser so players can judge risk.
- The world is generated or drawn ahead as the train progresses.
- The safe / playable world behind the train is gradually erased or becomes inaccessible.
- Players should be encouraged to remain close to the train; wandering far forward should be limited by the world not yet being drawn, and wandering backward should be threatened by the eraser.
- If the eraser reaches the train or catches a player, game over / erased state occurs.
- Eraser speed, catch-up behavior, warning cues, and exact player-catch rules must be tunable.

---

# 5. Character Classes

Classes are designed around complementary roles, not hard restrictions. Any player can attempt most actions, but specialists are more efficient and do not spend energy on their core task.

| Class | Role / identity | Specialty | Equipment / visual cue |
|---|---|---|---|
| Manager / Merchant | Crew organizer, quest and economy specialist | Accepts station quests, recruits helpers, trades with shops | Manager-style stickman; optional clipboard / merchant props |
| Lumberjack / Conductor | Wood gathering and train navigation | Cuts trees without spending energy; sees farther while driving / scouting | Axe |
| Miner / Engineer | Mining and train / material engineering | Mines rocks without spending energy | Pickaxe; mining helmet with light |
| Hunter / Cook | Hunting, ranged defense, food | Attacks animals/enemies at range; cooks better meals | Bow and arrows |

### Class switching
- Online co-op: each player controls their chosen character; whether mid-run class changes are allowed is a balancing decision.
- Solo: player can hire NPC crew at stations and switch control between available crew members.
- Switching should be quick and clear, but should not remove the need to position / manage the active character.
- NPC crew should use simple, dependable behaviors and should not require the player to micromanage every action.

### Specialist rules
- Specialist actions cost **0 energy**.
- Non-specialist actions cost energy, proposed default **1 energy per action**.
- If a player has no energy, they cannot perform energy-costing actions until they eat / recover.
- Define “action” carefully in implementation: e.g. one completed harvest hit, one mining hit, or one interaction—not every frame of holding a button.
- Specialist speed, damage, tool effectiveness, and yields should be configurable.

---

# 6. Resources, Gathering, and Food

## 6.1 Core resources
- **Chalk / Fuel:** Train fuel. Gathered from wood / logs or a dedicated fuel conversion process. Exact naming and conversion should be consistent in UI and gameplay.
- **Wood:** Used for train repair, construction, crafting, and cart upgrades.
- **Stone:** Used for construction, upgrades, and future crafting.
- **Iron:** Used for repair and metal crafting.
- **Gold:** Currency / valuable resource used at stations and shops.
- **Food / Meat / Berries:** Restore player energy and health.

Prototype HUD currently shows Wood, Iron, Food, and Gold. Chalk fuel may need its own meter or train fuel display.

## 6.2 Resource drops (initial proposal)
| Source | Common drop | Rare drop / notes |
|---|---|---|
| Berry bush | 2 berries | Each berry restores 1 energy and 1 health (confirm whether both or either) |
| Tree | 2 logs | Rare berry |
| Rock | 1 stone + 1 iron | Rare gold ore |
| Deer | 2 meat | Hunter may hunt more safely / efficiently |
| Rabbit | 1 meat | — |
| Bird | 1 meat | — |

### Food recovery
- Raw meat: proposed **2 energy + 2 health** per serving, subject to balancing and cooking rules.
- Berries: proposed **1 energy + 1 health** each.
- Hunter/Cook can prepare improved meals using a kitchen cart.
- Cooked meals should recover more energy and/or health than raw food and may provide group-support benefits.
- Avoid making food so strong that resource gathering and train pressure become trivial.

### Inventory
- Player HUD inventory: **6 slots maximum**.
- Define whether stacks are allowed, stack size, and whether resources are carried individually or stored in train carts.
- Suggested starting rule: resource items stack; tools / quest items may occupy separate or normal slots as designed.
- Full inventory should create a clear choice: drop, consume, store, or return to train.

---

# 7. Train, Carts, and Crafting

## 7.1 Train as base
The engine is the starting cart and provides movement / fuel consumption. Additional carts extend storage, crafting, and crew utility.

## 7.2 Candidate carts
| Cart | Purpose |
|---|---|
| Food / Kitchen cart | Hunter/Cook prepares improved food |
| Wood cart / Workshop | Lumberjack refines logs into planks |
| Gold cart | Stores or processes gold-related loot; exact utility to define |
| Stone cart | Stores / processes stone |
| Miner / Forge cart | Refines iron into steel or advanced materials |
| General storage cart | Adds inventory capacity |
| Specialist work carts | Future carts themed around class crafting / production |

## 7.3 Train upgrades
- Carts are purchased at stations using gold and/or resources.
- A cart should add a clear new capability or meaningful capacity.
- Train length and upgrades should be visible in the world and feel rewarding.
- Additional carts may increase weight, fuel consumption, or maintenance cost; this is a balancing option, not a mandatory initial rule.
- Build a data-driven cart catalog so new carts can be added without rewriting train logic.

## 7.4 Crafting
- Crafting interactions should happen at the relevant cart / station.
- Recipes should be data-driven.
- Initial example recipes:
  - Logs → Planks (Wood cart / workshop)
  - Iron → Steel (Forge / Miner cart)
  - Raw meat + ingredients → Cooked meal (Kitchen cart)
- Repair recipe and train upgrades need to be defined in balancing data.

---

# 8. Biomes and World Generation

The world scrolls / generates to the right. Resource, enemy, obstacle, station, and secret spawn rates vary by biome.

## 8.1 Initial biomes
- Forest
- Desert
- Swamp
- Ice mountains
- Rocky mountains

Each biome should define:
- Visual palette / chalk details and optional accent color
- Ground and track appearance
- Resource spawn weights
- Enemy and wildlife spawn weights
- Obstacle / track damage frequency
- Secret-area types and probability
- Station frequency / special events
- Difficulty modifiers

## 8.2 Procedural generation
- Generate segments ahead of the train, not the entire endless world.
- Recycle or unload old segments to control memory.
- World generation must be deterministic enough for online co-op: host/server authority or a shared seed + synchronized events.
- Avoid generating essential fuel/repair resources in impossible combinations.
- Maintain a minimum survival resource budget in early sections and increase pressure gradually.
- Track damage should be telegraphed and repairable before it blocks progress.
- A damaged track may force the train to stop until repaired; define whether players can repair it while enemies or eraser pressure continue.

## 8.3 Secrets
Secrets are optional detours / vertical or enclosed spaces that reward class identity, exploration, and risk-taking.

Examples:
- **Forest giant tree:** Entrance blocked by vines; Lumberjack cuts them. Inside, a ladder leads to a canopy / upper area with gold and other loot.
- **Rocky mountain cave:** Entrance blocked by a boulder; Miner breaks it. Cave includes shafts, ladders, spiders / enemies, and loot.

Secret design principles:
- A clear visible clue hints at the secret.
- A class specialty opens or makes the route practical.
- Reward is valuable but costs time / energy / health / distance.
- Return path to train must be readable and safe enough to avoid frustrating soft-locks.
- Secret loot may be used for station quests or upgrades.

---

# 9. Stations, Towns, Quests, and Economy

## 9.1 Stations
Small towns and train stations appear along the route. They are safe-ish decision points, not necessarily full stops with no pressure.

At stations players may:
- Accept / deliver quests
- Hire NPC crew
- Buy train carts and upgrades
- Trade resources for gold or gold for resources
- Restock or recover, depending on station rules
- Receive biome / route hints or special objectives

## 9.2 Shops
- Randomly spawn a shop specialty at a station, such as wood, stone, food, or metal.
- Shop may buy, sell, or both; define per shop.
- Gold is the primary currency.
- Shop inventory and prices should be data-driven and randomized within controlled ranges.
- Trade should be quick enough not to stall the co-op group.

## 9.3 Quests
Example quest types:
- Escort a passenger / group to the next station.
- Deliver a special artifact found in a secret area to a station beyond it.
- Gather a certain amount of a resource.
- Hunt a dangerous creature.
- Repair or deliver materials to a settlement.
- Find a rare biome-specific item.

Quest rules:
- Quests should offer rewards in gold, supplies, upgrades, or reputation.
- Objectives must be clearly communicated to all players.
- Quest failure should be understandable and not unexpectedly end the entire run unless explicitly designed as a major challenge.
- Quest items should be distinguishable from ordinary resources and protected from accidental consumption / dropping.

---

# 10. Enemies, Combat, and Hazards

Initial combat concept:
- Hunter/Cook uses bow and arrows to attack from a distance.
- Other classes may defend themselves with basic tools or future equipment.
- Animals can be hunted for meat; hostile creatures may attack the crew.
- Secret caves can include spiders and other enemies.

Needs definition / implementation:
- Enemy roster and biome distribution
- Player / enemy health and damage
- Attack range, projectile speed, hit feedback
- Enemy behavior and target selection
- Whether enemies can damage train, track, or carts
- Ammo cost and arrow crafting / replenishment
- Death / downed / revive rules

Keep initial combat lightweight and readable. Do not build a complex action-RPG system before the resource-and-train loop is fun.

---

# 11. Track and Movement

- Train moves to the right as the run progresses.
- Players can move around the train and nearby world to gather, repair, fight, and explore.
- The train should not be able to advance through a broken track.
- Track repair should be an urgent but readable co-op task.
- The world is drawn ahead and erased behind; players should not be able to run infinitely ahead of the train.
- Use clear interaction prompts and class-specific tool feedback.
- Movement, camera framing, jump / platforming, and vertical traversal need to be matched to the prototype's proven feel where useful.

---

# 12. HUD and UX

## 12.1 Top HUD (prototype reference)
The provided prototype screenshots show a minimal blackboard HUD:
- Train icon and train health hearts
- Wood count
- Iron count
- Food count
- Gold count

## 12.2 Bottom HUD (desired final design)
- Six-slot inventory
- Player health (max 5)
- Player energy (max 5)
- Current character portrait / class avatar
- Current selected item / tool
- Contextual interaction prompt

## 12.3 Eraser indicator
- Show eraser distance, progress, or pressure clearly.
- Use a readable visual bar / marker and optional warning state.
- The player should understand whether they have time for one more resource, secret, or station interaction.

## 12.4 Visual language
- Blackboard background, chalk line-art assets, restrained shading / smudges.
- Most objects white / gray chalk.
- Accent colors only for high-priority information: danger, selected character, rare loot, biome identity, or interactive feedback.
- Icons should be bold and readable at gameplay scale.
- Keep contrast and silhouettes high; avoid excessive black-on-black details.

---

# 13. Game Modes and Party Rules

- Solo: one player controls a character and can recruit NPCs at stations, then switch between crew members.
- Online co-op: up to 4 players in one run.
- No dedicated server is currently required by the design; peer-hosted / host-authoritative co-op is a possible direction, but networking choice must be evaluated for stability, migration, cheating concerns, and platform support.
- The host should own world generation, train movement, resource spawning, quest state, and major run events unless the selected networking architecture dictates another reliable authority model.
- Join-in-progress, disconnect handling, host migration, and save / resume behavior are not yet specified.
- Online players should be able to share gathered resources and food, and coordinate train upgrades.
- Avoid requiring perfect class composition; every party should be able to survive, with specialists making it easier.

---

# 14. Prototype Status and Rebuild Strategy

## Existing prototype
A crude Unity prototype already exists and was built quickly to validate the core fun / feasibility of the idea.

The prototype currently:
- Allows players to select their starting character.
- Already has the train moving in-game.
- Contains simple early-game visuals / assets.
- Was built as a rapid gameplay test rather than production architecture.

The prototype project will be available to Claude Code for inspection.

## Rebuild goal
Create a **fresh Unity project** and implement a clean, maintainable version. Do not blindly continue the prototype's rushed architecture or copy all prototype code.

## Prototype inspection tasks
Claude Code / developer should:
1. Inspect the entire prototype project before implementation.
2. Identify reusable gameplay behavior, controls, movement, camera setup, train motion, character selection, UI ideas, and existing assets.
3. Document how the prototype currently works and which features are confirmed fun / functional.
4. Separate reusable assets and proven behavior from temporary code, hacks, and throwaway systems.
5. Preserve the current prototype as a reference; do not destructively modify it.
6. Report any conflicts between prototype behavior and this GDD rather than silently choosing one.
7. Use the prototype to understand desired game feel, not as a source of architectural truth.

---

# 15. Suggested Technical Architecture for the Fresh Unity Project

**Important:** This is a proposed architecture, not a mandate to use a particular package. Inspect the prototype and project constraints first.

## 15.1 General principles
- Keep gameplay systems modular and testable.
- Use data assets for resource definitions, class stats, recipes, carts, biomes, enemies, quests, and spawn weights.
- Separate simulation / game rules from UI presentation.
- Keep single-player and multiplayer gameplay logic as similar as possible.
- Avoid hard-coding resource names, recipes, or biome rules into individual MonoBehaviours.
- Make all balancing values editable without code changes.
- Prefer small, focused components over one large game manager.
- Build a vertical slice before filling out all biomes and content.

## 15.2 Candidate systems
- `GameSession` — run state, pause, game-over, progression.
- `WorldDirector` — biome progression and segment generation.
- `WorldSegment` — pooled segment containing terrain, resources, enemies, secrets, and station hooks.
- `TrainController` — train movement, fuel, health, track requirements.
- `TrainCart` / `CartDefinition` — cart behavior and upgrades.
- `EraserController` — chase distance, pressure, catch / erase conditions.
- `CharacterController2D` — movement and interaction.
- `CharacterClassDefinition` — specialty, tools, stats, class data.
- `CrewManager` — player / NPC crew roster and solo character switching.
- `ResourceNode` / `ResourceDefinition` — gathering and drop tables.
- `Inventory` / `InventoryItemDefinition` — 6-slot player inventory and stacks.
- `EnergyHealthSystem` — energy and health, food consumption.
- `FoodDefinition` / `RecipeDefinition` — recovery values and cooking.
- `InteractionSystem` — contextual prompts, gathering, repair, trade, quest interaction.
- `CraftingSystem` — cart-based recipes.
- `StationController` — shops, recruitment, quests, upgrades.
- `QuestSystem` — objectives, tracking, rewards, fail states.
- `EnemyController` — simple behavior and combat.
- `TrackRepairSystem` — track damage and train blocking.
- `HUDController` — train, resources, player stats, inventory, eraser distance.
- `NetworkSession` / authority adapters — isolate networking implementation from gameplay rules.

Names are suggestions; align them with project conventions after prototype inspection.

## 15.3 Data assets
Suggested ScriptableObject definitions:
- CharacterClassDefinition
- ResourceDefinition
- ResourceDropTable
- FoodDefinition
- RecipeDefinition
- TrainCartDefinition
- BiomeDefinition
- EnemyDefinition
- QuestDefinition
- ShopDefinition
- WorldSegmentDefinition / SpawnProfile

Avoid circular references and avoid putting live runtime state in shared ScriptableObjects.

## 15.4 Networking
- Maximum 4 human players.
- No dedicated server requirement at concept level.
- Evaluate Unity-supported networking options and platform constraints before committing.
- Use a host-authoritative model for critical simulation if using peer-hosted networking.
- Synchronize train position / speed, world segment seed and spawn events, resource node state, inventory changes, character state, enemy state, quests, station interactions, and game-over.
- Avoid relying on every client independently simulating random spawns unless they share deterministic state and validation.
- Networking should be designed early, not bolted on after single-player systems are complete.

---

# 16. Development Plan for Claude Code

Claude Code should work in small milestones and verify each one in Unity before moving on.

## Milestone 0 — Prototype audit and project setup
- Inspect prototype structure and scene.
- Record controls, movement, train movement, camera, character selection, and assets.
- Create a prototype audit report.
- Create fresh Unity project / folders / assembly organization as appropriate.
- Confirm Unity version and packages.
- Do not implement large gameplay systems yet.

**Deliverable:** Prototype audit + clean project skeleton.

## Milestone 1 — Core playable vertical slice
- One test biome: forest.
- One engine cart.
- One player character and all four class definitions / selection.
- Basic player movement and interaction.
- Resource nodes: tree, bush, rock.
- Inventory with 6 slots.
- Health / energy.
- Fuel and train health.
- Train moves right, stops when out of fuel or blocked by track.
- Basic eraser chase and game-over.
- Simple HUD.

**Deliverable:** A complete short run where the player gathers fuel, feeds the engine, repairs the train, and tries to escape the eraser.

## Milestone 2 — Class roles and co-op
- Implement specialty actions and energy cost rules.
- Implement 4-player co-op using selected networking solution.
- Synchronize resource gathering, train, inventory, damage, and run state.
- Test disconnects and host behavior.

**Deliverable:** Small co-op run where each class contributes and resources are shared / exchanged.

## Milestone 3 — Food, combat, and wildlife
- Add deer, rabbit, bird, meat drops.
- Add hunter ranged attack.
- Add energy / health recovery and basic cooking placeholder.
- Add first enemy / hazard.

**Deliverable:** Resource gathering, combat, and survival decisions.

## Milestone 4 — Train carts and stations
- Add station segment.
- Add shop, gold, cart purchasing, recruitment placeholder.
- Add kitchen, wood workshop, and forge cart recipes.

**Deliverable:** Run can reach a station and make a meaningful upgrade choice.

## Milestone 5 — Biomes and procedural segments
- Add biome transitions and spawn profiles.
- Add track damage / repair.
- Add segment pooling and resource guarantees.
- Add forest secret and rocky cave secret.

**Deliverable:** A longer run with biome variety and optional exploration.

## Milestone 6 — Quests, NPC crew, polish
- Add quest data and station quest UI.
- Add solo NPC recruitment and character switching.
- Improve UI, feedback, audio, animation, art, accessibility, and balancing.
- Add save / progression only after run loop is validated.

**Deliverable:** Content-ready game foundation.

---

# 17. Acceptance Criteria for the First Vertical Slice

The first slice is complete when:
- The train begins with 1/3 health and 0 fuel.
- The player can gather a tree's resources and use the correct resource as fuel.
- The train can start moving after refueling.
- The player can mine a rock and obtain repair material.
- The player can repair the train and see health increase.
- Specialist actions are free; non-specialist actions consume energy according to the configured rule.
- Berries restore the configured energy / health values.
- The player has a 6-slot inventory with clear feedback when full.
- The world generates ahead and the eraser advances behind.
- HUD shows train health, player health, energy, resources, inventory, and eraser distance.
- If the train is erased / destroyed, the run ends cleanly.
- The code is organized so additional resources, classes, biomes, carts, and quests can be added through data and modular systems.

---

# 18. Open Design Questions — Do Not Silently Invent Final Rules

These items need playtesting or owner confirmation:
1. Is “chalk” fuel a resource collected directly, or is wood/logs converted into chalk fuel?
2. Does the train consume fuel per second, per distance, or per segment?
3. Does stopping the train pause eraser pressure, or does the eraser keep advancing?
4. How does player erasure work: instant game over, downed state, respawn, or only game over if the whole crew is erased?
5. Can players revive one another?
6. Are the 3 train health points repairable one at a time, and what materials / quantities are required?
7. Does every resource stack in the 6-slot inventory? What are stack limits?
8. Does berry restore both 1 health and 1 energy, or does the resource split into separate effects?
9. Are meat recovery values per piece, per cooked serving, or per recipe?
10. How is energy spent: per hit, per completed resource node, per interaction, or per time?
11. Does a specialist get unlimited harvesting, or only zero energy cost while still respecting action speed / tool durability?
12. Can the train move while players are outside / exploring?
13. How far can players move ahead of the train before the world stops being generated?
14. How are secret areas entered and exited, and can the train pass them while players are inside?
15. What happens if a player disconnects, joins late, or the host disconnects?
16. How are NPC helpers controlled, assigned, and protected?
17. Can class selection / switching happen during a run?
18. What is the run's intended duration and difficulty curve?
19. Is there meta-progression between runs, or is each run self-contained?
20. What platform(s), Unity version, input system, and networking package are intended?

---

# 19. Instructions to Claude Code

Treat this document as the initial design source of truth, but distinguish:
- **Confirmed concept:** explicitly stated by the game owner.
- **Proposed default:** a sensible starting implementation suggested here, to be made data-driven and easy to change.
- **Open question:** do not make an irreversible design choice without flagging it.

Before writing gameplay code:
1. Read this GDD.
2. Inspect the prototype project and produce a concise audit.
3. Inspect relevant scenes, prefabs, scripts, assets, and project settings.
4. Propose a fresh-project structure and a phased implementation plan.
5. Identify technical risks, especially networking, procedural generation, train/world synchronization, and eraser pressure.
6. Ask only essential questions that block the next milestone; otherwise implement the smallest testable milestone.
7. Do not attempt to build the whole game in one pass.
8. Keep a `DECISIONS.md` file for confirmed rules and unresolved choices.
9. Keep a `TASKS.md` or milestone checklist updated.
10. After each milestone, summarize files changed, what works, how to test it in Unity, and known issues.
11. Prefer readable, maintainable code and data-driven tuning over clever abstractions.
12. Do not replace the visual style: blackboard world, chalk-line art, stickman characters, limited accent colors.
13. Preserve and consult the prototype as a reference; do not assume its rushed code is production quality.

---

# 20. Summary

Chalk Engine is a co-op survival journey built around a moving train, a blackboard world, resource scarcity, class specialties, and an eraser that constantly threatens the crew. The fun should come from deciding what to gather, who should do it, how long to stop, what to repair or upgrade, and whether an optional secret or quest is worth the risk.

Build the smallest playable loop first, validate the pressure and teamwork, then expand through classes, carts, stations, quests, biomes, and secrets.
