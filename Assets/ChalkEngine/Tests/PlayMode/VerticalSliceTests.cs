using System;
using System.Collections;
using System.IO;
using System.Linq;
using ChalkEngine.Core;
using ChalkEngine.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ChalkEngine.Tests
{
    /// <summary>A scripted player goes through the opening of a run in the real scene.</summary>
    public sealed class VerticalSliceTests
    {
        private RunController run;
        private BotInput bot;
        private RenderTexture screen;
        private PlayerAgent Player => run.LocalPlayer;
        private float X => Player.transform.position.x;
        private ResourceDefinition Log => run.Session.Resources.First(r => r.name == "Log");

        private IEnumerator Begin(string className, Action<JourneyDefinition> plan = null)
        {
            yield return SceneManager.LoadSceneAsync("Run");
            run = Object.FindFirstObjectByType<RunController>();
            if (plan != null) TestJourney.Use(run, plan);
            // Play at the capture size, so that the layout under test is the one a 16:9 player sees.
            screen = new RenderTexture(1600, 900, 24);
            Camera.main.targetTexture = screen;
            yield return null;
            yield return null;
            Capture("0_class_select");
            bot = new BotInput();
            run.StartRun(run.Classes.First(c => c.displayName == className), bot);
            yield return new WaitForSeconds(1.5f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            TestJourney.CalmWolves(null);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CrewCanFuelRepairAndDepart()
        {
            yield return Begin("Lumberjack");
            Assert.IsTrue(Player.IsOnTrain, "Should spawn standing on the train");
            Capture("1_start");

            yield return Harvest("Tree");
            Assert.AreEqual(2, Player.State.Inventory.Count(Log));
            yield return Harvest("Tree");
            Assert.AreEqual(5, Player.State.Energy, "Chopping is free for the Lumberjack");
            Capture("2_after_chopping");
            yield return Harvest("Rock");
            Assert.AreEqual(4, Player.State.Energy, "Mining costs the Lumberjack energy");

            yield return Station(TrainStation.Kind.LogPile);
            Capture("3_log_pile_before");
            yield return Tap();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(4, run.Session.Storage.Count(Log));
            Capture("3_log_pile");

            // One rock holds one piece of iron, and it takes two.
            Player.State.Inventory.Add(run.Session.Balance.trainRepairCost[0].resource, 1);
            yield return Station(TrainStation.Kind.Repair);
            bot.InteractHeld = true;
            yield return new WaitForSeconds(0.75f);
            Assert.AreEqual(CharacterMotion.Hammer, View.Motion);
            Capture("3_repairing");
            yield return HoldUntil(() => run.Session.Train.Health == 2);
            yield return new WaitForSeconds(0.5f);
            Capture("3_repaired");

            yield return Station(TrainStation.Kind.Furnace);
            yield return Tap();
            yield return new WaitForSeconds(0.6f);
            yield return Tap();
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(run.Session.Train.Fuel, 20f);

            yield return Station(TrainStation.Kind.Lever);
            Capture("4_lever");
            yield return Tap();
            Vector3 onDeck = Player.transform.position - run.Train.transform.position;
            yield return new WaitForSeconds(4f);
            Assert.Greater(run.Session.Train.FrontX, 3f);
            Assert.IsTrue(run.Session.Eraser.IsActive);
            Vector3 drift = Player.transform.position - run.Train.transform.position - onDeck;
            Assert.Less(drift.magnitude, 0.15f, "Player must ride along with the train");
            Capture("4_moving");

            // Jump while moving, then go down storey by storey.
            float upper = Player.transform.position.y;
            bot.Jump = true;
            float peak = upper;
            for (float end = Time.time + 1.8f; Time.time < end; peak = Mathf.Max(peak, Player.transform.position.y)) yield return null;
            Assert.Greater(peak, upper + 1f);
            Assert.AreEqual(upper, Player.transform.position.y, 0.1f);
            bot.Down = true;
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(Player.IsOnTrain, "S goes from the cab to the lower floor");
            Assert.AreEqual(upper - 2.1f, Player.transform.position.y, 0.1f);
            bot.Down = true;
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(Player.IsOnTrain, "S again leaves the train");
            Assert.AreEqual(0.75f, Player.transform.position.y, 0.1f);
            yield return Station(TrainStation.Kind.Furnace);
            Assert.IsTrue(Player.IsOnTrain, "The floor is solid again after dropping through");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator OnePressIsEnoughForTheRightPerson([Values("Manager", "Miner")] string className)
        {
            yield return Begin(className);
            SendAnimalsAway();
            yield return LeaveTrain();
            var node = Nearest(className == "Manager" ? "Bush" : "Rock");
            float x = node.transform.position.x;
            yield return GoTo(() => x - 1f);
            yield return Face(1f);
            Assert.AreSame(node, Player.Target);
            var drops = node.State.Definition.drops;
            float pressed = Time.time;
            yield return Tap();
            yield return WaitUntil(() => node.State == null || node.State.IsDepleted, 1f);
            Debug.Log($"Emptied {className} after {Time.time - pressed}");
            yield return new WaitForSeconds(0.8f);
            yield return GoTo(() => x - 1.5f);
            yield return GoTo(() => x + 1.5f);
            foreach (var drop in drops) Assert.AreEqual(drop.amount, Player.State.Inventory.Count(drop.resource), drop.resource.displayName);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator CharactersAnimateAndTheWorldReacts()
        {
            yield return Begin("Hunter");
            yield return LeaveTrain();
            bot.Move = 1f;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(CharacterMotion.Run, View.Motion);
            Capture("9_run");
            bot.Move = 0f;
            yield return new WaitForSeconds(0.3f);
            bot.Attack = true;
            yield return WaitUntil(() => Object.FindFirstObjectByType<Arrow>() != null, 2f);
            yield return new WaitForSeconds(0.12f);
            Capture("9_shoot");

            var tree = Nearest("Tree");
            var art = tree.GetComponentInChildren<SpriteRenderer>();
            var first = art.sprite;
            yield return new WaitForSeconds(0.5f);
            Assert.AreNotSame(first, art.sprite, "Trees sway in the wind");

            var bush = Nearest("Bush");
            var bushArt = bush.GetComponentInChildren<SpriteRenderer>();
            float x = bush.transform.position.x;
            yield return GoTo(() => x - 2f);
            bot.Move = 1f;
            yield return WaitUntil(() => X > x - 0.4f, 5f);
            Assert.IsTrue(bush.State.Definition.stages[0].rustle.Contains(bushArt.sprite), "Bushes shake when somebody runs by");
            Capture("9_bush");
            bot.Move = 0f;
            yield return new WaitForSeconds(0.5f);
            Capture("9_bush_prompt");

            x = tree.transform.position.x;
            yield return GoTo(() => x - 1.2f);
            yield return Face(-1f);
            Assert.AreNotSame(tree, Player.Target, "Work needs facing");
            yield return Face(1f);
            Assert.AreSame(tree, Player.Target);
            Capture("9_tree_prompt");
            float spot = X;
            yield return Tap();
            yield return WaitUntil(() => View.Motion == CharacterMotion.Chop, 2f);
            for (int i = 0; i < 8; i++)
            {
                Capture("9_chop_" + i);
                yield return new WaitForSeconds(0.06f);
            }
            Assert.AreEqual(1, tree.State.Taken, "One tap, one log");
            Assert.AreEqual(spot, X, 0.03f, "Working never moves the player");
            yield return new WaitForSeconds(0.4f);
            yield return Tap();
            yield return WaitUntil(() => tree.State == null || tree.State.IsDepleted, 3f);
            yield return new WaitForSeconds(0.38f);
            Capture("9_timber");

            yield return new WaitForSeconds(1f);
            Player.State.Inventory.Clear();
            Player.State.Inventory.Add(bush.State.Definition.drops[0].resource, 2);
            Player.State.SpendEnergy(3);
            bot.Eat = true;
            yield return new WaitForSeconds(0.1f);
            Assert.AreEqual(CharacterMotion.Eat, View.Motion);
            for (int i = 0; i < 6; i++)
            {
                Capture("9_eat_" + i);
                yield return new WaitForSeconds(0.13f);
            }
            yield return new WaitForSeconds(0.5f);
            bot.Eat = true;
            yield return new WaitForSeconds(0.1f);
            bot.Move = -1f;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(CharacterMotion.Run, View.Motion, "Eating never holds the player back");
            bot.Move = 0f;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator DriversSeeWhatIsComing([Values("Manager", "Lumberjack", "Hunter")] string className)
        {
            yield return Begin(className);
            var view = Camera.main;
            float size = view.orthographicSize;
            yield return Station(TrainStation.Kind.Lever);
            yield return new WaitForSeconds(3f);
            Capture("10_drive_" + className);
            float ahead = view.transform.position.x - X;
            if (className == "Hunter")
            {
                Assert.Less(ahead, 2f);
                yield break;
            }
            Assert.Greater(view.orthographicSize, size + 1.5f);
            Assert.Greater(ahead, 7f);
            Assert.Less(ahead, view.orthographicSize * view.aspect - 1f, "The driver stays on screen");
            yield return LeaveTrain();
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(size, view.orthographicSize, 0.1f);

            // Whatever the engine stands in front of is out of reach.
            foreach (var node in Object.FindObjectsByType<GatherNode>(FindObjectsSortMode.None))
                if (run.Session.IsBehindEngine(node.transform.position.x)) Assert.IsFalse(node.IsAvailable);
            yield return Station(TrainStation.Kind.Furnace, false);
            Assert.IsNull(Player.Target, "No logs, no prompt");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EraserErasesPlayerThenTrain()
        {
            yield return Begin("Miner");
            run.Session.Train.AddFuel(3f);
            run.Session.Train.SetNotch(1);
            bot.Down = true;
            yield return new WaitForSeconds(1f);
            Time.timeScale = 4f;
            bot.Move = -1f;
            bool erased = false;
            Player.State.Erased += () => erased = true;
            Player.State.Inventory.Add(Log, 1);
            yield return WaitUntil(() => erased, 20f);
            bot.Move = 0f;
            Assert.IsFalse(Player.State.IsErased, "Respawns at once");
            Assert.AreEqual(0, Player.State.Inventory.Count(Log));
            yield return null;
            Capture("5_erased");
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Player.IsOnTrain, "Respawns at the train");
            Assert.IsFalse(run.Session.IsOver);
            yield return WaitUntil(() => run.Session.EraserGap < 4f, 60f);
            Capture("6_eraser_close");
            yield return WaitUntil(() => run.Session.IsOver, 30f);
            Assert.AreEqual(RunEndReason.TrainErased, run.Session.EndReason);
            yield return null;
            Capture("7_game_over");
            Camera.main.targetTexture = null;
            run.Restart();
            yield return null;
            yield return null;
            run = Object.FindFirstObjectByType<RunController>();
            Assert.IsFalse(run.Session.IsOver, "Restart gives a fresh run");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BrokenTrackBlocksUntilRepaired()
        {
            // Without a break the train would be caught at this speed, so make sure that there is one soon.
            yield return Begin("Miner", j =>
            {
                j.biomes = new[] { Object.Instantiate(j.biomes[0]) };
                j.biomes[0].brokenTrackChance = 1f;
                j.shops = new JourneyDefinition.Shop[0];
            });
            Time.timeScale = 6f;
            var train = run.Session.Train;
            train.Repair();
            train.SetNotch(1);
            yield return WaitUntil(() =>
            {
                train.AddFuel(60f);
                return train.IsBlocked;
            }, 500f);
            Time.timeScale = 1f;
            Assert.AreEqual(1, train.Health, "Driving into it costs one bar");
            // The train stands right in front of it, so what it has in store will do.
            foreach (var item in run.Session.Balance.trackRepairCost) run.Session.Storage.Add(item.resource, item.amount);
            float breakX = run.Session.NextBreak().X;
            SendAnimalsAway();
            yield return LeaveTrain();
            yield return GoTo(() => breakX + 1.4f);
            yield return Face(-1f);
            Capture("8_broken_track");
            yield return HoldUntil(() => run.Session.NextBreak()?.X != breakX);
            train.SetNotch(1);
            yield return new WaitForSeconds(2f);
            Assert.IsFalse(train.IsBlocked);
            Assert.Greater(train.FrontX, breakX);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator HunterHuntsCooksAndEats()
        {
            yield return Begin("Hunter");
            SendAnimalsAway();
            var session = run.Session;
            var meat = session.Resources.First(r => r.cooksInto != null);
            yield return LeaveTrain();
            // A deer that has not noticed anything yet, a bow's shot away.
            var deer = Bring("Deer", X + 9f);
            Bring("Rabbit", X + 14f);
            Bring("Bird", X - 7f);
            yield return Face(1f);
            yield return new WaitForSeconds(1.2f);
            Capture("11_wildlife");
            bot.Attack = true;
            yield return WaitUntil(() => Object.FindFirstObjectByType<Arrow>() != null, 2f);
            yield return WaitUntil(() => deer.Health == 0, 2f);
            Capture("11_deer_hit");
            yield return null;
            yield return null;
            Assert.IsNull(Object.FindFirstObjectByType<Arrow>(), "The arrow stays in the deer");
            yield return new WaitForSeconds(1.2f);
            Capture("11_meat");
            float lies = session.Items.First().X;
            yield return GoTo(() => lies - 1.5f);
            yield return GoTo(() => lies + 1.5f);
            Assert.AreEqual(2, Player.State.Inventory.Count(meat));

            session.Train.AddFuel(20f);
            Player.State.SpendEnergy(4);
            yield return Station(TrainStation.Kind.Furnace);
            Capture("11_cook");
            bot.Secondary = true;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, Player.State.Inventory.Count(meat));
            Assert.AreEqual(1, Player.State.Inventory.Count(meat.cooksInto));
            Capture("11_cooked");
            bot.SlotPressed = Enumerable.Range(0, 6).First(i => Player.State.Inventory[i].Resource == meat.cooksInto);
            yield return null;
            bot.SlotPressed = -1;
            bot.Eat = true;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1 + meat.cooksInto.energyRestored, Player.State.Energy);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WolfFightsAndIsFoughtOff([Values("Miner", "Manager")] string className)
        {
            yield return Begin(className);
            TestJourney.CalmWolves(run);
            SendAnimalsAway();
            string said = "";
            run.Message += message => said += message;
            yield return LeaveTrain();
            yield return GoTo(() => run.Session.Train.FrontX + 4f);
            yield return Face(1f);
            var wolf = Bring("Wolf", X + 7f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Chase, 2f);
            yield return new WaitForSeconds(0.2f);
            Capture("12_wolf_chase_" + className);
            StringAssert.Contains("wolf", said);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch, 3f);
            yield return new WaitForSeconds(0.35f);
            Capture("12_wolf_crouch_" + className);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Leap, 2f);
            yield return new WaitForSeconds(0.12f);
            Capture("12_wolf_leap_" + className);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Rest, 2f);
            Assert.AreEqual(4, Player.State.Health, "Bitten once");

            // A bite never holds the player.
            float spot = X;
            bot.Move = -1f;
            yield return new WaitForSeconds(0.25f);
            Assert.Less(X, spot - 0.5f);
            bot.Move = 0f;

            // The first hit stops it, the second does not, and jumping over its answer leaves time for the last.
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch, 4f);
            yield return Face(Mathf.Sign(wolf.X - X));
            bot.Attack = true;
            yield return WaitUntil(() => wolf.Health == 8, 1.5f);
            Assert.AreEqual(CreatureMood.Rest, wolf.Mood);
            Capture("12_wolf_struck_" + className);
            yield return WaitUntil(() => !Player.State.IsRecovering, 2f);
            yield return null;
            bot.Attack = true;
            yield return WaitUntil(() => wolf.Health == 4, 1.5f);
            Assert.AreEqual(CreatureMood.Crouch, wolf.Mood, "In time, but it is not impressed");
            bot.Jump = true;
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Rest, 2f);
            Assert.AreEqual(4, Player.State.Health, "Jumped over it");
            yield return WaitUntil(() => Player.IsGrounded && !Player.State.IsRecovering, 2f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch, 4f);
            yield return Face(Mathf.Sign(wolf.X - X));
            bot.Attack = true;
            yield return WaitUntil(() => wolf.Health == 0, 1.5f);
            yield return null;
            Assert.IsNull(run.Session.FindCreature(wolf.Id));
            Assert.AreEqual(4, Player.State.Health);

            // Hammering the button does not make anybody faster.
            yield return new WaitForSeconds(1.1f);
            int blows = 0;
            bool recovering = false;
            for (float end = Time.time + 2.9f; Time.time < end;)
            {
                bot.Attack = true;
                yield return null;
                if (Player.State.IsRecovering && !recovering) blows++;
                recovering = Player.State.IsRecovering;
            }
            bot.Attack = false;
            Assert.AreEqual(3, blows, "One blow a second");
            yield return new WaitForSeconds(1f);

            // Jumping clears a leap.
            yield return Face(1f);
            wolf = Bring("Wolf", X + 5f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch, 3f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch && wolf.Age > 0.4f, 3f);
            bot.Jump = true;
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Rest, 2f);
            Capture("12_wolf_jumped_" + className);
            Assert.AreEqual(4, Player.State.Health, "Jumped over it");
        }

        /// <summary>Jumps on the spot and says how high it went.</summary>
        private IEnumerator Leap(float hold, Action<float> report)
        {
            float floor = Player.transform.position.y, top = floor;
            bot.JumpHeld = true;
            bot.Jump = true;
            float start = Time.time;
            yield return WaitUntil(() => !Player.IsGrounded, 1f);
            while (!Player.IsGrounded)
            {
                if (Time.time > start + hold) bot.JumpHeld = false;
                top = Mathf.Max(top, Player.transform.position.y);
                yield return null;
            }
            bot.JumpHeld = true;
            report(top - floor);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator MovementJumpsAsHighAsTheKeyIsHeldAndSkidsAround()
        {
            yield return Begin("Manager");
            SendAnimalsAway();
            Capture("20_cane");
            yield return LeaveTrain();
            float low = 0f, middle = 0f, high = 0f;
            yield return Leap(0.02f, h => low = h);
            yield return new WaitForSeconds(0.3f);
            yield return Leap(0.2f, h => middle = h);
            yield return new WaitForSeconds(0.3f);
            yield return Leap(5f, h => high = h);
            Assert.AreEqual(8.8f * 8.8f / (2f * 9.81f * 1.5f), high, 0.15f, "The full jump is what it was");
            Assert.That(low, Is.InRange(0.4f, high * 0.5f));
            Assert.That(middle, Is.InRange(low + 0.2f, high - 0.1f));

            // At full speed the feet slide first, still facing forward.
            bot.Move = 1f;
            yield return new WaitForSeconds(0.6f);
            float from = X;
            bot.Move = -1f;
            yield return WaitUntil(() => Player.IsSkidding, 0.2f);
            yield return new WaitForSeconds(0.1f);
            Capture("20_skid");
            Assert.IsTrue(Player.IsSkidding);
            Assert.AreEqual(CharacterMotion.Skid, View.Motion);
            Assert.Greater(X, from + 0.2f);
            yield return WaitUntil(() => !Player.IsSkidding, 0.5f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(CharacterMotion.Run, View.Motion);
            bot.Move = 0f;
            yield return new WaitForSeconds(0.3f);
            // From a stop there is nothing to slide.
            bot.Move = 1f;
            yield return new WaitForSeconds(0.05f);
            Assert.IsFalse(Player.IsSkidding);
            bot.Move = 0f;
            yield return null;

            // Slots can be clicked.
            foreach (var slot in Object.FindObjectsByType<SlotButton>(FindObjectsSortMode.None))
            {
                var click = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                UnityEngine.EventSystems.ExecuteEvents.Execute(slot.gameObject, click, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                Assert.AreEqual("Slot " + (Player.SelectedSlot + 1), slot.name);
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator NewHeldKeysGoOnWithTheWork()
        {
            yield return Begin("Hunter");
            SendAnimalsAway();
            yield return LeaveTrain();
            var tree = Nearest("Tree");
            float x = tree.transform.position.x;
            yield return GoTo(() => x - 1.2f);
            yield return Face(1f);
            Assert.AreSame(tree, Player.Target);
            var state = tree.State;
            int energy = Player.State.Energy;
            bot.InteractHeld = true;
            yield return Tap();
            float first = Time.time;
            yield return WaitUntil(() => state.Taken == 1, 2f);
            yield return WaitUntil(() => state.Taken == 2, 2f);
            Assert.Greater(Time.time - first, run.Session.Balance.workDelay * 0.9f, "Not without the delay");
            bot.InteractHeld = false;
            Assert.AreEqual(energy - 1, Player.State.Energy, "One tree, one bar");

            // Fighting too.
            yield return new WaitForSeconds(1.2f);
            Player.State.Inventory.Clear();
            int shots = 0;
            bool recovering = false;
            string when = "";
            float began = Time.time;
            bot.AttackHeld = true;
            bot.Attack = true;
            for (float end = Time.time + 2.9f; Time.time < end;)
            {
                yield return null;
                if (Player.State.IsRecovering && !recovering)
                {
                    shots++;
                    when += $"{Time.time - began:0.00} ";
                }
                recovering = Player.State.IsRecovering;
            }
            bot.AttackHeld = false;
            Assert.AreEqual(3, shots, when);
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(Player.State.IsRecovering, "Stops with the key");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator NewHunterShootsWhereTheCursorIs()
        {
            yield return Begin("Hunter", _ => TestJourney.KeepEraserAway(run));
            SendAnimalsAway();
            yield return LeaveTrain();
            // Clear of the train, which is in the way of nothing but the view.
            Player.PlaceAt(new Vector2(run.Session.Train.FrontX + 5f, 0.8f));
            foreach (var (spot, side) in new[] { (new Vector2(6f, 4f), 1f), (new Vector2(-5f, 2f), -1f), (new Vector2(3f, 0.1f), 1f), (new Vector2(-1f, 6f), -1f) })
            {
                yield return Face(-side);
                Assert.AreEqual(-side, Player.Facing);
                SendAnimalsAway();
                // Something nearby must not draw the arrow away from the cursor.
                var bow = Player.Position + new Vector2(0f, 0.32f);
                bot.Cursor = bow + spot;
                bot.Attack = true;
                yield return WaitUntil(() => Object.FindFirstObjectByType<Arrow>() != null, 2f);
                Assert.AreEqual(side, Player.Facing, "Turns to the cursor");
                var body = Object.FindFirstObjectByType<Arrow>().GetComponent<Rigidbody2D>();
                Assert.AreEqual(0f, Vector2.Angle(spot, body.linearVelocity), 3f);
                float rise = body.linearVelocity.y;
                yield return new WaitForSeconds(0.2f);
                if (body != null && body.simulated && spot.y > 1f) Assert.Less(body.linearVelocity.y, rise - 0.8f, "And falls in a curve");
                Capture($"28_aim_{spot.x:0}_{spot.y:0}");
                yield return WaitUntil(() => Object.FindFirstObjectByType<Arrow>() == null, 8f);
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator NewFireIsInReachFurtherToTheRight()
        {
            yield return Begin("Manager");
            SendAnimalsAway();
            Player.State.Inventory.Add(Log, 3);
            foreach (float place in new[] { 2.3f, 3.1f, 3.8f })
            {
                float fuel = run.Session.Train.Fuel;
                Player.PlaceAt(new Vector2(run.Session.Train.EngineRearX + place, 1.75f));
                yield return new WaitForSeconds(0.4f);
                Capture($"29_fire_{place:0.0}");
                Assert.AreSame(run.Train.Station(TrainStation.Kind.Furnace), Player.Target);
                yield return Tap();
                yield return WaitUntil(() => run.Session.Train.Fuel > fuel, 3f);
                yield return new WaitForSeconds(1f);
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator NewHunterWalksUpToABirdAndWolvesComeAboard()
        {
            yield return Begin("Manager");
            SendAnimalsAway();
            TestJourney.CalmWolves(run);
            var session = run.Session;
            var hunter = Hire("Hunter");
            session.Train.Repair();
            yield return new WaitForSeconds(1f);
            // Out for berries or not, a bird comes first. As far in front of the train as in the screenshot, and further.
            var bird = Bring("Bird", session.Train.FrontX + 9f);
            float left = Time.time;
            yield return WaitUntil(() => bird.Health == 0 || session.FindCreature(bird.Id) == null, 14f);
            Debug.Log($"Bird gone after {Time.time - left}, {hunter.State.Inventory.Count(session.Resources.First(r => r.name == "Meat"))} meat");
            Assert.AreEqual(0, bird.Health, "Shot, not scared away");

            // The Manager stands in the engine when a wolf comes. The Hunter is out of the way.
            session.RemovePlayer(hunter.State, 0f, 0f);
            hunter.gameObject.SetActive(false);
            Player.PlaceAt(new Vector2(session.Train.EngineRearX + 3f, 1.9f));
            yield return new WaitForSeconds(0.5f);
            var wolf = Bring("Wolf", X + 8f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Leap, 6f);
            yield return new WaitForSeconds(0.15f);
            Capture("22_wolf_jumps_aboard");
            yield return WaitUntil(() => wolf.Deck == 1, 2f);
            yield return WaitUntil(() => wolf.Mood == CreatureMood.Crouch, 4f);
            Capture("22_wolf_aboard");
            yield return WaitUntil(() => Player.State.Health < Player.State.MaxHealth, 5f);
            // It can be fought there.
            yield return new WaitForSeconds(0.3f);
            for (float end = Time.time + 20f; wolf.Health > 0;)
            {
                Assert.Less(Time.time, end, $"Wolf at {wolf.X - X:0.0} {wolf.Y:0.0} {wolf.Mood}");
                if ((wolf.X - X) * Player.Facing < 0f) yield return Face(Mathf.Sign(wolf.X - X));
                bot.Attack = true;
                yield return null;
            }
            bot.Attack = false;
            Assert.Greater(Player.State.Inventory.Count(session.Resources.First(r => r.name == "Meat")), 0);
        }

        /// <summary>Hires somebody without going to a station.</summary>
        private PlayerAgent Hire(string className)
        {
            var hire = typeof(RunController).GetMethod("OnHandHired", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var nowhere = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(StationPlan));
            hire.Invoke(run, new[] { run.Session.AddPlayer(run.Classes.First(c => c.displayName == className)), nowhere });
            var hand = run.Agents.Last();
            hand.PlaceAt(new Vector2(run.Session.Train.EngineRearX + 1.5f, 1.9f));
            return hand;
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator HandsStickToTheirTrade()
        {
            // All seven carts reach back to where the eraser usually starts. No weak bridges: this test keeps pushing the lever.
            yield return Begin("Manager", j =>
            {
                TestJourney.KeepEraserAway(run);
                j.places = new PlaceDefinition[0];
            });
            SendAnimalsAway();
            var session = run.Session;
            for (int i = 0; i < session.CartKinds.Count; i++) session.ApplyCart(i);
            CartDefinition Cart(string name) => session.CartKinds.First(c => c.name == name);
            ResourceDefinition Of(string name) => session.Resources.First(r => r.name == name);
            var log = Of("Log");
            var hands = new[] { "Lumberjack", "Miner", "Hunter" }.Select(Hire).ToArray();
            var chopper = hands[0].State;
            session.StockOf(Cart("WorkshopCart")).Add(log, 2);
            session.StockOf(Cart("ForgeCart")).Add(Of("Iron"), 2);
            session.StockOf(Cart("KitchenCart")).Add(Of("Meat"), 1);
            session.StockOf(Cart("KitchenCart")).Add(Of("Berry"), 1);
            // Nothing to mend, or the Miner would spend the steel on it.
            while (session.Train.Repair()) { }
            session.Storage.Add(log, 3);
            var wood = session.StockOf(Cart("LogCart"));
            var minerals = session.StockOf(Cart("MineralCart"));
            var food = session.StockOf(Cart("FoodCart"));
            var workshop = session.StockOf(Cart("WorkshopCart"));
            Time.timeScale = 3f;
            yield return WaitUntil(() => workshop.Count(Of("Plank")) == 4 && minerals.Count(Of("Steel")) == 1 && food.Count(Of("Stew")) == 1, 60f);
            // The Lumberjack lights the fire next.
            yield return WaitUntil(() => session.Train.Fuel > 0f, 30f);
            Capture("21_hands");
            // Then they go out, each to their own. Logs go into the cart once the pile in the engine is full.
            Assert.AreEqual(0, wood.Count(log), "The pile comes first");
            session.Train.AddFuel(60f);
            session.Storage.Add(log, 10);
            chopper.Inventory.Add(log, 3);
            yield return WaitUntil(() => wood.Count(log) > 0 && minerals.Count(Of("Stone")) > 0, 90f);
            Assert.AreEqual(0, hands[1].State.Inventory.Count(log));
            Assert.AreEqual(0, chopper.Inventory.Count(Of("Stone")));

            // The Manager on their own stops the train in time.
            bot.Switch = true;
            yield return new WaitForSeconds(0.5f);
            Assert.AreNotEqual("Manager", Player.State.Class.displayName);
            while (session.Train.Repair()) { }
            Player.PlaceAt(new Vector2(session.Train.EngineRearX + 1.5f, 1.9f));
            float deadline = Time.time + 400f;
            while (session.NextBreak() is not { } gap || gap.X - session.Train.FrontX > 9f || session.Train.Speed > 0f)
            {
                Assert.Less(Time.time, deadline, "Never met broken track");
                Assert.IsFalse(session.IsOver);
                session.Train.AddFuel(60f);
                // Or the Miner has mended it long before the train is there.
                hands[1].State.Inventory.Clear();
                minerals.Remove(Of("Stone"), minerals.Count(Of("Stone")));
                if (session.NextBreak() is { } far && far.X - session.Train.FrontX > 30f || session.NextBreak() == null) session.Train.SetNotch(2);
                yield return null;
            }
            Assert.AreEqual(session.Train.MaxHealth, session.Train.Health, "Nothing was hit");
            Assert.AreEqual(0, session.Train.Notch);
        }

        /// <summary>Broken track in every segment that can have it, and nothing else in the way.</summary>
        private static void BreakEverything(JourneyDefinition journey)
        {
            PlantBushes(journey);
            // Never two in a row, so a chance of 1 would give a single one.
            journey.biomes[0].brokenTrackChance = 0.5f;
            journey.shops = new JourneyDefinition.Shop[0];
        }

        /// <summary>At the start there is always a bush within reach of the crew.</summary>
        private static void PlantBushes(JourneyDefinition journey)
        {
            journey.biomes = new[] { Object.Instantiate(journey.biomes[0]) };
            var nodes = journey.biomes[0].nodes;
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].startingCount = nodes[i].node.name == "Bush" ? 4 : Mathf.Min(nodes[i].startingCount, 2);
        }

        private void MendNextBreak()
        {
            Player.State.Restore(9, 9);
            foreach (var item in run.Session.Balance.trackRepairCost) Player.State.Inventory.Add(item.resource, item.amount);
            Assert.IsTrue(run.Session.TryRepairTrack(Player.State, run.Session.NextBreak()).Success);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewMarkersPointAtBrokenTrackAndTheTextComesOnce()
        {
            yield return Begin("Hunter", BreakEverything);
            var session = run.Session;
            var train = session.Train;
            UnityEngine.UI.Text Banner() => GameObject.Find("Banner").GetComponent<UnityEngine.UI.Text>();
            GameObject Marker(int i) => GameObject.Find("Broken Track Marker " + i);
            for (int round = 0; round < 2; round++)
            {
                Assert.IsNull(Marker(1), "Nothing broken in sight");
                Time.timeScale = 4f;
                train.SetNotch(2);
                yield return WaitUntil(() =>
                {
                    train.AddFuel(60f);
                    return session.NextBreak() is { } gap && gap.X < session.FrontierX - 1f;
                }, 200f);
                train.SetNotch(0);
                yield return WaitUntil(() => train.Speed == 0f, 5f);
                Time.timeScale = 1f;
                yield return new WaitForSeconds(0.5f);
                Assert.IsNotNull(Marker(1));
                float away = session.NextBreak().X - train.FrontX;
                Assert.AreEqual($"{Mathf.CeilToInt(away)} m", Marker(1).GetComponentInChildren<UnityEngine.UI.Text>().text);
                var place = (RectTransform)Marker(1).transform;
                Assert.Greater(place.anchoredPosition.x, ((RectTransform)place.parent).rect.width * 0.8f, "At the right edge");
                if (round == 0) StringAssert.StartsWith("BROKEN TRACK in", Banner().text);
                else Assert.AreEqual("", Banner().text, "Said once a run");
                Capture("23_marker_" + round);
                // Close enough to be seen.
                train.SetNotch(1);
                yield return WaitUntil(() => session.NextBreak().X - train.FrontX < 3f, 30f);
                train.SetNotch(0);
                yield return new WaitForSeconds(1.5f);
                Capture("23_marker_near_" + round);
                MendNextBreak();
                yield return null;
                yield return null;
            }
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewCrewGetsOutWhateverStoppedTheTrain()
        {
            yield return Begin("Hunter", j =>
            {
                TestJourney.KeepEraserAway(run);
                BreakEverything(j);
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            var miner = Hire("Miner");
            while (train.Repair()) { }
            session.Execute(Player.State, new RunCommand(CommandKind.Shift, 1));
            // Out of fuel, with the lever still all the way forward.
            train.AddFuel(3f);
            train.SetNotch(2);
            yield return WaitUntil(() => train.Speed > 1f, 8f);
            yield return WaitUntil(() => train.Fuel <= 0f && train.Speed == 0f, 10f);
            Assert.AreEqual(2, train.Notch);
            yield return WaitUntil(() => !miner.IsOnTrain, 5f);

            // Held by broken track. The stone in the store can stay there, but the Miner has to pick up the iron from the floor.
            Time.timeScale = 4f;
            train.SetNotch(2);
            yield return WaitUntil(() =>
            {
                train.AddFuel(60f);
                return train.IsBlocked;
            }, 200f);
            Time.timeScale = 2f;
            var cost = session.Balance.trackRepairCost;
            miner.State.Inventory.Clear();
            // Hurt and with nothing to eat, it still does its job.
            miner.State.Restore(9, 9);
            miner.State.TakeDamage(miner.State.MaxHealth - 2, session.Balance);
            foreach (var node in session.Nodes.ToArray()) session.ApplyTaken(node.Id, 99);
            foreach (var item in session.Items.ToArray()) session.RemoveItem(item);
            session.Storage.Add(cost[1].resource, cost[1].amount);
            Player.PlaceAt(new Vector2(train.EngineRearX + 3f, 3.9f));
            yield return new WaitForSeconds(1.2f);
            Player.State.Inventory.Clear();
            Player.State.Inventory.Add(cost[0].resource, cost[0].amount);
            session.Execute(Player.State, new RunCommand(CommandKind.Drop, 0, train.EngineRearX + 4.6f, 3.9f));
            Assert.IsTrue(session.Items.Single().Aboard);
            var gap = session.NextBreak();
            yield return WaitUntil(() =>
            {
                // With a wolf aboard, all the Miner does is keep out of its way.
                SendAnimalsAway();
                return gap.IsRepaired;
            }, 40f);
            Assert.IsFalse(miner.IsOnTrain);
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewCrewRunsAheadOfASlowTrain()
        {
            yield return Begin("Hunter", j =>
            {
                TestJourney.KeepEraserAway(run);
                j.biomes = new[] { Object.Instantiate(j.biomes[0]) };
                j.biomes[0].brokenTrackChance = 0f;
                j.shops = new JourneyDefinition.Shop[0];
            });
            var session = run.Session;
            var train = session.Train;
            var crew = new[] { Hire("Miner"), Hire("Lumberjack") };
            while (train.Repair()) { }
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            // Nothing of the first stretch, so that everything there is comes up in front of the train.
            foreach (var node in session.Nodes.ToArray())
                if (node.X < 12f) session.ApplyTaken(node.Id, 99);
            var taken = session.Nodes.ToDictionary(n => n.Id, n => n.Taken);
            int ahead = 0, behind = 0, blows = 0;
            void Watch()
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                foreach (var node in session.Nodes)
                {
                    int before = taken.TryGetValue(node.Id, out int known) ? known : 0;
                    if (node.Taken > before)
                    {
                        blows++;
                        if (node.X > train.FrontX) ahead++;
                        if (node.X < train.EngineRearX) behind++;
                    }
                    taken[node.Id] = node.Taken;
                }
            }
            train.AddFuel(60f);
            train.SetNotch(1);
            Time.timeScale = 2f;
            bool shot = false;
            for (float end = Time.time + 45f; Time.time < end;)
            {
                Watch();
                if (!shot && ahead > 1 && crew.Any(hand => !hand.IsOnTrain))
                {
                    shot = true;
                    Capture("26_crew_ahead");
                }
                yield return null;
            }
            Debug.Log($"{blows} blows, {ahead} ahead, {behind} behind, {train.FrontX} m");
            Assert.Greater(ahead, 5);
            Assert.AreEqual(blows, ahead, "Only what is still to the right of the train");

            // Everybody stays aboard at full speed, as long as the train is not short of anything.
            foreach (var resource in session.Resources.Where(r => r.IsFuel || session.Balance.trackRepairCost.Any(c => c.resource == r))) session.Storage.Add(resource, 10);
            train.SetNotch(2);
            yield return WaitUntil(() =>
            {
                Watch();
                return crew.All(hand => hand.IsOnTrain);
            }, 30f);
            blows = 0;
            for (float end = Time.time + 8f; Time.time < end;)
            {
                Watch();
                yield return null;
            }
            Assert.AreEqual(0, blows);
            Assert.IsTrue(crew.All(hand => hand.IsOnTrain));

            // And on both sides once it stands, somewhere with something left to cut.
            yield return WaitUntil(() =>
            {
                Watch();
                return session.Nodes.Any(n => !n.IsDepleted && n.Definition.displayName == "Tree" && n.X < train.EngineRearX - 4f && n.X > train.EngineRearX - 7f);
            }, 200f);
            session.Storage.Remove(Log, 10);
            train.SetNotch(0);
            behind = 0;
            yield return WaitUntil(() =>
            {
                Watch();
                return behind > 0;
            }, 60f);
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewCrewManagerDrivesOn()
        {
            yield return Begin("Hunter", BreakEverything);
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            var manager = Hire("Manager");
            while (train.Repair()) { }
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            train.AddFuel(60f);
            train.SetNotch(1);
            Time.timeScale = 3f;
            yield return WaitUntil(() => train.FrontX > 2f, 10f);
            // Stopped on purpose: time to forage, until the eraser comes close.
            // But not for long: the train has to get on.
            train.SetNotch(0);
            float stopped = Time.time;
            yield return WaitUntil(() => !manager.IsOnTrain, 6f);
            yield return WaitUntil(() => train.Notch > 0, 40f);
            Assert.Greater(Time.time - stopped, 12f);
            Assert.AreEqual(1, train.Notch, "As fast as before");
            Assert.Greater(session.EraserGap, session.Balance.eraserWarningGap);
            // The eraser is a reason to hurry.
            train.SetNotch(0);
            yield return new WaitForSeconds(1f);
            typeof(EraserState).GetProperty("X").SetValue(session.Eraser, train.RearX - session.Balance.eraserWarningGap + 1f);
            yield return WaitUntil(() => train.Notch == train.MaxNotch, 12f);
            Assert.IsTrue(manager.IsOnTrain);
            yield return WaitUntil(() => train.Notch == 1, 60f);
            Assert.Greater(session.EraserGap, session.Balance.eraserWarningGap);

            yield return new WaitForSeconds(1f);

            // Slows down for broken track, stops short of it, waits, and goes on once it is mended.
            train.SetNotch(2);
            yield return WaitUntil(() =>
            {
                train.AddFuel(60f);
                return train.Notch == 1;
            }, 200f);
            Assert.Greater(session.NextBreak().X - train.FrontX, 15f, "In time to run ahead and mend it");
            float deadline = Time.time + 200f;
            Creature wolf = null;
            while (train.Notch > 0 || train.Speed > 0f)
            {
                Assert.Less(Time.time, deadline);
                // Not even a wolf at their heels keeps them from it.
                if (wolf == null && session.NextBreak() is { } next && next.X - train.FrontX < 9f)
                {
                    SendAnimalsAway();
                    wolf = Bring("Wolf", manager.Position.x + 1.5f, 0.92f);
                }
                train.AddFuel(60f);
                yield return null;
            }
            Assert.IsNotNull(wolf);
            SendAnimalsAway();
            Assert.AreEqual(train.MaxHealth, train.Health, "Nothing was hit");
            Assert.Less(session.NextBreak().X - train.FrontX, 9f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0, train.Notch);
            // Nobody is waited for.
            Player.PlaceAt(new Vector2(train.EngineRearX - 2f, 0.8f));
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Player.IsOnTrain);
            MendNextBreak();
            yield return WaitUntil(() => train.Notch > 0 && train.Speed > 1f, 20f);
            Assert.AreEqual(2, train.Notch, "As fast as before");
            Assert.IsFalse(Player.IsOnTrain);
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewCrewMinerMendsAheadOfTheTrain()
        {
            JourneyDefinition journey = null;
            yield return Begin("Hunter", j =>
            {
                TestJourney.KeepEraserAway(run);
                BreakEverything(j);
                journey = j;
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            var miner = Hire("Miner");
            Hire("Manager");
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            train.Repair();
            foreach (var item in session.Balance.trackRepairCost) session.Storage.Add(item.resource, item.amount);
            // Only the track is in need of what there is, for now.
            Time.timeScale = 3f;
            train.AddFuel(60f);
            train.SetNotch(2);
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                return session.NextBreak() != null;
            }, 200f);
            foreach (var item in session.Balance.trackRepairCost)
                session.Storage.Add(item.resource, Mathf.Max(0, item.amount - session.Available(miner.State, item.resource)));
            while (train.Repair()) { }
            var gap = session.NextBreak();
            bool blocked = false;
            float distance = 0f;
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                blocked |= train.IsBlocked || train.Speed == 0f;
                distance = gap.X - train.FrontX;
                return gap.IsRepaired;
            }, 60f);
            Debug.Log($"Mended {distance} m ahead, train at notch {train.Notch}, stood: {blocked}");
            Assert.IsFalse(blocked, "The train never had to stop");
            Assert.Greater(distance, 2f);
            yield return WaitUntil(() => train.Notch == 2, 5f);

            // Now the train itself, on the way. What it takes comes out of the ground.
            foreach (var stock in Enumerable.Range(0, session.StockCount).Select(session.StockAt))
                foreach (var resource in session.Resources) stock.Remove(resource, stock.Count(resource));
            miner.State.Inventory.Clear();
            train.TakeDamage(2);
            int health = train.Health;
            journey.biomes[0].brokenTrackChance = 0f;
            yield return new WaitForSeconds(1f);
            train.SetNotch(1);
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                return train.Health > health;
            }, 150f);
            Debug.Log($"Train mended at speed {train.Speed}");
            Assert.Greater(train.Speed, 1f, "On the way");

            // At full speed there is no getting in front of it, so the Manager slows down as soon as there is something to mend it with.
            // Broken track that was already laid out would slow it down as well.
            while (session.NextBreak() != null) MendNextBreak();
            while (train.Repair()) { }
            yield return new WaitForSeconds(2f);
            train.SetNotch(2);
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(2, train.Notch, $"Break at {session.NextBreak()?.X}, train at {train.FrontX}, health {train.Health}");
            session.Storage.Add(session.Balance.trainRepairCost[0].resource, session.Balance.trainRepairCost[0].amount);
            train.TakeDamage(1);
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                return train.Health == train.MaxHealth;
            }, 40f);
            yield return WaitUntil(() => train.Notch == 2, 5f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewCrewLumberjackKeepsTheFireGoing()
        {
            yield return Begin("Manager", _ => TestJourney.KeepEraserAway(run));
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            var log = session.Resources.First(r => r.name == "Log");
            var workshop = session.CartKinds.First(c => c.name == "WorkshopCart");
            session.ApplyCart(session.CartKinds.ToList().IndexOf(workshop));
            session.StockOf(workshop).Add(log, 2);
            var jack = Hire("Lumberjack");
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            Time.timeScale = 3f;
            // A cold engine takes even the logs that were going to be planks.
            yield return WaitUntil(() => train.Fuel > 0f, 20f);
            int Logs() => jack.State.Inventory.Count(log) + session.Storage.Count(log) + session.Items.Where(i => i.Aboard && i.Resource == log).Sum(i => i.Amount);
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                return train.FuelFraction > 0.7f && Logs() >= 3;
            }, 80f);
        }

        /// <summary>Nobody at the keyboard. The crew has to manage on the ordinary road, with and without a Manager among them.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator SoakCrewKeepsTheTrainGoing([Values("Hunter", "Manager")] string className)
        {
            yield return Begin(className);
            var session = run.Session;
            var train = session.Train;
            var log = Log;
            foreach (string name in new[] { "Manager", "Miner", "Lumberjack", "Hunter" })
                if (name != className) Hire(name);
            Player.PlaceAt(new Vector2(train.EngineRearX + 4f, 1.9f));
            bool drives = className == "Manager";
            var trace = new System.Text.StringBuilder();
            Time.timeScale = 4f;
            float next = 0f, fought = 0f, stood = 0f, cold = 0f, start = Time.time;
            int most = 0;
            while (Time.time - start < 300f && !session.IsOver)
            {
                Player.State.Restore(9, 9);
                // Whoever plays does fight.
                if (Time.time > fought + 8f)
                {
                    fought = Time.time;
                    foreach (var wolf in session.Creatures.Where(c => c.Deck > 0 || c.Definition.IsHostile && Mathf.Abs(c.X - Player.Position.x) < 6f).ToArray()) session.ApplyCreatureGone(wolf.Id);
                }
                // Somebody at the lever who goes as fast as the wood allows.
                if (drives && train.Fuel > 0f && !train.IsBlocked && Time.time - start > 25f)
                    train.SetNotch(train.FuelFraction > 0.6f && session.Storage.Count(log) > 2 ? 2 : train.FuelFraction < 0.4f || train.Notch == 0 ? 1 : train.Notch);
                if (train.Speed < 0.1f) stood += Time.deltaTime;
                if (train.Fuel <= 0f) cold += Time.deltaTime;
                most = Mathf.Max(most, session.Storage.Count(log));
                if (Time.time > next)
                {
                    next = Time.time + 1f;
                    string gap = session.NextBreak() is { } b ? $"{b.X - train.FrontX:0}" : "-";
                    trace.AppendLine($"{Time.time - start:000} x{train.FrontX:0} v{train.Speed:0.0} n{train.Notch} hp{train.Health} fuel{train.Fuel:0} pile{session.Storage.Count(log)} gap{gap} er{session.EraserGap:0} crash{train.Crashes} | "
                        + string.Join(" | ", run.Agents.Where(a => a != Player).Select(a => $"{a.State.Class.displayName.Substring(0, 2)} {a.Position.x - train.FrontX:0.0},{a.Position.y:0.0}{(a.IsOnTrain ? "T" : "g")} mv{a.WalkVelocity:0} {(a.Target != null ? a.Target.Title : "-")}{(a.HoldProgress > 0 ? "*" : "")} ["
                            + string.Join(" ", Enumerable.Range(0, 6).Where(i => !a.State.Inventory[i].IsEmpty).Select(i => a.State.Inventory[i].Resource.displayName.Substring(0, 3) + a.State.Inventory[i].Amount)) + $"] h{a.State.Health}e{a.State.Energy}"))
                        + " | near " + string.Join(",", session.Creatures.Where(c => Mathf.Abs(c.X - train.FrontX) < 20).Select(c => c.Definition.displayName.Substring(0, 2) + (c.X - train.FrontX).ToString("0")))
                        + " | nodes " + string.Join(",", session.Nodes.Where(n => !n.IsDepleted && n.X > train.FrontX && n.X < session.FrontierX).Select(n => n.Definition.displayName.Substring(0, 2) + (n.X - train.FrontX).ToString("0")))
                        + " | deck " + string.Join(",", session.Items.Where(i => i.Aboard).Select(i => i.Resource.displayName.Substring(0, 3) + i.Amount)));
                }
                yield return null;
            }
            string folder = Environment.GetEnvironmentVariable("CHALK_CAPTURE_DIR");
            string result = $"{className}: {train.FrontX:0} m in {Time.time - start:0} s, stood {stood:0} s, cold {cold:0} s, {train.Crashes} crashes, health {train.Health}, pile at most {most}, over {session.IsOver} {session.EndCause}";
            Debug.Log("SOAK " + result);
            if (!string.IsNullOrEmpty(folder)) File.WriteAllText(Path.Combine(folder, $"soak_{className}_{Guid.NewGuid().ToString("N").Substring(0, 4)}.txt"), result + "\n" + trace);
            Assert.IsFalse(session.IsOver, result);
            // Going fast burns whatever is above 2.
            Assert.GreaterOrEqual(most, drives ? 3 : 5, result);
            Assert.Less(cold, 45f, result);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewModesAreChosenBeforeTheRun()
        {
            yield return SceneManager.LoadSceneAsync("Run");
            run = Object.FindFirstObjectByType<RunController>();
            screen = new RenderTexture(1600, 900, 24);
            Camera.main.targetTexture = screen;
            yield return null;
            yield return null;
            Assert.AreEqual("Standard", run.Modes[run.Mode].displayName);
            Capture("27_modes_standard");
            foreach (string name in new[] { "Chaos", "Chill" })
            {
                var old = run.Session;
                GameObject.Find("Mode " + name).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;
                yield return null;
                Assert.AreEqual(name, run.Modes[run.Mode].displayName);
                Assert.AreSame(run.Modes[run.Mode], run.Session.Mode);
                Assert.AreNotSame(old, run.Session);
                Capture("27_modes_" + name);
            }

            bot = new BotInput();
            run.StartRun(run.Classes.First(c => c.displayName == "Manager"), bot);
            yield return new WaitForSeconds(1f);
            SendAnimalsAway();
            Assert.IsNull(GameObject.Find("Eraser Block"));
            var session = run.Session;
            session.Train.Repair();
            session.Train.AddFuel(60f);
            Player.PlaceAt(new Vector2(session.Train.RearX - 5f, 0.8f));
            session.Train.SetNotch(2);
            Time.timeScale = 4f;
            yield return new WaitForSeconds(30f);
            Capture("27_chill");
            Assert.IsFalse(session.IsOver || session.Eraser.IsActive || Player.State.IsErased);
            run.ChooseMode(1);
            Assert.AreEqual(0, run.Mode, "Not in the middle of a run");
            run.Restart();
            yield return null;
            Assert.AreEqual(0, run.Mode, "Stays for the next run");
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewDeckTakesWhatHasNoCart()
        {
            yield return Begin("Manager", j =>
            {
                TestJourney.KeepEraserAway(run);
                PlantBushes(j);
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            var miner = Hire("Miner");
            var hunter = Hire("Hunter");
            while (train.Repair()) { }
            var stone = session.Resources.First(r => r.name == "Stone");
            // More than the Miner keeps for the next broken track.
            miner.State.Inventory.Add(stone, 6);
            Time.timeScale = 3f;
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                return session.Items.Any(i => i.Aboard && i.Resource == stone);
            }, 90f);
            yield return WaitUntil(() => session.Items.Any(i => i.Aboard && i.Resource.IsFood) || hunter.State.Inventory.Count(session.Resources.First(r => r.name == "Berry")) > 0, 60f);
            Assert.AreEqual(0, session.Stored(stone), "Not into the store of the engine");
            Time.timeScale = 1f;
            train.AddFuel(60f);
            train.SetNotch(1);
            yield return new WaitForSeconds(4f);
            Capture("24_deck");
            var pile = Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None).First(p => p.Item != null && p.Item.Aboard && p.Resource == stone);
            float place = pile.transform.position.x - run.Train.transform.position.x;
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(place, pile.transform.position.x - run.Train.transform.position.x, 0.01f, "Rides along");

            // It is there for whoever wants it.
            int amount = pile.Amount;
            Player.PlaceAt(new Vector2(pile.transform.position.x, 3.9f));
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(pile, Player.Target);
            Capture("24_deck_prompt");
            yield return Tap();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(amount, Player.State.Inventory.Count(stone));

            // Once there is a cart for it, the Miner clears it away.
            bot.Drop = true;
            yield return WaitUntil(() => session.Items.Any(i => i.Aboard && i.Resource == stone), 2f);
            var cart = session.CartKinds.First(c => c.name == "MineralCart");
            session.ApplyCart(session.IndexOf(cart));
            Time.timeScale = 3f;
            yield return WaitUntil(() => session.StockOf(cart).Count(stone) >= amount, 60f);
        }

        /// <summary>Stops the train with its first place in reach, and puts the player next to it.</summary>
        private IEnumerator ReachPlace(PlaceKind kind, string className)
        {
            yield return Begin(className, j =>
            {
                TestJourney.KeepEraserAway(run);
                TestJourney.Only(j, kind);
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            train.Repair();
            Time.timeScale = 4f;
            yield return WaitUntil(() =>
            {
                train.AddFuel(60f);
                train.SetNotch(2);
                return session.Places.Any() && train.FrontX > session.Places.First().Start - 14f;
            }, 200f);
            train.SetNotch(0);
            yield return WaitUntil(() => train.Speed == 0f, 10f);
            Time.timeScale = 1f;
            SendAnimalsAway();
            Player.PlaceAt(new Vector2(session.Places.First().X, 0.8f));
            yield return new WaitForSeconds(1.5f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewPlacesAreUsed([Values] PlaceKind kind)
        {
            string said = "";
            yield return ReachPlace(kind, "Miner");
            run.Message += message => said += message;
            var session = run.Session;
            var train = session.Train;
            var place = session.Places.First();
            if (kind == PlaceKind.Barricade)
            {
                Capture("31_Barricade_too_early");
                Time.timeScale = 4f;
                yield return Drive(place.X + session.Balance.trainLength + 2f);
                Time.timeScale = 1f;
                SendAnimalsAway();
                Player.PlaceAt(new Vector2(place.X, 0.8f));
                yield return new WaitForSeconds(1f);
            }
            Assert.IsInstanceOf<PlaceView>(Player.Target);
            Capture($"31_{kind}_new");
            foreach (var item in place.Definition.price) Player.State.Inventory.Add(item.resource, item.amount);
            yield return new WaitForSeconds(0.3f);
            Capture($"31_{kind}_prompt");
            yield return HoldUntil(() => place.Stage == PlaceStage.Used);
            yield return new WaitForSeconds(0.9f);
            Capture($"31_{kind}_used");
            Assert.AreEqual(0, place.Definition.price.Sum(p => Player.State.Inventory.Count(p.resource)));
            if (kind == PlaceKind.Wreck)
            {
                CollectionAssert.AreEqual(new[] { place.Cart }, train.Carts);
                Assert.IsNotNull(run.Train.Find(place.Cart));
            }
            if (kind == PlaceKind.Bridge)
            {
                Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
                int health = train.Health;
                Time.timeScale = 3f;
                yield return Drive(place.X + 2f);
                Capture("31_Bridge_crossing");
                Assert.GreaterOrEqual(train.Health, health);
                Assert.AreEqual(PlaceStage.Used, place.Stage);
            }
            if (kind != PlaceKind.Barricade) yield break;
            typeof(EraserState).GetProperty("X").SetValue(session.Eraser, place.X - 1f);
            Player.PlaceAt(new Vector2(place.X + 5f, 0.8f));
            yield return WaitUntil(() => session.Eraser.IsHeld && place.Stage == PlaceStage.Spent, 10f);
            yield return new WaitForSeconds(0.5f);
            Capture("31_Barricade_holds");
            StringAssert.Contains("stops the eraser", said);
            yield return WaitUntil(() => !session.Eraser.IsHeld, place.Definition.holdSeconds + 1f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewPlacesBridgeBreaksUnderAFastTrain()
        {
            yield return ReachPlace(PlaceKind.Bridge, "Miner");
            var train = run.Session.Train;
            var bridge = run.Session.Places.First();
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            yield return new WaitForSeconds(0.5f);
            Capture("32_bridge_ahead");
            int health = train.Health;
            train.SetNotch(2);
            yield return WaitUntil(() => bridge.Stage == PlaceStage.Spent, 20f);
            yield return new WaitForSeconds(0.4f);
            Capture("32_bridge_broken");
            Assert.AreEqual(health - 1, train.Health);
            Assert.IsFalse(run.Session.IsOver);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewPlacesCartsAreLostBeforeTheTrain()
        {
            yield return Begin("Miner");
            SendAnimalsAway();
            string said = "";
            run.Message += message => said += message;
            var session = run.Session;
            session.Train.AddFuel(2f);
            session.Train.SetNotch(1);
            yield return WaitUntil(() => session.Eraser.IsActive, 10f);
            foreach (string name in new[] { "KitchenCart", "LogCart" }) session.ApplyCart(session.CartKinds.ToList().FindIndex(c => c.name == name));
            var last = session.Train.Carts.Last();
            Player.PlaceAt(new Vector2(session.Train.RearX + 6.5f, 1.9f));
            typeof(EraserState).GetProperty("X").SetValue(session.Eraser, session.Train.RearX - 1f);
            Time.timeScale = 2f;
            yield return WaitUntil(() => session.Train.Carts.Count == 1, 30f);
            yield return null;
            Capture("33_cart_lost");
            Assert.IsNull(run.Train.Find(last));
            Assert.IsFalse(session.IsOver);
            StringAssert.Contains("took the log cart", said);
            yield return WaitUntil(() => session.Train.Carts.Count == 0, 60f);
            Assert.IsFalse(session.IsOver);
            yield return WaitUntil(() => session.IsOver, 60f);
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewTidyLumberjackWithAFullBagStillCuts()
        {
            yield return Begin("Manager", _ => TestJourney.KeepEraserAway(run));
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            var jack = Hire("Lumberjack");
            // Food in every slot, nowhere to store it, and a full log pile.
            foreach (var food in session.Resources.Where(r => r.IsFood)) jack.State.Inventory.Add(food, food.maxStack);
            Assert.AreEqual(0, jack.State.Inventory.Add(Log, 1), "Not a hand free");
            session.Storage.Add(Log, 99);
            int stored = session.Storage.Count(Log);
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            train.AddFuel(60f);
            train.SetNotch(1);
            Time.timeScale = 3f;
            int Lying() => session.Items.Where(i => i.Aboard && i.Resource == Log).Sum(i => i.Amount);
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                if (session.NextBreak() != null) MendNextBreak();
                return Lying() >= 4;
            }, 140f);
            Assert.AreEqual(stored, session.Storage.Count(Log));
            Assert.IsTrue(session.Items.Any(i => i.Aboard && i.Resource.IsFood), "What was in the way lies on the train");
            Assert.Greater(train.Speed, 0f);
            Time.timeScale = 1f;
            Capture("34_logs_on_the_deck");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewTidyManagerPutsThingsWhereTheyBelong([Values(0, 1)] int notch)
        {
            yield return Begin("Miner", j =>
            {
                TestJourney.KeepEraserAway(run);
                j.places = new PlaceDefinition[0];
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            foreach (string name in new[] { "WorkshopCart", "FoodCart", "MineralCart" }) session.ApplyCart(session.CartKinds.ToList().FindIndex(c => c.name == name));
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            yield return new WaitForSeconds(0.5f);
            var goods = new[] { "Log", "Stone", "Berry" }.Select(name => session.Resources.First(r => r.name == name)).ToArray();
            foreach (var resource in goods)
            {
                Player.State.Inventory.Clear();
                Player.State.Inventory.Add(resource, 3);
                bot.Drop = true;
                yield return new WaitForSeconds(0.4f);
            }
            Player.State.Inventory.Clear();
            Assert.AreEqual(3, session.Items.Count(i => i.Aboard));
            var manager = Hire("Manager");
            train.AddFuel(60f);
            train.SetNotch(notch);
            Time.timeScale = 3f;
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                if (session.NextBreak() != null) MendNextBreak();
                return goods.All(r => session.Stored(r) >= 3);
            }, 90f);
            Assert.AreEqual(0, session.Items.Count(i => i.Aboard && goods.Contains(i.Resource)));
            Assert.AreEqual(0, session.StockOf(session.CartKinds.First(c => c.name == "WorkshopCart")).Count(Log), "Not where they are sawn");
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator NewTidyManagerCrossesWeakBridgesSlowly()
        {
            yield return Begin("Hunter", j =>
            {
                TestJourney.KeepEraserAway(run);
                TestJourney.Only(j, PlaceKind.Bridge);
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            Hire("Manager");
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            while (train.Repair()) { }
            train.AddFuel(60f);
            train.SetNotch(2);
            Time.timeScale = 3f;
            PlaceState bridge = null;
            yield return WaitUntil(() =>
            {
                SendAnimalsAway();
                train.AddFuel(60f);
                bridge = bridge ?? session.NextWeakBridge();
                return bridge != null && train.RearX > bridge.End;
            }, 200f);
            Assert.AreEqual(PlaceStage.New, bridge.Stage);
            Assert.AreEqual(train.MaxHealth, train.Health);
            yield return WaitUntil(() => train.Notch == 2, 8f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewDeckCartsLeaveTreesInReach()
        {
            yield return Begin("Miner", _ => TestJourney.KeepEraserAway(run));
            SendAnimalsAway();
            var session = run.Session;
            for (int i = 0; i < session.CartKinds.Count; i++) session.ApplyCart(i);
            yield return Drive(30f);
            SendAnimalsAway();
            yield return LeaveTrain();
            foreach (string kind in new[] { "Rock", "Tree" })
            {
                var node = Object.FindObjectsByType<GatherNode>(FindObjectsSortMode.None).First(n => n.name == kind && !n.State.IsDepleted
                    && n.transform.position.x > session.Train.RearX + 1f && n.transform.position.x < session.Train.EngineRearX - 1f);
                float x = node.transform.position.x;
                Player.PlaceAt(new Vector2(x - 0.9f, 0.8f));
                yield return Face(1f);
                yield return new WaitForSeconds(1f);
                Assert.AreSame(node, Player.Target);
                Capture("25_beside_cart_" + kind);
                yield return Tap();
                yield return WaitUntil(() => node.State == null || node.State.Taken > 0, 3f);
            }
        }

        /// <summary>Stops the train just short of the first secret and walks there.</summary>
        private IEnumerator ReachSecret()
        {
            while (run.Session.Secrets.Count == 0) yield return Drive(run.Session.Train.FrontX + 6f);
            var secret = run.Session.Secrets.First();
            yield return Drive(secret.X - 13f);
            SendAnimalsAway();
            Assert.Less(run.Session.Train.FrontX, secret.X - 3f);
            yield return LeaveTrain();
            Player.PlaceAt(new Vector2(secret.X - 0.9f, 0.8f));
            yield return Face(1f);
            yield return new WaitForSeconds(1.2f);
        }

        private float Feet => Player.transform.position.y - 0.75f;

        private IEnumerator Climb(float direction, float to)
        {
            bot.Climb = direction;
            yield return WaitUntil(() => !Player.IsClimbing && Mathf.Abs(Feet - to) < 0.15f, 6f);
            bot.Climb = 0f;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(to, Feet, 0.1f, "Stands at the end of the ladder");
            Assert.IsTrue(Player.IsGrounded);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator SecretTreeIsClimbedAndLooted([Values("Lumberjack", "Hunter")] string className)
        {
            yield return Begin(className, j => TestJourney.Hide(j, "Forest", "GiantTree"));
            string said = "";
            run.Message += message => said += message + "|";
            yield return ReachSecret();
            var secret = run.Session.Secrets.First();
            Assert.AreEqual("GiantTree", secret.Definition.name);
            StringAssert.Contains(secret.Definition.clue, said);
            Assert.Less(Camera.main.WorldToViewportPoint(new Vector3(secret.X, 9.6f + 1.2f)).y, 0.91f, "The acorn can be seen from the ground, below the bar");
            Capture("16_tree_closed_" + className);
            // Jumping off a passing train does not lead into it, whatever is up there.
            float outside = X;
            Player.PlaceAt(new Vector2(secret.X, 9f));
            yield return new WaitForSeconds(2f);
            Assert.AreEqual((true, false), (Player.transform.position.y < 1.2f, Player.IsInSecret), $"Down to the ground, not at {Player.transform.position}, train to {run.Session.Train.FrontX}, grounded {Player.IsGrounded}");
            Player.PlaceAt(new Vector2(outside, 0.8f));
            yield return new WaitForSeconds(0.5f);
            Assert.IsInstanceOf<SecretDoor>(Player.Target);
            bot.Climb = 1f;
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Player.IsClimbing, "Not through the vines");
            bot.Climb = 0f;
            int blows = className == "Lumberjack" ? 1 : 3;
            for (int i = 0; i < blows; i++)
            {
                Assert.IsFalse(secret.IsOpen);
                yield return Tap();
                yield return new WaitForSeconds(1f);
                if (i == 1) Capture("16_tree_cut_" + className);
            }
            Assert.IsTrue(secret.IsOpen);
            Capture("16_tree_open_" + className);
            if (className != "Lumberjack") yield break;

            yield return GoTo(() => secret.X);
            bot.Climb = 1f;
            yield return new WaitForSeconds(0.9f);
            Assert.IsTrue(Player.IsClimbing);
            Assert.AreEqual(CharacterMotion.Climb, View.Motion);
            Capture("16_tree_climbing");
            bot.Climb = 0f;
            yield return new WaitForSeconds(0.2f);
            float rest = Feet;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(rest, Feet, 0.03f, "Hangs on when the key is let go");
            yield return Climb(1f, 6.4f);
            yield return GoTo(() => secret.X + secret.Definition.chests[0].x - 0.6f);
            yield return Face(1f);
            Capture("16_tree_floor");
            Assert.IsInstanceOf<SecretChest>(Player.Target);
            yield return Tap();
            yield return WaitUntil(() => secret.IsEmptied(0), 2f);
            yield return new WaitForSeconds(0.4f);
            Capture("16_tree_chest");
            yield return GoTo(() => secret.X + 1f);
            yield return GoTo(() => secret.X + 3f);
            yield return WaitUntil(() => Player.State.Inventory.Count(run.Session.Currency) >= 3, 2f);
            yield return GoTo(() => secret.X - 2.6f);
            yield return Climb(1f, 9.6f);
            yield return GoTo(() => secret.X + secret.Definition.chests[1].x - 0.6f);
            yield return Face(1f);
            Capture("16_tree_acorn");
            Assert.AreEqual("golden acorn", Player.Target.Title);
            var acorn = Player.Target.GetComponentInChildren<SpriteRenderer>();
            Assert.AreSame(secret.Definition.relicArt, acorn.sprite);
            yield return Tap();
            yield return WaitUntil(() => run.Session.Quests.Count == 1, 2f);
            yield return new WaitForSeconds(0.6f);
            Assert.IsNull(acorn.sprite, "Taken along");
            Capture("16_tree_crown");
            // Down again: through the floors, or simply off the edge.
            bot.Down = true;
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(6.4f, Feet, 0.1f);
            bot.Down = true;
            yield return new WaitForSeconds(1.8f);
            Assert.AreEqual(0f, Feet, 0.1f);
            Assert.IsFalse(Player.IsInSecret);
        }

        /// <summary>Climbs through a secret from chest to chest, and out again.</summary>
        [UnityTest, Timeout(170000)]
        public IEnumerator SecretTreeAndCaveVariations([Values("TreeHouse", "TwinTrees", "OldMine", "Grotto")] string place)
        {
            bool isTree = place.StartsWith("T");
            yield return Begin(isTree ? "Lumberjack" : "Miner", j => TestJourney.Hide(j, isTree ? "Forest" : "RockyMountains", place));
            TestJourney.CalmWolves(run);
            yield return ReachSecret();
            var secret = run.Session.Secrets.First();
            Assert.AreEqual(place, secret.Definition.name);
            Capture($"27_{place}_closed");
            yield return Tap();
            yield return WaitUntil(() => secret.IsOpen, 2f);
            yield return new WaitForSeconds(0.8f);
            SendAnimalsAway();
            var kind = secret.Definition;
            for (int i = 0; i <= kind.chests.Length; i++)
            {
                bool leaves = i == kind.chests.Length;
                float x = leaves ? 0f : kind.chests[i].x, y = leaves ? 0f : kind.chests[i].y;
                // The ladders there, found backwards from the goal.
                var way = new System.Collections.Generic.List<(SecretDefinition.Ladder ladder, bool up)>();
                Assert.IsTrue(FindWay(kind, Feet, X - secret.X, x, y, way), $"No way to {x}, {y}");
                foreach (var (ladder, up) in way)
                {
                    yield return GoTo(() => secret.X + ladder.x);
                    yield return Climb(up ? 1f : -1f, up ? ladder.top : ladder.bottom);
                }
                if (leaves) break;
                yield return GoTo(() => secret.X + x - 0.6f);
                yield return Face(1f);
                yield return new WaitForSeconds(0.6f);
                Assert.IsInstanceOf<SecretChest>(Player.Target);
                Assert.AreEqual(kind.chests[i].relic ? kind.relicName : "chest", Player.Target.Title);
                Capture($"27_{place}_{i}");
                yield return Tap();
                int chest = i;
                yield return WaitUntil(() => secret.IsEmptied(chest), 2f);
                yield return new WaitForSeconds(0.8f);
                foreach (var item in run.Session.Items) Assert.Greater(item.Y, y - 0.2f - (isTree ? 99f : 0f), "Loot stays in the room");
            }
            Assert.AreEqual(1, run.Session.Quests.Count);
            Assert.AreEqual(0f, Feet, 0.1f);
        }

        /// <summary>Which ladders lead from one spot to another. Floors are told apart by their height and ends.</summary>
        private static bool FindWay(SecretDefinition kind, float height, float from, float x, float y,
            System.Collections.Generic.List<(SecretDefinition.Ladder, bool)> way)
        {
            bool Same(float x1, float y1, float x2, float y2) => Mathf.Abs(y1 - y2) < 0.3f
                && (Mathf.Abs(y1) < 0.3f || kind.floors.Any(f => Mathf.Abs(f.y - y1) < 0.3f && x1 > f.left && x1 < f.right && x2 > f.left && x2 < f.right));
            if (Same(from, height, x, y)) return true;
            if (way.Count > 5) return false;
            foreach (var ladder in kind.ladders)
                foreach (bool up in new[] { true, false })
                {
                    if (way.Contains((ladder, true)) || way.Contains((ladder, false))) continue;
                    if (!Same(from, height, ladder.x, up ? ladder.bottom : ladder.top)) continue;
                    way.Add((ladder, up));
                    if (FindWay(kind, up ? ladder.top : ladder.bottom, ladder.x, x, y, way)) return true;
                    way.RemoveAt(way.Count - 1);
                }
            return false;
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator SecretCaveHasLadderSpidersAndTreasure()
        {
            yield return Begin("Miner", j => TestJourney.Hide(j, "RockyMountains", "Cave"));
            TestJourney.CalmWolves(run);
            yield return ReachSecret();
            var session = run.Session;
            var secret = session.Secrets.First();
            Assert.AreEqual("Cave", secret.Definition.name);
            Capture("17_cave_closed");
            yield return Tap();
            yield return WaitUntil(() => secret.IsOpen, 2f);
            yield return new WaitForSeconds(0.8f);
            Capture("17_cave_open");
            yield return GoTo(() => secret.X);
            Assert.AreEqual(0f, Feet, 0.1f, "The mouth of the cave holds");
            yield return Climb(-1f, -4.2f);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(Player.IsInSecret);
            Capture("17_cave_room");

            // Wolves may have come aboard on the way here. This is about the spider.
            Player.State.Restore(9, 9);
            int erasures = Player.State.Erasures;
            var spider = Bring("Spider", X - 4f, -4.2f);
            yield return WaitUntil(() => spider.Mood == CreatureMood.Crouch, 5f);
            Capture("17_cave_spider");
            for (float end = Time.time + 20f; spider.Health > 0;)
            {
                Assert.Less(Time.time, end, $"Spider at {spider.X - X:0.0}, {spider.Mood}, {spider.Health} left");
                if (Mathf.Abs(spider.X - X) < 1.5f)
                {
                    if ((spider.X - X) * Player.Facing < 0f) yield return Face(Mathf.Sign(spider.X - X));
                    bot.Attack = true;
                }
                yield return null;
            }
            bot.Attack = false;
            Assert.AreEqual(erasures, Player.State.Erasures, "A spider is no match for a pickaxe");
            Assert.AreEqual(-4.2f, Feet, 0.1f, "The floor holds during a fight");

            yield return new WaitForSeconds(1f); // Catch a breath.
            Player.PlaceAt(new Vector2(secret.X - 3.2f, -3.4f));
            yield return Face(-1f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsInstanceOf<SecretChest>(Player.Target);
            yield return Tap();
            yield return WaitUntil(() => secret.IsEmptied(0), 2f);
            yield return new WaitForSeconds(0.8f);
            foreach (var item in session.Items) Assert.Greater(item.Y, -4.3f, "Loot stays in the room");
            yield return GoTo(() => secret.X + 4f);
            yield return Climb(-1f, -7.4f);
            yield return GoTo(() => secret.X - 3.7f);
            yield return Face(-1f);
            Capture("17_cave_deep");
            yield return Tap();
            yield return WaitUntil(() => session.Quests.Count == 1, 2f);
            yield return new WaitForSeconds(0.5f);
            Capture("17_cave_treasure");

            // Out again, and the ground is solid as ever.
            yield return GoTo(() => secret.X + 4f);
            yield return Climb(1f, -4.2f);
            yield return GoTo(() => secret.X);
            yield return Climb(1f, 0f);
            yield return GoTo(() => secret.X + 3f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0f, Feet, 0.1f);
            Assert.IsFalse(Player.IsInSecret);
            Assert.AreEqual(0f, run.View.Lift, 0.2f);
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator HiredHandsHelpAndSwapPlaces()
        {
            yield return Begin("Manager", j =>
            {
                j.firstStretch = 2;
                j.quests = j.quests.Where(q => q.kind != QuestKind.Bring).ToArray();
                // Something to forage wherever the train stops.
                j.biomes = j.biomes.Select(b => Object.Instantiate(b)).ToArray();
                foreach (var biome in j.biomes)
                    for (int i = 0; i < biome.nodes.Length; i++)
                        if (biome.nodes[i].node.action == ActionKind.Forage) biome.nodes[i].guaranteedEarly = biome.nodes[i].guaranteedLate = 2;
            });
            SendAnimalsAway();
            var session = run.Session;
            yield return Drive(20f);
            SendAnimalsAway();
            yield return LeaveTrain();
            yield return Visit(StationStand.Kind.Notice, 0);
            string first = Player.Target.Title;
            bot.Secondary = true;
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotEqual(first, Player.Target.Title, "Q turns to the next note");
            Capture("18_board");
            yield return Tap();
            yield return new WaitForSeconds(0.4f);
            yield return Tap();
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(1, session.Quests.Count, "One job at a time");
            if (session.HasPassenger) Assert.IsTrue(run.Train.GetComponentsInChildren<SpriteRenderer>().First(r => r.name == "Passenger").enabled);

            yield return Visit(StationStand.Kind.Hand, 0);
            Capture("18_hand_poor");
            Player.State.Inventory.Add(session.Currency, 30);
            yield return Tap();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(2, run.Agents.Count);
            Capture("18_hired");
            var me = Player;
            var hand = run.Agents[1];
            yield return Station(TrainStation.Kind.Furnace, false);
            session.Train.AddFuel(60f);
            session.Train.SetNotch(2);
            yield return WaitUntil(() => hand.IsOnTrain || hand.Position.x > session.Train.FrontX, 9f);
            Time.timeScale = 3f;
            float left = session.Train.FrontX;
            yield return WaitUntil(() =>
            {
                session.Train.AddFuel(1f);
                return session.Train.FrontX > left + 45f;
            }, 60f);
            // Aboard, or fetching something in front of it.
            Assert.IsTrue(hand.IsOnTrain || hand.Position.x > session.Train.RearX, $"Comes along, {hand.Position.x - session.Train.FrontX}");
            session.Train.SetNotch(0);
            yield return WaitUntil(() => session.Train.Speed == 0f, 10f);
            Time.timeScale = 1f;

            bot.Switch = true;
            yield return new WaitForSeconds(0.4f);
            Assert.AreSame(hand, Player);
            Assert.AreSame(bot, hand.Input);
            Assert.IsFalse(me.IsLocal);
            Capture("18_switched");
            Assert.AreEqual(0, session.Train.Notch, "Whoever takes over leaves the train where it was stopped");
            // The one left behind goes to work and comes home when the train leaves.
            Time.timeScale = 4f;
            int before = session.Nodes.Sum(n => n.Taken);
            yield return WaitUntil(() =>
            {
                // A wolf next to the train keeps everybody but the Hunter aboard.
                SendAnimalsAway();
                return session.Nodes.Sum(n => n.Taken) > before || session.EraserGap < 14f;
            }, 60f);
            Capture("18_at_work");
            Assert.Greater(session.Nodes.Sum(n => n.Taken), before, "Picks bushes without being told");
            session.Train.AddFuel(60f);
            Time.timeScale = 1f;
            session.Train.SetNotch(1);
            yield return WaitUntil(() => me.IsOnTrain, 15f);
            Assert.AreEqual(0, me.State.Erasures + hand.State.Erasures);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PauseMenuStopsTheWorldAndRemembersSettings()
        {
            float sound = GameSettings.Volume(AudioChannel.Effects);
            bool tap = GameSettings.TapToRepair;
            yield return Begin("Miner");
            run.Session.Train.AddFuel(60f);
            run.Session.Train.SetNotch(2);
            yield return new WaitForSeconds(1f);
            var menu = Object.FindFirstObjectByType<PauseMenu>();
            menu.Open(true);
            float front = run.Session.Train.FrontX;
            bot.Move = -1f;
            for (int i = 0; i < 20; i++) yield return null;
            Capture("19_pause");
            Assert.AreEqual(front, run.Session.Train.FrontX);
            var buttons = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None);
            var mixer = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(s => s.outputAudioMixerGroup != null).outputAudioMixerGroup.audioMixer;
            GameSettings.SetVolume(AudioChannel.Effects, 0.5f);
            buttons.First(b => b.name == "Effects Down").onClick.Invoke();
            Assert.AreEqual(0.4f, GameSettings.Volume(AudioChannel.Effects), 0.001f);
            foreach (AudioChannel channel in Enum.GetValues(typeof(AudioChannel)))
            {
                Assert.IsTrue(mixer.GetFloat(channel + "Volume", out float decibels), channel + " is in the mixer");
                Assert.AreEqual(GameAudio.Decibels(GameSettings.Volume(channel)), decibels, 0.01f);
            }
            buttons.First(b => b.name == "repair").onClick.Invoke();
            Assert.AreEqual(!tap, GameSettings.TapToRepair);
            buttons.First(b => b.name == "Resume").onClick.Invoke();
            GameSettings.SetVolume(AudioChannel.Effects, sound);
            run.Audio.ApplyVolumes();
            GameSettings.TapToRepair = tap;
            Assert.AreEqual(1f, Time.timeScale);
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(run.Session.Train.FrontX, front);
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator PoolsKeepTheSceneSmall()
        {
            yield return Begin("Hunter");
            yield return Station(TrainStation.Kind.Lever);
            Time.timeScale = 8f;
            yield return Drive(240f);
            int early = run.World.ObjectsMade;
            Time.timeScale = 8f;
            yield return Drive(440f);
            int late = run.World.ObjectsMade;
            Time.timeScale = 1f;
            Debug.Log($"Objects made: {early} after 240 m, {late} after 440 m");
            Assert.Less(late, early * 1.35f, "The road is built from what was used before");
            foreach (var node in Object.FindObjectsByType<GatherNode>(FindObjectsSortMode.None)) Assert.IsNotNull(node.State);
            yield return new WaitForSeconds(3f);
            Capture("20_reused");
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator StationTradesAndCartsWork()
        {
            yield return Begin("Manager", j =>
            {
                TestJourney.KeepEraserAway(run);
                TestJourney.Complete(j);
            });
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            yield return Drive(20f);
            SendAnimalsAway();
            var station = session.Stations.First();
            Assert.Greater(station.StartX, train.FrontX);
            yield return LeaveTrain();

            yield return Visit(StationStand.Kind.Notice, 0);
            Capture("13_station_notice");
            yield return Tap();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, session.Quests.Count, "One tap takes a job");

            yield return Visit(StationStand.Kind.Keeper, 0);
            Capture("13_station_keeper_empty");
            Player.State.Inventory.Clear();
            var wares = session.Resources.First(r => session.SellPrice(Player.State, station, r) > 0);
            Player.State.Inventory.Add(wares, 4);
            yield return new WaitForSeconds(0.3f);
            Capture("13_station_keeper");
            int price = session.SellPrice(Player.State, station, wares);
            yield return Tap();
            yield return WaitUntil(() => Player.State.Inventory.Count(session.Currency) == price, 2f);
            bot.Secondary = true;
            yield return WaitUntil(() => Player.State.Inventory.Count(session.Currency) == price * 4, 2f);
            Assert.AreEqual(0, Player.State.Inventory.Count(wares));

            yield return Visit(StationStand.Kind.Goods, 1);
            Player.State.Inventory.Add(session.Currency, 20);
            yield return new WaitForSeconds(0.3f);
            Capture("13_station_goods");
            yield return Tap();
            yield return WaitUntil(() => Player.State.Inventory.Count(station.Goods[1].Resource) == 1, 2f);

            Player.State.Inventory.Clear();
            yield return Visit(StationStand.Kind.Cart, 0);
            Capture("13_station_cart_poor");
            Assert.IsFalse(Player.Target.CanInteract(Player.State).Success);
            Player.State.Inventory.Add(session.Currency, 60);
            foreach (var material in station.Carts[0].Cart.materials) Player.State.Inventory.Add(material.resource, material.amount);
            yield return new WaitForSeconds(0.3f);
            Capture("13_station_cart");
            float rear = train.RearX;
            yield return Tap();
            yield return WaitUntil(() => train.Carts.Count == 1, 2f);
            Assert.AreEqual(rear - station.Carts[0].Cart.length, train.RearX, 0.01f);
            yield return null;
            Capture("13_station_cart_bought");

            // Whatever this station had, it sells a faster engine now, twice.
            station.SpeedGold = 20;
            float before = train.SpeedAt(2);
            for (int i = 1; i <= 2; i++)
            {
                foreach (var item in session.SpeedPrice(station))
                    Player.State.Inventory.Add(item.resource, Mathf.Max(0, item.amount - Player.State.Inventory.Count(item.resource)));
                yield return Visit(StationStand.Kind.Cart, 1);
                StringAssert.StartsWith("faster engine", Player.Target.Title);
                Capture("13_station_speed_" + i);
                yield return Tap();
                yield return WaitUntil(() => train.SpeedUpgrades == i, 2f);
                yield return new WaitForSeconds(0.5f);
            }
            Assert.AreEqual(before * 1.2f, train.SpeedAt(2), 0.001f);
            yield return Visit(StationStand.Kind.Cart, 1);
            StringAssert.StartsWith(station.Carts[1].Cart.displayName.ToLowerInvariant(), Player.Target.Title.ToLowerInvariant());
            Capture("13_station_speed_gone");

            // The others, to see and use them all.
            for (int i = 0; i < session.CartKinds.Count; i++) session.ApplyCart(i);
            Assert.AreEqual(7, train.Carts.Count);
            Player.PlaceAt(new Vector2(train.EngineRearX + 1.5f, 1.9f));
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(Player.IsOnTrain);
            foreach (var cart in train.Carts.ToArray())
            {
                // On foot from one cart to the next, without falling through a gap.
                var place = run.Train.Find(cart).Station;
                yield return GoTo(() => place.transform.position.x);
                Assert.IsTrue(Player.IsOnTrain, "Fell off before the " + cart.displayName);
                yield return null;
                Assert.AreSame(place, Player.Target);
                var bag = Player.State.Inventory;
                bag.Clear();
                Player.State.Restore(9, 9);
                yield return new WaitForSeconds(0.2f);
                Capture("14_" + cart.name + "_lacking");
                if (cart.IsStorage)
                {
                    var stock = session.StockOf(cart);
                    var goods = cart.stores[1];
                    bag.Add(goods, 3);
                    yield return new WaitForSeconds(0.2f);
                    Capture("14_" + cart.name);
                    yield return Tap();
                    yield return WaitUntil(() => stock.Count(goods) == 3, 2f);
                    yield return new WaitForSeconds(0.5f);
                    bot.Secondary = true;
                    yield return WaitUntil(() => bag.Count(goods) == 1, 2f);
                    // One click, one of it, and only what is there is shown.
                    stock.Add(cart.stores[0], 2);
                    yield return new WaitForSeconds(0.2f);
                    var shown = Object.FindObjectsByType<SlotButton>(FindObjectsSortMode.None).Where(s => s.name.StartsWith("Goods")).OrderBy(s => s.name).ToArray();
                    Assert.AreEqual(2, shown.Length);
                    Capture("14_" + cart.name + "_shelf");
                    var click = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                    foreach (var one in shown)
                        UnityEngine.EventSystems.ExecuteEvents.Execute(one.gameObject, click, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                    yield return new WaitForSeconds(0.2f);
                    Assert.AreEqual((2, 1), (bag.Count(goods), bag.Count(cart.stores[0])));
                    foreach (var resource in cart.stores) stock.Add(resource, 99);
                    yield return new WaitForSeconds(0.2f);
                    Capture("14_" + cart.name + "_full");
                    foreach (var resource in cart.stores) stock.Remove(resource, 9999);
                    continue;
                }
                if (cart.ImprovesWeapons)
                {
                    foreach (var item in cart.weaponCost) bag.Add(item.resource, item.amount);
                    yield return new WaitForSeconds(0.5f);
                    Capture("14_" + cart.name);
                    yield return Tap();
                    yield return WaitUntil(() => Player.State.HasBetterWeapon, 3f);
                    yield return new WaitForSeconds(0.5f);
                    Capture("14_" + cart.name + "_done");
                    continue;
                }
                var recipe = cart.recipes[0];
                foreach (var input in recipe.inputs) bag.Add(input.resource, input.amount);
                yield return new WaitForSeconds(0.5f);
                Capture("14_" + cart.name);
                yield return Tap();
                yield return WaitUntil(() => (cart.keepsOutput ? session.StockOf(cart).Count(recipe.output.resource) : bag.Count(recipe.output.resource))
                    == recipe.output.amount, 3f);
                yield return new WaitForSeconds(0.5f);
                if (cart.keepsOutput)
                {
                    Assert.AreEqual(2, Planks(cart), "Two planks can be seen");
                    session.StockOf(cart).Add(recipe.output.resource, 1);
                    yield return null;
                    Assert.AreEqual(3, Planks(cart));
                    session.StockOf(cart).Add(Log, 5);
                    yield return null;
                    Assert.AreEqual(5, run.Train.Find(cart).GetComponentsInChildren<SpriteRenderer>().Count(r => r.enabled && r.name == "Log"), "And the logs that wait");
                    Capture("14_" + cart.name + "_planks");
                    int Planks(CartDefinition here) => run.Train.Find(here).GetComponentsInChildren<SpriteRenderer>().Count(r => r.enabled && r.name == "Plank");
                }
            }

            // The roof of a covered cart holds too, and everybody rides along.
            var covered = run.Train.Find(train.Carts.First(c => c.hasRoof));
            Player.PlaceAt((Vector2)covered.transform.position + new Vector2(2f, 4.4f));
            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(Player.IsOnTrain);
            Assert.Greater(Player.transform.position.y, 3.5f, "Stands on the roof");
            float onDeck = X - train.FrontX;
            train.AddFuel(60f);
            train.SetNotch(2);
            yield return new WaitForSeconds(3f);
            Capture("14_train_rolling");
            Assert.AreEqual(onDeck, X - train.FrontX, 0.2f);

            // A new run starts with a bare engine again.
            run.Restart();
            yield return null;
            Assert.AreEqual(0, run.Session.Train.Carts.Count);
            Assert.AreEqual(0, Object.FindObjectsByType<CartView>(FindObjectsSortMode.None).Length);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator NewEnemiesAttackInTheirOwnWay()
        {
            yield return Begin("Miner", _ => TestJourney.KeepEraserAway(run));
            SendAnimalsAway();
            string said = "";
            run.Message += message => said += message;
            yield return LeaveTrain();
            yield return GoTo(() => run.Session.Train.FrontX + 3f);
            yield return Face(1f);
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(0f, run.Audio.Fight, "Quiet");

            var snake = Bring("Snake", X + 1.5f);
            yield return WaitUntil(() => snake.Mood == CreatureMood.Crouch, 2f);
            yield return new WaitForSeconds(0.45f);
            Capture("30_snake_rattles");
            yield return WaitUntil(() => snake.Mood == CreatureMood.Leap, 2f);
            yield return new WaitForSeconds(0.12f);
            Capture("30_snake_strikes");
            StringAssert.Contains("snake", said);
            yield return WaitUntil(() => Player.State.Health == 3 && Player.State.Energy == 4, 1f);
            int kept = Player.State.Health;
            SendAnimalsAway();

            var eagle = Bring("Eagle", X + 6f);
            yield return WaitUntil(() => eagle.Mood == CreatureMood.Crouch, 8f);
            yield return new WaitForSeconds(0.7f);
            Capture("30_eagle_hangs");
            Assert.Greater(run.Audio.Fight, 0.5f, "The drums are in");
            bot.Move = -1f;
            yield return WaitUntil(() => eagle.Mood == CreatureMood.Leap, 2f);
            yield return new WaitForSeconds(0.2f);
            Capture("30_eagle_dives");
            yield return WaitUntil(() => eagle.Mood == CreatureMood.Rest, 2f);
            bot.Move = 0f;
            yield return new WaitForSeconds(0.4f);
            Capture("30_eagle_winded");
            Assert.AreEqual(kept, Player.State.Health, "Got out from under it");
            yield return GoTo(() => eagle.X - 1f);
            yield return Face(1f);
            int health = eagle.Health;
            bot.Attack = true;
            yield return WaitUntil(() => eagle.Health < health, 1.5f);
            SendAnimalsAway();

            Player.State.Inventory.Add(Log, 2);
            var first = Bring("Crow", X + 6f);
            var second = Bring("Crow", X + 7f);
            yield return WaitUntil(() => first.Mood == CreatureMood.Crouch || second.Mood == CreatureMood.Crouch, 6f);
            yield return new WaitForSeconds(0.4f);
            Capture("30_crows_shout");
            yield return WaitUntil(() => first.Mood == CreatureMood.Leap || second.Mood == CreatureMood.Leap, 3f);
            yield return new WaitForSeconds(0.25f);
            Capture("30_crow_swoops");
            yield return WaitUntil(() => Player.State.Inventory.Count(Log) < 2, 6f);
            Assert.Less(Player.State.Health, kept, "It hurts, too");
            StringAssert.Contains("off with 1 log", said);
            var thief = Object.FindObjectsByType<CreatureView>(FindObjectsSortMode.None).First(v => v.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled && r.name == "Loot"));
            yield return new WaitForSeconds(0.35f);
            Capture("30_crow_with_loot");
            Assert.IsTrue(thief.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled && r.sprite == Log.icon), "In plain sight");
            SendAnimalsAway();

            // The wind brings one, and a blow stops it.
            Player.State.Inventory.Clear();
            var weed = Bring("Tumbleweed", X + 7f);
            yield return Face(1f);
            yield return WaitUntil(() => weed.X < X + 3f, 8f);
            Capture("30_tumbleweed");
            yield return WaitUntil(() => weed.X < X + 1.1f, 4f);
            bot.Attack = true;
            yield return WaitUntil(() => weed.Health <= 0, 1.5f);
            Capture("30_tumbleweed_hit");
            SendAnimalsAway();
            yield return new WaitForSeconds(7f);
            Assert.AreEqual(0f, run.Audio.Fight, "And quiet again");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator NewManagerLeavesTheFireAlone()
        {
            yield return Begin("Miner", _ => TestJourney.KeepEraserAway(run));
            SendAnimalsAway();
            var manager = Hire("Manager");
            manager.State.Inventory.Add(Log, 4);
            run.Session.Storage.Add(Log, 4);
            yield return new WaitForSeconds(12f);
            Assert.AreEqual(0f, run.Session.Train.Fuel, "That is somebody else's job");
        }

        [UnityTest, Timeout(170000)]
        public IEnumerator EveryBiomeLooksItsPart()
        {
            string before = "";
            for (int i = 1; i <= 4; i++)
            {
                string name = "";
                yield return Begin("Hunter", j =>
                {
                    var here = j.biomes[i];
                    name = here.displayName;
                    j.biomes = new[] { here, j.biomes[i % 4 + 1] };
                    j.firstStretch = 3;
                    j.places = new PlaceDefinition[0];
                });
                Assert.AreNotEqual(before, name);
                before = name;
                Assert.AreEqual(name, run.Session.BiomeAt(X).displayName);
                string said = "";
                run.Message += message => said += message;
                yield return LeaveTrain();
                Player.PlaceAt(new Vector2(13f, 0.8f));
                yield return new WaitForSeconds(3f);
                var air = Object.FindFirstObjectByType<Atmosphere>();
                Assert.Greater(air.FleckCount, 10, "Something is in the air");
                Assert.AreEqual(run.Session.BiomeAt(X), run.Audio.MusicOf);
                Capture("15_biome_" + name);
                float gust = 0f;
                int visitors = 0;
                Time.timeScale = 5f;
                for (int shot = 0; shot < 4; shot++)
                {
                    SendAnimalsAway();
                    for (float end = Time.time + 9f; Time.time < end;)
                    {
                        yield return null;
                        gust = Mathf.Max(gust, air.Gust);
                        visitors = Mathf.Max(visitors, air.VisitorCount);
                    }
                    Capture($"15_biome_{name}_{shot}");
                }
                Time.timeScale = 1f;
                Assert.AreEqual(run.Session.BiomeAt(X).gusts, gust > 0.5f, "Gusts belong to the mountains");
                Assert.Greater(visitors, 0, "Somebody passes by");
                if (i > 1) continue;
                // Over the border, past the station.
                yield return Station(TrainStation.Kind.Lever);
                Time.timeScale = 4f;
                yield return Drive(78f);
                Time.timeScale = 1f;
                yield return WaitUntil(() => said.Contains(run.Session.BiomeAt(80f).arrival) || X < 72f, 1f);
                yield return new WaitForSeconds(3f);
                StringAssert.Contains(run.Session.BiomeAt(80f).arrival, said);
                Capture("15_border");
            }
        }

        /// <summary>Runs the train up to there, mending whatever is in the way.</summary>
        private IEnumerator Drive(float to)
        {
            var session = run.Session;
            var train = session.Train;
            float scale = Time.timeScale;
            Time.timeScale = Mathf.Max(4f, scale);
            train.Repair();
            for (float deadline = Time.time + 300f; train.FrontX < to;)
            {
                Assert.Less(Time.time, deadline, "Never got there");
                Assert.IsFalse(session.IsOver);
                train.AddFuel(60f);
                if (session.NextBreak() is { } gap)
                {
                    foreach (var item in session.Balance.trackRepairCost)
                        Player.State.Inventory.Add(item.resource, Mathf.Max(0, item.amount - Player.State.Inventory.Count(item.resource)));
                    Player.State.Restore(9, 9);
                    session.TryRepairTrack(Player.State, gap);
                }
                if (session.NextWeakBridge() is { } bridge) session.ApplyPlace(bridge.Id, (int)PlaceStage.Used);
                if (train.Notch < 2) train.SetNotch(2);
                yield return null;
            }
            train.SetNotch(0);
            yield return WaitUntil(() => train.Speed == 0f, 10f);
            Time.timeScale = scale;
        }

        private IEnumerator Visit(StationStand.Kind kind, int offer)
        {
            var stand = Object.FindObjectsByType<StationStand>(FindObjectsSortMode.None)
                .First(s => s.StandKind == kind && s.Offer == offer);
            Player.PlaceAt(new Vector2(stand.transform.position.x, 0.8f));
            yield return new WaitForSeconds(1.2f);
            Assert.AreSame(stand, Player.Target);
        }

        private int broughtId = 90000;

        private Creature Bring(string animal, float x, float y = 0f)
        {
            var kinds = run.Session.CreatureKinds.ToList();
            int kind = kinds.FindIndex(c => c.displayName == animal);
            int id = broughtId++;
            run.Session.ApplyCreature(new CreatureSnapshot
            {
                Id = id, Kind = (byte)kind, Health = (byte)kinds[kind].maxHealth, Facing = -1, X = x, Y = y
            });
            return run.Session.FindCreature(id);
        }

        private void SendAnimalsAway()
        {
            foreach (var creature in run.Session.Creatures.ToArray()) run.Session.ApplyCreatureGone(creature.Id);
        }

        private CharacterView View => Player.GetComponentInChildren<CharacterView>();

        private GatherNode Nearest(string node) => Object.FindObjectsByType<GatherNode>(FindObjectsSortMode.None)
            .Where(n => n.name == node && n.IsAvailable)
            .OrderBy(n => Mathf.Abs(n.transform.position.x - X)).First();

        private IEnumerator Harvest(string node)
        {
            yield return LeaveTrain();
            var target = Nearest(node);
            float x = target.transform.position.x;
            float side = Mathf.Sign(X - x);
            yield return GoTo(() => x + side * target.State.Definition.reach * 0.75f);
            yield return Face(-side);
            var state = target.State;
            for (int tap = 1; tap <= state.Definition.TotalDrops; tap++)
            {
                Assert.AreSame(target, Player.Target);
                yield return Tap();
                yield return WaitUntil(() => state.Taken == tap, 3f);
                yield return new WaitForSeconds(0.5f);
            }
            Assert.IsTrue(state.IsDepleted);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(target.IsAvailable && target.State == state, "An empty node is gone");
            // Sweep up loot that bounced away.
            yield return GoTo(() => x - 1.5f);
            yield return GoTo(() => x + 1.5f);
        }

        private IEnumerator Face(float direction)
        {
            bot.Move = direction * 0.15f;
            yield return new WaitForSeconds(0.06f);
            bot.Move = 0f;
            yield return new WaitForSeconds(0.1f);
        }

        private IEnumerator LeaveTrain()
        {
            while (Player.IsOnTrain)
            {
                bot.Down = true;
                yield return new WaitForSeconds(0.9f);
            }
        }

        private IEnumerator Station(TrainStation.Kind kind, bool expectPrompt = true)
        {
            var station = run.Train.Station(kind);
            for (int i = 0; i < 4; i++)
            {
                float climb = station.transform.position.y - Player.transform.position.y;
                if (Mathf.Abs(climb) < 0.6f) break;
                if (climb > 0f)
                {
                    yield return GoTo(() => Mathf.Clamp(station.transform.position.x, run.Session.Train.RearX + 0.5f, run.Session.Train.RearX + 2.5f));
                    bot.Jump = true;
                }
                else bot.Down = true;
                yield return new WaitForSeconds(1.4f);
            }
            yield return GoTo(() => station.transform.position.x);
            yield return null;
            if (expectPrompt) Assert.AreSame(station, Player.Target, "Expected to target " + kind);
        }

        private IEnumerator GoTo(Func<float> x)
        {
            float deadline = Time.time + 20f;
            while (Mathf.Abs(x() - X) > 0.12f)
            {
                Assert.Less(Time.time, deadline, "Bot got stuck");
                bot.Move = Mathf.Clamp((x() - X) * 1.5f, -1f, 1f);
                yield return null;
            }
            bot.Move = 0f;
            yield return new WaitForSeconds(0.1f);
        }

        private IEnumerator Tap()
        {
            bot.Interact = true;
            yield return null;
            bot.Interact = false;
            yield return null;
        }

        private IEnumerator HoldUntil(Func<bool> done)
        {
            bot.InteractHeld = true;
            yield return WaitUntil(done, 12f);
            bot.InteractHeld = false;
        }

        private IEnumerator WaitUntil(Func<bool> done, float seconds, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            float deadline = Time.time + seconds;
            while (!done())
            {
                if (Time.time >= deadline)
                {
                    Capture("timeout_" + line);
                    Assert.Fail($"Timed out, line {line}. At {Player.Position}, {string.Join(", ", run.Session.Creatures.Select(c => $"{c.Definition.displayName} {c.X - X:0.0} {c.Y:0.0} {c.Mood}"))}"
                        + string.Join(", ", run.Agents.Select(a => $" | {a.State.Class.displayName} {a.Position} train {a.IsOnTrain}"))
                        + " | nodes " + string.Join(", ", run.Session.Nodes.Where(n => !n.IsDepleted).Select(n => $"{n.Definition.displayName} {n.X - X:0.0}"))
                        + $" | train {run.Session.Train.RearX:0.0} to {run.Session.Train.FrontX:0.0}, eraser {run.Session.Eraser.X:0.0}, notch {run.Session.Train.Notch} | stocks " + string.Join("; ", Enumerable.Range(0, run.Session.StockCount).Select(i =>
                            string.Join(" ", run.Session.Resources.Select(r => run.Session.StockAt(i).Count(r))))));
                }
                yield return null;
            }
        }

        /// <summary>Saves a frame when CHALK_CAPTURE_DIR is set; does nothing otherwise.</summary>
        private void Capture(string name)
        {
            string folder = Environment.GetEnvironmentVariable("CHALK_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            Canvas.ForceUpdateCanvases();
            Camera.main.Render();
            RenderTexture.active = screen;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = null;
            Object.Destroy(image);
        }
    }
}
