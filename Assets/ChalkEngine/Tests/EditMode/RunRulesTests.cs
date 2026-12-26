using System.Linq;
using ChalkEngine.Core;
using NUnit.Framework;
using UnityEditor;

namespace ChalkEngine.Tests
{
    /// <summary>GDD section 17 acceptance rules, checked against the shipped data assets.</summary>
    public sealed class RunRulesTests
    {
        private const float Step = 0.02f;

        private GameBalance balance;
        private BiomeDefinition forest;
        private ResourceDefinition log, iron, stone, berry;
        private GatherNodeDefinition tree, rock, bush;
        private CharacterClassDefinition lumberjack, miner, hunter, manager;
        private RunSession session;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = UnityEngine.Object.Instantiate(Load<GameBalance>("GameBalance"));
            forest = Load<BiomeDefinition>("Forest");
            log = Load<ResourceDefinition>("Log");
            iron = Load<ResourceDefinition>("Iron");
            stone = Load<ResourceDefinition>("Stone");
            berry = Load<ResourceDefinition>("Berry");
            tree = Load<GatherNodeDefinition>("Tree");
            rock = Load<GatherNodeDefinition>("Rock");
            bush = Load<GatherNodeDefinition>("Bush");
            lumberjack = Load<CharacterClassDefinition>("Lumberjack");
            miner = Load<CharacterClassDefinition>("Miner");
            hunter = Load<CharacterClassDefinition>("Hunter");
            manager = Load<CharacterClassDefinition>("Manager");
            session = new RunSession(balance, forest, 1234);
        }

        private static NodeState Node(GatherNodeDefinition definition) => new NodeState(new NodePlacement(0, definition, 5f));

        private void Finish(PlayerState player, NodeState node)
        {
            while (!node.IsDepleted) Assert.IsTrue(session.TryGather(player, node).Success);
        }

        private void Run(float seconds)
        {
            for (float t = 0; t < seconds && !session.IsOver; t += Step) session.Tick(Step);
        }

        [Test]
        public void TrainStartsFragileAndEmpty()
        {
            Assert.AreEqual(1, session.Train.Health);
            Assert.AreEqual(4, session.Train.MaxHealth);
            Assert.AreEqual(0f, session.Train.Fuel);
        }

        [Test]
        public void SpecialistWorksFreeOthersPayPerNode()
        {
            var specialist = session.AddPlayer(lumberjack);
            var other = session.AddPlayer(hunter);
            Finish(specialist, Node(tree));
            Finish(other, Node(tree));
            Assert.AreEqual(5, specialist.Energy);
            Assert.AreEqual(4, other.Energy);
        }

        [Test]
        public void ExhaustedPlayerCannotChopButCanForage()
        {
            var player = session.AddPlayer(hunter);
            player.SpendEnergy(5);
            Assert.IsFalse(session.TryGather(player, Node(tree)).Success);
            Assert.IsTrue(session.TryGather(player, Node(bush)).Success);
        }

        [Test]
        public void EveryTapGivesOneResourceUntilTheNodeIsEmpty()
        {
            var player = session.AddPlayer(hunter);
            var loot = new System.Collections.Generic.List<ResourceAmount>();
            session.LootDropped += (_, drop) => loot.Add(drop);

            void Check(GatherNodeDefinition definition, params ResourceDefinition[] expected)
            {
                var node = Node(definition);
                for (int i = 0; i < expected.Length; i++)
                {
                    loot.Clear();
                    Assert.IsFalse(node.IsDepleted);
                    Assert.IsTrue(session.TryGather(player, node).Success);
                    Assert.AreEqual(expected[i], loot[0].resource);
                    Assert.AreEqual(1, loot[0].amount);
                    if (i < expected.Length - 1) Assert.AreEqual(1, loot.Count);
                }
                Assert.IsTrue(node.IsDepleted);
                Assert.IsFalse(session.TryGather(player, node).Success);
            }

            Check(tree, log, log);
            Check(bush, berry, berry);
            Check(rock, stone, iron);
        }

