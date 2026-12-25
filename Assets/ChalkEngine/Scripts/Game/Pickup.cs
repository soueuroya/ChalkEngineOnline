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

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Collider2D hull;
        [Tooltip("What it falls through on the surface, and what underground.")]
        [SerializeField] private LayerMask throughAbove, throughBelow;

        private float age;
        private float askedAt = float.NegativeInfinity;

        public LooseItem Item { get; private set; }
        public ResourceDefinition Resource => Item.Resource;
        public int Amount => Item.Amount;

        public void Setup(RunController run, LooseItem item)
        {
            Bind(run);
            Item = item;
            age = 0f;
            askedAt = float.NegativeInfinity;
            hull.excludeLayers = item.Y < RunSession.Underground ? throughBelow : throughAbove;
            body.position = transform.position;
            body.rotation = 0f;
            name = Resource.displayName;
            spriteRenderer.sprite = Resource.icon;
            spriteRenderer.color = Resource.tint;
            body.linearVelocity = new Vector2(item.VelocityX, item.VelocityY);
        }

        public override bool IsAvailable => Item != null && Amount > 0 && age > CollectDelay;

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
