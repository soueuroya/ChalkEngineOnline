using System;
using System.Collections.Generic;
using System.Linq;

namespace ChalkEngine.Core
{
    public readonly struct NodePlacement
    {
        public readonly int Id;
        public readonly GatherNodeDefinition Definition;
        public readonly float X;

        public NodePlacement(int id, GatherNodeDefinition definition, float x)
        {
            Id = id;
            Definition = definition;
            X = x;
        }
    }

    public readonly struct CreaturePlacement
    {
        public readonly int Id, Kind;
        public readonly float X, Y;
        /// <summary>It never leaves this stretch.</summary>
        public readonly float MinX, MaxX;

        public CreaturePlacement(int id, int kind, float x, float y = 0f, float minX = float.NegativeInfinity, float maxX = float.PositiveInfinity)
        {
            Id = id;
            Kind = kind;
            X = x;
            Y = y;
            MinX = minX;
            MaxX = maxX;
        }
    }

    public sealed class SegmentPlan
    {
        public int Index;
        public float StartX;
        public float EndX;
        public BiomeDefinition Biome;
        /// <summary>Null everywhere but at the end of a stretch.</summary>
        public StationPlan Station;
        public readonly List<NodePlacement> Nodes = new List<NodePlacement>();
        public readonly List<CreaturePlacement> Creatures = new List<CreaturePlacement>();
        public float? BrokenTrackX;
        /// <summary>Usually null.</summary>
        public SecretDefinition Secret;
        public float SecretX;
        /// <summary>Usually null.</summary>
        public PlaceDefinition Place;
        public float PlaceX;
        /// <summary>The cart that lies there, if it is a wreck.</summary>
        public CartDefinition PlaceCart;
    }

    /// <summary>Pure function of (seed, segment index), so host and clients can build the same world.</summary>
    public sealed class WorldGenerator
    {
        public const int CreaturesPerSegment = 16;
        private const int BreakStream = 1 << 24, WildStream = 2 << 24, RouteStream = 3 << 24, StationStream = 4 << 24;
        private const int CartStream = 5 << 24, ShopStream = 6 << 24, SpeedStream = 13 << 24, PackStream = 14 << 24;
        private const int SecretStream = 8 << 24, QuestStream = 9 << 24, HandStream = 10 << 24, ThinStream = 11 << 24,
            VariantStream = 12 << 24;
        private const int PlaceStream = 15 << 24, PlaceKindStream = 16 << 24, PartStream = 17 << 24, RareStream = 18 << 24;
        /// <summary>How far into an endless land its secret may lie, in segments.</summary>
        private const int SecretWithin = 12;
        private const float BreakMargin = 2f;

        private readonly struct Stretch
        {
            public readonly int Start, End;
            public readonly BiomeDefinition Biome;

            public Stretch(int start, int end, BiomeDefinition biome)
            {
                Start = start;
                End = end;
                Biome = biome;
            }
        }

        private readonly JourneyDefinition journey;
        private readonly List<Stretch> route = new List<Stretch>();
        private readonly List<CreatureDefinition> creatures = new List<CreatureDefinition>();
        private readonly Dictionary<int, int> secretSegments = new Dictionary<int, int>();
        private readonly Dictionary<int, int[]> placeSegments = new Dictionary<int, int[]>();
        private readonly List<int> missingParts = new List<int>();
        private readonly PlaceDefinition[] placeKinds;
        private readonly CartDefinition[] wrecks;
        private readonly int seed;
        /// <summary>What the game mode leaves of everything, and how many enemies it adds.</summary>
        private readonly float resources, enemies;

        public readonly float SegmentLength;
        public readonly int SlotsPerSegment;

        /// <summary>Every animal of the journey. Placements refer to it by position.</summary>
        public IReadOnlyList<CreatureDefinition> Creatures => creatures;

        public WorldGenerator(BiomeDefinition biome, int seed) : this(JourneyDefinition.Only(biome), seed)
        {
        }