        [Test]
        public void MinersEmptyARockAndManagersABushAtOnce()
        {
            var loot = new System.Collections.Generic.List<ResourceAmount>();
            session.LootDropped += (_, drop) => loot.Add(drop);
            int Got(ResourceDefinition resource) => loot.Where(l => l.resource == resource).Sum(l => l.amount);

            var node = Node(rock);
            Assert.IsTrue(session.TryGather(session.AddPlayer(miner), node).Success);
            Assert.IsTrue(node.IsDepleted);
            Assert.AreEqual((1, 1), (Got(stone), Got(iron)));

            var player = session.AddPlayer(manager);
            node = Node(bush);
            Assert.IsTrue(session.TryGather(player, node).Success);
            Assert.IsTrue(node.IsDepleted);
            Assert.AreEqual(2, Got(berry));
            node = Node(rock);
            Assert.IsTrue(session.TryGather(player, node).Success);
            Assert.IsFalse(node.IsDepleted, "Only bushes");
            Assert.AreEqual(CharacterMotion.Cane, manager.AttackMotion);
            Assert.IsNotNull(manager.animations.Find(CharacterMotion.Cane));
        }

        [Test]
        public void LogPileStoresAndGivesBack()
        {
            var player = session.AddPlayer(miner);
            player.Inventory.Add(log, 3);
            player.Inventory.Add(iron, 1);
            Assert.IsTrue(session.TryStore(player, log).Success);
            Assert.AreEqual(3, session.Storage.Count(log));
            Assert.AreEqual(0, player.Inventory.Count(log));
            Assert.AreEqual(1, player.Inventory.Count(iron), "Only logs go on the pile");
            Assert.IsTrue(session.TryTake(player, log).Success);
            Assert.AreEqual(2, session.Storage.Count(log));
            Assert.AreEqual(1, player.Inventory.Count(log));
            Assert.IsTrue(session.TryFeedFurnace(player, log).Success);
            Assert.IsTrue(session.TryFeedFurnace(player, log).Success, "The fire can be fed from the pile");
            Assert.AreEqual(1, session.Storage.Count(log));
        }

        [Test]
        public void NothingToDoIsSilentAndBlockedActionsSayWhy()
        {
            var player = session.AddPlayer(miner);
            void Hidden(ActionResult result) => Assert.IsTrue(!result.Success && string.IsNullOrEmpty(result.Message), result.Message);
            void Grey(ActionResult result) => Assert.IsTrue(!result.Success && !string.IsNullOrEmpty(result.Message));

            Hidden(session.CanStore(player, log));
            Hidden(session.CanTake(player, log));
            Hidden(session.CanFeedFurnace(player, log));
            Hidden(session.CanShift(-1));
            Grey(session.CanShift(1));

            session.Storage.Add(log, 100);
            Assert.AreEqual(balance.storageCapacity, session.Storage.Count(log));
            Assert.IsTrue(session.CanTake(player, log).Success);
            Hidden(session.CanStore(player, log));
            player.Inventory.Add(log, 1);
            Grey(session.CanStore(player, log));
            Assert.IsFalse(session.TryStore(player, log).Success);
            Assert.AreEqual(1, player.Inventory.Count(log), "Nothing is lost on a full pile");

            player.Inventory.Add(stone, 1000);
            player.Inventory.Remove(log, 1);
            player.Inventory.Add(stone, 1000);
            Grey(session.CanTake(player, log));
            session.Train.AddFuel(1000f);
            Grey(session.CanFeedFurnace(player, log));
            Assert.IsTrue(session.CanShift(1).Success);
        }

        [Test]
        public void StoringMovesOnlyWhatFits()
        {
            var player = session.AddPlayer(miner);
            session.Storage.Add(log, balance.storageCapacity - 2);
            player.Inventory.Add(log, 5);
            Assert.IsTrue(session.TryStore(player, log).Success);
            Assert.AreEqual(balance.storageCapacity, session.Storage.Count(log));
            Assert.AreEqual(3, player.Inventory.Count(log));
        }

        [Test]
        public void OnlyTheEngineIsInTheWay()
        {
            session = new RunSession(balance, Load<JourneyDefinition>("Journey"), 1234);
            var player = session.AddPlayer(miner);
            session.ApplyCart(0);
            Assert.Less(session.Train.RearX, session.Train.EngineRearX - 4f);
            var covered = new NodeState(new NodePlacement(0, tree, (session.Train.EngineRearX + session.Train.FrontX) * 0.5f));
            var behind = new NodeState(new NodePlacement(1, tree, session.Train.EngineRearX - 2f));
            Assert.IsFalse(session.TryGather(player, covered).Success);
            Assert.IsTrue(session.TryGather(player, behind).Success);
            Assert.IsTrue(session.TryGather(player, Node(tree)).Success);
        }

