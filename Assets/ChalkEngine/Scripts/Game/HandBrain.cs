using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>
    /// Plays a hired hand through the same controls a person has. Everybody sticks to their trade:
    /// the Miner mends track and train before anything else, then mines and forges; the Lumberjack keeps the fire going and the log
    /// pile full, then saws; the Manager keeps the train moving, and forages while it stands; the Hunter hunts, fights,
    /// forages and cooks. They get out whenever the train stands, whatever stopped it, and while it rolls slowly they run ahead
    /// for whatever it has not reached yet. At full speed, only broken track and what the train is short of get anybody out.
    /// Logs go on the pile in the engine, everything else into the storage cart meant for it, or on the floor of the engine if
    /// there is no room. What lies in a kitchen, workshop or forge is worked on there.
    /// </summary>
    public sealed class HandBrain : IPlayerInput
    {
        /// <summary>How far from the train it goes.</summary>
        private const float Range = 15f;
        /// <summary>For what the train cannot do without: as far as the world is drawn.</summary>
        private const float FarRange = 26f;
        private const float EraserMargin = 9f;
        /// <summary>The Lumberjack goes to the fire from here: aboard, and from out on the line. Then it is fed until no more logs fit.</summary>
        private const float LowFuel = 0.75f, FarFuel = 0.45f, FullFuel = 0.8f;
        /// <summary>From here anything that burns will do.</summary>
        private const float DyingFire = 0.25f;
        /// <summary>Logs there should be on the train before anything else is done, and how many are worth a walk back until then.</summary>
        private const int WoodReserve = 6, FireWood = 3;
        /// <summary>Broken tracks the Miner wants to have the iron and stone for.</summary>
        private const int SpareRepairs = 2;
        /// <summary>Seconds the train may stand for no reason before the Manager drives on: with everybody aboard, with the player
        /// out on the line, and at a station.</summary>
        private const float ShortStop = 15f, WorkStop = 30f, StationStop = 45f;
        private const float Patience = 7f;
        /// <summary>Animals have to be walked up to, along the whole train if need be.</summary>
        private const float HuntingPatience = 16f;
        /// <summary>From here an arrow finds its mark.</summary>
        private const float ShootingDistance = 7.5f;
        private const float HalfBody = 0.75f;
        /// <summary>Carried of one kind at a time when there is no storage cart to bring it to.</summary>
        private const int Handful = 5;
        /// <summary>Logs the Lumberjack brings home at a time, as long as the fire can wait.</summary>
        private const int Armful = 6;
        /// <summary>On the floor of the train, on top of what the stores hold, before the Lumberjack stops cutting.</summary>
        private const int Overflow = 20;
        /// <summary>Lumberjack and Miner keep this much of one kind of food on them.</summary>
        private const int Snacks = 2;
        /// <summary>Between two floors of the engine.</summary>
        private const float UpperDeck = 2.6f;
        /// <summary>The Manager stops the train this far before broken track.</summary>
        private const float SafeDistance = 2f;
        /// <summary>On foot, a little slower than it really is.</summary>
        private const float SecondsPerMetre = 0.22f;
        /// <summary>What it takes to get off the train and to empty a tree or a rock.</summary>
        private const float WorkSeconds = 2.5f;
        /// <summary>Where goods are put down: on the upper floor of the engine, in front of the lever.</summary>
        private const float FirstPile = 3.7f, NextPile = 0.45f;
        private const int Piles = 6;

        /// <summary>Creatures are numbered from here among the jobs.</summary>
        private const int Prey = 1 << 28;
        /// <summary>Getting together what a repair takes.</summary>
        private const int Kit = 1 << 29;

        private readonly RunController run;
        private readonly PlayerAgent agent;
        private readonly Dictionary<int, float> avoid = new Dictionary<int, float>();
        private float nextPress;
        private int job = -1;
        private float jobSince;
        /// <summary>When it last worked on that. After a while it counts as a new job.</summary>
        private float jobSeen;
        /// <summary>What it takes to get there.</summary>
        private float jobWay;
        private float nextPull;
        /// <summary>What stopped the train, until it is on its way again.</summary>
        private TrackBreak heldBy;
        /// <summary>The notch to go back to, and the one the Manager is moving the lever to, or -1.</summary>
        private int cruise = 1, wanted = -1;
        private bool hurrying;
        private bool toldOfStop, toldOfHurry, toldOfStart;
        /// <summary>The broken track the Manager slowed down for, so that somebody can run ahead and mend it in time.</summary>
        private TrackBreak slowedFor;
        /// <summary>The Manager has slowed down so that the Miner can mend the train.</summary>
        private bool slowedToMend;
        /// <summary>The Manager has slowed down for a weak bridge.</summary>
        private bool slowedToCross;
        /// <summary>When the train last moved.</summary>
        private float movedAt;
        /// <summary>The train stands, and there is time to get out.</summary>
        private bool isHalted;
        /// <summary>The train is on its way, so only what lies ahead of it can be reached.</summary>
        private bool isRolling;
        /// <summary>The Lumberjack is filling up the fire.</summary>
        private bool isStoking;

        public HandBrain(RunController run, PlayerAgent agent)
        {
            this.run = run;
            this.agent = agent;
            // Somebody may just have stopped the train and switched. That counts from now on.
            movedAt = Time.time;
        }

        public float Move { get; private set; }
        public float Climb { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool JumpHeld => true;
        public bool DownPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool InteractHeld { get; private set; }
        public bool SecondaryPressed => false;
        public bool SecondaryHeld => false;
        public bool EatHeld => false;
        public bool AttackHeld => false;
        public Vector2? Cursor => null;
        public bool EatPressed { get; private set; }
        public bool DropPressed => false;
        public bool AttackPressed { get; private set; }
        public bool SwitchPressed => false;
        public int SlotPressed { get; private set; } = -1;
        public int SlotScroll => 0;

        private float X => agent.Position.x;
        private RunSession Session => run.Session;
        private bool IsHunter => agent.State.Class.canShoot;
        private bool IsMiner => agent.State.Class.IsSpecialty(ActionKind.Mine);
        private bool IsLumberjack => agent.State.Class.IsSpecialty(ActionKind.Chop);
        private bool IsManager => !IsHunter && !IsMiner && !IsLumberjack;

        /// <summary>Decides on this frame's controls.</summary>
        public void Think()
        {
            Move = Climb = 0f;
            JumpPressed = DownPressed = InteractPressed = InteractHeld = EatPressed = AttackPressed = false;
            SlotPressed = -1;
            if (Session.IsOver || agent.State.IsErased) return;
            if (agent.IsInSecret && LeaveSecret()) return;
            // Nothing keeps the Manager from the lever when the train is about to run into broken track, not even a wolf.
            if (IsManager && Session.Train.Notch > 0 && (MustBrake(Session.NextBreak()) || Session.Train.Notch > 1 && IsBridgeNear) && Drive(false)) return;
            if (Defend()) return;
            Eat();

            // It stands because of the lever, because the fire is out, or because of broken track.
            var train = Session.Train;
            bool stands = train.Speed <= 0.05f && (train.Notch == 0 || train.Fuel <= 0f || train.IsBlocked);
            isRolling = !stands;
            isHalted = stands && X > Session.Eraser.X + EraserMargin;
            if (!stands) movedAt = Time.time;
            if (IsManager && Drive(stands)) return;
            // Not without the rest of the tree.
            if (IsLumberjack && !agent.IsOnTrain && (isHalted || isRolling) && Collect()) return;
            if ((isHalted || isRolling) && StokeFire()) return;
            if (isRolling && train.Notch > 1 ? Hurry() : (isHalted || isRolling) && (Mend() || BringLogs() || Earn() || Gather())) return;
            // Once aboard, the carts are as safe as the engine.
            if (agent.IsOnTrain && (StokeFire() || Prepare() || Tidy() || Unload() || Refine())) return;
            if (Board()) Rest();
        }

        /// <summary>At full speed there is only time for what keeps the train going. Anybody on foot is still twice as fast.</summary>
        private bool Hurry() => MendTrack() || BringLogs()
            || IsShort && (Collect() || (IsMiner ? Gather(IsScarce) : Gather(null)));

        /// <summary>Animals come before anything else for the Hunter. Everybody else works on the carts, once there is enough
        /// on the train to keep it going.</summary>
        private bool Earn() => IsHunter ? Collect() || Hunt() || Refine() : IsShort && (Collect() || Gather()) || Refine() || Collect();

        // ---------------------------------------------------------------- jobs

        private bool LeaveSecret()
        {
            float feet = agent.Position.y - HalfBody;
            if (agent.IsClimbing)
            {
                Climb = feet < 0f ? 1f : -1f;
                return true;
            }
            var place = run.World.SecretAt(X);
            if (place == null || !place.FindWayOut(new Vector2(X, feet), out var way)) return false;
            if (Walk(way.X, 0.2f)) Climb = feet < 0f ? 1f : -1f;
            return true;
        }

        /// <summary>The train depends on what this one is about to do, so a wolf is not going to stop them while they can take a bite.</summary>
        private bool IsUrgent => agent.State.Health > 2 && (IsMiner ? IsBreakNear
            : IsLumberjack ? Session.Train.FuelFraction <= DyingFire
            : IsEraserClose || Session.Train.Notch == 0 && heldBy == null);

        /// <summary>Only the Hunter fights. The others run for the train, and on the train they get out of the way.</summary>
        private bool Defend()
        {
            foreach (var creature in Session.Creatures)
            {
                var kind = creature.Definition;
                if (!kind.IsHostile) continue;
                float away = creature.X - X;
                // Nobody shoots straight up.
                if (IsHunter && kind.attack == AttackStyle.Dive && Evade(creature, away)) return true;
                if (!IsHunter && kind.attack != AttackStyle.Leap)
                {
                    if (Evade(creature, away)) return true;
                    continue;
                }
                bool isAbove = IsHunter && kind.Flies && creature.Y < 7f && !Session.IsSheltered(agent.State);
                if (!isAbove && Mathf.Abs(creature.Y - agent.Position.y + HalfBody) > 1.5f) continue;
                if (Mathf.Abs(away) > (IsHunter ? 8f : agent.IsOnTrain ? 3f : 5f)) continue;
                if (!IsHunter && IsUrgent)
                {
                    if (creature.Mood == CreatureMood.Leap && Mathf.Abs(away) < 2.5f && agent.IsGrounded && agent.HoldProgress == 0f) JumpPressed = true;
                    continue;
                }
                if (!IsHunter && agent.IsOnTrain)
                {
                    // Work goes on around it, until it is about to jump.
                    if (creature.Deck == 0 || creature.Mood != CreatureMood.Crouch && creature.Mood != CreatureMood.Leap && Mathf.Abs(away) > 1f) continue;
                    Dodge(creature, away);
                    return true;
                }
                if (!IsHunter)
                {
                    Board();
                    return true;
                }
                Face(away);
                AttackPressed = true;
                return true;
            }
            return false;
        }

        /// <summary>Those that do not give chase only need a step aside, or a jump at the right moment. Work goes on otherwise.</summary>
        private bool Evade(Creature creature, float away)
        {
            float distance = Mathf.Abs(away);
            if (creature.Definition.attack == AttackStyle.Ambush)
            {
                if (agent.IsOnTrain || distance > 2.2f) return false;
                if (creature.Mood == CreatureMood.Leap && agent.IsGrounded && agent.HoldProgress == 0f) JumpPressed = true;
                if (creature.Mood != CreatureMood.Crouch) return false;
                Move = away > 0f ? -1f : 1f;
                return true;
            }
            if (creature.Definition.attack != AttackStyle.Dive || creature.Mood != CreatureMood.Crouch || distance > 1.6f || Session.IsSheltered(agent.State)) return false;
            Move = away > 0f ? -1f : 1f;
            float goal = X + Move;
            if (agent.IsOnTrain && (goal < Session.Train.RearX + 0.5f || goal > Session.Train.EngineRearX + 5.8f)) Move = -Move;
            return true;
        }

        /// <summary>Backs away as far as the train goes, and jumps over a leap.</summary>
        private void Dodge(Creature creature, float away)
        {
            float direction = away > 0f ? -1f : 1f, goal = X + direction;
            if (goal > Session.Train.RearX + 0.5f && goal < Session.Train.EngineRearX + 5.8f) Move = direction;
            if (creature.Mood == CreatureMood.Leap && agent.IsGrounded) JumpPressed = true;
        }

        private void Eat()
        {
            var state = agent.State;
            if (state.Health > 2 && state.Energy > 0) return;
            for (int i = 0; i < state.Inventory.SlotCount; i++)
            {
                if (!Session.CanEat(state, i).Success) continue;
                // Only with something to eat, or a hungry hand would never get to press anything else.
                if (!Ready()) return;
                if (agent.SelectedSlot == i) EatPressed = true;
                else SlotPressed = i;
                return;
            }
        }

        /// <summary>Broken track first, however far ahead, then the train. What is missing for either is mined before anything else.</summary>
        private bool Mend()
        {
            if (!IsMiner) return false;
            if (MendTrack() || BraceBridge()) return true;
            var train = Session.Train;
            if (train.Health >= train.MaxHealth || IsNeededForTrack()) return false;
            if (!Session.CanRepairTrain(agent.State).Success)
                return Equip(Session.Balance.trainRepairCost, true) || Equip(Session.Balance.trainRepairUpgrade, true)
                    || Mine(Session.Balance.trainRepairCost, true);
            float front = run.Train.Station(TrainStation.Kind.Repair).transform.position.x;
            return isRolling ? MendOnTheWay(front)
                : Hold(front + 0.5f, front, IsCowcatcher);
        }

        private bool MendTrack()
        {
            if (!IsMiner || !IsBreakNear) return false;
            var gap = Session.NextBreak();
            if (!Session.CanRepairTrack(agent.State, gap).Success)
                return Prepare() || Mine(Session.Balance.trackRepairCost, Session.StoresReach(gap));
            // The world ends right behind it at first. The train brings more of it.
            return Hold(Mathf.Min(gap.X + 1.9f, Session.FrontierX - 0.4f), gap.X + 0.6f, target => target is BrokenTrack);
        }

        /// <summary>With planks to spare, the train need not slow down for it.</summary>
        private bool BraceBridge()
        {
            var bridge = Session.NextWeakBridge();
            if (bridge == null || bridge.X > Session.FrontierX - 1f || bridge.Start < Session.Train.FrontX + 1f || IsBreakNear
                || !Session.CanUse(agent.State, bridge, 0).Success || IsAvoided(bridge.Id) || !Begin(bridge.Id, HuntingPatience, bridge.X)) return false;
            return Hold(bridge.X + 0.8f, bridge.X - 0.8f, target => target is PlaceView place && place.State == bridge);
        }

        private static bool IsCowcatcher(Interactable target) => target is TrainStation { StationKind: TrainStation.Kind.Repair };

        /// <summary>Runs ahead of the train, turns around, and is done by the time it has caught up.</summary>
        private bool MendOnTheWay(float front)
        {
            const float nearest = 0.95f;
            if (!StepDown()) return true;
            float ahead = X - front;
            bool ready = agent.Target != null && IsCowcatcher(agent.Target);
            if (ready && agent.HoldProgress > 0f) InteractHeld = true;
            else if (ahead < nearest) Move = 1f;
            else if (ahead > 4f) Move = -1f;
            else if (agent.Facing > 0f) Face(-1f);
            else if (ready) InteractHeld = true;
            return true;
        }

        /// <summary>Swings the pick for what a repair still takes.</summary>
        private bool Mine(ResourceAmount[] cost, bool storesCount)
        {
            bool IsMissing(ResourceDefinition resource) => System.Array.Exists(cost, item => item.resource == resource
                && (storesCount ? Session.Available(agent.State, resource) : agent.State.Inventory.Count(resource)) < item.amount);
            return Collect() || Gather(IsMissing);
        }

        /// <summary>Gets together what a break takes, even before there is one. It has to be carried there, unless the train is right
        /// in front of it.</summary>
        private bool Prepare()
        {
            if (!IsMiner) return false;
            bool storesCount = IsBreakNear && Session.StoresReach(Session.NextBreak());
            return !Has(Session.Balance.trackRepairCost, storesCount) && !Has(Session.Balance.trackRepairUpgrade, storesCount)
                && (Equip(Session.Balance.trackRepairCost, storesCount) || IsBreakNear && Equip(Session.Balance.trackRepairUpgrade, storesCount));
        }

        private bool Has(ResourceAmount[] cost, bool storesCount) =>
            storesCount ? Session.CanAfford(agent.State, cost) : RunSession.Carries(agent.State, cost);

        /// <summary>With broken track ahead, the train does not get the last of what that takes.</summary>
        private bool IsNeededForTrack()
        {
            if (!IsBreakNear) return false;
            foreach (var item in Session.TrainRepairPrice(agent.State))
                foreach (var track in Session.TrackRepairPrice(agent.State, Session.NextBreak()))
                    if (track.resource == item.resource && Session.Available(agent.State, item.resource) < item.amount + track.amount) return true;
            return false;
        }

        private bool IsBreakNear => Session.NextBreak() is { } gap && gap.X < Session.FrontierX;

        /// <summary>Fetches what is missing for a repair. False if it cannot be had, or if nothing is missing.</summary>
        /// <param name="storesCount">What is stored on the train can be used from there.</param>
        private bool Equip(ResourceAmount[] cost, bool storesCount)
        {
            ResourceDefinition next = null;
            foreach (var item in cost)
            {
                int missing = item.amount - (storesCount ? Session.Available(agent.State, item.resource) : agent.State.Inventory.Count(item.resource));
                if (missing <= 0) continue;
                int found = storesCount ? 0 : Session.Stored(item.resource);
                foreach (var loose in Session.Items)
                    if (loose.Resource == item.resource && CanFetch(loose)) found += loose.Amount;
                if (found < missing) return false;
                next ??= item.resource;
            }
            if (next == null || IsAvoided(Kit + Session.IndexOf(next)) || !Begin(Kit + Session.IndexOf(next), HuntingPatience)) return false;
            return !storesCount && TakeOut(next) || FindLoose(next) is { } pile && Fetch(pile);
        }

        /// <summary>One piece out of a store on the train.</summary>
        /// <param name="fromWork">Also what waits in a workshop.</param>
        private bool TakeOut(ResourceDefinition resource, bool fromWork = false)
        {
            for (int stock = 0; stock < Session.StockCount; stock++)
            {
                var cart = stock == 0 ? null : Session.CartKinds[stock - 1];
                if (cart != null && !(Session.Train.HasCart(cart) && (fromWork || cart.Offers(resource)))) continue;
                if (!Session.CanTake(agent.State, resource, stock).Success) continue;
                var place = cart == null ? run.Train.Station(TrainStation.Kind.LogPile).transform : run.Train.Find(cart).Station.transform;
                if (GoAboard(place.position.x, 0.4f) && Ready())
                    run.Request(agent.State, new RunCommand(CommandKind.Take, Session.IndexOf(resource), stock));
                return true;
            }
            return false;
        }

        private bool CanFetch(LooseItem item) => Session.CanPickUp(agent.State, item).Success
            && (item.Aboard || (isHalted || isRolling && IsInTime(item.X, ~item.Id)) && item.Y > RunSession.Underground && item.Y < 3f && IsNearTrain(item.X));

        /// <summary>Everything the crew has of it, piles on the floor of the train included.</summary>
        private int OnTrain(ResourceDefinition resource)
        {
            int total = Session.Available(agent.State, resource);
            foreach (var item in Session.Items)
                if (item.Aboard && item.Resource == resource) total += item.Amount;
            return total;
        }

        /// <summary>Whether the train could be left standing for want of what this one brings in: wood for the fire,
        /// or iron and stone for the next broken track and for the train itself.</summary>
        private bool IsShort
        {
            get
            {
                if (IsMiner) return System.Array.Exists(Session.Balance.trackRepairCost, item => IsScarce(item.resource));
                if (!IsLumberjack) return false;
                int wood = 0;
                foreach (var resource in Session.Resources)
                    if (resource.IsFuel) wood += OnTrain(resource);
                return wood < WoodReserve;
            }
        }

        private bool IsScarce(ResourceDefinition resource)
        {
            int wanted = 0;
            foreach (var item in Session.Balance.trackRepairCost)
                if (item.resource == resource) wanted += item.amount * SpareRepairs;
            foreach (var item in Session.Balance.trainRepairCost)
                if (item.resource == resource) wanted += item.amount * (Session.Train.MaxHealth - Session.Train.Health);
            return OnTrain(resource) < wanted;
        }

        /// <summary>The nearest pile of it, wherever somebody has put it down.</summary>
        private LooseItem FindLoose(ResourceDefinition resource)
        {
            LooseItem best = null;
            float nearest = float.PositiveInfinity;
            foreach (var item in Session.Items)
            {
                float away = Mathf.Abs(Session.PositionOf(item) - X);
                if (item.Resource != resource || away >= nearest || !CanFetch(item)) continue;
                nearest = away;
                best = item;
            }
            return best;
        }

        private bool Fetch(LooseItem item)
        {
            if (item.Aboard)
            {
                if (!GoAboard(Session.PositionOf(item), 0.4f, item.Y > 2f)) return true;
            }
            else if (!StepDown() || !Walk(item.X + Mathf.Sin(Time.time * 3f) * 0.8f, 0.6f)) return true;
            if (Ready()) run.Request(agent.State, new RunCommand(CommandKind.PickUp, item.Id));
            return true;
        }

        private bool Hold(float stand, float work, System.Predicate<Interactable> right)
        {
            if (!StepDown()) return true;
            bool between = (X - work) * (X - stand) <= 0f;
            if (agent.Target != null && right(agent.Target)) InteractHeld = true;
            else if (!between) Walk(stand, 0f);
            else if ((work - X) * agent.Facing < 0f) Face(work - X);
            // Still out of reach.
            else Walk(work, 0.1f);
            return true;
        }

        /// <summary>Works on what lies in the cart of their trade. Nothing in it, nothing to do.</summary>
        private bool Refine()
        {
            foreach (var cart in Session.Train.Carts)
            {
                if (cart.recipes.Length == 0 || !agent.State.Class.IsSpecialty(cart.action)) continue;
                int recipe = Session.FindRecipe(agent.State, cart);
                if (recipe < 0) continue;
                if (!Session.CanCraft(agent.State, cart, recipe).Success) return Unload();
                var station = run.Train.Find(cart).Station;
                if (GoAboard(station.transform.position.x, 0.2f) && agent.Target == station && Ready()) InteractPressed = true;
                return true;
            }
            return false;
        }

        /// <summary>Whether it is their business to pick this up.</summary>
        private bool IsMine(ResourceDefinition resource)
        {
            if (IsHunter) return resource.IsFood;
            if (IsMiner) return Session.ComesFrom(resource, ActionKind.Mine);
            if (IsLumberjack) return Session.ComesFrom(resource, ActionKind.Chop);
            return resource == Session.Currency || Session.ComesFrom(resource, ActionKind.Forage);
        }

        /// <summary>Loot that lies around the train.</summary>
        private bool Collect()
        {
            LooseItem best = null;
            float nearest = isRolling ? Range : 6f;
            foreach (var item in Session.Items)
            {
                float away = Mathf.Abs(item.X - X);
                if (isRolling && !IsInTime(item.X, ~item.Id)) continue;
                if (item.Dropped || away >= nearest || item.Y < RunSession.Underground || item.Y > 3f || IsAvoided(~item.Id)
                    || !IsNearTrain(item.X) || !IsMine(item.Resource)
                    || !Session.CanPickUp(agent.State, item).Success) continue;
                nearest = away;
                best = item;
            }
            if (best == null || !Begin(~best.Id, Patience, best.X) || !StepDown()) return best != null;
            // It may have rolled on a little, so walk across.
            float goal = best.X + Mathf.Sin(Time.time * 3f) * 0.8f;
            Walk(goal, 0.1f);
            return true;
        }

        /// <summary>Goes out to whatever can be hunted along the train, up to where the shot is a sure one.</summary>
        private bool Hunt()
        {
            if (!IsHunter) return false;
            Creature best = null;
            float nearest = float.PositiveInfinity;
            foreach (var creature in Session.Creatures)
            {
                float away = Mathf.Abs(creature.X - X);
                if (creature.Definition.rolls || away >= nearest || creature.Y < 0f || creature.Y > 2f || !IsNearTrain(creature.X)
                    || IsAvoided(Prey + creature.Id) || !Session.CanBeHit(creature)) continue;
                nearest = away;
                best = creature;
            }
            if (best == null || !Begin(Prey + best.Id, HuntingPatience)) return false;
            if (!StepDown() || !Walk(best.X, ShootingDistance)) return true;
            Face(best.X - X);
            AttackPressed = true;
            return true;
        }

        /// <summary>The Miner goes for what the train is short of first.</summary>
        private bool Gather() => IsMiner && Gather(IsScarce) || Gather(null);

        /// <param name="needed">Only what gives any of this, even if the bag is well filled. Null for anything there is use for.</param>
        private bool Gather(System.Predicate<ResourceDefinition> needed)
        {
            NodeState best = null;
            float nearest = float.PositiveInfinity;
            foreach (var node in Session.Nodes)
            {
                var kind = node.Definition;
                bool wanted = kind.action == ActionKind.Forage ? IsManager || IsHunter
                    : agent.State.Class.IsSpecialty(kind.action);
                if (!wanted || node.IsDepleted || node.X > Session.FrontierX - 1f || !IsNearTrain(node.X) || IsAvoided(node.Id)) continue;
                if (Session.IsBehindEngine(node.X) || !IsWanted(kind, needed) || isRolling && !IsInTime(node.X, node.Id)) continue;
                float away = Mathf.Abs(node.X - X);
                if (away >= nearest) continue;
                nearest = away;
                best = node;
            }
            if (best == null || !Begin(best.Id, Patience, best.X)) return false;
            if (!StepDown()) return true;
            float side = X < best.X ? -1f : 1f;
            if (!Walk(best.X + side * best.Definition.reach * 0.7f, 0.2f)) return true;
            if (agent.Target is GatherNode node2 && node2.State == best)
            {
                if (Ready()) InteractPressed = true;
            }
            else Face(-side);
            return true;
        }

        private bool IsWanted(GatherNodeDefinition node, System.Predicate<ResourceDefinition> needed)
        {
            if (needed == null) return HasUseFor(node.drops[0].resource);
            foreach (var drop in node.drops)
                if (needed(drop.resource) && agent.State.Inventory.HasRoomFor(drop.resource)) return true;
            return false;
        }

        private bool HasUseFor(ResourceDefinition resource)
        {
            var bag = agent.State.Inventory;
            var cart = Session.StorageFor(resource);
            if (resource.IsFuel)
                return bag.HasRoomFor(resource) && bag.Count(resource) < Armful
                    && OnTrain(resource) < Session.Storage.Capacity + Overflow + (cart == null ? 0 : Session.StockOf(cart).Capacity);
            return bag.HasRoomFor(resource)
                && bag.Count(resource) < (cart == null ? Handful : Mathf.Max(Handful, Session.StockOf(cart).Room(resource)));
        }

        // ---------------------------------------------------------------- aboard

        /// <summary>The Lumberjack's job alone. Without one, it is up to whoever plays.</summary>
        private bool StokeFire()
        {
            if (!IsLumberjack) return false;
            float fire = Session.Train.FuelFraction;
            isStoking = agent.IsOnTrain ? fire <= (isStoking ? FullFuel : LowFuel) : fire <= FarFuel && IsWorthTheWay(fire);
            if (!isStoking) return false;
            if (Session.FindFuel(agent.State) != null) return Tap(TrainStation.Kind.Furnace);
            foreach (var resource in Session.Resources)
                if (resource.IsFuel && FindLoose(resource) is { } pile) return Fetch(pile);
            // Better no planks than a train that stands.
            if (fire <= DyingFire)
                foreach (var resource in Session.Resources)
                    if (resource.IsFuel && TakeOut(resource, true)) return true;
            return false;
        }

        /// <summary>Whether to go back to the fire from out on the line: with an armful of logs, or as soon as it is about to go out.</summary>
        private bool IsWorthTheWay(float fire)
        {
            int carried = 0, aboard = 0;
            foreach (var resource in Session.Resources)
            {
                if (!resource.IsFuel) continue;
                carried += agent.State.Inventory.Count(resource);
                aboard += OnTrain(resource);
            }
            // Once it is out, two logs would only bring the next stop sooner.
            bool waits = fire <= 0f && !IsEraserClose;
            return carried >= Armful || fire <= DyingFire && (carried >= 2 && !waits || aboard > carried);
        }

        /// <summary>Goods that were put down on the train move into the store meant for them once there is one with room. Everybody
        /// sees to those of their trade, and the Manager to all of them.</summary>
        private bool Tidy()
        {
            foreach (var item in Session.Items)
            {
                if (!item.Aboard || !IsManager && !IsMine(item.Resource) || IsAvoided(~item.Id)
                    || agent.State.Inventory.Count(item.Resource) + item.Amount <= Kept(item.Resource) || !Session.CanPickUp(agent.State, item).Success) continue;
                var cart = Session.StorageFor(item.Resource);
                int room = (item.Resource.IsFuel ? Session.Storage.Room(item.Resource) : 0) + (cart == null ? 0 : Session.StockOf(cart).Room(item.Resource));
                // No use in picking up more than there is room for.
                if (room - agent.State.Inventory.Count(item.Resource) >= Mathf.Min(item.Amount, Handful) && Begin(~item.Id, HuntingPatience)) return Fetch(item);
            }
            return false;
        }

        /// <summary>How much of it stays in the bag. Lumberjack and Miner keep a bite to eat, and the Miner always has on them what the
        /// next broken track takes, and a damaged train.</summary>
        private int Kept(ResourceDefinition resource)
        {
            if (resource.IsFood) return IsHunter || IsManager || resource != Snack ? 0 : Snacks;
            if (!IsMiner) return 0;
            int kept = 0;
            foreach (var item in Session.Balance.trackRepairCost)
                if (item.resource == resource) kept += item.amount;
            if (Session.Train.Health < Session.Train.MaxHealth)
                foreach (var item in Session.TrainRepairPrice(agent.State))
                    if (item.resource == resource) kept += item.amount;
            if (IsBreakNear)
                foreach (var item in Session.TrackRepairPrice(agent.State, Session.NextBreak()))
                    if (item.resource == resource) kept = Mathf.Max(kept, item.amount);
            return kept;
        }

        /// <summary>The first food in the bag. More than that would only take the place of what they are out for.</summary>
        private ResourceDefinition Snack
        {
            get
            {
                var bag = agent.State.Inventory;
                for (int i = 0; i < bag.SlotCount; i++)
                    if (!bag[i].IsEmpty && bag[i].Resource.IsFood) return bag[i].Resource;
                return null;
            }
        }

        private bool IsKept(ResourceDefinition resource) => agent.State.Inventory.Count(resource) <= Kept(resource);

        /// <summary>Logs belong on the pile in the engine, next to the fire. The Lumberjack takes them there before going on.</summary>
        private bool BringLogs()
        {
            if (!IsLumberjack) return false;
            var bag = agent.State.Inventory;
            for (int i = 0; i < bag.SlotCount; i++)
            {
                if (bag[i].IsEmpty || !bag[i].Resource.IsFuel) continue;
                int enough = agent.IsOnTrain ? 1 : Session.Stored(bag[i].Resource) < WoodReserve && Session.Train.Fuel > 0f ? FireWood : Armful;
                return bag.Count(bag[i].Resource) >= enough && Stow(i);
            }
            return false;
        }

        /// <summary>Puts away everything there is no need to carry.</summary>
        private bool Unload()
        {
            var bag = agent.State.Inventory;
            for (int i = 0; i < bag.SlotCount; i++)
                if (!bag[i].IsEmpty && !IsKept(bag[i].Resource)) return Stow(i);
            return false;
        }

        /// <summary>Logs go on the pile in the engine and the rest into the storage cart meant for it. What does not fit lies on the floor of
        /// the engine.</summary>
        private bool Stow(int slot)
        {
            var resource = agent.State.Inventory[slot].Resource;
            var cart = Session.StorageFor(resource);
            int stock = 0;
            Vector2 place = run.Train.Station(TrainStation.Kind.LogPile).transform.position;
            if (!resource.IsFuel || !Session.CanStore(agent.State, resource).Success)
            {
                stock = cart == null ? 0 : Session.StockIndex(cart);
                if (cart == null || !Session.CanStore(agent.State, resource, stock).Success) return PutDown(slot);
                place = run.Train.Find(cart).Station.transform.position;
            }
            if (GoAboard(place.x, 0.4f) && Ready())
                run.Request(agent.State, new RunCommand(CommandKind.Store, Session.IndexOf(resource), stock, agent.State.Inventory.Count(resource) - Kept(resource)));
            return true;
        }

        /// <summary>Where the rest of it lies already, or else on a free spot.</summary>
        private bool PutDown(int slot)
        {
            var resource = agent.State.Inventory[slot].Resource;
            float spot = -1f;
            foreach (var item in Session.Items)
                if (item.Aboard && item.Resource == resource && item.Y > 2f && item.X >= FirstPile - 0.3f) spot = item.X;
            for (int i = 0; i < Piles && spot < 0f; i++)
            {
                float free = FirstPile + i * NextPile;
                foreach (var item in Session.Items)
                    if (item.Aboard && item.Y > 2f && Mathf.Abs(item.X - free) < NextPile * 0.6f) free = -1f;
                spot = free;
            }
            if (spot < 0f) spot = FirstPile + Session.IndexOf(resource) % Piles * NextPile;
            if (GoAboard(Session.Train.EngineRearX + spot, 0.12f, true) && Ready())
                run.Request(agent.State, new RunCommand(CommandKind.Drop,
                    RunSession.Address(Mathf.Min(agent.State.Inventory[slot].Amount, agent.State.Inventory.Count(resource) - Kept(resource)), slot), X, agent.Position.y));
            return true;
        }

        /// <summary>
        /// Stands at the lever while the train rolls. Slows down for broken track so that it can be mended before the train is there,
        /// stops if it is not, and gets going again once it is. Hurries when the eraser comes close. When somebody else has stopped
        /// the train, they get some time before it goes on.
        /// </summary>
        private bool Drive(bool stands)
        {
            int step = PlanAhead();
            if (stands && step <= 0) return false;
            if (!agent.IsOnTrain)
            {
                Board();
                return true;
            }
            if (step == 0 && !IsBreakNear && !IsBridgeNear && !IsEraserClose && (Unload() || Tidy())) return true;
            var lever = run.Train.Station(TrainStation.Kind.Lever);
            if (Walk(lever.transform.position.x + 0.5f, 0.3f) && agent.Position.y < UpperDeck && agent.IsGrounded && Ready()) JumpPressed = true;
            if (step == 0 || Vector2.Distance(agent.Position, lever.transform.position) > 1.6f || Time.time < nextPull) return true;
            nextPull = Time.time + 0.15f;
            run.Request(agent.State, new RunCommand(CommandKind.Shift, step));
            Explain(step);
            return true;
        }

        private bool IsEraserClose => Session.Eraser.IsActive && Session.EraserGap < Session.Balance.eraserWarningGap;

        /// <summary>Whether it takes all of the road that is left to get to the lever and to come to a stop.</summary>
        private bool MustBrake(TrackBreak gap)
        {
            if (gap == null) return false;
            var train = Session.Train;
            float braking = train.Speed * train.Speed / (2f * Session.Balance.trainAcceleration);
            float way = Mathf.Abs(run.Train.Station(TrainStation.Kind.Lever).transform.position.x - X);
            return gap.X - train.FrontX <= braking + train.Speed * (0.4f + way * SecondsPerMetre) + SafeDistance;
        }

        /// <summary>A bridge that needs a slow train, close enough that it is time to walk to the lever, or below the train.</summary>
        private bool IsBridgeNear
        {
            get
            {
                var bridge = Session.NextWeakBridge();
                if (bridge == null) return false;
                float way = Mathf.Abs(run.Train.Station(TrainStation.Kind.Lever).transform.position.x - X);
                return bridge.Start - Session.Train.FrontX <= Session.Train.Speed * (1.5f + way * SecondsPerMetre) + SafeDistance;
            }
        }

        /// <summary>One notch up or down, or 0 to leave the lever alone.</summary>
        private int PlanAhead()
        {
            var train = Session.Train;
            var gap = Session.NextBreak();
            float ahead = gap == null ? float.PositiveInfinity : gap.X - train.FrontX;
            if (train.IsBlocked && gap != null) heldBy = gap;
            if (MustBrake(gap))
            {
                wanted = -1;
                if (train.Notch == 0) return 0;
                if (heldBy != gap && slowedFor != gap && !hurrying) cruise = train.Notch;
                heldBy = gap;
                return -1;
            }

            // Not worth it for the last few steps up to broken track.
            if (IsEraserClose && ahead > SafeDistance + 3f)
            {
                if (!hurrying && train.Notch > 0) cruise = train.Notch;
                hurrying = true;
                wanted = train.MaxNotch;
            }
            else if (hurrying && Session.EraserGap > Session.Balance.eraserWarningGap * 2f)
            {
                hurrying = false;
                if (train.Notch > cruise) wanted = cruise;
            }
            else if (!hurrying && gap != null && gap.X < Session.FrontierX && slowedFor != gap && train.Notch > 1)
            {
                cruise = train.Notch;
                slowedFor = gap;
                wanted = 1;
            }
            else if (slowedFor != null && slowedFor.IsRepaired)
            {
                if (train.Notch == 1 && !hurrying) wanted = cruise;
                slowedFor = null;
            }
            if (!CanMinerMend)
            {
                if (slowedToMend && slowedFor == null && train.Notch == 1 && !hurrying) wanted = cruise;
                slowedToMend = false;
            }
            else if (!slowedToMend && !hurrying && wanted < 0 && train.Notch > 1
                && !(Session.Eraser.IsActive && Session.EraserGap < Session.Balance.eraserWarningGap * 2f))
            {
                // Once for all of the damage. Whoever pushes the lever forward again has the last word.
                cruise = train.Notch;
                slowedToMend = true;
                wanted = 1;
            }
            if (heldBy != null && heldBy.IsRepaired && !IsEraserClose)
            {
                if (train.Notch == 0) wanted = cruise;
                if (train.Notch > 0 || wanted > 0) heldBy = null;
            }
            if (train.Notch == 0 && heldBy == null && wanted < 0 && Time.time - movedAt > Patient)
            {
                // Right in front of broken track there is nowhere to go until it is mended.
                if (ahead > SafeDistance + 3f) wanted = cruise;
                else heldBy = gap;
            }
            if (IsBridgeNear)
            {
                if (train.Notch > 1)
                {
                    if (!hurrying && !slowedToCross) cruise = train.Notch;
                    slowedToCross = true;
                }
                if (train.Notch > 1 || wanted > 1) wanted = 1;
            }
            else if (slowedToCross)
            {
                slowedToCross = false;
                if (train.Notch == 1 && slowedFor == null && !slowedToMend) wanted = cruise;
            }
            int step = wanted < 0 ? 0 : System.Math.Sign(wanted - train.Notch);
            if (step != 0 && Session.CanShift(step).Success) return step;
            wanted = -1;
            return 0;
        }

        /// <summary>Whether the train is damaged, and a hired Miner has what it takes to do something about it.</summary>
        private bool CanMinerMend
        {
            get
            {
                if (Session.Train.Health >= Session.Train.MaxHealth) return false;
                foreach (var hand in run.Agents)
                    if (!hand.IsLocal && hand.State.Class.repairSpeed > 1f && Session.CanRepairTrain(hand.State).Success) return true;
                return false;
            }
        }

        /// <summary>How long the train may stand here.</summary>
        private float Patient
        {
            get
            {
                var player = run.LocalPlayer;
                if (player == null || player.IsOnTrain) return ShortStop;
                foreach (var station in Session.Stations)
                    if (player.Position.x > station.StartX && player.Position.x < station.EndX) return StationStop;
                return WorkStop;
            }
        }

        /// <summary>Said once, so that nobody wonders who touched the lever.</summary>
        private void Explain(int step)
        {
            if (step < 0 && heldBy != null && !toldOfStop)
            {
                toldOfStop = true;
                run.Notify("The Manager stops the train: broken track ahead");
            }
            if (step > 0 && !hurrying && !toldOfStart && Session.Train.Notch == 1)
            {
                toldOfStart = true;
                run.Notify("The Manager drives on. All aboard!");
            }
            if (step < 0 || !hurrying || toldOfHurry) return;
            toldOfHurry = true;
            run.Notify("The Manager speeds up: the eraser is close");
        }

        private bool Tap(TrainStation.Kind kind)
        {
            var station = run.Train.Station(kind);
            if (GoAboard(station.transform.position.x, 0.15f) && agent.Target == station && Ready()) InteractPressed = true;
            return true;
        }

        private void Rest() => Walk(Session.Train.EngineRearX + 0.9f + agent.State.Id % 4 * 0.8f, 0.4f);

        // ---------------------------------------------------------------- moving

        /// <summary>True once it stands on the lower floor of the engine.</summary>
        private bool Board()
        {
            float rear = Session.Train.EngineRearX;
            if (agent.IsOnTrain && X > rear)
            {
                if (agent.Position.y < UpperDeck) return true;
                if (agent.IsGrounded && Ready()) DownPressed = true;
                return false;
            }
            if (Walk(rear + 1.6f, 0.9f) && !agent.IsOnTrain && agent.IsGrounded && Ready()) JumpPressed = true;
            return false;
        }

        /// <summary>To a spot on a floor of the engine or a cart, from the ground if need be. True once it is there.</summary>
        private bool GoAboard(float x, float near, bool upper = false)
        {
            if (!agent.IsOnTrain)
            {
                // It rolls on during the jump.
                if (Walk(x + Session.Train.Speed * 0.5f, Mathf.Max(near, 0.6f)) && agent.IsGrounded && Ready()) JumpPressed = true;
                return false;
            }
            bool isUp = agent.Position.y > UpperDeck;
            if (isUp && !upper)
            {
                if (agent.IsGrounded && Ready()) DownPressed = true;
                return false;
            }
            if (!Walk(x, near) || !agent.IsGrounded) return false;
            if (isUp || !upper) return true;
            if (Ready()) JumpPressed = true;
            return false;
        }

        /// <summary>True once it stands on the ground.</summary>
        private bool StepDown()
        {
            if (!agent.IsOnTrain) return true;
            if (agent.IsGrounded && Ready()) DownPressed = true;
            return false;
        }

        private bool Walk(float x, float near)
        {
            float away = x - X;
            if (Mathf.Abs(away) <= near) return true;
            Move = Mathf.Clamp(away * 2f, -1f, 1f);
            return false;
        }

        private void Face(float direction)
        {
            if (direction * agent.Facing <= 0f) Move = Mathf.Sign(direction) * 0.15f;
        }

        /// <summary>Along the train while it stands, and only in front of it while it rolls.</summary>
        private bool IsNearTrain(float x) => x > (isRolling ? Session.Train.FrontX + 0.5f : Mathf.Max(Session.Train.RearX - Range, Session.Eraser.X + EraserMargin)) && x < Session.Train.FrontX + (IsShort || IsMiner && IsBreakNear ? FarRange : Range);

        /// <summary>Whether it gets there and finishes before the train comes by. What it has begun, it goes on with.</summary>
        private bool IsInTime(float x, int id) => job == id
            || x - Session.Train.FrontX > Session.Train.Speed * (Mathf.Abs(x - X) * SecondsPerMetre + WorkSeconds);

        /// <summary>Not more than a few presses a second.</summary>
        private bool Ready()
        {
            if (Time.time < nextPress) return false;
            nextPress = Time.time + 0.45f;
            return true;
        }

        /// <summary>False if it has tried this for too long; then it leaves it alone for a while.</summary>
        private bool Begin(int id, float patience = Patience, float x = float.NaN)
        {
            if (job != id || Time.time - jobSeen > 2f)
            {
                job = id;
                jobSince = Time.time;
                jobWay = float.IsNaN(x) ? 0f : Mathf.Abs(x - X) * SecondsPerMetre;
            }
            jobSeen = Time.time;
            if (Time.time - jobSince < patience + jobWay) return true;
            avoid[id] = Time.time + 30f;
            job = 0;
            return false;
        }

        private bool IsAvoided(int id) => avoid.TryGetValue(id, out float until) && Time.time < until;
    }
}
