using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Flies point first, sticks where it lands and fades.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Arrow : MonoBehaviour
    {
        private const float StuckSeconds = 2.5f;

        [SerializeField] private Rigidbody2D body;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Collider2D tip;
        [Tooltip("What it flies through on the surface, and what underground.")]
        [SerializeField] private LayerMask throughAbove, throughBelow;

        private float stuck = -1f;
        private RunController run;

        public bool IsFlying => stuck < 0f;

        public void Launch(Vector2 velocity, RunController controller)
        {
            run = controller;
            stuck = -1f;
            spriteRenderer.color = Color.white;
            tip.excludeLayers = transform.position.y < Core.RunSession.Underground ? throughBelow : throughAbove;
            body.simulated = true;
            body.position = transform.position;
            body.linearVelocity = velocity;
            Point(velocity);
        }

        private void Update()
        {
            if (stuck < 0f)
            {
                Point(body.linearVelocity);
                // Only for show: whether it counts is up to the run.
                if (run.Session.CreatureAt(transform.position.x, transform.position.y) != null) Vanish();
                else if (transform.position.y < -12f) run.World.Release(this);
                return;
            }
            stuck += Time.deltaTime;
            spriteRenderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(StuckSeconds - stuck));
            if (stuck > StuckSeconds) run.World.Release(this);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (stuck >= 0f) return;
            stuck = 0f;
            run.Audio.Play(Sound.ArrowHit, transform.position);
            body.simulated = false;
        }

        /// <summary>It hit an animal.</summary>
        public void Vanish()
        {
            run.World.Dust(transform.position, 3);
            run.World.Release(this);
        }

        private void Point(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.01f) transform.right = direction;
        }
    }
}
