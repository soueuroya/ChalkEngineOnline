using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>
    /// Plays a hired hand through the same controls a person has. Gathers what it is good at while the train stands,
    /// brings it aboard, keeps the fire going, mends broken track, defends itself, and is always back before the train leaves.
    /// </summary>
    public sealed class HandBrain : IPlayerInput
    {
        /// <summary>How far from the train it goes.</summary>
        private const float Range = 15f;
        private const float EraserMargin = 9f;
        private const float LowFuel = 0.35f;
        private const float Patience = 7f;
        private const float HalfBody = 0.75f;

        private readonly RunController run;
        private readonly PlayerAgent agent;
        private readonly Dictionary<int, float> avoid = new Dictionary<int, float>();
        private float nextPress;
        private int job = -1;
        private float jobSince;

        public HandBrain(RunController run, PlayerAgent agent)
        {
            this.run = run;
            this.agent = agent;
        }

        public float Move { get; private set; }
        public float Climb { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool DownPressed { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool InteractHeld { get; private set; }
        public bool SecondaryPressed => false;
        public bool EatPressed { get; private set; }
        public bool DropPressed => false;
        public bool AttackPressed { get; private set; }
        public bool SwitchPressed => false;
        public int SlotPressed { get; private set; } = -1;
        public int SlotScroll => 0;

        private float X => agent.Position.x;
        private RunSession Session => run.Session;

        /// <summary>Decides on this frame's controls.</summary>
        public void Think()
        {
            Move = Climb = 0f;
            JumpPressed = DownPressed = InteractPressed = InteractHeld = EatPressed = AttackPressed = false;
            SlotPressed = -1;
            if (Session.IsOver || agent.State.IsErased) return;
            if (agent.IsInSecret && LeaveSecret()) return;
            if (Defend()) return;
            Eat();

            var train = Session.Train;
            bool leaving = train.Speed > 0.05f || train.Notch > 0 || X < Session.Eraser.X + EraserMargin;
            if (!leaving && (Mend() || Collect() || Hunt() || Gather())) return;
            if (!Board()) return;
            if (!StokeFire() && !Unload()) Rest();
        }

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
            if (place == null || !place.FindWayOut(feet, out var way)) return false;
            if (Walk(way.X, 0.2f)) Climb = feet < 0f ? 1f : -1f;
            return true;
        }

        private bool Defend()
        {
            if (agent.IsOnTrain) return false;
            foreach (var creature in Session.Creatures)
            {
                if (!creature.Definition.IsHostile || Mathf.Abs(creature.Y - agent.Position.y + HalfBody) > 1.5f) continue;
                float away = creature.X - X;
                if (Mathf.Abs(away) > (agent.State.Class.canShoot ? 8f : 2.2f)) continue;
                Face(away);
                AttackPressed = true;
                return true;
            }
            return false;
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
            var gap = Session.NextBreak();
            if (gap != null && gap.X < Session.FrontierX && gap.X - Session.Train.FrontX < Range && Session.CanRepairTrack(agent.State, gap).Success)
                return Hold(gap.X + 1.9f, gap.X + 0.6f, target => target is BrokenTrack);
            var train = Session.Train;
            if (train.Health > 2 || !agent.State.Class.IsSpecialty(ActionKind.RepairTrain) || !Session.CanRepairTrain(agent.State).Success) return false;
            float front = run.Train.Station(TrainStation.Kind.Repair).transform.position.x;
            return Hold(front + 0.5f, front, target => target is TrainStation { StationKind: TrainStation.Kind.Repair });
        }

        private bool Hold(float stand, float work, System.Predicate<Interactable> right)
        {
            if (!StepDown() || !Walk(stand, 0.25f)) return true;
            if (agent.Target != null && right(agent.Target)) InteractHeld = true;
            else Face(work - X);
            return true;
        }

        /// <summary>Loot that lies around the train.</summary>
        private bool Collect()
        {
            LooseItem best = null;
            float nearest = 6f;
            foreach (var item in Session.Items)
            {
                float away = Mathf.Abs(item.X - X);
                if (item.Dropped || away >= nearest || item.Y < RunSession.Underground || item.Y > 3f || IsAvoided(~item.Id)
                    || !IsNearTrain(item.X) || !Session.CanPickUp(agent.State, item).Success) continue;
                nearest = away;
                best = item;
            }
            if (best == null || !Begin(~best.Id) || !StepDown()) return best != null;
            // It may have rolled on a little, so walk across.
            float goal = best.X + Mathf.Sin(Time.time * 3f) * 0.8f;
            Walk(goal, 0.1f);
            return true;
        }

        private bool Hunt()
        {
            if (!agent.State.Class.canShoot) return false;
            Creature best = null;
            float nearest = 10f;
            foreach (var creature in Session.Creatures)
            {
                float away = Mathf.Abs(creature.X - X);
                if (away >= nearest || creature.Y < 0f || creature.Y > 2f || !IsNearTrain(creature.X) || !Session.CanBeHit(creature)) continue;
                nearest = away;
                best = creature;
            }
            if (best == null) return false;
            if (!StepDown()) return true;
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
                bool wanted = kind.action == ActionKind.Forage ? agent.State.Class.TakesAll(ActionKind.Forage)
                    : agent.State.Class.IsSpecialty(kind.action);
                if (!wanted || node.IsDepleted || node.X > Session.FrontierX - 1f || !IsNearTrain(node.X) || IsAvoided(node.Id)) continue;
                if (Session.IsBehindTrain(node.X) || !HasUseFor(kind.drops[0].resource)) continue;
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

        private bool HasUseFor(ResourceDefinition resource) =>
            agent.State.Inventory.HasRoomFor(resource) && (resource.IsFood
                ? agent.State.Inventory.Count(resource) < 6
                : Session.Storage.Room(resource) > agent.State.Inventory.Count(resource));

        // ---------------------------------------------------------------- aboard

        private bool StokeFire()
        {
            if (Session.Train.FuelFraction > LowFuel || Session.FindFuel(agent.State) == null) return false;
            return Tap(TrainStation.Kind.Furnace);
        }

        /// <summary>Everything but food goes to the train.</summary>
        private bool Unload()
        {
            var bag = agent.State.Inventory;
            for (int i = 0; i < bag.SlotCount; i++)
            {
                if (bag[i].IsEmpty || bag[i].Resource.IsFood || !Session.CanStore(agent.State, bag[i].Resource).Success) continue;
                if (Walk(run.Train.Station(TrainStation.Kind.LogPile).transform.position.x, 0.3f) && Ready())
                    run.Request(agent.State, new RunCommand(CommandKind.Store, Session.IndexOf(bag[i].Resource)));
                return true;
            }
            return false;
        }

        private bool Tap(TrainStation.Kind kind)
        {
            var station = run.Train.Station(kind);
            if (Walk(station.transform.position.x, 0.15f) && agent.Target == station && Ready()) InteractPressed = true;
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
                if (agent.Position.y < 2.6f) return true;
                if (agent.IsGrounded && Ready()) DownPressed = true;
                return false;
            }
            if (Walk(rear + 1.6f, 0.9f) && !agent.IsOnTrain && agent.IsGrounded && Ready()) JumpPressed = true;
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

        private bool IsNearTrain(float x) => x > Mathf.Max(Session.Train.RearX - Range, Session.Eraser.X + EraserMargin) && x < Session.Train.FrontX + Range;

        /// <summary>Not more than a few presses a second.</summary>
        private bool Ready()
        {
            if (Time.time < nextPress) return false;
            nextPress = Time.time + 0.45f;
            return true;
        }

        /// <summary>False if it has tried this for too long; then it leaves it alone for a while.</summary>
        private bool Begin(int id)
        {
            if (job != id)
            {
                job = id;
                jobSince = Time.time;
            }
            if (Time.time - jobSince < Patience) return true;
            avoid[id] = Time.time + 30f;
            job = 0;
            return false;
        }

        private bool IsAvoided(int id) => avoid.TryGetValue(id, out float until) && Time.time < until;
    }
}
