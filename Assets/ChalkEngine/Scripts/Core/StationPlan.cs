using System;

namespace ChalkEngine.Core
{
    /// <summary>What one station offers. Follows from the seed alone, so nobody has to send it.</summary>
    public sealed class StationPlan
    {
        public readonly struct Good
        {
            public readonly ResourceDefinition Resource;
            /// <summary>Asking price as a share of what it is worth.</summary>
            public readonly float Rate;

            public Good(ResourceDefinition resource, float rate)
            {
                Resource = resource;
                Rate = rate;
            }
        }

        public readonly struct CartOffer
        {
            public readonly CartDefinition Cart;
            public readonly int Gold;

            public CartOffer(CartDefinition cart, int gold)
            {
                Cart = cart;
                Gold = gold;
            }
        }

        /// <summary>Counts from 0 along the line.</summary>
        public int Number;
        public float StartX, EndX;
        public JourneyDefinition.Shop Shop;
        /// <summary>The three things a station can have: a notice board with jobs and passengers, a shop that sells and buys,
        /// and a yard with carts and faster engines. Usually one of them is missing.</summary>
        public bool HasBoard = true, HasShop = true, HasYard = true;
        public string Name => HasShop ? Shop.displayName : "Train yard";
        /// <summary>What is missing, for the sign ahead of it. Empty if nothing is.</summary>
        public string Lacks => !HasBoard ? "no jobs" : !HasShop ? "no shop" : !HasYard ? "no carts" : "";
        public Good[] Goods = Array.Empty<Good>();
        public CartOffer[] Carts = Array.Empty<CartOffer>();
        /// <summary>A faster engine is on offer for this much gold, in place of the last cart. 0 if there is none.</summary>
        public int SpeedGold;
        public QuestPlan[] Quests = Array.Empty<QuestPlan>();
        /// <summary>Who looks for work here: positions in the journey's list of hands, in the order they are asked.</summary>
        public int[] Hands = Array.Empty<int>();
        public int HandGold;

        public bool Sells(ResourceDefinition resource) => Array.Exists(Goods, good => good.Resource == resource);
    }
}
