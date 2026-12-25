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
        public override string Title
        {
            get
            {
                string waiting = IsStore ? "" : Waiting();
                return waiting.Length > 0 ? $"{cart.workplace}: {waiting}" : cart.workplace;
            }
        }

        public override string Prompt(PlayerState player)
        {
            var held = Held(player);
            if (!IsStore)
            {
                var ingredient = Ingredient(player);
                return Keys(ingredient == null ? "" : Key("Q", $"put in {ingredient.displayName.ToLowerInvariant()}",
                    Run.Session.CanStore(player, ingredient, Stock)), Key("E", cart.verb, CanInteract(player)));
            }
            var stored = Stored(player);
            return Keys(
                stored == null ? "" : Key("Q", $"take {stored.displayName.ToLowerInvariant()}", Run.Session.CanTake(player, stored, Stock)),
                held == null ? "" : Key("E", $"store {held.displayName.ToLowerInvariant()}", Run.Session.CanStore(player, held, Stock)));
        }

        public override string Details(PlayerState player)
        {
            var session = Run.Session;
            if (IsStore)
            {
                var shown = Held(player) ?? Stored(player);
                return shown == null ? "" : $"{session.StockOf(cart).Count(shown)} / {session.StockOf(cart).Capacity} {shown.displayName.ToLowerInvariant()}";
            }
            int recipe = session.FindRecipe(player, cart);
            if (recipe < 0) return "";
            var made = cart.recipes[recipe];
            return $"{RunSession.Describe(made.inputs)} = {made.output.amount} {made.output.resource.displayName}  {EnergyNote(player, cart.action)}".TrimEnd();
        }

        /// <summary>What lies in the cart. The crew works through it by themselves.</summary>
        private string Waiting()
        {
            string text = "";
            foreach (var resource in Run.Session.Resources)
                if (cart.Uses(resource) && Run.Session.StockOf(cart).Count(resource) is var amount && amount > 0)
                    text += (text.Length > 0 ? ", " : "") + $"{amount} {resource.displayName.ToLowerInvariant()}";
            return text;
        }

        public override ActionResult CanInteract(PlayerState player)
        {
            var session = Run.Session;
            if (!IsStore) return session.CanCraft(player, cart, session.FindRecipe(player, cart));
            var held = Held(player);
            return held == null ? ActionResult.Fail(null) : session.CanStore(player, held, Stock);
        }

        public override ActionResult Interact(PlayerState player)
        {
            var session = Run.Session;
            if (IsStore)
            {
                var held = Held(player);
                return held == null ? ActionResult.Fail(null) : Run.Request(player, new RunCommand(CommandKind.Store, session.IndexOf(held), Stock));
            }
            int recipe = session.FindRecipe(player, cart);
            return recipe < 0 ? CanInteract(player)
                : Run.Request(player, new RunCommand(CommandKind.Craft, RunSession.Address(session.IndexOf(cart), recipe)));
        }

        public override ActionResult InteractSecondary(PlayerState player)
        {
            var what = IsStore ? Stored(player) : Ingredient(player);
            return what == null ? ActionResult.Fail(null)
                : Run.Request(player, new RunCommand(IsStore ? CommandKind.Take : CommandKind.Store, Run.Session.IndexOf(what), Stock));
        }

        private int Stock => Run.Session.StockIndex(cart);

        /// <summary>What the crew member would put in: what they hold, or else the first thing that can be worked on here.</summary>
        private ResourceDefinition Ingredient(PlayerState player)
        {
            var held = Held(player);
            if (held != null && cart.Uses(held)) return held;
            for (int i = 0; i < player.Inventory.SlotCount; i++)
                if (!player.Inventory[i].IsEmpty && cart.Uses(player.Inventory[i].Resource)) return player.Inventory[i].Resource;
            return null;
        }

        private ResourceDefinition Held(PlayerState player)
        {
            var slot = player.Inventory[Run.SlotOf(player)];
            return slot.IsEmpty ? null : slot.Resource;
        }

        /// <summary>What would be handed out: more of what is in hand, or else whatever there is most of.</summary>
        private ResourceDefinition Stored(PlayerState player)
        {
            var storage = Run.Session.StockOf(cart);
            var held = Held(player);
            if (held != null && storage.Count(held) > 0) return held;
            ResourceDefinition most = null;
            foreach (var resource in Run.Session.Resources)
                if (storage.Count(resource) > (most == null ? 0 : storage.Count(most))) most = resource;
            return most;
        }
    }
}
