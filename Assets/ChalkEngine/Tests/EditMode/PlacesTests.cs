using System.Collections.Generic;
using System.Linq;
using ChalkEngine.Core;
using NUnit.Framework;
using UnityEditor;

namespace ChalkEngine.Tests
{
    /// <summary>What stations lack, what lies between them, carts that are lost and weapons that get better.</summary>
    public sealed class PlacesTests
    {
        private const float Step = 0.02f;

        private GameBalance balance;
        private JourneyDefinition journey;
        private ResourceDefinition log, plank, steel, iron, gold;
        private CharacterClassDefinition miner, hunter;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = Load<GameBalance>("GameBalance");
            journey = Load<JourneyDefinition>("Journey");
            log = Load<ResourceDefinition>("Log");
            plank = Load<ResourceDefinition>("Plank");
            steel = Load<ResourceDefinition>("Steel");
            iron = Load<ResourceDefinition>("Iron");
            gold = Load<ResourceDefinition>("Gold");
            miner = Load<CharacterClassDefinition>("Miner");
            hunter = Load<CharacterClassDefinition>("Hunter");
        }

        private IEnumerable<StationPlan> Stations(int seed, int count)
        {
            var world = new WorldGenerator(journey, seed);
            for (int i = 0, found = 0; found < count; i++)
                if (world.IsStation(i))
                {
                    found++;
                    yield return world.Generate(i).Station;
                }
        }

        [Test]
        public void StationsUsuallyLackOneOfThreeThings()
        {
            int complete = 0, all = 0, withSteel = 0, shops = 0;
            var lacking = new int[3];
            for (int seed = 1; seed <= 300; seed++)
            {
                var before = -1;
                foreach (var station in Stations(seed, 6))
                {
                    var missing = new[] { station.HasBoard, station.HasShop, station.HasYard }.Select((has, i) => (has, i)).Where(p => !p.has).Select(p => p.i).ToArray();
                    Assert.LessOrEqual(missing.Length, 1);
                    all++;
                    Assert.AreEqual(station.HasBoard, station.Quests.Length > 0);
                    Assert.AreEqual(station.HasShop, station.Goods.Length > 0);
                    Assert.AreEqual(station.HasYard, station.Carts.Length > 0);
                    if (!station.HasYard) Assert.AreEqual(0, station.SpeedGold);
                    if (station.HasShop)
                    {
                        shops++;
                        Assert.IsTrue(station.Sells(log));
                        if (station.Sells(steel)) withSteel++;
                    }
                    if (missing.Length == 0) complete++;
                    else
                    {
                        Assert.AreNotEqual(before, missing[0], "Never the same thing twice in a row");
                        lacking[missing[0]]++;
                    }
                    before = missing.Length == 0 ? -1 : missing[0];
                }
            }
            TestContext.WriteLine($"{all} stations: {complete} complete, without board/shop/yard {string.Join("/", lacking)}; steel in {withSteel} of {shops} shops");
            Assert.That(complete / (float)all, Is.InRange(0.04f, 0.13f), "Very rarely");
            foreach (int count in lacking) Assert.That(count / (float)all, Is.InRange(0.24f, 0.38f));
            Assert.That(withSteel / (float)shops, Is.InRange(0.03f, 0.2f), "Steel is rare");
        }

