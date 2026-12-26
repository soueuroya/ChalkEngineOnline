using System.Collections.Generic;
using System.Linq;
using ChalkEngine.Core;
using NUnit.Framework;
using UnityEditor;

namespace ChalkEngine.Tests
{
    /// <summary>Biomes, stations, gold and carts, checked against the shipped data assets.</summary>
    public sealed class JourneyTests
    {
        private const float Step = 0.02f;

        private GameBalance balance;
        /// <summary>Every station has everything, and nothing else lies along the line. PlacesTests look at those.</summary>
        private JourneyDefinition journey;
        private JourneyDefinition shipped;
        private ResourceDefinition log, iron, stone, gold, plank, steel, meat, berry, stew;
        private CharacterClassDefinition miner, manager, hunter;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = Load<GameBalance>("GameBalance");
            shipped = Load<JourneyDefinition>("Journey");
            journey = UnityEngine.Object.Instantiate(shipped);
            journey.completeStation = 1f;
            journey.places = new PlaceDefinition[0];
            log = Load<ResourceDefinition>("Log");
            iron = Load<ResourceDefinition>("Iron");
            stone = Load<ResourceDefinition>("Stone");
            gold = Load<ResourceDefinition>("Gold");
            berry = Load<ResourceDefinition>("Berry");
            stew = Load<ResourceDefinition>("Stew");
            plank = Load<ResourceDefinition>("Plank");
            steel = Load<ResourceDefinition>("Steel");
            meat = Load<ResourceDefinition>("Meat");
            miner = Load<CharacterClassDefinition>("Miner");
            manager = Load<CharacterClassDefinition>("Manager");
            hunter = Load<CharacterClassDefinition>("Hunter");
        }

        private CartDefinition Cart(string name) => journey.carts.First(c => c.name == name);

        /// <summary>A run standing right in front of its first station.</summary>
        private RunSession AtStation(int seed = 1234)
        {
            var session = new RunSession(balance, journey, seed);
            var driver = session.AddPlayer(miner);
            session.Train.Repair();
            float stop = journey.firstStretch * 24f - 29f;
            while (session.Train.FrontX < stop)
            {
                Assert.IsFalse(session.IsOver);
                session.Train.AddFuel(60f);
                session.Train.SetNotch(2);
                if (session.NextBreak() is { } gap)
                {
                    foreach (var item in balance.trackRepairCost) driver.Inventory.Add(item.resource, item.amount);
                    session.TryRepairTrack(driver, gap);
                }
                session.Tick(Step);
            }
            session.Train.SetNotch(0);
            while (session.Train.Speed > 0f) session.Tick(Step);
            driver.Inventory.Clear();
            session.RemovePlayer(driver, 0f, 0f);
            Assert.AreEqual(1, session.Stations.Count);
            return session;
        }

        [Test]
        public void TheRouteIsTheSameForASeedAndAlwaysSurvivable([Values("ModeStandard", "ModeChaos")] string modeName)
        {
            var mode = Load<GameModeDefinition>(modeName);
            var journey = shipped;
            float trainLength = balance.trainLength;
            for (int seed = 1; seed <= 150; seed++)
            {
                var a = new WorldGenerator(journey, seed, mode);
                var b = new WorldGenerator(journey, seed, mode);
                var visited = new HashSet<BiomeDefinition>();
                Assert.AreSame(journey.biomes[0], a.BiomeOf(0));
                Assert.IsTrue(a.IsStation(journey.firstStretch - 1));
                var twins = Enumerable.Range(0, 70).Reverse().ToDictionary(i => i, i => b.Generate(i)); // Order must not matter.
                for (int i = 0; i < 70; i++)
                {
                    var plan = a.Generate(i);
                    var twin = twins[i];
                    visited.Add(plan.Biome);
                    Assert.AreSame(plan.Biome, twin.Biome);
                    Assert.AreEqual(plan.BrokenTrackX, twin.BrokenTrackX);
                    CollectionAssert.AreEqual(plan.Nodes.Select(n => (n.Id, n.Definition, n.X)), twin.Nodes.Select(n => (n.Id, n.Definition, n.X)));
                    CollectionAssert.AreEqual(plan.Creatures.Select(c => (c.Id, c.Kind, c.X)), twin.Creatures.Select(c => (c.Id, c.Kind, c.X)));
                    if (plan.Station != null)
                    {
                        Assert.AreEqual(0, plan.Nodes.Count + plan.Creatures.Count);
                        Assert.IsNull(plan.BrokenTrackX);
                        Assert.IsNull(a.Generate(i - 1).BrokenTrackX, "Nothing in the way of the station");
                        Assert.AreNotSame(plan.Biome, a.BiomeOf(i + 1), "A new land behind every station");
                        continue;
                    }
                    Assert.IsTrue(plan.Nodes.All(n => plan.Biome.nodes.Any(s => s.node == n.Definition)), "Only what belongs there");
                    Assert.IsTrue(plan.Nodes.Any(n => Gives(n.Definition, log)), "Nothing to burn in " + plan.Biome.displayName);
                    if (!plan.BrokenTrackX.HasValue) continue;
                    float rear = plan.BrokenTrackX.Value - trainLength - 0.2f;
                    Assert.IsTrue(plan.Nodes.Any(n => Gives(n.Definition, log) && n.X < rear), "No free wood, seed " + seed);
                    foreach (var item in balance.trackRepairCost)
                        Assert.GreaterOrEqual(plan.Nodes.Where(n => n.X < rear).SelectMany(n => n.Definition.drops).Where(d => d.resource == item.resource)
                            .Sum(d => d.amount), item.amount, $"Not enough {item.resource.name}, seed {seed}");
                    // A long train hides all of that, so the segment behind the gap has it too.
                    var next = a.Generate(i + 1);
                    Assert.IsTrue(next.Nodes.Any(n => Gives(n.Definition, log)) && next.Nodes.Any(n => Gives(n.Definition, stone)));
                }
                Assert.GreaterOrEqual(visited.Count, 3);
            }
        }

