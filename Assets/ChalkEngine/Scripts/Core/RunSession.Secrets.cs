using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    // Hidden places: a door that somebody has to open, and chests behind it.
    public sealed partial class RunSession
    {
        /// <summary>Everything below this is underground, where the surface cannot be seen or shot at.</summary>
        public const float Underground = -0.5f;
        private const int LootStream = 11 << 24;

        private readonly Dictionary<int, SecretState> secrets = new Dictionary<int, SecretState>();
        private readonly Dictionary<int, int> knownSecrets = new Dictionary<int, int>();

        public IReadOnlyCollection<SecretState> Secrets => secrets.Values;

        /// <summary>The door took a blow, or a chest was opened.</summary>
        public event Action<SecretState> SecretChanged;

        public SecretState FindSecret(int id) => secrets.TryGetValue(id, out var secret) ? secret : null;

        public ActionResult CanOpenDoor(PlayerState player, SecretState secret)
        {
            if (IsOver || player.IsErased || secret == null || secret.IsOpen || IsBehindEngine(secret.X)) return ActionResult.Fail(null);
            return CanWork(player, secret.Definition.doorAction);
        }

        /// <summary>One blow is enough for those who know their trade. Anybody else pays energy for every blow.</summary>
        private ActionResult TryOpenDoor(PlayerState player, SecretState secret)
        {
            var kind = secret.Definition;
            player.SpendEnergy(EnergyCost(player, kind.doorAction));
            secret.Hits = player.Class.IsSpecialty(kind.doorAction) ? kind.doorHits : secret.Hits + 1;
            SecretChanged?.Invoke(secret);
            return ActionResult.Ok(secret.IsOpen ? kind.opened : null);
        }

        public ActionResult CanOpenChest(PlayerState player, SecretState secret, int chest) =>
            IsOver || player.IsErased || secret == null || !secret.IsOpen || chest >= secret.Definition.chests.Length || secret.IsEmptied(chest)
                ? ActionResult.Fail(null) : ActionResult.Ok();

        private ActionResult TryOpenChest(SecretState secret, int index)
        {
            var chest = secret.Definition.chests[index];
            secret.Emptied |= 1 << index;
            var random = new DeterministicRandom(Seed, LootStream + Address(secret.Id, index));
            float x = secret.X + chest.x, y = chest.y + 0.8f;
            void Throw(ResourceDefinition resource, int amount)
            {
                if (resource != null && amount > 0)
                    Toss(new ResourceAmount(resource, amount), x, y, random.Range(-0.9f, 0.9f), random.Range(2f, 2.8f), false);
            }
            Throw(Currency, chest.minGold + random.Index(chest.maxGold - chest.minGold + 1));
            foreach (var extra in chest.extras)
                for (int i = 0; i < extra.amount; i++) Throw(extra.resource, 1);
            SecretChanged?.Invoke(secret);
            if (!chest.relic) return ActionResult.Ok();
            Begin(RelicPlan(secret.Id, secret.Definition));
            return ActionResult.Ok($"The {secret.Definition.relicName}! A notice board will pay {secret.Definition.relicGold} gold for it");
        }

        /// <summary>The host's word on a door and its chests.</summary>
        public void ApplySecret(int id, int code)
        {
            knownSecrets[id] = code;
            var secret = FindSecret(id);
            if (secret == null || secret.Code == code) return;
            secret.Apply(code);
            SecretChanged?.Invoke(secret);
        }

        private void AddSecret(SegmentPlan plan)
        {
            if (plan.Secret == null) return;
            var secret = new SecretState(plan.Index, plan.Secret, plan.SecretX);
            if (knownSecrets.TryGetValue(plan.Index, out int code)) secret.Apply(code);
            secrets[plan.Index] = secret;
        }
    }
}
