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
        private const int Rabbit = 0, Bird = 1, Deer = 2, Wolf = 3, Snake = 4, Crow = 5, Eagle = 6;

        private GameBalance balance;
        private BiomeDefinition forest;
        private ResourceDefinition log, meat, roast;
        private CharacterClassDefinition miner, hunter, manager;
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
            // Eagles live elsewhere, but one land is enough for a test.
            forest.creatures = forest.creatures.Append(new BiomeDefinition.CreatureSpawn
                { creature = Load<CreatureDefinition>("Eagle"), chance = 0.2f, upTo = 1, firstSegment = 4 }).ToArray();
            log = Load<ResourceDefinition>("Log");
            meat = Load<ResourceDefinition>("Meat");
            roast = Load<ResourceDefinition>("Roast");
            miner = Load<CharacterClassDefinition>("Miner");
            hunter = Load<CharacterClassDefinition>("Hunter");
            manager = Load<CharacterClassDefinition>("Manager");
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
        public void JumpingSavesYouFromAWolf()
        {
            var wolf = Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            Run(3f, () => wolf.Mood == CreatureMood.Leap);
            player.MoveTo(6f, Ground + 1.5f, false);
            Run(1f, () => wolf.Mood == CreatureMood.Rest);
            Assert.AreEqual(player.MaxHealth, player.Health, "Jumped over it");
        }

        [Test]
        public void WolvesFollowOnToTheTrainAndDownAgain()
        {
            float x = session.Train.EngineRearX + 3f, lower = RunSession.LowerDeck + 0.75f, upper = RunSession.UpperDeck + 0.75f;
            var player = Stand(miner, x, lower, true);
            var wolf = Place(Wolf, x + 8f);
            Run(10f, () => wolf.Deck == 1);
            Assert.AreEqual(1, wolf.Deck, "Jumps aboard");
            Assert.AreEqual(RunSession.LowerDeck, wolf.Y, 0.01f);
            Assert.AreEqual(player.MaxHealth, player.Health, "The jump itself does not bite");
            Run(6f, () => player.Health < player.MaxHealth);
            Assert.AreEqual(player.MaxHealth - 1, player.Health);

            player.MoveTo(x, upper, true);
            Run(8f, () => wolf.Deck == 2);
            Assert.AreEqual(RunSession.UpperDeck, wolf.Y, 0.01f, "Up to the cab");
            int health = player.Health;
            Run(6f, () => player.Health < health);
            Assert.AreEqual(health - 1, player.Health);

            player.MoveTo(x + 9f, Ground, false);
            Run(8f, () => wolf.Deck == 0 && wolf.Mood != CreatureMood.Leap);
            Assert.AreEqual((0, 0f), (wolf.Deck, wolf.Y), "And after them when they leave");
        }

        [Test]
        public void AWolfAboardRidesAlongAndLeavesItsMeat()
        {
            float x = session.Train.EngineRearX + 3f;
            var player = Stand(manager, x, RunSession.LowerDeck + 0.75f, true);
            var wolf = Place(Wolf, x + 5f);
            Run(10f, () => wolf.Deck == 1 && wolf.Mood == CreatureMood.Crouch);
            Assert.AreEqual(CreatureMood.Crouch, wolf.Mood);
            session.Train.Repair();
            session.Train.AddFuel(60f);
            session.Train.SetNotch(2);
            float before = session.Train.FrontX;
            for (int i = 0; i < 400; i++)
            {
                session.Tick(Step);
                player.MoveTo(session.Train.EngineRearX + 3f, RunSession.LowerDeck + 0.75f, true);
                Assert.That(wolf.X, Is.InRange(session.Train.RearX, session.Train.FrontX));
            }
            Assert.Greater(session.Train.FrontX, before + 3f);
            Assert.AreEqual(1, wolf.Deck);
            int items = session.Items.Count;
            session.Hurt(wolf, 99, 0f);
            Assert.AreEqual((items, true), (session.Items.Count, player.Inventory.Count(meat) > 0), "Straight into the bag");
        }

        [Test]
        public void ACopySeesAWolfComeAboard()
        {
            session.Train.Repair();
            session.Train.AddFuel(60f);
            session.Train.SetNotch(1);
            var guest = RunSession.Follow(balance, forest, 1234, session.Capture());
            foreach (int id in session.GoneCreatures) guest.ApplyCreatureGone(id);
            session.CreatureChanged += c => guest.ApplyCreature(c.Capture());
            session.CreatureHurt += c => guest.ApplyCreature(c.Capture());
            var player = Stand(miner, session.Train.EngineRearX + 3f, RunSession.LowerDeck + 0.75f, true);
            var wolf = Place(Wolf, player.X + 6f);
            bool boarded = false;
            for (float t = 0; t < 14f; t += Step)
            {
                session.Tick(Step);
                guest.Apply(session.Capture());
                guest.Tick(Step);
                player.MoveTo(session.Train.EngineRearX + 3f, RunSession.LowerDeck + 0.75f, true);
                boarded |= wolf.Deck == 1;
                Assert.AreEqual(wolf.X, guest.FindCreature(wolf.Id).X, 0.5f, wolf.Mood.ToString());
                Assert.AreEqual(wolf.Y, guest.FindCreature(wolf.Id).Y, 0.3f, wolf.Mood.ToString());
            }
            Assert.IsTrue(boarded);
        }

        [Test]
        public void MoreEnemiesTheFartherItGoes()
        {
            var kinds = session.CreatureKinds;
            var near = new int[2];
            var far = new int[2];
            for (int seed = 1; seed <= 300; seed++)
            {
                var world = new WorldGenerator(forest, seed);
                for (int i = 6; i < 66; i++)
                {
                    var plan = world.Generate(i);
                    var counts = i < 16 ? near : i >= 56 ? far : null;
                    if (counts == null) continue;
                    foreach (var creature in plan.Creatures) counts[kinds[creature.Kind].IsHostile ? 1 : 0]++;
                }
            }
            TestContext.WriteLine($"Prey {near[0]} to {far[0]}, enemies {near[1]} to {far[1]}");
            Assert.That((float)far[1] / near[1], Is.InRange(1.9f, 2.4f));
            Assert.That((float)far[0] / near[0], Is.InRange(0.93f, 1.07f), "Prey stays as rare as it was");
        }

        [Test]
        public void ACrowTakesOneThingAndDropsItWhenHit()
        {
            var player = Stand(miner, 10f);
            player.Inventory.Add(log, 3);
            var crow = Place(Crow, 15f);
            Run(8f, () => crow.Mood == CreatureMood.Crouch);
            Assert.AreEqual(CreatureMood.Crouch, crow.Mood, "It shouts first");
            Assert.Greater(crow.Y, 2f, "Up in the air");
            Run(3f, () => crow.Mood == CreatureMood.Flee);
            Assert.AreEqual(CreatureMood.Flee, crow.Mood);
            Assert.AreEqual((2, player.MaxHealth - 1), (player.Inventory.Count(log), player.Health), "It costs a log, and it hurts");
            Assert.AreSame(log, crow.Loot, "Everybody can see what it has");
            Assert.AreEqual(session.IndexOf(log) + 1, crow.Capture().Loot);
            int lying = session.Items.Count(i => i.Resource == log);
            session.Hurt(crow, 1, 0f);
            Assert.IsNull(session.FindCreature(crow.Id), "One hit is enough");
            Assert.AreEqual(lying + 1, session.Items.Count(i => i.Resource == log), "It lets go");
        }

        [Test]
        public void ACrowBitesEmptyPocketsAndMissesWhoeverMoves()
        {
            var player = Stand(miner, 10f);
            var crow = Place(Crow, 15f);
            Run(8f, () => crow.Mood == CreatureMood.Leap);
            player.MoveTo(player.X - 2.5f, Ground, false);
            Run(3f, () => crow.Mood == CreatureMood.Chase);
            Assert.AreEqual(player.MaxHealth, player.Health, "Where it aimed there is nobody");
            Run(8f, () => player.Health < player.MaxHealth);
            Assert.AreEqual(player.MaxHealth - 1, player.Health);
        }

        [Test]
        public void AnEagleHitsTheSpotItHangsOverAndIsWindedAfterwards()
        {
            var player = Stand(miner, 10f);
            var eagle = Place(Eagle, 16f);
            Run(10f, () => eagle.Mood == CreatureMood.Crouch);
            Assert.AreEqual(CreatureMood.Crouch, eagle.Mood);
            Assert.AreEqual(player.X, eagle.X, 0.6f, "Right above");
            Run(0.9f);
            Assert.AreEqual(CreatureMood.Crouch, eagle.Mood, "Time to leave");
            player.MoveTo(player.X - 2f, Ground, false);
            Run(2f, () => eagle.Mood == CreatureMood.Rest);
            Assert.AreEqual((CreatureMood.Rest, 0f), (eagle.Mood, eagle.Y), "Down on the ground");
            Assert.AreEqual(player.MaxHealth, player.Health);
            float x = eagle.X;
            Run(1.5f);
            Assert.AreEqual((CreatureMood.Rest, x), (eagle.Mood, eagle.X), "Winded");
            Run(12f, () => player.Health < player.MaxHealth);
            Assert.AreEqual(player.MaxHealth - 2, player.Health, "Whoever stays gets the full weight");
        }

        [Test]
        public void ARoofKeepsThemOff([Values(Crow, Eagle)] int kind)
        {
            float x = session.Train.EngineRearX + 3f;
            var player = Stand(miner, x, RunSession.LowerDeck + 0.75f, true);
            Place(kind, x + 5f);
            Run(12f);
            Assert.IsTrue(session.IsSheltered(player));
            Assert.AreEqual(player.MaxHealth, player.Health);
            player.MoveTo(x, RunSession.UpperDeck + 0.75f, true);
            Run(12f, () => player.Health < player.MaxHealth);
            Assert.Less(player.Health, player.MaxHealth, "On top there is none");
        }

        [Test]
        public void ASnakeStrikesOnceAndNeverFollows()
        {
            var player = Stand(miner, 10f);
            var snake = Place(Snake, 11.4f);
            Run(2f, () => snake.Mood == CreatureMood.Crouch);
            Assert.AreEqual(CreatureMood.Crouch, snake.Mood, "It rattles");
            Run(2f, () => snake.Mood == CreatureMood.Rest);
            Assert.AreEqual((player.MaxHealth - 2, player.MaxEnergy - 1), (player.Health, player.Energy), "Venom");
            float x = snake.X;
            player.MoveTo(5f, Ground, false);
            Run(6f);
            Assert.AreEqual(x, snake.X, snake.Definition.roamRange + 0.5f, "Stays where it lives");
            Assert.AreEqual(player.MaxHealth - 2, player.Health);

            player.MoveTo(snake.X - 1.2f, Ground, false);
            Run(3f, () => snake.Mood == CreatureMood.Leap);
            player.MoveTo(player.X, Ground + 1f, false);
            Run(1f, () => snake.Mood == CreatureMood.Rest);
            Assert.AreEqual(player.MaxHealth - 2, player.Health, "Jumped over it");
        }

        [Test]
        public void EveryClassKnowsHowManyHitsItTakes()
        {
            var kinds = session.CreatureKinds;
            foreach (var (kind, sharp, blunt) in new[] { (Crow, 1, 1), (Snake, 1, (int)System.Math.Round(miner.hitsPerEnemy * 0.5, System.MidpointRounding.AwayFromZero)) })
                Assert.AreEqual((sharp, blunt), (RunSession.HitsNeeded(hunter, kinds[kind]), RunSession.HitsNeeded(miner, kinds[kind])), kinds[kind].name);
            var eagle = Place(Eagle, 11f);
            Stand(miner, 40f);
            int hits = RunSession.HitsNeeded(hunter, eagle.Definition);
            for (int i = 0; i < hits; i++) session.Hurt(eagle, RunSession.Damage(hunter, eagle.Definition), 0f);
            Assert.IsNull(session.FindCreature(eagle.Id));
        }

        [Test]
        public void ACopySeesTheSameAttackFromAbove([Values(Crow, Eagle)] int kind)
        {
            session.Train.Repair();
            session.Train.AddFuel(60f);
            session.Train.SetNotch(1);
            var guest = RunSession.Follow(balance, forest, 1234, session.Capture());
            foreach (int id in session.GoneCreatures) guest.ApplyCreatureGone(id);
            int messages = 0;
            session.CreatureChanged += c =>
            {
                messages++;
                guest.ApplyCreature(c.Capture());
            };
            session.CreatureGone += c => guest.ApplyCreatureGone(c.Id);
            var player = Stand(miner, session.Train.EngineRearX + 3f, RunSession.UpperDeck + 0.75f, true);
            var foe = Place(kind, player.X + 6f);
            int struck = 0;
            var before = foe.Mood;
            for (float t = 0; t < 14f && session.FindCreature(foe.Id) != null; t += Step)
            {
                session.Tick(Step);
                guest.Apply(session.Capture());
                guest.Tick(Step);
                player.MoveTo(session.Train.EngineRearX + 3f, RunSession.UpperDeck + 0.75f, true);
                if (foe.Mood == CreatureMood.Leap && before != CreatureMood.Leap) struck++;
                before = foe.Mood;
                if (guest.FindCreature(foe.Id) is not { } copy) continue;
                Assert.AreEqual(foe.X, copy.X, 0.5f, foe.Mood.ToString());
                Assert.AreEqual(foe.Y, copy.Y, 0.5f, foe.Mood.ToString());
            }
            Assert.Greater(struck, 0);
            Assert.Less(player.Health, player.MaxHealth, "The train does not carry anybody out of reach");
            Assert.Less(messages, 80, "A message now and then, not every step");
        }

        [Test]
        public void ArrowsReachWhatFlies([Values(Crow, Eagle)] int kind)
        {
            var player = Stand(hunter, 6f);
            var foe = Place(kind, 12f);
            Run(4f, () => foe.Y > 2.5f);
            int health = foe.Health;
            Shoot(player, foe.X < player.X ? -1 : 1);
            Run(1f, () => foe.Health < health);
            Assert.Less(foe.Health, health);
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
        public void EveryClassNeedsItsOwnNumberOfHits()
        {
            var spider = Load<CreatureDefinition>("Spider");
            foreach (var (name, enemy, animal) in new[] { ("Lumberjack", 4, 2), ("Miner", 3, 2), ("Manager", 3, 2), ("Hunter", 2, 1) })
            {
                var who = Load<CharacterClassDefinition>(name);
                foreach (var (kind, hits) in new[]
                {
                    (shippedWolf, enemy), (spider, enemy), (forest.creatures[Deer].creature, animal),
                    (forest.creatures[Rabbit].creature, animal), (forest.creatures[Bird].creature, 1)
                })
                {
                    int damage = RunSession.Damage(who, kind);
                    Assert.LessOrEqual(kind.maxHealth, damage * hits, $"{name} and {kind.name}");
                    Assert.Greater(kind.maxHealth, damage * (hits - 1), $"{name} and {kind.name}");
                }
            }
        }

        /// <summary>Waits for the arm and the wolf, then hits it.</summary>
        private void Strike(PlayerState player, Creature wolf)
        {
            Run(2f, () => !player.IsRecovering);
            Assert.IsTrue(Swing(player, wolf.X < player.X ? -1 : 1).Success);
        }

        [Test]
        public void TheFirstHitThrowsAWolfBackAndTheSecondDoesNot()
        {
            var wolf = Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            player.SpendEnergy(player.MaxEnergy);
            Assert.IsTrue(Swing(player, 1).Success);
            Assert.AreEqual(12, wolf.Health, "Out of reach");
            Assert.IsFalse(Swing(player, 1).Success, "No second blow right after the first");
            Run(3f, () => wolf.Mood == CreatureMood.Crouch);
            Strike(player, wolf);
            Assert.AreEqual(8, wolf.Health);
            Assert.AreEqual(CreatureMood.Rest, wolf.Mood, "The first hit stops it");
            Run(2f, () => wolf.Mood == CreatureMood.Crouch);
            Assert.AreEqual(CreatureMood.Crouch, wolf.Mood, "Then it gets ready to strike back");
            Strike(player, wolf);
            Assert.AreEqual(4, wolf.Health);
            Assert.AreEqual(CreatureMood.Crouch, wolf.Mood, "The second hit does not stop it");
            Run(1f, () => wolf.Mood == CreatureMood.Leap);
            Assert.AreEqual(CreatureMood.Leap, wolf.Mood);
            Assert.AreEqual(player.MaxHealth, player.Health);
            Run(1f, () => wolf.Mood == CreatureMood.Rest);
            Assert.AreEqual(player.MaxHealth - 1, player.Health, "Staying there costs a heart");
            Run(3f, () => wolf.Mood == CreatureMood.Crouch);
            session.Hurt(wolf, 1, player.X);
            Assert.AreEqual(CreatureMood.Rest, wolf.Mood, "After its attack the first hit stops it again");
        }

        [Test]
        public void AWolfThatWasHitFollowsUntilItHasStruckBack()
        {
            var wolf = Place(Wolf, 9f);
            var player = Stand(miner, 6f);
            Run(3f, () => wolf.Mood == CreatureMood.Crouch);
            Strike(player, wolf);
            player.MoveTo(1f, Ground, false);
            Run(1.5f, () => wolf.Mood == CreatureMood.Chase);
            Assert.AreEqual(CreatureMood.Chase, wolf.Mood);
            session.Hurt(wolf, 1, player.X);
            Assert.AreEqual(CreatureMood.Chase, wolf.Mood, "Nothing stops it now");
            Run(3f, () => wolf.Mood == CreatureMood.Leap);
            Assert.AreEqual(CreatureMood.Leap, wolf.Mood);
        }

        [Test]
        public void TwoArrowsKillAWolf()
        {
            var wolf = Place(Wolf, 12f);
            var archer = Stand(hunter, 6f, Aboard, true);
            Shoot(archer, 1);
            Run(1.5f);
            Assert.AreEqual(6, wolf.Health);
            Shoot(archer, 1);
            Run(1.5f);
            Assert.IsNull(session.FindCreature(wolf.Id));
            Assert.IsFalse(session.Execute(archer, new RunCommand(CommandKind.Swing, 0, 6f, Ground, 1f)).Success, "The Hunter has a bow");
        }

        [Test]
        public void AWolfHardlyWarnsAQuarterOfTheTime()
        {
            forest.creatures[Wolf].creature = shippedWolf;
            session = Empty();
            var player = Stand(miner, 6f);
            int quick = 0;
            for (int i = 0; i < 400; i++)
            {
                var wolf = Place(session, Wolf, 8f, 6000 + i);
                Run(3f, () => wolf.Mood == CreatureMood.Crouch);
                Run(0.5f, () => wolf.Mood == CreatureMood.Leap);
                if (wolf.Mood == CreatureMood.Leap) quick++;
                session.ApplyCreatureGone(wolf.Id);
                player.Restore(9, 9);
            }
            Assert.That(quick / 400f, Is.InRange(0.18f, 0.32f));
        }

        [Test]
        public void AnimalsAreGoneOnceTheyLeaveThePicture()
        {
            var player = Stand(miner, 6f, Aboard, true);
            var hand = Stand(hunter, 6f, Aboard, true);
            hand.IsOnTheirOwn = true;
            var behind = Place(session, Deer, 2f, 5001);
            var ahead = Place(session, Deer, 40f, 5002);
            Run(0.1f);
            Assert.IsNotNull(session.FindCreature(behind.Id), "Nobody has said what they see");
            hand.Look(-100f, 100f);
            player.Look(0f, 16f);
            Run(0.1f);
            Assert.IsNotNull(session.FindCreature(behind.Id));
            player.Look(20f, 36f);
            Run(0.1f);
            Assert.IsNull(session.FindCreature(behind.Id), "Left behind");
            Assert.IsNotNull(session.FindCreature(ahead.Id), "Not met yet");
            var friend = Stand(manager, 6f, Aboard, true);
            friend.Look(34f, 60f);
            Run(0.1f);
            player.Look(50f, 66f);
            Run(0.1f);
            Assert.IsNotNull(session.FindCreature(ahead.Id), "A friend still sees it");
            friend.Look(60f, 80f);
            Run(0.1f);
            Assert.IsNull(session.FindCreature(ahead.Id));
            Assert.AreEqual(0, session.Items.Count, "Nobody caught them");

            var runner = Place(session, Deer, 78f, 5003);
            Run(0.1f);
            session.Hurt(runner, 1, 70f);
            Run(3f);
            Assert.IsNull(session.FindCreature(runner.Id), "Ran out of the picture");
        }

        [Test]
        public void ShyAnimalsAreUsedToHiredHands()
        {
            var deer = Place(Deer, 10f);
            var hand = Stand(miner, 9f);
            hand.IsOnTheirOwn = true;
            Run(1f);
            Assert.AreNotEqual(CreatureMood.Flee, deer.Mood);
            hand.IsOnTheirOwn = false;
            Run(0.1f);
            Assert.AreEqual(CreatureMood.Flee, deer.Mood, "Somebody took over");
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
