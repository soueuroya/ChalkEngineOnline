using UnityEngine;

namespace ChalkEngine.Game
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private Transform background;
        [SerializeField] private Transform hills;
        [Tooltip("The horizon of this biome, and of the one before it while they change over.")]
        [SerializeField] private SpriteRenderer horizon;
        [SerializeField] private SpriteRenderer oldHorizon;
        [SerializeField, Range(0, 1)] private float horizonAlpha = 0.24f;
        [SerializeField] private float horizonSeconds = 2.5f;
        [SerializeField] private float backgroundTile = 20.48f;
        [SerializeField, Range(0, 1)] private float backgroundParallax = 0.9f;
        [SerializeField] private float hillsTile = 16f;
        [SerializeField, Range(0, 1)] private float hillsParallax = 0.7f;
        [SerializeField] private float baseSize = 5.4f;
        [Tooltip("Extra view while standing at the train lever.")]
        [SerializeField] private float leverSize = 1.6f;
        [Header("At the lever, for classes that see ahead")]
        [SerializeField] private float drivingSize = 3f;
        [SerializeField] private float drivingLead = 9f;
        [SerializeField] private float leadSmoothTime = 0.55f;
        [Header("Framing")]
        [SerializeField] private float groundFraction = 0.27f;
        [SerializeField] private float smoothTime = 0.18f;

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
            hills.position = new Vector3(Parallax(x, hillsParallax, hillsTile), 0f, 0f);
            UpdateHorizon();
        }

        private void UpdateHorizon()
        {
            var wanted = run.Session?.BiomeAt(focus).backdrop;
            if (change >= 1f && wanted != null && wanted != horizon.sprite)
            {
                oldHorizon.sprite = horizon.sprite;
                horizon.sprite = wanted;
                change = 0f;
            }
            change = Mathf.Min(1f, change + Time.deltaTime / horizonSeconds);
            horizon.color = new Color(1f, 1f, 1f, horizonAlpha * change);
            oldHorizon.color = new Color(1f, 1f, 1f, horizonAlpha * (1f - change));
        }

        /// <summary>Lags behind the camera, jumping by whole tiles so that it always covers the view.</summary>
        private static float Parallax(float x, float amount, float tile)
        {
            float offset = x * amount;
            return offset + Mathf.Round((x - offset) / tile) * tile;
        }
    }
}