        public WorldGenerator(JourneyDefinition journey, int seed, GameModeDefinition mode = null)
        {
            this.journey = journey;
            this.seed = seed;
            resources = mode == null ? 1f : mode.resources;
            enemies = mode == null ? 1f : mode.enemies;
            SegmentLength = journey.biomes[0].segmentLength;
            SlotsPerSegment = journey.biomes[0].slotsPerSegment;
            foreach (var biome in journey.biomes)
                foreach (var spawn in biome.creatures)
                    if (!creatures.Contains(spawn.creature)) creatures.Add(spawn.creature);
            foreach (var biome in journey.biomes)
                foreach (var secret in biome.secrets)
                    foreach (var guard in secret.guards)
                        if (!creatures.Contains(guard.creature)) creatures.Add(guard.creature);
            // Nothing to hold up without an eraser. Storage carts are too cheap to be worth a repair.
            wrecks = Array.FindAll(journey.carts, cart => !cart.IsStorage);
            placeKinds = Array.FindAll(journey.places, place => place.kind == PlaceKind.Barricade ? mode == null || mode.hasEraser
                : place.kind != PlaceKind.Wreck || wrecks.Length > 0);
            route.Add(new Stretch(0, journey.HasStations ? journey.firstStretch : int.MaxValue, journey.biomes[0]));
        }

        public BiomeDefinition BiomeOf(int index) => route[StretchOf(index)].Biome;

        public BiomeDefinition BiomeAt(float x) => BiomeOf((int)Math.Floor(x / SegmentLength));

        public bool IsStation(int index) => index >= 0 && index == route[StretchOf(index)].End - 1;

        private int StretchOf(int index)
        {
            while (index >= route[route.Count - 1].End) Extend();
            int stretch = route.Count - 1;
            while (stretch > 0 && index < route[stretch].Start) stretch--;
            return stretch;
        }

        /// <summary>Never the same biome twice in a row.</summary>
        private void Extend()
        {
            var last = route[route.Count - 1];
            var random = new DeterministicRandom(seed, RouteStream + route.Count);
            int current = Array.IndexOf(journey.biomes, last.Biome), next = current;
            if (journey.biomes.Length > 1) next = (current + 1 + random.Index(journey.biomes.Length - 1)) % journey.biomes.Length;
            int length = journey.minStretch + random.Index(journey.maxStretch - journey.minStretch + 1);
            route.Add(new Stretch(last.End, last.End + length, journey.biomes[next]));
        }

        public SegmentPlan Generate(int index)
        {
            var biome = BiomeOf(index);
            var random = new DeterministicRandom(seed, index);
            var plan = new SegmentPlan
            {
                Index = index,
                StartX = index * SegmentLength,
                EndX = (index + 1) * SegmentLength,
                Biome = biome
            };
            if (IsStation(index))
            {
                plan.Station = PlanStation(StretchOf(index), plan);
                return plan;
            }
            bool broken = HasBrokenTrack(index);
            if (broken) plan.BrokenTrackX = plan.EndX - BreakMargin;
            // A break must never ask for materials that cannot be reached. A long train covers the whole
            // segment it is stopped in, so the one after it offers them as well.
            bool complete = broken || HasBrokenTrack(index - 1);
            int rocks = broken ? biome.rocksAtBreak : complete ? 1 : 0;
            bool early = index < biome.earlySegments;

            var picks = new List<GatherNodeDefinition>();
            foreach (var spawn in biome.nodes)
            {
                int count = index == 0 ? spawn.startingCount : early ? spawn.guaranteedEarly : spawn.guaranteedLate;
                if (complete && count < 1) count = 1;
                for (int i = 0; i < count && picks.Count < SlotsPerSegment; i++) picks.Add(spawn.node);
            }
            if (broken)
            {
                // One of everything and enough rocks come first, so they get the best places.
                var kinds = biome.nodes.Select(spawn => spawn.node).ToArray();
                var minerals = kinds.Where(kind => kind.action == ActionKind.Mine).ToArray();
                var first = kinds.ToList();
                for (int i = 0; first.Count(IsRock) < rocks; i++) first.Add(minerals[i % minerals.Length]);
                foreach (var kind in first) picks.Remove(kind);
                picks = first.Concat(picks).Take(SlotsPerSegment).ToList();
            }

            if (index > 0)
            {
                int free = SlotsPerSegment - picks.Count;
                float chance = early ? biome.earlyFillChance : biome.fillChance;
                for (int i = 0; i < free; i++)
                    if (random.Value() < chance) picks.Add(PickWeighted(biome, ref random));
            }

            Place(plan, picks, ref random);
            Thin(plan, rocks);
            Settle(plan);
            Hide(plan);
            Build(plan);
            return plan;
        }

