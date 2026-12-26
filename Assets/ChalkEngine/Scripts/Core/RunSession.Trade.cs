using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChalkEngine.Core
{
    // Stations, gold, and the carts that are bought there.
    public sealed partial class RunSession
    {
        /// <summary>Room left between the eraser and a new last cart.</summary>
        private const float CouplingGap = 6f;
        /// <summary>Offers at a station, and recipes of a cart, are addressed as owner * this + position.</summary>
        private const int Block = 16;

        private readonly List<StationPlan> stations = new List<StationPlan>();

        public IReadOnlyList<StationPlan> Stations => stations;
        public IReadOnlyList<CartDefinition> CartKinds => journey.carts;
        public ResourceDefinition Currency => journey.currency;

        /// <summary>A cart was hung on behind the train.</summary>
        public event Action<CartDefinition> CartAdded;
        /// <summary>The eraser got the last cart, and everything in it.</summary>
        public event Action<CartDefinition> CartLost;

        public static int Address(int owner, int position) => owner * Block + position;

        public StationPlan FindStation(int number) => stations.Find(s => s.Number == number);

        /// <summary>The first station the train has not reached yet.</summary>
        public StationPlan NextStation() => stations.Find(s => s.StartX > Train.FrontX);

        public BiomeDefinition BiomeAt(float x) => generator.BiomeAt(x);

        // ---------------------------------------------------------------- buying and selling

        /// <summary>The same for everybody.</summary>
        public static int BuyPrice(StationPlan.Good good) => Math.Max(1, (int)Math.Ceiling(good.Resource.goldValue * good.Rate - 0.01f));

        /// <summary>Gold for one of it here. Every station takes everything, for less if it sells the same itself. That goes
        /// for whatever a cart makes from its goods alone too, or gold could be made without going anywhere.</summary>
        public int SellPrice(PlayerState player, StationPlan station, ResourceDefinition resource)
        {
            if (resource == null || resource == Currency) return 0;
            if (station.Sells(resource)) return journey.sellGoldWhereSold;
            foreach (var cart in journey.carts)
                foreach (var recipe in cart.recipes)
                    if (recipe.output.resource == resource && Array.TrueForAll(recipe.inputs, input => station.Sells(input.resource))) return journey.sellGoldWhereSold;
            return journey.sellGold;
        }

        /// <summary>What the crew member would sell here out of this slot, or null. Other slots are never touched.</summary>
        public ResourceDefinition FindSellable(PlayerState player, StationPlan station, int slot)
        {
            var held = player.Inventory[slot];
            return !held.IsEmpty && SellPrice(player, station, held.Resource) > 0 ? held.Resource : null;
        }

        private bool HasWares(PlayerState player, StationPlan station)
        {
            for (int i = 0; i < player.Inventory.SlotCount; i++)
                if (FindSellable(player, station, i) != null) return true;
            return false;
        }

        public ActionResult CanBuy(PlayerState player, StationPlan station, int offer)
        {
            if (IsOver || player.IsErased || station == null || offer < 0 || offer >= station.Goods.Length) return ActionResult.Fail(null);
            var allowed = CanWork(player, ActionKind.Trade);
            if (!allowed.Success) return allowed;
            var good = station.Goods[offer];
            int price = BuyPrice(good);
            if (Available(player, Currency) < price) return ActionResult.Fail($"Costs {price} gold");
            var paid = new ResourceAmount(Currency, price);
            return player.Inventory.CanTrade(good.Resource, 1, paid) ? ActionResult.Ok() : ActionResult.Fail("Inventory full");
        }

        private ActionResult TryBuy(PlayerState player, StationPlan station, int offer)
        {
            var good = station.Goods[offer];
            int price = BuyPrice(good);
            player.SpendEnergy(EnergyCost(player, ActionKind.Trade));
            Take(player, Currency, price);
            player.Inventory.Add(good.Resource, 1);
            return ActionResult.Ok($"+1 {good.Resource.displayName}   -{price} gold");
        }

        /// <param name="slot">Sells out of this slot only. -1 for all slots.</param>
        public ActionResult CanSell(PlayerState player, StationPlan station, ResourceDefinition resource, int amount, int slot = -1)
        {
            if (IsOver || player.IsErased || station == null || !station.HasShop) return ActionResult.Fail(null);
            if (resource == null) return ActionResult.Fail(HasWares(player, station)
                ? "Select something they buy here" : "You carry nothing they buy here");
            int price = SellPrice(player, station, resource);
            amount = Math.Min(amount, slot < 0 ? player.Inventory.Count(resource)
                : IsSlot(player, slot) && player.Inventory[slot].Resource == resource ? player.Inventory[slot].Amount : 0);
            if (price <= 0 || amount <= 0) return ActionResult.Fail(null);
            var allowed = CanWork(player, ActionKind.Trade);
            if (!allowed.Success) return allowed;
            return player.Inventory.CanTrade(Currency, price * amount, new ResourceAmount(resource, amount))
                ? ActionResult.Ok() : ActionResult.Fail("No room for the gold");
        }

        private ActionResult TrySell(PlayerState player, StationPlan station, ResourceDefinition resource, int amount, int slot)
        {
            int price = SellPrice(player, station, resource);
            player.SpendEnergy(EnergyCost(player, ActionKind.Trade));
            if (slot < 0) amount = player.Inventory.Remove(resource, amount);
            else player.Inventory.RemoveAt(slot, amount = Math.Min(amount, player.Inventory[slot].Amount));
            player.Inventory.Add(Currency, price * amount);
            return ActionResult.Ok($"+{price * amount} gold   -{amount} {resource.displayName}");
        }

        // ---------------------------------------------------------------- carts

        public ResourceAmount[] CartPrice(StationPlan.CartOffer offer)
        {
            var price = new ResourceAmount[offer.Cart.materials.Length + 1];
            price[0] = new ResourceAmount(Currency, offer.Gold);
            offer.Cart.materials.CopyTo(price, 1);
            return price;
        }

        public ActionResult CanBuyCart(PlayerState player, StationPlan station, int offer)
        {
            if (IsOver || player.IsErased || station == null || offer < 0 || offer >= station.Carts.Length) return ActionResult.Fail(null);
            if (OffersSpeed(station, offer)) return ActionResult.Fail(null);
            var wanted = station.Carts[offer];
            if (Train.HasCart(wanted.Cart)) return ActionResult.Fail("Already behind your train");
            var allowed = CanWork(player, ActionKind.Trade);
            if (!allowed.Success) return allowed;
            var price = CartPrice(wanted);
            if (!CanAfford(player, price)) return ActionResult.Fail("Needs " + Describe(price));
            return EraserGap < wanted.Cart.length + CouplingGap
                ? ActionResult.Fail("The eraser is too close to hang it on")
                : ActionResult.Ok();
        }

        private ActionResult TryBuyCart(PlayerState player, StationPlan station, int offer)
        {
            var bought = station.Carts[offer];
            Pay(player, ActionKind.Trade, CartPrice(bought));
            Couple(bought.Cart);
            return ActionResult.Ok($"{bought.Cart.displayName} added to the train!");
        }

        /// <summary>Whether a faster engine stands here in place of this cart. Once the train has all the upgrades it takes, it is the cart.</summary>
        public bool OffersSpeed(StationPlan station, int offer) =>
            station.SpeedGold > 0 && offer == station.Carts.Length - 1 && Train.CanSpeedUp;

        public Sprite SpeedPicture => journey.speedPicture;

        public ResourceAmount[] SpeedPrice(StationPlan station)
        {
            var price = new ResourceAmount[journey.speedMaterials.Length + 1];
            price[0] = new ResourceAmount(Currency, station.SpeedGold);
            journey.speedMaterials.CopyTo(price, 1);
            return price;
        }

        public ActionResult CanBuySpeed(PlayerState player, StationPlan station)
        {
            if (IsOver || player.IsErased || station == null || !OffersSpeed(station, station.Carts.Length - 1)) return ActionResult.Fail(null);
            var allowed = CanWork(player, ActionKind.Trade);
            if (!allowed.Success) return allowed;
            var price = SpeedPrice(station);
            return CanAfford(player, price) ? ActionResult.Ok() : ActionResult.Fail("Needs " + Describe(price));
        }

        private ActionResult TryBuySpeed(PlayerState player, StationPlan station)
        {
            Pay(player, ActionKind.Trade, SpeedPrice(station));
            Train.SpeedUp();
            return ActionResult.Ok($"The train is {Math.Round(Train.ExtraSpeed * 100f)}% faster now!");
        }

        private void Couple(CartDefinition cart)
        {
            if (!Train.AddCart(cart)) return;
            MoveInto(cart);
            CartAdded?.Invoke(cart);
        }

        /// <summary>The cart takes the blow for the rest of the train. False if there is none left.</summary>
        private bool LoseCart()
        {
            var cart = Train.DropCart();
            if (cart == null) return false;
            foreach (var resource in resources) StockOf(cart).Remove(resource, StockOf(cart).Count(resource));
            float rear = Train.RearX - Train.EngineRearX;
            foreach (var item in new List<LooseItem>(items.Values))
                if (item.Aboard && item.X < rear) SetAmount(item, 0);
            foreach (var creature in creatures.Values)
            {
                if (creature.Deck == 0 || creature.X >= Train.RearX) continue;
                creature.Deck = 0;
                creature.Y = 0f;
            }
            CartLost?.Invoke(cart);
            return true;
        }

        /// <summary>The host's word that the last cart is gone. What lay in it is news of its own.</summary>
        public void ApplyCartLost()
        {
            if (IsReplica && Train.DropCart() is { } cart) CartLost?.Invoke(cart);
        }

        // ---------------------------------------------------------------- weapons

        private CartDefinition Armoury()
        {
            foreach (var cart in Train.Carts)
                if (cart.ImprovesWeapons) return cart;
            return null;
        }

        /// <summary>Once for every crew member, and it stays with them.</summary>
        public ActionResult CanUpgradeWeapon(PlayerState player)
        {
            var cart = Armoury();
            if (IsOver || player.IsErased || cart == null) return ActionResult.Fail(null);
            if (player.HasBetterWeapon) return ActionResult.Fail($"Your {player.Class.weapon} is as good as it gets");
            return CanAfford(player, cart.weaponCost) ? ActionResult.Ok() : ActionResult.Fail("Needs " + Describe(cart.weaponCost));
        }

        private ActionResult TryUpgradeWeapon(PlayerState player)
        {
            foreach (var item in Armoury().weaponCost) Take(player, item.resource, item.amount);
            player.HasBetterWeapon = true;
            return ActionResult.Ok($"Better {player.Class.weapon}! Everything takes one hit less");
        }

        public int IndexOf(CartDefinition cart) => Array.IndexOf(journey.carts, cart);

        /// <summary>The host's word that this cart is part of the train.</summary>
        public void ApplyCart(int kind)
        {
            if (kind >= 0 && kind < journey.carts.Length) Couple(journey.carts[kind]);
        }

        /// <summary>The first recipe there is everything for, or -1.</summary>
        public int FindRecipe(PlayerState player, CartDefinition cart) =>
            Array.FindIndex(cart.recipes, recipe => CanSupply(player, cart, recipe));

        /// <summary>What was put into the cart is used first. Hired hands use nothing else, so that is how they are told what to make.</summary>
        private bool CanSupply(PlayerState player, CartDefinition cart, Recipe recipe) => Array.TrueForAll(recipe.inputs, input =>
            StockOf(cart).Count(input.resource) + (player.IsOnTheirOwn ? 0 : Available(player, input.resource)) >= input.amount);

        /// <summary>The part of a recipe that does not lie in the cart yet.</summary>
        private ResourceAmount[] Missing(CartDefinition cart, Recipe recipe) => Array.ConvertAll(recipe.inputs, input =>
            new ResourceAmount(input.resource, Math.Max(0, input.amount - StockOf(cart).Count(input.resource))));

        public ActionResult CanCraft(PlayerState player, CartDefinition cart, int recipe)
        {
            if (cart == null || !Train.HasCart(cart)) return ActionResult.Fail(null);
            var allowed = CanWork(player, cart.action);
            if (!allowed.Success) return allowed;
            if (recipe < 0 || recipe >= cart.recipes.Length || !CanSupply(player, cart, cart.recipes[recipe]))
                return ActionResult.Fail(cart.recipes.Length == 0 ? null : "Needs " + DescribeInputs(cart));
            var made = cart.recipes[recipe];
            if (cart.keepsOutput)
                return StockOf(cart).Room(made.output.resource) >= made.output.amount ? ActionResult.Ok() : ActionResult.Fail("No room left in the cart");
            return player.Inventory.CanTrade(made.output.resource, made.output.amount, Missing(cart, made))
                ? ActionResult.Ok() : ActionResult.Fail("Inventory full");
        }

        private ActionResult TryCraft(PlayerState player, CartDefinition cart, int recipe)
        {
            var made = cart.recipes[recipe];
            var missing = Missing(cart, made);
            foreach (var input in made.inputs) StockOf(cart).Remove(input.resource, input.amount);
            Pay(player, cart.action, missing);
            if (cart.keepsOutput) StockOf(cart).Add(made.output.resource, made.output.amount);
            else player.Inventory.Add(made.output.resource, made.output.amount);
            return ActionResult.Ok($"+{made.output.amount} {made.output.resource.displayName}");
        }

        private static string DescribeInputs(CartDefinition cart)
        {
            // Two ways are enough to understand it: "1 Raw meat + 1 Berry, or 1 Raw meat + 1 Mushroom".
            string text = Describe(cart.recipes[0].inputs);
            return cart.recipes.Length < 2 ? text : text + ", or " + Describe(cart.recipes[1].inputs);
        }

        private CartDefinition CartKind(int index) => index >= 0 && index < journey.carts.Length ? journey.carts[index] : null;
    }
}
