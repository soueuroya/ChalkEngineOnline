using System.Linq;
using ChalkEngine.Core;
using NUnit.Framework;
using UnityEditor;

namespace ChalkEngine.Tests
{
    /// <summary>Animals, fighting and cooking, checked against the shipped data assets.</summary>
    public sealed class WildlifeTests
    {
        private const float Step = 0.02f, Ground = 0.75f, Aboard = 1.67f;
        private const int Rabbit = 0, Bird = 1, Deer = 2, Wolf = 3;

        private GameBalance balance;
        private BiomeDefinition forest;
        private ResourceDefinition log, meat, roast;
        private CharacterClassDefinition miner, hunter;
        private CreatureDefinition shippedWolf;
        private RunSession session;

        private static T Load<T>(string name) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/ChalkEngine/Data/" + name + ".asset");

        [SetUp]
        public void SetUp()
        {
            balance = Load<GameBalance>("GameBalance");
            // Wolves that never strike first, unless a test wants them to.
            forest = UnityEngine.Object.Instantiate(Load<BiomeDefinition>("Forest"));
            shippedWolf = forest.creatures[Wolf].creature;
            SetWolf(0f);
            log = Load<ResourceDefinition>("Log");
            meat = Load<ResourceDefinition>("Meat");
            roast = Load<ResourceDefinition>("Roast");
            miner = Load<CharacterClassDefinition>("Miner");
            hunter = Load<CharacterClassDefinition>("Hunter");
            session = Empty();
        }

        private void SetWolf(float firstStrikeChance)
        {
            var wolf = UnityEngine.Object.Instantiate(shippedWolf);
            wolf.firstStrikeChance = firstStrikeChance;
            forest.creatures[Wolf].creature = wolf;
        }

        /// <summary>A run whose own animals have been sent away.</summary>
        private RunSession Empty()
        {
            var run = new RunSession(balance, forest, 1234);
            run.Tick(Step);
            foreach (var creature in run.Creatures.ToArray()) run.ApplyCreatureGone(creature.Id);
            return run;
        }

        private static Creature Place(RunSession run, int kind, float x, int id = 5000)
        {
            run.ApplyCreature(new CreatureSnapshot { Id = id, Kind = (byte)kind, Health = 9, Facing = 1, X = x });
            var creature = run.FindCreature(id);
            run.ApplyCreature(new CreatureSnapshot
            {
                Id = id, Kind = (byte)kind, Health = (byte)creature.Definition.maxHealth, Facing = 1, X = x
            });
            return creature;
        }

        private Creature Place(int kind, float x) => Place(session, kind, x);

        private PlayerState Stand(CharacterClassDefinition who, float x, float y = Ground, bool aboard = false)
        {
            var player = session.AddPlayer(who);
            player.MoveTo(x, y, aboard);
            return player;
        }

        private void Run(float seconds, System.Func<bool> until = null)
        {
            for (float t = 0; t < seconds && (until == null || !until()); t += Step) session.Tick(Step);
        }

        private ActionResult Swing(PlayerState player, int facing) =>
            session.Execute(player, new RunCommand(CommandKind.Swing, 0, player.X, player.Y, facing));

        private void Shoot(PlayerState player, int facing)
        {
            float x = player.X + facing * 0.6f, y = player.Y + 0.32f, speed = facing * 13f;
            Assert.IsTrue(session.Execute(player, new RunCommand(CommandKind.Shoot, 0, x, y, speed, session.Aim(x, y, speed, 1.6f))).Success);
        }

        [Test]
        public void WildlifeIsTheSameForASeedAndWolvesStayAwayAtFirst()
        {
            var seen = new int[forest.creatures.Length];
            for (int seed = 1; seed <= 200; seed++)
            {
                var a = new WorldGenerator(forest, seed);
                var b = new WorldGenerator(forest, seed);
                for (int i = 0; i < 12; i++)
                {
                    var plan = a.Generate(i);
                    CollectionAssert.AreEqual(plan.Creatures.Select(c => (c.Id, c.Kind, c.X)), b.Generate(i).Creatures.Select(c => (c.Id, c.Kind, c.X)));
                    foreach (var creature in plan.Creatures)
                    {
                        seen[creature.Kind]++;
                        Assert.That(creature.X, Is.InRange(plan.StartX, plan.EndX));
                        if (forest.creatures[creature.Kind].creature.IsHostile) Assert.GreaterOrEqual(i, 3, "The start is safe");
                    }
                }
            }
            foreach (int count in seen) Assert.Greater(count, 200);
        }