        /// <summary>Takes some of the rocks and bushes away again, and some of everything if the game mode says so. Has its own dice,
        /// so whatever stays is where it was. There is always a tree, and two rocks to begin with.</summary>
        /// <param name="rocks">How many rocks have to stay.</param>
        private void Thin(SegmentPlan plan, int rocks)
        {
            if (plan.Index == 0) rocks = 2;
            var random = new DeterministicRandom(seed, ThinStream + plan.Index);
            for (int i = plan.Nodes.Count - 1; i >= 0; i--)
            {
                var kind = plan.Nodes[i].Definition;
                bool isTree = kind.action == ActionKind.Chop;
                if (random.Value() < (isTree || plan.Index == 0 ? resources : resources * journey.abundance)) continue;
                // The first ones lie where a train that stops at a break does not cover them.
                int needed = isTree ? 1 : IsRock(kind) ? rocks : 0;
                if (plan.Nodes.Take(i).Count(node => node.Definition.action == kind.action) < needed) continue;
                plan.Nodes.RemoveAt(i);
            }
        }

        private static bool IsRock(GatherNodeDefinition kind) => kind.action == ActionKind.Mine;

        private StationPlan PlanStation(int number, SegmentPlan segment)
        {
            var random = new DeterministicRandom(seed, StationStream + number);
            // Shops and carts are dealt like cards, so that everything turns up before anything comes back.
            // Only stations that have a shop, or a yard, draw from its cards.
            int shops = CountBefore(number, HasShop), yards = CountBefore(number, HasYard);
            var shop = journey.shops[Deal(ShopStream, shops / journey.shops.Length, journey.shops.Length)[shops % journey.shops.Length]];
            var station = new StationPlan
            {
                Number = number, StartX = segment.StartX, EndX = segment.EndX, Shop = shop,
                HasBoard = HasBoard(number), HasShop = HasShop(number), HasYard = HasYard(number)
            };
            if (station.HasShop) Stock(station, shop, ref random);
            if (station.HasYard) Park(station, yards, ref random);
            station.Quests = QuestsAt(number);
            if (journey.hands.Length > 0)
            {
                random = new DeterministicRandom(seed, HandStream + number);
                station.HandGold = journey.handGold.x + random.Index(journey.handGold.y - journey.handGold.x + 1);
                station.Hands = Shuffled(journey.hands.Length, ref random);
            }
            return station;
        }

        private const int BoardPart = 0, ShopPart = 1, YardPart = 2;

        private bool HasBoard(int station) => MissingAt(station) != BoardPart;
        private bool HasShop(int station) => MissingAt(station) != ShopPart;
        private bool HasYard(int station) => MissingAt(station) != YardPart;

        /// <summary>What this station does not have, or -1. Never the same thing twice in a row, so whatever one station lacks,
        /// the next one has.</summary>
        private int MissingAt(int station)
        {
            while (missingParts.Count <= station)
            {
                int count = missingParts.Count;
                var random = new DeterministicRandom(seed, PartStream + count);
                missingParts.Add(count == 0 ? random.Index(3) : (missingParts[count - 1] + 1 + random.Index(2)) % 3);
            }
            return new DeterministicRandom(seed, PartStream + (1 << 20) + station).Value() < journey.completeStation ? -1 : missingParts[station];
        }

        private static int CountBefore(int number, Func<int, bool> has)
        {
            int count = 0;
            for (int i = 0; i < number; i++)
                if (has(i)) count++;
            return count;
        }

        private void Stock(StationPlan station, JourneyDefinition.Shop shop, ref DeterministicRandom random)
        {
            var staple = journey.staple;
            var goods = shop.goods.Where(good => good != staple && Array.IndexOf(journey.rareGoods, good) < 0).ToList();
            while (goods.Count > journey.goodsPerShop - (staple != null ? 1 : 0)) goods.RemoveAt(random.Index(goods.Count));
            var rare = shop.goods.Where(good => Array.IndexOf(journey.rareGoods, good) >= 0).ToArray();
            var luck = new DeterministicRandom(seed, RareStream + station.Number);
            if (rare.Length > 0 && luck.Value() < journey.rareGoodChance)
            {
                if (goods.Count >= journey.goodsPerShop - (staple != null ? 1 : 0)) goods.RemoveAt(goods.Count - 1);
                goods.Add(rare[luck.Index(rare.Length)]);
            }
            if (staple != null) goods.Insert(0, staple);
            station.Goods = new StationPlan.Good[goods.Count];
            for (int i = 0; i < goods.Count; i++)
            {
                var rate = goods[i] == staple ? journey.stapleRate : journey.buyRate;
                station.Goods[i] = new StationPlan.Good(goods[i], random.Range(rate.x, rate.y));
            }
        }

