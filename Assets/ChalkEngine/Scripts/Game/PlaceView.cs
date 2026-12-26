using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A weak bridge, an abandoned cart or a barricade. Origin is its middle, at the height of a crew member's.</summary>
    public sealed class PlaceView : Interactable
    {
        private const float ClueRange = 9f, BridgeReach = 3.2f;
        /// <summary>How the abandoned cart lies there.</summary>
        private const float Tilt = -4f, Sunk = -0.32f;

        [SerializeField] private SpriteRenderer art;
        [Tooltip("The cart that lies there, if it is a wreck.")]
        [SerializeField] private SpriteRenderer wreck;

        private float jolt;

        public PlaceState State { get; private set; }
        private PlaceDefinition Kind => State.Definition;

        public void Setup(RunController run, PlaceState state)
        {
            Bind(run);
            State = state;
            name = Kind.displayName;
            art.sortingOrder = Kind.sortingOrder;
            wreck.sortingOrder = Kind.sortingOrder - 1;
            if (state.Cart != null)
            {
                wreck.sprite = state.Cart.sprite;
                wreck.transform.localPosition += new Vector3(-state.Cart.length * 0.5f, Sunk, 0f);
                wreck.transform.localRotation = Quaternion.Euler(0f, 0f, Tilt);
            }
            Show();
            Sketch.Hide(art, run);
            Sketch.Hide(wreck, run);
        }

        /// <summary>The run says that it was used, or that it broke.</summary>
        public void Change()
        {
            Show();
            jolt = 1f;
            for (int i = 0; i < 6; i++) Run.World.Dust(transform.position + new Vector3((i - 2.5f) * 0.7f, i % 2 * 0.6f - 0.6f, 0f), 7);
            if (State.Stage != PlaceStage.Spent) return;
            if (Kind.kind == PlaceKind.Bridge)
            {
                Run.View.Shake();
                Run.Audio.Play(Sound.Crash, transform.position);
                Run.Notify("The bridge gave way! That cost a bar. Go slow, or brace it first");
            }
            if (Kind.kind != PlaceKind.Barricade) return;
            Run.Audio.Play(Sound.Couple, transform.position);
            Run.Notify($"The barricade stops the eraser for {Kind.holdSeconds:0} seconds!");
        }

        private void Show()
        {
            art.sprite = Kind.stages[Mathf.Min((int)State.Stage, Kind.stages.Length - 1)];
            wreck.enabled = State.Cart != null && State.Stage == PlaceStage.New;
            // The cart hangs on the train now.
            art.enabled = Kind.kind != PlaceKind.Wreck || State.Stage != PlaceStage.Used;
        }

        public override bool IsAvailable => State != null && State.Stage == PlaceStage.New && transform.position.x < Run.Session.FrontierX;
        public override CharacterMotion Motion => CharacterMotion.Hammer;
        public override float MotionSpeed(PlayerState player) => Run.Session.WorkSpeed(player, ActionKind.RepairTrack);
        public override float HoldSeconds(PlayerState player) =>
            Run.Session.Balance.repairSeconds / Run.Session.WorkSpeed(player, ActionKind.RepairTrack);
        protected override float Reach => Kind.kind == PlaceKind.Bridge ? BridgeReach : base.Reach;
        /// <summary>Above the roof of the cart, or the beam of the gate.</summary>
        public override Vector3 PromptPosition => transform.position
            + Vector3.up * (Kind.kind switch { PlaceKind.Wreck => 3.5f, PlaceKind.Barricade => 2.4f, _ => 1.9f });
        /// <summary>What lies closer goes first.</summary>
        protected override float Farness(PlayerState player) => player.IsAboard ? 10f : 1.5f;

        public override string Title => State.Cart != null ? "abandoned " + State.Cart.displayName.ToLowerInvariant() : Kind.displayName.ToLowerInvariant();

        public override string Prompt(PlayerState player) => Keys(
            Kind.kind == PlaceKind.Wreck ? Key("Q", "take it apart", Run.Session.CanUse(player, State, 1)) : "",
            Key("E", "hold to " + Kind.verb, CanInteract(player)));

        public override string Details(PlayerState player) =>
            $"{RunSession.Describe(Kind.price)}  {EnergyNote(player, ActionKind.RepairTrack)}".TrimEnd();

        public override ActionResult CanInteract(PlayerState player) => Run.Session.CanUse(player, State, 0);
        public override ActionResult Interact(PlayerState player) => Use(player, 0);
        public override ActionResult InteractSecondary(PlayerState player) =>
            Kind.kind == PlaceKind.Wreck ? Use(player, 1) : ActionResult.Fail(null);

        private ActionResult Use(PlayerState player, int option) =>
            Run.Request(player, new RunCommand(CommandKind.UsePlace, RunSession.Address(State.Id, option)));

        private void Update()
        {
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 3f);
            art.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(jolt * 14f) * jolt * jolt);
            var player = Run.LocalPlayer;
            if (player != null && IsAvailable && Mathf.Abs(player.Position.x - transform.position.x) < ClueRange) Run.World.Hint(Kind);
        }
    }
}