        [Test]
        public void EndCauseTellsWhatWentWrong()
        {
            session.Train.AddFuel(5f);
            session.Train.SetNotch(1);
            Run(300f);
            Assert.AreEqual(RunEndCause.OutOfFuel, session.EndCause);

            session = new RunSession(balance, forest, 1234);
            session.Train.AddFuel(60f);
            session.Train.SetNotch(1);
            Run(1f);
            session.Train.SetNotch(0);
            Run(300f);
            Assert.AreEqual(RunEndCause.StoodStill, session.EndCause);

            session = new RunSession(balance, forest, 1234);
            session.Train.SetNotch(1);
            for (float t = 0; t < 2000f && !session.IsOver; t += Step)
            {
                session.Train.AddFuel(60f);
                session.Tick(Step);
            }
            Assert.AreEqual(RunEndCause.DroveIntoBrokenTrack, session.EndCause);
        }

        [Test]
        public void EverySoundHasAClip()
        {
            var bank = Load<ChalkEngine.Game.SoundBank>("SoundBank");
            foreach (ChalkEngine.Game.Sound sound in System.Enum.GetValues(typeof(ChalkEngine.Game.Sound)))
            {
                var entry = bank.Find(sound);
                Assert.IsTrue(entry != null && entry.clips.Length > 0 && entry.clips.All(c => c != null), sound.ToString());
            }
        }

        [Test]
        public void FuelBurnsOnlyWhileMoving()
        {
            session.Train.AddFuel(20f);
            Run(10f);
            Assert.AreEqual(20f, session.Train.Fuel);
            session.Train.SetNotch(1);
            Run(3f);
            Assert.Less(session.Train.Fuel, 20f);
        }

        [Test]
        public void BerryRestoresHealthAndEnergyAndIsNotWasted()
        {
            var player = session.AddPlayer(hunter);
            player.Inventory.Add(berry, 2);
            Assert.IsFalse(session.TryEat(player, 0).Success);
            player.SpendEnergy(2);
            player.TakeDamage(2, balance);
            Assert.IsTrue(session.TryEat(player, 0).Success);
            Assert.AreEqual(4, player.Energy);
            Assert.AreEqual(4, player.Health);
            Assert.AreEqual(1, player.Inventory.Count(berry));
        }

        [Test]
        public void InventoryHasSixStackingSlots()
        {
            var inventory = session.AddPlayer(miner).Inventory;
            Assert.AreEqual(6, inventory.SlotCount);
            Assert.AreEqual(6 * log.maxStack, inventory.Add(log, 100));
            Assert.IsFalse(inventory.HasRoomFor(stone));
            Assert.AreEqual(0, inventory.Add(stone, 1));
            Assert.AreEqual(7, inventory.Remove(log, 7));
            Assert.AreEqual(6 * log.maxStack - 7, inventory.Count(log));
        }

        [Test]
        public void StacksJoinWheneverThatFreesASlot()
        {
            var player = session.AddPlayer(miner);
            var bag = player.Inventory;
            int Slots() => Enumerable.Range(0, bag.SlotCount).Count(i => !bag[i].IsEmpty);
            // As reported: a stack of 5 and one of 1. Eating from the first leaves one stack of 5, in the same slot.
            bag.Add(stone, 1);
            bag.Add(berry, 6);
            player.SpendEnergy(3);
            Assert.AreEqual((5, 1), (bag[1].Amount, bag[2].Amount));
            Assert.IsTrue(session.TryEat(player, 1).Success);
            Assert.AreEqual((5, true, 1), (bag[1].Amount, bag[2].IsEmpty, bag[0].Amount));

            // Eating from the small one pulls the others to it. Nothing moves when no slot comes free.
            bag.Clear();
            bag.Add(berry, 7);
            bag.RemoveAt(1, 1);
            Assert.AreEqual((5, 1), (bag[0].Amount, bag[1].Amount));
            bag.RemoveAt(0, 1);
            Assert.AreEqual((5, 1), (bag[0].Amount, Slots()));
            bag.Clear();
            bag.Add(berry, 15);
            bag.RemoveAt(0, 2);
            bag.RemoveAt(1, 2);
            Assert.AreEqual((3, 3, 5), (bag[0].Amount, bag[1].Amount, bag[2].Amount));
            bag.RemoveAt(1, 1);
            Assert.AreEqual((10, 2), (bag.Count(berry), Slots()));
            Assert.AreEqual(5, bag[1].Amount, "The one that was used stays");
            bag.Remove(berry, 6);
            Assert.AreEqual((4, 1), (bag.Count(berry), Slots()));
        }

