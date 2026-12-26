using System.Collections.Generic;
using System.Linq;
using ChalkEngine.Core;
using NUnit.Framework;
using UnityEditor;

namespace ChalkEngine.Tests
{
    /// <summary>Hidden places, jobs and hired hands, checked against the shipped data assets.</summary>
    public sealed class SecretsAndJobsTests
    {
        private const float Step = 0.02f;

        private GameBalance balance;
        private JourneyDefinition journey;
        private CharacterClassDefinition miner, manager, lumberjack;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = Load<GameBalance>("GameBalance");
            // Boards at every station, and nothing in the way.
            journey = UnityEngine.Object.Instantiate(Load<JourneyDefinition>("Journey"));
            journey.completeStation = 1f;
            journey.places = new PlaceDefinition[0];
            miner = Load<CharacterClassDefinition>("Miner");
            manager = Load<CharacterClassDefinition>("Manager");
            lumberjack = Load<CharacterClassDefinition>("Lumberjack");
        }

        /// <summary>Drives until the condition holds, mending every gap.</summary>
        private static void Drive(RunSession session, System.Func<bool> there)
        {
            session.Train.Repair();
            for (int i = 0; !there(); i++)
            {
                Assert.Less(i, 60000, "Never got there");
                Assert.IsFalse(session.IsOver);
                session.Train.AddFuel(60f);
                session.Train.SetNotch(2);
                if (session.NextBreak() is { } gap) session.ApplyRepaired(gap.Id);
                session.Tick(Step);
            }
            session.Train.SetNotch(0);
            while (session.Train.Speed > 0f) session.Tick(Step);
        }

        private RunSession AtSecret(CharacterClassDefinition crew, out PlayerState player, int seed = 5)
        {
            var session = new RunSession(balance, journey, seed);
            player = session.AddPlayer(crew);
            Drive(session, () => session.Secrets.Any(s => s.X < session.FrontierX));
            return session;
        }

