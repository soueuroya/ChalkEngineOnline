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

        /// <summary>The cart that holds anything, or null if the train has none.</summary>
        public CartDefinition StorageCart
        {
            get
            {
                foreach (var cart in Train.Carts)
                    if (cart.extraStorage > 0) return cart;
                return null;
            }
        }

        /// <summary>Everything of it that is free to use. What waits in a kitchen, workshop or forge is meant for there.</summary>
        public int Stored(ResourceDefinition resource)
        {
            int total = Storage.Count(resource);
            foreach (var cart in Train.Carts)
                if (cart.extraStorage > 0) total += StockOf(cart).Count(resource);
            return total;
        }

        /// <summary>The engine and a storage cart take anything; the others only what they can work with.</summary>
        public bool Accepts(int stock, ResourceDefinition resource)
        {
            if (stock == 0) return true;
            var cart = CartKind(stock - 1);
            return cart != null && Train.HasCart(cart) && (cart.extraStorage > 0 || cart.Uses(resource));
        }

        private TrainStorage[] NewStocks()
        {
            var result = new TrainStorage[journey.carts.Length + 1];
            result[0] = Storage;
            for (int i = 0; i < journey.carts.Length; i++)
                result[i + 1] = new TrainStorage(journey.carts[i].extraStorage > 0 ? journey.carts[i].extraStorage : Balance.cartStock);
            return result;
        }

        /// <summary>Puts something on the train wherever there is room. Returns how much of it fitted.</summary>
        private int Stow(ResourceDefinition resource, int amount)
        {
            var cart = StorageCart;
            int stowed = cart != null && !resource.IsFuel ? StockOf(cart).Add(resource, amount) : 0;
            stowed += Storage.Add(resource, amount - stowed);
            if (cart != null) stowed += StockOf(cart).Add(resource, amount - stowed);
            return stowed;
        }

        /// <summary>The engine only shows logs, so the rest moves to where it can be taken out again.</summary>
        private void MoveInto(CartDefinition cart)
        {
            if (IsReplica || cart.extraStorage <= 0) return;
            foreach (var resource in resources)
                if (!resource.IsFuel) Storage.Remove(resource, StockOf(cart).Add(resource, Storage.Count(resource)));
        }
    }
}
