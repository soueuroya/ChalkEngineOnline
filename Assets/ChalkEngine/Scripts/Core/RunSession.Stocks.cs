using System;

namespace ChalkEngine.Core
{
    // The stores on the train: one on the engine and one in every cart.
    public sealed partial class RunSession
    {
        /// <summary>The engine's first, then one for every kind of cart, whether the train has it yet or not.</summary>
        private readonly TrainStorage[] stocks;

        public int StockCount => stocks.Length;

        public TrainStorage StockAt(int index) => index >= 0 && index < stocks.Length ? stocks[index] : null;

        /// <summary>How a cart's store is addressed in a command.</summary>
        public int StockIndex(CartDefinition cart) => IndexOf(cart) + 1;

        /// <summary>What lies in this cart: goods in a storage cart, or what is waiting to be worked on in any other.</summary>
        public TrainStorage StockOf(CartDefinition cart) => StockAt(StockIndex(cart));

        /// <summary>The cart of the train that is meant for this, or null.</summary>
        public CartDefinition StorageFor(ResourceDefinition resource)
        {
            foreach (var cart in Train.Carts)
                if (cart.Stores(resource)) return cart;
            return null;
        }

        /// <summary>Everything of it that is free to use. What waits in a kitchen, workshop or forge is meant for there.</summary>
        public int Stored(ResourceDefinition resource)
        {
            int total = Storage.Count(resource);
            foreach (var cart in Train.Carts)
                if (cart.Offers(resource)) total += StockOf(cart).Count(resource);
            return total;
        }

        /// <summary>The engine takes anything, a storage cart its own kind of goods, and the others only what they can work with.</summary>
        public bool Accepts(int stock, ResourceDefinition resource)
        {
            if (stock == 0) return true;
            var cart = CartKind(stock - 1);
            return cart != null && Train.HasCart(cart) && (cart.Stores(resource) || cart.Uses(resource));
        }

        /// <summary>How much somebody can put into a store: what they carry of it, or else, for work to be done,
        /// one at a time out of the stores of the train.</summary>
        private int Supply(PlayerState player, ResourceDefinition resource, int stock)
        {
            int carried = player.Inventory.Count(resource);
            if (carried > 0 || player.IsOnTheirOwn || CartKind(stock - 1) is not { IsStorage: false }) return carried;
            return Math.Min(1, Stored(resource));
        }

        private TrainStorage[] NewStocks()
        {
            var result = new TrainStorage[journey.carts.Length + 1];
            result[0] = Storage;
            for (int i = 0; i < journey.carts.Length; i++)
                result[i + 1] = new TrainStorage(journey.carts[i].IsStorage ? journey.carts[i].extraStorage : Balance.cartStock);
            return result;
        }

        /// <summary>Puts something on the train wherever there is room. Returns how much of it fitted.</summary>
        private int Stow(ResourceDefinition resource, int amount)
        {
            var cart = StorageFor(resource);
            int stowed = cart != null && !resource.IsFuel ? StockOf(cart).Add(resource, amount) : 0;
            stowed += Storage.Add(resource, amount - stowed);
            if (cart != null) stowed += StockOf(cart).Add(resource, amount - stowed);
            return stowed;
        }

        /// <summary>The engine only shows logs, so the rest moves to where it can be taken out again.</summary>
        private void MoveInto(CartDefinition cart)
        {
            if (IsReplica) return;
            foreach (var resource in resources)
                if (cart.Stores(resource) && !resource.IsFuel) Storage.Remove(resource, StockOf(cart).Add(resource, Storage.Count(resource)));
        }
    }
}