        /// <param name="number">Counts the stations that have a yard.</param>
        private void Park(StationPlan station, int number, ref DeterministicRandom random)
        {
            int carts = journey.carts.Length, each = Math.Min(journey.cartsPerStation, carts);
            // One of every two stations has a faster engine in place of its last cart, and that cart comes up at the next one.
            bool hasSpeed = SellsSpeed(number);
            int dealt = (number / 2 * (journey.speedGold > 0 ? 2 * each - 1 : 2 * each)) + (number % 2 == 0 ? 0 : SellsSpeed(number - 1) ? each - 1 : each);
            station.Carts = new StationPlan.CartOffer[each];
            for (int i = 0; i < each; i++)
            {
                int card = dealt + i;
                var cart = journey.carts[Deal(CartStream, card / carts, carts)[card % carts]];
                if (i > 0 && station.Carts[0].Cart == cart) cart = journey.carts[(IndexOfCart(cart) + 1) % carts];
                float spread = random.Range(1f - journey.cartPriceSpread, 1f + journey.cartPriceSpread);
                station.Carts[i] = new StationPlan.CartOffer(cart, Math.Max(1, (int)Math.Round(cart.gold * spread)));
            }
            if (hasSpeed)
            {
                var price = new DeterministicRandom(seed, SpeedStream + number);
                station.SpeedGold = Math.Max(1, (int)Math.Round(journey.speedGold * price.Range(1f - journey.cartPriceSpread, 1f + journey.cartPriceSpread)));
            }
        }

        private int IndexOfCart(CartDefinition cart) => Array.IndexOf(journey.carts, cart);

        private bool SellsSpeed(int number) => journey.speedGold > 0
            && new DeterministicRandom(seed, SpeedStream + (1 << 20) + number / 2).Index(2) == number % 2;

        // ---------------------------------------------------------------- secrets

        /// <summary>The secret of this segment, or null.</summary>
        public SecretDefinition SecretAt(int index)
        {
            if (index < 0) return null;
            int stretch = StretchOf(index);
            return route[stretch].Biome.secrets.Length > 0 && SecretSegment(stretch) == index ? SecretOf(stretch) : null;
        }

        /// <summary>Dealt like cards, so that all the secrets of a land turn up before one comes back.</summary>
        private SecretDefinition SecretOf(int stretch)
        {
            var biome = route[stretch].Biome;
            int visit = 0;
            for (int i = 0; i < stretch; i++)
                if (route[i].Biome == biome) visit++;
            int count = biome.secrets.Length, land = Array.IndexOf(journey.biomes, biome);
            return biome.secrets[Deal(VariantStream + (land << 16), visit / count, count)[visit % count]];
        }

        /// <summary>At most one per stretch, away from stations and broken track. The first stretch always has one.</summary>
        private int SecretSegment(int stretch)
        {
            if (secretSegments.TryGetValue(stretch, out int known)) return known;
            var land = route[stretch];
            var random = new DeterministicRandom(seed, SecretStream + stretch);
            bool exists = random.Value() < land.Biome.secretChance || stretch == 0;
            var free = new List<int>();
            for (int i = land.Start + 2; exists && i < Math.Min(land.End, land.Start + SecretWithin) - 2; i++)
                if (!HasBrokenTrack(i) && !HasBrokenTrack(i - 1)) free.Add(i);
            return secretSegments[stretch] = free.Count == 0 ? -1 : free[random.Index(free.Count)];
        }

        /// <summary>Puts the secret in the middle. What grows there moves aside, so nothing is lost.</summary>
        private void Hide(SegmentPlan plan)
        {
            var secret = SecretAt(plan.Index);
            if (secret == null) return;
            plan.Secret = secret;
            float middle = plan.SecretX = (plan.StartX + plan.EndX) * 0.5f;
            MakeRoom(plan, middle, secret.clearance);
            foreach (var guard in secret.guards)
                if (plan.Creatures.Count < CreaturesPerSegment)
                    plan.Creatures.Add(new CreaturePlacement(plan.Index * CreaturesPerSegment + plan.Creatures.Count,
                        creatures.IndexOf(guard.creature), middle + guard.x, guard.y, middle + guard.left, middle + guard.right));
        }

        private void MakeRoom(SegmentPlan plan, float middle, float clearance)
        {
            float half = SegmentLength * 0.5f;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                var node = plan.Nodes[i];
                float away = node.X - middle, side = away < 0f ? -1f : 1f;
                float x = middle + side * (clearance + Math.Abs(away) * (half - clearance) / half);
                plan.Nodes[i] = new NodePlacement(node.Id, node.Definition, x);
            }
        }

