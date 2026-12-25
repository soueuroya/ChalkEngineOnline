using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Appears once the chalk line reaches it, like everything else on the board.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class Sketch : MonoBehaviour
    {
        private const float Seconds = 0.5f;

        private RunController run;
        private SpriteRenderer art;
        private Color drawn;
        private float shown;

        public static void Hide(SpriteRenderer art, RunController run)
        {
            // A pooled picture has one already, which remembers its real colour.
            if (!art.TryGetComponent(out Sketch sketch))
            {
                sketch = art.gameObject.AddComponent<Sketch>();
                sketch.art = art;
                sketch.drawn = art.color;
            }
            sketch.run = run;
            sketch.shown = 0f;
            sketch.enabled = true;
            sketch.Show();
        }

        private void Update()
        {
            if (transform.position.x > run.Session.FrontierX) return;
            shown = Mathf.Min(1f, shown + Time.deltaTime / Seconds);
            Show();
            if (shown >= 1f) enabled = false;
        }

        private void Show() => art.color = new Color(drawn.r, drawn.g, drawn.b, drawn.a * shown);
    }
}
