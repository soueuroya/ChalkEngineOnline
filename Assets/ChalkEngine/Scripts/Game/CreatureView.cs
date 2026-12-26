using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Draws one animal: where it is, what it is up to, and what that sounds like.</summary>
    public sealed class CreatureView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [Tooltip("Marks the spot that an eagle is about to hit.")]
        [SerializeField] private SpriteRenderer shadow;
        [Tooltip("What a crow is carrying off.")]
        [SerializeField] private SpriteRenderer loot;
        [Tooltip("The chalk line of the rail that everybody stands on.")]
        [SerializeField] private float groundHeight = 0.05f;
        [SerializeField] private int shyOrder = 12;
        [Tooltip("In front of the engine, so that nobody is bitten by something they cannot see.")]
        [SerializeField] private int hostileOrder = 27;

        private RunController run;
        private Creature creature;
        private CreatureMood shownMood;
        private CreatureDefinition.Clip clip;
        private bool loops = true;
        private float frame;
        private float flash;
        private float shadowHeight;

        private Vector2 Middle => (Vector2)transform.position + Vector2.up * creature.Definition.size.y * 0.5f;

        public void Setup(RunController controller, Creature shown)
        {
            run = controller;
            creature = shown;
            shownMood = CreatureMood.Calm;
            flash = 0f;
            shadow.enabled = loot.enabled = false;
            transform.rotation = Quaternion.identity;
            name = creature.Definition.displayName;
            spriteRenderer.sortingOrder = creature.Definition.IsHostile ? hostileOrder : shyOrder;
            transform.position = Wanted;
            Play(Resting, true);
            frame = creature.Id * 3 % clip.frames.Length; // Neighbours should not nod in step.
            Update();
        }

        /// <summary>Something hit it.</summary>
        public void Flinch()
        {
            flash = CharacterView.FlashSeconds;
            run.World.Dust(Middle, 5);
            run.Audio.Play(Sound.Thump, Middle);
            if (creature.Definition.rolls) run.Audio.Play(Sound.Rustle, Middle);
            if (creature.Definition.IsHostile && creature.Health <= 0) run.Audio.Play(IsSnake ? Sound.SnakeDeath : Sound.Yelp, Middle);
        }

        /// <summary>Back to chalk dust.</summary>
        public void Leave()
        {
            if (spriteRenderer.enabled && creature.Y < 5f) run.World.Dust(Middle, 14);
            creature = null;
            run.World.Release(this);
        }

        private bool IsSnake => creature.Definition.attack == AttackStyle.Ambush;

        private Vector3 Wanted => new Vector3(creature.X, creature.Y + groundHeight + (creature.Definition.rolls ? Hop : Arc), 0f);

        /// <summary>A tumbleweed turns around its middle, and bounces along.</summary>
        private float Hop => creature.Definition.size.y * 0.5f
            + (creature.Mood == CreatureMood.Stroll ? Mathf.Abs(Mathf.Sin(creature.Age * 3.4f)) * 0.4f : 0f);

        /// <summary>A leap to another floor goes over its edge, not through it.</summary>
        private float Arc => creature.Definition.Flies || creature.Mood != CreatureMood.Leap || creature.VelocityY == 0f ? 0f
            : Mathf.Sin(Mathf.Clamp01(creature.Age / creature.Definition.leapSeconds) * Mathf.PI) * 0.5f;

        private void Update()
        {
            if (creature == null) return;
            // The run moves in fixed steps; the drawing glides between them.
            transform.position = Vector3.Lerp(transform.position, Wanted, 1f - Mathf.Exp(-30f * Time.deltaTime));
            transform.localScale = new Vector3(creature.Facing, 1f, 1f);
            spriteRenderer.enabled = creature.X < run.Session.FrontierX;
            if (creature.Definition.rolls && creature.Mood == CreatureMood.Stroll)
                transform.Rotate(0f, 0f, -creature.VelocityX / (creature.Definition.size.y * 0.5f) * Mathf.Rad2Deg * Time.deltaTime);
            ShowShadow();
            ShowLoot();
            flash -= Time.deltaTime;
            spriteRenderer.color = flash > 0f ? CharacterView.Pain : Color.white;

            if (creature.Mood != shownMood) Change(creature.Mood);
            frame += Time.deltaTime * clip.framesPerSecond;
            if (frame >= clip.frames.Length)
            {
                if (loops || IsHovering) frame %= clip.frames.Length;
                else if (creature.Mood == CreatureMood.Rest) Play(Resting, true);
                else frame = clip.frames.Length - 1;
            }
            spriteRenderer.sprite = clip.frames[(int)frame];
        }

        private bool IsAirborne => creature.Definition.Flies && creature.Deck == 0 && creature.Y > 0.3f;
        private bool IsHovering => creature.Definition.Flies && creature.Mood == CreatureMood.Crouch;
        private CreatureDefinition.Clip Resting => IsAirborne ? creature.Definition.run : creature.Definition.idle;

        /// <summary>It hangs from its feet, for everybody to see.</summary>
        private void ShowLoot()
        {
            loot.enabled = creature.Loot != null && spriteRenderer.enabled;
            if (!loot.enabled) return;
            loot.sprite = creature.Loot.icon;
            loot.color = creature.Loot.tint;
            loot.sortingOrder = spriteRenderer.sortingOrder + 1;
            float size = loot.transform.localScale.y;
            loot.transform.localScale = new Vector3(size * creature.Facing, size, 1f);
        }

        /// <summary>On the floor of whoever stands closest to the spot. It tightens as the moment comes.</summary>
        private void ShowShadow()
        {
            var kind = creature.Definition;
            bool shows = kind.attack == AttackStyle.Dive && spriteRenderer.enabled
                && (creature.Mood == CreatureMood.Crouch || creature.Mood == CreatureMood.Leap && creature.VelocityY < 0f);
            if (shows)
            {
                float best = float.PositiveInfinity, floor = 0f;
                foreach (var member in run.Crew)
                {
                    float away = Mathf.Abs(member.Position.x - creature.X);
                    if (away >= best) continue;
                    best = away;
                    floor = Mathf.Max(0f, member.Position.y - 0.75f);
                }
                // Jumping does not lift it.
                shadowHeight = shadow.enabled ? Mathf.Min(shadowHeight, floor) : floor;
                float ready = creature.Mood == CreatureMood.Leap ? 1f : Mathf.Clamp01(creature.Age / kind.crouchSeconds);
                shadow.transform.position = new Vector3(transform.position.x, shadowHeight + groundHeight + 0.05f, 0f);
                shadow.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.85f, ready);
                shadow.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 1f, ready));
            }
            shadow.enabled = shows;
        }

        private void Change(CreatureMood mood)
        {
            var before = shownMood;
            shownMood = mood;
            var kind = creature.Definition;
            switch (mood)
            {
                case CreatureMood.Stroll:
                    Play(IsAirborne ? kind.run : kind.walk, true);
                    break;
                case CreatureMood.Flee:
                    Play(kind.run, true);
                    if (kind.Flies) run.Audio.Play(Sound.Flutter, Middle);
                    if (creature.Loot != null) run.World.CryThief(creature, Middle);
                    break;
                case CreatureMood.Chase:
                    Play(kind.run, true);
                    run.World.Warn(kind, Middle);
                    break;
                case CreatureMood.Crouch:
                    Play(kind.crouch, false);
                    run.World.Warn(kind, Middle);
                    run.Audio.Play(kind.attack switch
                    {
                        AttackStyle.Swoop => Sound.Caw,
                        AttackStyle.Dive => Sound.Screech,
                        AttackStyle.Ambush => Sound.Rattle,
                        _ => kind.hisses ? Sound.Hiss : Sound.Growl
                    }, Middle);
                    break;
                case CreatureMood.Leap:
                    Play(kind.leap, false);
                    run.Audio.Play(kind.Flies ? Sound.Swing : IsSnake ? Sound.SnakeStrike : creature.VelocityY == 0f ? Sound.Bite : Sound.Jump, Middle);
                    break;
                case CreatureMood.Rest when before == CreatureMood.Leap && !kind.Flies:
                    break; // Lands first.
                default:
                    Play(Resting, true);
                    break;
            }
        }

        private void Play(CreatureDefinition.Clip next, bool loop)
        {
            clip = next.frames != null && next.frames.Length > 0 ? next : creature.Definition.idle;
            loops = loop;
            frame = 0f;
        }
    }
}