        [Test]
        public void EveryRunHasASecretEarlyOnAndItIsNeverInTheWay()
        {
            int trees = 0, caves = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var generator = new WorldGenerator(journey, seed);
                Assert.IsTrue(Enumerable.Range(0, journey.firstStretch).Any(i => generator.SecretAt(i) != null), "Seed " + seed);
                for (int i = 0; i < 60; i++)
                {
                    var plan = generator.Generate(i);
                    Assert.AreSame(generator.SecretAt(i), plan.Secret);
                    if (plan.Secret == null) continue;
                    if (plan.Secret.doorAction == ActionKind.Chop) trees++;
                    else caves++;
                    CollectionAssert.Contains(plan.Biome.secrets, plan.Secret);
                    Assert.IsNull(plan.Station);
                    Assert.IsNull(plan.BrokenTrackX);
                    foreach (var node in plan.Nodes)
                    {
                        Assert.GreaterOrEqual(System.Math.Abs(node.X - plan.SecretX), plan.Secret.clearance - 0.01f);
                        Assert.That(node.X, Is.InRange(plan.StartX, plan.EndX));
                    }
                    Assert.AreEqual(plan.Secret.guards.Length, plan.Creatures.Count(c => c.Y < RunSession.Underground));
                    Assert.AreEqual(plan.Creatures.Count, plan.Creatures.Select(c => c.Id).Distinct().Count());
                }
            }
            Assert.Greater(trees, 200);
            Assert.Greater(caves, 50);
        }

        [Test]
        public void SecretsVaryAndNoneComesBackBeforeTheOthers()
        {
            var firsts = new HashSet<string>();
            foreach (var land in journey.biomes.Where(b => b.secrets.Length > 0))
            {
                Assert.AreEqual(3, land.secrets.Distinct().Count());
                Assert.AreEqual(3, land.secrets.Select(s => s.relicArt).Distinct().Count());
            }
            for (int seed = 1; seed <= 30; seed++)
            {
                var generator = new WorldGenerator(journey, seed);
                var seen = new List<SecretDefinition>();
                for (int i = 0; i < 400; i++)
                    if (generator.SecretAt(i) is { } secret && secret.doorAction == ActionKind.Chop) seen.Add(secret);
                firsts.Add(seen[0].name);
                Assert.AreEqual(3, seen.Distinct().Count(), "Seed " + seed);
            }
            Assert.AreEqual(3, firsts.Count, "Not always the same one first");
        }

        [Test]
        public void EverythingInASecretCanBeReached()
        {
            foreach (var secret in journey.biomes.SelectMany(b => b.secrets))
            {
                bool On(float x, float y, float edge) => secret.floors.Any(f => System.Math.Abs(f.y - y) < 0.15f && x > f.left + edge && x < f.right - edge);
                Assert.IsTrue(secret.ladders.Any(l => l.x == 0f && l.bottom * l.top == 0f), secret.name + ": the way in");
                foreach (var ladder in secret.ladders)
                    foreach (float end in new[] { ladder.bottom, ladder.top })
                        Assert.IsTrue(end == 0f || On(ladder.x, end, 0.4f), $"{secret.name}: ladder at {ladder.x}");
                foreach (var floor in secret.floors)
                    Assert.IsTrue(secret.ladders.Any(l => l.x > floor.left && l.x < floor.right && (l.top == floor.y || l.bottom == floor.y)), secret.name);
                foreach (var chest in secret.chests) Assert.IsTrue(On(chest.x, chest.y, 0.4f), $"{secret.name}: chest at {chest.x}");
                foreach (var guard in secret.guards) Assert.IsTrue(On(guard.left, guard.y, 0.3f) && On(guard.right, guard.y, 0.3f), secret.name);
                Assert.AreEqual(1, secret.chests.Count(c => c.relic));
                Assert.IsNotNull(secret.relicArt);
                Assert.IsNotNull(secret.art);
                foreach (var ladder in secret.ladders)
                    foreach (var wall in secret.walls)
                        Assert.IsFalse(ladder.x + 0.45f > wall.xMin && ladder.x - 0.45f < wall.xMax && wall.yMax > ladder.bottom + 0.1f && wall.yMin < ladder.top - 0.1f,
                            $"{secret.name}: rock in the shaft at {ladder.x}");
            }
        }

        [Test]
        public void TheRightTradeOpensADoorAtOnceAndOthersCanToo()
        {
            var session = AtSecret(lumberjack, out var expert);
            var secret = session.Secrets.First();
            var open = new RunCommand(CommandKind.OpenDoor, secret.Id);
            Assert.IsFalse(session.CanOpenChest(expert, secret, 0).Success, "Not through a closed door");
            Assert.IsTrue(session.Execute(expert, open).Success);
            Assert.IsTrue(secret.IsOpen);
            Assert.AreEqual(expert.MaxEnergy, expert.Energy);
            Assert.IsFalse(session.Execute(expert, open).Success);

            session = AtSecret(manager, out var other);
            secret = session.Secrets.First();
            for (int i = 1; i <= secret.Definition.doorHits; i++)
            {
                Assert.IsFalse(secret.IsOpen);
                Assert.IsTrue(session.Execute(other, open).Success);
                Assert.AreEqual(other.MaxEnergy - i, other.Energy);
            }
            Assert.IsTrue(secret.IsOpen);
        }

        [Test]
        public void ChestsHoldTheSameForASeedAndTheTreasureIsPaidForAtAStation()
        {
            var amounts = new List<string>();
            for (int round = 0; round < 2; round++)
            {
                var session = AtSecret(lumberjack, out var player);
                var secret = session.Secrets.First();
                session.Execute(player, new RunCommand(CommandKind.OpenDoor, secret.Id));
                var loot = new List<string>();
                session.ItemAppeared += item => loot.Add($"{item.Amount} {item.Resource.name} {item.X:0.00}");
                for (int i = 0; i < secret.Definition.chests.Length; i++)
                {
                    var command = new RunCommand(CommandKind.OpenChest, RunSession.Address(secret.Id, i));
                    Assert.IsTrue(session.Execute(player, command).Success);
                    Assert.IsFalse(session.Execute(player, command).Success, "Only once");
                }
                Assert.IsTrue(loot.Any(l => l.Contains("Gold")));
                amounts.Add(string.Join(",", loot));

                var relic = session.Quests.Single();
                Assert.AreEqual(QuestKind.Relic, relic.Plan.Kind);
                Drive(session, () => session.Stations.Any(s => s.StartX < session.Train.FrontX + 5f));
                player.Inventory.Clear();
                Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.FinishQuest, relic.Id, session.Stations[0].Number)).Success);
                Assert.AreEqual(secret.Definition.relicGold, player.Inventory.Count(session.Currency));
                Assert.AreEqual(1, session.QuestsDone);
            }
            Assert.AreEqual(amounts[0], amounts[1]);
        }

        [Test]
        public void BoardsAskForThingsTheLandAheadHas()
        {
            var kinds = new HashSet<QuestKind>();
            for (int seed = 1; seed <= 150; seed++)
            {
                var generator = new WorldGenerator(journey, seed);
                for (int i = 0, number = 0; number < 5; i++)
                {
                    if (!generator.IsStation(i)) continue;
                    var ahead = generator.BiomeOf(i + 1);
                    var station = generator.Generate(i).Station;
                    Assert.AreEqual(number, station.Number);
                    Assert.AreEqual(journey.questsPerStation, station.Quests.Length);
                    CollectionAssert.AreEqual(station.Quests.Select(q => q.Text), new WorldGenerator(journey, seed).QuestsAt(number).Select(q => q.Text));
                    foreach (var quest in station.Quests)
                    {
                        kinds.Add(quest.Kind);
                        Assert.That(quest.Gold, Is.InRange(4, 32), quest.Text);
                        if (quest.Kind == QuestKind.Bring)
                        {
                            Assert.IsTrue(ahead.nodes.Any(n => n.node.drops.Any(d => d.resource == quest.Resource)), quest.Text);
                            Assert.That(quest.Amount, Is.InRange(2, 8));
                            Assert.Greater(quest.Gold, quest.Amount * journey.sellGold, "Better than just selling");
                        }
                        if (quest.Kind == QuestKind.Hunt) Assert.IsTrue(ahead.creatures.Any(c => c.creature == quest.Creature), quest.Text);
                    }
                    number++;
                }
            }
            Assert.AreEqual(3, kinds.Count);
        }

        /// <summary>Stops at the first station of a run whose board offers this kind of job.</summary>
        private RunSession AtBoard(QuestKind kind, CharacterClassDefinition crew, out PlayerState player, out int offer)
        {
            int seed = Enumerable.Range(1, 200).First(s => new WorldGenerator(journey, s).QuestsAt(0).Any(q => q.Kind == kind));
            var session = new RunSession(balance, journey, seed);
            player = session.AddPlayer(crew);
            Drive(session, () => session.Stations.Count > 0);
            offer = System.Array.FindIndex(session.Stations[0].Quests, q => q.Kind == kind);
            return session;
        }

        [Test]
        public void GoodsAreDeliveredToTheNextStation()
        {
            var session = AtBoard(QuestKind.Bring, manager, out var player, out int offer);
            var accept = new RunCommand(CommandKind.AcceptQuest, RunSession.Address(0, offer));
            Assert.IsTrue(session.Execute(player, accept).Success);
            Assert.IsFalse(session.Execute(player, accept).Success, "Only once");
            for (int i = 0; i < session.Stations[0].Quests.Length; i++)
                if (i != offer)
                    Assert.AreEqual("Finish the job you have first",
                        session.Execute(player, new RunCommand(CommandKind.AcceptQuest, RunSession.Address(0, i))).Message);
            var quest = session.Quests.Single();
            var plan = quest.Plan;
            Assert.IsFalse(session.Execute(player, new RunCommand(CommandKind.FinishQuest, plan.Id, 0)).Success, "Not where it came from");
            Drive(session, () => session.Stations.Any(s => s.Number == 1));
            var finish = new RunCommand(CommandKind.FinishQuest, plan.Id, 1);
            foreach (var resource in session.Resources) session.Storage.Remove(resource, 99);
            Assert.IsFalse(session.Execute(player, finish).Success, "Empty-handed");
            // Partly in the pocket, partly on the train.
            player.Inventory.Add(plan.Resource, 1);
            session.Storage.Add(plan.Resource, plan.Amount - 1);
            Assert.IsTrue(session.Execute(player, finish).Success);
            Assert.AreEqual(QuestStatus.Done, quest.Status);
            Assert.AreEqual(0, session.Available(player, plan.Resource));
            Assert.Greater(player.Inventory.Count(session.Currency), plan.Gold, "The Manager haggles");
        }

        [Test]
        public void PassengersDoNotLikeCrashesAndStationsDoNotWait()
        {
            var session = AtBoard(QuestKind.Escort, miner, out var player, out int offer);
            session.Execute(player, new RunCommand(CommandKind.AcceptQuest, RunSession.Address(0, offer)));
            Assert.IsTrue(session.HasPassenger);
            session.Train.SetNotch(2);
            for (int i = 0; session.Train.Crashes == 0; i++)
            {
                Assert.Less(i, 60000);
                session.Train.AddFuel(60f);
                session.Train.Repair();
                session.Tick(Step);
            }
            Assert.IsFalse(session.HasPassenger);
            Assert.AreEqual(QuestStatus.Failed, session.Quests.Single().Status);

            session = AtBoard(QuestKind.Bring, miner, out player, out offer);
            session.Execute(player, new RunCommand(CommandKind.AcceptQuest, RunSession.Address(0, offer)));
            Drive(session, () => session.Quests.Single().Status != QuestStatus.Active);
            Assert.AreEqual(QuestStatus.Failed, session.Quests.Single().Status, "The eraser took the station");
            Assert.IsFalse(session.IsOver, "A missed job never ends a run");
        }

        [Test]
        public void HuntsAreCounted()
        {
            var session = AtBoard(QuestKind.Hunt, miner, out var player, out int offer);
            session.Execute(player, new RunCommand(CommandKind.AcceptQuest, RunSession.Address(0, offer)));
            var quest = session.Quests.Single();
            int kind = session.CreatureKinds.ToList().IndexOf(quest.Plan.Creature);
            Assert.IsFalse(RunSession.IsFor(quest, session.Stations[0]));
            for (int i = 0; i < quest.Plan.Amount; i++)
            {
                session.ApplyCreature(new CreatureSnapshot
                    { Id = 90000 + i, Kind = (byte)kind, Health = 1, Facing = 1, X = session.Train.FrontX + 3f });
                session.Hurt(session.FindCreature(90000 + i), 1, 0f);
                Assert.AreEqual(i + 1, quest.Progress);
            }
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.FinishQuest, quest.Id, 0)).Success);
        }

        [Test]
        public void HandsWorkForGoldAndOnlyForThoseWhoTravelAlone()
        {
            var session = new RunSession(balance, journey, 9);
            var player = session.AddPlayer(miner);
            Drive(session, () => session.Stations.Count > 0);
            var station = session.Stations[0];
            var hire = new RunCommand(CommandKind.Hire, 0);
            var hand = session.HandAt(station);
            Assert.AreNotSame(miner, hand, "Never a second one of the same kind");
            Assert.IsFalse(session.Execute(player, hire).Success, "No gold");
            player.Inventory.Add(session.Currency, 20);
            session.TravelsAlone = false;
            Assert.IsNull(session.HandAt(station));
            Assert.IsFalse(session.Execute(player, hire).Success);
            session.TravelsAlone = true;
            PlayerState hired = null;
            session.HandHired += (who, where) => hired = who;
            Assert.IsTrue(session.Execute(player, hire).Success);
            Assert.AreSame(hand, hired.Class);
            Assert.AreEqual(20 - station.HandGold, player.Inventory.Count(session.Currency));
            Assert.IsNull(session.HandAt(station), "One per station");
        }

        [Test]
        public void GuestsHearAboutSecretsAndJobs()
        {
            var session = AtSecret(lumberjack, out var player);
            var secret = session.Secrets.First();
            int treasure = System.Array.FindIndex(secret.Definition.chests, chest => chest.relic);
            session.Execute(player, new RunCommand(CommandKind.OpenDoor, secret.Id));
            session.Execute(player, new RunCommand(CommandKind.OpenChest, RunSession.Address(secret.Id, treasure)));
            var guest = RunSession.Follow(balance, journey, 5, session.Capture());
            // Told before the guest has drawn that far.
            guest.ApplySecret(secret.Id, secret.Code);
            foreach (var quest in session.Quests) guest.ApplyQuest(quest.Id, quest.Code);
            guest.Tick(Step);
            var copy = guest.FindSecret(secret.Id);
            Assert.IsTrue(copy.IsOpen);
            Assert.IsTrue(copy.IsEmptied(treasure));
            Assert.IsFalse(copy.IsEmptied(0));
            Assert.AreEqual(session.Quests.Single().Plan.Text, guest.Quests.Single().Plan.Text);
        }
    }
}
