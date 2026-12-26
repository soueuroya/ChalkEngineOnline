using System;
using ChalkEngine.Core;
using Unity.Netcode;
using UnityEngine;

namespace ChalkEngine.Online
{
    /// <summary>
    /// The host's run, as the guests see it. One is spawned per run and carries everything a guest needs to
    /// catch up, so joining late and starting over both work the same way.
    /// </summary>
    public sealed class RunLink : NetworkBehaviour
    {
        private struct Counter : INetworkSerializeByMemcpy, IEquatable<Counter>
        {
            public int Id, Amount;
            public bool Equals(Counter other) => Id == other.Id && Amount == other.Amount;
        }

        private struct Item : INetworkSerializeByMemcpy, IEquatable<Item>
        {
            public int Id, Resource, Amount;
            public float X, Y, VelocityX, VelocityY;
            public bool Dropped, Aboard;
            public bool Equals(Item other) => Id == other.Id && Amount == other.Amount;
        }

        private struct Beast : INetworkSerializeByMemcpy, IEquatable<Beast>
        {
            public CreatureSnapshot State;
            /// <summary>Erased or flown away, as opposed to caught.</summary>
            public bool Left;
            public bool Equals(Beast other) => Left == other.Left && State.Equals(other.State);
        }

        private readonly NetworkVariable<int> seed = new NetworkVariable<int>();
        private readonly NetworkVariable<int> mode = new NetworkVariable<int>();
        private readonly NetworkVariable<ForceNetworkSerializeByMemcpy<RunSnapshot>> snapshot =
            new NetworkVariable<ForceNetworkSerializeByMemcpy<RunSnapshot>>();
        private NetworkList<Counter> taken;
        private NetworkList<int> repaired;
        private NetworkList<int> stored;
        private NetworkList<int> carts;
        private NetworkList<Item> items;
        private NetworkList<Beast> beasts;
        private NetworkList<Counter> secrets;
        private NetworkList<Counter> quests;
        private NetworkList<Counter> places;

        private CoopSession coop;
        private RunSession session;
        private float nextTidy;

        public int Seed => seed.Value;
        public int Mode => mode.Value;
        public RunSnapshot Snapshot => snapshot.Value.Value;

        private void Awake()
        {
            taken = new NetworkList<Counter>();
            repaired = new NetworkList<int>();
            stored = new NetworkList<int>();
            carts = new NetworkList<int>();
            items = new NetworkList<Item>();
            beasts = new NetworkList<Beast>();
            secrets = new NetworkList<Counter>();
            quests = new NetworkList<Counter>();
            places = new NetworkList<Counter>();
        }

        public override void OnNetworkSpawn()
        {
            coop = NetworkManager.GetComponent<CoopAnchor>().Session;
            if (IsServer) Publish();
            else Follow();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && session != null)
            {
                session.NodeChanged -= OnNodeChanged;
                session.TrackRepaired -= OnTrackRepaired;
                session.ItemAppeared -= OnItemAppeared;
                session.ItemChanged -= OnItemChanged;
                session.CartAdded -= OnCartAdded;
                session.CartLost -= OnCartLost;
                session.PlaceChanged -= OnPlaceChanged;
                session.SecretChanged -= OnSecretChanged;
                session.QuestChanged -= OnQuestChanged;
                session.CreatureChanged -= OnCreatureChanged;
                session.CreatureHurt -= OnCreatureChanged;
                session.CreatureGone -= OnCreatureGone;
            }
            session = null;
            if (coop != null) coop.Detach(this);
        }

        public void RequestPlace(int classIndex) => PlaceRpc(classIndex);

        public void Show(int actor, RunCommand command, Vector2 position) => ShowRpc(actor, command, position);

        public void Announce(string text) => AnnounceRpc(text);

        [Rpc(SendTo.Server)]
        private void PlaceRpc(int classIndex, RpcParams parameters = default) =>
            coop.Admit(parameters.Receive.SenderClientId, classIndex);

