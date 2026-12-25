using ChalkEngine.Core;

namespace ChalkEngine.Game
{
    /// <summary>The stove, saw, anvil or chest of a cart.</summary>
    public sealed class CartStation : Interactable
    {
        private CartDefinition cart;

        public void Setup(RunController run, CartDefinition definition)
        {
            Bind(run);
            cart = definition;
        }

        private bool IsStore => cart.extraStorage > 0;

        public override CharacterMotion Motion => cart.motion;
        public override float MotionSpeed(PlayerState player) => IsStore ? 1.5f : Run.Session.WorkSpeed(player, cart.action);
        public override string Title => cart.workplace;

        public override string Prompt(PlayerState player)
        {
            if (!IsStore) return Key("E", cart.verb, CanInteract(player));
            var held = Held(player);
            var stored = Stored(player);
            return Keys(
                held == null ? "" : Key("E", $"store {held.displayName.ToLowerInvariant()}", Run.Session.CanStore(player, held)),
                stored == null ? "" : Key("Q", $"take {stored.displayName.ToLowerInvariant()}", Run.Session.CanTake(player, stored)));
        }

        public override string Details(PlayerState player)
        {
            var session = Run.Session;
            if (IsStore)
            {
                var shown = Held(player) ?? Stored(player);
                return shown == null ? "" : $"{session.Storage.Count(shown)} / {session.Storage.Capacity} {shown.displayName.ToLowerInvariant()}";
            }
            int recipe = session.FindRecipe(player, cart);
            if (recipe < 0) return "";
            var made = cart.recipes[recipe];
            return $"{RunSession.Describe(made.inputs)} = {made.output.amount} {made.output.resource.displayName}  {EnergyNote(player, cart.action)}".TrimEnd();
        }

        public override ActionResult CanInteract(PlayerState player)
        {
            var session = Run.Session;
            if (!IsStore) return session.CanCraft(player, cart, session.FindRecipe(player, cart));
            var held = Held(player);
            return held == null ? ActionResult.Fail(null) : session.CanStore(player, held);
        }

        public override ActionResult Interact(PlayerState player)
        {
            var session = Run.Session;
            if (IsStore)
            {
                var held = Held(player);
                return held == null ? ActionResult.Fail(null) : Run.Request(player, new RunCommand(CommandKind.Store, session.IndexOf(held)));
            }
            int recipe = session.FindRecipe(player, cart);
            return recipe < 0 ? CanInteract(player)
                : Run.Request(player, new RunCommand(CommandKind.Craft, RunSession.Address(session.IndexOf(cart), recipe)));
        }

        public override ActionResult InteractSecondary(PlayerState player)
        {
            var stored = IsStore ? Stored(player) : null;
            return stored == null ? ActionResult.Fail(null)
                : Run.Request(player, new RunCommand(CommandKind.Take, Run.Session.IndexOf(stored)));
        }

        private ResourceDefinition Held(PlayerState player)
        {
            var slot = player.Inventory[Run.SlotOf(player)];
            return slot.IsEmpty ? null : slot.Resource;
        }

        /// <summary>What would be handed out: more of what is in hand, or else whatever there is most of.</summary>
        private ResourceDefinition Stored(PlayerState player)
        {
            var storage = Run.Session.Storage;
            var held = Held(player);
            if (held != null && storage.Count(held) > 0) return held;
            ResourceDefinition most = null;
            foreach (var resource in Run.Session.Resources)
                if (storage.Count(resource) > (most == null ? 0 : storage.Count(most))) most = resource;
            return most;
        }
    }
}
