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

        private bool IsStore => cart.IsStorage;

        /// <summary>Goods are handed in and out from anywhere on a storage cart.</summary>
        protected override float Reach => IsStore ? cart.length * 0.5f : base.Reach;

        /// <summary>For somebody on the ground, a tree or rock beside the cart goes first.</summary>
        protected override float Farness(PlayerState player) => player.IsAboard ? 1f : 10f;

        public override bool Repeats => !cart.ImprovesWeapons;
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
            if (cart.ImprovesWeapons) return Key("E", $"improve your {player.Class.weapon}", CanInteract(player));
            if (!IsStore)
            {
                var ingredient = Ingredient(player);
                return Keys(ingredient == null ? "" : Key("Q", $"put in {ingredient.displayName.ToLowerInvariant()}",
                    Run.Session.CanStore(player, ingredient, Stock)), Key("E", cart.verb, CanInteract(player)));
            }
            var held = Fitting(player);
            var stored = Stored(player);
            return Keys(
                stored == null ? "" : Key("Q", $"take {stored.displayName.ToLowerInvariant()}", Run.Session.CanTake(player, stored, Stock)),
                held != null ? Key("E", $"store {held.displayName.ToLowerInvariant()}", Run.Session.CanStore(player, held, Stock))
                    : stored == null ? Key("E", "store", CanInteract(player)) : "");
        }

        public override string Details(PlayerState player)
        {
            var session = Run.Session;
            if (cart.ImprovesWeapons) return $"{RunSession.Describe(cart.weaponCost)} = one hit less for every enemy";
            if (IsStore)
            {
                var shown = Fitting(player) ?? Stored(player);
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
            if (cart.ImprovesWeapons) return session.CanUpgradeWeapon(player);
            if (!IsStore) return session.CanCraft(player, cart, session.FindRecipe(player, cart));
            var held = Fitting(player);
            if (held != null) return session.CanStore(player, held, Stock);
            return ActionResult.Fail(Stored(player) == null ? "Select " + Names() : null);
        }

        public override ActionResult Interact(PlayerState player)
        {
            var session = Run.Session;
            if (cart.ImprovesWeapons) return Run.Request(player, new RunCommand(CommandKind.UpgradeWeapon));
            if (IsStore)
            {
                var held = Fitting(player);
                return held == null ? CanInteract(player) : Run.Request(player, new RunCommand(CommandKind.Store, session.IndexOf(held), Stock));
            }
            int recipe = session.FindRecipe(player, cart);
            return recipe < 0 ? CanInteract(player)
                : Run.Request(player, new RunCommand(CommandKind.Craft, RunSession.Address(session.IndexOf(cart), recipe)));
        }

        public override ActionResult InteractSecondary(PlayerState player)
        {
            if (cart.ImprovesWeapons) return ActionResult.Fail(null);
            var what = IsStore ? Stored(player) : Ingredient(player);
            return what == null ? ActionResult.Fail(null)
                : Run.Request(player, new RunCommand(IsStore ? CommandKind.Take : CommandKind.Store, Run.Session.IndexOf(what), Stock));
        }

        private int Stock => Run.Session.StockIndex(cart);

        /// <summary>What the crew member would put in: what they hold, or else the first thing that can be worked on here,
        /// be it from the bag or from the stores of the train.</summary>
        private ResourceDefinition Ingredient(PlayerState player)
        {
            var held = Held(player);
            if (held != null && cart.Uses(held)) return held;
            for (int i = 0; i < player.Inventory.SlotCount; i++)
                if (!player.Inventory[i].IsEmpty && cart.Uses(player.Inventory[i].Resource)) return player.Inventory[i].Resource;
            foreach (var resource in Run.Session.Resources)
                if (cart.Uses(resource) && Run.Session.CanStore(player, resource, Stock).Success) return resource;
            return null;
        }

        /// <summary>What the crew member has in hand, if it belongs in here.</summary>
        private ResourceDefinition Fitting(PlayerState player) => Held(player) is { } held && cart.Stores(held) ? held : null;

        /// <summary>"stone, iron or gold"</summary>
        private string Names()
        {
            string text = "";
            for (int i = 0; i < cart.stores.Length; i++)
                text += (i == 0 ? "" : i < cart.stores.Length - 1 ? ", " : " or ") + cart.stores[i].displayName.ToLowerInvariant();
            return text;
        }

        private ResourceDefinition Held(PlayerState player)
        {
            var slot = player.Inventory[Run.SlotOf(player)];
            return slot.IsEmpty ? null : slot.Resource;
        }

        /// <summary>What Q takes out of a storage cart, or null.</summary>
        public ResourceDefinition NextOut(PlayerState player) => IsStore ? Stored(player) : null;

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
