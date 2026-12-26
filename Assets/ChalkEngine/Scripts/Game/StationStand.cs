using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>One spot at a station where the crew can trade.</summary>
    public sealed class StationStand : Interactable
    {
        public enum Kind
        {
            Notice,
            Keeper,
            Goods,
            Cart,
            Hand
        }

        /// <summary>Where somebody looking for work stands, from the left end of the station.</summary>
        public const float HandX = 3.9f;

        [SerializeField] private Kind kind;
        [Tooltip("Which of the station's goods or carts stands here.")]
        [SerializeField] private int offer;
        [SerializeField] private SpriteRenderer picture;
        [Tooltip("Room for the picture.")]
        [SerializeField] private Vector2 pictureSize;

        [Header("What it costs, for everybody to see")]
        [SerializeField] private Canvas priceTag;
        [SerializeField] private Price[] prices;

        [System.Serializable]
        private struct Price
        {
            public RectTransform frame;
            public UnityEngine.UI.Image icon;
            public UnityEngine.UI.Text amount;
        }

        private static readonly Color TooDear = new Color(1f, 0.55f, 0.5f);

        private StationPlan station;
        private float nextLook;
        private Vector3? pictureRest;
        private int page;
        private bool shown;
        private readonly System.Collections.Generic.List<Paper> papers = new System.Collections.Generic.List<Paper>();

        /// <summary>A job on offer, or one the crew has taken on that pays here.</summary>
        private struct Paper
        {
            public QuestPlan Plan;
            public QuestState Taken;
            public int Offer;
        }

        public Kind StandKind => kind;
        public int Offer => offer;
        public StationPlan Station => station;

        public void Setup(RunController run, StationPlan plan)
        {
            bool empty = kind == Kind.Goods && offer >= plan.Goods.Length || kind == Kind.Cart && offer >= plan.Carts.Length
                || kind == Kind.Notice && !plan.HasBoard || kind == Kind.Keeper && !plan.HasShop;
            gameObject.SetActive(!empty);
            if (empty) return;
            Bind(run);
            station = plan;
            page = 0;
            nextLook = 0f;
            shown = false;
            if (priceTag != null) priceTag.enabled = false;
            if (picture == null || kind == Kind.Hand) return;
            pictureRest ??= picture.transform.localPosition;
            Show(kind != Kind.Cart ? plan.Goods[offer].Resource.icon : IsSpeed ? run.Session.SpeedPicture : plan.Carts[offer].Cart.sprite);
        }

        private void Show(Sprite sprite)
        {
            if (picture.sprite == sprite && shown) return;
            shown = true;
            picture.sprite = sprite;
            var bounds = picture.sprite.bounds;
            float scale = Mathf.Min(pictureSize.x / bounds.size.x, pictureSize.y / bounds.size.y);
            picture.transform.localScale = Vector3.one * scale;
            picture.transform.localPosition = pictureRest.Value - bounds.center * scale;
        }

        public override bool IsAvailable => base.IsAvailable && transform.position.x < Run.Session.FrontierX
            && !Run.Session.IsBehindEngine(transform.position.x) && (kind != Kind.Hand || Hand != null);

        /// <summary>A held key sells or buys on, but never takes on a job or a cart by accident.</summary>
        public override bool Repeats => kind == Kind.Goods || kind == Kind.Keeper;

        public override string Title => kind switch
        {
            Kind.Notice => Papers.Count == 0 ? "notice board" : papers[Page].Plan.Text,
            Kind.Hand => $"{Hand.displayName} looking for work",
            Kind.Keeper => station.Shop.displayName.ToLowerInvariant(),
            Kind.Goods => Good.Resource.displayName.ToLowerInvariant(),
            _ when IsSpeed => $"faster engine - {Mathf.RoundToInt(Run.Session.Balance.speedUpgrade * 100f)}% more speed ({Run.Session.Train.SpeedUpgrades + 1} of {Run.Session.Balance.maxSpeedUpgrades})",
            _ => $"{Cart.Cart.displayName.ToLowerInvariant()} - {Cart.Cart.description}"
        };

        public override string Prompt(PlayerState player)
        {
            switch (kind)
            {
                case Kind.Notice:
                    if (Papers.Count == 0) return Key("E", "read", CanInteract(player));
                    string next = papers.Count > 1 ? Key("Q", "next note", ActionResult.Ok()) : "";
                    return Keys(next, Key("E", papers[Page].Taken != null ? "hand in" : "take the job", CanInteract(player)));
                case Kind.Hand: return Key("E", "hire", CanInteract(player));
                case Kind.Goods: return Key("E", "buy", CanInteract(player));
                case Kind.Cart: return Key("E", IsSpeed ? "upgrade the engine" : "buy this cart", CanInteract(player));
                default:
                    var wares = Wares(player);
                    if (wares == null) return Key("E", "sell", CanInteract(player));
                    int held = Held(player).Amount;
                    return Keys(held > 1 ? Key("Q", $"sell all {held}", CanSell(player, held)) : "",
                        Key("E", $"sell 1 {wares.displayName.ToLowerInvariant()}", CanInteract(player)));
            }
        }

        public override string Details(PlayerState player) => kind == Kind.Hand ? Terms(player)
            : $"{Terms(player)}   {(Terms(player).Length > 0 ? EnergyNote(player, ActionKind.Trade) : "")}".Trim();

        private string Terms(PlayerState player)
        {
            var session = Run.Session;
            switch (kind)
            {
                case Kind.Notice:
                    if (Papers.Count == 0) return "";
                    string number = papers.Count > 1 ? $"note {Page + 1} of {papers.Count}   " : "";
                    return $"{number}pays {session.Reward(player, papers[Page].Plan)} gold";
                case Kind.Hand: return $"{station.HandGold} gold";
                case Kind.Goods: return $"{RunSession.BuyPrice(Good)} gold";
                case Kind.Cart: return RunSession.Describe(CartCost);
                default:
                    var wares = Wares(player);
                    return wares == null ? "" : $"{session.SellPrice(player, station, wares)} gold each";
            }
        }

        public override ActionResult CanInteract(PlayerState player) => kind switch
        {
            Kind.Notice => CheckPaper(player),
            Kind.Hand => Run.Session.CanHire(player, station),
            Kind.Goods => Run.Session.CanBuy(player, station, offer),
            Kind.Cart when IsSpeed => Run.Session.CanBuySpeed(player, station),
            Kind.Cart => Run.Session.CanBuyCart(player, station, offer),
            _ => CanSell(player, 1)
        };

        public override ActionResult Interact(PlayerState player) => kind switch
        {
            Kind.Notice => UsePaper(player),
            Kind.Hand => Run.Request(player, new RunCommand(CommandKind.Hire, station.Number)),
            Kind.Goods => Run.Request(player, new RunCommand(CommandKind.Buy, RunSession.Address(station.Number, offer))),
            Kind.Cart when IsSpeed => Run.Request(player, new RunCommand(CommandKind.BuySpeed, station.Number)),
            Kind.Cart => Run.Request(player, new RunCommand(CommandKind.BuyCart, RunSession.Address(station.Number, offer))),
            _ => Sell(player, 1)
        };

        public override ActionResult InteractSecondary(PlayerState player)
        {
            if (kind == Kind.Notice)
            {
                page = Papers.Count == 0 ? 0 : (Page + 1) % papers.Count;
                return ActionResult.Ok();
            }
            var wares = kind == Kind.Keeper ? Wares(player) : null;
            return wares == null ? ActionResult.Fail(null) : Sell(player, Held(player).Amount);
        }

        private CharacterClassDefinition Hand => Run.Session.HandAt(station);
        private int Page => Mathf.Clamp(page, 0, Mathf.Max(0, papers.Count - 1));

        /// <summary>What pays here first, then what is on offer.</summary>
        private System.Collections.Generic.List<Paper> Papers
        {
            get
            {
                papers.Clear();
                foreach (var quest in Run.Session.Quests)
                    if (RunSession.IsFor(quest, station)) papers.Add(new Paper { Plan = quest.Plan, Taken = quest });
                for (int i = 0; i < station.Quests.Length; i++)
                    if (Run.Session.FindQuest(station.Quests[i].Id) == null) papers.Add(new Paper { Plan = station.Quests[i], Offer = i });
                return papers;
            }
        }

        private ActionResult CheckPaper(PlayerState player)
        {
            if (Papers.Count == 0) return ActionResult.Fail("No jobs left here");
            var paper = papers[Page];
            return paper.Taken != null ? Run.Session.CanFinish(player, station, paper.Taken) : Run.Session.CanAccept(player, station, paper.Offer);
        }

        private ActionResult UsePaper(PlayerState player)
        {
            if (Papers.Count == 0) return ActionResult.Fail("No jobs left here");
            var paper = papers[Page];
            return Run.Request(player, paper.Taken != null
                ? new RunCommand(CommandKind.FinishQuest, paper.Taken.Id, station.Number)
                : new RunCommand(CommandKind.AcceptQuest, RunSession.Address(station.Number, paper.Offer)));
        }

        private void Update()
        {
            if (station == null) return;
            if (priceTag != null) ShowPrice();
            if (kind != Kind.Hand) return;
            var hand = Hand;
            picture.enabled = hand != null;
            if (hand == null) return;
            var idle = hand.animations.Find(CharacterMotion.Idle);
            picture.sprite = idle.frames[(int)(Time.time * idle.framesPerSecond) % idle.frames.Length];
        }

        /// <summary>Icons and amounts below the goods. Red is what the crew is short of.</summary>
        private void ShowPrice()
        {
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.2f;
            var player = Run.LocalPlayer?.State;
            // Once the engine takes no more, a cart stands here instead.
            if (kind == Kind.Cart && station.SpeedGold > 0) Show(IsSpeed ? Run.Session.SpeedPicture : Cart.Cart.sprite);
            bool sold = kind == Kind.Cart && !IsSpeed && Run.Session.Train.HasCart(Cart.Cart);
            priceTag.enabled = player != null && !sold && transform.position.x < Run.Session.FrontierX;
            if (!priceTag.enabled) return;
            var cost = kind == Kind.Cart ? CartCost
                : new[] { new ResourceAmount(Run.Session.Currency, RunSession.BuyPrice(Good)) };
            for (int i = 0; i < prices.Length; i++)
            {
                prices[i].frame.gameObject.SetActive(i < cost.Length);
                if (i >= cost.Length) continue;
                var place = prices[i].frame.anchoredPosition;
                prices[i].frame.anchoredPosition = new Vector2((i - (cost.Length - 1) * 0.5f) * (prices[i].frame.rect.width + 4f), place.y);
                prices[i].icon.sprite = cost[i].resource.icon;
                prices[i].icon.color = cost[i].resource.tint;
                prices[i].amount.text = cost[i].amount.ToString();
                prices[i].amount.color = Run.Session.Available(player, cost[i].resource) < cost[i].amount ? TooDear : Color.white;
            }
        }

        private StationPlan.Good Good => station.Goods[offer];
        private StationPlan.CartOffer Cart => station.Carts[offer];
        /// <summary>A faster engine stands here in place of the cart.</summary>
        public bool IsSpeed => kind == Kind.Cart && Run.Session.OffersSpeed(station, offer);
        private ResourceAmount[] CartCost => IsSpeed ? Run.Session.SpeedPrice(station) : Run.Session.CartPrice(Cart);

        private ResourceDefinition Wares(PlayerState player) =>
            Run.Session.FindSellable(player, station, Run.SlotOf(player));

        private InventorySlot Held(PlayerState player) => player.Inventory[Run.SlotOf(player)];

        private ActionResult CanSell(PlayerState player, int amount) =>
            Run.Session.CanSell(player, station, Wares(player), amount, Run.SlotOf(player));

        /// <summary>Only what lies in the selected slot. The same thing in another slot is kept.</summary>
        private ActionResult Sell(PlayerState player, int amount) => Run.Request(player, new RunCommand(CommandKind.Sell,
            Run.Session.IndexOf(Wares(player)), station.Number, amount, Run.SlotOf(player) + 1));
    }
}
