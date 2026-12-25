using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Draws one animal: where it is, what it is up to, and what that sounds like.</summary>
    public sealed class CreatureView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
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

        private Vector2 Middle => (Vector2)transform.position + Vector2.up * creature.Definition.size.y * 0.5f;

        public void Setup(RunController controller, Creature shown)
        {
            run = controller;
            creature = shown;
            shownMood = CreatureMood.Calm;
            flash = 0f;
            name = creature.Definition.displayName;
            spriteRenderer.sortingOrder = creature.Definition.IsHostile ? hostileOrder : shyOrder;
            transform.position = Wanted;
            Play(creature.Definition.idle, true);
            frame = creature.Id * 3 % clip.frames.Length; // Neighbours should not nod in step.
            Update();
        }

        /// <summary>Something hit it.</summary>
        public void Flinch()
        {
            flash = CharacterView.FlashSeconds;
            run.World.Dust(Middle, 5);
            run.Audio.Play(Sound.Thump, Middle);
            if (creature.Definition.IsHostile && creature.Health <= 0) run.Audio.Play(Sound.Yelp, Middle);
        }

        /// <summary>Back to chalk dust.</summary>
        public void Leave()
        {
            if (spriteRenderer.enabled && creature.Y < 5f) run.World.Dust(Middle, 14);
            creature = null;
            run.World.Release(this);
        }

        private Vector3 Wanted => new Vector3(creature.X, creature.Y + groundHeight + Arc, 0f);

        /// <summary>A leap to another floor goes over its edge, not through it.</summary>
        private float Arc => creature.Mood != CreatureMood.Leap || creature.VelocityY == 0f ? 0f
            : Mathf.Sin(Mathf.Clamp01(creature.Age / creature.Definition.leapSeconds) * Mathf.PI) * 0.5f;

        private void Update()
        {
            if (creature == null) return;
            // The run moves in fixed steps; the drawing glides between them.
            transform.position = Vector3.Lerp(transform.position, Wanted, 1f - Mathf.Exp(-30f * Time.deltaTime));
            transform.localScale = new Vector3(creature.Facing, 1f, 1f);
            spriteRenderer.enabled = creature.X < run.Session.FrontierX;
            flash -= Time.deltaTime;
            spriteRenderer.color = flash > 0f ? CharacterView.Pain : Color.white;

            if (creature.Mood != shownMood) Change(creature.Mood);
            frame += Time.deltaTime * clip.framesPerSecond;
            if (frame >= clip.frames.Length)
            {
                if (loops) frame %= clip.frames.Length;
                else if (creature.Mood == CreatureMood.Rest) Play(creature.Definition.idle, true);
                else frame = clip.frames.Length - 1;
            }
            spriteRenderer.sprite = clip.frames[(int)frame];
        }

        private void Change(CreatureMood mood)
        {
            var before = shownMood;
            shownMood = mood;
            var kind = creature.Definition;
            switch (mood)
            {
                case CreatureMood.Stroll:
                    Play(kind.walk, true);
                    break;
                case CreatureMood.Flee:
                    Play(kind.run, true);
                    if (kind.Flies) run.Audio.Play(Sound.Flutter, Middle);
                    break;
                case CreatureMood.Chase:
                    Play(kind.run, true);
                    run.World.Warn(kind, Middle);
                    break;
                case CreatureMood.Crouch:
                    Play(kind.crouch, false);
                    run.World.Warn(kind, Middle);
                    run.Audio.Play(kind.hisses ? Sound.Hiss : Sound.Growl, Middle);
                    break;
                case CreatureMood.Leap:
                    Play(kind.leap, false);
                    run.Audio.Play(creature.VelocityY == 0f ? Sound.Bite : Sound.Jump, Middle);
                    break;
                case CreatureMood.Rest when before == CreatureMood.Leap:
                    break; // Lands first.
                default:
                    Play(kind.idle, true);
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