        [Test]
        public void ShyAnimalsRunFromPeopleOnFootButNotFromTheTrain()
        {
            var deer = Place(Deer, 10f);
            var player = Stand(hunter, 6f, Aboard, true);
            Run(1f);
            Assert.AreNotEqual(CreatureMood.Flee, deer.Mood);
            player.MoveTo(6f, Ground, false);
            Run(0.1f);
            Assert.AreEqual(CreatureMood.Flee, deer.Mood);
            Assert.Greater(deer.VelocityX, 5.15f, "Faster than anybody on foot");
            Run(10f);
            Assert.AreNotEqual(CreatureMood.Flee, deer.Mood, "Calms down again");
            Assert.Greater(deer.X, 6f + deer.Definition.noticeRange);
        }

        [Test]
        public void BirdsFlyAwayForGood()
        {
            var bird = Place(Bird, 10f);
            Stand(miner, 8f);
            Run(0.5f);
            Assert.Greater(bird.Y, 0.5f);
            Run(5f);
            Assert.IsNull(session.FindCreature(bird.Id));
            Assert.AreEqual(0, session.Items.Count, "Nobody caught it");
        }

        [Test]
        public void ArrowsReachEveryAnimalAtEveryDistance([Values(Rabbit, Bird, Deer, Wolf)] int kind, [Values(-1, 1)] int facing)
        {
            for (float distance = 2f; distance <= 12f; distance += 0.5f)
            {
                session = Empty();
                var creature = Place(kind, 12f);
                // From the train, so that nothing runs before the arrow lands.
                var player = Stand(hunter, 12f - facing * distance, Aboard, true);
                Shoot(player, facing);
                Run(1.1f, () => creature.Health < creature.Definition.maxHealth);
                Assert.Less(creature.Health, creature.Definition.maxHealth, $"{creature.Definition.displayName} at {distance}");
            }
        }

        [Test]
        public void HuntingGivesMeat()
        {
            var deer = Place(Deer, 12f);
            var player = Stand(hunter, 5f, Aboard, true);
            Shoot(player, 1);
            Run(1f);
            Assert.IsNull(session.FindCreature(deer.Id), "One arrow is enough");
            Assert.AreEqual(2, session.Items.Count(i => i.Resource == meat && i.Amount == 1));
            Assert.GreaterOrEqual(session.IndexOf(meat), 0);
            Assert.GreaterOrEqual(session.IndexOf(roast), 0);
        }

        [Test]
        public void TheEngineCoversShyAnimals()
        {
            var deer = Place(Deer, (session.Train.RearX + session.Train.FrontX) * 0.5f);
            Assert.IsFalse(session.CanBeHit(deer));
            Assert.IsNull(session.CreatureAt(deer.X, 0.5f));
        }

        [Test]
        public void WolfWarnsLeapsAndBitesOnce()
        {
            var wolf = Place(Wolf, 12f);
            var player = Stand(miner, 6f);
            Run(5f, () => wolf.Mood == CreatureMood.Crouch);
            Assert.AreEqual(CreatureMood.Crouch, wolf.Mood);
            Assert.AreEqual(player.MaxHealth, player.Health);
            Run(0.5f);
            Assert.AreEqual(CreatureMood.Crouch, wolf.Mood, "Time to react");
            Run(1.5f, () => wolf.Mood == CreatureMood.Rest);
            Assert.AreEqual(player.MaxHealth - 1, player.Health);
        }

        [Test]
        public void JumpingOrBoardingSavesYouFromAWolf()
        {
            var wolf = Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            Run(3f, () => wolf.Mood == CreatureMood.Leap);
            player.MoveTo(6f, Ground + 1.5f, false);
            Run(1f, () => wolf.Mood == CreatureMood.Rest);
            Assert.AreEqual(player.MaxHealth, player.Health, "Jumped over it");
            player.MoveTo(6f, Aboard, true);
            Run(20f);
            Assert.AreEqual(player.MaxHealth, player.Health, "It cannot climb");
            Assert.That(wolf.Mood, Is.EqualTo(CreatureMood.Calm).Or.EqualTo(CreatureMood.Stroll));
        }

