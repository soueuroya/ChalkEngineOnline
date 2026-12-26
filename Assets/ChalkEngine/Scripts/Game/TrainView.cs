using ChalkEngine.Core;
using System.Collections.Generic;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Moves the engine's kinematic body to match the simulation and animates it. Origin is the rear of the engine; carts hang behind it.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class TrainView : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private TrainStation[] stations;
        [SerializeField] private CartView cartPrefab;

        [Header("Running gear")]
        [SerializeField] private Transform[] wheels;
        [SerializeField] private float wheelRadius = 0.47f;
        [SerializeField] private Transform rod;
        [SerializeField] private float crankRadius = 0.2f;
        [SerializeField] private ParticleSystem smoke;

        [Header("Controls")]
        [SerializeField] private Transform lever;
        [SerializeField] private float leverSwing = 34f;

        [Header("Fuel")]
        [SerializeField] private ResourceDefinition fuel;
        [SerializeField] private Transform needle;
        [SerializeField] private float needleSwing = 56f;
        [SerializeField] private SpriteRenderer flames;
        [SerializeField] private Sprite[] flameFrames;
        [SerializeField] private SpriteRenderer[] logs;

        [Header("Cowcatcher: one bar per point of health, from the boiler outwards")]
        [SerializeField] private SpriteRenderer[] bars;
        [SerializeField] private Sprite[] wholeBars;
        [SerializeField] private Sprite[] brokenBars;

        [Header("Somebody to bring to the next station")]
        [SerializeField] private SpriteRenderer passenger;
        [SerializeField] private Sprite[] passengerFrames;

        private readonly List<CartView> carts = new List<CartView>();
        private RunController run;
        private TrainState state;
        private Vector3? rodRest;
        private float wheelAngle;
        private float needleAngle;
        private float leverAngle;

        public Vector2 SpawnPosition => spawnPoint.position;
        /// <summary>Side by side, so that a crew does not start in one heap.</summary>
        public Vector2 SpawnFor(PlayerState player) => SpawnPosition + Vector2.right * (player.Id % 4 * 0.7f);
        /// <summary>How fast the floor carries whoever stands on it.</summary>
        public float Speed => state?.Velocity ?? 0f;

        public TrainStation Station(TrainStation.Kind kind) =>
            System.Array.Find(stations, station => station.StationKind == kind);

        public void Bind(RunController controller)
        {
            run = controller;
            state = run.Session.Train;
            foreach (var station in stations) station.Bind(run);
            body.position = transform.position = new Vector3(state.EngineRearX, 0f, 0f);
            foreach (var cart in carts)
            {
                cart.gameObject.SetActive(false);
                Destroy(cart.gameObject);
            }
            carts.Clear();
            foreach (var cart in state.Carts) HangOn(cart);
            run.Session.CartAdded += OnCartAdded;
            run.Session.CartLost += OnCartLost;
            rodRest ??= rod.localPosition;
            needleAngle = needleSwing;
            leverAngle = leverSwing;
        }

        /// <summary>Called right after the simulation step, inside FixedUpdate.</summary>
        public void Follow() => body.MovePosition(new Vector2(state.EngineRearX, 0f));

        public CartView Find(CartDefinition cart) => carts.Find(view => view.Cart == cart);

        /// <summary>The cart above or below this spot, or null.</summary>
        public CartView CartAt(float x) => carts.Find(view => x >= view.transform.position.x && x < view.transform.position.x + view.Cart.length);

        private void OnCartAdded(CartDefinition cart)
        {
            var view = HangOn(cart);
            var middle = view.transform.position + Vector3.right * cart.length * 0.5f;
            for (int i = 0; i < 6; i++) run.World.Dust(middle + new Vector3((i - 2.5f) * 0.8f, 0.3f + i % 2 * 1.6f, 0f), 6);
            run.Audio.Play(Sound.Couple, middle);
        }

        private void OnCartLost(CartDefinition cart)
        {
            var view = Find(cart);
            if (view == null) return;
            carts.Remove(view);
            for (int i = 0; i < 8; i++) run.World.Dust(view.transform.position + new Vector3((i + 0.5f) / 8f * cart.length, 0.5f + i % 3, 0f), 7);
            run.Audio.Play(Sound.Erased, view.transform.position + Vector3.right * cart.length * 0.5f);
            run.View.Shake();
            string warning = carts.Count > 0 ? "The next cart is in danger!" : "The engine is next!";
            run.Notify($"The eraser took the {cart.displayName.ToLowerInvariant()} and all that was in it! {warning}");
            view.gameObject.SetActive(false);
            Destroy(view.gameObject);
        }

        private CartView HangOn(CartDefinition cart)
        {
            float rear = -cart.length;
            foreach (var other in carts) rear -= other.Cart.length;
            var view = Instantiate(cartPrefab, transform);
            view.transform.localPosition = new Vector3(rear, 0f, 0f);
            view.Setup(run, cart);
            carts.Add(view);
            return view;
        }

        private void Update()
        {
            if (state == null) return;
            float delta = Time.deltaTime;

            wheelAngle -= state.Speed * delta / wheelRadius * Mathf.Rad2Deg;
            foreach (var wheel in wheels) wheel.localRotation = Quaternion.Euler(0f, 0f, wheelAngle);
            foreach (var cart in carts) cart.Roll(wheelAngle);
            rod.localPosition = rodRest.Value + Quaternion.Euler(0f, 0f, wheelAngle) * Vector3.right * crankRadius;

            // Full points up at F, empty down at E; the needle trembles a little while running.
            float wanted = Mathf.Lerp(needleSwing, -needleSwing, state.FuelFraction);
            needleAngle = Mathf.Lerp(needleAngle, wanted, 1f - Mathf.Exp(-6f * delta));
            float tremble = state.Speed * Mathf.Sin(Time.time * 31f) * 0.5f;
            needle.localRotation = Quaternion.Euler(0f, 0f, needleAngle + tremble);

            wanted = Mathf.Lerp(leverSwing, -leverSwing, state.Notch / (float)state.MaxNotch);
            leverAngle = Mathf.Lerp(leverAngle, wanted, 1f - Mathf.Exp(-14f * delta));
            lever.localRotation = Quaternion.Euler(0f, 0f, leverAngle);

            bool burning = state.Fuel > 0f;
            flames.enabled = burning;
            flames.sprite = flameFrames[(int)(Time.time * 12f) % flameFrames.Length];
            flames.transform.localScale = new Vector3(1f, Mathf.Lerp(0.55f, 1f, state.FuelFraction * 1.5f), 1f);
            var emission = smoke.emission;
            emission.rateOverTime = burning ? 1.2f + state.Speed * 2f : 0f;

            bool riding = run.Session.HasPassenger;
            if (riding != passenger.enabled) run.World.Dust(passenger.transform.position + Vector3.up * 0.8f, 10);
            passenger.enabled = riding;
            passenger.sprite = passengerFrames[(int)(Time.time * 8f) % passengerFrames.Length];

            int stored = run.Session.Storage.Count(fuel);
            for (int i = 0; i < logs.Length; i++) logs[i].enabled = i < stored;
            for (int i = 0; i < bars.Length; i++) bars[i].sprite = i < state.Health ? wholeBars[i] : brokenBars[i];
        }
    }
}