        public void Refuse(ulong clientId, string reason) => RefuseRpc(reason, RpcTarget.Single(clientId, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void RefuseRpc(string reason, RpcParams parameters) => coop.Run.RefusePlace(reason);

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void ShowRpc(int actor, ForceNetworkSerializeByMemcpy<RunCommand> command, Vector2 position)
        {
            // Whoever did it has already seen it.
            var local = coop.Run.LocalPlayer;
            if (session != null && (local == null || local.State.Id != actor)) coop.Run.Show(command, position);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void AnnounceRpc(string text) => coop.Run.Notify(text);

        // ---------------------------------------------------------------- host

        private void Publish()
        {
            session = coop.Run.Session;
            seed.Value = session.Seed;
            mode.Value = coop.Run.Mode;
            snapshot.Value = session.Capture();
            foreach (var node in session.Nodes)
                if (node.Taken > 0) OnNodeChanged(node);
            foreach (var trackBreak in session.Breaks)
                if (trackBreak.IsRepaired) OnTrackRepaired(trackBreak);
            foreach (var item in session.Items) OnItemAppeared(item);
            for (int i = 0; i < session.StockCount * session.Resources.Count; i++) stored.Add(StoredAt(i));
            foreach (var cart in session.Train.Carts) OnCartAdded(cart);
            session.CartAdded += OnCartAdded;
            session.CartLost += OnCartLost;
            foreach (var place in session.Places)
                if (place.Stage != PlaceStage.New) OnPlaceChanged(place);
            session.PlaceChanged += OnPlaceChanged;
            foreach (var secret in session.Secrets)
                if (secret.Code != 0) OnSecretChanged(secret);
            foreach (var quest in session.Quests) OnQuestChanged(quest);
            session.SecretChanged += OnSecretChanged;
            session.QuestChanged += OnQuestChanged;
            session.NodeChanged += OnNodeChanged;
            session.TrackRepaired += OnTrackRepaired;
            session.ItemAppeared += OnItemAppeared;
            session.ItemChanged += OnItemChanged;
            foreach (var creature in session.Creatures) OnCreatureChanged(creature);
            foreach (int id in session.GoneCreatures)
                if (!session.IsForgotten(id)) Put(new Beast { State = new CreatureSnapshot { Id = id }, Left = true });
            session.CreatureChanged += OnCreatureChanged;
            session.CreatureHurt += OnCreatureChanged;
            session.CreatureGone += OnCreatureGone;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;
            snapshot.Value = session.Capture();
            for (int i = 0; i < stored.Count; i++)
            {
                int amount = StoredAt(i);
                if (stored[i] != amount) stored[i] = amount;
            }
            if (Time.time < nextTidy) return;
            nextTidy = Time.time + 5f;
            for (int i = taken.Count - 1; i >= 0; i--)
                if (session.FindNode(taken[i].Id) == null) taken.RemoveAt(i);
            for (int i = beasts.Count - 1; i >= 0; i--)
                if (session.FindCreature(beasts[i].State.Id) == null && session.IsForgotten(beasts[i].State.Id)) beasts.RemoveAt(i);
        }

        private void OnNodeChanged(NodeState node) => Put(taken, node.Id, node.Taken);
        private void OnSecretChanged(SecretState secret) => Put(secrets, secret.Id, secret.Code);
        private void OnPlaceChanged(PlaceState place) => Put(places, place.Id, (int)place.Stage);
        private void OnQuestChanged(QuestState quest) => Put(quests, quest.Id, quest.Code);

        private static void Put(NetworkList<Counter> list, int id, int amount)
        {
            var counter = new Counter { Id = id, Amount = amount };
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id != id) continue;
                list[i] = counter;
                return;
            }
            list.Add(counter);
        }

        private void OnTrackRepaired(TrackBreak trackBreak) => repaired.Add(trackBreak.Id);

        private void OnCartAdded(CartDefinition cart) => carts.Add(session.IndexOf(cart));

        /// <summary>It is always the last one.</summary>
        private void OnCartLost(CartDefinition cart) => carts.RemoveAt(carts.Count - 1);

        private void OnItemAppeared(LooseItem item) => items.Add(new Item
        {
            Id = item.Id,
            Resource = session.IndexOf(item.Resource),
            Amount = item.Amount,
            X = item.X,
            Y = item.Y,
            VelocityX = item.VelocityX,
            VelocityY = item.VelocityY,
            Dropped = item.Dropped,
            Aboard = item.Aboard
        });

        private void OnItemChanged(LooseItem item)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var known = items[i];
                if (known.Id != item.Id) continue;
                known.Amount = item.Amount;
                if (item.Amount > 0) items[i] = known;
                else items.RemoveAt(i);
                return;
            }
        }

        private void OnCreatureChanged(Creature creature) => Put(new Beast { State = creature.Capture() });

        private void OnCreatureGone(Creature creature) => Put(new Beast { State = creature.Capture(), Left = creature.Health > 0 });

        private void Put(Beast beast)
        {
            for (int i = 0; i < beasts.Count; i++)
            {
                if (beasts[i].State.Id != beast.State.Id) continue;
                beasts[i] = beast;
                return;
            }
            beasts.Add(beast);
        }

        // ---------------------------------------------------------------- guest

        private void Follow()
        {
            coop.Follow(this);
            session = coop.Run.Session;
            foreach (int cart in carts) session.ApplyCart(cart);
            foreach (var counter in taken) session.ApplyTaken(counter.Id, counter.Amount);
            foreach (int id in repaired) session.ApplyRepaired(id);
            foreach (var item in items) Apply(item, item.Amount);
            foreach (var beast in beasts) Apply(beast);
            foreach (var secret in secrets) session.ApplySecret(secret.Id, secret.Amount);
            foreach (var quest in quests) session.ApplyQuest(quest.Id, quest.Amount);
            foreach (var place in places) session.ApplyPlace(place.Id, place.Amount);
            ApplyStored();
            Listen(secrets, (id, code) => session?.ApplySecret(id, code));
            Listen(places, (id, stage) => session?.ApplyPlace(id, stage));
            Listen(quests, (id, code) => session?.ApplyQuest(id, code));
            Listen(taken, (id, amount) => session?.ApplyTaken(id, amount));
            snapshot.OnValueChanged += (_, now) => session?.Apply(now);
            stored.OnListChanged += _ => ApplyStored();
            carts.OnListChanged += change =>
            {
                if (change.Type == NetworkListEvent<int>.EventType.Add) session?.ApplyCart(change.Value);
                if (change.Type == NetworkListEvent<int>.EventType.RemoveAt) session?.ApplyCartLost();
            };
            repaired.OnListChanged += change =>
            {
                if (change.Type == NetworkListEvent<int>.EventType.Add) session?.ApplyRepaired(change.Value);
            };
            beasts.OnListChanged += change =>
            {
                if (change.Type == NetworkListEvent<Beast>.EventType.Add || change.Type == NetworkListEvent<Beast>.EventType.Value)
                    Apply(change.Value);
            };
            items.OnListChanged += change =>
            {
                bool gone = change.Type == NetworkListEvent<Item>.EventType.RemoveAt;
                Apply(change.Value, gone ? 0 : change.Value.Amount);
            };
        }

        private static void Listen(NetworkList<Counter> list, Action<int, int> apply) => list.OnListChanged += change =>
        {
            if (change.Type == NetworkListEvent<Counter>.EventType.Add || change.Type == NetworkListEvent<Counter>.EventType.Value)
                apply(change.Value.Id, change.Value.Amount);
        };

        private void Apply(Item item, int amount) => session?.ApplyItem(new LooseItem(item.Id, session.FindResource(item.Resource),
            amount, item.X, item.Y, item.VelocityX, item.VelocityY, item.Dropped, item.Aboard));

        private void Apply(Beast beast)
        {
            if (beast.Left) session?.ApplyCreatureGone(beast.State.Id);
            else session?.ApplyCreature(beast.State);
        }

        private void ApplyStored()
        {
            if (session == null) return;
            for (int i = 0; i < stored.Count; i++)
                session.StockAt(i / session.Resources.Count).Apply(session.Resources[i % session.Resources.Count], stored[i]);
        }

        /// <summary>Every store on the train, one after the other.</summary>
        private int StoredAt(int index) =>
            session.StockAt(index / session.Resources.Count).Count(session.Resources[index % session.Resources.Count]);
    }
}