        [Test]
        public void WolvesCanBeOutrun()
        {
            Place(Wolf, 9f);
            var player = Stand(miner, 4f);
            for (float t = 0; t < 4f; t += Step)
            {
                player.MoveTo(player.X - 5.15f * Step, Ground, false);
                session.Tick(Step);
            }
            Assert.AreEqual(player.MaxHealth, player.Health);
        }

        [Test]
        public void AnybodyCanFightOffAWolf()
        {
            var wolf = Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            player.SpendEnergy(player.MaxEnergy);
            Assert.IsTrue(Swing(player, 1).Success);
            Assert.AreEqual(4, wolf.Health, "Out of reach");
            Assert.IsFalse(Swing(player, 1).Success, "No second blow right after the first");
            Run(1f, () => !player.IsRecovering);
            Run(3f, () => wolf.Mood == CreatureMood.Crouch);
            Assert.IsTrue(Swing(player, -1).Success);
            Assert.AreEqual(4, wolf.Health, "Wrong way");
            for (int i = 0; i < 4; i++)
            {
                Run(3f, () => wolf.Mood == CreatureMood.Crouch);
                Run(1f, () => !player.IsRecovering);
                Assert.IsTrue(Swing(player, 1).Success);
                Assert.AreEqual(3 - i, wolf.Health);
            }
            Assert.IsNull(session.FindCreature(wolf.Id));
            Assert.AreEqual(1, session.Items.Count(i => i.Resource == meat));
            Assert.AreEqual(player.MaxHealth, player.Health, "Blows in time keep it off");
            Assert.IsFalse(session.Execute(Stand(hunter, 6f), new RunCommand(CommandKind.Swing, 0, 6f, Ground, 1f)).Success, "The Hunter has a bow");
        }

        [Test]
        public void OneArrowKillsAWolf()
        {
            var wolf = Place(Wolf, 12f);
            Shoot(Stand(hunter, 6f, Aboard, true), 1);
            Run(1.5f);
            Assert.IsNull(session.FindCreature(wolf.Id));
        }

        [Test]
        public void AWolfThatStrikesFirstBitesThroughABlow()
        {
            SetWolf(1f);
            session = Empty();
            var wolf = Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            Run(3f, () => wolf.Mood == CreatureMood.Crouch);
            Assert.IsTrue(Swing(player, 1).Success);
            Assert.AreEqual(3, wolf.Health, "The blow still counts");
            Run(1f, () => wolf.Mood == CreatureMood.Rest);
            Assert.AreEqual(player.MaxHealth - 1, player.Health);
        }

        [Test]
        public void AWolfGetsInFirstAQuarterOfTheTime()
        {
            forest.creatures[Wolf].creature = shippedWolf;
            session = Empty();
            var player = Stand(miner, 6f);
            int exchanges = 0, bites = 0, id = 6000;
            Creature wolf = null;
            player.Hurt += () => bites++;
            session.CreatureChanged += c => exchanges += c.Mood == CreatureMood.Crouch ? 1 : 0;
            // Somebody who swings as often as the game allows, a moment after the wolf crouches.
            float ready = 0f;
            for (float t = 0; exchanges < 400 && t < 4000f; t += Step)
            {
                if (wolf == null || session.FindCreature(wolf.Id) == null) wolf = Place(session, Wolf, 9f, id++);
                session.Tick(Step);
                player.Restore(9, 9);
                if (wolf.Mood != CreatureMood.Crouch || wolf.Age < 0.3f || t < ready) continue;
                ready = t + balance.attackDelay;
                Swing(player, wolf.X < player.X ? -1 : 1);
            }
            Assert.AreEqual(400, exchanges);
            Assert.That(bites / 400f, Is.InRange(0.18f, 0.32f));
        }

        [Test]
        public void AWolfCanTakeYouDownAndYouAreRedrawn()
        {
            Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            player.Inventory.Add(log, 2);
            int hurt = 0, erased = 0;
            player.Hurt += () => hurt++;
            player.Erased += () => erased++;
            Run(60f, () => erased > 0);
            Assert.AreEqual(5, hurt);
            Assert.AreEqual(1, erased);
            Assert.AreEqual(balance.respawnHealth, player.Health);
            Assert.AreEqual(0, player.Inventory.Count(log));
            Run(5f);
            Assert.AreEqual(balance.respawnHealth, player.Health, "Not bitten again before being back on the board");
        }