        [Test]
        public void EveryJobCanBeHandedIn()
        {
            int skipping = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var stations = Stations(seed, 8).ToArray();
                foreach (var quest in stations.Take(6).SelectMany(s => s.Quests).Where(q => q.Kind != QuestKind.Hunt))
                {
                    Assert.IsTrue(stations[quest.Station].HasBoard, quest.Text);
                    if (quest.SkipsOne) skipping++;
                }
            }
            Assert.Greater(skipping, 0);
        }

        [Test]
        public void EverythingTurnsUpInTime()
        {
            for (int seed = 1; seed <= 150; seed++)
            {
                var stations = Stations(seed, 11).ToArray();
                var carts = stations.SelectMany(s => s.Carts.Select(c => c.Cart)).Distinct().ToArray();
                CollectionAssert.AreEquivalent(journey.carts, carts, "Seed " + seed);
                Assert.GreaterOrEqual(stations.Count(s => s.SpeedGold > 0), 2);
            }
        }

        [Test]
        public void AFasterEngineTakesSteelAndPlanks()
        {
            CollectionAssert.AreEquivalent(new[] { steel, plank }, journey.speedMaterials.Select(m => m.resource));
            var session = new RunSession(balance, journey, 1);
            var station = Enumerable.Range(1, 50).SelectMany(seed => Stations(seed, 3)).First(s => s.SpeedGold > 0);
            CollectionAssert.IsSupersetOf(session.SpeedPrice(station).Select(p => p.resource), new[] { steel, plank });
        }

        [Test]
        public void PlacesLieWhereThereIsRoomAndTheSameForASeed()
        {
            var kinds = new Dictionary<PlaceKind, int>();
            var chill = Load<GameModeDefinition>("ModeChill");
            for (int seed = 1; seed <= 150; seed++)
            {
                var world = new WorldGenerator(journey, seed);
                var twin = new WorldGenerator(journey, seed);
                var calm = new WorldGenerator(journey, seed, chill);
                int first = -1;
                for (int i = 0; i < 40; i++)
                {
                    var plan = world.Generate(i);
                    Assert.AreNotEqual(PlaceKind.Barricade, calm.Generate(i).Place != null ? calm.Generate(i).Place.kind : PlaceKind.Bridge, "Nothing to stop in Chill");
                    if (plan.Place == null) continue;
                    if (first < 0) first = i;
                    var same = twin.Generate(i);
                    Assert.AreEqual((plan.Place, plan.PlaceX, plan.PlaceCart), (same.Place, same.PlaceX, same.PlaceCart));
                    Assert.IsNull(plan.Station);
                    Assert.IsNull(plan.Secret);
                    Assert.IsNull(plan.BrokenTrackX);
                    Assert.IsTrue(plan.Nodes.All(n => System.Math.Abs(n.X - plan.PlaceX) >= plan.Place.clearance - 0.01f));
                    Assert.AreEqual(plan.Place.kind == PlaceKind.Wreck, plan.PlaceCart != null);
                    kinds.TryGetValue(plan.Place.kind, out int count);
                    kinds[plan.Place.kind] = count + 1;
                }
                Assert.That(first, Is.InRange(3, 20));
            }
            Assert.AreEqual(3, kinds.Count);
            Assert.Less(kinds.Values.Max(), kinds.Values.Min() * 2);
        }

        /// <summary>A run whose train stands right before the first place, which is of this kind.</summary>
        private RunSession At(PlaceKind kind, out PlaceState place)
        {
            var only = UnityEngine.Object.Instantiate(journey);
            only.places = only.places.Where(p => p.kind == kind).ToArray();
            var session = new RunSession(balance, only, 3);
            session.Train.Repair();
            session.Train.Repair();
            Drive(session, () => session.Places.Count > 0 && session.Train.FrontX > session.Places.First().Start - 12f);
            place = session.Places.First();
            return session;
        }

        private static void Drive(RunSession session, System.Func<bool> until, int notch = 2)
        {
            for (int i = 0; !until(); i++)
            {
                Assert.Less(i, 60000, "Never got there");
                Assert.IsFalse(session.IsOver);
                session.Train.AddFuel(60f);
                session.Train.SetNotch(notch);
                if (session.NextBreak() is { } gap) session.ApplyRepaired(gap.Id);
                session.Tick(Step);
            }
            session.Train.SetNotch(0);
            while (session.Train.Speed > 0f) session.Tick(Step);
        }

        private static ActionResult Use(RunSession session, PlayerState player, PlaceState place, int option = 0) =>
            session.Execute(player, new RunCommand(CommandKind.UsePlace, RunSession.Address(place.Id, option)));

        [Test]
        public void AWeakBridgeWantsPlanksOrPatience([Values("fast", "slow", "braced")] string how)
        {
            var session = At(PlaceKind.Bridge, out var bridge);
            Assert.AreSame(bridge, session.NextWeakBridge());
            int health = session.Train.Health;
            if (how == "braced")
            {
                var player = session.AddPlayer(miner);
                StringAssert.StartsWith("Needs", Use(session, player, bridge).Message);
                player.Inventory.Add(plank, 3);
                Assert.IsTrue(Use(session, player, bridge).Success);
                Assert.AreEqual(0, player.Inventory.Count(plank));
                Assert.AreNotSame(bridge, session.NextWeakBridge());
                Assert.IsFalse(Use(session, player, bridge).Success, "Once is enough");
            }
            Drive(session, () => session.Train.RearX > bridge.End, how == "slow" ? 1 : 2);
            Assert.AreEqual(how == "fast" ? health - 1 : health, session.Train.Health);
            Assert.AreEqual(how == "fast" ? PlaceStage.Spent : how == "slow" ? PlaceStage.New : PlaceStage.Used, bridge.Stage);
            Assert.AreNotSame(bridge, session.NextWeakBridge());
        }

        [Test]
        public void AnAbandonedCartIsRepairedOrTakenApart()
        {
            var session = At(PlaceKind.Wreck, out var wreck);
            var player = session.AddPlayer(miner);
            StringAssert.StartsWith("Needs", Use(session, player, wreck).Message);
            player.Inventory.Add(plank, 5);
            player.Inventory.Add(iron, 3);
            Assert.IsTrue(Use(session, player, wreck).Success);
            CollectionAssert.AreEqual(new[] { wreck.Cart }, session.Train.Carts);
            Assert.IsFalse(Use(session, player, wreck, 1).Success, "It hangs on the train now");

            session = At(PlaceKind.Wreck, out wreck);
            player = session.AddPlayer(miner);
            session.ApplyCart(session.IndexOf(wreck.Cart));
            player.Inventory.Add(plank, 5);
            player.Inventory.Add(iron, 3);
            Assert.AreEqual("You have one of these already", Use(session, player, wreck).Message);
            int lying = session.Items.Count;
            Assert.IsTrue(Use(session, player, wreck, 1).Success);
            Assert.AreEqual(lying + wreck.Definition.spoils.Sum(s => s.amount), session.Items.Count);
            Assert.IsFalse(Use(session, player, wreck, 1).Success);
        }

        [Test]
        public void ABarricadeStopsTheEraserForAWhile()
        {
            var session = At(PlaceKind.Barricade, out var gate);
            var player = session.AddPlayer(miner);
            player.Inventory.Add(plank, 4);
            Assert.AreEqual("Only once the train is through", Use(session, player, gate).Message);
            Drive(session, () => session.Train.RearX > gate.X + 1f);
            Assert.IsTrue(Use(session, player, gate).Success);
            float behind = 0f;
            for (int i = 0; !session.Eraser.IsHeld; i++)
            {
                Assert.Less(i, 60000);
                session.Train.AddFuel(60f);
                session.Train.SetNotch(2);
                if (session.NextBreak() is { } gap) session.ApplyRepaired(gap.Id);
                session.Tick(Step);
            }
            for (; session.Eraser.IsHeld; behind += Step)
            {
                Assert.AreEqual(gate.X, session.Eraser.X, 0.1f);
                session.Tick(Step);
            }
            Assert.AreEqual(gate.Definition.holdSeconds, behind, 0.1f);
            Assert.AreEqual(PlaceStage.Spent, gate.Stage);
            for (int i = 0; i < 100; i++) session.Tick(Step);
            Assert.Greater(session.Eraser.X, gate.X, "And on it goes");
        }

        [Test]
        public void TheEraserTakesOneCartAfterTheOther()
        {
            var session = new RunSession(balance, journey, 1);
            var guest = RunSession.Follow(balance, journey, 1, session.Capture());
            var store = journey.carts.First(c => c.IsStorage);
            foreach (var cart in new[] { journey.carts.First(c => !c.IsStorage), store })
            {
                session.ApplyCart(session.IndexOf(cart));
                guest.ApplyCart(session.IndexOf(cart));
            }
            var kept = session.Resources.First(r => session.StockOf(store).Add(r, 3) == 3);
            var lost = new List<CartDefinition>();
            session.CartLost += lost.Add;
            session.CartLost += _ => guest.ApplyCartLost();
            session.Train.AddFuel(1f);
            session.Train.SetNotch(1);
            for (int i = 0; !session.IsOver; i++)
            {
                Assert.Less(i, 60000);
                session.Tick(Step);
                if (!session.IsOver) Assert.Less(session.Eraser.X, session.Train.RearX, "The rest is safe for now");
                if (lost.Count == 1) Assert.AreEqual(0, session.StockOf(store).Count(kept), "With all that was in it");
            }
            CollectionAssert.AreEqual(new[] { store, journey.carts.First(c => !c.IsStorage) }, lost, "The last one first");
            Assert.AreEqual(RunEndReason.TrainErased, session.EndReason);
            Assert.AreEqual(0, guest.Train.Carts.Count);
        }

        [Test]
        public void ABetterWeaponSavesOneHit()
        {
            var session = new RunSession(balance, journey, 1);
            var cart = journey.carts.First(c => c.ImprovesWeapons);
            var player = session.AddPlayer(hunter);
            var other = session.AddPlayer(miner);
            var upgrade = new RunCommand(CommandKind.UpgradeWeapon);
            foreach (var item in cart.weaponCost) player.Inventory.Add(item.resource, item.amount * 2);
            Assert.IsFalse(session.Execute(player, upgrade).Success, "Not without the cart");
            session.ApplyCart(session.IndexOf(cart));
            StringAssert.StartsWith("Needs", session.Execute(other, upgrade).Message);
            Assert.IsTrue(session.Execute(player, upgrade).Success);
            Assert.IsTrue(player.HasBetterWeapon);
            Assert.IsFalse(other.HasBetterWeapon, "Everybody for themselves");
            foreach (var item in cart.weaponCost) Assert.AreEqual(item.amount, player.Inventory.Count(item.resource));
            Assert.IsFalse(session.Execute(player, upgrade).Success, "Only once");

            var crews = new[] { "Lumberjack", "Manager", "Miner", "Hunter" }.Select(Load<CharacterClassDefinition>).ToArray();
            TestContext.WriteLine("creature | health | bite | venom | " + string.Join(" | ", crews.Select(c => c.displayName + " (" + c.weapon + ")")));
            foreach (var kind in new[] { "Wolf", "Spider", "Crow", "Eagle", "Snake", "Deer", "Rabbit", "Bird", "Tumbleweed" }.Select(Load<CreatureDefinition>))
            {
                string line = $"{kind.displayName} | {kind.maxHealth} | {kind.biteDamage} | {kind.venom}";
                foreach (var crew in crews)
                {
                    int hits = RunSession.HitsNeeded(crew, kind), fewer = RunSession.HitsNeeded(crew, kind, true);
                    int damage = RunSession.Damage(crew, kind), more = RunSession.Damage(crew, kind, true);
                    Assert.AreEqual(System.Math.Max(1, hits - 1), fewer);
                    Assert.IsTrue(damage * hits >= kind.maxHealth && damage * (hits - 1) < kind.maxHealth);
                    Assert.IsTrue(more * fewer >= kind.maxHealth && more * (fewer - 1) < kind.maxHealth);
                    line += $" | {hits} x {damage} > {fewer} x {more}";
                }
                TestContext.WriteLine(line);
            }
            Assert.AreEqual(1, RunSession.HitsNeeded(hunter, Load<CreatureDefinition>("Wolf"), true), "One arrow for a wolf");
        }

        [Test]
        public void ATumbleweedIsWorthCatching()
        {
            var weed = Load<CreatureDefinition>("Tumbleweed");
            Assert.IsFalse(weed.IsHostile);
            var land = journey.biomes.Single(b => b.creatures.Any(c => c.creature == weed));
            var found = new HashSet<ResourceDefinition>();
            for (int seed = 1; seed <= 25; seed++)
            {
                var session = new RunSession(balance, land, seed);
                session.Tick(Step);
                foreach (var creature in session.Creatures.ToArray()) session.ApplyCreatureGone(creature.Id);
                var player = session.AddPlayer(miner);
                player.MoveTo(10f, 0.75f, false);
                int kind = session.CreatureKinds.ToList().IndexOf(weed);
                session.ApplyCreature(new CreatureSnapshot { Id = 5000, Kind = (byte)kind, Health = 1, Facing = 1, X = 18f });
                var rolling = session.FindCreature(5000);
                int before = session.Items.Count;
                for (int i = 0; i < 500 && rolling.X > player.X + 1f; i++) session.Tick(Step);
                Assert.LessOrEqual(rolling.X, player.X + 1.01f, "The wind brings it");
                Assert.AreEqual(player.MaxHealth, player.Health);
                Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Swing, 0, player.X, player.Y, 1)).Success);
                Assert.IsNull(session.FindCreature(5000));
                Assert.AreEqual(before + 1, session.Items.Count);
                found.Add(session.Items.OrderBy(i => i.Id).Last().Resource);
            }
            CollectionAssert.IsSubsetOf(found, weed.randomDrops);
            Assert.Greater(found.Count, 2);
        }

        [Test]
        public void GuestsHearAboutPlaces()
        {
            var only = UnityEngine.Object.Instantiate(journey);
            only.places = only.places.Where(p => p.kind == PlaceKind.Bridge).ToArray();
            var session = At(PlaceKind.Bridge, out var bridge);
            var guest = RunSession.Follow(balance, only, 3, session.Capture());
            guest.ApplyPlace(bridge.Id, (int)PlaceStage.Used);
            guest.Tick(Step);
            Assert.AreEqual(PlaceStage.Used, guest.FindPlace(bridge.Id).Stage, "Even if the news came before the bridge was drawn");
            Assert.AreEqual(bridge.X, guest.FindPlace(bridge.Id).X);
            var player = session.AddPlayer(miner);
            foreach (int nonsense in new[] { 999999, -5, RunSession.Address(bridge.Id, 1) })
                Assert.IsFalse(session.Execute(player, new RunCommand(CommandKind.UsePlace, nonsense)).Success);
        }

        [Test]
        public void WindAndLeavesAreAsAgreed()
        {
            foreach (var land in journey.biomes)
            {
                Assert.AreEqual(land.name.Contains("Mountains"), land.gusts, land.name);
                foreach (var weather in land.weather.Where(w => w.name.StartsWith("Leaves"))) Assert.LessOrEqual(weather.perSecond, 1f);
            }
        }
    }
}
