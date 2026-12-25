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
            Assert.AreEqual(2, Player.State.Inventory.Count(run.Session.Balance.trainRepairCost[0].resource));
            yield return Harvest("Tree");
            Assert.AreEqual(5, Player.State.Energy, "Chopping is free for the Lumberjack");
            Capture("2_after_chopping");
            yield return Harvest("Rock");
            Assert.AreEqual(4, Player.State.Energy, "Mining costs the Lumberjack energy");

            yield return Station(TrainStation.Kind.LogPile);
            Capture("3_log_pile_before");
            yield return Tap();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(4, run.Session.Storage.Count(run.Session.Balance.trainRepairCost[0].resource));
            Capture("3_log_pile");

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
                if (run.Session.IsBehindTrain(node.transform.position.x)) Assert.IsFalse(node.IsAvailable);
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
            Player.State.Inventory.Add(run.Session.Balance.trackRepairCost[0].resource, 1);
            yield return WaitUntil(() => erased, 20f);
            bot.Move = 0f;
            Assert.IsFalse(Player.State.IsErased, "Respawns at once");
            Assert.AreEqual(0, Player.State.Inventory.Count(run.Session.Balance.trackRepairCost[0].resource));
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
            run.Session.Storage.Add(run.Session.Balance.trackRepairCost[0].resource, 1);
            run.Session.Storage.Add(run.Session.Balance.trackRepairCost[1].resource, 1);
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
            yield return Begin("Manager");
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
            var hold = session.StockOf(Cart("StorageCart"));
            Time.timeScale = 3f;
            yield return WaitUntil(() => hold.Count(Of("Plank")) == 4 && hold.Count(Of("Steel")) == 1 && hold.Count(Of("Stew")) == 1, 60f);
            Assert.Greater(session.Train.Fuel, 0f, "The Lumberjack lit the fire");
            int fuelLogs = session.Storage.Count(log);
            Capture("21_hands");
            // Then they go out, each to their own.
            yield return WaitUntil(() => hold.Count(log) > 0 && hold.Count(Of("Stone")) > 0, 90f);
            Assert.LessOrEqual(session.Storage.Count(log), fuelLogs, "No logs for the pile on the engine");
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
                if (session.NextBreak() is { } far && far.X - session.Train.FrontX > 30f || session.NextBreak() == null) session.Train.SetNotch(2);
                yield return null;
            }
            Assert.AreEqual(session.Train.MaxHealth, session.Train.Health, "Nothing was hit");
            Assert.AreEqual(0, session.Train.Notch);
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
            yield return Begin(className);
            string said = "";
            run.Message += message => said += message + "|";
            yield return ReachSecret();
            var secret = run.Session.Secrets.First();
            Assert.AreEqual("GiantTree", secret.Definition.name);
            StringAssert.Contains(secret.Definition.clue, said);
            Capture("16_tree_closed_" + className);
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
            yield return Tap();
            yield return WaitUntil(() => run.Session.Quests.Count == 1, 2f);
            yield return new WaitForSeconds(0.6f);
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

        [UnityTest, Timeout(150000)]
        public IEnumerator SecretCaveHasLadderSpidersAndTreasure()
        {
            yield return Begin("Miner", j => j.biomes = j.biomes.OrderByDescending(b => b.name == "RockyMountains").ToArray());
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
            Assert.AreEqual(0, Player.State.Erasures, "A spider is no match for a pickaxe");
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
            yield return WaitUntil(() => hand.IsOnTrain, 9f);
            Time.timeScale = 3f;
            float left = session.Train.FrontX;
            yield return WaitUntil(() =>
            {
                session.Train.AddFuel(1f);
                return session.Train.FrontX > left + 45f;
            }, 60f);
            Assert.IsTrue(hand.IsOnTrain, "Rides along");
            session.Train.SetNotch(0);
            yield return WaitUntil(() => session.Train.Speed == 0f, 10f);
            Time.timeScale = 1f;

            bot.Switch = true;
            yield return new WaitForSeconds(0.4f);
            Assert.AreSame(hand, Player);
            Assert.AreSame(bot, hand.Input);
            Assert.IsFalse(me.IsLocal);
            Capture("18_switched");
            // The one left behind goes to work and comes home when the train leaves.
            Time.timeScale = 4f;
            int before = session.Nodes.Sum(n => n.Taken);
            yield return WaitUntil(() => session.Nodes.Sum(n => n.Taken) > before || session.EraserGap < 14f, 60f);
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
            yield return Begin("Manager", j => j.firstStretch = 2);
            SendAnimalsAway();
            var session = run.Session;
            var train = session.Train;
            yield return Drive(20f);
            SendAnimalsAway();
            var iron = session.Balance.trainRepairCost[1].resource;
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

            // The other three, to see and use them all.
            for (int i = 0; i < session.CartKinds.Count; i++) session.ApplyCart(i);
            Assert.AreEqual(4, train.Carts.Count);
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
                if (cart.extraStorage > 0)
                {
                    var stock = session.StockOf(cart);
                    bag.Add(iron, 3);
                    yield return new WaitForSeconds(0.2f);
                    Capture("14_" + cart.name);
                    yield return Tap();
                    yield return WaitUntil(() => stock.Count(iron) == 3, 2f);
                    yield return new WaitForSeconds(0.5f);
                    bot.Secondary = true;
                    yield return WaitUntil(() => bag.Count(iron) == 1, 2f);
                    continue;
                }
                var recipe = cart.recipes[0];
                foreach (var input in recipe.inputs) bag.Add(input.resource, input.amount);
                yield return new WaitForSeconds(0.5f);
                Capture("14_" + cart.name);
                yield return Tap();
                yield return WaitUntil(() => bag.Count(recipe.output.resource) == recipe.output.amount, 3f);
                yield return new WaitForSeconds(0.5f);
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
                });
                Assert.AreNotEqual(before, name);
                before = name;
                Assert.AreEqual(name, run.Session.BiomeAt(X).displayName);
                string said = "";
                run.Message += message => said += message;
                yield return LeaveTrain();
                Player.PlaceAt(new Vector2(13f, 0.8f));
                yield return new WaitForSeconds(3f);
                Capture("15_biome_" + name);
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
                    foreach (var item in session.Balance.trackRepairCost) session.Storage.Add(item.resource, 1);
                    Player.State.Restore(9, 9);
                    session.TryRepairTrack(Player.State, gap);
                }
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
                        + " | stocks " + string.Join("; ", Enumerable.Range(0, run.Session.StockCount).Select(i =>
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
