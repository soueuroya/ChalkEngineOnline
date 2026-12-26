using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ChalkEngine.Core;
using ChalkEngine.Game;
using ChalkEngine.Online;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ChalkEngine.Tests
{
    /// <summary>
    /// Several copies of the game in one process, connected over the real transport on this computer only.
    /// Every copy has its own scene and its own physics.
    /// </summary>
    public sealed class CoopTests
    {
        private const string Localhost = "127.0.0.1";
        private static ushort nextPort = 7810;

        private sealed class Seat
        {
            public Scene Scene;
            public RunController Run;
            public CoopSession Coop;
            public Camera Camera;
            public readonly BotInput Bot = new BotInput();
            public readonly List<string> Messages = new List<string>();
            public PlayerAgent Player => Run.LocalPlayer;
            public PlayerState State => Run.LocalPlayer.State;
            public RunSession Session => Run.Session;
            public ICrewMember Other => Run.Crew.First(member => !ReferenceEquals(member, Run.LocalPlayer));

            public void Pick(string className) => Run.StartRun(Run.Classes.First(c => c.displayName == className), Bot);
        }

        /// <summary>Hands out codes like the real service, but the meeting point is this computer.</summary>
        private sealed class PretendRelay : IRelay
        {
            public const string Code = "BCD6FG";
            public string Failure;
            public float Delay;
            private ushort port;

            public void Reset(ushort newPort)
            {
                port = newPort;
                Failure = null;
                Delay = 0.3f;
            }

            public async Task<string> Open(UnityTransport transport, int guests)
            {
                Assert.AreEqual(3, guests);
                await Answer();
                transport.SetConnectionData(true, Localhost, port, Localhost);
                return Code;
            }

            public async Task Find(UnityTransport transport, string code)
            {
                await Answer();
                if (code != Code) throw new RelayProblem("No crew has that code. Check it with the host");
                transport.SetConnectionData(true, Localhost, port);
            }

            private async Task Answer()
            {
                await Task.Delay((int)(Delay * 1000f));
                if (Failure != null) throw new RelayProblem(Failure);
            }
        }

        [DefaultExecutionOrder(1000)]
        private sealed class PhysicsStepper : MonoBehaviour
        {
            public List<Seat> Seats;

            private void FixedUpdate()
            {
                foreach (var seat in Seats)
                    if (seat.Scene.isLoaded) seat.Scene.GetPhysicsScene2D().Simulate(Time.fixedDeltaTime);
            }
        }

        private readonly PretendRelay relay = new PretendRelay();
        private readonly List<Seat> seats = new List<Seat>();
        private ushort port;
        private Seat Host => seats[0];
        private Seat Guest => seats[1];
        private ResourceDefinition Log => Host.Session.Resources.First(r => r.name == "Log");

        private IEnumerator Open(int count)
        {
            port = nextPort++;
            relay.Reset(port);
            seats.Clear();
            for (int i = 0; i < count; i++)
            {
                var mode = i == 0 ? LoadSceneMode.Single : LoadSceneMode.Additive;
                var load = SceneManager.LoadSceneAsync("Run", new LoadSceneParameters(mode, LocalPhysicsMode.Physics2D));
                yield return load;
                var scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                var roots = scene.GetRootGameObjects();
                var seat = new Seat
                {
                    Scene = scene,
                    Run = roots.Select(r => r.GetComponent<RunController>()).First(r => r != null),
                    Coop = roots.Select(r => r.GetComponent<CoopSession>()).First(r => r != null),
                    Camera = roots.Select(r => r.GetComponent<Camera>()).First(r => r != null)
                };
                seat.Run.Message += seat.Messages.Add;
                seat.Coop.Relay = relay; // Tests never talk to the real service.
                if (i > 0)
                {
                    seat.Camera.GetComponent<AudioListener>().enabled = false;
                    roots.Select(r => r.GetComponent<UnityEngine.EventSystems.EventSystem>()).First(r => r != null).enabled = false;
                }
                seats.Add(seat);
            }
            new GameObject("Stepper").AddComponent<PhysicsStepper>().Seats = seats;
            yield return null;
        }

        /// <summary>Host and guest aboard the same train.</summary>
        private IEnumerator OpenCrew(string hostClass, string guestClass)
        {
            yield return Open(2);
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            Host.Pick(hostClass);
            yield return JoinHost(Guest, guestClass);
            yield return new WaitForSeconds(0.5f);
        }

        private IEnumerator JoinHost(Seat seat, string className, ushort through = 0)
        {
            Assert.IsTrue(seat.Coop.Join(Localhost, through != 0 ? through : port), seat.Coop.Problem);
            yield return WaitUntil(() => seat.Coop.Status == CoopStatus.Visiting, 5f, "connected");
            seat.Pick(className);
            yield return WaitUntil(() => seat.Player != null, 5f, "aboard");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestJourney.CalmWolves(null);
            foreach (var seat in seats)
                if (seat.Coop != null) seat.Coop.Leave();
            yield return new WaitForSeconds(0.7f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopCrewWorksAndShares()
        {
            yield return OpenCrew("Hunter", "Lumberjack");
            Assert.AreEqual(Host.Session.Seed, Guest.Session.Seed);
            Assert.IsTrue(Guest.Session.IsReplica);
            Assert.AreEqual(2, Host.Run.Crew.Count);
            Assert.AreEqual(2, Guest.Run.Crew.Count);
            Assert.AreEqual("Lumberjack", Host.Other.State.Class.displayName);
            Assert.AreEqual("Hunter", Guest.Other.State.Class.displayName);
            CollectionAssert.AreEqual(Host.Session.Nodes.Select(n => (n.Id, n.X)).OrderBy(n => n.Id),
                Guest.Session.Nodes.Select(n => (n.Id, n.X)).OrderBy(n => n.Id), "Same world for everybody");

            // The guest chops: the host decides what comes out, and only the guest gets it.
            var tree = Guest.Session.Nodes.First(n => n.Definition.displayName == "Tree" && !Guest.Session.IsBehindEngine(n.X));
            Guest.Player.PlaceAt(new Vector2(tree.X - 1f, 0.8f));
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(Guest.Player.Position.x, Host.Other.Position.x, 0.1f, "The host sees where the guest is");
            Assert.AreEqual(Guest.Player.Position.y, Host.Other.Position.y, 0.1f);
            Guest.Bot.Interact = true;
            yield return null;
            Guest.Bot.Interact = false;
            yield return WaitUntil(() => View(Host.Other).Motion == CharacterMotion.Chop, 1f, "the host sees the swing");
            yield return WaitUntil(() => Host.Session.FindNode(tree.Id).Taken == 1 && tree.Taken == 1, 2f, "one log out");
            Capture(Host, "coop_1_host");
            Capture(Guest, "coop_1_guest");
            for (int tap = 1; !tree.IsDepleted; tap++)
            {
                yield return new WaitForSeconds(0.6f);
                Guest.Bot.Interact = true;
                yield return null;
                Guest.Bot.Interact = false;
                yield return WaitUntil(() => tree.Taken > tap, 3f, "next log");
            }
            int logs = tree.Definition.TotalDrops;
            yield return Sweep(Guest, tree.X, () => Guest.State.Inventory.Count(Log) == logs);
            Assert.AreEqual(logs, Host.Other.State.Inventory.Count(Log));
            Assert.AreEqual(0, Host.State.Inventory.Count(Log));
            Assert.IsTrue(Guest.Messages.Contains("+1 Log"), "The host's answer reaches the guest");
            Assert.AreEqual(5, Guest.State.Energy, "Free for a Lumberjack");

            // Sharing by hand: the guest puts them down and the host picks them up.
            yield return new WaitForSeconds(0.2f);
            Guest.Bot.Drop = true;
            yield return WaitUntil(() => Host.Session.Items.Any(i => i.Dropped), 2f, "put down");
            yield return WaitUntil(() => Guest.State.Inventory.Count(Log) == 0, 2f, "hands empty");
            yield return new WaitForSeconds(1.2f);
            var seen = Pickups(Host).Single(p => p.Item.Dropped).transform.position.x;
            Assert.AreEqual(seen, Pickups(Guest).Single(p => p.Item.Dropped).transform.position.x, 0.15f, "Lies in the same place");
            Host.Player.PlaceAt(new Vector2(seen, 0.8f));
            yield return new WaitForSeconds(0.3f);
            Assert.IsInstanceOf<Pickup>(Host.Player.Target, $"{Host.Player.Target} at {Host.Player.Position}, log at {seen}, tree at {tree.X}");
            yield return Tap(Host);
            yield return WaitUntil(() => Host.State.Inventory.Count(Log) == logs, 2f, "the host has them");
            yield return WaitUntil(() => !Pickups(Guest).Any(p => p.Item.Dropped), 2f, "gone for the guest too");

            // Sharing through the log pile.
            yield return Use(Host, TrainStation.Kind.LogPile);
            yield return WaitUntil(() => Guest.Session.Storage.Count(Log) == logs, 2f, "stored for all");
            yield return Use(Guest, TrainStation.Kind.Furnace);
            yield return WaitUntil(() => Host.Session.Train.Fuel > 5f && Guest.Session.Train.Fuel > 5f, 2f, "burning");
            Assert.AreEqual(logs - 1, Host.Session.Storage.Count(Log));

            // The guest puts something down on the train, and it rides along for everybody.
            Host.Other.State.Inventory.Add(Log, 2);
            yield return WaitUntil(() => Guest.State.Inventory.Count(Log) == 2, 2f, "two more logs");
            Guest.Player.PlaceAt(new Vector2(Guest.Session.Train.EngineRearX + 4.5f, 3.9f));
            yield return new WaitForSeconds(0.6f);
            Guest.Bot.Drop = true;
            yield return WaitUntil(() => Host.Session.Items.Any(i => i.Aboard) && Guest.Session.Items.Any(i => i.Aboard), 2f, "put down aboard");

            // The guest drives.
            Host.Session.Train.AddFuel(60f);
            Host.Player.PlaceAt(At(Host, TrainStation.Kind.Furnace));
            yield return Use(Guest, TrainStation.Kind.Lever);
            yield return WaitUntil(() => Host.Session.Train.Speed > 1f, 3f, "moving");
            float onDeck = Guest.Player.Position.x - Guest.Session.Train.RearX;
            float seenOnDeck = Host.Other.Position.x - Host.Run.Train.transform.position.x;
            for (float end = Time.time + 4f; Time.time < end;)
            {
                yield return null;
                Assert.AreEqual(Host.Session.Train.FrontX, Guest.Session.Train.FrontX, 0.35f, "Both see the train in one place");
                Assert.AreEqual(onDeck, Guest.Player.Position.x - Guest.Session.Train.RearX, 0.15f, "The guest rides along");
                Assert.AreEqual(seenOnDeck, Host.Other.Position.x - Host.Run.Train.transform.position.x, 0.15f, "and is seen riding along");
            }
            Assert.AreEqual(Host.Session.Eraser.X, Guest.Session.Eraser.X, 0.35f);
            foreach (var seat in new[] { Host, Guest })
            {
                var pile = Pickups(seat).Single(p => p.Item.Aboard);
                Assert.AreEqual(4.5f, pile.transform.position.x - seat.Run.Train.transform.position.x, 0.8f, "On the engine");
                Assert.AreEqual(Pickups(Host).Single(p => p.Item.Aboard).Item.X, pile.Item.X, 0.001f);
            }
            Capture(Host, "coop_2_host");
            Capture(Guest, "coop_2_guest");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopOnlyOneGetsTheLastItem()
        {
            yield return OpenCrew("Miner", "Hunter");
            float x = Host.Session.Train.RearX - 4f;
            Host.Player.PlaceAt(new Vector2(x, 0.8f));
            Guest.Player.PlaceAt(new Vector2(x, 0.8f));
            yield return new WaitForSeconds(0.4f);
            for (int i = 0; i < 6; i++) Host.Session.Toss(new ResourceAmount(Log, 1), x, 1.2f, 0f, 1f, false);
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(6, Host.State.Inventory.Count(Log) + Host.Other.State.Inventory.Count(Log), "Nothing doubled, nothing lost");
            Assert.AreEqual(Host.Other.State.Inventory.Count(Log), Guest.State.Inventory.Count(Log));
            Assert.AreEqual(0, Guest.Session.Items.Count);

            // Work that is not your trade costs the same for a guest.
            int before = Guest.State.Energy;
            var rock = Guest.Session.Nodes.First(n => n.Definition.displayName == "Rock" && !Guest.Session.IsBehindEngine(n.X));
            Guest.Player.PlaceAt(new Vector2(rock.X - 1f, 0.8f));
            yield return new WaitForSeconds(0.3f);
            yield return Tap(Guest);
            yield return WaitUntil(() => Guest.State.Energy == before - 1, 3f, "paid energy");

            // The eraser takes a guest just like anybody else.
            Host.Session.Train.AddFuel(20f);
            Host.Session.Train.SetNotch(1);
            Host.Player.PlaceAt(Host.Run.Train.SpawnPosition);
            yield return new WaitForSeconds(1f);
            bool erased = false;
            Guest.State.Erased += () => erased = true;
            Guest.Player.PlaceAt(new Vector2(Guest.Session.Eraser.X - 0.5f, 0.8f));
            yield return WaitUntil(() => erased, 2f, "erased");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, Guest.State.Inventory.Count(Log));
            Assert.AreEqual(1, Guest.State.Erasures, "Once is enough");
            Assert.IsTrue(Guest.Player.IsOnTrain, "Redrawn on the train");
            Assert.AreEqual(Guest.Player.Position.x, Host.Other.Position.x, 0.4f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopLateGuestCatchesUpAndFollowsIntoTheNextRun()
        {
            yield return Open(2);
            Host.Run.ChooseMode(2);
            Host.Pick("Lumberjack");
            yield return new WaitForSeconds(0.5f);
            Host.Run.ChooseMode(0);
            Assert.AreEqual(2, Host.Run.Mode, "Too late once somebody is aboard");
            // Played alone for a while first, then opened to friends.
            var tree = Host.Session.Nodes.First(n => n.Definition.displayName == "Tree" && n.X > 12f);
            while (!tree.IsDepleted) Host.Session.TryGather(Host.State, tree);
            Host.Session.Storage.Add(Log, 3);
            Host.Session.Toss(new ResourceAmount(Log, 2), 15f, 1f, 0f, 1f, true);
            Host.Session.Train.AddFuel(50f);
            Host.Session.Train.SetNotch(2);
            Time.timeScale = 3f;
            yield return WaitUntil(() => Host.Session.Train.FrontX > 9f, 30f, "under way");
            Time.timeScale = 1f;
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            yield return JoinHost(Guest, "Miner");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(Host.Session.Train.FrontX, Guest.Session.Train.FrontX, 0.35f);
            Assert.IsTrue(Guest.Session.FindNode(tree.Id).IsDepleted);
            Assert.AreEqual(3, Guest.Session.Storage.Count(Log));
            Assert.IsTrue(Guest.Session.Items.Any(i => i.Dropped && i.Amount == 2));
            Assert.IsTrue(Guest.Player.IsOnTrain);
            Assert.AreEqual(2, Guest.Run.Mode);
            Assert.AreSame(Host.Session.Mode, Guest.Session.Mode);

            // The run ends for both, with the same explanation, and only the host can start over.
            Host.Session.Train.TakeDamage(10);
            yield return WaitUntil(() => Guest.Session.IsOver, 2f, "over for the guest");
            Assert.AreEqual(Host.Session.EndCause, Guest.Session.EndCause);
            yield return null;
            Capture(Guest, "coop_3_guest_over");
            var old = Guest.Session;
            Guest.Run.Restart();
            Assert.AreSame(old, Guest.Session);
            Host.Run.Restart();
            yield return WaitUntil(() => Guest.Session != old, 3f, "new run");
            Assert.AreEqual(Host.Session.Seed, Guest.Session.Seed);
            Assert.IsFalse(Guest.Session.IsOver);
            Assert.AreEqual(0, Guest.Run.Crew.Count);
            Host.Run.ChooseMode(0);
            yield return WaitUntil(() => Guest.Run.Mode == 0 && Guest.Session.Seed == Host.Session.Seed, 3f, "the host's mode");
            Assert.IsFalse(Guest.Session.Eraser.Exists);
            Guest.Run.ChooseMode(1);
            Assert.AreEqual(0, Guest.Run.Mode, "Not for a guest to choose");
            yield return null;
            Capture(Guest, "coop_3_guest_select");
            Host.Pick("Manager");
            Guest.Pick("Hunter");
            yield return WaitUntil(() => Host.Run.Crew.Count == 2 && Guest.Run.Crew.Count == 2, 3f, "both aboard again");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopHuntsTogether()
        {
            yield return Open(3);
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            Host.Pick("Miner");
            foreach (var creature in Host.Session.Creatures.ToArray()) Host.Session.ApplyCreatureGone(creature.Id);
            yield return JoinHost(Guest, "Hunter");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, Guest.Session.Creatures.Count, "Animals that left before are not met again");

            float x = Host.Session.Train.RearX - 14f;
            Creature Bring(int kind, int id, float at)
            {
                Host.Session.ApplyCreature(new CreatureSnapshot
                {
                    Id = id, Kind = (byte)kind, Health = (byte)Host.Session.CreatureKinds[kind].maxHealth, Facing = -1, X = at
                });
                return Host.Session.FindCreature(id);
            }

            TestJourney.CalmWolves(Host.Run);
            // The guest shoots; the host decides what it hits, and both see it.
            Guest.Player.PlaceAt(new Vector2(x, 0.8f));
            yield return new WaitForSeconds(0.4f);
            var runner = Bring(2, 90002, x + 11f);
            yield return WaitUntil(() => Guest.Session.FindCreature(runner.Id) != null, 2f, "the guest sees it");
            Host.Session.Hurt(runner, 1, x);
            yield return WaitUntil(() => Guest.Session.FindCreature(runner.Id).Health == 1, 1f, "the guest knows");
            for (float end = Time.time + 1f; Time.time < end;)
            {
                yield return null;
                Assert.AreEqual(runner.X, Guest.Session.FindCreature(runner.Id).X, 0.9f, "Runs in the same place for both");
            }
            Host.Session.ApplyCreatureGone(runner.Id);
            var deer = Bring(2, 90000, x + 8f);
            yield return WaitUntil(() => Guest.Session.FindCreature(deer.Id) != null, 2f, "the guest sees the deer");
            Guest.Bot.Move = 0.15f;
            yield return new WaitForSeconds(0.06f);
            Guest.Bot.Move = 0f;
            yield return new WaitForSeconds(0.15f);
            Guest.Bot.Attack = true;
            yield return WaitUntil(() => deer.Health == 0, 3f, "hit");
            yield return WaitUntil(() => Guest.Session.FindCreature(deer.Id) == null, 1f, "caught");
            Assert.AreEqual(2, Host.Session.Items.Count);
            yield return WaitUntil(() => Guest.Session.Items.Count == 2, 1f, "meat for both to see");
            float lies = Host.Session.Items.First().X;
            var meat = Guest.Session.Resources.First(r => r.cooksInto != null);
            yield return Sweep(Guest, lies, () => Guest.State.Inventory.Count(meat) == 2);

            // Cooking over the shared fire.
            Host.Session.Train.AddFuel(20f);
            yield return WaitUntil(() => Guest.Session.Train.Fuel > 0f, 1f, "fire");
            Guest.Player.PlaceAt(At(Guest, TrainStation.Kind.Furnace) + new Vector2(0f, 0.2f));
            yield return new WaitForSeconds(0.4f);
            Assert.AreSame(Guest.Run.Train.Station(TrainStation.Kind.Furnace), Guest.Player.Target);
            Guest.Bot.Secondary = true;
            yield return WaitUntil(() => Guest.State.Inventory.Count(meat.cooksInto) == 1, 2f, "cooked");
            Assert.AreEqual(1, Host.Other.State.Inventory.Count(meat));

            // A wolf goes for the guest, and the host's wolf is the one that bites.
            Guest.Player.PlaceAt(new Vector2(x, 0.8f));
            yield return new WaitForSeconds(0.4f);
            int hurt = 0;
            Guest.State.Hurt += () => hurt++;
            var wolf = Bring(3, 90001, x + 6f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch, 4f, "crouches");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(CreatureMood.Crouch, Guest.Session.FindCreature(wolf.Id).Mood, "The guest is warned in time");
            Capture(Guest, "coop_5_guest_wolf");
            yield return WaitUntil(() => hurt == 1, 2f, "bitten");
            Assert.AreEqual(4, Guest.State.Health);
            Assert.AreEqual(4, Host.Other.State.Health);

            // Somebody who joins now meets the same animals.
            Assert.IsNull(Guest.Session.FindCreature(deer.Id));
            yield return JoinHost(seats[2], "Lumberjack");
            yield return new WaitForSeconds(0.4f);
            CollectionAssert.AreEquivalent(Host.Session.Creatures.Where(c => c.X < Host.Session.FrontierX).Select(c => c.Id),
                seats[2].Session.Creatures.Where(c => c.X < Host.Session.FrontierX).Select(c => c.Id));

            // The host leaves: the wolf carries on in the guest's own run.
            Host.Coop.Leave();
            yield return WaitUntil(() => !Guest.Session.IsReplica, 12f, "alone");
            int health = Guest.State.Health;
            Guest.Player.PlaceAt(new Vector2(x, 0.8f));
            yield return WaitUntil(() => Guest.State.Health != health || Guest.State.Erasures > 0, 12f, "still hunted");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopBuysAndUsesCartsTogether()
        {
            yield return Open(3);
            foreach (var seat in seats) TestJourney.Use(seat.Run, TestJourney.Complete);
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            Host.Pick("Miner");
            yield return JoinHost(Guest, "Manager");
            yield return new WaitForSeconds(0.4f);
            // Let the station come into view: the crew looks 26 ahead of the train.
            Host.Session.Train.AddFuel(60f);
            Host.Session.Train.SetNotch(2);
            Time.timeScale = 3f;
            yield return WaitUntil(() => Host.Session.Train.FrontX > 21f, 40f, "under way");
            Host.Session.Train.SetNotch(0);
            yield return WaitUntil(() => Host.Session.Train.Speed == 0f, 10f, "stopped");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.5f);
            foreach (var creature in Host.Session.Creatures.ToArray()) Host.Session.ApplyCreatureGone(creature.Id);

            var gold = Host.Session.Currency;
            var station = Guest.Session.Stations.First();
            var same = Host.Session.Stations.First();
            Assert.AreEqual(same.Shop.displayName, station.Shop.displayName);
            CollectionAssert.AreEqual(same.Goods.Select(g => (g.Resource, g.Rate)), station.Goods.Select(g => (g.Resource, g.Rate)));
            CollectionAssert.AreEqual(same.Carts.Select(c => (c.Cart, c.Gold)), station.Carts.Select(c => (c.Cart, c.Gold)));

            // The guest buys with their own gold.
            var me = Host.Other.State;
            me.Inventory.Add(gold, 90);
            foreach (var material in station.Carts[0].Cart.materials) me.Inventory.Add(material.resource, material.amount);
            var stand = Guest.Run.World.GetComponentsInChildren<StationStand>().First(s => s.StandKind == StationStand.Kind.Cart && s.Offer == 0);
            Guest.Player.PlaceAt(new Vector2(stand.transform.position.x, 0.8f));
            yield return new WaitForSeconds(0.6f);
            Assert.AreSame(stand, Guest.Player.Target);
            yield return Tap(Guest);
            yield return WaitUntil(() => Host.Session.Train.Carts.Count == 1 && Guest.Session.Train.Carts.Count == 1, 2f, "bought");
            var cart = station.Carts[0].Cart;
            Assert.AreSame(cart, Guest.Session.Train.Carts[0]);
            yield return WaitUntil(() => Guest.State.Inventory.Count(gold) == 90 - station.Carts[0].Gold, 1f, "paid");
            Assert.AreEqual(90 - station.Carts[0].Gold, me.Inventory.Count(gold));

            // The workshop too, and the guest saws in it.
            int shop = Host.Session.CartKinds.ToList().FindIndex(c => c.recipes.Any(r => r.output.amount == 2));
            Host.Session.ApplyCart(shop);
            var workshop = Host.Session.CartKinds[shop];
            yield return WaitUntil(() => Guest.Session.Train.HasCart(workshop), 1f, "seen by the guest");
            me.Inventory.Add(Log, 1);
            var place = Guest.Run.Train.Find(workshop).Station;
            Guest.Player.PlaceAt((Vector2)place.transform.position + new Vector2(0f, 0.2f));
            yield return new WaitForSeconds(0.6f);
            Assert.AreSame(place, Guest.Player.Target);
            Assert.AreEqual(Guest.Player.Position.x, Host.Other.Position.x, 0.1f);
            Capture(Host, "coop_8_host_cart");
            yield return Tap(Guest);
            yield return WaitUntil(() => Guest.Session.StockOf(workshop).Count(workshop.recipes[0].output.resource) == 2, 3f, "planks");

            // A better cane for the guest, and everybody knows.
            var armoury = Host.Session.CartKinds.First(c => c.ImprovesWeapons);
            if (!Host.Session.Train.HasCart(armoury)) Host.Session.ApplyCart(Host.Session.IndexOf(armoury));
            yield return WaitUntil(() => Guest.Session.Train.HasCart(armoury), 1f, "the weapons cart");
            foreach (var item in armoury.weaponCost) me.Inventory.Add(item.resource, item.amount);
            var stone = Guest.Run.Train.Find(armoury).Station;
            Guest.Player.PlaceAt((Vector2)stone.transform.position + new Vector2(0f, 0.2f));
            yield return new WaitForSeconds(0.6f);
            Assert.AreSame(stone, Guest.Player.Target);
            yield return Tap(Guest);
            yield return WaitUntil(() => Host.Other.State.HasBetterWeapon && Guest.State.HasBetterWeapon, 2f, "a better cane");
            Assert.IsFalse(Host.State.HasBetterWeapon);

            // The eraser takes a cart from everybody.
            int before = Host.Session.Train.Carts.Count;
            typeof(RunSession).GetMethod("LoseCart", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Host.Session, null);
            yield return WaitUntil(() => Guest.Session.Train.Carts.Count == before - 1, 1f, "lost for the guest too");
            CollectionAssert.AreEqual(Host.Session.Train.Carts, Guest.Session.Train.Carts);
            Host.Session.ApplyPlace(7, (int)PlaceStage.Used);

            // Whoever comes later finds the same train.
            yield return JoinHost(seats[2], "Lumberjack");
            yield return new WaitForSeconds(0.4f);
            CollectionAssert.AreEqual(Host.Session.Train.Carts, seats[2].Session.Train.Carts);
            Assert.AreEqual(Host.Session.Train.RearX, seats[2].Session.Train.RearX, 0.1f);
            Assert.AreEqual(Host.Session.Storage.Capacity, seats[2].Session.Storage.Capacity);
            Capture(seats[2], "coop_8_late_guest");

            // It stays theirs when the host leaves.
            int carts = Host.Session.Train.Carts.Count;
            Host.Coop.Leave();
            yield return WaitUntil(() => !Guest.Session.IsReplica, 12f, "alone");
            Assert.AreEqual(carts, Guest.Session.Train.Carts.Count);
            Host.Run.Restart();
            yield return null;
            Assert.AreEqual(0, Host.Session.Train.Carts.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopSharesSecretsAndJobs()
        {
            yield return Open(3);
            foreach (var seat in seats) TestJourney.Use(seat.Run, j => TestJourney.Hide(j, "RockyMountains", "Cave"));
            // Alone at first, with a hired hand who leaves when friends may come.
            Host.Pick("Miner");
            yield return new WaitForSeconds(0.3f);
            Host.State.Inventory.Add(Host.Session.Currency, 30);
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            Assert.IsFalse(Host.Session.TravelsAlone);
            yield return JoinHost(Guest, "Manager");
            var session = Host.Session;
            session.Train.Repair();
            Time.timeScale = 4f;
            for (float deadline = Time.time + 200f; !session.Secrets.Any(s => s.X < session.Train.FrontX + 14f);)
            {
                Assert.Less(Time.time, deadline);
                session.Train.AddFuel(60f);
                if (session.Train.Notch < 2) session.Train.SetNotch(2);
                if (session.NextBreak() is { } gap) session.ApplyRepaired(gap.Id);
                yield return null;
            }
            session.Train.SetNotch(0);
            yield return WaitUntil(() => session.Train.Speed == 0f, 10f, "stopped");
            Time.timeScale = 1f;
            foreach (var creature in session.Creatures.ToArray()) session.ApplyCreatureGone(creature.Id);
            yield return new WaitForSeconds(0.5f);

            var secret = Guest.Session.Secrets.First();
            var same = session.FindSecret(secret.Id);
            Assert.AreEqual(same.X, secret.X);
            // A wolf on the way here may have cost the guest the energy for three blows.
            Host.Other.State.Restore(9, 9);
            yield return WaitUntil(() => Guest.State.Energy == Guest.State.MaxEnergy, 2f, "rested");
            for (int blow = 1; blow <= 3; blow++)
            {
                Guest.Player.PlaceAt(new Vector2(secret.X, 0.8f));
                yield return new WaitForSeconds(1.1f);
                Assert.IsInstanceOf<SecretDoor>(Guest.Player.Target);
                yield return Tap(Guest);
                int hits = blow;
                yield return WaitUntil(() => secret.Hits == hits && same.Hits == hits, 2f, "blow " + blow);
            }
            Assert.IsTrue(secret.IsOpen);
            yield return new WaitForSeconds(0.5f);
            Host.Player.PlaceAt(new Vector2(secret.X - 2f, 0.8f));
            Guest.Bot.Climb = -1f;
            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(Guest.Player.IsClimbing);
            Assert.AreEqual(CharacterMotion.Climb, View(Host.Other).Motion);
            Capture(Host, "coop_9_host_sees_climber");
            yield return WaitUntil(() => !Guest.Player.IsClimbing, 4f, "down");
            Guest.Bot.Climb = 0f;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(-4.2f, Host.Other.Position.y - 0.75f, 0.15f, "The host sees them in the cave");

            // The guest opens a chest; the loot falls on both screens and goes to the guest.
            Guest.Player.PlaceAt(new Vector2(secret.X - 3.2f, -3.4f));
            yield return new WaitForSeconds(0.6f);
            Assert.IsInstanceOf<SecretChest>(Guest.Player.Target);
            yield return Tap(Guest);
            yield return WaitUntil(() => same.IsEmptied(0) && secret.IsEmptied(0), 2f, "chest open");
            yield return Sweep(Guest, secret.X - 2.4f, () => Guest.State.Inventory.Count(session.Currency) >= 4);
            Capture(Guest, "coop_9_guest_cave");

            Guest.Player.PlaceAt(new Vector2(secret.X - 3.7f, -6.6f));
            yield return new WaitForSeconds(0.6f);
            yield return Tap(Guest);
            yield return WaitUntil(() => session.Quests.Count == 1 && Guest.Session.Quests.Count == 1, 2f, "treasure for all");

            // Whoever comes later finds the door open and hears about the job.
            yield return JoinHost(seats[2], "Lumberjack");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(same.Code, seats[2].Session.FindSecret(secret.Id).Code);
            Assert.AreEqual(1, seats[2].Session.Quests.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopSurvivesDisconnects()
        {
            yield return OpenCrew("Manager", "Miner");
            // A guest drops out: what they carried stays with the train, and they may come back.
            Host.Other.State.Inventory.Add(Log, 2);
            yield return WaitUntil(() => Guest.State.Inventory.Count(Log) == 2, 2f, "synced");
            Guest.Coop.Leave();
            yield return WaitUntil(() => Host.Run.Crew.Count == 1, 5f, "left");
            Assert.AreEqual(2, Host.Session.Storage.Count(Log));
            Assert.AreEqual(1, Host.Session.Players.Count);
            Assert.IsFalse(Host.Session.IsOver);
            Assert.IsTrue(Host.Messages.Any(m => m.StartsWith("The Miner left")));
            Assert.AreEqual(CoopStatus.Alone, Guest.Coop.Status);
            Assert.IsNull(Guest.Player, "Back at the class screen");
            yield return new WaitForSeconds(0.6f);
            yield return JoinHost(Guest, "Miner");
            Assert.AreEqual(2, Host.Run.Crew.Count);

            // The host drops out: the guest plays on alone, with everything as it was.
            Host.Session.Train.AddFuel(40f);
            Host.Session.Train.SetNotch(1);
            yield return new WaitForSeconds(2f);
            var session = Guest.Session;
            float x = session.Train.FrontX;
            Host.Coop.Leave();
            yield return WaitUntil(() => Guest.Coop.Status == CoopStatus.Alone, 12f, "noticed");
            Assert.AreSame(session, Guest.Session, "Still the same run");
            Assert.IsFalse(session.IsReplica);
            Assert.AreEqual(1, Guest.Run.Crew.Count);
            Assert.AreEqual(1, session.Players.Count);
            Assert.AreEqual(2, session.Storage.Count(Log));
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(session.Train.FrontX, x + 1f, "The train keeps rolling");
            Assert.IsTrue(Guest.Player.IsOnTrain);
            yield return Use(Guest, TrainStation.Kind.LogPile, true);
            Assert.AreEqual(1, Guest.State.Inventory.Count(Log), "and still can be worked on");
            Assert.IsFalse(Host.Session.IsOver, "The host plays on too");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopWorksOverABadConnection()
        {
            yield return Open(2);
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            Host.Pick("Manager");
            // About 200 ms there and back, unsteady, and one packet in thirty gets lost.
            using var line = new SlowLine(port, 85, 30, 0.033);
            yield return JoinHost(Guest, "Lumberjack", line.Port);
            yield return new WaitForSeconds(0.7f);

            var tree = Guest.Session.Nodes.First(n => n.Definition.displayName == "Tree" && !Guest.Session.IsBehindEngine(n.X));
            Guest.Player.PlaceAt(new Vector2(tree.X - 1f, 0.8f));
            yield return new WaitForSeconds(0.4f);
            // An impatient player taps far more often than there are logs.
            for (float end = Time.time + 3f; Time.time < end;)
            {
                yield return Tap(Guest);
                yield return new WaitForSeconds(0.08f);
            }
            int logs = tree.Definition.TotalDrops;
            Assert.AreEqual(logs, Host.Session.FindNode(tree.Id).Taken);
            yield return Sweep(Guest, tree.X, () => Guest.State.Inventory.Count(Log) == logs);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(logs, Host.Other.State.Inventory.Count(Log), "Exactly what the tree held");

            Host.Session.Train.AddFuel(60f);
            Host.Session.Train.SetNotch(1);
            Guest.Player.PlaceAt(At(Guest, TrainStation.Kind.Furnace));
            yield return new WaitForSeconds(2f);
            float onDeck = Guest.Player.Position.x - Guest.Session.Train.RearX;
            float last = Guest.Session.Train.FrontX;
            for (float end = Time.time + 4f; Time.time < end;)
            {
                yield return null;
                float now = Guest.Session.Train.FrontX;
                Assert.GreaterOrEqual(now, last - 0.001f, "The train never jerks back");
                last = now;
                Assert.AreEqual(Host.Session.Train.FrontX, now, 0.6f);
                Assert.AreEqual(onDeck, Guest.Player.Position.x - Guest.Session.Train.RearX, 0.15f, "Riding is steady");
                Assert.AreEqual(onDeck, Host.Other.Position.x - Host.Run.Train.transform.position.x, 0.2f);
            }
            int erased = 0;
            Guest.State.Erased += () => erased++;
            Guest.Player.PlaceAt(new Vector2(Guest.Session.Eraser.X - 0.5f, 0.8f));
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(1, erased);
            Assert.IsTrue(Guest.Player.IsOnTrain);
        }

        /// <summary>
        /// Two separate programs. Start one test run with CHALK_COOP_ROLE=host and another with CHALK_COOP_ROLE=guest.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoProgramsPlayTogether()
        {
            string role = Environment.GetEnvironmentVariable("CHALK_COOP_ROLE");
            if (string.IsNullOrEmpty(role)) Assert.Ignore("Needs a second program");
            yield return Open(1);
            var me = seats[0];
            port = 7799;
            if (role == "host")
            {
                Assert.IsTrue(me.Coop.Host(port, Localhost));
                me.Pick("Manager");
                yield return WaitUntil(() => me.Run.Crew.Count == 2, 200f, "the other program");
                me.Session.Storage.Add(Log, 5);
                yield return WaitUntil(() => me.Session.Train.Speed > 1f, 30f, "the guest burns a log and drives");
                yield return WaitUntil(() => me.Session.Train.FrontX > 4f, 30f, "under way");
                Assert.IsTrue(((Component)me.Other).transform.position.y > 3f, "The guest is up in the cab");
                yield return WaitUntil(() => me.Run.Crew.Count == 1, 30f, "the guest leaves");
                yield break;
            }
            LogAssert.ignoreFailingMessages = true;
            for (float end = Time.time + 200f; me.Coop.Status != CoopStatus.Visiting && Time.time < end;)
            {
                if (me.Coop.Status == CoopStatus.Alone) me.Coop.Join(Localhost, port);
                yield return null;
            }
            LogAssert.ignoreFailingMessages = false;
            me.Pick("Miner");
            yield return WaitUntil(() => me.Player != null && me.Session.Storage.Count(Log) == 5, 10f, "aboard");
            yield return new WaitForSeconds(0.5f);
            yield return Use(me, TrainStation.Kind.Furnace);
            yield return Use(me, TrainStation.Kind.Lever);
            yield return WaitUntil(() => me.Session.Train.FrontX > 5f, 30f, "under way");
            Assert.AreEqual(2, me.Run.Crew.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CoopFourFitAndTheFifthIsToldSo()
        {
            yield return Open(5);
            Assert.IsTrue(Host.Coop.Host(port, Localhost));
            Host.Pick("Manager");
            string[] classes = { "Lumberjack", "Miner", "Hunter" };
            for (int i = 1; i <= 3; i++) yield return JoinHost(seats[i], classes[i - 1]);
            yield return WaitUntil(() => seats.Take(4).All(s => s.Run.Crew.Count == 4), 5f, "four aboard everywhere");
            yield return new WaitForSeconds(0.6f);
            Capture(seats[2], "coop_4_crew");
            Assert.IsTrue(seats[4].Coop.Join(Localhost, port));
            yield return WaitUntil(() => seats[4].Coop.Status == CoopStatus.Alone, 5f, "refused");
            Assert.AreEqual("That crew is full", seats[4].Coop.Problem);
            seats[4].Pick("Miner");
            Assert.IsNotNull(seats[4].Player, "Can still play alone");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator CoopNobodyAnswers()
        {
            yield return Open(1);
            Capture(Host, "coop_0_select");
            Assert.IsFalse(Host.Coop.Join("  ", port));
            Assert.IsNotEmpty(Host.Coop.Problem);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("^Failed to connect to server"));
            Assert.IsTrue(Host.Coop.Join(Localhost + ":" + port));
            yield return WaitUntil(() => Host.Coop.Status == CoopStatus.Alone, 15f, "gave up");
            Assert.AreEqual("Nobody answered", Host.Coop.Problem);
            Host.Pick("Miner");
            Assert.IsNotNull(Host.Player);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator CoopJoinsWithACode()
        {
            yield return Open(2);
            _ = Host.Coop.HostOnline();
            Assert.AreEqual(CoopStatus.Opening, Host.Coop.Status);
            Host.Pick("Manager");
            Assert.IsNotNull(Host.Player, "The host can play while waiting for the code");
            yield return WaitUntil(() => Host.Coop.Status == CoopStatus.Hosting, 5f, "open");
            Assert.AreEqual(PretendRelay.Code, Host.Coop.Code);
            yield return null;
            Capture(Host, "coop_5_host_code");

            Assert.IsTrue(Guest.Coop.Join("WWWWWW"));
            yield return WaitUntil(() => Guest.Coop.Status == CoopStatus.Alone, 5f, "wrong code");
            Assert.AreEqual("No crew has that code. Check it with the host", Guest.Coop.Problem);
            yield return null;
            Capture(Guest, "coop_5_wrong_code");

            Assert.IsTrue(Guest.Coop.Join(" " + PretendRelay.Code.ToLowerInvariant() + " "), "However it is typed");
            Guest.Pick("Miner");
            Assert.IsNull(Guest.Player, "A class picked early waits for the host");
            yield return WaitUntil(() => Guest.Player != null, 5f, "aboard");
            Assert.IsTrue(Guest.Session.IsReplica);
            Assert.AreEqual(2, Host.Run.Crew.Count);

            // The host's line goes dead: the run stays theirs.
            var session = Host.Session;
            Host.Coop.Network.Shutdown();
            yield return WaitUntil(() => Host.Coop.Status == CoopStatus.Alone, 5f, "noticed");
            Assert.AreSame(session, Host.Session);
            Assert.IsNotNull(Host.Player);
            Assert.AreEqual(1, Host.Run.Crew.Count);
            Assert.AreEqual("", Host.Coop.Code);
        }

        /// <summary>Talks to the real Unity Relay. Only runs with CHALK_RELAY=1.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator CoopOverTheRealRelay()
        {
            if (Environment.GetEnvironmentVariable("CHALK_RELAY") != "1") Assert.Ignore("Needs the internet");
            yield return Open(2);
            Host.Coop.Relay = Guest.Coop.Relay = new UnityRelay();
            _ = Host.Coop.HostOnline(port, Localhost);
            Host.Pick("Manager");
            yield return WaitUntil(() => Host.Coop.Status == CoopStatus.Hosting, 30f, "open");
            Assert.AreEqual("", Host.Coop.Problem);
            Assert.IsTrue(Host.Coop.Code.Length > 0, "a real code");
            Assert.IsTrue(Guest.Coop.Join(Host.Coop.Code));
            Guest.Pick("Miner");
            yield return WaitUntil(() => Guest.Player != null, 30f, "aboard: " + Guest.Coop.Problem);
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(CoopStatus.Visiting, Guest.Coop.Status);
            Assert.AreEqual(2, Host.Run.Crew.Count);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator CoopWithoutTheOnlineService()
        {
            yield return Open(2);
            relay.Failure = "The online service cannot be reached";
            _ = Host.Coop.HostOnline(port, Localhost);
            yield return WaitUntil(() => Host.Coop.Status == CoopStatus.Hosting, 5f, "open on this network");
            Assert.AreEqual("", Host.Coop.Code);
            Assert.AreEqual(relay.Failure, Host.Coop.Problem);
            yield return null;
            Capture(Host, "coop_6_fallback");
            yield return JoinHost(Guest, "Hunter");
            Guest.Coop.Leave();
            Host.Coop.Leave();
            yield return new WaitForSeconds(0.6f);

            // Changing one's mind while waiting: the late answer changes nothing.
            relay.Failure = null;
            relay.Delay = 1f;
            _ = Host.Coop.HostOnline(port, Localhost);
            Host.Coop.Leave();
            Assert.IsTrue(Guest.Coop.Join(PretendRelay.Code));
            Guest.Coop.Leave();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(CoopStatus.Alone, Host.Coop.Status);
            Assert.AreEqual(CoopStatus.Alone, Guest.Coop.Status);
            Assert.AreEqual("", Guest.Coop.Problem);
            Guest.Pick("Miner");
            Assert.IsNotNull(Guest.Player);

            relay.Delay = 0.3f;
            _ = Host.Coop.HostOnline(port, Localhost);
            yield return WaitUntil(() => Host.Coop.Status == CoopStatus.Hosting, 5f, "open again");
            yield return null;
            Capture(Host, "coop_7_host_select");
        }

        private static CharacterView View(ICrewMember member) => ((Component)member).GetComponentInChildren<CharacterView>();

        private static IEnumerable<Pickup> Pickups(Seat seat) =>
            seat.Run.World.GetComponentsInChildren<Pickup>().Concat(seat.Run.Train.GetComponentsInChildren<Pickup>());

        private static Vector2 At(Seat seat, TrainStation.Kind kind) => seat.Run.Train.Station(kind).transform.position;

        private static IEnumerator Use(Seat seat, TrainStation.Kind kind, bool secondary = false)
        {
            seat.Player.PlaceAt(At(seat, kind));
            yield return new WaitForSeconds(0.4f);
            Assert.AreSame(seat.Run.Train.Station(kind), seat.Player.Target);
            if (secondary) seat.Bot.Secondary = true;
            yield return Tap(seat, !secondary);
            yield return new WaitForSeconds(0.6f);
        }

        private static IEnumerator Tap(Seat seat, bool interact = true)
        {
            seat.Bot.Interact = interact;
            yield return null;
            seat.Bot.Interact = false;
            yield return null;
        }

        /// <summary>Walks to and fro to collect what lies around.</summary>
        private static IEnumerator Sweep(Seat seat, float x, Func<bool> done)
        {
            float deadline = Time.time + 12f;
            float direction = 1f;
            while (!done())
            {
                Assert.Less(Time.time, deadline, "Could not collect everything");
                float offset = seat.Player.Position.x - x;
                if (offset > 2f) direction = -1f;
                if (offset < -2f) direction = 1f;
                seat.Bot.Move = direction;
                yield return null;
            }
            seat.Bot.Move = 0f;
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds, string what)
        {
            float deadline = Time.time + seconds;
            while (!done())
            {
                Assert.Less(Time.time, deadline, "Timed out: " + what);
                yield return null;
            }
        }

        /// <summary>One player's own view, without the other copies of the game that share this process.</summary>
        private void Capture(Seat seat, string name)
        {
            string folder = Environment.GetEnvironmentVariable("CHALK_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            var hidden = new List<Renderer>();
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var link = renderer.GetComponentInParent<CrewLink>();
                bool own = link != null ? seat.Run.Crew.Contains(link) : renderer.gameObject.scene == seat.Scene;
                if (own || renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                hidden.Add(renderer);
            }
            var screen = new RenderTexture(1600, 900, 24);
            seat.Camera.targetTexture = screen;
            Canvas.ForceUpdateCanvases();
            seat.Camera.Render();
            RenderTexture.active = screen;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = null;
            seat.Camera.targetTexture = null;
            foreach (var renderer in hidden) renderer.forceRenderingOff = false;
            Object.Destroy(image);
            Object.Destroy(screen);
        }
    }
}
