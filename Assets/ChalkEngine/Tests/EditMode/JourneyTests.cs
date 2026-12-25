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
        private JourneyDefinition journey;
        private ResourceDefinition log, iron, stone, gold, coal, plank, steel, meat;
        private CharacterClassDefinition miner, manager, hunter;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = Load<GameBalance>("GameBalance");
            journey = Load<JourneyDefinition>("Journey");
            log = Load<ResourceDefinition>("Log");
            iron = Load<ResourceDefinition>("Iron");
            stone = Load<ResourceDefinition>("Stone");
            gold = Load<ResourceDefinition>("Gold");
            coal = Load<ResourceDefinition>("Coal");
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
                    session.Storage.Add(log, 1);
                    session.Storage.Add(stone, 1);
                    session.TryRepairTrack(driver, gap);
                }
                session.Tick(Step);
            }
            session.Train.SetNotch(0);
            while (session.Train.Speed > 0f) session.Tick(Step);
            foreach (var resource in session.Resources) session.Storage.Remove(resource, 99);
            session.RemovePlayer(driver, 0f, 0f);
            Assert.AreEqual(1, session.Stations.Count);
            return session;
        }

        [Test]
        public void TheRouteIsTheSameForASeedAndAlwaysSurvivable()
        {
            float trainLength = balance.trainLength;
            for (int seed = 1; seed <= 150; seed++)
            {
                var a = new WorldGenerator(journey, seed);
                var b = new WorldGenerator(journey, seed);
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
                    Assert.IsTrue(plan.Nodes.Any(n => Gives(n.Definition, stone) && n.X < rear), "No free stone, seed " + seed);
                    // A long train hides all of that, so the segment behind the gap has it too.
                    var next = a.Generate(i + 1);
                    Assert.IsTrue(next.Nodes.Any(n => Gives(n.Definition, log)) && next.Nodes.Any(n => Gives(n.Definition, stone)));
                }
                Assert.GreaterOrEqual(visited.Count, 3);
            }
        }

        private static bool Gives(GatherNodeDefinition node, ResourceDefinition resource) => node.drops.Any(d => d.resource == resource);

        [Test]
        public void ThereIsAQuarterLessToFind()
        {
            float early = 0f, late = 0f;
            var forest = JourneyDefinition.Only(journey.biomes[0]);
            for (int seed = 1; seed <= 300; seed++)
            {
                var world = new WorldGenerator(forest, seed);
                for (int i = 1; i <= 2; i++) early += world.Generate(i).Nodes.Count / 600f;
                for (int i = 10; i < 20; i++) late += world.Generate(i).Nodes.Count / 3000f;
            }
            // It was 6.4 and 5.6.
            Assert.That(early, Is.InRange(4.5f, 5.1f));
            Assert.That(late, Is.InRange(3.9f, 4.6f));
        }

        [Test]
        public void EveryShopAndCartTurnsUpSoon()
        {
            for (int seed = 1; seed <= 100; seed++)
            {
                var world = new WorldGenerator(journey, seed);
                var stations = Enumerable.Range(0, 60).Select(i => world.Generate(i).Station).Where(s => s != null).Take(4).ToArray();
                Assert.AreEqual(4, stations.Length);
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, stations.Select(s => s.Number));
                CollectionAssert.AreEquivalent(journey.carts, stations.Take(2).SelectMany(s => s.Carts).Select(c => c.Cart));
                CollectionAssert.AreEquivalent(journey.shops.Select(s => s.displayName), stations.Select(s => s.Shop.displayName));
                foreach (var station in stations) CollectionAssert.IsSubsetOf(station.Goods.Select(g => g.Resource), station.Shop.goods);
            }
        }

        [Test]
        public void NoStationIsAGoldMachine()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var session = AtStation(seed);
                var station = session.Stations[0];
                foreach (var who in new[] { manager, miner })
                {
                    var player = session.AddPlayer(who);
                    Assert.AreEqual(0, session.SellPrice(player, station, gold));
                    foreach (var good in station.Goods)
                    {
                        Assert.Greater(session.BuyPrice(player, good), 0);
                        Assert.AreEqual(0, session.SellPrice(player, station, good.Resource));
                    }
                    foreach (var recipe in journey.carts.SelectMany(c => c.recipes))
                        if (recipe.inputs.All(input => station.Sells(input.resource)))
                            Assert.AreEqual(0, session.SellPrice(player, station, recipe.output.resource));
                }
            }
        }

        [Test]
        public void BuyingAndSellingMovesGold()
        {
            var session = AtStation();
            var station = session.Stations[0];
            var player = session.AddPlayer(miner);
            var boss = session.AddPlayer(manager);
            var wares = session.Resources.Where(r => session.SellPrice(player, station, r) > 0).ToArray();
            Assert.GreaterOrEqual(wares.Length, 3, "Always something to sell");
            foreach (var one in wares) Assert.GreaterOrEqual(session.SellPrice(boss, station, one), session.SellPrice(player, station, one));
            Assert.IsTrue(wares.Any(w => session.SellPrice(boss, station, w) > session.SellPrice(player, station, w)), "The Manager haggles");

            RunCommand Sell(ResourceDefinition what, int amount) => new RunCommand(CommandKind.Sell, session.IndexOf(what), 0f, amount);
            var item = wares[0];
            player.Inventory.Add(item, 5);
            int price = session.SellPrice(player, station, item);
            Assert.IsTrue(session.Execute(player, Sell(item, 1)).Success);
            Assert.AreEqual((4, price), (player.Inventory.Count(item), player.Inventory.Count(gold)));
            Assert.IsTrue(session.Execute(player, Sell(item, 99)).Success);
            Assert.AreEqual((0, price * 5), (player.Inventory.Count(item), player.Inventory.Count(gold)));
            Assert.IsFalse(session.Execute(player, Sell(item, 1)).Success);
            Assert.IsFalse(session.Execute(player, Sell(item, -3)).Success);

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
            Assert.LessOrEqual(session.BuyPrice(boss, good), session.BuyPrice(player, good));
            var buy = new RunCommand(CommandKind.Buy, RunSession.Address(0, 0));
            player.Inventory.Clear();
            StringAssert.Contains("gold", session.Execute(player, buy).Message);
            session.Storage.Add(gold, 10);
            player.Inventory.Add(gold, session.BuyPrice(player, good));
            Assert.IsTrue(session.Execute(player, buy).Success);
            Assert.AreEqual(1, player.Inventory.Count(good.Resource));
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
            Assert.IsTrue(session.IsBehindTrain(rear - 1f), "The cart covers what is behind it");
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
                    Assert.AreEqual(recipe.output.amount, player.Inventory.Count(recipe.output.resource));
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
        public void StorageCartMakesRoomAndCartsBurnMore()
        {
            var session = new RunSession(balance, journey, 5);
            session.ApplyCart(session.IndexOf(Cart("StorageCart")));
            session.ApplyCart(session.IndexOf(Cart("StorageCart")));
            Assert.AreEqual(1, session.Train.Carts.Count, "One of each kind");
            var cart = Cart("StorageCart");
            Assert.AreEqual(balance.storageCapacity, session.Storage.Capacity);
            Assert.AreEqual(cart.extraStorage, session.StockOf(cart).Capacity);
            Assert.AreSame(cart, session.StorageCart);
            var owner = session.AddPlayer(miner);
            owner.Inventory.Add(iron, 3);
            var store = new RunCommand(CommandKind.Store, session.IndexOf(iron), session.StockIndex(cart));
            Assert.IsTrue(session.Execute(owner, store).Success);
            Assert.AreEqual((0, 3, 3), (session.Storage.Count(iron), session.Stored(iron), session.Available(owner, iron)));
            Assert.IsTrue(session.Execute(owner, new RunCommand(CommandKind.Take, session.IndexOf(iron), session.StockIndex(cart))).Success);
            Assert.AreEqual((1, 2), (owner.Inventory.Count(iron), session.Stored(iron)));

            float Burnt(RunSession run)
            {
                run.Train.AddFuel(60f);
                run.Train.SetNotch(1);
                for (int i = 0; i < 500; i++) run.Train.Tick(Step, float.PositiveInfinity);
                return 60f - run.Train.Fuel;
            }
            Assert.AreEqual(Burnt(new RunSession(balance, journey, 5)) * (1f + balance.cartBurn), Burnt(session), 0.1f);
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
            Assert.AreEqual((4, 5), (hand.Inventory.Count(plank), session.Storage.Count(log)));
        }

        [Test]
        public void BetterMaterialsAndCoalAreUsedAtTheRightTime()
        {
            var session = new RunSession(balance, journey, 5);
            var player = session.AddPlayer(miner);
            player.Inventory.Add(coal, 1);
            Assert.AreSame(coal, session.FindFuel(player));
            player.Inventory.Add(log, 1);
            Assert.AreSame(log, session.FindFuel(player), "Logs first");
            Assert.Greater(coal.fuelValue, log.fuelValue);

            player.Inventory.Add(steel, 1);
            player.Inventory.Add(iron, 1);
            Assert.IsTrue(session.TryRepairTrain(player).Success);
            Assert.AreEqual((0, 1, 1), (player.Inventory.Count(steel), player.Inventory.Count(iron), player.Inventory.Count(log)));
            player.Inventory.Add(plank, 2);
            Assert.AreSame(plank, session.TrackRepairPrice(player)[0].resource);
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
                        worth += node.Definition.drops.Sum(d => d.amount * d.resource.goldValue) / (float)Seeds;
            }
            TestContext.WriteLine($"Worth of the first stretch: {worth}");
            // Half of it sold at an average rate buys the cheapest cart; all of it does not buy everything.
            Assert.Greater(worth * 0.5f * 0.6f, journey.carts.Min(c => c.gold));
            Assert.Less(worth * 0.6f, journey.carts.Sum(c => c.gold) * 1.2f);
        }
    }
}