        // ---------------------------------------------------------------- places

        /// <summary>The segments of a stretch that have a place, away from its secret, its station and broken track.</summary>
        private int[] PlacesIn(int stretch)
        {
            if (placeSegments.TryGetValue(stretch, out var known)) return known;
            var land = route[stretch];
            var random = new DeterministicRandom(seed, PlaceStream + stretch);
            int count = random.Value() < journey.secondPlaceChance ? 2 : 1, secret = SecretSegment(stretch);
            var free = new List<int>();
            // Whoever starts out has enough to learn at first.
            for (int i = land.Start + (stretch == 0 ? 3 : 1); i < Math.Min(land.End, land.Start + SecretWithin) - 1; i++)
                if (i != secret && !HasBrokenTrack(i)) free.Add(i);
            var chosen = new List<int>();
            while (chosen.Count < count && free.Count > 0)
            {
                int index = free[random.Index(free.Count)];
                chosen.Add(index);
                free.RemoveAll(i => Math.Abs(i - index) < 2);
            }
            return placeSegments[stretch] = chosen.ToArray();
        }

        private void Build(SegmentPlan plan)
        {
            if (placeKinds.Length == 0) return;
            int stretch = StretchOf(plan.Index), which = Array.IndexOf(PlacesIn(stretch), plan.Index);
            if (which < 0) return;
            int card = stretch * 2 + which, kinds = placeKinds.Length;
            plan.Place = placeKinds[Deal(PlaceKindStream, card / kinds, kinds)[card % kinds]];
            plan.PlaceX = (plan.StartX + plan.EndX) * 0.5f;
            if (plan.Place.kind == PlaceKind.Wreck)
                plan.PlaceCart = wrecks[new DeterministicRandom(seed, PlaceKindStream + (1 << 20) + plan.Index).Index(wrecks.Length)];
            MakeRoom(plan, plan.PlaceX, plan.Place.clearance);
        }

        // ---------------------------------------------------------------- jobs

        /// <summary>What hangs on the notice board of a station. Never two of a kind.</summary>
        public QuestPlan[] QuestsAt(int station)
        {
            if (station < 0 || journey.quests.Length == 0 || !HasBoard(station)) return Array.Empty<QuestPlan>();
            while (route.Count <= station + 1) Extend();
            var ahead = route[station + 1].Biome;
            var random = new DeterministicRandom(seed, QuestStream + station);
            var plans = new List<QuestPlan>();
            foreach (int card in Shuffled(journey.quests.Length, ref random))
            {
                if (plans.Count == journey.questsPerStation) break;
                var plan = PlanQuest(journey.quests[card], ahead, ref random);
                if (plan == null) continue;
                plan.Id = RunSession.Address(station, plans.Count);
                plan.SkipsOne = plan.Kind != QuestKind.Hunt && !HasBoard(station + 1);
                if (plan.Kind != QuestKind.Hunt) plan.Station = station + (plan.SkipsOne ? 2 : 1);
                plans.Add(plan);
            }
            return plans.ToArray();
        }

        /// <summary>Only asks for what the land ahead has to offer.</summary>
        private QuestPlan PlanQuest(QuestDefinition quest, BiomeDefinition ahead, ref DeterministicRandom random)
        {
            var plan = new QuestPlan { Kind = quest.kind, Title = quest.displayName };
            float gold = quest.gold.x + random.Index(quest.gold.y - quest.gold.x + 1), size = random.Range(quest.size.x, quest.size.y);
            if (quest.kind == QuestKind.Bring)
            {
                var wanted = ahead.nodes.SelectMany(spawn => spawn.node.drops).Select(drop => drop.resource)
                    .Where(resource => resource.goldValue > 0 && resource != journey.currency).Distinct().ToArray();
                if (wanted.Length == 0) return null;
                plan.Resource = wanted[random.Index(wanted.Length)];
                plan.Amount = Math.Max(2, (int)Math.Round(size / plan.Resource.goldValue));
                gold += plan.Amount * plan.Resource.goldValue * quest.goldForWork;
            }
            else if (quest.kind == QuestKind.Hunt)
            {
                var wanted = quest.creatures.Where(c => ahead.creatures.Any(spawn => spawn.creature == c)).ToArray();
                if (wanted.Length == 0) return null;
                plan.Creature = wanted[random.Index(wanted.Length)];
                plan.Amount = Math.Max(1, (int)Math.Round(size / plan.Creature.huntWork));
                gold += plan.Amount * plan.Creature.huntWork * quest.goldForWork;
            }
            plan.Gold = Math.Max(1, (int)Math.Round(gold));
            return plan;
        }

