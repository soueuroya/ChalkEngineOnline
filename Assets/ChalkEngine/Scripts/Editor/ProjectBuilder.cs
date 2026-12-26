using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChalkEngine.Core;
using ChalkEngine.Game;
using ChalkEngine.Online;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChalkEngine.EditorTools
{
    /// <summary>
    /// Imports the art and creates the data, prefabs and scene for the vertical slice. Existing data assets are never overwritten,
    /// so tuning is safe; prefabs and the scene are rebuilt from scratch.
    /// </summary>
    public static class ProjectBuilder
    {
        private const string Root = "Assets/ChalkEngine/";
        public const string ScenePath = Root + "Scenes/Run.unity";
        private const int GroundLayer = 6, TrainLayer = 7, PickupLayer = 8, PlayerLayer = 9, SecretLayer = 10;

        // Heights of the two storeys, as drawn in Tools/ChalkArt/props.py.
        private const float LowerFloor = RunSession.LowerDeck, UpperFloor = RunSession.UpperDeck, CartRoof = RunSession.CartRoof;
        private const float HalfPlayer = 0.75f;
        /// <summary>Things rest on the chalk line of the rail rather than on its middle.</summary>
        private const float LineThickness = 0.05f;
        private static readonly Color Board = new Color(0.105f, 0.135f, 0.125f);

        private static Material material;
        private static Font font;

        /// <summary>One-time 2D setup for an editor that had this project open before the slice was added.</summary>
        [InitializeOnLoadMethod]
        private static void ApplySettingsOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(ScenePath) && EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                {
                    ApplyProjectSettings();
                    AssetDatabase.SaveAssets();
                }
            };
        }

        [MenuItem("Chalk Engine/Rebuild Prefabs and Scene")]
        private static void BuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Chalk Engine",
                    "This replaces the Run scene and the prefabs in ChalkEngine/Prefabs. Data assets are kept.",
                    "Rebuild", "Cancel")) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        public static void Build()
        {
            foreach (string folder in new[] { "Art", "Data", "Prefabs", "Scenes" }) Directory.CreateDirectory(Root + folder);
            // Opening a scene unloads assets nothing references yet, so do it before creating any.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ChalkArt.Import();
            SetUp2DRenderer();
            material = LoadOrCreate(Root + "Art/Chalk.mat",
                () => new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")));
            font = AssetDatabase.LoadAssetAtPath<Font>(Root + "Fonts/Montserrat-Bold.ttf");

            var data = new GameData();
            BuildScene(scene, data);
            ApplyProjectSettings();
            RebuildReminder.Stamp();
            AssetDatabase.SaveAssets();
        }

        private static void ApplyProjectSettings()
        {
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(GroundLayer).stringValue = "Ground";
            layers.GetArrayElementAtIndex(TrainLayer).stringValue = "Train";
            layers.GetArrayElementAtIndex(PickupLayer).stringValue = "Pickup";
            layers.GetArrayElementAtIndex(PlayerLayer).stringValue = "Player";
            layers.GetArrayElementAtIndex(SecretLayer).stringValue = "Secret";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetUp2DRenderer()
        {
            var renderer = LoadOrCreate("Assets/Settings/Renderer2D.asset", () =>
            {
                var created = ScriptableObject.CreateInstance<Renderer2DData>();
                ResourceReloader.ReloadAllNullIn(created, UniversalRenderPipelineAsset.packagePath);
                return created;
            });
            foreach (string path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var pipeline = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path));
                pipeline.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = renderer;
                pipeline.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---------------------------------------------------------------- data

        private sealed class GameData
        {
            public readonly ResourceDefinition Log, Stone, Iron, Gold, Berry, Meat, Roast;
            public readonly ResourceDefinition Plank, Steel, Mushroom, Fruit, Stew;
            public readonly GameBalance Balance;
            public readonly JourneyDefinition Journey;
            public readonly CharacterClassDefinition[] Classes;
            public readonly GameModeDefinition[] Modes;

            private const string ManagerText = "Earns more with jobs and picks\nbushes clean. Deals cost no energy.";
            private const string MinerText = "Empties a rock with one swing.\nMends twice as fast, and for free.";

            private CreatureDefinition rabbit, bird, deer, wolf;

            public GameData()
            {
                Log = Resource("Log", 2, r => r.fuelValue = 12f);
                Stone = Resource("Stone", 2, r => r.maxStack = 10);
                Iron = Resource("Iron", 4, r => r.maxStack = 10);
                Gold = Resource("Gold", 0, r => r.maxStack = 0);
                Plank = Resource("Plank", 3);
                Steel = Resource("Steel", 9);
                Berry = Food("Berry", "Berry", 2, 1);
                Mushroom = Food("Mushroom", "Mushroom", 2, 1);
                Fruit = Food("Fruit", "Cactus fruit", 2, 1);
                Stew = Food("Stew", "Stew", 8, 5, r => r.maxStack = 3);
                Roast = Food("Roast", "Cooked meat", 5, 3);
                Meat = Food("Meat", "Raw meat", 3, 2, r => r.cooksInto = Roast);

                var tree = Node("Tree", "Tree", "chop", ActionKind.Chop, 1.45f, 4.6f, null, 0f, 1, new ResourceAmount(Log, 2));
                var rock = Rock("Rock", "Rock", Gold, 0.15f, 3, new ResourceAmount(Stone, 1), new ResourceAmount(Iron, 1));
                var bush = Bush("Bush", "Bush", "pick berries", Berry);

                Balance = Data<GameBalance>("GameBalance", b =>
                {
                    b.trainRepairCost = new[] { new ResourceAmount(Iron, 2) };
                    b.trackRepairCost = new[] { new ResourceAmount(Iron, 2), new ResourceAmount(Stone, 3) };
                    Upgrades(b);
                });
                TameAnimals();
                var forest = Data<BiomeDefinition>("Forest", b =>
                {
                    b.displayName = "Forest";
                    // The first stretch holds enough iron for two bars of the cowcatcher and enough wood to light the fire.
                    b.nodes = new[]
                    {
                        Spawn(tree, 4f, 2, 1, 3), Spawn(rock, 2.5f, 1, 0, 4), Spawn(bush, 2f, 1, 1, 1)
                    };
                    b.creatures = new[]
                    {
                        Lives(rabbit, 0.375f, 1, 0), Lives(bird, 0.3f, 2, 0), Lives(deer, 0.3f, 1, 1), Lives(wolf, 0.26f, 1, 3)
                    };
                    Dress(b, "Forest", 0, "wood, game and berries");
                });
                var lumberjack = Class("Lumberjack", "Chops trees for free.\nSees farther down the line.", new Color(1f, 0.62f, 0.36f), c =>
                {
                    c.extraSight = 0.9f;
                    c.seesAheadWhenDriving = true;
                    c.hitsPerEnemy = 4;
                }, ActionKind.Chop);
                Classes = new[]
                {
                    lumberjack,
                    Class("Manager", ManagerText, new Color(0.8f, 0.72f, 1f), c =>
                    {
                        c.seesAheadWhenDriving = true;
                        Promote(c);
                    }, ActionKind.Trade),
                    Class("Miner", MinerText, new Color(1f, 0.85f, 0.42f), c =>
                        {
                            c.takesAll = new[] { ActionKind.Mine };
                            c.repairSpeed = 2f;
                        },
                        ActionKind.Mine, ActionKind.RepairTrain, ActionKind.RepairTrack),
                    Class("Hunter", HunterText, new Color(0.62f, 0.92f, 0.66f),
                        c =>
                        {
                            c.canShoot = true;
                            Sharpen(c);
                        }, ActionKind.Cook)
                };
                if (!File.Exists(Root + "Data/Journey.asset")) CatchUp(forest, rock, bush);
                Journey = Data<JourneyDefinition>("Journey", j => Plan(j, forest, rock, bush));
                if (!File.Exists(Root + "Data/GiantTree.asset")) AddSecretsAndJobs();
                if (forest.backdrops.Length == 0) Rebalance();
                if (!File.Exists(Root + "Data/MineralCart.asset")) SortTheGoods(tree, rock);
                if (Journey.staple == null) SimplifyPrices();
                if (Array.Exists(Balance.trackRepairCost, cost => cost.resource == Log)) HardenTheTrack(forest, tree, rock);
                if (!File.Exists(Root + "Data/TreeHouse.asset")) AddMoreSecrets();
                if (!File.Exists(Root + "Data/Crow.asset")) LetMoreEnemiesIn();
                foreach (var biome in Journey.biomes)
                {
                    if (biome.weather.Length == 0) FillTheAir(biome);
                    SoftenTheMist(biome);
                    if (biome.music != null) continue;
                    // The forest keeps the tune the game started with.
                    biome.music = LoadClip(Root + "Audio/Music_" + biome.name) ?? LoadClip(Root + "Audio/Music");
                    biome.combatMusic = LoadClip(Root + "Audio/Combat_" + biome.name);
                    EditorUtility.SetDirty(biome);
                }
                CoverLadders();
                if (Journey.speedPicture == null)
                {
                    Journey.speedPicture = ChalkArt.Get("FasterEngine");
                    Journey.speedMaterials = new[] { new ResourceAmount(Iron, 3) };
                    EditorUtility.SetDirty(Journey);
                }
                if (!File.Exists(Root + "Data/WeaponsCart.asset")) AddPlacesAndWeapons();
                Modes = new[]
                {
                    Mode("Chill", "No eraser. Take all the time you want.", m => m.hasEraser = false),
                    Mode("Standard", "The eraser wakes up when the train leaves, and never stops.", m => { }),
                    Mode("Chaos", "Twice as many enemies, 15% less of everything, and every bite hurts twice as much.", m =>
                    {
                        m.resources = 0.85f;
                        m.enemies = 2f;
                        m.playerDamage = 2f;
                    })
                };
            }

            private static GameModeDefinition Mode(string name, string description, Action<GameModeDefinition> setup) =>
                Data<GameModeDefinition>("Mode" + name, m =>
                {
                    m.displayName = name;
                    m.description = description;
                    setup(m);
                });

            /// <summary>Runs once, on a project from before the places along the line, the weapons cart and tumbleweeds that can be hit.</summary>
            private void AddPlacesAndWeapons()
            {
                foreach (var (crew, weapon) in new[] { ("Lumberjack", "axe"), ("Manager", "cane"), ("Miner", "pick"), ("Hunter", "bow") })
                {
                    var who = Array.Find(Classes, c => c.name == crew);
                    who.weapon = weapon;
                    EditorUtility.SetDirty(who);
                }
                Journey.carts = Journey.carts.Append(Cart("WeaponsCart", "Weapons cart", "makes your weapon better", 20,
                    new[] { new ResourceAmount(Plank, 4) }, c =>
                    {
                        c.workplace = "grindstone";
                        c.workplaceX = 3.1f;
                        c.action = ActionKind.RepairTrain;
                        c.motion = CharacterMotion.Hammer;
                        c.weaponCost = new[] { new ResourceAmount(Steel, 2), new ResourceAmount(Plank, 2) };
                    })).ToArray();
                Journey.speedMaterials = new[] { new ResourceAmount(Steel, 2), new ResourceAmount(Plank, 4) };
                Journey.rareGoods = new[] { Steel };
                Journey.places = new[]
                {
                    Place("WeakBridge", "Weak bridge", PlaceKind.Bridge, "Bridge", "brace it",
                        "That bridge is weak. Go slow until the last cart is across, or brace it with planks", p =>
                        {
                            p.price = new[] { new ResourceAmount(Plank, 3) };
                            p.halfLength = 4.6f;
                            p.clearance = 5.4f;
                            p.sortingOrder = 2;
                        }),
                    Place("Wreck", "Abandoned cart", PlaceKind.Wreck, "Wreck", "repair it",
                        "Somebody left a cart behind! Repair it and it is yours, or take it apart", p =>
                        {
                            p.price = new[] { new ResourceAmount(Plank, 5), new ResourceAmount(Iron, 3) };
                            p.spoils = new[] { new ResourceAmount(Plank, 2), new ResourceAmount(Iron, 2) };
                            p.clearance = 3.8f;
                        }),
                    Place("Barricade", "Barricade", PlaceKind.Barricade, "Barricade", "board it up",
                        "A gate! Board it up once the train is through, and it stops the eraser for a while", p =>
                        {
                            p.price = new[] { new ResourceAmount(Plank, 4) };
                            p.clearance = 2.6f;
                        })
                };
                EditorUtility.SetDirty(Journey);

                var workshop = Array.Find(Journey.carts, cart => cart.name == "WorkshopCart");
                KeepPlanks(workshop);
                EditorUtility.SetDirty(workshop);
                var snake = AssetDatabase.LoadAssetAtPath<CreatureDefinition>(Root + "Data/Snake.asset");
                snake.biteDamage = 2;
                EditorUtility.SetDirty(snake);
                var crow = AssetDatabase.LoadAssetAtPath<CreatureDefinition>(Root + "Data/Crow.asset");
                crow.advice = "They swoop at where you stand, hurt you and take what you carry. One hit is enough, and a roof keeps them off";
                EditorUtility.SetDirty(crow);

                var weed = Animal("Tumbleweed", 1, 0, new Vector2(0.85f, 0.85f), 0f, 2.6f, 13f, c =>
                {
                    c.drop = default;
                    c.randomDrops = new[] { Log, Stone, Iron, Berry };
                    c.rolls = true;
                    c.idle = new CreatureDefinition.Clip { frames = ChalkArt.Frames("Tumbleweed"), framesPerSecond = 1f };
                });
                foreach (var land in Journey.biomes)
                {
                    land.gusts = land.name.EndsWith("Mountains");
                    if (land.name == "Desert")
                    {
                        land.passers = land.passers.Where(passer => passer.name != "Tumbleweed").ToArray();
                        land.creatures = land.creatures.Append(Lives(weed, 0.4f, 2, 0)).ToArray();
                    }
                    foreach (var weather in land.weather)
                    {
                        if (weather.name == "Leaves") weather.perSecond = 0.6f;
                        if (weather.name == "Leaves far away") weather.perSecond = 0.8f;
                    }
                    EditorUtility.SetDirty(land);
                }
            }

            private static PlaceDefinition Place(string asset, string name, PlaceKind kind, string art, string verb, string clue,
                Action<PlaceDefinition> setup) => Data<PlaceDefinition>(asset, p =>
            {
                p.displayName = name;
                p.kind = kind;
                p.stages = ChalkArt.Frames(art);
                p.verb = verb;
                p.clue = clue;
                setup(p);
            });

            /// <summary>The vines used to end above the door, so that the ladder behind them looked within reach from the train.</summary>
            private static void CoverLadders()
            {
                foreach (string name in new[] { "GiantTree", "TreeHouse", "TwinTrees" })
                {
                    var tree = AssetDatabase.LoadAssetAtPath<SecretDefinition>(Root + $"Data/{name}.asset");
                    if (tree.doorStages.Length > 0 && tree.doorStages[0] != null && tree.doorStages[0].texture.name != "Vines") continue;
                    tree.doorStages = ChalkArt.Frames("Vines" + name);
                    EditorUtility.SetDirty(tree);
                }
            }

            /// <summary>Runs once, on a project from before anything came from above. Fuel lasts a tenth longer since then.</summary>
            private void LetMoreEnemiesIn()
            {
                for (int i = 0; i < Balance.notchBurn.Length; i++) Balance.notchBurn[i] = Mathf.Round(Balance.notchBurn[i] / 1.1f * 10000f) / 10000f;
                EditorUtility.SetDirty(Balance);
                var crow = Animal("Crow", 1, 1, new Vector2(0.8f, 0.5f), 0.5f, 5.6f, 8f, c =>
                {
                    c.attack = AttackStyle.Swoop;
                    c.steals = true;
                    c.biteDamage = 1;
                    c.climbSpeed = 3f;
                    c.altitude = 3.6f;
                    c.roamRange = 2f;
                    c.crouchSeconds = 0.7f;
                    c.leapSpeed = 8.5f;
                    c.restSeconds = 1.6f;
                    c.giveUpRange = 15f;
                    c.advice = "They swoop at where you stand and take what you carry. One hit is enough, and a roof keeps them off";
                    c.idle = c.walk = Frames("Crow", 0, 12, 8f);
                    c.run = Frames("Crow", 12, 8, 16f);
                    c.crouch = Frames("Crow", 20, 8, 14f);
                    c.leap = Frames("Crow", 28, 4, 12f);
                });
                var eagle = Animal("Eagle", 12, 2, new Vector2(1.5f, 1f), 2.2f, 6.2f, 11f, c =>
                {
                    c.attack = AttackStyle.Dive;
                    c.toughness = 0.75f;
                    c.huntWork = 4;
                    c.biteDamage = 2;
                    c.climbSpeed = 3f;
                    c.altitude = 5f;
                    c.roamRange = 6f;
                    c.crouchSeconds = 1.1f;
                    c.leapSpeed = 13f;
                    c.restSeconds = 2.2f;
                    c.giveUpRange = 16f;
                    c.advice = "Get out from under it, then hit it while it sits there winded. A roof keeps it off";
                    c.idle = Frames("Eagle", 0, 8, 9f);
                    c.walk = Frames("Eagle", 8, 12, 9f);
                    c.run = Frames("Eagle", 8, 12, 14f);
                    c.crouch = Frames("Eagle", 20, 8, 14f);
                    c.leap = Frames("Eagle", 28, 4, 16f);
                });
                var snake = Animal("Snake", 12, 1, new Vector2(1f, 0.55f), 0.7f, 0.7f, 3.2f, c =>
                {
                    c.attack = AttackStyle.Ambush;
                    c.toughness = 0.5f;
                    c.huntWork = 2;
                    c.biteDamage = 1;
                    c.venom = 1;
                    c.roamRange = 1.5f;
                    c.leapRange = 1.7f;
                    c.crouchSeconds = 0.6f;
                    c.leapSpeed = 3.4f;
                    c.leapSeconds = 0.3f;
                    c.restSeconds = 1.4f;
                    c.advice = "It never follows. Step back when it rattles, or jump over it. Its venom costs energy too";
                    c.idle = Frames("Snake", 0, 12, 8f);
                    c.walk = c.run = Frames("Snake", 12, 10, 12f);
                    c.crouch = Frames("Snake", 22, 8, 14f);
                    c.leap = Frames("Snake", 30, 5, 16f);
                });
                // Every land has its own mix, on top of the wolves.
                var mix = new Dictionary<string, BiomeDefinition.CreatureSpawn[]>
                {
                    ["Forest"] = new[] { Lives(snake, 0.18f, 1, 4), Lives(crow, 0.22f, 2, 5) },
                    ["Desert"] = new[] { Lives(snake, 0.32f, 2, 0), Lives(eagle, 0.14f, 1, 0) },
                    ["Swamp"] = new[] { Lives(snake, 0.28f, 1, 0), Lives(crow, 0.25f, 3, 0) },
                    ["RockyMountains"] = new[] { Lives(eagle, 0.28f, 1, 0), Lives(snake, 0.14f, 1, 0) },
                    ["IceMountains"] = new[] { Lives(eagle, 0.22f, 1, 0), Lives(crow, 0.2f, 2, 0) }
                };
                foreach (var biome in Journey.biomes)
                {
                    if (!mix.TryGetValue(biome.name, out var more)) continue;
                    biome.creatures = biome.creatures.Concat(more).ToArray();
                    EditorUtility.SetDirty(biome);
                }
                foreach (var quest in Journey.quests)
                {
                    if (quest.kind != QuestKind.Hunt) continue;
                    quest.creatures = quest.creatures.Concat(new[] { crow, eagle, snake }).ToArray();
                    EditorUtility.SetDirty(quest);
                }
            }

            private static Sprite[] Flecks(params int[] which) => which.Select(i => ChalkArt.Frames("Weather")[i]).ToArray();

            /// <summary>Weather and whatever passes by. Numbers of the flecks as in Tools/ChalkArt/atmosphere.py.</summary>
            /// <summary>The first mist was made of outlined puffs of smoke, and the fireflies sank into the ground.</summary>
            private static void SoftenTheMist(BiomeDefinition land)
            {
                var puff = ChalkArt.Get("Puff");
                foreach (var weather in land.weather)
                {
                    if (weather.name == "Fireflies" && weather.height.x < 1f) weather.height.x = 1.3f;
                    if (weather.sprites.Length != 1 || weather.sprites[0] != puff) continue;
                    bool isLow = weather.name == "Mist";
                    weather.sprites = ChalkArt.Frames("Mist");
                    weather.perSecond = isLow ? 1.3f : 0.7f;
                    weather.size = isLow ? new Vector2(6f, 11f) : new Vector2(7f, 13f);
                    weather.height.x = isLow ? 0.6f : 2.6f;
                    weather.height.y = isLow ? 2f : 5f;
                    weather.alpha = isLow ? 0.21f : 0.17f;
                }
                EditorUtility.SetDirty(land);
            }

            private static void FillTheAir(BiomeDefinition land)
            {
                var plane = new BiomeDefinition.Passer
                {
                    name = "Paper plane", frames = ChalkArt.Frames("PaperPlane"), every = new Vector2(70f, 150f), height = new Vector2(3.5f, 5.5f),
                    speed = new Vector2(2.2f, 3f), scale = new Vector2(0.6f, 0.8f), depth = 0.3f, alpha = 0.7f, order = -44, bob = 0.5f, bobSpeed = 1.3f
                };
                BiomeDefinition.Passer Flock(string sheet, int least, int most, float every, float low, float high, float speed, float scale, float alpha) =>
                    new BiomeDefinition.Passer
                    {
                        name = sheet, frames = ChalkArt.Frames(sheet), framesPerSecond = 11f, every = new Vector2(every, every * 2.2f),
                        count = new Vector2Int(least, most), spread = new Vector2(0.9f, 0.5f), height = new Vector2(low, high),
                        speed = new Vector2(speed * 0.8f, speed * 1.2f), scale = new Vector2(scale * 0.8f, scale * 1.2f), alpha = alpha, bob = 0.12f, bobSpeed = 2f
                    };
                switch (land.name)
                {
                    case "Forest":
                        land.weather = new[]
                        {
                            new BiomeDefinition.Weather
                            {
                                name = "Leaves", sprites = Flecks(3, 4, 5), perSecond = 2.2f, size = new Vector2(0.2f, 0.32f), fall = new Vector2(0.6f, 1.2f),
                                wind = -0.8f, sway = 0.7f, spin = 110f, alpha = 0.75f, order = 1
                            },
                            new BiomeDefinition.Weather
                            {
                                name = "Leaves far away", sprites = Flecks(3, 4), perSecond = 3f, size = new Vector2(0.1f, 0.17f), fall = new Vector2(0.4f, 0.8f),
                                wind = -0.4f, sway = 0.5f, spin = 90f, alpha = 0.4f, order = -45
                            }
                        };
                        var butterfly = Flock("Butterfly", 1, 2, 14f, 0.9f, 2.2f, 0.8f, 0.5f, 0.85f);
                        butterfly.depth = 0f;
                        butterfly.order = 1;
                        butterfly.bob = 0.4f;
                        land.passers = new[] { Flock("Swift", 4, 8, 11f, 4.2f, 6.2f, 1.9f, 0.55f, 0.5f), butterfly, plane };
                        break;
                    case "Desert":
                        land.weather = new[]
                        {
                            new BiomeDefinition.Weather
                            {
                                name = "Blowing sand", sprites = Flecks(6), perSecond = 16f, size = new Vector2(0.25f, 0.6f), fall = new Vector2(0f, 0.12f),
                                wind = -4.5f, seconds = 2.2f, height = new Vector2(0.1f, 2.2f), alpha = 0.45f, order = -30
                            },
                            new BiomeDefinition.Weather
                            {
                                name = "Dust", sprites = Flecks(9), perSecond = 5f, size = new Vector2(0.08f, 0.16f), fall = new Vector2(-0.1f, 0.1f),
                                wind = -0.9f, sway = 0.3f, seconds = 6f, height = new Vector2(0.3f, 6f), alpha = 0.35f, order = -30
                            }
                        };
                        land.passers = new[]
                        {
                            new BiomeDefinition.Passer
                            {
                                name = "Tumbleweed", frames = ChalkArt.Frames("Tumbleweed"), every = new Vector2(10f, 24f), height = new Vector2(0.38f, 0.45f),
                                speed = new Vector2(2f, 3.2f), scale = new Vector2(0.7f, 1f), depth = 0f, alpha = 0.8f, order = 1, bob = 0.55f, bobSpeed = 3.2f,
                                bounces = true, spin = 260f, followsWind = true
                            },
                            Flock("Vulture", 1, 3, 16f, 4.8f, 6.2f, 0.8f, 0.7f, 0.45f),
                            new BiomeDefinition.Passer
                            {
                                name = "Dust devil", frames = ChalkArt.Frames("DustDevil"), framesPerSecond = 13f, every = new Vector2(18f, 40f),
                                height = new Vector2(0.9f, 1.1f), speed = new Vector2(0.6f, 1.1f), scale = new Vector2(0.8f, 1.2f), depth = 0.5f, alpha = 0.4f,
                                order = -45, followsWind = true
                            },
                            plane
                        };
                        break;
                    case "Swamp":
                        land.weather = new[]
                        {
                            new BiomeDefinition.Weather
                            {
                                name = "Drizzle", sprites = Flecks(7), perSecond = 34f, size = new Vector2(0.3f, 0.45f), fall = new Vector2(6f, 7.5f),
                                wind = -0.9f, alpha = 0.32f, order = -30
                            },
                            new BiomeDefinition.Weather
                            {
                                name = "Fireflies", sprites = Flecks(8), perSecond = 3.5f, size = new Vector2(0.35f, 0.6f), fall = new Vector2(-0.12f, 0.12f),
                                wind = -0.1f, sway = 0.6f, seconds = 4.5f, height = new Vector2(1.3f, 3.2f), alpha = 0.9f, order = 1
                            },
                            new BiomeDefinition.Weather
                            {
                                name = "Mist", sprites = ChalkArt.Frames("Mist"), perSecond = 1.3f, size = new Vector2(6f, 11f), fall = new Vector2(0f, 0.02f),
                                wind = -0.35f, seconds = 11f, height = new Vector2(0.6f, 2f), alpha = 0.21f, order = -44
                            }
                        };
                        var dragonfly = Flock("Dragonfly", 1, 2, 9f, 0.9f, 2.4f, 2.4f, 0.5f, 0.8f);
                        dragonfly.framesPerSecond = 24f;
                        dragonfly.depth = 0f;
                        dragonfly.order = 1;
                        dragonfly.bob = 0.3f;
                        dragonfly.bobSpeed = 4f;
                        var bats = Flock("Bat", 3, 6, 14f, 3.8f, 6f, 2.6f, 0.6f, 0.5f);
                        bats.bob = 0.35f;
                        bats.bobSpeed = 5f;
                        land.passers = new[] { dragonfly, bats, plane };
                        break;
                    case "RockyMountains":
                        land.weather = new[]
                        {
                            new BiomeDefinition.Weather
                            {
                                name = "Rock dust", sprites = Flecks(9, 9, 10), perSecond = 7f, size = new Vector2(0.08f, 0.2f), fall = new Vector2(0.2f, 0.7f),
                                wind = -1.6f, sway = 0.3f, spin = 160f, seconds = 5f, height = new Vector2(0.8f, 7f), alpha = 0.4f, order = -30
                            },
                            new BiomeDefinition.Weather
                            {
                                name = "Low clouds", sprites = ChalkArt.Frames("Mist"), perSecond = 0.7f, size = new Vector2(7f, 13f), fall = new Vector2(0f, 0.01f),
                                wind = -0.7f, seconds = 14f, height = new Vector2(2.6f, 5f), alpha = 0.17f, order = -47
                            }
                        };
                        land.passers = new[]
                        {
                            Flock("Swift", 5, 10, 13f, 4f, 6.4f, 2.4f, 0.5f, 0.45f),
                            new BiomeDefinition.Passer
                            {
                                name = "Balloon", frames = ChalkArt.Frames("Balloon"), every = new Vector2(25f, 60f), height = new Vector2(4.6f, 5.4f),
                                speed = new Vector2(0.35f, 0.6f), scale = new Vector2(0.55f, 0.8f), depth = 0.85f, alpha = 0.5f, order = -49, bob = 0.2f, bobSpeed = 0.5f
                            },
                            plane
                        };
                        break;
                    case "IceMountains":
                        land.weather = new[]
                        {
                            new BiomeDefinition.Weather
                            {
                                name = "Snow", sprites = Flecks(0, 0, 1, 2), perSecond = 11f, size = new Vector2(0.14f, 0.3f), fall = new Vector2(0.8f, 1.5f),
                                wind = -0.7f, sway = 0.35f, spin = 50f, alpha = 0.85f, order = 31
                            },
                            new BiomeDefinition.Weather
                            {
                                name = "Snow far away", sprites = Flecks(0), perSecond = 26f, size = new Vector2(0.07f, 0.14f), fall = new Vector2(0.5f, 0.9f),
                                wind = -0.4f, sway = 0.25f, spin = 1f, alpha = 0.55f, order = -45
                            }
                        };
                        var geese = Flock("Goose", 5, 9, 16f, 4.6f, 5.6f, 1.6f, 0.55f, 0.5f);
                        geese.inFormation = true;
                        geese.spread = new Vector2(0.7f, 0.28f);
                        land.passers = new[]
                        {
                            geese,
                            new BiomeDefinition.Passer
                            {
                                name = "Northern lights", frames = ChalkArt.Frames("Aurora"), every = new Vector2(20f, 40f), height = new Vector2(3f, 3.6f),
                                speed = new Vector2(0.05f, 0.1f), scale = new Vector2(1.1f, 1.4f), depth = 1f, alpha = 0.42f, order = -58, bob = 0.1f,
                                bobSpeed = 0.7f, seconds = 18f
                            },
                            plane
                        };
                        break;
                }
                EditorUtility.SetDirty(land);
            }

            /// <summary>Runs once, on a project from before broken track took iron. Fuel lasts a fifth longer since then.</summary>
            private void HardenTheTrack(BiomeDefinition forest, GatherNodeDefinition tree, GatherNodeDefinition rock)
            {
                Balance.trackRepairCost = new[] { new ResourceAmount(Iron, 2), new ResourceAmount(Stone, 3) };
                for (int i = 0; i < Balance.notchBurn.Length; i++) Balance.notchBurn[i] = Mathf.Round(Balance.notchBurn[i] / 1.2f * 10000f) / 10000f;
                // Only so much fits into the first stretch, so one tree makes room for the rock.
                for (int i = 0; i < forest.nodes.Length; i++)
                {
                    if (forest.nodes[i].node == tree && forest.nodes[i].startingCount == 4) forest.nodes[i].startingCount = 3;
                    if (forest.nodes[i].node == rock && forest.nodes[i].startingCount == 3) forest.nodes[i].startingCount = 4;
                }
                var manager = Array.Find(Classes, crew => crew.name == "Manager");
                if (manager.description.StartsWith("Trades well")) manager.description = ManagerText;
                foreach (var changed in new Object[] { Balance, forest, manager }) EditorUtility.SetDirty(changed);
            }

            /// <summary>Runs once, on a project from before every shop had logs and the cowcatcher was mended with iron alone.</summary>
            private void SimplifyPrices()
            {
                Journey.staple = Log;
                Balance.trainRepairCost = new[] { new ResourceAmount(Iron, 2) };
                EditorUtility.SetDirty(Journey);
                EditorUtility.SetDirty(Balance);
            }

            /// <summary>
            /// Runs once, on a project from before there was a storage cart for each kind of goods. Coal leaves the game with it;
            /// its assets stay where they are, for the day it comes back.
            /// </summary>
            private void SortTheGoods(GatherNodeDefinition tree, GatherNodeDefinition rock)
            {
                Stone.maxStack = Iron.maxStack = 10;
                Gold.maxStack = 0;
                Stew.maxStack = 3;
                var willow = AssetDatabase.LoadAssetAtPath<GatherNodeDefinition>(Root + "Data/Willow.asset");
                foreach (var wood in new[] { tree, willow })
                {
                    wood.rareDrop = null;
                    wood.rareChance = 0f;
                    EditorUtility.SetDirty(wood);
                }
                foreach (var crew in Classes)
                {
                    if (crew.name == "Manager")
                    {
                        crew.specialties = crew.specialties.Union(new[] { ActionKind.Trade }).ToArray();
                        crew.description = ManagerText;
                    }
                    if (crew.name == "Miner")
                    {
                        crew.repairSpeed = 2f;
                        crew.description = MinerText;
                    }
                    EditorUtility.SetDirty(crew);
                }

                var carts = Journey.carts.ToDictionary(cart => cart.name);
                Journey.carts = new[] { LogCart(), MineralCart(), FoodCart(), carts["KitchenCart"], carts["WorkshopCart"], carts["ForgeCart"] };
                KeepPlanks(carts["WorkshopCart"]);
                carts["ForgeCart"].recipes = new[] { Makes(Steel, 1, new ResourceAmount(Iron, 2)) };
                foreach (var cart in Journey.carts) EditorUtility.SetDirty(cart);
                AssetDatabase.DeleteAsset(Root + "Data/StorageCart.asset");

                foreach (var shop in Journey.shops) shop.goods = shop.goods.Where(good => good.name != "Coal").ToArray();
                foreach (var biome in Journey.biomes)
                {
                    // Rock takes the place of the seams, so that there are as many trees as before.
                    for (int i = 0; i < biome.nodes.Length; i++)
                        if (biome.nodes[i].node.name == "CoalSeam") biome.nodes[i].node = rock;
                    if (biome.name == "RockyMountains") biome.arrival = RockyText;
                    if (biome.name == "IceMountains") biome.arrival = IceText;
                    EditorUtility.SetDirty(biome);
                }
                foreach (string name in new[] { "GiantTree", "Cave" })
                {
                    var secret = AssetDatabase.LoadAssetAtPath<SecretDefinition>(Root + $"Data/{name}.asset");
                    foreach (var chest in secret.chests)
                        for (int i = 0; i < chest.extras.Length; i++)
                            if (chest.extras[i].resource.name == "Coal") chest.extras[i].resource = Stone;
                    EditorUtility.SetDirty(secret);
                }
                foreach (var changed in new Object[] { Stone, Iron, Gold, Stew, Journey }) EditorUtility.SetDirty(changed);
            }

            private const string RockyText = "iron in every vein, but loose track", IceText = "frozen rocks, and hungry wolves";

            private CartDefinition LogCart() => Storage("LogCart", "Log cart", "stores logs and planks", c =>
            {
                c.stores = new[] { Log, Plank };
                c.displays = new[]
                {
                    // A pile six logs wide, and planks behind the post.
                    Shows(Log, 1, 1f, ChalkArt.Frames("LogEnd"), Enumerable.Range(0, 5).SelectMany(row => Enumerable.Range(0, 6 - row)
                        .Select(i => new Vector2(0.46f + 0.2f * row + 0.4f * i, LowerFloor + 0.2f + row * 0.345f))).ToArray()),
                    Shows(Plank, 4, 1f, ChalkArt.Frames("LeaningPlank"), Row(5, 2.98f, 0.26f, LowerFloor))
                };
            }, new ResourceAmount(Log, 3));

            private CartDefinition MineralCart() => Storage("MineralCart", "Mineral cart", "stores stone, iron, gold and steel", c =>
            {
                c.stores = new[] { Stone, Iron, Gold, Steel };
                c.displays = c.stores.Select((resource, i) => Shows(resource, 4, 0.62f, new[] { resource.icon },
                    Row(3, 0.33f + i * 1.115f, 0.33f, LowerFloor + 0.22f).Concat(Row(2, 0.5f + i * 1.115f, 0.33f, LowerFloor + 0.5f)).ToArray())).ToArray();
            }, new ResourceAmount(Log, 2), new ResourceAmount(Stone, 2));

            private CartDefinition FoodCart() => Storage("FoodCart", "Food cart", "stores everything to eat", c =>
            {
                c.stores = new[] { Berry, Mushroom, Fruit, Meat, Roast, Stew };
                c.displays = c.stores.Select((resource, i) => Shows(resource, 7, 0.68f, new[] { resource.icon },
                    Row(3, 0.45f + i % 3 * 1.487f, 0.41f, LowerFloor + (i < 3 ? 1.14f : 0.24f)))).ToArray();
            }, new ResourceAmount(Log, 3));

            private static CartDefinition Storage(string asset, string name, string description, Action<CartDefinition> setup,
                params ResourceAmount[] materials) => Cart(asset, name, description, 8, materials, c =>
            {
                c.hasRoof = false;
                c.workplace = name.ToLowerInvariant();
                c.workplaceX = 2.4f;
                c.motion = CharacterMotion.Gather;
                c.extraStorage = 20;
                setup(c);
            });

            /// <summary>Planks lean against the wall of the workshop until somebody needs them. Logs lie in front of them until they are sawn.</summary>
            private void KeepPlanks(CartDefinition workshop)
            {
                workshop.keepsOutput = true;
                workshop.displays = new[]
                {
                    Shows(Plank, 1, 1f, ChalkArt.Frames("LeaningPlank"), Row(10, 0.3f, 0.19f, LowerFloor)),
                    // Ten of them: four, three, two and one.
                    Shows(Log, 1, 0.8f, ChalkArt.Frames("LogEnd"), Enumerable.Range(0, 4).SelectMany(row =>
                        Row(4 - row, 0.45f + 0.16f * row, 0.32f, LowerFloor + 0.17f + row * 0.276f)).ToArray())
                };
            }

            private static GoodsDisplay Shows(ResourceDefinition resource, int each, float scale, Sprite[] sprites, Vector2[] spots) =>
                new GoodsDisplay { resource = resource, each = each, scale = scale, sprites = sprites, spots = spots };

            private static Vector2[] Row(int count, float x, float step, float y) =>
                Enumerable.Range(0, count).Select(i => new Vector2(x + i * step, y)).ToArray();

            /// <summary>
            /// Runs once, on a project from before the layered backdrops: everybody needs a set number of hits, whatever
            /// the animal, so health is a number that all of those divide.
            /// </summary>
            private void Rebalance()
            {
                foreach (var biome in Journey.biomes)
                {
                    biome.backdrops = Backdrops(biome.name);
                    EditorUtility.SetDirty(biome);
                }
                foreach (var crew in Classes)
                {
                    if (crew.name == "Lumberjack") crew.hitsPerEnemy = 4;
                    if (crew.canShoot) Sharpen(crew);
                    crew.animations.clips = ChalkArt.Clips(crew.name);
                    EditorUtility.SetDirty(crew);
                    EditorUtility.SetDirty(crew.animations);
                }
                var spider = AssetDatabase.LoadAssetAtPath<CreatureDefinition>(Root + "Data/Spider.asset");
                foreach (var (creature, health, work) in new[] { (wolf, 12, 4), (spider, 12, 2), (deer, 2, 2), (rabbit, 2, 1), (bird, 1, 1) })
                {
                    creature.maxHealth = health;
                    creature.huntWork = work;
                    EditorUtility.SetDirty(creature);
                }
                var storage = AssetDatabase.LoadAssetAtPath<CartDefinition>(Root + "Data/StorageCart.asset");
                if (storage.extraStorage == 10) storage.extraStorage = 20; // As much as engine and cart held together.
                EditorUtility.SetDirty(storage);
            }

            private static void Sharpen(CharacterClassDefinition hunter)
            {
                hunter.hitsPerEnemy = 2;
                hunter.hitsPerAnimal = 1;
            }

            private static Sprite[] Backdrops(string biome) =>
                new[] { ChalkArt.Get(biome + "Far"), ChalkArt.Get(biome + "Mid"), ChalkArt.Get(biome + "Near") };

            /// <summary>Runs once, also on a project from before there were secrets, jobs and hired hands.</summary>
            private void AddSecretsAndJobs()
            {
                var spider = Animal("Spider", 12, 2, new Vector2(1.1f, 0.7f), 1f, 3.4f, 5.5f, c =>
                {
                    c.drop = new ResourceAmount(Gold, 2);
                    c.biteDamage = 1;
                    c.leapRange = 1.8f;
                    c.hisses = true;
                    c.huntWork = 2;
                    c.idle = Frames("Spider", 0, 12, 9f);
                    c.walk = Frames("Spider", 12, 10, 14f);
                    c.run = Frames("Spider", 12, 10, 24f);
                    c.crouch = Frames("Spider", 22, 5, 9f);
                    c.leap = Frames("Spider", 27, 6, 14f);
                });
                // Positions as drawn in Tools/ChalkArt.
                Tree("GiantTree", "That giant tree... are those vines hiding a way in?", 0, "golden acorn", 16, s =>
                {
                    s.floors = new[] { Floor(-3.6f, 3.4f, 6.4f), Floor(-4f, 0.9f, 9.6f) };
                    s.ladders = new[] { Ladder(0f, 0f, 6.4f), Ladder(-2.6f, 6.4f, 9.6f) };
                    s.chests = new[]
                    {
                        Chest(2.3f, 6.4f, 3, 6, new ResourceAmount(Berry, 2), new ResourceAmount(Log, 2)), Treasure(-0.7f, 9.6f)
                    };
                });
                Hollow("Cave", "A boulder blocks a cave. Something glitters behind it...", 3, "crystal heart", 24, s =>
                {
                    s.floors = new[] { Floor(-4.8f, 4.8f, -4.2f), Floor(-5.4f, 5f, -7.4f) };
                    s.ladders = new[] { Ladder(0f, -4.2f, 0f), Ladder(4f, -7.4f, -4.2f) };
                    s.walls = new[]
                    {
                        // Rock around the first shaft, then left and right of the upper room.
                        Rect.MinMaxRect(-6.1f, -1.75f, -0.6f, -0.3f), Rect.MinMaxRect(0.6f, -1.75f, 6.1f, -0.3f),
                        Rect.MinMaxRect(-6.6f, -4.9f, -4.8f, -1.75f), Rect.MinMaxRect(4.8f, -4.9f, 6.1f, -1.75f),
                        // Between the rooms, open at the second shaft.
                        Rect.MinMaxRect(-4.8f, -4.9f, 3.4f, -4.2f), Rect.MinMaxRect(4.6f, -4.9f, 4.8f, -4.2f),
                        // Around the lower room.
                        Rect.MinMaxRect(-6.6f, -8.4f, -5.4f, -4.9f), Rect.MinMaxRect(5f, -8.4f, 6.1f, -4.9f),
                        Rect.MinMaxRect(-5.4f, -8.4f, 5f, -7.4f)
                    };
                    s.chests = new[]
                    {
                        Chest(-3.8f, -4.2f, 4, 7, new ResourceAmount(Stone, 2)),
                        Chest(0.6f, -7.4f, 5, 9, new ResourceAmount(Iron, 2)), Treasure(-4.3f, -7.4f)
                    };
                    s.guards = new[] { Guard(spider, -3f, -4.2f, -4.2f, 4.2f), Guard(spider, -2.2f, -7.4f, -4.8f, 4.4f) };
                });

                if (Journey.quests.Length == 0)
                    Journey.quests = new[]
                    {
                        Quest("Delivery", QuestKind.Bring, 4, 7),
                        Quest("HuntingParty", QuestKind.Hunt, 5, 8, q =>
                        {
                            q.goldForWork = 1.5f;
                            q.size = new Vector2(2f, 5f);
                            q.creatures = new[] { rabbit, bird, deer, wolf };
                        }),
                        Quest("Passenger", QuestKind.Escort, 9, 13)
                    };
                if (Journey.hands.Length == 0) Journey.hands = Classes;
                EditorUtility.SetDirty(Journey);
                foreach (var crew in Classes)
                {
                    if (crew.animations.Find(CharacterMotion.Climb) != null) continue;
                    crew.animations.clips = crew.animations.clips
                        .Concat(ChalkArt.Clips(crew.name).Where(clip => clip.motion == CharacterMotion.Climb)).ToArray();
                    EditorUtility.SetDirty(crew.animations);
                }
            }

            /// <summary>Runs once, also on a project from before a land had more than one secret and before treasures lay in the open.</summary>
            private void AddMoreSecrets()
            {
                var spider = AssetDatabase.LoadAssetAtPath<CreatureDefinition>(Root + "Data/Spider.asset");
                var giantTree = AssetDatabase.LoadAssetAtPath<SecretDefinition>(Root + "Data/GiantTree.asset");
                var cave = AssetDatabase.LoadAssetAtPath<SecretDefinition>(Root + "Data/Cave.asset");
                giantTree.relicArt = ChalkArt.Frames("Relic")[0];
                cave.relicArt = ChalkArt.Frames("Relic")[3];
                // Positions as drawn in Tools/ChalkArt.
                var treeHouse = Tree("TreeHouse", "Somebody lives up in that tree... or used to. Vines cover the way in", 1, "golden egg", 16, s =>
                {
                    s.floors = new[] { Floor(-3.4f, 4.2f, 5f), Floor(-2.6f, 4.3f, 8.4f) };
                    s.ladders = new[] { Ladder(0f, 0f, 5f), Ladder(-1.8f, 5f, 8.4f) };
                    s.chests = new[]
                    {
                        Chest(2.6f, 5f, 4, 7, new ResourceAmount(Plank, 2)), Chest(-2.9f, 5f, 0, 2, new ResourceAmount(Berry, 3)), Treasure(2.3f, 8.5f)
                    };
                });
                var twinTrees = Tree("TwinTrees", "Two giant trees, and a bridge between them. Vines cover the way up", 2, "drop of amber", 18, s =>
                {
                    s.floors = new[] { Floor(-3f, 6.6f, 5.8f), Floor(1.9f, 7.4f, 9f) };
                    s.ladders = new[] { Ladder(0f, 0f, 5.8f), Ladder(4.6f, 5.8f, 9f) };
                    s.chests = new[]
                    {
                        Chest(-2.2f, 5.8f, 2, 5, new ResourceAmount(Log, 3)), Chest(6f, 5.8f, 3, 5, new ResourceAmount(Berry, 2)), Treasure(2.5f, 9f)
                    };
                });
                var mine = Hollow("OldMine", "An old mine. A boulder has come down in front of it...", 4, "giant nugget", 24, s =>
                {
                    Dig(s, new[] { Room(-5.4f, 5.4f, -3.6f, -1.4f), Room(-5.4f, -1f, -6.8f, -4.4f), Room(1f, 5.4f, -6.8f, -4.4f) },
                        Ladder(0f, -3.6f, 0f), Ladder(-4.4f, -6.8f, -3.6f), Ladder(4.4f, -6.8f, -3.6f));
                    s.chests = new[]
                    {
                        Chest(-4.6f, -3.6f, 2, 5, new ResourceAmount(Stone, 3)), Chest(-1.9f, -6.8f, 4, 7, new ResourceAmount(Iron, 3)),
                        Treasure(1.8f, -6.8f)
                    };
                    s.guards = new[] { Guard(spider, 3.2f, -3.6f, -4.6f, 4.6f), Guard(spider, 2.4f, -6.8f, 1.6f, 4.8f) };
                });
                var grotto = Hollow("Grotto", "Crystals grow around that boulder. What is behind it?", 5, "golden fossil", 28, s =>
                {
                    Dig(s, new[] { Room(-5.2f, 1.4f, -3.9f, -1.5f), Room(-5.2f, 2.6f, -7f, -4.7f), Room(-2f, 5.4f, -10.1f, -7.8f) },
                        Ladder(0f, -3.9f, 0f), Ladder(-4.2f, -7f, -3.9f), Ladder(1.6f, -10.1f, -7f));
                    s.chests = new[]
                    {
                        Chest(-2f, -3.9f, 3, 5, new ResourceAmount(Stone, 2)), Chest(-0.2f, -7f, 4, 7, new ResourceAmount(Iron, 2)),
                        Treasure(4.1f, -10.1f)
                    };
                    s.guards = new[]
                    {
                        Guard(spider, -3f, -3.9f, -4.6f, 0.8f), Guard(spider, 0.4f, -7f, -4.6f, 2f), Guard(spider, 3.6f, -10.1f, -1.4f, 4.8f)
                    };
                });
                foreach (var biome in Journey.biomes)
                {
                    if (biome.name == "Forest") biome.secrets = new[] { giantTree, treeHouse, twinTrees };
                    else if (biome.name == "RockyMountains") biome.secrets = new[] { cave, mine, grotto };
                    else continue;
                    EditorUtility.SetDirty(biome);
                }
                EditorUtility.SetDirty(giantTree);
                EditorUtility.SetDirty(cave);
            }

            private static SecretDefinition Tree(string asset, string clue, int relic, string relicName, int relicGold, Action<SecretDefinition> setup) =>
                Secret(asset, clue, relic, relicName, relicGold, s =>
                {
                    s.doorName = "thick vines";
                    s.doorVerb = "cut";
                    s.doorAction = ActionKind.Chop;
                    s.opened = "The way into the tree is free. Climb with [W]";
                    setup(s);
                });

            private static SecretDefinition Hollow(string asset, string clue, int relic, string relicName, int relicGold, Action<SecretDefinition> setup) =>
                Secret(asset, clue, relic, relicName, relicGold, s =>
                {
                    s.doorName = "boulder";
                    s.doorVerb = "break";
                    s.doorAction = ActionKind.Mine;
                    s.doorStages = ChalkArt.Frames("Plug");
                    s.opened = "The way down is open. Climb down with [S]";
                    setup(s);
                });

            private static SecretDefinition Secret(string asset, string clue, int relic, string relicName, int relicGold, Action<SecretDefinition> setup) =>
                Data<SecretDefinition>(asset, s =>
                {
                    s.displayName = ObjectNames.NicifyVariableName(asset);
                    s.art = ChalkArt.Get(asset);
                    s.clue = clue;
                    s.relicArt = ChalkArt.Frames("Relic")[relic];
                    s.relicName = relicName;
                    s.relicGold = relicGold;
                    setup(s);
                });

            private static Rect Room(float left, float right, float floor, float ceiling) => Rect.MinMaxRect(left, floor, right, ceiling);

            /// <summary>Rooms with rock all around them, open where a ladder goes through.</summary>
            private static void Dig(SecretDefinition secret, Rect[] rooms, params SecretDefinition.Ladder[] ladders)
            {
                const float thick = 0.7f, side = 1.2f, shaft = 0.6f;
                var walls = new List<Rect>();
                void Slab(Rect room, float bottom, float top)
                {
                    float from = room.xMin - side;
                    foreach (var ladder in ladders.Where(l => l.bottom < bottom && l.top > bottom && l.x > room.xMin && l.x < room.xMax).OrderBy(l => l.x))
                    {
                        walls.Add(Rect.MinMaxRect(from, bottom, ladder.x - shaft, top));
                        from = ladder.x + shaft;
                    }
                    walls.Add(Rect.MinMaxRect(from, bottom, room.xMax + side, top));
                }
                foreach (var room in rooms)
                {
                    walls.Add(Rect.MinMaxRect(room.xMin - side, room.yMin, room.xMin, room.yMax));
                    walls.Add(Rect.MinMaxRect(room.xMax, room.yMin, room.xMax + side, room.yMax));
                    Slab(room, room.yMin - thick, room.yMin);
                    Slab(room, room.yMax, room.yMax > -2f ? -0.3f : room.yMax + 0.6f);
                }
                secret.floors = rooms.Select(room => Floor(room.xMin, room.xMax, room.yMin)).ToArray();
                secret.walls = walls.ToArray();
                secret.ladders = ladders;
            }

            private static SecretDefinition.Guard Guard(CreatureDefinition creature, float x, float y, float left, float right) =>
                new SecretDefinition.Guard { creature = creature, x = x, y = y, left = left, right = right };

            private static SecretDefinition.Chest Treasure(float x, float y) =>
                new SecretDefinition.Chest { x = x, y = y, relic = true, extras = Array.Empty<ResourceAmount>() };

            private static SecretDefinition.Floor Floor(float left, float right, float y) =>
                new SecretDefinition.Floor { left = left, right = right, y = y };

            private static SecretDefinition.Ladder Ladder(float x, float bottom, float top) =>
                new SecretDefinition.Ladder { x = x, bottom = bottom, top = top };

            private static SecretDefinition.Chest Chest(float x, float y, int minGold, int maxGold, params ResourceAmount[] extras) =>
                new SecretDefinition.Chest { x = x, y = y, minGold = minGold, maxGold = maxGold, extras = extras };

            private static QuestDefinition Quest(string asset, QuestKind kind, int minGold, int maxGold, Action<QuestDefinition> setup = null) =>
                Data<QuestDefinition>(asset, q =>
                {
                    q.displayName = ObjectNames.NicifyVariableName(asset);
                    q.kind = kind;
                    q.gold = new Vector2Int(minGold, maxGold);
                    setup?.Invoke(q);
                });

            private void Upgrades(GameBalance b)
            {
                b.trackRepairUpgrade = new[] { new ResourceAmount(Plank, 2) };
                b.trainRepairUpgrade = new[] { new ResourceAmount(Steel, 1) };
            }

            private static void Promote(CharacterClassDefinition manager)
            {
                manager.specialties = manager.specialties.Union(new[] { ActionKind.Trade }).ToArray();
                manager.takesAll = new[] { ActionKind.Forage };
                manager.haggles = true;
                manager.attackMotion = CharacterMotion.Cane;
            }

            /// <summary>Runs once, on a project from before there were stations. Values that were tuned by hand stay as they are.</summary>
            private void CatchUp(BiomeDefinition forest, GatherNodeDefinition rock, GatherNodeDefinition bush)
            {
                static bool Is(float value, float old) => Mathf.Abs(value - old) < 0.001f;

                foreach (var (resource, worth) in new[] { (Log, 2), (Stone, 2), (Iron, 4), (Berry, 2), (Meat, 3), (Roast, 5) })
                    if (resource.goldValue == 0) resource.goldValue = worth;
                if (Gold.maxStack == 20) Gold.maxStack = 99;
                if (rock.rareAmount == 1) rock.rareAmount = 3;
                if (bush.verb == "pick a berry") bush.verb = "pick berries";
                if (Balance.trackRepairUpgrade.Length == 0) Upgrades(Balance);
                if (Is(wolf.crouchSeconds, 0.6f)) wolf.crouchSeconds = 0.9f;

                if (Is(forest.fillChance, 0.6f)) forest.fillChance = 0.36f;
                for (int i = 0; i < forest.creatures.Length; i++)
                {
                    float chance = forest.creatures[i].chance;
                    forest.creatures[i].chance = Is(chance, 0.5f) ? 0.375f : Is(chance, 0.4f) ? 0.3f : Is(chance, 0.35f) ? 0.26f : chance;
                }
                Dress(forest, "Forest", 0, "wood, game and berries");

                var manager = Array.Find(Classes, c => c.name == "Manager");
                if (manager.attackMotion == CharacterMotion.None) Promote(manager);
                if (manager.description.StartsWith("Quests, hiring")) manager.description = ManagerText;
                if (manager.animations.Find(CharacterMotion.Cane) == null) manager.animations.clips = ChalkArt.Clips("Manager");
                var miner = Array.Find(Classes, c => c.name == "Miner");
                if (miner.takesAll.Length == 0) miner.takesAll = new[] { ActionKind.Mine };
                if (miner.description.StartsWith("Mines rocks and repairs")) miner.description = MinerText;

                foreach (var changed in new Object[]
                    { Log, Stone, Iron, Berry, Meat, Roast, Gold, rock, bush, Balance, wolf, forest, manager, manager.animations, miner })
                    EditorUtility.SetDirty(changed);
            }

            private void Plan(JourneyDefinition journey, BiomeDefinition forest, GatherNodeDefinition rock, GatherNodeDefinition bush)
            {
                var stone = new ResourceAmount(Stone, 1);
                var iron = new ResourceAmount(Iron, 1);
                var sandstone = Rock("Sandstone", "Sandstone", Gold, 0.35f, 3, stone, iron);
                var vein = Rock("IronVein", "Iron vein", Gold, 0.15f, 3, stone, new ResourceAmount(Iron, 2));
                var frozen = Rock("IceRock", "Frozen rock", Gold, 0.15f, 3, stone, iron);
                var deadTree = Node("DeadTree", "Dead tree", "chop", ActionKind.Chop, 1.4f, 3.4f, null, 0f, 1, new ResourceAmount(Log, 1));
                var willow = Node("Willow", "Willow", "chop", ActionKind.Chop, 1.45f, 4.5f, null, 0f, 1, new ResourceAmount(Log, 2));
                var pine = Node("Pine", "Pine", "chop", ActionKind.Chop, 1.45f, 4.6f, null, 0f, 1, new ResourceAmount(Log, 2));
                var snowPine = Node("SnowPine", "Snowy pine", "chop", ActionKind.Chop, 1.45f, 4.6f, null, 0f, 1, new ResourceAmount(Log, 2));
                var cactus = Bush("Cactus", "Cactus", "pick fruit", Fruit);
                var mushrooms = Bush("Mushrooms", "Mushrooms", "pick mushrooms", Mushroom);

                journey.biomes = new[]
                {
                    forest,
                    Biome("Desert", 2, 0.35f, "little wood, but gold in the sandstone",
                        new[] { Spawn(deadTree, 3f, 3), Spawn(sandstone, 3f, 1), Spawn(cactus, 1.5f, 1) },
                        Lives(rabbit, 0.3f, 1, 0), Lives(bird, 0.2f, 1, 0), Lives(wolf, 0.3f, 1, 0)),
                    Biome("Swamp", 4, 0.5f, "mushrooms, and tracks that rot away",
                        new[] { Spawn(willow, 3.5f, 1), Spawn(rock, 1.5f, 0), Spawn(mushrooms, 3f, 1) },
                        Lives(bird, 0.4f, 2, 0), Lives(deer, 0.2f, 1, 0), Lives(wolf, 0.3f, 1, 0)),
                    Biome("RockyMountains", 6, 0.45f, RockyText,
                        new[] { Spawn(pine, 2f, 1), Spawn(vein, 3f, 1), Spawn(rock, 2.5f, 0), Spawn(bush, 1f, 1) },
                        Lives(rabbit, 0.25f, 1, 0), Lives(bird, 0.25f, 1, 0), Lives(deer, 0.15f, 1, 0), Lives(wolf, 0.35f, 1, 0)),
                    Biome("IceMountains", 8, 0.4f, IceText,
                        new[] { Spawn(snowPine, 2.5f, 1), Spawn(frozen, 2f, 0), Spawn(rock, 2.5f, 0), Spawn(bush, 0.7f, 1) },
                        Lives(rabbit, 0.25f, 1, 0), Lives(deer, 0.3f, 1, 0), Lives(wolf, 0.4f, 1, 0))
                };
                journey.currency = Gold;
                journey.staple = Log;
                journey.shops = new[]
                {
                    Shop("Lumber yard", Log, Plank), Shop("Quarry", Stone, Iron),
                    Shop("Food stall", Berry, Mushroom, Fruit, Roast, Stew), Shop("Smithy", Iron, Steel, Stone)
                };
                journey.carts = new[]
                {
                    LogCart(), MineralCart(), FoodCart(),
                    Cart("KitchenCart", "Kitchen cart", "cooks filling stews", 18, new[] { new ResourceAmount(Iron, 2) }, c =>
                    {
                        c.workplace = "stove";
                        c.verb = "cook stew";
                        c.action = ActionKind.Cook;
                        c.motion = CharacterMotion.Gather;
                        c.recipes = new[]
                        {
                            Makes(Stew, 1, new ResourceAmount(Meat, 1), new ResourceAmount(Berry, 1)),
                            Makes(Stew, 1, new ResourceAmount(Meat, 1), new ResourceAmount(Mushroom, 1)),
                            Makes(Stew, 1, new ResourceAmount(Meat, 1), new ResourceAmount(Fruit, 1))
                        };
                    }),
                    Cart("WorkshopCart", "Workshop cart", "saws logs into planks", 18, new[] { new ResourceAmount(Iron, 2) }, c =>
                    {
                        c.workplace = "saw";
                        c.verb = "saw planks";
                        c.action = ActionKind.Chop;
                        c.recipes = new[] { Makes(Plank, 2, new ResourceAmount(Log, 1)) };
                        KeepPlanks(c);
                    }),
                    Cart("ForgeCart", "Forge cart", "turns iron into steel", 24, new[] { new ResourceAmount(Stone, 4) }, c =>
                    {
                        c.workplace = "anvil";
                        c.workplaceX = 2.2f;
                        c.verb = "forge steel";
                        c.action = ActionKind.Mine;
                        c.recipes = new[] { Makes(Steel, 1, new ResourceAmount(Iron, 2)) };
                    })
                };
            }

            private static Recipe Makes(ResourceDefinition output, int amount, params ResourceAmount[] inputs) =>
                new Recipe { inputs = inputs, output = new ResourceAmount(output, amount) };

            private static JourneyDefinition.Shop Shop(string name, params ResourceDefinition[] goods) =>
                new JourneyDefinition.Shop { displayName = name, goods = goods };

            private static CartDefinition Cart(string asset, string name, string description, int gold, ResourceAmount[] materials,
                Action<CartDefinition> setup) => Data<CartDefinition>(asset, c =>
            {
                c.displayName = name;
                c.description = description;
                c.sprite = ChalkArt.Get(asset);
                c.gold = gold;
                c.materials = materials;
                setup(c);
            });

            private static BiomeDefinition Biome(string asset, int firstDecor, float breakChance, string arrival,
                BiomeDefinition.NodeSpawn[] nodes, params BiomeDefinition.CreatureSpawn[] creatures) => Data<BiomeDefinition>(asset, b =>
            {
                b.displayName = ObjectNames.NicifyVariableName(asset);
                b.earlySegments = 0;
                b.brokenTrackChance = breakChance;
                b.nodes = nodes;
                b.creatures = creatures;
                Dress(b, asset, firstDecor, arrival);
            });

            private static void Dress(BiomeDefinition biome, string land, int firstDecor, string arrival)
            {
                biome.backdrops = Backdrops(land);
                biome.decor = ChalkArt.Frames("Decor", firstDecor, 2);
                biome.arrival = arrival;
            }

            private const string HunterText = "Hunts with a bow.\nCooks meat for free.";

            private void TameAnimals()
            {
                rabbit = Animal("Rabbit", 2, 1, new Vector2(0.55f, 0.5f), 0.9f, 5.6f, 4.5f, c =>
                {
                    c.idle = Frames("Rabbit", 0, 16, 8f);
                    c.walk = Frames("Rabbit", 16, 10, 8f);
                    c.run = Frames("Rabbit", 16, 10, 20f);
                });
                bird = Animal("Bird", 1, 1, new Vector2(0.5f, 0.45f), 0f, 3.6f, 3.6f, c =>
                {
                    c.climbSpeed = 2.4f;
                    c.roamRange = 0f;
                    c.idle = Frames("Bird", 0, 16, 9f);
                    c.run = Frames("Bird", 16, 8, 20f);
                });
                deer = Animal("Deer", 2, 2, new Vector2(1.3f, 1.25f), 0.8f, 6f, 6.5f, c =>
                {
                    c.huntWork = 2;
                    c.idle = Frames("Deer", 0, 20, 7f);
                    c.walk = Frames("Deer", 20, 12, 12f);
                    c.run = Frames("Deer", 32, 10, 16f);
                });
                wolf = Animal("Wolf", 12, 1, new Vector2(1.4f, 0.95f), 1f, 4.3f, 8f, c =>
                {
                    c.biteDamage = 1;
                    c.huntWork = 4;
                    c.idle = Frames("Wolf", 0, 12, 8f);
                    c.walk = Frames("Wolf", 12, 12, 13f);
                    c.run = Frames("Wolf", 24, 10, 16f);
                    c.crouch = Frames("Wolf", 34, 5, 9f);
                    c.leap = Frames("Wolf", 39, 6, 10f);
                });
            }

            private static BiomeDefinition.CreatureSpawn Lives(CreatureDefinition creature, float chance, int upTo, int first) =>
                new BiomeDefinition.CreatureSpawn { creature = creature, chance = chance, upTo = upTo, firstSegment = first };

            private static CreatureDefinition.Clip Frames(string sheet, int first, int count, float speed) =>
                new CreatureDefinition.Clip { frames = ChalkArt.Frames(sheet, first, count), framesPerSecond = speed };

            private CreatureDefinition Animal(string asset, int health, int meat, Vector2 size, float walk, float run, float notice,
                Action<CreatureDefinition> setup) => Data<CreatureDefinition>(asset, c =>
            {
                c.displayName = asset;
                c.maxHealth = health;
                c.drop = new ResourceAmount(Meat, meat);
                c.size = size;
                c.walkSpeed = walk;
                c.runSpeed = run;
                c.noticeRange = notice;
                setup(c);
            });

            private static BiomeDefinition.NodeSpawn Spawn(GatherNodeDefinition node, float weight, int early, int late, int start) =>
                new BiomeDefinition.NodeSpawn
                {
                    node = node, weight = weight, guaranteedEarly = early, guaranteedLate = late, startingCount = start
                };

            /// <summary>The same count from the first segment of the biome to the last.</summary>
            private static BiomeDefinition.NodeSpawn Spawn(GatherNodeDefinition node, float weight, int guaranteed) =>
                Spawn(node, weight, guaranteed, guaranteed, guaranteed);

            private static ResourceDefinition Food(string asset, string name, int worth, int restores, Action<ResourceDefinition> setup = null) =>
                Resource(asset, worth, r =>
                {
                    r.displayName = name;
                    r.energyRestored = restores;
                    r.healthRestored = restores;
                    setup?.Invoke(r);
                });

            private static GatherNodeDefinition Rock(string asset, string name, ResourceDefinition rare, float rareChance, int rareAmount,
                params ResourceAmount[] drops) =>
                Node(asset, name, "mine", ActionKind.Mine, 1.65f, 1.75f, rare, rareChance, rareAmount, drops);

            private static GatherNodeDefinition Bush(string asset, string name, string verb, ResourceDefinition fruit) =>
                Node(asset, name, verb, ActionKind.Forage, 1.45f, 1.75f, null, 0f, 1, new ResourceAmount(fruit, 2));

            private static ResourceDefinition Resource(string asset, int worth, Action<ResourceDefinition> setup = null) =>
                Data<ResourceDefinition>(asset, r =>
                {
                    r.displayName = asset;
                    r.icon = ChalkArt.Get(asset);
                    r.tint = Color.white;
                    r.goldValue = worth;
                    setup?.Invoke(r);
                });

            private static GatherNodeDefinition Node(string asset, string name, string verb, ActionKind action, float reach,
                float promptHeight, ResourceDefinition rare, float rareChance, int rareAmount, params ResourceAmount[] drops) => Data<GatherNodeDefinition>(asset, n =>
            {
                n.displayName = name;
                n.verb = verb;
                n.action = action;
                n.reach = reach;
                n.promptHeight = promptHeight;
                n.drops = drops;
                n.rareDrop = rare;
                n.rareChance = rareChance;
                n.rareAmount = rareAmount;
                // One set of frames per resource that is left. Plants also have frames for being brushed against.
                int taps = n.TotalDrops, sets = Math.Min(taps, 2), each = ChalkArt.Frames(asset).Length / sets;
                int rustle = action == ActionKind.Forage ? 10 : 0;
                n.stages = Enumerable.Range(0, sets).Select(i => Stage(asset, i * each, each - rustle, rustle)).ToArray();
            });

            private static GatherNodeDefinition.Stage Stage(string sheet, int first, int idle, int rustle = 0) =>
                new GatherNodeDefinition.Stage
                {
                    idle = ChalkArt.Frames(sheet, first, idle),
                    rustle = ChalkArt.Frames(sheet, first + idle, rustle)
                };

            private static CharacterClassDefinition Class(string asset, string description, Color accent,
                Action<CharacterClassDefinition> setup = null, params ActionKind[] specialties)
            {
                var animations = Data<CharacterAnimations>(asset + "Animations", a => a.clips = ChalkArt.Clips(asset));
                return Data<CharacterClassDefinition>(asset, c =>
                {
                    c.displayName = asset;
                    c.description = description;
                    c.animations = animations;
                    c.portrait = ChalkArt.Get(asset + "Portrait");
                    c.accent = accent;
                    c.specialties = specialties;
                    setup?.Invoke(c);
                });
            }

            private static T Data<T>(string name, Action<T> setup) where T : ScriptableObject =>
                LoadOrCreate(Root + "Data/" + name + ".asset", () =>
                {
                    var asset = ScriptableObject.CreateInstance<T>();
                    setup(asset);
                    return asset;
                });
        }

        /// <summary>One entry per sound, using Audio/Name.wav and any variations Audio/Name_2.wav and up.</summary>
        private static SoundBank BuildSoundBank()
        {
            var bank = LoadOrCreate(Root + "Data/SoundBank.asset", ScriptableObject.CreateInstance<SoundBank>);
            // Sounds that are already there keep their clips and volume.
            bank.entries = bank.entries.Where(entry => entry.clips.Length > 0).ToArray();
            var missing = Enum.GetValues(typeof(Sound)).Cast<Sound>().Where(sound => bank.Find(sound) == null).ToArray();
            if (missing.Length == 0) return bank;
            bank.entries = bank.entries.Concat(missing.Select(sound => new SoundBank.Entry
            {
                name = sound.ToString(),
                sound = sound,
                clips = new[] { "", "_2", "_3" }
                    .Select(take => LoadClip($"{Root}Audio/{sound}{take}"))
                    .Where(clip => clip != null).ToArray(),
                volume = SoundBank.DefaultVolume(sound),
                pitchVariation = SoundBank.VariesInPitch(sound) ? 0.07f : 0f
            })).ToArray();
            EditorUtility.SetDirty(bank);
            return bank;
        }

        private static AudioClip LoadClip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path + ".wav");
            if (clip != null || !(AssetImporter.GetAtPath(path + ".ogg") is AudioImporter importer)) return clip;
            // Kept in memory, so that the two layers of a tune start on the same tick.
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.preloadAudioData = true;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path + ".ogg");
        }

        // ---------------------------------------------------------------- prefabs

        private static T LoadOrCreate<T>(string path, Func<T> create) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static GameObject SavePrefab(GameObject instance)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, Root + "Prefabs/" + instance.name + ".prefab");
            Object.DestroyImmediate(instance);
            return prefab;
        }

        private static SpriteRenderer Sprite(string name, Transform parent, Sprite sprite, int order, float x = 0, float y = 0)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localPosition = new Vector3(x, y, 0f);
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static GameObject BuildNodePrefab()
        {
            var root = new GameObject("GatherNode");
            var art = Sprite("Art", root.transform, ChalkArt.Get("Tree"), 10, 0f, LineThickness - HalfPlayer);
            Wire(root.AddComponent<GatherNode>(), ("art", art.transform), ("spriteRenderer", art));
            return SavePrefab(root);
        }

        private static GameObject BuildPickupPrefab()
        {
            var root = new GameObject("Pickup") { layer = PickupLayer };
            var body = root.AddComponent<Rigidbody2D>();
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.linearDamping = 0.8f;
            var hull = root.AddComponent<CircleCollider2D>();
            hull.radius = 0.16f;
            hull.excludeLayers = 1 << PlayerLayer | 1 << TrainLayer | 1 << PickupLayer;
            var art = Sprite("Art", root.transform, ChalkArt.Get("Log"), 25);
            var pickup = root.AddComponent<Pickup>();
            Wire(pickup, ("spriteRenderer", art), ("body", body), ("hull", hull));
            WireMask(pickup, "throughAbove", hull.excludeLayers);
            WireMask(pickup, "throughBelow", hull.excludeLayers | 1 << GroundLayer);
            return SavePrefab(root);
        }

        private static GameObject BuildBrokenTrackPrefab()
        {
            var root = new GameObject("BrokenTrack");
            var art = Sprite("Art", root.transform, ChalkArt.Get("BrokenTrack"), 5, 0f, -HalfPlayer);
            var warning = Sprite("Warning", root.transform, ChalkArt.Get("Warning"), 12, 0f, 0.35f);
            Wire(root.AddComponent<BrokenTrack>(), ("spriteRenderer", art), ("warning", warning));
            SetReach(root.GetComponent<BrokenTrack>(), 1.3f, 1.2f);
            return SavePrefab(root);
        }

        private static GameObject BuildArrowPrefab()
        {
            var root = new GameObject("Arrow") { layer = PickupLayer };
            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = RunSession.ArrowGravity / 9.81f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var tip = root.AddComponent<CircleCollider2D>();
            tip.isTrigger = true;
            tip.radius = 0.04f;
            var art = Sprite("Art", root.transform, ChalkArt.Get("Arrow"), 28);
            var arrow = root.AddComponent<Arrow>();
            Wire(arrow, ("body", body), ("spriteRenderer", art), ("tip", tip));
            WireMask(arrow, "throughAbove", ~(1 << GroundLayer | 1 << SecretLayer));
            WireMask(arrow, "throughBelow", ~(1 << SecretLayer));
            return SavePrefab(root);
        }

        private static SpriteRenderer BuildDecorPrefab() =>
            SavePrefab(Sprite("Decor", null, ChalkArt.Get("Decor"), 2).gameObject).GetComponent<SpriteRenderer>();

        private static GameObject BuildCreaturePrefab()
        {
            var art = Sprite("Creature", null, ChalkArt.Get("Rabbit"), 12);
            var shadow = Sprite("Shadow", art.transform, ChalkArt.Get("Shadow"), 26);
            var loot = Sprite("Loot", art.transform, ChalkArt.Get("Log"), 28, 0f, -0.2f);
            loot.transform.localScale = Vector3.one * 0.75f;
            shadow.enabled = loot.enabled = false;
            Wire(art.gameObject.AddComponent<CreatureView>(), ("spriteRenderer", art), ("shadow", shadow), ("loot", loot));
            return SavePrefab(art.gameObject);
        }

        private static GameObject BuildSecretPrefab()
        {
            // Origin is the door at ground level. Picture, floors, ladders and chests follow the definition.
            var chest = new GameObject("SecretChest").AddComponent<SecretChest>();
            var lid = Sprite("Art", chest.transform, ChalkArt.Get("Chest"), 9, 0f, LineThickness - HalfPlayer);
            Wire(chest, ("art", lid), ("closed", ChalkArt.Frames("Chest")[0]), ("open", ChalkArt.Frames("Chest")[1]));
            SetReach(chest, 1.1f, 1.3f);
            var chestPrefab = SavePrefab(chest.gameObject).GetComponent<SecretChest>();

            var root = new GameObject("Secret");
            var art = Sprite("Art", root.transform, ChalkArt.Get("GiantTree"), 3);
            var door = new GameObject("Door").AddComponent<SecretDoor>();
            door.transform.SetParent(root.transform, false);
            door.transform.localPosition = new Vector3(0f, HalfPlayer, 0f);
            Wire(door, ("art", Sprite("Art", door.transform, ChalkArt.Get("VinesGiantTree"), 8, 0f, -HalfPlayer)));
            SetReach(door, 1.5f, 2.2f);
            var view = root.AddComponent<SecretView>();
            Wire(view, ("art", art), ("door", door), ("chestPrefab", chestPrefab));
            var serialized = new SerializedObject(view);
            Property(serialized, "layer").intValue = SecretLayer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root);
        }

        private static GameObject BuildPlacePrefab()
        {
            // Pictures and size follow the definition.
            var root = new GameObject("Place");
            var art = Sprite("Art", root.transform, ChalkArt.Get("Bridge"), 4, 0f, -HalfPlayer);
            var wreck = Sprite("Wreck", root.transform, ChalkArt.Get("LogCart"), 3, 0f, -HalfPlayer);
            var view = root.AddComponent<PlaceView>();
            Wire(view, ("art", art), ("wreck", wreck));
            SetReach(view, 1.5f, 1.9f);
            return SavePrefab(root);
        }

        private static GameObject BuildPlayerPrefab()
        {
            // Origin is the middle of the figure; feet are at -0.75.
            var root = new GameObject("Player") { layer = PlayerLayer };
            var body = root.AddComponent<Rigidbody2D>();
            body.freezeRotation = true;
            body.gravityScale = 1.5f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            var hull = root.AddComponent<CapsuleCollider2D>();
            hull.size = new Vector2(0.45f, 1.5f);
            hull.excludeLayers = 1 << PlayerLayer;
            hull.sharedMaterial = LoadOrCreate(Root + "Data/NoFriction.physicsMaterial2D",
                () => new PhysicsMaterial2D { friction = 0f, bounciness = 0f });

            var art = Sprite("View", root.transform, ChalkArt.Get("Manager"), 30, 0f, LineThickness - HalfPlayer);
            var view = art.gameObject.AddComponent<CharacterView>();
            Wire(view, ("spriteRenderer", art));
            var agent = root.AddComponent<PlayerAgent>();
            Wire(agent, ("body", body), ("hull", hull), ("view", view));
            WireMask(agent, "groundMask", 1 << GroundLayer);
            WireMask(agent, "platformMask", 1 << TrainLayer);
            WireMask(agent, "secretMask", 1 << SecretLayer);
            return SavePrefab(root);
        }

        /// <summary>Carries the host's run to the guests. Nothing to see.</summary>
        private static GameObject BuildRunLinkPrefab()
        {
            var root = new GameObject("RunLink", typeof(NetworkObject), typeof(RunLink));
            return SaveNetworkPrefab(root);
        }

        /// <summary>A crew member who is played on another machine.</summary>
        private static GameObject BuildCrewLinkPrefab()
        {
            var root = new GameObject("CrewLink", typeof(NetworkObject), typeof(CrewLink));
            var art = Sprite("View", root.transform, ChalkArt.Get("Manager"), 29, 0f, LineThickness - HalfPlayer);
            var view = art.gameObject.AddComponent<CharacterView>();
            Wire(view, ("spriteRenderer", art));
            Wire(root.GetComponent<CrewLink>(), ("view", view));
            return SaveNetworkPrefab(root);
        }

        /// <summary>Netcode works out a prefab's network id once it is an asset, so it takes a second save to store it.</summary>
        private static GameObject SaveNetworkPrefab(GameObject instance)
        {
            var prefab = SavePrefab(instance);
            EditorUtility.SetDirty(prefab.GetComponent<NetworkObject>());
            return PrefabUtility.SavePrefabAsset(prefab);
        }

        private static GameObject BuildTrainPrefab(GameData data)
        {
            // Origin is the rear of the engine at ground level.
            var root = new GameObject("TrainEngine");
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var t = root.transform;
            Sprite("Art", t, ChalkArt.Get("Engine"), 20);

            var wheels = new Object[4];
            float[] wheelX = { 0.85f, 2.05f, 4.05f, 5.25f };
            for (int i = 0; i < wheels.Length; i++)
                wheels[i] = Sprite("Wheel", t, ChalkArt.Get("Wheel"), 17, wheelX[i], 0.55f).transform;
            var rod = Sprite("Rod", t, ChalkArt.Get("Rod"), 18, 3.65f, 0.55f);

            Platform(t, "Lower Floor", 0f, 6.4f, LowerFloor);
            Platform(t, "Upper Floor", 0.05f, 6.25f, UpperFloor);

            var pile = Station(t, TrainStation.Kind.LogPile, 0.95f, LowerFloor, data.Log, 0.85f, 1.35f);
            var furnace = Station(t, TrainStation.Kind.Furnace, 2.75f, LowerFloor, data.Log, 1.25f, 1.35f);
            var leverSpot = Station(t, TrainStation.Kind.Lever, 1.75f, UpperFloor, data.Log, 1.1f, 1.85f);
            var repair = Station(t, TrainStation.Kind.Repair, 7.1f, 0f, data.Log, 1.2f, 1.5f);

            // Ten logs, stacked four high; one appears per stored log.
            var logs = new Object[10];
            int log = 0;
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 4 - row; i++, log++)
                    logs[log] = Sprite("Log " + (log + 1), t, ChalkArt.Frames("LogEnd")[(row + i) % 3], 22,
                        0.40f + 0.2f * row + 0.4f * i, LowerFloor + 0.2f + row * 0.345f);

            var needle = Sprite("Needle", t, ChalkArt.Get("Needle"), 23, 3.13f, 1.98f);
            var flames = Sprite("Flames", t, ChalkArt.Get("Flames"), 21, 4.61f, 1.55f);
            var lever = Sprite("Lever", t, ChalkArt.Get("Lever"), 22, 2.1f, UpperFloor + 0.05f);
            Sprite("Lever Base", t, ChalkArt.Get("LeverBase"), 23, 2.1f, UpperFloor);
            var bars = new Object[4];
            for (int i = 0; i < bars.Length; i++)
                bars[i] = Sprite("Cowcatcher Bar " + (i + 1), t, ChalkArt.Frames("Bars")[i], 20);

            var spawn = new GameObject("Spawn Point").transform;
            spawn.SetParent(t, false);
            spawn.localPosition = new Vector3(1.7f, LowerFloor + HalfPlayer + 0.05f, 0f);

            var passenger = Sprite("Passenger", t, ChalkArt.Get("Passenger"), 24, 0.75f, UpperFloor + LineThickness);
            passenger.enabled = false;
            var view = root.AddComponent<TrainView>();
            Wire(view, ("passenger", passenger), ("body", body), ("spawnPoint", spawn), ("rod", rod.transform), ("smoke", BuildSmoke(t)),
                ("cartPrefab", BuildCartPrefab(data).GetComponent<CartView>()), ("lever", lever.transform), ("fuel", data.Log), ("needle", needle.transform), ("flames", flames));
            WireArray(view, "wheels", wheels);
            WireArray(view, "passengerFrames", ChalkArt.Frames("Passenger"));
            WireArray(view, "stations", pile, furnace, leverSpot, repair);
            WireArray(view, "logs", logs);
            WireArray(view, "flameFrames", ChalkArt.Frames("Flames"));
            WireArray(view, "bars", bars);
            WireArray(view, "wholeBars", ChalkArt.Frames("Bars", 0, 4));
            WireArray(view, "brokenBars", ChalkArt.Frames("Bars", 4, 4));
            return SavePrefab(root);
        }

        private static GameObject BuildCartPrefab(GameData data)
        {
            // Origin is the rear of the cart at ground level. Sprite, roof and workplace follow the cart definition.
            const float length = 4.8f;
            var root = new GameObject("Cart");
            var t = root.transform;
            var art = Sprite("Art", t, ChalkArt.Get("LogCart"), 20);
            var wheels = new Object[]
            {
                Sprite("Wheel", t, ChalkArt.Get("Wheel"), 17, 1f, 0.55f).transform,
                Sprite("Wheel", t, ChalkArt.Get("Wheel"), 17, 3.7f, 0.55f).transform
            };
            // A little longer than the cart, so that nobody falls between two of them.
            Platform(t, "Floor", 0f, length + 0.1f, LowerFloor);
            var roof = Platform(t, "Roof", 0f, length + 0.1f, CartRoof);
            var station = new GameObject("Workplace").AddComponent<CartStation>();
            station.transform.SetParent(t, false);
            station.transform.localPosition = new Vector3(3.4f, LowerFloor + HalfPlayer, 0f);
            SetReach(station, 0.95f, 1.95f); // Above the roof.
            var view = root.AddComponent<CartView>();
            Wire(view, ("art", art), ("roof", roof), ("station", station));
            WireArray(view, "wheels", wheels);
            return SavePrefab(root);
        }

        private static GameObject BuildStationPrefab(GameData data)
        {
            // Origin is the left end at ground level. A segment is 24 long.
            var root = new GameObject("Station");
            var t = root.transform;
            Sprite("House", t, ChalkArt.Get("House"), 3, 6.4f, LineThickness);
            var stands = new System.Collections.Generic.List<Object>
            {
                Stand(t, StationStand.Kind.Notice, 0, 1.8f, "Notice", 2.0f),
                Stand(t, StationStand.Kind.Keeper, 0, 10.9f, "Stall", 2.55f),
                Stand(t, StationStand.Kind.Hand, 0, StationStand.HandX, null, 1.9f)
            };
            float[] goods = { 13.2f, 14.95f, 16.7f }, carts = { 19f, 21.9f };
            for (int i = 0; i < goods.Length; i++)
                stands.Add(Stand(t, StationStand.Kind.Goods, i, goods[i], "Stand", 1.3f, new Vector2(0.62f, 0.62f), 1.12f));
            for (int i = 0; i < carts.Length; i++)
                stands.Add(Stand(t, StationStand.Kind.Cart, i, carts[i], "Easel", 1.9f, new Vector2(1.8f, 1.12f), 1.46f));
            var view = root.AddComponent<StationView>();
            WireArray(view, "stands", stands.ToArray());
            Wire(view, ("passenger", Sprite("Passenger", t, ChalkArt.Get("Passenger"), 8, 8.7f, LineThickness)));
            WireArray(view, "passengerFrames", ChalkArt.Frames("Passenger"));
            return SavePrefab(root);
        }

        private static StationStand Stand(Transform parent, StationStand.Kind kind, int offer, float x, string sprite, float promptHeight,
            Vector2 pictureSize = default, float pictureY = 0f)
        {
            var stand = new GameObject(kind + (offer > 0 ? " " + (offer + 1) : "")).AddComponent<StationStand>();
            stand.transform.SetParent(parent, false);
            stand.transform.localPosition = new Vector3(x, HalfPlayer, 0f);
            if (sprite != null) Sprite("Art", stand.transform, ChalkArt.Get(sprite), 8, 0f, LineThickness - HalfPlayer);
            var serialized = new SerializedObject(stand);
            Property(serialized, "kind").enumValueIndex = (int)kind;
            Property(serialized, "offer").intValue = offer;
            Property(serialized, "pictureSize").vector2Value = pictureSize;
            if (pictureY > 0f || kind == StationStand.Kind.Hand)
                Property(serialized, "picture").objectReferenceValue =
                    Sprite("Picture", stand.transform, ChalkArt.Get("Log"), 9, 0f, pictureY + LineThickness - HalfPlayer);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            SetReach(stand, 1.1f, promptHeight);
            // On the front of the barrel, and between the legs of the easel.
            if (kind == StationStand.Kind.Goods || kind == StationStand.Kind.Cart)
                HudBuilder.PriceTag(stand, font, (kind == StationStand.Kind.Goods ? 0.44f : 0.32f) - HalfPlayer);
            return stand;
        }

        private static GameObject Platform(Transform parent, string name, float left, float right, float top)
        {
            var platform = new GameObject(name) { layer = TrainLayer };
            platform.transform.SetParent(parent, false);
            var box = platform.AddComponent<BoxCollider2D>();
            box.size = new Vector2(right - left, 0.2f);
            box.offset = new Vector2((left + right) * 0.5f, top - 0.1f);
            box.usedByEffector = true;
            var effector = platform.AddComponent<PlatformEffector2D>();
            effector.surfaceArc = 160f;
            effector.useSideFriction = false;
            return platform;
        }

        private static TrainStation Station(Transform parent, TrainStation.Kind kind, float x, float floor, ResourceDefinition fuel,
            float reach, float promptHeight)
        {
            var station = new GameObject(kind.ToString()).AddComponent<TrainStation>();
            station.transform.SetParent(parent, false);
            station.transform.localPosition = new Vector3(x, floor + HalfPlayer, 0f);
            var serialized = new SerializedObject(station);
            serialized.FindProperty("kind").enumValueIndex = (int)kind;
            serialized.FindProperty("fuel").objectReferenceValue = fuel;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            SetReach(station, reach, promptHeight);
            return station;
        }

        private static void SetReach(Interactable target, float reach, float promptHeight)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty("reach").floatValue = reach;
            serialized.FindProperty("promptHeight").floatValue = promptHeight;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ParticleSystem BuildDust(Transform parent)
        {
            var dust = new GameObject("Chalk Dust").AddComponent<ParticleSystem>();
            dust.transform.SetParent(parent, false);
            var main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.9f;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.12f;
            var color = dust.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = LoadOrCreate(Root + "Art/Dust.mat", () =>
                new Material(material) { mainTexture = ChalkArt.Get("Chip").texture });
            renderer.sortingOrder = 35;
            return dust;
        }

        private static ParticleSystem BuildSmoke(Transform parent)
        {
            var smoke = new GameObject("Smoke").AddComponent<ParticleSystem>();
            smoke.transform.SetParent(parent, false);
            smoke.transform.localPosition = new Vector3(4.93f, 4.35f, 0f);
            smoke.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = smoke.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 2.2f;
            main.startSpeed = 1.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var emission = smoke.emission;
            emission.rateOverTime = 0f;
            var shape = smoke.shape;
            shape.angle = 8f;
            shape.radius = 0.15f;
            var size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var color = smoke.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = smoke.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = LoadOrCreate(Root + "Art/Smoke.mat", () =>
                new Material(material) { mainTexture = ChalkArt.Get("Puff").texture });
            renderer.sortingOrder = 16;
            return smoke;
        }

        // ---------------------------------------------------------------- scene

        private static void BuildScene(Scene scene, GameData data)
        {
            var nodePrefab = BuildNodePrefab();
            var pickupPrefab = BuildPickupPrefab();
            var trackPrefab = BuildBrokenTrackPrefab();
            var arrowPrefab = BuildArrowPrefab();
            var creaturePrefab = BuildCreaturePrefab();
            var playerPrefab = BuildPlayerPrefab();
            var trainPrefab = BuildTrainPrefab(data);

            var run = new GameObject("Run").AddComponent<RunController>();
            var train = ((GameObject)PrefabUtility.InstantiatePrefab(trainPrefab)).GetComponent<TrainView>();
            train.transform.position = new Vector3(-data.Balance.trainLength, 0f, 0f);

            var ground = new GameObject("Ground") { layer = GroundLayer };
            var groundBox = ground.AddComponent<BoxCollider2D>();
            groundBox.size = new Vector2(400f, 4f);
            groundBox.offset = new Vector2(0f, -2f);

            var world = new GameObject("World").AddComponent<WorldView>();
            var track = Tiled("Track", world.transform, "Track", 0, new Vector2(40f, ChalkArt.Get("Track").bounds.size.y));
            var tip = Sprite("Drawing Chalk", world.transform, ChalkArt.Get("ChalkStick"), 15);
            Wire(world, ("nodePrefab", nodePrefab.GetComponent<GatherNode>()), ("pickupPrefab", pickupPrefab.GetComponent<Pickup>()),
                ("brokenTrackPrefab", trackPrefab.GetComponent<BrokenTrack>()), ("arrowPrefab", arrowPrefab.GetComponent<Arrow>()),
                ("creaturePrefab", creaturePrefab.GetComponent<CreatureView>()),
                ("stationPrefab", BuildStationPrefab(data).GetComponent<StationView>()), ("decorPrefab", BuildDecorPrefab()),
                ("secretPrefab", BuildSecretPrefab().GetComponent<SecretView>()),
                ("placePrefab", BuildPlacePrefab().GetComponent<PlaceView>()),
                ("dust", BuildDust(world.transform)), ("track", track),
                ("chalkTip", tip.transform), ("ground", ground.transform));

            var eraserView = new GameObject("Eraser").AddComponent<EraserView>();
            var erased = Tiled("Erased Board", eraserView.transform, "Erased", 50, new Vector2(60f, 45f));
            // Tall enough for the crown of a giant tree and the floor of a cave.
            erased.transform.localPosition = new Vector3(-60f, -9f, 0f);
            var eraser = Sprite("Eraser Block", eraserView.transform, ChalkArt.Get("Duster"), 60, -0.1f, 3f);
            Wire(eraserView, ("run", run), ("eraser", eraser.transform));

            var background = Backdrop("Blackboard", "Board", -100, new Vector2(61.44f, 40.96f), new Vector2(-30.72f, -18f));

            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Board;
            camera.transform.position = new Vector3(0f, 2f, -10f);
            var rig = camera.gameObject.AddComponent<CameraRig>();
            Wire(rig, ("run", run), ("background", background));
            var view = new SerializedObject(rig);
            Strip(Property(view, "sky"), "Sky", "Sky", -60, 0.95f, 4.7f);
            var horizon = Property(view, "horizon");
            horizon.arraySize = 3;
            Strip(horizon.GetArrayElementAtIndex(0), "Far", "ForestFar", -50, 0.88f);
            Strip(horizon.GetArrayElementAtIndex(1), "Middle", "ForestMid", -48, 0.76f);
            Strip(horizon.GetArrayElementAtIndex(2), "Near", "ForestNear", -46, 0.58f);
            view.ApplyModifiedPropertiesWithoutUndo();

            var air = new GameObject("Atmosphere").AddComponent<Atmosphere>();
            Wire(air, ("run", run), ("rig", rig), ("material", material));
            WireArray(air, "gust", ChalkArt.Frames("Gust"));

            var sounds = new GameObject("Audio").AddComponent<GameAudio>();
            var mixer = MixerBuilder.LoadOrCreate(Root + "Audio/ChalkMixer.mixer");
            Wire(sounds, ("bank", BuildSoundBank()), ("view", camera), ("mixer", mixer));
            WireArray(sounds, "groups", MixerBuilder.Groups(mixer));

            Wire(run, ("sounds", sounds), ("balance", data.Balance), ("journey", data.Journey), ("train", train), ("world", world),
                ("cameraRig", rig), ("playerPrefab", playerPrefab.GetComponent<PlayerAgent>()));
            WireArray(run, "classes", data.Classes);
            WireArray(run, "modes", data.Modes);
            var controller = new SerializedObject(run);
            Property(controller, "mode").intValue = 1;
            controller.ApplyModifiedPropertiesWithoutUndo();

            var coop = new GameObject("Co-op").AddComponent<CoopSession>();
            Wire(coop, ("run", run), ("runPrefab", BuildRunLinkPrefab().GetComponent<RunLink>()),
                ("crewPrefab", BuildCrewLinkPrefab().GetComponent<CrewLink>()));

            HudBuilder.Build(run, coop, camera, font, data.Classes,
                new Object[] { data.Log }, new Object[] { data.Stone }, new Object[] { data.Iron },
                new Object[] { data.Berry, data.Mushroom, data.Fruit }, new Object[] { data.Meat, data.Roast, data.Stew },
                new Object[] { data.Gold }, new Object[] { data.Plank }, new Object[] { data.Steel });
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>A tiled picture centred on a transform that the camera rig moves.</summary>
        private static Transform Backdrop(string name, string sprite, int order, Vector2 size, Vector2 offset)
        {
            var root = new GameObject(name).transform;
            Tiled("Art", root, sprite, order, size).transform.localPosition = offset;
            return root;
        }

        /// <summary>One layer of the landscape, wide enough that a picture and a half lies on either side of the camera.</summary>
        private static void Strip(SerializedProperty layer, string name, string sprite, int order, float parallax, float height = 0f)
        {
            var size = ChalkArt.Get(sprite).bounds.size;
            var root = Backdrop(name, sprite, order, new Vector2(size.x * 3f, size.y), new Vector2(size.x * -1.5f, height));
            var art = root.GetComponentInChildren<SpriteRenderer>();
            var oldArt = Object.Instantiate(art, root);
            oldArt.name = "Old Art";
            oldArt.enabled = false;
            layer.FindPropertyRelative("root").objectReferenceValue = root;
            layer.FindPropertyRelative("art").objectReferenceValue = art;
            layer.FindPropertyRelative("oldArt").objectReferenceValue = oldArt;
            layer.FindPropertyRelative("parallax").floatValue = parallax;
        }

        private static SpriteRenderer Tiled(string name, Transform parent, string sprite, int order, Vector2 size)
        {
            var renderer = Sprite(name, parent, ChalkArt.Get(sprite), order);
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = size;
            return renderer;
        }

        // ---------------------------------------------------------------- wiring

        public static void Wire(Object target, params (string field, Object value)[] values)
        {
            var serialized = new SerializedObject(target);
            foreach (var (field, value) in values) Property(serialized, field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WireArray(Object target, string field, params Object[] values)
        {
            var serialized = new SerializedObject(target);
            Fill(Property(serialized, field), values);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Fill(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        public static SerializedProperty Property(SerializedObject serialized, string field) =>
            serialized.FindProperty(field) ?? throw new MissingFieldException(serialized.targetObject.GetType().Name, field);

        private static void WireMask(Object target, string field, int mask)
        {
            var serialized = new SerializedObject(target);
            Property(serialized, field).intValue = mask;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
