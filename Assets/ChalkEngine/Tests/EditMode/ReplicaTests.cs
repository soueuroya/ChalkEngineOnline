using System.Linq;
using ChalkEngine.Core;
using NUnit.Framework;
using UnityEditor;

namespace ChalkEngine.Tests
{
    /// <summary>Commands, and a guest's copy that follows the host's run. No network involved.</summary>
    public sealed class ReplicaTests
    {
        private const float Step = 0.02f;

        private GameBalance balance;
        private BiomeDefinition forest;
        private ResourceDefinition log;
        private CharacterClassDefinition miner;
        private RunSession host;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = Load<GameBalance>("GameBalance");
            forest = Load<BiomeDefinition>("Forest");
            log = Load<ResourceDefinition>("Log");
            miner = Load<CharacterClassDefinition>("Miner");
            host = new RunSession(balance, forest, 77);
            host.Tick(Step);
        }

        [Test]
        public void NonsenseCommandsAreRefusedQuietly()
        {
            var player = host.AddPlayer(miner);
            foreach (CommandKind kind in System.Enum.GetValues(typeof(CommandKind)))
            {
                if (kind == CommandKind.Erase || kind == CommandKind.RepairTrain) continue;
                foreach (int target in new[] { -5, 9999 })
                    Assert.IsFalse(host.Execute(player, new RunCommand(kind, target)).Success, kind + " " + target);
            }
        }

        [Test]
        public void AnItemGoesToWhoeverAsksFirst()
        {
            var first = host.AddPlayer(miner);
            var second = host.AddPlayer(miner);
            var item = host.Toss(new ResourceAmount(log, 1), 0f, 0f, 0f, 0f, false);
            var command = new RunCommand(CommandKind.PickUp, item.Id);
            Assert.IsTrue(host.Execute(first, command).Success);
            Assert.IsFalse(host.Execute(second, command).Success);
            Assert.AreEqual(1, first.Inventory.Count(log));
            Assert.AreEqual(0, second.Inventory.Count(log));
        }

        [Test]
        public void WhatALeaverCarriedIsNeverLost()
        {
            var stays = host.AddPlayer(miner);
            var leaves = host.AddPlayer(miner);
            host.Storage.Add(log, host.Storage.Capacity - 1);
            leaves.Inventory.Add(log, 3);
            host.RemovePlayer(leaves, 4f, 1f);
            Assert.AreEqual(host.Storage.Capacity, host.Storage.Count(log));
            Assert.AreEqual(2, host.Items.Single().Amount);
            CollectionAssert.AreEqual(new[] { stays }, host.Players);
        }

        [Test]
        public void ACopyThatRanAheadWaitsInsteadOfReversing()
        {
            var start = host.Capture();
            start.TrainX = 10f;
            start.TrainSpeed = 0.5f;
            start.Departed = true;
            var guest = RunSession.Follow(balance, forest, 77, start);
            // A message that was held up: the host is behind where the guest thought.
            var late = start;
            late.TrainX = 9.6f;
            guest.Apply(late);
            Assert.AreEqual(10f, guest.Train.FrontX, 0.001f);
            float last = guest.Train.FrontX;
            for (int i = 0; i < 150; i++)
            {
                guest.Tick(Step);
                Assert.GreaterOrEqual(guest.Train.FrontX, last);
                last = guest.Train.FrontX;
            }
            Assert.AreEqual(9.6f + 0.5f * 150 * Step, last, 0.02f, "And ends up where the host is");
        }

        [Test]
        public void OnlyTheHostChangesTheRun()
        {
            var guest = RunSession.Follow(balance, forest, 77, host.Capture());
            var player = guest.ApplyPlayer(miner, 3);
            Assert.Throws<System.InvalidOperationException>(() => guest.Execute(player, new RunCommand(CommandKind.Shift, 1)));
            // The copy can still tell a player what would work.
            Assert.AreEqual("No fuel - burn some logs", guest.Check(player, new RunCommand(CommandKind.Shift, 1)).Message);
        }

        [Test]
        public void CopyKeepsUpBetweenMessages()
        {
            host.Train.AddFuel(60f);
            host.Train.SetNotch(2);
            var guest = RunSession.Follow(balance, forest, 77, host.Capture());
            float lastX = guest.Train.FrontX;
            for (int i = 1; i <= 1000; i++)
            {
                host.Tick(Step);
                guest.Tick(Step);
                // Ten messages a second, a third of what the game sends.
                if (i % 5 == 0) guest.Apply(host.Capture());
                Assert.AreEqual(host.Train.FrontX, guest.Train.FrontX, 0.3f);
                Assert.AreEqual(host.Eraser.X, guest.Eraser.X, 0.3f);
                Assert.GreaterOrEqual(guest.Train.FrontX, lastX - 0.001f, "Never rolls back while driving");
                lastX = guest.Train.FrontX;
            }
            Assert.Greater(host.Train.FrontX, 30f);
            CollectionAssert.IsSubsetOf(host.Nodes.Where(n => n.X < guest.Train.FrontX + 20f).Select(n => n.Id), guest.Nodes.Select(n => n.Id));
        }

        [Test]
        public void NewsAboutUndrawnTrackIsRemembered()
        {
            var guest = RunSession.Follow(balance, forest, 77, host.Capture());
            var node = host.Nodes.First();
            guest.ApplyTaken(node.Id, node.Definition.TotalDrops);
            Assert.IsNull(guest.FindNode(node.Id));
            guest.Tick(Step);
            Assert.IsTrue(guest.FindNode(node.Id).IsDepleted);
        }

        [Test]
        public void ErasureReachesTheCopyOnce()
        {
            var guest = RunSession.Follow(balance, forest, 77, host.Capture());
            var player = guest.ApplyPlayer(miner, 0);
            int erased = 0, respawned = 0;
            player.Erased += () => erased++;
            player.Respawned += () => respawned++;
            for (int i = 0; i < 3; i++) player.Apply(balance.respawnHealth, balance.respawnEnergy, 1, false);
            Assert.AreEqual(1, erased);
            Assert.AreEqual(1, respawned);
            Assert.IsFalse(player.IsErased);
        }

        [Test]
        public void CopyCanCarryOnWithoutTheHost()
        {
            host.Train.AddFuel(60f);
            host.Train.SetNotch(1);
            for (int i = 0; i < 200; i++) host.Tick(Step);
            var guest = RunSession.Follow(balance, forest, 77, host.Capture());
            guest.ApplyPlayer(miner, 0);
            var player = guest.ApplyPlayer(miner, 1);
            guest.ApplyItem(new LooseItem(12, log, 1, 0f, 0f, 0f, 0f, false));
            guest.TakeOver(player);
            CollectionAssert.AreEqual(new[] { player }, guest.Players);
            float x = guest.Train.FrontX;
            for (int i = 0; i < 100; i++) guest.Tick(Step);
            Assert.Greater(guest.Train.FrontX, x + 1f);
            Assert.IsTrue(guest.Execute(player, new RunCommand(CommandKind.PickUp, 12)).Success);
            Assert.AreEqual(13, guest.Toss(new ResourceAmount(log, 1), 0f, 0f, 0f, 0f, false).Id, "No id is used twice");
        }
    }
}
