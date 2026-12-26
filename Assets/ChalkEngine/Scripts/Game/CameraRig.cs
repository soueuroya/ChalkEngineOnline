using System;
using UnityEngine;

namespace ChalkEngine.Game
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private Transform background;
        [SerializeField] private Layer sky;
        [Tooltip("As many as a biome has backdrops, the farthest first.")]
        [SerializeField] private Layer[] horizon;
        [SerializeField] private float horizonSeconds = 2.5f;
        [SerializeField] private float backgroundTile = 20.48f;
        [SerializeField, Range(0, 1)] private float backgroundParallax = 0.9f;
        [SerializeField] private float baseSize = 5.4f;
        [Tooltip("Extra view while standing at the train lever.")]
        [SerializeField] private float leverSize = 1.6f;
        [Header("At the lever, for classes that see ahead")]
        [SerializeField] private float drivingSize = 3f;
        [SerializeField] private float drivingLead = 9f;
        [SerializeField] private float leadSmoothTime = 0.55f;
        [Tooltip("This close to a giant tree, the view goes all the way up to the treasure.")]
        [SerializeField] private float treasureRange = 5.5f;
        [Tooltip("Share of the screen that the bar at the top covers.")]
        [SerializeField] private float barFraction = 0.09f;
        [Header("Framing")]
        [SerializeField] private float groundFraction = 0.27f;
        [SerializeField] private float smoothTime = 0.18f;

        /// <summary>One strip of the landscape. The nearer it is, the faster it goes by.</summary>
        [Serializable]
        private struct Layer
        {
            public Transform root;
            public SpriteRenderer art;
            [Tooltip("Shows the land that is left behind while the two change over.")]
            public SpriteRenderer oldArt;
            [Tooltip("1 stands still on screen, 0 moves with the track.")]
            [Range(0, 1)] public float parallax;

            public void Follow(float x) => root.position = new Vector3(Parallax(x, parallax, art.sprite.bounds.size.x), 0f, 0f);
        }

        private Camera view;
        private float velocity;
        private float sizeVelocity;
        private float shake;
        private float lead = 1f;
        private float leadVelocity;
        private float focus;
        private float change = 1f;
        private float liftVelocity;

        /// <summary>How far the view follows somebody up a tree or down a cave.</summary>
        public float Lift { get; private set; }

        /// <summary>The edges of the picture in the world.</summary>
        public float Left => transform.position.x - view.orthographicSize * view.aspect;
        public float Right => transform.position.x + view.orthographicSize * view.aspect;

        public float Top => transform.position.y + view.orthographicSize;

        private void Awake() => view = GetComponent<Camera>();

        public void Shake() => shake = GameSettings.Shake ? 1f : 0f;

        public void Snap(float x)
        {
            focus = x;
            Lift = 0f;
            transform.position = new Vector3(x + lead, transform.position.y, transform.position.z);
        }

        private void LateUpdate()
        {
            float size = baseSize;
            float wantedLead = 1f, wantedLift = 0f;
            var player = run.LocalPlayer;
            if (player != null)
            {
                bool erased = player.State.IsErased;
                float target = erased ? run.Train.SpawnPosition.x : player.transform.position.x;
                focus = Mathf.SmoothDamp(focus, target, ref velocity, smoothTime);
                size += player.State.Class.extraSight;
                if (player.IsInSecret && !erased)
                {
                    float middle = view.orthographicSize * (1f - 2f * groundFraction), height = player.Position.y;
                    wantedLift = height > 0.5f ? Mathf.Max(0f, height - middle + 1f) : Mathf.Min(0f, height - middle + 1f);
                }
                // Whoever stands before a giant tree gets to see what is at the top.
                if (!erased && !player.IsOnTrain && run.World.SecretAt(player.transform.position.x) is { } secret
                    && Mathf.Abs(secret.transform.position.x - player.transform.position.x) < treasureRange && secret.TreasureHeight > 0f)
                    size = Mathf.Max(size, (secret.TreasureHeight + 1.4f) / (2f * (1f - groundFraction - barFraction)));
                if (player.Target is TrainStation station && station.StationKind == TrainStation.Kind.Lever)
                {
                    bool seesAhead = player.State.Class.seesAheadWhenDriving;
                    size = seesAhead ? baseSize + drivingSize : size + leverSize;
                    if (seesAhead) wantedLead = drivingLead;
                }
            }
            lead = Mathf.SmoothDamp(lead, wantedLead, ref leadVelocity, leadSmoothTime);
            float x = focus + lead;
            view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, size, ref sizeVelocity, 0.3f);
            // Keep the ground line at a fixed height on screen at any zoom.
            float y = view.orthographicSize * (1f - 2f * groundFraction);
            Lift = Mathf.SmoothDamp(Lift, wantedLift, ref liftVelocity, 0.35f);
            y += Lift;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 2f);
            y += Mathf.Sin(Time.time * 60f) * shake * shake * 0.25f;
            transform.position = new Vector3(x, y, transform.position.z);

            background.position = new Vector3(Parallax(x, backgroundParallax, backgroundTile), 0f, 0f);
            UpdateHorizon();
            sky.Follow(x);
            foreach (var layer in horizon) layer.Follow(x);
        }

        private void UpdateHorizon()
        {
            var wanted = run.Session?.BiomeAt(focus).backdrops;
            if (change >= 1f && wanted != null && wanted.Length == horizon.Length && wanted[0] != horizon[0].art.sprite)
            {
                for (int i = 0; i < horizon.Length; i++)
                {
                    horizon[i].oldArt.sprite = horizon[i].art.sprite;
                    horizon[i].art.sprite = wanted[i];
                }
                change = 0f;
            }
            if (change >= 1f) return;
            change = Mathf.Min(1f, change + Time.deltaTime / horizonSeconds);
            foreach (var layer in horizon)
            {
                layer.art.color = new Color(1f, 1f, 1f, change);
                layer.oldArt.color = new Color(1f, 1f, 1f, 1f - change);
                layer.oldArt.enabled = change < 1f;
            }
        }

        /// <summary>Lags behind the camera, jumping by whole tiles so that it always covers the view.</summary>
        private static float Parallax(float x, float amount, float tile)
        {
            float offset = x * amount;
            return offset + Mathf.Round((x - offset) / tile) * tile;
        }
    }
}