        [Test]
        public void TheEraserTakesAnimalsToo()
        {
            var wolf = Place(Wolf, session.Eraser.X + 3f);
            session.Train.AddFuel(60f);
            session.Train.SetNotch(1);
            Run(10f);
            Assert.IsNull(session.FindCreature(wolf.Id));
            Assert.AreEqual(0, session.Items.Count);
        }

        [Test]
        public void CookingNeedsAFireAndIsFreeForTheHunter()
        {
            var cook = session.AddPlayer(hunter);
            var other = session.AddPlayer(miner);
            var command = new RunCommand(CommandKind.Cook, session.IndexOf(meat));
            Assert.IsTrue(string.IsNullOrEmpty(session.Check(cook, command).Message), "No meat, no prompt");
            Assert.IsNull(session.FindCookable(cook));
            cook.Inventory.Add(meat, 2);
            other.Inventory.Add(meat, 1);
            Assert.IsNotEmpty(session.Check(cook, command).Message, "Says that it needs a fire");
            session.Train.AddFuel(10f);
            Assert.IsTrue(session.Execute(cook, command).Success);
            Assert.IsTrue(session.Execute(other, command).Success);
            Assert.AreEqual(1, cook.Inventory.Count(meat));
            Assert.AreEqual(1, cook.Inventory.Count(roast));
            Assert.AreEqual(cook.MaxEnergy, cook.Energy);
            Assert.AreEqual(other.MaxEnergy - 1, other.Energy);
            Assert.IsFalse(session.Execute(cook, new RunCommand(CommandKind.Cook, session.IndexOf(log))).Success);
            Assert.Greater(roast.energyRestored, meat.energyRestored);
        }

        [Test]
        public void CookingNeverLosesMeatInAFullBag()
        {
            var cook = session.AddPlayer(hunter);
            session.Train.AddFuel(10f);
            var command = new RunCommand(CommandKind.Cook, session.IndexOf(meat));
            cook.Inventory.Add(log, log.maxStack * (cook.Inventory.SlotCount - 1));
            cook.Inventory.Add(meat, 2);
            Assert.AreEqual("Inventory full", session.Execute(cook, command).Message);
            Assert.AreEqual(2, cook.Inventory.Count(meat));
            cook.Inventory.Remove(meat, 1);
            Assert.IsTrue(session.Execute(cook, command).Success, "The last piece makes its own room");
            Assert.AreEqual(1, cook.Inventory.Count(roast));
        }

        [Test]
        public void ACopySeesTheSameHunt()
        {
            session.Train.AddFuel(60f);
            var guest = RunSession.Follow(balance, forest, 1234, session.Capture());
            foreach (int id in session.GoneCreatures) guest.ApplyCreatureGone(id);
            guest.Tick(Step);
            CollectionAssert.IsEmpty(guest.Creatures);
            int hurt = 0, gone = 0;
            guest.CreatureHurt += _ => hurt++;
            guest.CreatureGone += _ => gone++;
            session.CreatureChanged += c => guest.ApplyCreature(c.Capture());
            session.CreatureHurt += c => guest.ApplyCreature(c.Capture());
            var wolf = Place(Wolf, 13f);
            var deer = Place(session, Deer, 16f, 5001);
            var player = Stand(miner, 6f);
            for (float t = 0; t < 12f; t += Step)
            {
                session.Tick(Step);
                guest.Tick(Step);
                foreach (var creature in session.Creatures)
                    Assert.AreEqual(creature.X, guest.FindCreature(creature.Id).X, 0.4f, creature.Mood.ToString());
            }
            Assert.AreEqual(wolf.Mood, guest.FindCreature(wolf.Id).Mood);
            Assert.Less(player.Health, player.MaxHealth);
            hurt = 0;
            session.Hurt(deer, 9, 0f);
            Assert.IsNull(guest.FindCreature(deer.Id));
            Assert.AreEqual(1, hurt);
            Assert.AreEqual(1, gone);

            // The host leaves, and the wolf goes on hunting in the copy.
            var survivor = guest.ApplyPlayer(miner, 7);
            guest.TakeOver(survivor);
            survivor.MoveTo(guest.FindCreature(wolf.Id).X - 4f, Ground, false);
            for (float t = 0; t < 5f; t += Step) guest.Tick(Step);
            Assert.Less(survivor.Health, survivor.MaxHealth);
        }
    }
}
