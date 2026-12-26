using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Spawns scene objects for generated segments and removes what the eraser has passed.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        [SerializeField] private GatherNode nodePrefab;
        [SerializeField] private Pickup pickupPrefab;
        [SerializeField] private BrokenTrack brokenTrackPrefab;
        [SerializeField] private Arrow arrowPrefab;
        [SerializeField] private CreatureView creaturePrefab;
        [SerializeField] private StationView stationPrefab;
        [SerializeField] private SpriteRenderer decorPrefab;
        [SerializeField] private SecretView secretPrefab;
        [SerializeField] private PlaceView placePrefab;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private SpriteRenderer track;
        [SerializeField] private Transform chalkTip;
        [SerializeField] private Transform ground;
        [Tooltip("World width of one repeat of the track sprite.")]
        [SerializeField] private float trackTile = 4f;

        private sealed class Segment
        {
            public float EndX;
            public readonly List<int> Nodes = new List<int>();
            public readonly List<SpriteRenderer> Decor = new List<SpriteRenderer>();
            public BrokenTrack Break;
            /// <summary>A station, a secret or a place. Rare enough to be made anew.</summary>
            public GameObject Place;
        }

        private readonly Queue<Segment> segments = new Queue<Segment>();
        private readonly List<SecretView> secrets = new List<SecretView>();
        private readonly List<PlaceView> places = new List<PlaceView>();
        private readonly HashSet<PlaceDefinition> hinted = new HashSet<PlaceDefinition>();
        private readonly HashSet<CreatureDefinition> warned = new HashSet<CreatureDefinition>();
        private Pool<GatherNode> nodes;
        private Pool<Pickup> pickups;
        private Pool<Arrow> arrows;
        private Pool<CreatureView> beasts;
        private Pool<BrokenTrack> breaks;
        private Pool<SpriteRenderer> decor;
        private readonly Dictionary<int, GatherNode> nodeViews = new Dictionary<int, GatherNode>();
        private readonly Dictionary<int, CreatureView> creatureViews = new Dictionary<int, CreatureView>();
        private BiomeDefinition visited;
        private RunController run;

        public void Bind(RunController controller)
        {
            run = controller;
            nodes ??= new Pool<GatherNode>(nodePrefab, transform);
            pickups ??= new Pool<Pickup>(pickupPrefab, transform);
            arrows ??= new Pool<Arrow>(arrowPrefab, transform);
            beasts ??= new Pool<CreatureView>(creaturePrefab, transform);
            breaks ??= new Pool<BrokenTrack>(brokenTrackPrefab, transform);
            decor ??= new Pool<SpriteRenderer>(decorPrefab, transform);
            Clear();
            run.Session.SegmentGenerated += OnSegmentGenerated;
            run.Session.LootDropped += OnLootDropped;
            run.Session.ItemAppeared += OnItemAppeared;
            run.Session.CreatureAppeared += OnCreatureAppeared;
            run.Session.CreatureHurt += OnCreatureHurt;
            run.Session.CreatureGone += OnCreatureGone;
            run.Session.SecretChanged += OnSecretChanged;
            run.Session.PlaceChanged += OnPlaceChanged;
            warned.Clear();
            hinted.Clear();
            visited = null;
        }

        /// <summary>Somebody at that position hits a tree, bush or rock.</summary>
        public void Strike(int nodeId, Vector2 from)
        {
            if (nodeViews.TryGetValue(nodeId, out var node) && node != null) node.Strike(from.x);
        }

        public void ShootArrow(Vector2 position, Vector2 velocity) =>
            arrows.Take(position).Launch(velocity, run);

        public void StrikeDoor(int secretId)
        {
            var secret = secrets.Find(view => view.State.Id == secretId);
            if (secret != null) secret.Door.Strike();
        }

        /// <summary>The secret that somebody at x would be in.</summary>
        public SecretView SecretAt(float x) => secrets.Find(view => Mathf.Abs(view.transform.position.x - x) < 9f);

        public bool FindLadder(Vector2 feet, float direction, out SecretView.Ladder ladder)
        {
            ladder = default;
            foreach (var secret in secrets)
                if (secret.FindLadder(feet, direction, out ladder)) return true;
            return false;
        }

        // ---------------------------------------------------------------- pools

        /// <summary>Every kind of thing that is used again, and how many of it were made so far.</summary>
        public int ObjectsMade => nodes.Made + pickups.Made + arrows.Made + beasts.Made + breaks.Made + decor.Made;

        public void Release(GatherNode node)
        {
            if (node.State != null) nodeViews.Remove(node.State.Id);
            node.Retire();
            nodes.Give(node);
        }

        public void Release(Pickup pickup) => pickups.Give(pickup);
        public void Release(Arrow arrow) => arrows.Give(arrow);
        public void Release(CreatureView creature) => beasts.Give(creature);

        /// <summary>A little burst of chalk crumbs.</summary>
        public void Dust(Vector2 position, int count)
        {
            dust.transform.position = position;
            dust.Emit(count);
        }

        private void OnSegmentGenerated(SegmentPlan plan, IReadOnlyList<NodeState> planned, TrackBreak trackBreak)
        {
            var segment = new Segment { EndX = plan.EndX };
            segments.Enqueue(segment);
            foreach (var node in planned)
            {
                if (node.IsDepleted) continue;
                var view = nodes.Take(new Vector3(node.X, 0.75f, 0f));
                view.Setup(run, node);
                nodeViews[node.Id] = view;
                segment.Nodes.Add(node.Id);
            }
            if (trackBreak != null)
            {
                segment.Break = breaks.Take(new Vector3(trackBreak.X + 0.6f, 0.75f, 0f));
                segment.Break.Setup(run, trackBreak);
            }
            if (plan.Station != null)
            {
                var station = Instantiate(stationPrefab, new Vector3(plan.StartX, 0f, 0f), Quaternion.identity, transform);
                station.Setup(run, plan.Station);
                segment.Place = station.gameObject;
            }
            if (run.Session.FindSecret(plan.Index) is { } secret)
            {
                var view = Instantiate(secretPrefab, new Vector3(secret.X, 0f, 0f), Quaternion.identity, transform);
                view.Setup(run, secret);
                secrets.Add(view);
                segment.Place = view.gameObject;
            }
            if (run.Session.FindPlace(plan.Index) is { } place)
            {
                var view = Instantiate(placePrefab, new Vector3(place.X, 0.75f, 0f), Quaternion.identity, transform);
                view.Setup(run, place);
                places.Add(view);
                segment.Place = view.gameObject;
            }
            Decorate(plan, segment);
        }

        private void OnSecretChanged(SecretState state)
        {
            var view = secrets.Find(secret => secret.State == state);
            if (view == null) return;
            view.Door.Show();
            foreach (var chest in view.Chests) chest.Show();
        }

        private void OnPlaceChanged(PlaceState state)
        {
            var view = places.Find(place => place.State == state);
            if (view != null) view.Change();
        }

        /// <summary>Said once a run for each kind of place.</summary>
        public void Hint(PlaceDefinition kind)
        {
            if (hinted.Add(kind)) run.Notify(kind.clue);
        }

        private void Discard(Segment segment)
        {
            foreach (int id in segment.Nodes)
                if (nodeViews.TryGetValue(id, out var node)) Release(node);
            foreach (var art in segment.Decor) decor.Give(art);
            if (segment.Break != null) breaks.Give(segment.Break);
            if (segment.Place == null) return;
            secrets.RemoveAll(view => view.gameObject == segment.Place);
            places.RemoveAll(view => view.gameObject == segment.Place);
            segment.Place.SetActive(false);
            Destroy(segment.Place);
        }

        /// <summary>Flowers, bones and puddles. Only for the eye, but the same on every screen.</summary>
        private void Decorate(SegmentPlan plan, Segment segment)
        {
            var kinds = plan.Biome.decor;
            if (kinds.Length == 0) return;
            var random = new DeterministicRandom(run.Session.Seed, ~plan.Index);
            int count = 2 + random.Index(4);
            float step = (plan.EndX - plan.StartX) / count;
            for (int i = 0; i < count; i++)
            {
                var art = decor.Take(new Vector3(plan.StartX + (i + random.Range(0.1f, 0.9f)) * step, 0.05f, 0f));
                segment.Decor.Add(art);
                art.sprite = kinds[random.Index(kinds.Length)];
                art.flipX = random.Value() < 0.5f;
                Sketch.Hide(art, run);
            }
        }

        /// <summary>Tells the local player what the land they just walked or rode into has to offer.</summary>
        private void Arrive()
        {
            var player = run.LocalPlayer;
            if (player == null || run.Session.IsOver) return;
            var here = run.Session.BiomeAt(player.Position.x);
            if (here == visited) return;
            // Everybody starts in the first one, and stepping back over the border is no news.
            if (visited != null && !string.IsNullOrEmpty(here.arrival)) run.Notify($"{here.displayName}: {here.arrival}");
            visited = here;
        }

        private void OnLootDropped(NodeState node, ResourceAmount loot)
        {
            // Hop out towards whoever is working on it.
            float side = WorkerSide(node.X);
            for (int i = 0; i < loot.amount; i++)
                run.Session.Toss(new ResourceAmount(loot.resource, 1), node.X + side * 0.3f, 1.1f,
                    side * Random.Range(0.4f, 1.1f), Random.Range(3.2f, 4.2f), false);
        }

        private void OnItemAppeared(LooseItem item)
        {
            if (item.Aboard || item.X > run.Session.Eraser.X)
                pickups.Take(new Vector3(item.X, item.Y, 0f)).Setup(run, item);
        }

        private void OnCreatureAppeared(Creature creature)
        {
            var view = beasts.Take(new Vector3(creature.X, creature.Y, 0f));
            view.Setup(run, creature);
            creatureViews[creature.Id] = view;
        }

        private void OnCreatureHurt(Creature creature)
        {
            if (creatureViews.TryGetValue(creature.Id, out var view)) view.Flinch();
            // The arrow that is drawn may be a frame or two behind the one that counts.
            float reach = creature.Definition.size.x * 0.5f + 1.2f;
            for (int i = arrows.Live.Count - 1; i >= 0; i--)
                if (arrows.Live[i].IsFlying && Mathf.Abs(arrows.Live[i].transform.position.x - creature.X) < reach) arrows.Live[i].Vanish();
        }

        private void OnCreatureGone(Creature creature)
        {
            if (creatureViews.Remove(creature.Id, out var view)) view.Leave();
        }

        /// <summary>Said once a run for each kind of beast, the first time one goes for the local player.</summary>
        public void Warn(CreatureDefinition kind, Vector2 position)
        {
            var player = run.LocalPlayer;
            if (warned.Contains(kind) || player == null || Vector2.Distance(player.Position, position) > 12f) return;
            warned.Add(kind);
            string name = kind.displayName.ToLowerInvariant();
            string advice = string.IsNullOrEmpty(kind.advice) ? "Hit it with [left mouse], or jump over its leap" : kind.advice;
            run.Notify($"{(name[0] == 'e' ? "An" : "A")} {name}! {advice}");
        }

        /// <summary>A crow has got something.</summary>
        public void CryThief(Creature thief, Vector2 position)
        {
            if (run.LocalPlayer != null && Vector2.Distance(run.LocalPlayer.Position, position) < 6f)
                run.Notify($"The {thief.Definition.displayName.ToLowerInvariant()} is off with 1 {thief.Loot.displayName.ToLowerInvariant()}! Hit it and it falls down");
        }

        private float WorkerSide(float x)
        {
            float best = float.PositiveInfinity, side = 1f;
            foreach (var member in run.Crew)
            {
                float distance = Mathf.Abs(member.Position.x - x);
                if (distance >= best) continue;
                best = distance;
                side = member.Position.x < x ? -1f : 1f;
            }
            return side;
        }

        /// <summary>Wipes the board for a new run.</summary>
        private void Clear()
        {
            while (segments.Count > 0) Discard(segments.Dequeue());
            nodes.GiveAll();
            pickups.GiveAll();
            arrows.GiveAll();
            beasts.GiveAll();
            nodeViews.Clear();
            creatureViews.Clear();
        }

        private void LateUpdate()
        {
            if (run == null) return;
            Arrive();
            float eraserX = run.Session.Eraser.X;
            float frontier = run.Session.FrontierX;

            while (segments.Count > 0 && segments.Peek().EndX < eraserX - 2f) Discard(segments.Dequeue());

            // Snap the left edge to whole tiles so the pattern stays still while the line grows.
            float left = Mathf.Floor(eraserX / trackTile) * trackTile - trackTile;
            track.transform.position = new Vector3(left, 0f, 0f);
            track.size = new Vector2(frontier - left, track.size.y);

            chalkTip.position = new Vector3(frontier, 0.45f + Mathf.Sin(Time.time * 11f) * 0.12f, 0f);
            ground.position = new Vector3(Mathf.Round(run.Session.Train.FrontX / 50f) * 50f, 0f, 0f);
        }
    }
}
