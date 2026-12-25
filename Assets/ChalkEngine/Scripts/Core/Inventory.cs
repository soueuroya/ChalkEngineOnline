using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    public struct InventorySlot
    {
        public ResourceDefinition Resource;
        public int Amount;
        public bool IsEmpty => Resource == null || Amount <= 0;
    }

    /// <summary>Fixed number of slots; identical resources stack up to their own limit.</summary>
    public sealed class Inventory
    {
        private readonly InventorySlot[] slots;

        public event Action Changed;

        public Inventory(int slotCount) => slots = new InventorySlot[slotCount];

        public int SlotCount => slots.Length;
        public InventorySlot this[int index] => slots[index];

        public int Count(ResourceDefinition resource)
        {
            int total = 0;
            foreach (var slot in slots)
                if (!slot.IsEmpty && slot.Resource == resource) total += slot.Amount;
            return total;
        }

        public bool HasRoomFor(ResourceDefinition resource)
        {
            foreach (var slot in slots)
                if (slot.IsEmpty || (slot.Resource == resource && slot.Amount < resource.StackLimit)) return true;
            return false;
        }

        /// <summary>Whether this much would fit once the given things have been taken out, as far as they are carried.</summary>
        public bool CanTrade(ResourceDefinition received, int amount, params ResourceAmount[] given)
        {
            var after = new Inventory(slots.Length);
            Array.Copy(slots, after.slots, slots.Length);
            foreach (var item in given) after.Remove(item.resource, item.amount);
            return after.Add(received, amount) == amount;
        }

        /// <summary>Adds as much as fits and returns the amount actually added.</summary>
        public int Add(ResourceDefinition resource, int amount)
        {
            if (resource == null || amount <= 0) return 0;
            int left = amount;
            for (int i = 0; i < slots.Length && left > 0; i++)
                if (!slots[i].IsEmpty && slots[i].Resource == resource) left -= Fill(i, resource, left);
            for (int i = 0; i < slots.Length && left > 0; i++)
                if (slots[i].IsEmpty) left -= Fill(i, resource, left);

            int added = amount - left;
            if (added > 0) Changed?.Invoke();
            return added;
        }

        /// <summary>Removes up to <paramref name="amount"/> and returns the amount actually removed.</summary>
        public int Remove(ResourceDefinition resource, int amount)
        {
            int left = amount;
            for (int i = slots.Length - 1; i >= 0 && left > 0; i--)
            {
                if (slots[i].IsEmpty || slots[i].Resource != resource) continue;
                int taken = Math.Min(left, slots[i].Amount);
                TakeFrom(i, taken);
                left -= taken;
            }
            Consolidate(resource, 0);
            if (left != amount) Changed?.Invoke();
            return amount - left;
        }

        public bool RemoveAt(int index, int amount)
        {
            if (slots[index].IsEmpty || slots[index].Amount < amount) return false;
            var resource = slots[index].Resource;
            TakeFrom(index, amount);
            Consolidate(resource, index);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Overwrites one slot with what the host says is in it.</summary>
        public void Apply(int index, ResourceDefinition resource, int amount)
        {
            slots[index] = resource == null || amount <= 0 ? default : new InventorySlot { Resource = resource, Amount = amount };
            Changed?.Invoke();
        }

        public void Clear()
        {
            Array.Clear(slots, 0, slots.Length);
            Changed?.Invoke();
        }

        /// <summary>
        /// Moves the smallest stack onto the others whenever that frees its slot. Otherwise nothing moves.
        /// The stack that was just used stays where it is, so that it can be used again.
        /// </summary>
        private void Consolidate(ResourceDefinition resource, int used)
        {
            while (true)
            {
                int stacks = 0, smallest = -1;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].IsEmpty || slots[i].Resource != resource) continue;
                    stacks++;
                    if (i != used && (smallest < 0 || slots[i].Amount <= slots[smallest].Amount)) smallest = i;
                }
                if (stacks < 2 || Count(resource) > (long)resource.StackLimit * (stacks - 1)) return;
                int left = slots[smallest].Amount;
                slots[smallest] = default;
                if (!slots[used].IsEmpty && slots[used].Resource == resource) left -= Fill(used, resource, left);
                for (int i = 0; i < slots.Length && left > 0; i++)
                    if (!slots[i].IsEmpty && slots[i].Resource == resource) left -= Fill(i, resource, left);
            }
        }

        private int Fill(int index, ResourceDefinition resource, int amount)
        {
            int current = slots[index].IsEmpty ? 0 : slots[index].Amount;
            int added = Math.Min(amount, resource.StackLimit - current);
            slots[index] = new InventorySlot { Resource = resource, Amount = current + added };
            return added;
        }

        private void TakeFrom(int index, int amount)
        {
            slots[index].Amount -= amount;
            if (slots[index].Amount <= 0) slots[index] = default;
        }
    }

    /// <summary>Shared material storage on the train, with room for a fixed amount of each resource.</summary>
    public sealed class TrainStorage
    {
        private readonly Dictionary<ResourceDefinition, int> contents = new Dictionary<ResourceDefinition, int>();

        public int Capacity { get; internal set; }

        public TrainStorage(int capacity) => Capacity = capacity;

        public int Count(ResourceDefinition resource) => contents.TryGetValue(resource, out int n) ? n : 0;
        public int Room(ResourceDefinition resource) => Math.Max(0, (resource.maxStack > 0 ? Capacity : int.MaxValue) - Count(resource));

        /// <summary>Adds as much as fits and returns the amount actually added.</summary>
        public int Add(ResourceDefinition resource, int amount)
        {
            int added = Math.Min(amount, Room(resource));
            contents[resource] = Count(resource) + added;
            return added;
        }

        /// <summary>Overwrites the stock with what the host says it is.</summary>
        public void Apply(ResourceDefinition resource, int amount) => contents[resource] = amount;

        public int Remove(ResourceDefinition resource, int amount)
        {
            int taken = Math.Min(amount, Count(resource));
            if (taken > 0) contents[resource] -= taken;
            return taken;
        }
    }
}