        private int[] Deal(int stream, int round, int count)
        {
            var random = new DeterministicRandom(seed, stream + round);
            return Shuffled(count, ref random);
        }

        /// <summary>Has its own dice, so that changing the wildlife leaves the trees and rocks of a seed alone.</summary>
        private void Settle(SegmentPlan plan)
        {
            var random = new DeterministicRandom(seed, WildStream + plan.Index);
            float share = plan.Index == 0 ? 1f : journey.abundance;
            var pack = new DeterministicRandom(seed, PackStream + plan.Index);
            float enemies = this.enemies * Growth(plan.Index);
            foreach (var spawn in plan.Biome.creatures)
            {
                bool hostile = spawn.creature.IsHostile;
                for (int i = 0; i < spawn.upTo; i++)
                    Settle(plan, spawn, spawn.chance * share * (hostile ? Math.Min(1f, enemies) : resources), ref random);
                for (float more = enemies - 1f; hostile && more > 0f; more--)
                    for (int i = 0; i < spawn.upTo; i++) Settle(plan, spawn, spawn.chance * share * Math.Min(1f, more), ref pack);
            }
        }

        /// <summary>How many times the usual number of enemies live this far down the line.</summary>
        public float Growth(int index) =>
            Math.Min(journey.mostEnemies, 1f + Math.Max(0, index - journey.calmSegments) * journey.enemyGrowth);

        private void Settle(SegmentPlan plan, BiomeDefinition.CreatureSpawn spawn, float chance, ref DeterministicRandom random)
        {
            float roll = random.Value(), place = random.Range(0.08f, 0.92f);
            if (plan.Index < spawn.firstSegment || roll >= chance || plan.Creatures.Count >= CreaturesPerSegment) return;
            plan.Creatures.Add(new CreaturePlacement(plan.Index * CreaturesPerSegment + plan.Creatures.Count,
                creatures.IndexOf(spawn.creature), plan.StartX + place * SegmentLength,
                spawn.creature.attack == AttackStyle.Dive ? spawn.creature.altitude : 0f));
        }

        public bool HasBrokenTrack(int index)
        {
            // Never two in a row: a segment only breaks if the one before it did not roll a break.
            // Never next to a station either, where there is nothing to repair it with.
            return RollsBreak(index) && !RollsBreak(index - 1) && !IsStation(index) && !IsStation(index + 1);
        }

        private bool RollsBreak(int index)
        {
            if (index < 0) return false;
            var biome = BiomeOf(index);
            return index >= biome.firstBrokenTrackSegment
                && new DeterministicRandom(seed, BreakStream + index).Value() < biome.brokenTrackChance;
        }

        private static GatherNodeDefinition PickWeighted(BiomeDefinition biome, ref DeterministicRandom random)
        {
            float total = 0f;
            foreach (var spawn in biome.nodes) total += spawn.weight;
            float roll = random.Value() * total;
            foreach (var spawn in biome.nodes)
            {
                roll -= spawn.weight;
                if (roll < 0f) return spawn.node;
            }
            return biome.nodes[biome.nodes.Length - 1].node;
        }

        private static int[] Shuffled(int count, ref DeterministicRandom random)
        {
            var order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            for (int i = count - 1; i > 0; i--)
            {
                int j = random.Index(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        private void Place(SegmentPlan plan, List<GatherNodeDefinition> picks, ref DeterministicRandom random)
        {
            int slots = SlotsPerSegment;
            var order = Shuffled(slots, ref random);
            float usable = SegmentLength - BreakMargin * 2f;
            float width = usable / slots;
            if (plan.BrokenTrackX.HasValue)
            {
                // Guaranteed nodes come first in the picks, so hand them the slots a stopped train will not cover.
                float limit = plan.BrokenTrackX.Value - plan.Biome.breakClearance;
                bool Clear(int slot) => plan.StartX + BreakMargin * 0.5f + (slot + 0.7f) * width < limit;
                order = order.OrderBy(slot => Clear(slot) ? 0 : 1).ToArray();
            }
            for (int i = 0; i < picks.Count; i++)
            {
                int slot = order[i];
                float x = plan.StartX + BreakMargin * 0.5f + (slot + 0.5f) * width + random.Range(-0.2f, 0.2f) * width;
                plan.Nodes.Add(new NodePlacement(plan.Index * slots + slot, picks[i], x));
            }
        }
    }
}
