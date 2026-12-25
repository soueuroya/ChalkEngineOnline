using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>
    /// Plays a hired hand through the same controls a person has. Everybody sticks to their trade:
    /// the Miner mines, mends and forges; the Lumberjack chops, saws and keeps the fire going; the Manager drives, and forages
    /// when the train stands; the Hunter hunts, fights, forages and cooks. They get out whenever the train stands, whatever stopped it,
    /// and while it rolls slowly they run ahead for whatever it has not reached yet.
    /// Goods go into the storage cart meant for them, or on a pile on the engine if there is no room. What lies in a
    /// kitchen, workshop or forge is worked on there.
    /// </summary>
    public sealed class HandBrain : IPlayerInput
    {
        /// <summary>How far from the train it goes.</summary>
        private const float Range = 15f;
        private const float EraserMargin = 9f;
        private const float LowFuel = 0.5f;
        private const float Patience = 7f;
        /// <summary>Animals have to be walked up to, along the whole train if need be.</summary>
        private const float HuntingPatience = 16f;
        /// <summary>From here an arrow finds its mark.</summary>
        private const float ShootingDistance = 7.5f;
        private const float HalfBody = 0.75f;
        /// <summary>Carried of one kind at a time when there is no storage cart to bring it to.</summary>
        private const int Handful = 5;
        /// <summary>Between two floors of the engine.</summary>
        private const float UpperDeck = 2.6f;
        /// <summary>The Manager stops the train this far before broken track.</summary>
        private const float SafeDistance = 2f;
        /// <summary>On foot, a little slower than it really is.</summary>
        private const float SecondsPerMetre = 0.3f;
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
        private float nextPull;
        /// <summary>What stopped the train, until it is on its way again.</summary>
        private TrackBreak heldBy;
        /// <summary>The notch to go back to, and the one the Manager is moving the lever to, or -1.</summary>
        private int cruise = 1, wanted = -1;
        private bool hurrying;
        private bool toldOfStop, toldOfHurry;
        /// <summary>The train stands, and there is time to get out.</summary>
        private bool isHalted;
        /// <summary>The train rolls slowly enough to run ahead of it.</summary>
        private bool isSlow;

        public HandBrain(RunController run, PlayerAgent agent)
        {
            this.run = run;
            this.agent = agent;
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
            if (IsManager && Session.Train.Notch > 0 && MustBrake(Session.NextBreak()) && Drive(false)) return;
            if (Defend()) return;
            Eat();

            // It stands because of the lever, because the fire is out, or because of broken track.
            var train = Session.Train;
            bool stands = train.Speed <= 0.05f && (train.Notch == 0 || train.Fuel <= 0f || train.IsBlocked);
            isSlow = !stands && train.Notch <= 1;
            isHalted = stands && X > Session.Eraser.X + EraserMargin;
            if (IsManager && Drive(stands)) return;
            if (isHalted && (StokeFire() || Mend() || Earn() || Gather())) return;
            if (isSlow && (StokeFire() || Earn() || Gather())) return;
            // Once aboard, the carts are as safe as the engine.
            if (agent.IsOnTrain && (StokeFire() || Prepare() || Refine() || Tidy() || Unload())) return;
            if (Board()) Rest();
        }

        /// <summary>Animals come before anything else for the Hunter, and work on the carts for everybody else.</summary>
        private bool Earn() => IsHunter ? Collect() || Hunt() || Refine() : Refine() || Collect();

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

        /// <summary>Only the Hunter fights. The others run for the train, and on the train they get out of the way.</summary>
        private bool Defend()
        {
            foreach (var creature in Session.Creatures)
            {
                if (!creature.Definition.IsHostile || Mathf.Abs(creature.Y - agent.Position.y + HalfBody) > 1.5f) continue;
                float away = creature.X - X;
                if (Mathf.Abs(away) > (IsHunter ? 8f : agent.IsOnTrain ? 3f : 5f)) continue;
                if (!IsHunter && agent.IsOnTrain)
                {
                    if (creature.Deck == 0) continue;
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
            if (state.Health > 2 && state.Energy > 0 || !Ready()) return;
            for (int i = 0; i < state.Inventory.SlotCount; i++)
            {
                if (!Session.CanEat(state, i).Success) continue;
                if (agent.SelectedSlot == i) EatPressed = true;
                else SlotPressed = i;
                return;
            }
        }

        private bool Mend()
        {
            if (!IsMiner) return false;
            var gap = Session.NextBreak();
            if (gap != null && gap.X < Session.FrontierX && gap.X - Session.Train.FrontX < Range)
            {
                if (Session.CanRepairTrack(agent.State, gap).Success)
                    return Hold(gap.X + 1.9f, gap.X + 0.6f, target => target is BrokenTrack);
                if (Prepare()) return true;
            }
            var train = Session.Train;
            if (train.Health >= train.MaxHealth || IsNeededForTrack()) return false;
            if (!Session.CanRepairTrain(agent.State).Success)
                return Equip(Session.Balance.trainRepairCost, true) || Equip(Session.Balance.trainRepairUpgrade, true);
            float front = run.Train.Station(TrainStation.Kind.Repair).transform.position.x;
            return Hold(front + 0.5f, front, target => target is TrainStation { StationKind: TrainStation.Kind.Repair });
        }

        /// <summary>Gets together what a break takes. It only has to be carried if the train has stopped too far away from it.</summary>
        private bool Prepare()
        {
            if (!IsMiner || !IsBreakNear) return false;
            bool storesCount = !isHalted || Session.StoresReach(Session.NextBreak());
            return !Has(Session.Balance.trackRepairCost, storesCount) && !Has(Session.Balance.trackRepairUpgrade, storesCount)
                && (Equip(Session.Balance.trackRepairCost, storesCount) || Equip(Session.Balance.trackRepairUpgrade, storesCount));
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
            if (IsAvoided(Kit)) return false;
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
            if (next == null || !Begin(Kit, HuntingPatience)) return false;
            return !storesCount && TakeOut(next) || FindLoose(next) is { } pile && Fetch(pile);
        }

        /// <summary>One piece out of a store on the train.</summary>
        private bool TakeOut(ResourceDefinition resource)
        {
            for (int stock = 0; stock < Session.StockCount; stock++)
            {
                var cart = stock == 0 ? null : Session.CartKinds[stock - 1];
                if (cart != null && !(Session.Train.HasCart(cart) && cart.Offers(resource))) continue;
                if (!Session.CanTake(agent.State, resource, stock).Success) continue;
                var place = cart == null ? run.Train.Station(TrainStation.Kind.LogPile).transform : run.Train.Find(cart).Station.transform;
                if (GoAboard(place.position.x, 0.4f) && Ready())
                    run.Request(agent.State, new RunCommand(CommandKind.Take, Session.IndexOf(resource), stock));
                return true;
            }
            return false;
        }

        private bool CanFetch(LooseItem item) => Session.CanPickUp(agent.State, item).Success
            && (item.Aboard || isHalted && item.Y > RunSession.Underground && item.Y < 3f && IsNearTrain(item.X));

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
            if (!StepDown() || !Walk(stand, 0.25f)) return true;
            if (agent.Target != null && right(agent.Target)) InteractHeld = true;
            else Face(work - X);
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
            float nearest = isSlow ? Range : 6f;
            foreach (var item in Session.Items)
            {
                float away = Mathf.Abs(item.X - X);
                if (isSlow && !IsInTime(item.X, ~item.Id)) continue;
                if (item.Dropped || away >= nearest || item.Y < RunSession.Underground || item.Y > 3f || IsAvoided(~item.Id)
                    || !IsNearTrain(item.X) || !IsMine(item.Resource)
                    || !Session.CanPickUp(agent.State, item).Success) continue;
                nearest = away;
                best = item;
            }
            if (best == null || !Begin(~best.Id) || !StepDown()) return best != null;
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
                if (away >= nearest || creature.Y < 0f || creature.Y > 2f || !IsNearTrain(creature.X)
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

        private bool Gather()
        {
            NodeState best = null;
            float nearest = float.PositiveInfinity;
            foreach (var node in Session.Nodes)
            {
                var kind = node.Definition;
                bool wanted = kind.action == ActionKind.Forage ? IsManager || IsHunter
                    : agent.State.Class.IsSpecialty(kind.action);
                if (!wanted || node.IsDepleted || node.X > Session.FrontierX - 1f || !IsNearTrain(node.X) || IsAvoided(node.Id)) continue;
                if (Session.IsBehindEngine(node.X) || !HasUseFor(kind.drops[0].resource) || isSlow && !IsInTime(node.X, node.Id)) continue;
                float away = Mathf.Abs(node.X - X);
                if (away >= nearest) continue;
                nearest = away;
                best = node;
            }
            if (best == null || !Begin(best.Id)) return false;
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

        private bool HasUseFor(ResourceDefinition resource)
        {
            var bag = agent.State.Inventory;
            var cart = Session.StorageFor(resource);
            return bag.HasRoomFor(resource)
                && bag.Count(resource) < (cart == null ? Handful : Mathf.Max(Handful, Session.StockOf(cart).Room(resource)));
        }

        // ---------------------------------------------------------------- aboard

        private bool StokeFire()
        {
            if (!IsLumberjack || Session.Train.FuelFraction > LowFuel) return false;
            if (Session.FindFuel(agent.State) != null) return Tap(TrainStation.Kind.Furnace);
            foreach (var resource in Session.Resources)
                if (resource.IsFuel && FindLoose(resource) is { } pile) return Fetch(pile);
            return false;
        }

        /// <summary>Goods that were put down on the train move into a storage cart once there is one with room.</summary>
        private bool Tidy()
        {
            foreach (var item in Session.Items)
            {
                if (!item.Aboard || !IsMine(item.Resource) || IsKept(item.Resource) || !Session.CanPickUp(agent.State, item).Success) continue;
                var cart = Session.StorageFor(item.Resource);
                if (cart != null && Session.StockOf(cart).Room(item.Resource) >= Mathf.Min(item.Amount, Handful)) return Fetch(item);
            }
            return false;
        }

        /// <summary>Lumberjack and Miner keep a bite to eat, and the Miner holds on to what the next repair takes.</summary>
        private bool IsKept(ResourceDefinition resource) =>
            resource.IsFood && !IsHunter && !IsManager
            || IsMiner && IsBreakNear && System.Array.Exists(Session.TrackRepairPrice(agent.State, Session.NextBreak()), item => item.resource == resource);

        /// <summary>Everything goes into the storage cart meant for it, or else on a pile on the engine. Never into the engine's own store.</summary>
        private bool Unload()
        {
            var bag = agent.State.Inventory;
            for (int i = 0; i < bag.SlotCount; i++)
            {
                if (bag[i].IsEmpty || IsKept(bag[i].Resource)) continue;
                var cart = Session.StorageFor(bag[i].Resource);
                int stock = cart == null ? 0 : Session.StockIndex(cart);
                if (cart == null || !Session.CanStore(agent.State, bag[i].Resource, stock).Success) return PutDown(i);
                if (GoAboard(run.Train.Find(cart).Station.transform.position.x, 0.4f) && Ready())
                    run.Request(agent.State, new RunCommand(CommandKind.Store, Session.IndexOf(bag[i].Resource), stock));
                return true;
            }
            return false;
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
                run.Request(agent.State, new RunCommand(CommandKind.Drop, slot, X, agent.Position.y));
            return true;
        }

        /// <summary>
        /// Stands at the lever while the train rolls. Stops it before broken track and gets it going again once that is mended,
        /// and hurries when the eraser comes close. When somebody else has stopped the train, only the eraser is a reason to go.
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
            if (step == 0 && !IsBreakNear && !IsEraserClose && Unload()) return true;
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
                if (heldBy != gap && !hurrying) cruise = train.Notch;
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
            if (heldBy != null && heldBy.IsRepaired && !IsEraserClose)
            {
                if (train.Notch == 0) wanted = cruise;
                if (train.Notch > 0 || wanted > 0) heldBy = null;
            }
            int step = wanted < 0 ? 0 : System.Math.Sign(wanted - train.Notch);
            if (step != 0 && Session.CanShift(step).Success) return step;
            wanted = -1;
            return 0;
        }

        /// <summary>Said once, so that nobody wonders who touched the lever.</summary>
        private void Explain(int step)
        {
            if (step < 0 && heldBy != null && !toldOfStop)
            {
                toldOfStop = true;
                run.Notify("The Manager stops the train: broken track ahead");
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
                if (Walk(x, near) && agent.IsGrounded && Ready()) JumpPressed = true;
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
        private bool IsNearTrain(float x) => x > (isSlow ? Session.Train.FrontX + 0.5f : Mathf.Max(Session.Train.RearX - Range, Session.Eraser.X + EraserMargin)) && x < Session.Train.FrontX + Range;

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
        private bool Begin(int id, float patience = Patience)
        {
            if (job != id)
            {
                job = id;
                jobSince = Time.time;
            }
            if (Time.time - jobSince < patience) return true;
            avoid[id] = Time.time + 30f;
            job = 0;
            return false;
        }

        private bool IsAvoided(int id) => avoid.TryGetValue(id, out float until) && Time.time < until;
    }
}