        private static bool Gives(GatherNodeDefinition node, ResourceDefinition resource) => node.drops.Any(d => d.resource == resource);

        [Test]
        public void TheForestIsAsFullAsPlanned()
        {
            float early = 0f, late = 0f;
            var forest = JourneyDefinition.Only(journey.biomes[0]);
            for (int seed = 1; seed <= 300; seed++)
            {
                var world = new WorldGenerator(forest, seed);
                for (int i = 1; i <= 2; i++) early += world.Generate(i).Nodes.Count / 600f;
                for (int i = 10; i < 20; i++) late += world.Generate(i).Nodes.Count / 3000f;
            }
            TestContext.WriteLine($"{early} and {late} things in a segment");
            // It was 4.8 and 4.2 before there were fewer rocks and bushes.
            Assert.That(early, Is.InRange(4.2f, 4.8f));
            // More again since every break needs three rocks on the way to it.
            Assert.That(late, Is.InRange(4.2f, 4.7f));
        }

        [Test]
        public void EveryShopAndCartTurnsUpSoon()
        {
            for (int seed = 1; seed <= 100; seed++)
            {
                var world = new WorldGenerator(journey, seed);
                var stations = Enumerable.Range(0, 60).Select(i => world.Generate(i).Station).Where(s => s != null).Take(5).ToArray();
                Assert.AreEqual(5, stations.Length);
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, stations.Select(s => s.Number));
                CollectionAssert.AreEquivalent(journey.carts, stations.SelectMany(CartsForSale).Distinct(), "All seven within five stations");
                Assert.AreEqual(2, stations.Take(4).Count(s => s.SpeedGold > 0), "And two faster engines");
                foreach (var station in stations)
                {
                    Assert.GreaterOrEqual(CartsForSale(station).Count(), 1);
                    CollectionAssert.AllItemsAreUnique(station.Carts.Select(c => c.Cart));
                }
                CollectionAssert.AreEquivalent(journey.shops.Select(s => s.displayName), stations.Take(4).Select(s => s.Shop.displayName));
                foreach (var station in stations)
                {
                    CollectionAssert.IsSubsetOf(station.Goods.Select(g => g.Resource), station.Shop.goods.Append(log));
                    CollectionAssert.AllItemsAreUnique(station.Goods.Select(g => g.Resource));
                    Assert.IsTrue(station.Sells(log), "Logs are for sale everywhere");
                    Assert.LessOrEqual(station.Goods.Length, 3);
                }
            }
        }

        private static IEnumerable<CartDefinition> CartsForSale(StationPlan station) =>
            station.Carts.Take(station.Carts.Length - (station.SpeedGold > 0 ? 1 : 0)).Select(c => c.Cart);

        [Test]
        public void TheEngineGetsFasterTwice()
        {
            int seed = Enumerable.Range(1, 50).First(s => AtStation(s).Stations[0].SpeedGold > 0);
            var session = AtStation(seed);
            var guest = RunSession.Follow(balance, journey, seed, session.Capture());
            var station = session.Stations[0];
            var player = session.AddPlayer(manager);
            var buy = new RunCommand(CommandKind.BuySpeed, station.Number);
            float slow = session.Train.SpeedAt(1), fast = session.Train.SpeedAt(2);
            Assert.AreEqual(balance.notchSpeeds[2], fast);
            Assert.IsFalse(session.Execute(player, buy).Success, "Not for free");
            for (int i = 1; i <= 2; i++)
            {
                Assert.IsTrue(session.OffersSpeed(station, 1));
                Assert.IsFalse(session.OffersSpeed(station, 0));
                foreach (var item in session.CartPrice(station.Carts[1])) player.Inventory.Add(item.resource, item.amount);
                Assert.IsFalse(session.CanBuyCart(player, station, 1).Success, "The faster engine stands in its place");
                player.Inventory.Clear();
                foreach (var item in session.SpeedPrice(station)) player.Inventory.Add(item.resource, item.amount);
                Assert.IsTrue(session.Execute(player, buy).Success);
                Assert.IsTrue(session.SpeedPrice(station).All(item => player.Inventory.Count(item.resource) == 0), "Paid");
                Assert.AreEqual(fast * (1f + 0.1f * i), session.Train.SpeedAt(2), 0.001f, "Of the speed it started with");
                Assert.AreEqual(slow * (1f + 0.1f * i), session.Train.SpeedAt(1), 0.001f);
                guest.Apply(session.Capture());
                Assert.AreEqual(i, guest.Train.SpeedUpgrades);
            }
            foreach (var item in session.SpeedPrice(station)) player.Inventory.Add(item.resource, item.amount);
            Assert.IsFalse(session.OffersSpeed(station, 1));
            Assert.IsFalse(session.Execute(player, buy).Success, "Two are all it takes");
            player.Inventory.Clear();
            foreach (var item in session.CartPrice(station.Carts[1])) player.Inventory.Add(item.resource, item.amount);
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.BuyCart, RunSession.Address(station.Number, 1))).Success, "A cart stands there instead");
            session.Train.AddFuel(60f);
            session.Train.SetNotch(2);
            for (int i = 0; i < 400; i++) session.Tick(Step);
            Assert.AreEqual(fast * 1.2f, session.Train.Speed, 0.001f);
        }

        [Test]
        public void ModesChangeWhatThereIs()
        {
            var standard = Load<GameModeDefinition>("ModeStandard");
            var chaos = Load<GameModeDefinition>("ModeChaos");
            float[] Count(GameModeDefinition mode)
            {
                var counts = new float[3];
                var kinds = new RunSession(balance, journey, 1).CreatureKinds;
                for (int seed = 1; seed <= 150; seed++)
                {
                    var world = new WorldGenerator(journey, seed, mode);
                    for (int i = 0; i < 40; i++)
                    {
                        var plan = world.Generate(i);
                        counts[0] += plan.Nodes.Count;
                        counts[1] += plan.Creatures.Count(c => !kinds[c.Kind].IsHostile);
                        counts[2] += plan.Creatures.Count(c => kinds[c.Kind].IsHostile);
                    }
                }
                return counts;
            }
            var usual = Count(null);
            CollectionAssert.AreEqual(usual, Count(standard), "Standard is the game as it was");
            var wild = Count(chaos);
            TestContext.WriteLine($"Nodes, prey and enemies: {string.Join(" ", usual)}, in chaos {string.Join(" ", wild)}");
            Assert.That(wild[0] / usual[0], Is.InRange(0.82f, 0.92f), "What a run cannot do without stays");
            Assert.That(wild[1] / usual[1], Is.InRange(0.8f, 0.9f));
            Assert.That(wild[2] / usual[2], Is.InRange(1.8f, 2.05f));
        }

        [Test]
        public void ChaosBitesTwiceAsHard()
        {
            int Hurt(GameModeDefinition mode)
            {
                var session = new RunSession(balance, journey, 3, mode);
                var player = session.AddPlayer(manager);
                int kind = session.CreatureKinds.ToList().FindIndex(c => c.IsHostile);
                player.MoveTo(5f, 0.8f, false);
                session.ApplyCreature(new CreatureSnapshot { Id = 90000, Kind = (byte)kind, Health = (byte)session.CreatureKinds[kind].maxHealth, Facing = -1, X = 7f });
                for (int i = 0; i < 3000 && player.Health == player.MaxHealth; i++) session.Tick(Step);
                return player.MaxHealth - player.Health;
            }
            Assert.Greater(Hurt(null), 0);
            Assert.AreEqual(2 * Hurt(null), Hurt(Load<GameModeDefinition>("ModeChaos")));
        }

        [Test]
        public void WithoutAnEraserThereIsTimeForEverything()
        {
            var session = new RunSession(balance, journey, 9, Load<GameModeDefinition>("ModeChill"));
            var player = session.AddPlayer(miner);
            session.Train.Repair();
            session.Train.AddFuel(60f);
            session.Train.SetNotch(2);
            player.MoveTo(-10f, 0.8f, false);
            for (int i = 0; i < 3000; i++) session.Tick(Step);
            Assert.Greater(session.Train.FrontX, 15f);
            Assert.Less(session.Eraser.X, -10f - 20f, "The world stays around whoever was left behind");
            for (int i = 0; i < 30000; i++) session.Tick(Step);
            Assert.IsFalse(session.IsOver || session.Eraser.IsActive || player.IsErased);
        }

        [Test]
        public void VinesHideTheWholeFirstLadder()
        {
            foreach (string name in new[] { "GiantTree", "TreeHouse", "TwinTrees" })
            {
                var tree = Load<SecretDefinition>(name);
                Assert.AreEqual(3, tree.doorStages.Length);
                foreach (var stage in tree.doorStages)
                {
                    Assert.Greater(stage.bounds.max.y, tree.ladders[0].top + 0.3f, name);
                    Assert.AreEqual("Vines" + name, stage.texture.name);
                }
            }
        }

        [Test]
        public void NoStationIsAGoldMachine()
        {
            var logPrices = new HashSet<int>();
            for (int seed = 1; seed <= 40; seed++)
            {
                var session = AtStation(seed);
                var station = session.Stations[0];
                foreach (var who in new[] { manager, miner })
                {
                    var player = session.AddPlayer(who);
                    if (who == miner) logPrices.Add(RunSession.BuyPrice(station.Goods.First(g => g.Resource == log)));
                    Assert.AreEqual(0, session.SellPrice(player, station, gold));
                    // Nothing earns anything here that was bought at any station, as it is or worked on.
                    foreach (var good in station.Goods)
                    {
                        Assert.GreaterOrEqual(RunSession.BuyPrice(good), 2);
                        Assert.AreEqual(1, session.SellPrice(player, station, good.Resource));
                    }
                    foreach (var recipe in journey.carts.SelectMany(c => c.recipes))
                        if (recipe.inputs.All(input => station.Sells(input.resource)))
                            Assert.LessOrEqual(session.SellPrice(player, station, recipe.output.resource) * recipe.output.amount,
                                recipe.inputs.Sum(input => input.amount * RunSession.BuyPrice(station.Goods.First(g => g.Resource == input.resource))));
                    foreach (var resource in session.Resources.Where(r => r != gold && r != plank && r != steel && !station.Sells(r)))
                        Assert.AreEqual(2, session.SellPrice(player, station, resource), resource.displayName);
                }
            }
            CollectionAssert.AreEquivalent(new[] { 2, 3, 4 }, logPrices, "The price of logs varies");
        }

        [Test]
        public void BuyingAndSellingMovesGold()
        {
            var session = AtStation();
            var station = session.Stations[0];
            var player = session.AddPlayer(miner);
            var boss = session.AddPlayer(manager);
            var wares = session.Resources.Where(r => session.SellPrice(player, station, r) == 2).ToArray();
            Assert.AreEqual(session.Resources.Count - 1, session.Resources.Count(r => session.SellPrice(player, station, r) > 0), "They take anything");
            void Rest() => player.Restore(9, 9);
            foreach (var one in session.Resources) Assert.AreEqual(session.SellPrice(boss, station, one), session.SellPrice(player, station, one));

            RunCommand Sell(ResourceDefinition what, int amount) => new RunCommand(CommandKind.Sell, session.IndexOf(what), 0f, amount);
            var item = wares.First(w => w.maxStack >= 5);
            player.Inventory.Add(item, 5);
            int price = session.SellPrice(player, station, item);
            Assert.IsTrue(session.Execute(player, Sell(item, 1)).Success);
            Assert.AreEqual((4, price), (player.Inventory.Count(item), player.Inventory.Count(gold)));
            Assert.IsTrue(session.Execute(player, Sell(item, 99)).Success);
            Assert.AreEqual((0, price * 5), (player.Inventory.Count(item), player.Inventory.Count(gold)));
            Assert.IsFalse(session.Execute(player, Sell(item, 1)).Success);
            Assert.IsFalse(session.Execute(player, Sell(item, -3)).Success);

            Assert.AreEqual(player.MaxEnergy - 2, player.Energy, "Every deal costs energy, no matter how much is sold");
            Rest();

            // Out of the selected slot only.
            player.Inventory.Clear();
            player.Inventory.Add(item, item.maxStack + 2);
            var fromSlot = new RunCommand(CommandKind.Sell, session.IndexOf(item), 0f, 99, 1);
            Assert.AreSame(item, session.FindSellable(player, station, 0));
            Assert.IsNull(session.FindSellable(player, station, 5), "An empty slot");
            Assert.IsTrue(session.Execute(player, fromSlot).Success);
            Assert.AreEqual((2, price * item.maxStack), (player.Inventory.Count(item), player.Inventory.Count(gold)));
            Assert.AreEqual(2, player.Inventory[1].Amount, "The other stack is kept");
            Assert.IsFalse(session.Execute(player, new RunCommand(CommandKind.Sell, session.IndexOf(item), 0f, 1, 6)).Success);

            var good = station.Goods[0];
            var buy = new RunCommand(CommandKind.Buy, RunSession.Address(0, 0));
            player.Inventory.Clear();
            Rest();
            StringAssert.Contains("gold", session.Execute(player, buy).Message);
            session.Storage.Add(gold, 10);
            player.Inventory.Add(gold, RunSession.BuyPrice(good));
            Assert.IsTrue(session.Execute(player, buy).Success);
            Assert.AreEqual(1, player.Inventory.Count(good.Resource));

            // The Manager pays the same as everybody.
            boss.Inventory.Clear();
            boss.Inventory.Add(gold, 40);
            Assert.IsTrue(session.Execute(boss, buy).Success);
            Assert.AreEqual(40 - RunSession.BuyPrice(good), boss.Inventory.Count(gold));
        }

        [Test]
        public void CartsCostGoldAndMaterialAndMakeTheTrainLonger()
        {
            var session = AtStation();
            var station = session.Stations[0];
            var player = session.AddPlayer(miner);
            var offer = station.Carts[0];
            var buy = new RunCommand(CommandKind.BuyCart, RunSession.Address(0, 0));
            player.Inventory.Add(gold, offer.Gold);
            Assert.IsFalse(session.Execute(player, buy).Success, "Materials are asked for too");
            foreach (var material in offer.Cart.materials) player.Inventory.Add(material.resource, material.amount);
            float rear = session.Train.RearX;
            int added = 0;
            session.CartAdded += _ => added++;
            Assert.IsTrue(session.Execute(player, buy).Success);
            Assert.AreEqual(1, added);
            Assert.AreEqual(0, player.Inventory.Count(gold));
            Assert.AreEqual(rear - offer.Cart.length, session.Train.RearX, 0.001f);
            Assert.IsFalse(session.IsBehindEngine(rear - 1f), "A cart is never in the way");
            player.Inventory.Add(gold, 99);
            foreach (var material in offer.Cart.materials) player.Inventory.Add(material.resource, material.amount);
            Assert.AreEqual("Already behind your train", session.Execute(player, buy).Message);
        }

        [Test]
        public void EveryRecipeWorksAndSpecialistsWorkForFree()
        {
            foreach (var cart in journey.carts)
            {
                for (int i = 0; i < cart.recipes.Length; i++)
                {
                    var session = new RunSession(balance, journey, 5);
                    var player = session.AddPlayer(manager);
                    var recipe = cart.recipes[i];
                    var craft = new RunCommand(CommandKind.Craft, RunSession.Address(session.IndexOf(cart), i));
                    foreach (var input in recipe.inputs) player.Inventory.Add(input.resource, input.amount);
                    Assert.IsFalse(session.Execute(player, craft).Success, "Not without the cart");
                    session.ApplyCart(session.IndexOf(cart));
                    Assert.AreEqual(i, session.FindRecipe(player, cart));
                    Assert.IsTrue(session.Execute(player, craft).Success);
                    Assert.AreEqual(recipe.output.amount, cart.keepsOutput ? session.StockOf(cart).Count(recipe.output.resource) : player.Inventory.Count(recipe.output.resource));
                    foreach (var input in recipe.inputs) Assert.AreEqual(0, player.Inventory.Count(input.resource));
                    Assert.AreEqual(player.MaxEnergy - 1, player.Energy);
                    StringAssert.StartsWith("Needs", session.Execute(player, craft).Message);
                }
            }
            var run = new RunSession(balance, journey, 5);
            run.ApplyCart(run.IndexOf(Cart("KitchenCart")));
            var cook = run.AddPlayer(hunter);
            cook.Inventory.Add(meat, 1);
            cook.Inventory.Add(Load<ResourceDefinition>("Berry"), 1);
            Assert.IsTrue(run.Execute(cook, new RunCommand(CommandKind.Craft, RunSession.Address(run.IndexOf(Cart("KitchenCart")), 0))).Success);
            Assert.AreEqual(cook.MaxEnergy, cook.Energy);
        }

        [Test]
        public void EachStorageCartTakesItsOwnGoodsAndCartsBurnMore()
        {
            var session = new RunSession(balance, journey, 5);
            var minerals = Cart("MineralCart");
            session.ApplyCart(session.IndexOf(minerals));
            session.ApplyCart(session.IndexOf(minerals));
            Assert.AreEqual(1, session.Train.Carts.Count, "One of each kind");
            Assert.AreEqual(balance.storageCapacity, session.Storage.Capacity);
            int stock = session.StockIndex(minerals);
            RunCommand Store(ResourceDefinition what) => new RunCommand(CommandKind.Store, session.IndexOf(what), stock);
            RunCommand Take(ResourceDefinition what) => new RunCommand(CommandKind.Take, session.IndexOf(what), stock);
            var owner = session.AddPlayer(miner);
            owner.Inventory.Add(stone, 2);
            owner.Inventory.Add(iron, 1);
            owner.Inventory.Add(log, 1);
            owner.Inventory.Add(meat, 1);
            Assert.IsTrue(session.Execute(owner, Store(stone)).Success);
            Assert.IsTrue(session.Execute(owner, Store(iron)).Success);
            Assert.IsFalse(session.Execute(owner, Store(log)).Success);
            Assert.IsFalse(session.Execute(owner, Store(meat)).Success);
            Assert.AreEqual((0, 2, 1), (session.Storage.Count(stone), session.Stored(stone), session.Stored(iron)));
            Assert.IsTrue(session.Execute(owner, Take(stone)).Success);
            Assert.AreEqual((1, 1), (owner.Inventory.Count(stone), session.Stored(stone)), "One at a time");
            owner.Inventory.Add(gold, 500);
            Assert.IsTrue(session.Execute(owner, Store(gold)).Success);
            Assert.AreEqual(500, session.StockOf(minerals).Count(gold), "Gold always fits");

            // Everything that can be found, made or bought has a cart.
            foreach (var cart in journey.carts.Where(c => c.IsStorage)) session.ApplyCart(session.IndexOf(cart));
            foreach (var resource in session.Resources)
                Assert.AreEqual(1, journey.carts.Count(c => c.Stores(resource)), resource.displayName);
            Assert.AreEqual(("LogCart", "MineralCart", "FoodCart"),
                (session.StorageFor(plank).name, session.StorageFor(steel).name, session.StorageFor(stew).name));

            float Burnt(int carts)
            {
                var run = new RunSession(balance, journey, 5);
                for (int i = 0; i < carts; i++) run.ApplyCart(i);
                run.Train.AddFuel(60f);
                run.Train.SetNotch(1);
                for (int i = 0; i < 500; i++) run.Train.Tick(Step, float.PositiveInfinity);
                return 60f - run.Train.Fuel;
            }
            Assert.AreEqual(Burnt(0) * (1f + balance.cartBurn), Burnt(1), 0.1f);
        }

        [Test]
        public void WorkUsesTheBagFirstAndThenTheStores()
        {
            var session = new RunSession(balance, journey, 5);
            foreach (var cart in journey.carts) session.ApplyCart(session.IndexOf(cart));
            var player = session.AddPlayer(hunter);
            var wood = session.StockOf(Cart("LogCart"));
            var ore = session.StockOf(Cart("MineralCart"));
            var food = session.StockOf(Cart("FoodCart"));
            wood.Add(log, 5);
            ore.Add(iron, 5);
            food.Add(meat, 5);
            food.Add(berry, 5);

            // Fuel.
            player.Inventory.Add(log, 1);
            var burn = new RunCommand(CommandKind.FeedFurnace, 0);
            Assert.IsTrue(session.Execute(player, burn).Success);
            Assert.AreEqual((0, 5), (player.Inventory.Count(log), wood.Count(log)));
            Assert.IsTrue(session.Execute(player, burn).Success);
            Assert.AreEqual(4, wood.Count(log));

            // Repairs, with a part of it from each.
            player.Inventory.Add(iron, 1);
            Assert.IsTrue(session.TryRepairTrain(player).Success);
            Assert.AreEqual((0, 4, 4), (player.Inventory.Count(iron), ore.Count(iron), wood.Count(log)));

            // Track is mended with what somebody carries, as long as the train is not right there.
            var far = new TrackBreak(balance.trackRepairReach + 0.1f);
            Assert.AreEqual("Needs 2 Iron + 3 Stone", session.TryRepairTrack(player, far).Message);
            ore.Add(stone, 5);
            Assert.AreEqual("Carry 2 Iron + 3 Stone, or bring the train closer", session.TryRepairTrack(player, far).Message);
            player.Inventory.Add(iron, 2);
            Assert.IsFalse(session.TryRepairTrack(player, far).Success);
            player.Inventory.Add(stone, 3);
            Assert.IsTrue(session.TryRepairTrack(player, far).Success);
            Assert.AreEqual((0, 4, 5), (player.Inventory.Count(iron) + player.Inventory.Count(stone), ore.Count(iron), ore.Count(stone)));
            player.Restore(9, 9);
            // Next to the train, its stores make up for what is missing in the bag.
            player.Inventory.Add(stone, 1);
            Assert.IsTrue(session.TryRepairTrack(player, new TrackBreak(balance.trackRepairReach - 0.1f)).Success);
            Assert.AreEqual((0, 2, 3), (player.Inventory.Count(stone), ore.Count(iron), ore.Count(stone)));
            player.Restore(9, 9);

            // Cooking in the furnace.
            Assert.AreSame(meat, session.FindCookable(player));
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Cook, session.IndexOf(meat))).Success);
            Assert.AreEqual((4, 1), (food.Count(meat), player.Inventory.Count(meat.cooksInto)));

            // The kitchen, and leaving something in it for the crew.
            var kitchen = Cart("KitchenCart");
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Craft, RunSession.Address(session.IndexOf(kitchen), 0))).Success);
            Assert.AreEqual((3, 4, 1), (food.Count(meat), food.Count(berry), player.Inventory.Count(stew)));
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Store, session.IndexOf(meat), session.StockIndex(kitchen))).Success);
            Assert.AreEqual((2, 1), (food.Count(meat), session.StockOf(kitchen).Count(meat)));
        }

        [Test]
        public void StacksEnergyAndSpeedAreAsAgreed()
        {
            Assert.AreEqual((10, 10, 5, 5, 3), (iron.maxStack, stone.maxStack, meat.maxStack, berry.maxStack, stew.maxStack));
            var session = new RunSession(balance, journey, 5);
            var digger = session.AddPlayer(miner);
            digger.Inventory.Add(gold, 100000);
            Assert.AreEqual(100000, digger.Inventory[0].Amount, "Gold has no limit");
            foreach (string name in new[] { "Lumberjack", "Miner", "Hunter", "Manager" })
            {
                var one = session.AddPlayer(Load<CharacterClassDefinition>(name));
                Assert.AreEqual(name == "Manager" ? 0 : 1, session.EnergyCost(one, ActionKind.Trade), name);
                foreach (var repair in new[] { ActionKind.RepairTrain, ActionKind.RepairTrack })
                    Assert.AreEqual(name == "Miner" ? 2f : 1f, session.WorkSpeed(one, repair), name);
            }
            foreach (var biome in journey.biomes)
                foreach (var spawn in biome.nodes.Where(n => n.node.action == ActionKind.Chop))
                {
                    Assert.IsTrue(spawn.node.rareDrop == null || !spawn.node.rareDrop.IsFood, spawn.node.name);
                    Assert.IsFalse(spawn.node.drops.Any(d => d.resource.IsFood), spawn.node.name);
                }
            Assert.IsFalse(session.Resources.Any(r => r.name == "Coal"), "No coal for now");
        }

        [Test]
        public void OnlyTheManagerDealsForFree()
        {
            var session = AtStation();
            var station = session.Stations[0];
            foreach (var who in new[] { manager, miner })
            {
                var player = session.AddPlayer(who);
                int cost = who == manager ? 0 : 1;
                player.Inventory.Add(gold, 200);
                foreach (var material in session.CartPrice(station.Carts[0])) player.Inventory.Add(material.resource, material.amount);
                Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Buy, RunSession.Address(0, 0))).Success);
                Assert.AreEqual(player.MaxEnergy - cost, player.Energy, "Buying");
                if (who == miner)
                {
                    Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.BuyCart, RunSession.Address(0, 0))).Success);
                    Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.AcceptQuest, RunSession.Address(0, 0))).Success);
                    Assert.AreEqual(player.MaxEnergy - 3, player.Energy, "A cart and a job");
                }
                player.SpendEnergy(player.Energy);
                Assert.AreEqual(who == manager, session.Execute(player, new RunCommand(CommandKind.Buy, RunSession.Address(0, 0))).Success, "Exhausted");
            }
        }

        [Test]
        public void ThereIsLessOfEverythingButTrees()
        {
            float wood = 0f, rest = 0f, animals = 0f, woodBefore = 0f, restBefore = 0f, animalsBefore = 0f;
            var full = UnityEngine.Object.Instantiate(journey);
            full.abundance = 1f;
            for (int seed = 1; seed <= 200; seed++)
            {
                var now = new WorldGenerator(journey, seed);
                var before = new WorldGenerator(full, seed);
                Assert.AreEqual(before.Generate(0).Nodes.Count, now.Generate(0).Nodes.Count, "The start is as it was");
                for (int i = 1; i < 30; i++)
                {
                    var a = now.Generate(i);
                    var b = before.Generate(i);
                    wood += a.Nodes.Count(n => n.Definition.action == ActionKind.Chop);
                    woodBefore += b.Nodes.Count(n => n.Definition.action == ActionKind.Chop);
                    rest += a.Nodes.Count(n => n.Definition.action != ActionKind.Chop);
                    restBefore += b.Nodes.Count(n => n.Definition.action != ActionKind.Chop);
                    animals += a.Creatures.Count(c => c.Y >= 0f);
                    animalsBefore += b.Creatures.Count(c => c.Y >= 0f);
                }
            }
            TestContext.WriteLine($"Others {rest / restBefore}, animals {animals / animalsBefore}");
            Assert.AreEqual(woodBefore, wood);
            Assert.That(rest / restBefore, Is.InRange(0.83f, 0.89f));
            Assert.That(animals / animalsBefore, Is.InRange(0.82f, 0.88f));
        }

        [Test]
        public void HandsOnlyWorkOnWhatLiesInTheCart()
        {
            var session = new RunSession(balance, journey, 5);
            var workshop = Cart("WorkshopCart");
            var boss = session.AddPlayer(manager);
            var hand = session.AddPlayer(Load<CharacterClassDefinition>("Lumberjack"));
            hand.IsOnTheirOwn = true;
            int stock = session.StockIndex(workshop);
            RunCommand Put(ResourceDefinition what) => new RunCommand(CommandKind.Store, session.IndexOf(what), stock);
            boss.Inventory.Add(log, 2);
            boss.Inventory.Add(iron, 1);
            Assert.IsFalse(session.Execute(boss, Put(log)).Success, "Not without the cart");
            session.ApplyCart(session.IndexOf(workshop));
            session.Storage.Add(log, 5);
            Assert.AreEqual(-1, session.FindRecipe(hand, workshop), "Other logs are left alone");
            Assert.AreEqual(0, session.FindRecipe(boss, workshop));
            Assert.IsFalse(session.Execute(boss, Put(iron)).Success, "Nothing to saw");
            Assert.IsTrue(session.Execute(boss, Put(log)).Success);
            Assert.AreEqual((2, 5), (session.StockOf(workshop).Count(log), session.Stored(log)), "Waiting logs are not counted as stored");
            var saw = new RunCommand(CommandKind.Craft, RunSession.Address(session.IndexOf(workshop), 0));
            Assert.IsTrue(session.Execute(hand, saw).Success);
            Assert.IsTrue(session.Execute(hand, saw).Success);
            Assert.IsFalse(session.Execute(hand, saw).Success);
            Assert.AreEqual((0, 4, 5), (hand.Inventory.Count(plank), session.StockOf(workshop).Count(plank), session.Storage.Count(log)));
            Assert.AreEqual(4, session.Stored(plank), "Planks in the workshop are there for everybody");
            Assert.IsTrue(session.Execute(boss, new RunCommand(CommandKind.Take, session.IndexOf(plank), stock)).Success);
            Assert.AreEqual((1, 3), (boss.Inventory.Count(plank), session.StockOf(workshop).Count(plank)));
            session.StockOf(workshop).Add(plank, 99);
            Assert.AreEqual("No room left in the cart", session.Execute(boss, saw).Message);
        }

        [Test]
        public void BetterMaterialsAreUsedAtTheRightTime()
        {
            var session = new RunSession(balance, journey, 5);
            var player = session.AddPlayer(miner);
            player.Inventory.Add(steel, 2);
            player.Inventory.Add(iron, 2);
            Assert.AreEqual((1, 4), (session.Train.Health, session.Train.MaxHealth));
            Assert.IsTrue(session.TryRepairTrain(player).Success);
            Assert.AreEqual((3, 1, 2), (session.Train.Health, player.Inventory.Count(steel), player.Inventory.Count(iron)), "Steel mends two");
            Assert.IsTrue(session.TryRepairTrain(player).Success);
            Assert.AreEqual((4, 1, 0), (session.Train.Health, player.Inventory.Count(steel), player.Inventory.Count(iron)), "Iron will do for the last one");
            session.Train.TakeDamage(1);
            Assert.IsTrue(session.TryRepairTrain(player).Success);
            Assert.AreEqual((4, 0), (session.Train.Health, player.Inventory.Count(steel)), "Better than nothing");
            player.Inventory.Add(plank, 2);
            Assert.AreSame(plank, session.TrackRepairPrice(player, new TrackBreak(99f))[0].resource);
        }

        [Test]
        public void ACopyHasTheSameTrain()
        {
            var host = AtStation();
            var guest = RunSession.Follow(balance, journey, 1234, host.Capture());
            guest.Tick(Step);
            Assert.AreEqual(host.Stations[0].Shop.displayName, guest.Stations[0].Shop.displayName);
            foreach (var cart in journey.carts.Take(2)) host.ApplyCart(host.IndexOf(cart));
            foreach (var cart in host.Train.Carts) guest.ApplyCart(guest.IndexOf(cart));
            Assert.AreEqual(host.Train.RearX, guest.Train.RearX, 0.01f);
            Assert.AreEqual(host.Storage.Capacity, guest.Storage.Capacity);
        }

        [Test]
        public void TheFirstStretchPaysForACart()
        {
            float worth = 0f;
            const int Seeds = 200;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var world = new WorldGenerator(journey, seed);
                for (int i = 1; i < journey.firstStretch - 1; i++)
                    foreach (var node in world.Generate(i).Nodes)
                        worth += node.Definition.drops.Sum(d => d.amount * (d.resource == log ? journey.sellGoldWhereSold : journey.sellGold)) / (float)Seeds;
            }
            TestContext.WriteLine($"Worth of the first stretch: {worth}");
            // Half of it buys the cheapest cart; all of it does not buy everything.
            Assert.Greater(worth * 0.5f, journey.carts.Min(c => c.gold));
            Assert.Less(worth, journey.carts.Sum(c => c.gold) * 1.2f);
        }
    }
}
