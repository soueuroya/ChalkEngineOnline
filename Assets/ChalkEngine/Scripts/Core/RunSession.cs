using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    public enum RunEndReason
    {
        None,
        TrainErased,
        TrainDestroyed
    }

    /// <summary>What the crew did wrong, so that the game can tell them.</summary>
    public enum RunEndCause
    {
        None,
        DroveIntoBrokenTrack,
        StuckAtBrokenTrack,
        OutOfFuel,
        StoodStill,
        TooSlow,
        BridgeGaveWay
    }

    public sealed class NodeState
    {
        public readonly int Id;
        public readonly GatherNodeDefinition Definition;
        public readonly float X;
        /// <summary>Resources already taken out.</summary>
        public int Taken { get; internal set; }
        public bool IsDepleted => Taken >= Definition.TotalDrops;

        public NodeState(NodePlacement placement)
        {
            Id = placement.Id;
            Definition = placement.Definition;
            X = placement.X;
        }
    }

    public sealed class TrackBreak
    {
        public readonly float X;
        public bool IsRepaired { get; internal set; }

        /// <summary>The segment it lies in.</summary>
        public readonly int Id;

        public TrackBreak(float x, int id = 0)
        {
            X = x;
            Id = id;
        }
    }

    /// <summary>
    /// A failure with a message means "not now, because..." and is shown greyed out.
    /// A failure without one means there is nothing to offer, so no prompt is shown at all.
    /// </summary>
    public readonly struct ActionResult
    {
        public readonly bool Success;
        public readonly string Message;

        private ActionResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }

        public static ActionResult Ok(string message = null) => new ActionResult(true, message);
        public static ActionResult Fail(string message) => new ActionResult(false, message);
    }

    /// <summary>
    /// All state and rules for one run, free of scene objects. In co-op the host owns the one that counts;
    /// guests hold a replica that follows it and send their commands over.
    /// </summary>
    public sealed partial class RunSession
    {
        private readonly WorldGenerator generator;
        private readonly List<PlayerState> players = new List<PlayerState>();
        private readonly List<TrackBreak> breaks = new List<TrackBreak>();
        private readonly JourneyDefinition journey;
        private DeterministicRandom lootRandom;
        private int nextSegment;
        private int nextPlayer;
        private int firstSegment;

        public readonly GameBalance Balance;
        public readonly int Seed;
        /// <summary>Null for the usual rules.</summary>
        public readonly GameModeDefinition Mode;
        public readonly TrainState Train;
        public readonly EraserState Eraser;
        /// <summary>The store on the engine. Carts have their own, see <see cref="StockOf"/>.</summary>
        public readonly TrainStorage Storage;

        public IReadOnlyList<PlayerState> Players => players;
        public RunEndReason EndReason { get; private set; }
        public RunEndCause EndCause { get; private set; }
        public bool IsOver => EndReason != RunEndReason.None;
        public float FrontierX => Train.FrontX + Balance.drawAhead;
        public float EraserGap => Train.RearX - Eraser.X;

        public event Action<SegmentPlan, IReadOnlyList<NodeState>, TrackBreak> SegmentGenerated;
        public event Action<NodeState, ResourceAmount> LootDropped;
        public event Action<RunEndReason> Ended;

        /// <summary>A run through a single biome, without stations.</summary>
        public RunSession(GameBalance balance, BiomeDefinition biome, int seed) : this(balance, JourneyDefinition.Only(biome), seed)
        {
        }

        public RunSession(GameBalance balance, JourneyDefinition journey, int seed, GameModeDefinition mode = null)
        {
            Balance = balance;
            Storage = new TrainStorage(balance.storageCapacity);
            this.journey = journey;
            Seed = seed;
            Mode = mode;
            stocks = NewStocks();
            generator = new WorldGenerator(journey, seed, mode);
            lootRandom = new DeterministicRandom(seed, -1);
            wildRandom = new DeterministicRandom(seed, -2);
            Train = new TrainState(balance);
            Eraser = new EraserState(balance, Train.RearX, mode == null || mode.hasEraser);
            ListResources();
            Train.Crashed += _ => FailQuests(plan => plan.Kind == QuestKind.Escort);
        }

        public PlayerState AddPlayer(CharacterClassDefinition characterClass)
        {
            var player = new PlayerState(characterClass, Balance, nextPlayer++);
            players.Add(player);
            return player;
        }

        public void Tick(float deltaTime)
        {
            if (IsOver) return;
            GenerateAhead();
            if (IsReplica)
            {
                GlideAlong(deltaTime);
                return;
            }
            Train.Tick(deltaTime, NextBreak()?.X ?? float.PositiveInfinity);
            if (Eraser.Exists) Eraser.Tick(deltaTime, Train);
            else Eraser.Trail(LastX());
            foreach (var player in players)
            {
                player.Tick(deltaTime, Balance);
                FindDeck(player, deltaTime);
            }
            TickPlaces();
            TickWildlife(deltaTime);

            if (Train.Health <= 0) End(RunEndReason.TrainDestroyed);
            else if (Eraser.X >= Train.RearX && !LoseCart()) End(RunEndReason.TrainErased);
        }

        /// <summary>Where the last of the crew is, or the end of the train.</summary>
        private float LastX()
        {
            float last = Train.RearX;
            foreach (var player in players)
                if (player.IsPlaced && !player.IsErased) last = Math.Min(last, player.X);
            return last;
        }

        /// <summary>The first unrepaired break still ahead of (or stopping) the train.</summary>
        public TrackBreak NextBreak()
        {
            foreach (var trackBreak in breaks)
                if (!trackBreak.IsRepaired) return trackBreak;
            return null;
        }

        /// <summary>The engine stands in front of this spot, so nobody can get at it. Carts are never in the way.</summary>
        public bool IsBehindEngine(float x) => x > Train.EngineRearX - 0.2f && x < Train.FrontX + 0.1f;

        public int EnergyCost(PlayerState player, ActionKind action)
        {
            // Foraging is free for everyone, otherwise a player at 0 energy could never recover.
            if (action == ActionKind.Forage || player.Class.IsSpecialty(action)) return 0;
            return Balance.offSpecialtyEnergyCost;
        }

        public float WorkSpeed(PlayerState player, ActionKind action) =>
            action == ActionKind.RepairTrain || action == ActionKind.RepairTrack ? player.Class.repairSpeed :
            player.Class.IsSpecialty(action) ? player.Class.specialtySpeed : 1f;

        public ActionResult CanWork(PlayerState player, ActionKind action)
        {
            if (IsOver || player.IsErased) return ActionResult.Fail(null);
            return player.Energy < EnergyCost(player, action)
                ? ActionResult.Fail("Too tired - eat something")
                : ActionResult.Ok();
        }

        /// <summary>A node is paid for once, by the first tap on it.</summary>
        public ActionResult CanGather(PlayerState player, NodeState node)
        {
            if (IsOver || player.IsErased || node.IsDepleted || IsBehindEngine(node.X)) return ActionResult.Fail(null);
            return node.Taken > 0 ? ActionResult.Ok() : CanWork(player, node.Definition.action);
        }

        /// <summary>One tap: one resource comes out, or everything for those who know their trade.</summary>
        public ActionResult TryGather(PlayerState player, NodeState node)
        {
            var allowed = CanGather(player, node);
            if (!allowed.Success) return allowed;

            var definition = node.Definition;
            if (node.Taken == 0) player.SpendEnergy(EnergyCost(player, definition.action));
            int first = node.Taken;
            node.Taken = player.Class.TakesAll(definition.action) ? definition.TotalDrops : first + 1;
            NodeChanged?.Invoke(node);
            for (int tap = first; tap < node.Taken; tap++)
                LootDropped?.Invoke(node, new ResourceAmount(definition.DropAt(tap), 1));
            if (node.IsDepleted && definition.rareDrop != null && lootRandom.Value() < definition.rareChance)
                LootDropped?.Invoke(node, new ResourceAmount(definition.rareDrop, definition.rareAmount));
            return ActionResult.Ok();
        }

        /// <summary>What the crew member can work with: their bag, and what is stored on the train.</summary>
        public int Available(PlayerState player, ResourceDefinition resource) =>
            player.Inventory.Count(resource) + Stored(resource);

        /// <summary>What goes into the fire next, or null if there is nothing to burn.</summary>
        public ResourceDefinition FindFuel(PlayerState player)
        {
            foreach (var resource in resources)
                if (resource.IsFuel && Available(player, resource) > 0) return resource;
            return null;
        }

        public ActionResult CanFeedFurnace(PlayerState player, ResourceDefinition fuel)
        {
            if (IsOver || player.IsErased || fuel == null || !fuel.IsFuel) return ActionResult.Fail(null);
            if (Available(player, fuel) < 1) return ActionResult.Fail(null);
            return Train.CanAcceptFuel ? ActionResult.Ok() : ActionResult.Fail("The tank is full");
        }

        public ActionResult TryFeedFurnace(PlayerState player, ResourceDefinition fuel)
        {
            var allowed = CanFeedFurnace(player, fuel);
            if (!allowed.Success) return allowed;
            Take(player, fuel, 1);
            Train.AddFuel(fuel.fuelValue);
            return ActionResult.Ok($"+{fuel.fuelValue:0} fuel");
        }

        /// <summary>The first thing the player carries that the fire can cook, or else what is stored on the train.</summary>
        public ResourceDefinition FindCookable(PlayerState player)
        {
            for (int i = 0; i < player.Inventory.SlotCount; i++)
                if (!player.Inventory[i].IsEmpty && player.Inventory[i].Resource.cooksInto != null) return player.Inventory[i].Resource;
            foreach (var resource in resources)
                if (resource.cooksInto != null && Stored(resource) > 0) return resource;
            return null;
        }

        public ActionResult CanCook(PlayerState player, ResourceDefinition raw)
        {
            if (raw == null || raw.cooksInto == null || Available(player, raw) == 0) return ActionResult.Fail(null);
            var allowed = CanWork(player, ActionKind.Cook);
            if (!allowed.Success) return allowed;
            if (Train.Fuel <= 0f) return ActionResult.Fail("Light the fire first");
            return player.Inventory.CanTrade(raw.cooksInto, 1, new ResourceAmount(raw, 1)) ? ActionResult.Ok() : ActionResult.Fail("Inventory full");
        }

        /// <summary>One piece at a time over the engine's fire. A kitchen cart makes more of it.</summary>
        public ActionResult TryCook(PlayerState player, ResourceDefinition raw)
        {
            var allowed = CanCook(player, raw);
            if (!allowed.Success) return allowed;
            player.SpendEnergy(EnergyCost(player, ActionKind.Cook));
            Take(player, raw, 1);
            player.Inventory.Add(raw.cooksInto, 1);
            return ActionResult.Ok($"+1 {raw.cooksInto.displayName}");
        }

        /// <summary>What the next cowcatcher bar would be made of. The better material mends more, so it is kept for when that much is
        /// broken, unless there is nothing else.</summary>
        public ResourceAmount[] TrainRepairPrice(PlayerState player)
        {
            var upgrade = Balance.trainRepairUpgrade;
            if (upgrade.Length == 0 || !CanAfford(player, upgrade)) return Balance.trainRepairCost;
            bool wasted = Train.MaxHealth - Train.Health < Balance.trainUpgradeHealth;
            return wasted && CanAfford(player, Balance.trainRepairCost) ? Balance.trainRepairCost : upgrade;
        }

        /// <summary>How much health that brings back.</summary>
        public int TrainRepairHealth(PlayerState player) =>
            Math.Min(Train.MaxHealth - Train.Health, TrainRepairPrice(player) == Balance.trainRepairUpgrade ? Balance.trainUpgradeHealth : 1);

        /// <summary>Whether the train stands close enough to a break to hand out what it has in store.</summary>
        public bool StoresReach(TrackBreak trackBreak) => trackBreak != null && trackBreak.X - Train.FrontX <= Balance.trackRepairReach;

        /// <summary>Out on the line only what somebody carries counts. Right in front of the train, its stores do as well.</summary>
        public ResourceAmount[] TrackRepairPrice(PlayerState player, TrackBreak trackBreak) =>
            Balance.trackRepairUpgrade.Length > 0 && HasAtHand(player, Balance.trackRepairUpgrade, trackBreak)
                ? Balance.trackRepairUpgrade : Balance.trackRepairCost;

        private bool HasAtHand(PlayerState player, ResourceAmount[] cost, TrackBreak trackBreak) =>
            StoresReach(trackBreak) ? CanAfford(player, cost) : Carries(player, cost);

        public ActionResult CanRepairTrain(PlayerState player)
        {
            if (Train.Health >= Train.MaxHealth) return ActionResult.Fail("The train is in good shape");
            var allowed = CanWork(player, ActionKind.RepairTrain);
            if (!allowed.Success) return allowed;
            var price = TrainRepairPrice(player);
            return CanAfford(player, price) ? ActionResult.Ok() : ActionResult.Fail("Needs " + Describe(price));
        }

        public ActionResult TryRepairTrain(PlayerState player)
        {
            var allowed = CanRepairTrain(player);
            if (!allowed.Success) return allowed;
            int health = TrainRepairHealth(player);
            Pay(player, ActionKind.RepairTrain, TrainRepairPrice(player));
            Train.Repair(health);
            return ActionResult.Ok(health > 1 ? $"Train repaired!   +{health} bars" : "Train repaired!");
        }

        public ActionResult CanRepairTrack(PlayerState player, TrackBreak trackBreak)
        {
            if (trackBreak.IsRepaired) return ActionResult.Fail(null);
            var allowed = CanWork(player, ActionKind.RepairTrack);
            if (!allowed.Success) return allowed;
            var price = TrackRepairPrice(player, trackBreak);
            if (HasAtHand(player, price, trackBreak)) return ActionResult.Ok();
            return ActionResult.Fail(StoresReach(trackBreak) || !CanAfford(player, price)
                ? "Needs " + Describe(price) : $"Carry {Describe(price)}, or bring the train closer");
        }

        public ActionResult TryRepairTrack(PlayerState player, TrackBreak trackBreak)
        {
            var allowed = CanRepairTrack(player, trackBreak);
            if (!allowed.Success) return allowed;
            Pay(player, ActionKind.RepairTrack, TrackRepairPrice(player, trackBreak));
            trackBreak.IsRepaired = true;
            TrackRepaired?.Invoke(trackBreak);
            return ActionResult.Ok("Track repaired!");
        }

        public ActionResult CanEat(PlayerState player, int slot)
        {
            if (IsOver || player.IsErased) return ActionResult.Fail(null);
            var item = player.Inventory[slot];
            if (item.IsEmpty) return ActionResult.Fail(null);
            if (!item.Resource.IsFood) return ActionResult.Fail($"You can't eat a {item.Resource.displayName}");
            bool useful = (item.Resource.healthRestored > 0 && player.Health < player.MaxHealth)
                || (item.Resource.energyRestored > 0 && player.Energy < player.MaxEnergy);
            return useful ? ActionResult.Ok() : ActionResult.Fail("Already full");
        }

        public ActionResult TryEat(PlayerState player, int slot)
        {
            var allowed = CanEat(player, slot);
            if (!allowed.Success) return allowed;
            var item = player.Inventory[slot];
            player.Inventory.RemoveAt(slot, 1);
            player.Restore(item.Resource.healthRestored, item.Resource.energyRestored);
            return ActionResult.Ok();
        }

        /// <param name="stock">Which store on the train, see <see cref="StockAt"/>. 0 is the engine's.</param>
        public ActionResult CanStore(PlayerState player, ResourceDefinition resource, int stock = 0)
        {
            if (IsOver || player.IsErased || !Accepts(stock, resource) || Supply(player, resource, stock) == 0) return ActionResult.Fail(null);
            return StockAt(stock).Room(resource) > 0 ? ActionResult.Ok() : ActionResult.Fail("No room left");
        }

        /// <summary>Puts as much as fits of one resource into a store on the train.</summary>
        /// <param name="most">No more than this, or 0 for everything.</param>
        public ActionResult TryStore(PlayerState player, ResourceDefinition resource, int stock = 0, int most = 0)
        {
            var allowed = CanStore(player, resource, stock);
            if (!allowed.Success) return allowed;
            int supply = Supply(player, resource, stock);
            int moved = StockAt(stock).Add(resource, most > 0 ? Math.Min(most, supply) : supply);
            Take(player, resource, moved);
            return ActionResult.Ok($"Stored {moved}");
        }

        public ActionResult CanTake(PlayerState player, ResourceDefinition resource, int stock = 0)
        {
            if (IsOver || player.IsErased || StockAt(stock) is not { } store || store.Count(resource) == 0) return ActionResult.Fail(null);
            return player.Inventory.HasRoomFor(resource) ? ActionResult.Ok() : ActionResult.Fail("Inventory full");
        }

        /// <summary>Takes one unit back out of a store on the train.</summary>
        public ActionResult TryTake(PlayerState player, ResourceDefinition resource, int stock = 0)
        {
            var allowed = CanTake(player, resource, stock);
            if (!allowed.Success) return allowed;
            player.Inventory.Add(resource, 1);
            StockAt(stock).Remove(resource, 1);
            return ActionResult.Ok();
        }

        /// <summary>Pulling the lever one notch up (1) or down (-1).</summary>
        public ActionResult CanShift(int step)
        {
            if (IsOver || Train.Notch + step < 0 || Train.Notch + step > Train.MaxNotch) return ActionResult.Fail(null);
            if (step < 0) return ActionResult.Ok();
            if (Train.IsBlocked && NextBreak()?.X <= Train.FrontX + 0.1f) return ActionResult.Fail("Fix the broken track first");
            return Train.Fuel > 0f ? ActionResult.Ok() : ActionResult.Fail("No fuel - burn some logs");
        }

        public ActionResult TryShift(int step)
        {
            var allowed = CanShift(step);
            if (allowed.Success) Train.SetNotch(Train.Notch + step);
            return allowed;
        }

        /// <summary>Whether it is all in the bag, whatever lies on the train.</summary>
        public static bool Carries(PlayerState player, ResourceAmount[] cost) =>
            Array.TrueForAll(cost, item => player.Inventory.Count(item.resource) >= item.amount);

        public bool CanAfford(PlayerState player, ResourceAmount[] cost)
        {
            foreach (var item in cost)
                if (Available(player, item.resource) < item.amount) return false;
            return true;
        }

        private void Pay(PlayerState player, ActionKind action, ResourceAmount[] cost)
        {
            player.SpendEnergy(EnergyCost(player, action));
            foreach (var item in cost) Take(player, item.resource, item.amount);
        }

        private void Take(PlayerState player, ResourceDefinition resource, int amount)
        {
            amount -= player.Inventory.Remove(resource, amount);
            amount -= Storage.Remove(resource, amount);
            foreach (var cart in Train.Carts)
                if (cart.Offers(resource)) amount -= StockOf(cart).Remove(resource, amount);
        }

        public static string Describe(ResourceAmount[] cost)
        {
            var parts = new string[cost.Length];
            for (int i = 0; i < cost.Length; i++) parts[i] = $"{cost[i].amount} {cost[i].resource.displayName}";
            return string.Join(" + ", parts);
        }

        private void GenerateAhead()
        {
            while (nextSegment * generator.SegmentLength < FrontierX + generator.SegmentLength)
            {
                var plan = generator.Generate(nextSegment++);
                var planned = new List<NodeState>(plan.Nodes.Count);
                foreach (var placement in plan.Nodes)
                {
                    var node = new NodeState(placement);
                    if (knownTaken.TryGetValue(node.Id, out int taken)) node.Taken = taken;
                    planned.Add(node);
                    nodes[node.Id] = node;
                }
                TrackBreak trackBreak = null;
                if (plan.BrokenTrackX.HasValue)
                {
                    trackBreak = new TrackBreak(plan.BrokenTrackX.Value, plan.Index) { IsRepaired = knownRepaired.Contains(plan.Index) };
                    breaks.Add(trackBreak);
                }
                if (plan.Station != null) stations.Add(plan.Station);
                AddSecret(plan);
                AddPlace(plan);
                SegmentGenerated?.Invoke(plan, planned, trackBreak);
                Populate(plan);
            }
            breaks.RemoveAll(b => b.IsRepaired && b.X < Eraser.X);
            while (stations.Count > 0 && stations[0].EndX < Eraser.X)
            {
                int gone = stations[0].Number;
                stations.RemoveAt(0);
                FailQuests(plan => plan.Station == gone);
            }
            Forget();
        }

        /// <summary>Drops nodes the eraser has passed, a whole segment at a time.</summary>
        private void Forget()
        {
            while ((firstSegment + 1) * generator.SegmentLength < Eraser.X - 2f)
            {
                for (int slot = 0; slot < generator.SlotsPerSegment; slot++) nodes.Remove(firstSegment * generator.SlotsPerSegment + slot);
                secrets.Remove(firstSegment);
                places.Remove(firstSegment);
                firstSegment++;
            }
        }

        private RunEndCause FindCause(RunEndReason reason)
        {
            if (reason == RunEndReason.TrainDestroyed) return Train.IsBlocked ? RunEndCause.DroveIntoBrokenTrack : RunEndCause.BridgeGaveWay;
            var trackBreak = NextBreak();
            bool held = trackBreak != null && trackBreak.X - Train.FrontX < 6f;
            if (held && Train.Notch == 0) return RunEndCause.StuckAtBrokenTrack;
            if (Train.Fuel <= 0f) return RunEndCause.OutOfFuel;
            return Train.Notch == 0 ? RunEndCause.StoodStill : RunEndCause.TooSlow;
        }

        private void End(RunEndReason reason)
        {
            EndReason = reason;
            EndCause = FindCause(reason);
            Ended?.Invoke(reason);
        }
    }
}
