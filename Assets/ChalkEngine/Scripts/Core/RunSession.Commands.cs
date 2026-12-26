using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    // Things that are addressed by number, and the one door through which the crew acts on them.
    public sealed partial class RunSession
    {
        private readonly Dictionary<int, NodeState> nodes = new Dictionary<int, NodeState>();
        private readonly Dictionary<int, LooseItem> items = new Dictionary<int, LooseItem>();
        private readonly List<ResourceDefinition> resources = new List<ResourceDefinition>();
        private int nextItem;
        /// <summary>How far in front of the feet something lands on the train, and how close it has to be to join a pile.</summary>
        private const float DropDistance = 0.5f, PileWidth = 1.2f;

        /// <summary>Every resource this run can contain, in the same order on every machine.</summary>
        public IReadOnlyList<ResourceDefinition> Resources => resources;
        public IReadOnlyCollection<NodeState> Nodes => nodes.Values;
        public IReadOnlyCollection<LooseItem> Items => items.Values;
        public IReadOnlyList<TrackBreak> Breaks => breaks;

        public event Action<NodeState> NodeChanged;
        public event Action<TrackBreak> TrackRepaired;
        public event Action<LooseItem> ItemAppeared;
        /// <summary>Some or all of it was picked up; gone when the amount is 0.</summary>
        public event Action<LooseItem> ItemChanged;

        public NodeState FindNode(int id) => nodes.TryGetValue(id, out var node) ? node : null;
        public LooseItem FindItem(int id) => items.TryGetValue(id, out var item) ? item : null;
        public TrackBreak FindBreak(int id) => breaks.Find(b => b.Id == id);
        public ResourceDefinition FindResource(int index) => index >= 0 && index < resources.Count ? resources[index] : null;
        public int IndexOf(ResourceDefinition resource) => resources.IndexOf(resource);

        /// <summary>Whether this kind of work brings it in, somewhere on the journey.</summary>
        public bool ComesFrom(ResourceDefinition resource, ActionKind work)
        {
            foreach (var biome in journey.biomes)
                foreach (var spawn in biome.nodes)
                    if (spawn.node != null && spawn.node.action == work && (spawn.node.rareDrop == resource
                        || Array.Exists(spawn.node.drops, drop => drop.resource == resource))) return true;
            return false;
        }

        /// <summary>Whether the command would work right now. Changes nothing.</summary>
        public ActionResult Check(PlayerState player, RunCommand command)
        {
            int target = command.Target;
            switch (command.Kind)
            {
                case CommandKind.Gather: return FindNode(target) is { } node ? CanGather(player, node) : ActionResult.Fail(null);
                case CommandKind.FeedFurnace: return FindResource(target) is { } fuel ? CanFeedFurnace(player, fuel) : ActionResult.Fail(null);
                case CommandKind.Store: return FindResource(target) is { } stored ? CanStore(player, stored, (int)command.X) : ActionResult.Fail(null);
                case CommandKind.Take: return FindResource(target) is { } taken ? CanTake(player, taken, (int)command.X) : ActionResult.Fail(null);
                case CommandKind.RepairTrain: return CanRepairTrain(player);
                case CommandKind.RepairTrack: return FindBreak(target) is { } gap ? CanRepairTrack(player, gap) : ActionResult.Fail(null);
                case CommandKind.Shift: return player.IsErased || Math.Abs(target) != 1 ? ActionResult.Fail(null) : CanShift(target);
                case CommandKind.Eat: return IsSlot(player, target) ? CanEat(player, target) : ActionResult.Fail(null);
                case CommandKind.Drop: return target >= 0 && IsSlot(player, target % Block) ? CanDrop(player, target % Block) : ActionResult.Fail(null);
                case CommandKind.PickUp: return FindItem(target) is { } item ? CanPickUp(player, item) : ActionResult.Fail(null);
                case CommandKind.Shoot:
                    return !IsOver && !player.IsErased && player.Class.canShoot && !player.IsRecovering
                        ? ActionResult.Ok() : ActionResult.Fail(null);
                case CommandKind.Swing: return CanSwing(player, command.VelocityX);
                case CommandKind.Cook: return FindResource(target) is { } raw ? CanCook(player, raw) : ActionResult.Fail(null);
                case CommandKind.Buy: return CanBuy(player, FindStation(target / Block), target % Block);
                case CommandKind.Sell: return CanSell(player, FindStation((int)command.X), FindResource(target), (int)command.Y, (int)command.VelocityX - 1);
                case CommandKind.BuyCart: return CanBuyCart(player, FindStation(target / Block), target % Block);
                case CommandKind.Craft: return CanCraft(player, CartKind(target / Block), target % Block);
                case CommandKind.OpenDoor: return CanOpenDoor(player, FindSecret(target));
                case CommandKind.OpenChest:
                    return target < 0 ? ActionResult.Fail(null) : CanOpenChest(player, FindSecret(target / Block), target % Block);
                case CommandKind.AcceptQuest: return CanAccept(player, FindStation(target / Block), target % Block);
                case CommandKind.FinishQuest: return CanFinish(player, FindStation((int)command.X), FindQuest(target));
                case CommandKind.Hire: return CanHire(player, FindStation(target));
                case CommandKind.BuySpeed: return CanBuySpeed(player, FindStation(target));
                case CommandKind.UsePlace: return target < 0 ? ActionResult.Fail(null) : CanUse(player, FindPlace(target / Block), target % Block);
                case CommandKind.UpgradeWeapon: return CanUpgradeWeapon(player);
                case CommandKind.Erase: return IsOver || player.IsErased ? ActionResult.Fail(null) : ActionResult.Ok();
                default: return ActionResult.Fail(null);
            }
        }

        public ActionResult Execute(PlayerState player, RunCommand command)
        {
            if (IsReplica) throw new InvalidOperationException("Only the host changes the run");
            var allowed = Check(player, command);
            if (!allowed.Success) return allowed;
            int target = command.Target;
            switch (command.Kind)
            {
                case CommandKind.Gather: return TryGather(player, FindNode(target));
                case CommandKind.FeedFurnace: return TryFeedFurnace(player, FindResource(target));
                case CommandKind.Store: return TryStore(player, FindResource(target), (int)command.X, (int)command.Y);
                case CommandKind.Take: return TryTake(player, FindResource(target), (int)command.X);
                case CommandKind.RepairTrain: return TryRepairTrain(player);
                case CommandKind.RepairTrack: return TryRepairTrack(player, FindBreak(target));
                case CommandKind.Shift: return TryShift(target);
                case CommandKind.Eat: return TryEat(player, target);
                case CommandKind.Drop: return TryDrop(player, command);
                case CommandKind.PickUp: return TryPickUp(player, FindItem(target));
                case CommandKind.Shoot:
                    player.Recover(Balance);
                    Shoot(player, command);
                    return allowed;
                case CommandKind.Swing: return TrySwing(player, command);
                case CommandKind.Cook: return TryCook(player, FindResource(target));
                case CommandKind.Buy: return TryBuy(player, FindStation(target / Block), target % Block);
                case CommandKind.Sell: return TrySell(player, FindStation((int)command.X), FindResource(target), (int)command.Y, (int)command.VelocityX - 1);
                case CommandKind.BuyCart: return TryBuyCart(player, FindStation(target / Block), target % Block);
                case CommandKind.Craft: return TryCraft(player, CartKind(target / Block), target % Block);
                case CommandKind.OpenDoor: return TryOpenDoor(player, FindSecret(target));
                case CommandKind.OpenChest: return TryOpenChest(FindSecret(target / Block), target % Block);
                case CommandKind.AcceptQuest: return TryAccept(player, FindStation(target / Block), target % Block);
                case CommandKind.FinishQuest: return TryFinish(player, FindQuest(target));
                case CommandKind.Hire: return TryHire(player, FindStation(target));
                case CommandKind.BuySpeed: return TryBuySpeed(player, FindStation(target));
                case CommandKind.UsePlace: return TryUse(player, FindPlace(target / Block), target % Block);
                case CommandKind.UpgradeWeapon: return TryUpgradeWeapon(player);
                case CommandKind.Erase: player.Erase(Balance); return allowed;
                default: return allowed;
            }
        }

        public ActionResult CanPickUp(PlayerState player, LooseItem item)
        {
            if (IsOver || player.IsErased || item.Amount <= 0) return ActionResult.Fail(null);
            return player.Inventory.HasRoomFor(item.Resource) ? ActionResult.Ok() : ActionResult.Fail("Inventory full");
        }

        public ActionResult TryPickUp(PlayerState player, LooseItem item)
        {
            var allowed = CanPickUp(player, item);
            if (!allowed.Success) return allowed;
            int taken = player.Inventory.Add(item.Resource, item.Amount);
            SetAmount(item, item.Amount - taken);
            return ActionResult.Ok($"+{taken} {item.Resource.displayName}");
        }

        /// <summary>Puts something into the world.</summary>
        public LooseItem Toss(ResourceAmount content, float x, float y, float velocityX, float velocityY, bool dropped) =>
            Appear(new LooseItem(nextItem, content.resource, content.amount, x, y, velocityX, velocityY, dropped));

        /// <summary>Somebody left the game: what they carried goes to the train, and the rest where they stood.</summary>
        public void RemovePlayer(PlayerState player, float x, float y)
        {
            if (!players.Remove(player) || IsReplica || IsOver) return;
            for (int i = 0; i < player.Inventory.SlotCount; i++)
            {
                var slot = player.Inventory[i];
                if (slot.IsEmpty) continue;
                int left = slot.Amount - Stow(slot.Resource, slot.Amount);
                if (left > 0) PutDown(player, new ResourceAmount(slot.Resource, left), x, y, 0f, 2f);
            }
            player.Inventory.Clear();
        }

        private static bool IsSlot(PlayerState player, int slot) => slot >= 0 && slot < player.Inventory.SlotCount;

        private ActionResult CanDrop(PlayerState player, int slot) =>
            IsOver || player.IsErased || player.Inventory[slot].IsEmpty ? ActionResult.Fail(null) : ActionResult.Ok();

        /// <summary>The whole stack, unless the target also names an amount, see <see cref="Address"/>.</summary>
        private ActionResult TryDrop(PlayerState player, RunCommand command)
        {
            int index = command.Target % Block, some = command.Target / Block;
            var slot = player.Inventory[index];
            int amount = some > 0 ? Math.Min(some, slot.Amount) : slot.Amount;
            player.Inventory.RemoveAt(index, amount);
            PutDown(player, new ResourceAmount(slot.Resource, amount), command.X, command.Y, command.VelocityX, command.VelocityY);
            return ActionResult.Ok();
        }

        /// <summary>Where it lies now. Something on the ground may have rolled on a little.</summary>
        public float PositionOf(LooseItem item) => item.Aboard ? Train.EngineRearX + item.X : item.X;

        /// <summary>On the ground, or on the floor of the train below whoever stands on it. There, the same goods make one pile.</summary>
        private void PutDown(PlayerState player, ResourceAmount content, float x, float y, float velocityX, float velocityY)
        {
            if (!player.IsAboard || !player.IsPlaced)
            {
                Toss(content, x, y, velocityX, velocityY, true);
                return;
            }
            float place = x - Train.EngineRearX + Math.Sign(velocityX) * DropDistance;
            place = Math.Max(Train.RearX - Train.EngineRearX + 0.3f, Math.Min(EngineFloor - 0.2f, place));
            // Whatever is let go above the upper floor lands on it, even in the middle of a jump.
            float floor = DeckHeight(y - HalfPlayer > UpperDeck - 0.6f ? 2 : 1, Train.EngineRearX + place);
            foreach (var item in items.Values)
            {
                if (!item.Aboard || item.Resource != content.resource || Math.Abs(item.Y - floor) > 0.5f || Math.Abs(item.X - place) > PileWidth) continue;
                SetAmount(item, item.Amount + content.amount);
                return;
            }
            Appear(new LooseItem(nextItem, content.resource, content.amount, place, floor, 0f, 0f, true, true));
        }

        private LooseItem Appear(LooseItem item)
        {
            items.Add(item.Id, item);
            nextItem = Math.Max(nextItem, item.Id + 1);
            ItemAppeared?.Invoke(item);
            return item;
        }

        private void SetAmount(LooseItem item, int amount)
        {
            if (item.Amount == amount) return;
            item.Amount = amount;
            if (amount <= 0) items.Remove(item.Id);
            ItemChanged?.Invoke(item);
        }

        /// <summary>The eraser got it.</summary>
        public void RemoveItem(LooseItem item) => SetAmount(item, 0);

        private void ListResources()
        {
            void Add(ResourceDefinition resource)
            {
                if (resource != null && !resources.Contains(resource)) resources.Add(resource);
            }
            void AddAll(ResourceAmount[] amounts)
            {
                foreach (var amount in amounts) Add(amount.resource);
            }
            foreach (var biome in journey.biomes)
            {
                foreach (var spawn in biome.nodes)
                {
                    if (spawn.node == null) continue;
                    AddAll(spawn.node.drops);
                    Add(spawn.node.rareDrop);
                }
                foreach (var spawn in biome.creatures)
                {
                    Add(spawn.creature.drop.resource);
                    foreach (var lucky in spawn.creature.randomDrops) Add(lucky);
                }
                foreach (var secret in biome.secrets)
                {
                    foreach (var chest in secret.chests) AddAll(chest.extras);
                    foreach (var guard in secret.guards) Add(guard.creature.drop.resource);
                }
            }
            AddAll(Balance.trainRepairCost);
            AddAll(Balance.trackRepairCost);
            AddAll(Balance.trainRepairUpgrade);
            AddAll(Balance.trackRepairUpgrade);
            AddAll(journey.speedMaterials);
            Add(journey.currency);
            Add(journey.staple);
            foreach (var shop in journey.shops)
                foreach (var good in shop.goods) Add(good);
            foreach (var cart in journey.carts)
            {
                AddAll(cart.materials);
                AddAll(cart.weaponCost);
                foreach (var recipe in cart.recipes)
                {
                    AddAll(recipe.inputs);
                    Add(recipe.output.resource);
                }
            }
            foreach (var place in journey.places)
            {
                AddAll(place.price);
                AddAll(place.spoils);
            }
            for (int i = 0; i < resources.Count; i++) Add(resources[i].cooksInto);
        }
    }
}
