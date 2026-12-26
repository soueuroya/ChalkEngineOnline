using System;
using ChalkEngine.Core;
using ChalkEngine.Game;
using Unity.Netcode;
using UnityEngine;

namespace ChalkEngine.Online
{
    /// <summary>
    /// One crew member as seen by all machines. Their own machine moves them, so control is never laggy;
    /// health, energy and belongings are the host's.
    /// </summary>
    public sealed class CrewLink : NetworkBehaviour, ICrewMember
    {
        private const float Snap = 4f;

        private struct Stats : INetworkSerializeByMemcpy, IEquatable<Stats>
        {
            public int Id, Class, Health, Energy, Erasures;
            public bool Erased, BetterWeapon;
            public bool Equals(Stats other) => Id == other.Id && Class == other.Class && Health == other.Health
                && Energy == other.Energy && Erasures == other.Erasures && Erased == other.Erased && BetterWeapon == other.BetterWeapon;
        }

        /// <summary>Aboard, the position is relative to the train, so that riders stand still on a moving floor.</summary>
        private struct Pose : INetworkSerializeByMemcpy, IEquatable<Pose>
        {
            public Vector2 Position;
            public float Walk, Vertical;
            public sbyte Facing;
            public bool Grounded, Aboard, Climbing, Skidding;
            public bool Equals(Pose other) => Position == other.Position && Walk == other.Walk && Vertical == other.Vertical
                && Facing == other.Facing && Grounded == other.Grounded && Aboard == other.Aboard && Climbing == other.Climbing
                && Skidding == other.Skidding;
        }

        private struct Slot : INetworkSerializeByMemcpy, IEquatable<Slot>
        {
            public int Resource, Amount;
            public bool Equals(Slot other) => Resource == other.Resource && Amount == other.Amount;
        }

        [SerializeField] private CharacterView view;

        private readonly NetworkVariable<Stats> stats = new NetworkVariable<Stats>();
        private readonly NetworkVariable<Pose> pose = new NetworkVariable<Pose>(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkList<Slot> slots;

        private CoopSession coop;
        private RunController run;
        private RunSession session;
        private PlayerAgent agent;
        private Vector2 shown;
        private bool shownAboard;
        private bool placed;
        private bool mine;

        public PlayerState State { get; private set; }
        public Vector2 Position => transform.position;
        public bool IsWalking => Mathf.Abs(pose.Value.Walk) > 0.5f;

        public bool IsAboard => mine ? agent.IsOnTrain : !placed || pose.Value.Aboard;

        private void Awake() => slots = new NetworkList<Slot>();

        public override void OnNetworkSpawn()
        {
            coop = NetworkManager.GetComponent<CoopAnchor>().Session;
            run = coop.Run;
            coop.Register(this);
            view.gameObject.SetActive(false);
            if (IsServer)
            {
                State = coop.Arriving;
                for (int i = 0; i < State.Inventory.SlotCount; i++) slots.Add(default);
                Publish();
            }
            TryBind();
        }

        public override void OnNetworkDespawn()
        {
            coop.Unregister(this);
            run.RemoveCrew(this);
            if (agent != null) agent.View.Acted -= OnActed;
            if (State != null && !mine)
            {
                State.Hurt -= OnHurt;
                State.Erased -= OnErased;
            }
            if (session != null && !mine) session.RemovePlayer(State, Position.x, Position.y);
            session = null;
        }

        public void Send(RunCommand command) => CommandRpc(command);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CommandRpc(ForceNetworkSerializeByMemcpy<RunCommand> command)
        {
            if (session == null || session != run.Session) return;
            var result = run.Perform(State, command, Position);
            if (!string.IsNullOrEmpty(result.Message)) ReplyRpc(result.Success, result.Message);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ReplyRpc(bool success, string message) =>
            run.Report(success ? ActionResult.Ok(message) : ActionResult.Fail(message));

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Owner)]
        private void ActRpc(CharacterMotion motion, float speed)
        {
            if (session == null || !view.gameObject.activeSelf) return;
            Action blow = null;
            if (motion == CharacterMotion.Hammer) blow = () => PlayerAgent.HammerBlow(run, Position, pose.Value.Facing);
            view.Act(motion, speed, blow);
        }

        private void OnActed(CharacterMotion motion, float speed) => ActRpc(motion, speed);

