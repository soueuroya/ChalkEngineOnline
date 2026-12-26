# Milestones

- [x] **0 - Audit and setup:** prototype audit, 2D renderer, project structure
- [x] **1 - Vertical slice:** forest, engine, four classes, gathering, inventory, energy, fuel, repairs, eraser, HUD, game over
- [x] **1b - Art style:** chalk renderer, outlined characters, frame-by-frame animation, two-storey engine, wind and motion
- [x] **1c - Feel:** eating animation, on-the-spot work, clear prompts, driving view, run-over advice, sound effects
- [x] **2 - Co-op:** Netcode for GameObjects, host-owned run, guest commands, player sync, item sharing, late joining, disconnects, join codes over the internet
- [x] **3 - Food, combat, wildlife:** deer, rabbit, bird, bow, tool strikes, wolf, meat, cooking at the furnace
- [x] **4 - Carts and stations:** station segment, four shops, gold, four carts, recipes, notice board as a placeholder for hiring
- [x] **5 - Biomes:** five biomes with their own resources, animals, art and transitions, pooled world objects, giant tree and cave secrets
- [x] **6 - Quests, NPC crew, polish:** jobs on the notice board, hired hands and switching, music, pause menu with volume and comfort settings
- [x] **7 - Feedback round (2026-12-25):** trades for hired hands, retaliating wolves, jump height, skid, audio mixer, clickable slots, layered backgrounds, one of each class, one job
- [x] **8 - Second feedback round (2026-12-25):** log, mineral and food carts, goods to click, held keys, enemies aboard, visible prices, planks in the workshop, trading costs energy
- [x] **9 - Third feedback round (2026-12-25):** logs in every shop, flat selling prices, iron and steel repairs, reach beside carts, markers for broken track, a crew that drives, stokes and mends, piles on the train, stacks that join
- [x] **10 - Fourth feedback round (2026-12-25):** track repairs out of the stores beside a break, 2 iron + 3 stone, longer lasting logs, four rocks at the start, a crew that runs ahead of a slow train, treasures in the open, six secrets instead of two
- [x] **11 - Fifth feedback round (2026-12-25):** crew priorities (track and train, moving on, fire and wood), vines over the whole first ladder, speed upgrades at stations, Chill, Standard and Chaos
- [x] **12 - Sixth feedback round (2026-12-25):** rebuild reminder, wider reach at the fire, bow follows the cursor, crew that puts logs on the engine pile, keeps the fire going, carries the track kit and works on when hurt
- [x] **13 - Seventh feedback round (2026-12-25):** 10% more from each log, weather and background life in every land, music per land with a combat layer, crows, eagles and snakes, more enemies with distance, a Manager who leaves the fire alone, GDD 1.0
- [x] **14 - Eighth feedback round (2026-12-25):** weak bridges, abandoned carts and barricades, stations that lack a part, carts lost before the train, weapons cart, steel and planks for a faster engine, tumbleweeds to hit, crows that bite and show their loot, the voices of the snake, a Manager who tidies up
- [ ] **15 - Play it (proposed next):** see step 1 in [GDD.md](GDD.md), section 14. Runs with real people, two computers, volumes by ear, a log of each run
- [ ] **16 - Give a run a shape (proposed):** milestones, track hazards, one large enemy per land, secrets for desert, swamp and ice
- [ ] **17 - A reason to come back (proposed):** best runs, looks to unlock, daily seed
- [ ] **18 - Ready for strangers (proposed):** guided first run, changeable keys, gamepad, title screen, store build

## Known gaps
- Co-op was tested with up to four copies on one computer, and with simulated delay and packet loss, but not yet between two computers.
- Join codes were tested against the real Unity Relay, but with both players on one computer.
- Prices, incomes, job rewards, all enemies and the pace of the eraser are balanced on paper and by bots only. Play a few runs and tell what feels off.
- Hired hands do not enter secrets, repair abandoned carts, board up barricades or improve their weapons by themselves.
- The sound mix and the music were levelled by measurement, not by ear. The music of four lands and all combat layers are composed by a program, and nobody has listened to them yet.
- Keys cannot be changed in the game yet.
- Balance has only been exercised by automated tests, not by people.

## Testing
- **Play:** open `Assets/ChalkEngine/Scenes/Run.unity` and press Play.
- **Co-op on one computer:** make a build, start it, press *Host a run*. Press Play in the editor, type the code it shows and press *Join*. Windows may ask once to allow the game on the network.
- **Two programs:** the test `TwoProgramsPlayTogether` runs only when two test runs are started with `CHALK_COOP_ROLE` set to `host` and `guest`.
- **Real relay:** the test `CoopOverTheRealRelay` runs only with `CHALK_RELAY=1`. All other tests stay off the internet.
- **Automated:** Window > General > Test Runner. EditMode covers the rules; PlayMode has bots play the opening, alone and in co-op.
- **Rebuild:** `Chalk Engine > Rebuild Prefabs and Scene` replaces the scene and prefabs but keeps data assets. Delete a data asset first to get its defaults back.