        [Test]
        public void WhatIsPutDownOnTheTrainStaysOnIt()
        {
            var player = session.AddPlayer(miner);
            player.Inventory.Add(stone, 3);
            player.Inventory.Add(iron, 2);
            var drop = new RunCommand(CommandKind.Drop, 0, session.Train.EngineRearX + 4f, 3.8f);
            player.MoveTo(session.Train.EngineRearX + 4f, 3.8f, true);
            session.Tick(Step);
            Assert.IsTrue(session.Execute(player, drop).Success);
            var pile = session.Items.Single();
            Assert.AreEqual((true, true, 3, RunSession.UpperDeck), (pile.Aboard, pile.Dropped, pile.Amount, pile.Y));
            Assert.AreEqual(0, session.Available(player, stone), "It has to be picked up before it can be used");

            // The same goods make one pile, and it rides along.
            player.Inventory.Add(stone, 2);
            Assert.IsTrue(session.Execute(player, drop).Success);
            Assert.AreEqual((1, 5), (session.Items.Count, pile.Amount));
            session.Train.AddFuel(20f);
            session.Train.SetNotch(1);
            Run(5f);
            Assert.Greater(session.Train.FrontX, 4f);
            Assert.AreEqual(session.Train.EngineRearX + 4f, session.PositionOf(pile), 0.01f);
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.PickUp, pile.Id)).Success);
            Assert.AreEqual((5, 0), (player.Inventory.Count(stone), session.Items.Count));

            player.MoveTo(session.Train.FrontX + 5f, 0.8f, false);
            session.Tick(Step);
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Drop, 0, session.Train.FrontX + 5f, 0.8f)).Success);
            Assert.IsFalse(session.Items.Single().Aboard);
        }

        [Test]
        public void TrainMovesOnlyWithFuelAndStopsWhenEmpty()
        {
            var player = session.AddPlayer(lumberjack);
            session.Train.SetNotch(1);
            Run(2f);
            Assert.AreEqual(0f, session.Train.FrontX);
            Assert.IsFalse(session.Eraser.IsActive, "Eraser must sleep until the train departs");

            player.Inventory.Add(log, 1);
            Assert.IsTrue(session.TryFeedFurnace(player, log).Success);
            Run(20f);
            Assert.AreEqual(0f, session.Train.Speed);
            float rollsOut = balance.notchSpeeds[1] * balance.notchSpeeds[1] / (2f * balance.trainAcceleration);
            Assert.AreEqual(12f * 1.2f * 1.1f + rollsOut, session.Train.FrontX, 0.1f, "A fifth and then a tenth more than 12 m");
            Assert.IsTrue(session.Eraser.IsActive);
        }

        [Test]
        public void RepairConsumesMaterialsFromBagAndStorage()
        {
            var player = session.AddPlayer(miner);
            Assert.IsFalse(session.TryRepairTrain(player).Success);
            player.Inventory.Add(iron, 1);
            Assert.AreEqual("Needs 2 Iron", session.TryRepairTrain(player).Message);
            session.Storage.Add(iron, 1);
            Assert.IsTrue(session.TryRepairTrain(player).Success);
            Assert.AreEqual(2, session.Train.Health);
            Assert.AreEqual(0, session.Available(player, iron));
            Assert.AreEqual(5, player.Energy);
        }

        [Test]
        public void EraserKeepsComingAndEndsTheRun()
        {
            session.Train.AddFuel(5f);
            session.Train.SetNotch(1);
            Run(300f);
            Assert.AreEqual(RunEndReason.TrainErased, session.EndReason);
        }

        [Test]
        public void EraserWarmsUpSlowlyToFullSpeed()
        {
            float SpeedAt(float distance)
            {
                var train = new TrainState(balance);
                train.AddFuel(60f);
                train.SetNotch(1);
                while (train.FrontX < distance)
                {
                    train.AddFuel(60f);
                    train.Tick(Step, float.PositiveInfinity);
                }
                var eraser = new EraserState(balance, train.RearX);
                eraser.Tick(Step, train);
                return eraser.Speed;
            }
            Assert.AreEqual(balance.eraserStartSpeed, SpeedAt(0.1f), 0.01f);
            Assert.Less(SpeedAt(150f), 0.9f, "Slower than it used to start, up to the first station");
            float last = 0f;
            for (int at = 50; at <= 800; at += 50)
            {
                float speed = SpeedAt(at);
                Assert.Greater(speed, last);
                last = speed;
            }
            Assert.AreEqual(2.4f, SpeedAt(801f), 0.01f);
            Assert.AreEqual(2.4f, SpeedAt(1200f), 0.01f);
        }

        [Test]
        public void ErasedPlayerLosesItemsAndRespawns()
        {
            var player = session.AddPlayer(miner);
            player.Inventory.Add(iron, 3);
            int erased = 0, respawned = 0;
            player.Erased += () => erased++;
            player.Respawned += () => respawned++;
            player.Erase(balance);
            Assert.AreEqual((1, 1), (erased, respawned));
            Assert.IsFalse(player.IsErased, "Back at once");
            Assert.IsFalse(session.IsOver);
            Assert.AreEqual(0, player.Inventory.Count(iron));
            Assert.AreEqual(balance.respawnHealth, player.Health);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void DrivingIntoBrokenTrackCostsOneBar(int notch)
        {
            var train = new TrainState(balance);
            train.Repair();
            train.AddFuel(60f);
            train.SetNotch(notch);
            for (int i = 0; i < 2000; i++) train.Tick(Step, 20f);
            Assert.IsTrue(train.IsBlocked);
            Assert.AreEqual(20f, train.FrontX, 0.01f);
            Assert.AreEqual(1, train.Health, "One bar, once");
            Assert.AreEqual(0, train.Notch, "The lever falls back to stop");
            train.SetNotch(1);
            for (int i = 0; i < 200; i++) train.Tick(Step, 20f);
            Assert.AreEqual(20f, train.FrontX, 0.01f, "No way through until it is fixed");
            for (int i = 0; i < 200; i++) train.Tick(Step, float.PositiveInfinity);
            Assert.Greater(train.FrontX, 21f);
        }

        [Test]
        public void StoppingShortOfBrokenTrackIsFree()
        {
            var train = new TrainState(balance);
            train.AddFuel(60f);
            train.SetNotch(2);
            for (int i = 0; i < 2000; i++)
            {
                if (train.FrontX > 16f) train.SetNotch(0);
                train.Tick(Step, 20f);
            }
            Assert.IsFalse(train.IsBlocked);
            Assert.Less(train.FrontX, 20f);
            Assert.AreEqual(balance.trainStartHealth, train.Health);
        }

        [Test]
        public void WorldIsDeterministicAndAlwaysSurvivable()
        {
            float trainLength = session.Train.FrontX - session.Train.RearX;
            for (int seed = 1; seed <= 200; seed++)
            {
                var a = new WorldGenerator(forest, seed);
                var b = new WorldGenerator(forest, seed);
                bool previousBroken = false;
                for (int i = 0; i < 60; i++)
                {
                    var plan = a.Generate(i);
                    var twin = b.Generate(i);
                    CollectionAssert.AreEqual(plan.Nodes.Select(n => (n.Id, n.X)), twin.Nodes.Select(n => (n.Id, n.X)));
                    Assert.AreEqual(plan.BrokenTrackX, twin.BrokenTrackX);
                    Assert.IsTrue(plan.Nodes.Any(n => n.Definition == tree), "No fuel in segment");
                    if (plan.BrokenTrackX.HasValue)
                    {
                        Assert.IsFalse(previousBroken, "Two breaks in a row");
                        // Still within reach when the train stands right in front of the gap.
                        float rear = plan.BrokenTrackX.Value - trainLength - 0.2f;
                        Assert.IsTrue(plan.Nodes.Any(n => n.Definition == rock && n.X < rear), "No free rock, seed " + seed);
                        Assert.IsTrue(plan.Nodes.Any(n => n.Definition == tree && n.X < rear), "No free tree, seed " + seed);
                    }
                    previousBroken = plan.BrokenTrackX.HasValue;
                }
            }
        }

        [Test]
        public void StartingAreaCoversTwoRepairsAndFuel()
        {
            var plan = new WorldGenerator(forest, 7).Generate(0);
            Assert.AreEqual(4, plan.Nodes.Count(n => n.Definition == rock));
            Assert.AreEqual(balance.trainRepairCost.Single().amount * 2, plan.Nodes.Count(n => n.Definition == rock), "Two bars of the cowcatcher");
            Assert.GreaterOrEqual(plan.Nodes.Count(n => n.Definition == tree), 3);
            Assert.GreaterOrEqual(plan.Nodes.Count(n => n.Definition == bush), 1);
        }
    }
}
