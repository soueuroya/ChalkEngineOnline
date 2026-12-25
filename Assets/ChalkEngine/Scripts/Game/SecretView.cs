using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A giant tree or cave: its picture, floors, ladders, door and chests, all as the definition says. Origin is the door.</summary>
    public sealed class SecretView : MonoBehaviour
    {
        /// <summary>In world space.</summary>
        public struct Ladder
        {
            public float X, Bottom, Top;
        }

        private const float LadderWidth = 0.55f;
        private const float ClueRange = 7f;

        [SerializeField] private SpriteRenderer art;
        [SerializeField] private SecretDoor door;
        [SerializeField] private SecretChest chestPrefab;
        [SerializeField] private int layer;

        private RunController run;
        private bool hinted;

        public SecretState State { get; private set; }
        public SecretDoor Door => door;
        public IReadOnlyList<SecretChest> Chests => chests;
        private readonly List<SecretChest> chests = new List<SecretChest>();

        public void Setup(RunController controller, SecretState state)
        {
            run = controller;
            State = state;
            var kind = state.Definition;
            name = kind.displayName;
            art.sprite = kind.art;
            art.sortingOrder = kind.sortingOrder;
            foreach (var floor in kind.floors) Floor(floor);
            foreach (var wall in kind.walls) Box("Rock", wall);
            door.Setup(run, state);
            for (int i = 0; i < kind.chests.Length; i++)
            {
                var chest = Instantiate(chestPrefab, transform);
                chest.transform.localPosition = new Vector3(kind.chests[i].x, kind.chests[i].y + 0.75f, 0f);
                chest.Setup(run, state, i);
                chests.Add(chest);
            }
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>()) Sketch.Hide(renderer, run);
        }

        /// <summary>A ladder within arm's reach that leads on in this direction from where the feet are.</summary>
        public bool FindLadder(Vector2 feet, float direction, out Ladder found)
        {
            found = default;
            if (!State.IsOpen) return false;
            foreach (var ladder in State.Definition.ladders)
            {
                found = new Ladder { X = transform.position.x + ladder.x, Bottom = ladder.bottom, Top = ladder.top };
                if (Mathf.Abs(feet.x - found.X) > LadderWidth || feet.y < found.Bottom - 0.4f || feet.y > found.Top + 0.4f) continue;
                if (direction > 0f ? feet.y > found.Top - 0.1f : feet.y < found.Bottom + 0.1f) continue;
                // Nobody gets in while the engine stands in front, but whoever is inside can always get out.
                bool entering = Mathf.Abs(feet.y) < 0.3f;
                if (!entering || !run.Session.IsBehindEngine(found.X)) return true;
            }
            return false;
        }

        /// <summary>The nearest ladder that leads from here back towards the door.</summary>
        public bool FindWayOut(Vector2 feet, out Ladder way)
        {
            way = default;
            float nearest = float.PositiveInfinity;
            foreach (var ladder in State.Definition.ladders)
            {
                float x = transform.position.x + ladder.x, away = Mathf.Abs(x - feet.x);
                if (Mathf.Abs((feet.y < 0f ? ladder.bottom : ladder.top) - feet.y) >= 0.6f || away >= nearest) continue;
                nearest = away;
                way = new Ladder { X = x, Bottom = ladder.bottom, Top = ladder.top };
            }
            return nearest < float.PositiveInfinity;
        }

        /// <summary>How high up its treasure is, for as long as it is there. 0 if there is none above the ground.</summary>
        public float TreasureHeight
        {
            get
            {
                var chests = State.Definition.chests;
                for (int i = 0; i < chests.Length; i++)
                    if (chests[i].relic && !State.IsEmptied(i)) return Mathf.Max(0f, chests[i].y);
                return 0f;
            }
        }

        private void Update()
        {
            var player = run.LocalPlayer;
            if (hinted || player == null || State.IsOpen || Mathf.Abs(player.Position.x - transform.position.x) > ClueRange
                || transform.position.x > run.Session.FrontierX) return;
            hinted = true;
            run.Notify(State.Definition.clue);
        }

        private void Floor(SecretDefinition.Floor floor)
        {
            var box = Box("Floor", new Rect(floor.left, floor.y - 0.2f, floor.right - floor.left, 0.2f));
            box.usedByEffector = true;
            var effector = box.gameObject.AddComponent<PlatformEffector2D>();
            effector.surfaceArc = 160f;
            effector.useSideFriction = false;
        }

        private BoxCollider2D Box(string label, Rect area)
        {
            var part = new GameObject(label) { layer = layer };
            part.transform.SetParent(transform, false);
            var box = part.AddComponent<BoxCollider2D>();
            box.offset = area.center;
            box.size = area.size;
            return box;
        }
    }
}
