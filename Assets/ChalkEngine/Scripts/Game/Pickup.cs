using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Loose resource. Loot is collected by touch; items a player dropped need a deliberate press.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Pickup : Interactable
    {
        private const float CollectDelay = 0.35f;
        private const float CollectRadius = 0.9f;
        /// <summary>From the floor of the train to its middle, and how far it falls there.</summary>
        private const float RestHeight = 0.24f, FallHeight = 0.7f;

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Collider2D hull;
        [Tooltip("What it falls through on the surface, and what underground.")]
        [SerializeField] private LayerMask throughAbove, throughBelow;

        private float age;
        private float askedAt = float.NegativeInfinity;
        private Transform home;

        public LooseItem Item { get; private set; }
        public ResourceDefinition Resource => Item.Resource;
        public int Amount => Item.Amount;

        public void Setup(RunController run, LooseItem item)
        {
            Bind(run);
            Item = item;
            age = 0f;
            askedAt = float.NegativeInfinity;
            home ??= transform.parent;
            transform.SetParent(item.Aboard ? run.Train.transform : home);
            body.simulated = !item.Aboard;
            if (item.Aboard) Ride();
            hull.excludeLayers = item.Y < RunSession.Underground ? throughBelow : throughAbove;
            body.position = transform.position;
            body.rotation = 0f;
            name = Resource.displayName;
            spriteRenderer.sprite = Resource.icon;
            spriteRenderer.color = Resource.tint;
            if (!item.Aboard) body.linearVelocity = new Vector2(item.VelocityX, item.VelocityY);
        }

        /// <summary>Lies on the train and goes where it goes.</summary>
        private void Ride() => transform.localPosition =
            new Vector3(Item.X, Item.Y + RestHeight + Mathf.Max(0f, FallHeight - 0.5f * 9.81f * age * age), 0f);

        public override bool IsAvailable => Item != null && Amount > 0 && age > CollectDelay;

        /// <summary>Not to be hidden by a bush it lies under. On the train, the lever and the furnace go first.</summary>
        protected override float Farness(PlayerState player) => Item.Dropped && !Item.Aboard ? 0.1f : 1f;

        public override string Title => Resource.displayName.ToLowerInvariant();
        public override string Prompt(PlayerState player) => Key("E", $"pick up {Amount}", CanInteract(player));

        public override ActionResult CanInteract(PlayerState player) =>
            Run.Session.CanPickUp(player, Item);

        public override ActionResult Interact(PlayerState player) =>
            Run.Request(player, new RunCommand(CommandKind.PickUp, Item.Id));

        private void Update()
        {
            age += Time.deltaTime;
            if (Item == null) return;
            if (Item.Aboard) Ride();
            if (!Run.Session.IsReplica && transform.position.x < Run.Session.Eraser.X) Run.Session.RemoveItem(Item);
            if (Amount <= 0 || transform.position.x < Run.Session.Eraser.X)
            {
                Item = null;
                Run.World.Release(this);
                return;
            }
            // A guest gives the host a moment to answer before asking again.
            if (Item.Dropped || !IsAvailable || Time.time < askedAt + 0.4f) return;
            if (Run.LocalPlayer != null && Collect(Run.LocalPlayer)) return;
            foreach (var hand in Run.Agents)
                if (hand != Run.LocalPlayer && Collect(hand)) return;
        }

        private bool Collect(PlayerAgent agent)
        {
            if (agent.State.IsErased || Vector2.Distance(agent.transform.position, transform.position) > CollectRadius) return false;
            if (!CanInteract(agent.State).Success) return false;
            askedAt = Time.time;
            var result = Interact(agent.State);
            if (agent == Run.LocalPlayer) Run.Report(result);
            return true;
        }
    }
}
