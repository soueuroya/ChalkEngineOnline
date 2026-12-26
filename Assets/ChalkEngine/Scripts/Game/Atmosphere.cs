using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>
    /// The air of the land that the view is in: what falls or drifts there, gusts of wind, and whatever passes by behind
    /// the track. Only for the eye, so every machine makes up its own.
    /// </summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private CameraRig rig;
        [Tooltip("Particles use this with the picture of their sheet.")]
        [SerializeField] private Material material;
        [Tooltip("One comes along with every gust.")]
        [SerializeField] private Sprite[] gust;
        [SerializeField] private float changeSeconds = 5f;
        [SerializeField] private Vector2 gustEvery = new Vector2(9f, 18f);
        [SerializeField] private float gustSeconds = 3.5f;
        [Tooltip("How much stronger the wind gets at the height of a gust.")]
        [SerializeField] private float gustStrength = 2.4f;

        /// <summary>Anything that falls starts at least this high.</summary>
        private const float Ceiling = 8.5f;
        private const float Margin = 5f;
        /// <summary>Emission is given for a view this wide.</summary>
        private const float UsualWidth = 24f;

        private sealed class Shower
        {
            public BiomeDefinition Land;
            public BiomeDefinition.Weather Kind;
            public ParticleSystem Particles;
            public float Level;
        }

        private sealed class Visitor
        {
            public BiomeDefinition.Passer Kind;
            public SpriteRenderer Art;
            public float X, Y, Speed, Phase, Age;
        }

        private readonly List<Shower> showers = new List<Shower>();
        private readonly HashSet<BiomeDefinition> known = new HashSet<BiomeDefinition>();
        private readonly Dictionary<Texture, Material> materials = new Dictionary<Texture, Material>();
        private readonly List<Visitor> visitors = new List<Visitor>();
        private readonly Stack<SpriteRenderer> spare = new Stack<SpriteRenderer>();
        private BiomeDefinition here;
        private float[] due = new float[0];
        private float gustDue, gustAge = float.PositiveInfinity, lastX;

        /// <summary>0 in still air, 1 at the height of a gust.</summary>
        public float Gust => gustAge >= gustSeconds ? 0f : Mathf.Sin(gustAge / gustSeconds * Mathf.PI);
        public int VisitorCount => visitors.Count;

        /// <summary>Everything that is falling or drifting at the moment.</summary>
        public int FleckCount
        {
            get
            {
                int count = 0;
                foreach (var shower in showers) count += shower.Particles.particleCount;
                return count;
            }
        }

        private float Middle => (rig.Left + rig.Right) * 0.5f;

        // After the camera has moved.
        private void LateUpdate()
        {
            if (run.Session == null) return;
            var land = run.Session.BiomeAt(Middle);
            if (land != here) Enter(land);
            Blow();
            foreach (var shower in showers) Rain(shower);
            Invite();
            float moved = Middle - lastX;
            lastX = Middle;
            // A new run starts somewhere else.
            if (Mathf.Abs(moved) > 30f) moved = 0f;
            for (int i = visitors.Count - 1; i >= 0; i--) Pass(i, moved);
        }

        private void Enter(BiomeDefinition land)
        {
            bool isFirst = here == null;
            here = land;
            gustDue = gustEvery.x * 0.5f;
            if (known.Add(land))
                foreach (var kind in land.weather) showers.Add(new Shower { Land = land, Kind = kind, Particles = Build(kind) });
            due = new float[land.passers.Length];
            for (int i = 0; i < due.Length; i++) due[i] = Random.Range(0.1f, 0.7f) * land.passers[i].every.y;
            if (isFirst)
            {
                lastX = Middle;
                foreach (var shower in showers)
                {
                    shower.Level = 1f;
                    Rain(shower);
                    shower.Particles.Simulate(shower.Particles.main.startLifetime.constantMax, true, true);
                    shower.Particles.Play();
                }
            }
        }

        // ---------------------------------------------------------------- weather

        private ParticleSystem Build(BiomeDefinition.Weather kind)
        {
            var particles = new GameObject(kind.name).AddComponent<ParticleSystem>();
            particles.Stop();
            particles.transform.SetParent(transform, false);
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(kind.size.x, kind.size.y);
            main.startColor = new Color(1f, 1f, 1f, kind.alpha);
            main.startLifetime = kind.seconds > 0f ? new ParticleSystem.MinMaxCurve(kind.seconds * 0.7f, kind.seconds * 1.3f)
                : new ParticleSystem.MinMaxCurve(Ceiling / kind.fall.y);
            // Streaks point the way they fly, everything else tumbles.
            main.startRotation = kind.spin > 0f ? new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f)
                : new ParticleSystem.MinMaxCurve(kind.fall.y > 0.5f ? Mathf.Atan2(-kind.wind, kind.fall.y) : 0f);
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(-kind.fall.y, -kind.fall.x);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.x = Wind(kind, 1f);
            if (kind.sway > 0f)
            {
                var noise = particles.noise;
                noise.enabled = true;
                noise.strength = kind.sway;
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.3f;
                noise.quality = ParticleSystemNoiseQuality.Medium;
            }
            if (kind.spin > 0f)
            {
                var spin = particles.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-kind.spin * Mathf.Deg2Rad, kind.spin * Mathf.Deg2Rad);
            }
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            float fade = kind.seconds > 0f ? 0.3f : 0.06f;
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fade), new GradientAlphaKey(1f, 1f - fade), new GradientAlphaKey(0f, 1f)
            });
            color.color = gradient;
            var sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            foreach (var sprite in kind.sprites) sheet.AddSprite(sprite);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            var art = particles.GetComponent<ParticleSystemRenderer>();
            art.sharedMaterial = MaterialFor(kind.sprites[0].texture);
            art.sortingOrder = kind.order;
            particles.Play();
            return particles;
        }

        private Material MaterialFor(Texture picture)
        {
            if (!materials.TryGetValue(picture, out var found)) materials[picture] = found = new Material(material) { mainTexture = picture };
            return found;
        }

        private static ParticleSystem.MinMaxCurve Wind(BiomeDefinition.Weather kind, float strength) =>
            new ParticleSystem.MinMaxCurve(kind.wind * strength * 1.3f, kind.wind * strength * 0.7f);

        private void Rain(Shower shower)
        {
            shower.Level = Mathf.MoveTowards(shower.Level, shower.Land == here ? 1f : 0f, Time.deltaTime / changeSeconds);
            var kind = shower.Kind;
            float width = rig.Right - rig.Left + Margin * 2f;
            var emission = shower.Particles.emission;
            emission.rateOverTime = kind.perSecond * shower.Level * width / UsualWidth;
            if (shower.Level <= 0f && shower.Particles.particleCount == 0) return;
            var shape = shower.Particles.shape;
            if (kind.seconds > 0f)
            {
                shower.Particles.transform.position = new Vector3(Middle - kind.wind * kind.seconds * 0.5f, (kind.height.x + kind.height.y) * 0.5f, 0f);
                shape.scale = new Vector3(width, kind.height.y - kind.height.x, 0.01f);
            }
            else
            {
                float top = Mathf.Max(Ceiling, rig.Top + 0.5f), seconds = top / kind.fall.y;
                var main = shower.Particles.main;
                main.startLifetime = seconds;
                // Upwind, so that it comes down where it can be seen.
                float drift = kind.wind * seconds;
                shower.Particles.transform.position = new Vector3(Middle - drift * 0.5f, top, 0f);
                shape.scale = new Vector3(width + Mathf.Abs(drift), 0.2f, 0.01f);
            }
            if (Gust <= 0f) return;
            var velocity = shower.Particles.velocityOverLifetime;
            velocity.x = Wind(kind, 1f + gustStrength * Gust);
        }

        /// <summary>Only up in the mountains.</summary>
        private void Blow()
        {
            gustAge += Time.deltaTime;
            if (!here.gusts) return;
            gustDue -= Time.deltaTime;
            if (gustDue > 0f) return;
            gustDue = Random.Range(gustEvery.x, gustEvery.y);
            gustAge = 0f;
            for (int i = Random.Range(2, 4); i > 0; i--)
            {
                float depth = Random.Range(0.1f, 0.6f);
                Add(new BiomeDefinition.Passer
                {
                    frames = gust, framesPerSecond = Random.Range(7f, 10f), once = true, alpha = 0.45f - depth * 0.35f, order = -40, depth = depth, followsWind = true
                }, Random.Range(rig.Left + 2f, rig.Right - 2f), Random.Range(1.5f, 6.5f), -1.2f, Random.Range(0.8f, 1.3f), -0.4f * i);
            }
        }

        // ---------------------------------------------------------------- whatever passes by

        private void Invite()
        {
            for (int i = 0; i < due.Length; i++)
            {
                due[i] -= Time.deltaTime;
                if (due[i] > 0f) continue;
                var kind = here.passers[i];
                due[i] = Random.Range(kind.every.x, kind.every.y);
                int count = Random.Range(kind.count.x, kind.count.y + 1);
                int direction = kind.followsWind || Random.value < 0.5f ? -1 : 1;
                float speed = Random.Range(kind.speed.x, kind.speed.y) * direction, y = Random.Range(kind.height.x, kind.height.y);
                float scale = Random.Range(kind.scale.x, kind.scale.y), half = kind.frames[0].bounds.extents.x * scale + 0.5f;
                float x = kind.seconds > 0f ? Middle : direction > 0 ? rig.Left - half : rig.Right + half;
                for (int k = 0; k < count; k++)
                {
                    int row = (k + 1) / 2, wing = k % 2 == 0 ? 1 : -1;
                    var offset = kind.inFormation ? new Vector2(-direction * row * kind.spread.x, wing * row * kind.spread.y)
                        : new Vector2(-direction * k * kind.spread.x * Random.Range(0.6f, 1.4f), Random.Range(-1f, 1f) * kind.spread.y);
                    Add(kind, x + offset.x, y + offset.y, speed * (kind.inFormation ? 1f : Random.Range(0.85f, 1.15f)), scale, 0f);
                }
            }
        }

        private void Add(BiomeDefinition.Passer kind, float x, float y, float speed, float scale, float age)
        {
            var art = spare.Count > 0 ? spare.Pop() : new GameObject("Passer").AddComponent<SpriteRenderer>();
            art.transform.SetParent(transform, false);
            art.gameObject.SetActive(true);
            art.sharedMaterial = material;
            art.sortingOrder = kind.order;
            art.flipX = speed < 0f;
            art.transform.localScale = Vector3.one * scale;
            art.transform.localRotation = Quaternion.identity;
            art.color = Color.clear;
            visitors.Add(new Visitor { Kind = kind, Art = art, X = x, Y = y, Speed = speed, Phase = Random.Range(0f, 10f), Age = age });
        }

        private void Pass(int index, float moved)
        {
            var visitor = visitors[index];
            var kind = visitor.Kind;
            visitor.Age += Time.deltaTime;
            visitor.X += visitor.Speed * (kind.followsWind ? 1f + Gust : 1f) * Time.deltaTime + moved * kind.depth;
            float frame = Mathf.Max(0f, visitor.Age) * kind.framesPerSecond + (kind.once ? 0f : visitor.Phase);
            float half = kind.frames[0].bounds.extents.x * visitor.Art.transform.localScale.x + 0.5f;
            bool isOver = kind.once ? frame >= kind.frames.Length
                : kind.seconds > 0f ? visitor.Age > kind.seconds
                : visitor.Speed > 0f ? visitor.X - half > rig.Right + 0.1f && visitor.Age > 1f : visitor.X + half < rig.Left - 0.1f && visitor.Age > 1f;
            if (isOver || Mathf.Abs(visitor.X - Middle) > 60f)
            {
                visitor.Art.gameObject.SetActive(false);
                spare.Push(visitor.Art);
                visitors.RemoveAt(index);
                return;
            }
            float swing = Mathf.Sin((visitor.Age + visitor.Phase) * kind.bobSpeed);
            float y = visitor.Y + (kind.bounces ? Mathf.Abs(swing) : swing) * kind.bob;
            visitor.Art.transform.position = new Vector3(visitor.X, y, 0f);
            if (kind.spin != 0f) visitor.Art.transform.Rotate(0f, 0f, -Mathf.Sign(visitor.Speed) * kind.spin * Time.deltaTime);
            visitor.Art.sprite = kind.frames[(int)frame % kind.frames.Length];
            float alpha = kind.alpha * Mathf.Clamp01(visitor.Age * 2f);
            if (visitor.Age < 0f) alpha = 0f;
            if (kind.seconds > 0f) alpha = kind.alpha * Mathf.Sin(Mathf.Clamp01(visitor.Age / kind.seconds) * Mathf.PI) * (0.85f + 0.15f * swing);
            visitor.Art.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
