using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>One crew member in the world: movement, targeting and item use.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerAgent : MonoBehaviour, ICrewMember
    {
        private const float JumpBuffer = 0.12f;
        private const float CoyoteTime = 0.1f;
        private const float DropThroughSeconds = 0.3f;
        private const float TapBuffer = 0.35f;
        /// <summary>Between the first and the second time, and between all others, for a held key without a motion of its own.</summary>
        private const float FirstRepeat = 0.5f, NextRepeat = 0.25f;
        private const float ArrowSpeed = 13f;
        private const float HalfBody = 0.75f;
        /// <summary>Turning around below this share of full speed is just a step.</summary>
        private const float SkidFrom = 0.8f;
        /// <summary>However short the tap, a jump rises this long.</summary>
        private const float ShortestJump = 0.07f;

        [Header("Movement (feel carried over from the prototype)")]
        [SerializeField] private float runSpeed = 5.15f;
        [Tooltip("Take-off speed. Decides how high a jump goes while the key is held.")]
        [SerializeField] private float jumpSpeed = 8.8f;
        [Tooltip("Letting go of the key slows the rise to this.")]
        [SerializeField] private float cutJumpSpeed = 3.2f;
        [SerializeField] private float acceleration = 60f;
        [Tooltip("How long the feet slide when turning around at full speed.")]
        [SerializeField, Min(0.02f)] private float skidSeconds = 0.24f;
        [SerializeField] private float climbSpeed = 3.4f;

        [Header("Parts")]
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Collider2D hull;
        [SerializeField] private CharacterView view;
        [SerializeField] private LayerMask groundMask;
        [SerializeField] private LayerMask platformMask;
        [Tooltip("Floors and rock of secret places.")]
        [SerializeField] private LayerMask secretMask;

        private readonly Collider2D[] footing = new Collider2D[4];
        private readonly List<Collider2D> dropped = new List<Collider2D>();
        private RunController run;
        private float walkVelocity;
        private float facing = 1f;
        private float jumpTimer;
        private float coyoteTimer;
        private float dropTimer;
        /// <summary>Seconds since take-off, while the jump can still be cut short. Negative otherwise.</summary>
        private float rising = -1f;
        private int footingCount;
        private Interactable target;
        private int alwaysThrough;
        private float gravity;
        private SecretView.Ladder ladder;
        /// <summary>Under the surface, so the ground overhead does not count.</summary>
        private bool below;
        private bool heldRepair;
        private bool grounded;
        private float hold;
        private float tapTimer;
        private float attackTimer;
        /// <summary>The key has been held since it was pressed.</summary>
        private bool attacking, working;
        /// <summary>What the held key has been used on so far.</summary>
        private Interactable workedOn, secondOn;
        private CharacterMotion workedMotion;
        private float nextTap, nextSecond, nextBite;
        private float readyAt;
        private float erasedAskedAt = float.NegativeInfinity;

        public PlayerState State { get; private set; }
        public IPlayerInput Input { get; set; }
        /// <summary>What can be used right now. Null as soon as it is gone, even if that happens later in the same frame.</summary>
        public Interactable Target
        {
            get => target != null && target.isActiveAndEnabled && target.IsAvailable ? target : null;
            private set => target = value;
        }
        public float HoldProgress { get; private set; }
        public int SelectedSlot { get; private set; }
        public bool IsOnTrain { get; private set; }
        public Vector2 Position => transform.position;
        public CharacterView View => view;
        public float WalkVelocity => walkVelocity;
        public float VerticalVelocity => body.linearVelocity.y;
        public float Facing => facing;
        public bool IsGrounded => grounded;
        /// <summary>Digging the heels in before turning around.</summary>
        public bool IsSkidding { get; private set; }
        public bool IsAboard => IsOnTrain;
        public bool IsWalking => Mathf.Abs(walkVelocity) > 0.5f;
        public bool IsClimbing { get; private set; }
        /// <summary>On a ladder or floor of a giant tree or cave.</summary>
        public bool IsInSecret { get; private set; }
        /// <summary>The one the person at this machine is playing, as opposed to a hired hand.</summary>
        public bool IsLocal => run.LocalPlayer == this;

        private IPlayerInput Controls => run.IsMenuOpen ? NoInput.Instance : Input;
        private Vector2 Feet => new Vector2(body.position.x, body.position.y - HalfBody);

        public void Setup(RunController controller, PlayerState state, IPlayerInput input)
        {
            run = controller;
            alwaysThrough = hull.excludeLayers;
            gravity = body.gravityScale;
            State = state;
            Input = input;
            view.SetClass(state.Class);
            view.Stepped += () => run.Audio.Play(Sound.Step, transform.position);
            view.Landed += () => run.Audio.Play(Sound.Land, transform.position);
            view.Skidded += start => SkidMarks(run, Position, facing, start);
            state.Hurt += OnHurt;
            state.Erased += OnErased;
            state.Respawned += OnRespawned;
            PlaceAt(run.Train.SpawnFor(State));
        }

        private void OnDestroy()
        {
            if (State == null) return;
            State.Hurt -= OnHurt;
            State.Erased -= OnErased;
            State.Respawned -= OnRespawned;
        }

        public void PlaceAt(Vector2 position)
        {
            transform.position = position;
            body.position = position;
            body.linearVelocity = Vector2.zero;
            walkVelocity = 0f;
            IsClimbing = IsSkidding = false;
            rising = -1f;
            IsInSecret = below = position.y - HalfBody < -0.1f;
            Collide();
        }

        private void Update()
        {
            if (State == null || State.IsErased) return;
            bool active = !run.Session.IsOver;
            if (active)
            {
                // On or at a ladder, up and down belong to the ladder. Space still jumps.
                if (Controls.JumpPressed && !(Controls.Climb > 0.5f && (IsClimbing || CanClimb(1f)))) jumpTimer = JumpBuffer;
                if (Controls.DownPressed && !IsClimbing && !CanClimb(-1f)) GoDown();
                if (IsClimbing) Target = null;
                else UpdateTarget();
                UpdateItems();
            }
            else
            {
                Target = null;
            }
            view.Tick(walkVelocity, body.linearVelocity.y, grounded, facing, IsClimbing, IsSkidding);
        }

        private void FixedUpdate()
        {
            if (State == null || State.IsErased) return;
            float delta = Time.fixedDeltaTime;
            if (UpdateClimbing(delta))
            {
                if (body.position.x < run.Session.Eraser.X) GetErased();
                return;
            }
            if (below && Feet.y > -0.03f)
            {
                below = false;
                Collide();
            }
            UpdateDropThrough(delta);
            if (!IsInSecret) PassSecretFloors(delta);
            CheckFooting();

            float wanted = run.Session.IsOver ? 0f : WantedSpeed();
            bool turning = wanted * walkVelocity < 0f && Mathf.Abs(wanted) > 0.1f;
            IsSkidding = turning && grounded && (IsSkidding || Mathf.Abs(walkVelocity) >= runSpeed * SkidFrom);
            // The slide ends at a standstill; from there the usual run-up takes over.
            walkVelocity = IsSkidding ? Mathf.MoveTowards(walkVelocity, 0f, runSpeed / skidSeconds * delta)
                : Mathf.MoveTowards(walkVelocity, wanted, acceleration * delta);
            if (Mathf.Abs(wanted) > 0.1f && !IsSkidding) facing = Mathf.Sign(wanted);

            float vertical = body.linearVelocity.y;
            jumpTimer -= delta;
            coyoteTimer = grounded ? CoyoteTime : coyoteTimer - delta;
            if (jumpTimer > 0f && coyoteTimer > 0f)
            {
                vertical = jumpSpeed;
                jumpTimer = coyoteTimer = rising = 0f;
                run.Audio.Play(Sound.Jump, transform.position);
            }
            else if (rising >= 0f)
            {
                rising += delta;
                if (vertical <= cutJumpSpeed) rising = -1f;
                else if (rising >= ShortestJump && !Controls.JumpHeld)
                {
                    vertical = cutJumpSpeed;
                    rising = -1f;
                }
            }

            float carried = IsOnTrain ? run.Train.Speed : 0f;
            body.linearVelocity = new Vector2(LimitToWorld(walkVelocity + carried, delta), vertical);

            if (body.position.x < run.Session.Eraser.X) GetErased();
        }

        private bool CanClimb(float direction) => run.World.FindLadder(Feet, direction, out _);

        /// <summary>Up and down as long as the key is held. A step to the side or a jump lets go.</summary>
        private bool UpdateClimbing(float delta)
        {
            float climb = run.Session.IsOver ? 0f : Controls.Climb;
            if (!IsClimbing)
            {
                if (Mathf.Abs(climb) < 0.5f || !run.World.FindLadder(Feet, climb, out ladder)) return false;
                IsClimbing = IsInSecret = true;
                IsOnTrain = grounded = false;
                below |= ladder.Bottom < 0f;
                walkVelocity = jumpTimer = 0f;
                rising = -1f;
                IsSkidding = false;
                view.Cancel();
                Collide();
                // Left to its layers, a one-way floor goes on holding whoever already stands on it.
                if (climb < 0f) DropThrough();
            }
            bool still = Mathf.Abs(climb) < 0.5f;
            if (still && (jumpTimer > 0f || Mathf.Abs(Controls.Move) > 0.5f))
            {
                coyoteTimer = CoyoteTime;
                LetGo();
                return false;
            }
            float speed = still ? 0f : climb > 0f ? climbSpeed : -climbSpeed * 1.25f;
            float next = Feet.y + speed * delta;
            if (speed > 0f && next >= ladder.Top || speed < 0f && next <= ladder.Bottom)
            {
                body.position = new Vector2(ladder.X, (speed > 0f ? ladder.Top : ladder.Bottom) + HalfBody + 0.02f);
                body.linearVelocity = Vector2.zero;
                LetGo();
                return true;
            }
            body.linearVelocity = new Vector2(Mathf.Clamp((ladder.X - body.position.x) * 12f, -4f, 4f), speed);
            return true;
        }

        private void LetGo()
        {
            IsClimbing = false;
            if (Feet.y > -0.03f) below = false;
            Collide();
        }

        /// <summary>A ladder leads through floors, and a cave lies inside the ground.</summary>
        private void Collide()
        {
            int through = alwaysThrough;
            if (IsClimbing) through |= groundMask | platformMask | secretMask;
            else if (below) through |= groundMask;
            hull.excludeLayers = through;
            body.gravityScale = IsClimbing ? 0f : gravity;
        }

        private void GetErased()
        {
            // A guest waits for the host's answer, and only asks again if none comes.
            if (Time.time < erasedAskedAt + 0.5f) return;
            erasedAskedAt = Time.time;
            run.Request(State, new RunCommand(CommandKind.Erase));
        }

        /// <summary>Always the player's own input. Only the wind-up of a blow plants the feet, for a fraction of a second.</summary>
        private float WantedSpeed()
        {
            float move = Mathf.Clamp(Controls.Move, -1f, 1f) * runSpeed;
            if (!view.IsActing) return move;
            bool free = view.Motion == CharacterMotion.Eat || view.IsFollowingThrough;
            if (!free) return 0f;
            if (Mathf.Abs(move) > 0.1f || !grounded) view.Cancel();
            return move;
        }

        /// <summary>No walking into the undrawn world, nor into the eraser while it is still asleep.</summary>
        private float LimitToWorld(float velocity, float delta)
        {
            float next = body.position.x + velocity * delta;
            if (velocity > 0f && next > run.Session.FrontierX) return 0f;
            var eraser = run.Session.Eraser;
            if (velocity < 0f && !eraser.IsActive && next < eraser.X + eraser.Margin) return 0f;
            return velocity;
        }

        private void CheckFooting()
        {
            var bounds = hull.bounds;
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = (below ? 0 : (int)groundMask) | platformMask | (IsInSecret ? (int)secretMask : 0) };
            footingCount = gameObject.scene.GetPhysicsScene2D().OverlapBox(
                new Vector2(bounds.center.x, bounds.min.y), new Vector2(bounds.size.x * 0.9f, 0.1f), 0f, filter, footing);
            grounded = false;
            bool onTrain = false, inSecret = below;
            for (int i = 0; i < footingCount; i++)
            {
                if (dropped.Contains(footing[i])) continue;
                int layer = 1 << footing[i].gameObject.layer;
                bool platform = footing[i].usedByEffector;
                // A one-way platform only counts once the feet are at its surface.
                if (platform && (bounds.min.y < footing[i].bounds.max.y - 0.08f || body.linearVelocity.y > 0.1f)) continue;
                grounded = true;
                onTrain |= (platformMask & layer) != 0;
                inSecret |= (secretMask & layer) != 0;
            }
            // Keep the train's momentum while airborne so jumping on a moving train feels natural.
            if (!grounded) return;
            IsOnTrain = onTrain;
            bool stays = inSecret && (below || Feet.y > 1f);
            IsInSecret = stays;
        }

        private void GoDown()
        {
            if (!grounded)
            {
                body.linearVelocity = new Vector2(body.linearVelocity.x, Mathf.Min(body.linearVelocity.y, -jumpSpeed));
                return;
            }
            if (IsOnTrain || IsInSecret) DropThrough();
        }

        /// <summary>Only a ladder leads in. Whoever jumps off a passing train does not end up inside a closed tree.</summary>
        private void PassSecretFloors(float delta)
        {
            var bounds = hull.bounds;
            float reach = 0.2f + Mathf.Abs(body.linearVelocity.y) * delta * 2f;
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = secretMask };
            int count = gameObject.scene.GetPhysicsScene2D().OverlapBox(bounds.center, new Vector2(bounds.size.x + 0.4f, bounds.size.y + reach * 2f), 0f, filter, footing);
            for (int i = 0; i < count; i++)
            {
                var floor = footing[i];
                if (!floor.usedByEffector || floor.bounds.max.y < 1f || dropped.Contains(floor)) continue;
                Physics2D.IgnoreCollision(hull, floor, true);
                dropped.Add(floor);
            }
        }

        private void DropThrough()
        {
            for (int i = 0; i < footingCount; i++)
            {
                var platform = footing[i];
                if (!platform.usedByEffector || dropped.Contains(platform)) continue;
                Physics2D.IgnoreCollision(hull, platform, true);
                dropped.Add(platform);
            }
            dropTimer = DropThroughSeconds;
        }

        /// <summary>A platform turns solid again only once the player is clear of it; sooner would pop them back up.</summary>
        private void UpdateDropThrough(float delta)
        {
            dropTimer -= delta;
            if (dropTimer > 0f) return;
            for (int i = dropped.Count - 1; i >= 0; i--)
            {
                if (dropped[i] != null && hull.bounds.Intersects(dropped[i].bounds)) continue;
                if (dropped[i] != null)
                    Physics2D.IgnoreCollision(hull, dropped[i], false);
                dropped.RemoveAt(i);
            }
        }

        private void UpdateTarget()
        {
            var nearest = Interactable.FindNearest(run, State, transform.position, facing);
            if (nearest != Target)
            {
                Target = nearest;
                hold = 0f;
            }
            tapTimer = Controls.InteractPressed ? TapBuffer : tapTimer - Time.deltaTime;
            working = Controls.InteractPressed || working && Controls.InteractHeld;
            if (Controls.InteractPressed)
            {
                workedOn = null;
                workedMotion = CharacterMotion.None;
            }
            HoldProgress = 0f;
            attackTimer = Controls.AttackPressed ? TapBuffer : attackTimer - Time.deltaTime;
            attacking = attackTimer == TapBuffer || attacking && Controls.AttackHeld;
            if ((attackTimer > 0f || attacking) && CanStartWork) Attack();
            if (Target == null) return;

            UseSecondary();
            if (Target == null) return;
            float seconds = Target.HoldSeconds(State);
            if (seconds > 0f) HoldToWork(seconds);
            else if (CanStartWork && (tapTimer > 0f || working && GoesOnWith(Target))) StartWork();
        }

        /// <summary>A held key goes on with the same thing, and with others of the kind if it takes a tool: the next tree, but never the next purchase.</summary>
        private bool GoesOnWith(Interactable next)
        {
            if (Time.time < nextTap || !next.Repeats) return false;
            bool same = next == workedOn || next.Motion != CharacterMotion.None && (workedOn == null || next.Motion == workedMotion);
            return same && next.CanInteract(State).Success;
        }

        private void UseSecondary()
        {
            if (Controls.SecondaryPressed)
            {
                secondOn = Target;
                nextSecond = Time.time + FirstRepeat;
                Report(Target.InteractSecondary(State));
            }
            else if (Controls.SecondaryHeld && secondOn == Target && Target.Repeats && Time.time >= nextSecond)
            {
                nextSecond = Time.time + NextRepeat;
                var result = Target.InteractSecondary(State);
                if (result.Success) Report(result);
            }
        }

        /// <summary>Every blow, shot and tap of work needs a moment before the next. Walking and jumping never wait.</summary>
        private bool CanStartWork => grounded && Time.time >= readyAt && (!view.IsActing || view.IsFollowingThrough);

        /// <summary>Works from wherever the player stands. The resource comes out when the blow lands.</summary>
        private void StartWork()
        {
            nextTap = Time.time + (tapTimer > 0f ? FirstRepeat : NextRepeat);
            tapTimer = 0f;
            var aim = Target;
            workedOn = aim;
            workedMotion = aim.Motion;
            var allowed = aim.CanInteract(State);
            if (!allowed.Success || aim.Motion == CharacterMotion.None)
            {
                Report(allowed.Success ? aim.Interact(State) : allowed);
                return;
            }
            nextTap = 0f; // The motion takes its time.
            readyAt = Time.time + run.Session.Balance.workDelay / aim.MotionSpeed(State);
            view.Act(aim.Motion, aim.MotionSpeed(State), () =>
            {
                bool near = aim != null && Vector2.Distance(aim.transform.position, transform.position) < 3f;
                if (near && aim.IsAvailable) Report(aim.Interact(State));
            });
        }

        private void Report(ActionResult result)
        {
            if (IsLocal) run.Report(result);
        }

        private void HoldToWork(float seconds)
        {
            // Those who cannot hold a key may tap once; moving away stops the work.
            if (Controls.InteractPressed) heldRepair = GameSettings.TapToRepair && IsLocal;
            if (!Controls.InteractHeld && !heldRepair || !grounded || Mathf.Abs(Controls.Move) > 0.1f)
            {
                heldRepair = false;
                hold = 0f;
                return;
            }
            var allowed = Target.CanInteract(State);
            if (!allowed.Success)
            {
                hold = 0f;
                heldRepair = false;
                if (Controls.InteractPressed) Report(allowed);
                return;
            }
            if (!view.IsActing) Hammer(Target);
            hold += Time.deltaTime;
            if (hold >= seconds)
            {
                hold = 0f;
                heldRepair = false;
                Report(Target.Interact(State));
            }
            HoldProgress = hold / seconds;
        }

        private void Hammer(Interactable target)
        {
            view.Act(target.Motion, target.MotionSpeed(State), () => HammerBlow(run, Position, facing));
        }

        public static void HammerBlow(RunController run, Vector2 position, float facing)
        {
            var blow = position + new Vector2(facing * 0.8f, -0.35f);
            run.World.Dust(blow, 4);
            run.Audio.Play(Sound.Hammer, blow);
        }

        private void Attack()
        {
            attackTimer = 0f;
            readyAt = Time.time + run.Session.Balance.attackDelay;
            if (State.Class.canShoot) FaceCursor();
            if (State.Class.canShoot) view.Act(State.Class.AttackMotion, 1.3f, Shoot);
            else view.Act(State.Class.AttackMotion, 1.6f, () =>
                run.Request(State, new RunCommand(CommandKind.Swing, 0, Position.x, Position.y, facing)));
        }

        private Vector2 Bow => Position + new Vector2(0f, 0.32f);

        /// <summary>From the bow to the cursor. An archer who looks the other way turns around for it.</summary>
        private Vector2? FaceCursor()
        {
            if (Controls.Cursor is not { } cursor || (cursor - Bow).sqrMagnitude < 0.01f) return null;
            var direction = (cursor - Bow).normalized;
            if (Mathf.Abs(direction.x) > 0.02f) facing = Mathf.Sign(direction.x);
            return direction;
        }

        /// <summary>Straight at the cursor, and from there on the arrow is left to gravity.</summary>
        private void Shoot()
        {
            if (FaceCursor() is { } direction)
            {
                var from = Bow + direction * 0.6f;
                var velocity = direction * ArrowSpeed + new Vector2(IsOnTrain ? run.Train.Speed : 0f, 0f);
                run.Request(State, new RunCommand(CommandKind.Shoot, 0, from.x, from.y, velocity.x, velocity.y));
                return;
            }
            float x = Position.x + facing * 0.6f, y = Position.y + 0.32f;
            float speed = facing * ArrowSpeed + (IsOnTrain ? run.Train.Speed : 0f);
            run.Request(State, new RunCommand(CommandKind.Shoot, 0, x, y, speed, run.Session.Aim(x, y, speed, 1.6f)));
        }

        /// <summary>Whether it was the eraser that got somebody here.</summary>
        public static bool IsAtEraser(RunController run, Vector2 position) => position.x < run.Session.Eraser.X + 1.5f;

        /// <summary>It hurts, but it never takes the controls away.</summary>
        private void OnHurt()
        {
            view.Flash();
            run.Audio.Play(Sound.Hurt, transform.position);
        }

        /// <summary>Works at once and never stops the player; the motion is only seen when standing still.</summary>
        private void Eat()
        {
            if (view.IsActing && !view.IsFollowingThrough) return;
            var result = run.Request(State, new RunCommand(CommandKind.Eat, SelectedSlot));
            Report(result);
            if (!result.Success) return;
            if (grounded && !IsWalking)
                view.Act(CharacterMotion.Eat, 1f, () => run.World.Dust(transform.position + new Vector3(facing * 0.25f, 0.4f, 0f), 3));
        }

        /// <summary>One of something out of a store on the train.</summary>
        public void TakeOut(ResourceDefinition resource, int stock)
        {
            if (run.IsMenuOpen || State.IsErased) return;
            Report(run.Request(State, new RunCommand(CommandKind.Take, run.Session.IndexOf(resource), stock)));
        }

        /// <summary>Takes a slot of the inventory in hand.</summary>
        public void SelectSlot(int slot)
        {
            if (slot >= 0 && slot < State.Inventory.SlotCount && !run.IsMenuOpen) SelectedSlot = slot;
        }

        /// <summary>Chalk dust in front of the heels, for as long as somebody slides.</summary>
        public static void SkidMarks(RunController run, Vector2 position, float facing, bool start)
        {
            var heels = position + new Vector2(facing * 0.35f, 0.08f - HalfBody);
            run.World.Dust(heels, start ? 5 : 2);
            if (start) run.Audio.Play(Sound.Skid, heels);
        }

        private void UpdateItems()
        {
            int slotCount = State.Inventory.SlotCount;
            SelectSlot(Controls.SlotPressed);
            if (Controls.SlotScroll != 0) SelectedSlot = (SelectedSlot + Controls.SlotScroll + slotCount) % slotCount;

            if (Controls.EatPressed || Controls.EatHeld && Time.time >= nextBite && run.Session.CanEat(State, SelectedSlot).Success)
            {
                nextBite = Time.time + FirstRepeat;
                Eat();
            }
            if (Controls.DropPressed)
                run.Request(State, new RunCommand(CommandKind.Drop, SelectedSlot, Position.x, Position.y, facing * 2.5f, 2f));
        }

        private void OnErased()
        {
            Target = null;
            hold = tapTimer = attackTimer = 0f;
            working = attacking = false;
            view.Cancel();
            run.World.Dust(transform.position, 14);
            run.Audio.Play(Sound.Erased, transform.position);
            body.simulated = false;
            view.gameObject.SetActive(false);
            string culprit = IsAtEraser(run, Position) ? "eraser" : NearestBeast();
            run.Notify(!IsLocal ? $"The {culprit} got your {State.Class.displayName}! They lost what they carried"
                : culprit == "eraser" ? "You were erased! Everything you carried is gone"
                : $"The {culprit} got you! Everything you carried is gone. Eat to stay healthy");
        }

        private string NearestBeast()
        {
            string nearest = "wolf";
            float best = float.PositiveInfinity;
            foreach (var creature in run.Session.Creatures)
            {
                float distance = Vector2.Distance(Position, new Vector2(creature.X, creature.Y));
                if (!creature.Definition.IsHostile || distance >= best) continue;
                best = distance;
                nearest = creature.Definition.displayName.ToLowerInvariant();
            }
            return nearest;
        }

        private void OnRespawned()
        {
            body.simulated = true;
            view.gameObject.SetActive(true);
            IsOnTrain = true;
            PlaceAt(run.Train.SpawnFor(State));
            run.World.Dust(transform.position, 10);
            run.Audio.Play(Sound.Redrawn, transform.position, 0.4f);
        }
    }
}