        /// <summary>Takes its place in the run, as soon as a guest has the run that it belongs to.</summary>
        private void TryBind()
        {
            if (session != null || !IsServer && !coop.HasRun) return;
            session = run.Session;
            if (!IsServer)
            {
                State = session.ApplyPlayer(run.Classes[stats.Value.Class], stats.Value.Id);
                ApplyState();
            }
            mine = IsOwner;
            if (mine)
            {
                if (run.LocalPlayer == null) run.Enter(State);
                agent = run.LocalPlayer;
                agent.View.Acted += OnActed;
                return;
            }
            view.gameObject.SetActive(true);
            view.SetClass(State.Class);
            view.Stepped += () => run.Audio.Play(Sound.Step, Position);
            view.Landed += () => run.Audio.Play(Sound.Land, Position);
            view.Skidded += start => PlayerAgent.SkidMarks(run, Position, pose.Value.Facing, start);
            State.Hurt += OnHurt;
            State.Erased += OnErased;
            run.AddCrew(this);
        }

        private void OnHurt()
        {
            view.Flash();
            run.Audio.Play(Sound.Hurt, Position);
        }

        /// <summary>The eraser's work is announced as a command; this is for all other ways to go.</summary>
        private void OnErased()
        {
            if (PlayerAgent.IsAtEraser(run, Position)) return;
            run.World.Dust(Position, 14);
            run.Audio.Play(Sound.Erased, Position);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            TryBind();
            if (session == null) return;
            if (IsServer) Publish();
            else ApplyState();
            if (mine) SharePose();
            else FollowPose();
        }

        private void Publish()
        {
            stats.Value = new Stats
            {
                Id = State.Id,
                Class = Array.IndexOf(run.Classes, State.Class),
                Health = State.Health,
                Energy = State.Energy,
                Erasures = State.Erasures,
                Erased = State.IsErased,
                BetterWeapon = State.HasBetterWeapon
            };
            for (int i = 0; i < slots.Count; i++)
            {
                var item = State.Inventory[i];
                var slot = item.IsEmpty ? default : new Slot { Resource = run.Session.IndexOf(item.Resource), Amount = item.Amount };
                if (!slots[i].Equals(slot)) slots[i] = slot;
            }
        }

        private void ApplyState()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var item = State.Inventory[i];
                var resource = slots[i].Amount > 0 ? session.FindResource(slots[i].Resource) : null;
                if (item.Amount != slots[i].Amount || item.Resource != resource) State.Inventory.Apply(i, resource, slots[i].Amount);
            }
            var now = stats.Value;
            State.HasBetterWeapon = now.BetterWeapon;
            State.Apply(now.Health, now.Energy, now.Erasures, now.Erased);
        }

        private void SharePose()
        {
            if (agent == null) return;
            bool aboard = agent.IsOnTrain;
            var position = agent.Position;
            if (aboard) position.x -= run.Train.transform.position.x;
            // Rounded, so that somebody standing still sends nothing.
            position = new Vector2(Mathf.Round(position.x * 100f), Mathf.Round(position.y * 100f)) / 100f;
            pose.Value = new Pose
            {
                Position = position,
                Walk = Mathf.Round(agent.WalkVelocity * 20f) / 20f,
                Vertical = Mathf.Round(agent.VerticalVelocity * 5f) / 5f,
                Facing = (sbyte)(agent.Facing < 0f ? -1 : 1),
                Grounded = agent.IsGrounded,
                Aboard = aboard,
                Climbing = agent.IsClimbing,
                Skidding = agent.IsSkidding
            };
            transform.position = agent.Position;
        }

        private void FollowPose()
        {
            var now = pose.Value;
            if (now.Facing == 0) return; // Nothing received yet.
            float train = run.Train.transform.position.x;
            if (shownAboard != now.Aboard) shown.x += now.Aboard ? -train : train;
            shownAboard = now.Aboard;

            shown.x += now.Walk * Time.deltaTime;
            if (!placed || Vector2.Distance(shown, now.Position) > Snap) shown = now.Position;
            shown = Vector2.Lerp(shown, now.Position, 1f - Mathf.Exp(-16f * Time.deltaTime));
            placed = true;
            transform.position = new Vector3(shown.x + (now.Aboard ? train : 0f), shown.y, 0f);

            if (view.gameObject.activeSelf == State.IsErased) view.gameObject.SetActive(!State.IsErased);
            if (State.IsErased) return;
            bool free = view.IsFollowingThrough || view.Motion == CharacterMotion.Eat;
            if (view.IsActing && free && (Mathf.Abs(now.Walk) > 0.5f || !now.Grounded)) view.Cancel();
            view.Tick(now.Walk, now.Vertical, now.Grounded, now.Facing, now.Climbing, now.Skidding);
        }
    }
}
