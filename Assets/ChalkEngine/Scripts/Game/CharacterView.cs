using System;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Plays a crew member's drawn frames: locomotion continuously, work motions on request.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CharacterView : MonoBehaviour
    {
        private const float LandingSpeed = -4f;
        public const float FlashSeconds = 0.25f;
        public static readonly Color Pain = new Color(1f, 0.45f, 0.4f);

        [SerializeField] private SpriteRenderer spriteRenderer;
        [Tooltip("Run speed at which the run cycle plays at its authored rate.")]
        [SerializeField] private float referenceRunSpeed = 5.15f;

        private CharacterAnimations animations;
        private CharacterAnimations.Clip clip;
        private float frame;
        private float rate = 1f;
        private Action onHit;
        private bool hitDone;
        private bool wasGrounded = true;
        private float lastVerticalSpeed;
        private float flash;
        private bool wasSkidding;
        private float nextMark;
        private const float MarkSeconds = 0.05f;
        [Tooltip("Speed on a ladder at which the climb plays at its authored rate.")]
        [SerializeField] private float referenceClimbSpeed = 3.4f;

        /// <summary>A foot comes down while running.</summary>
        public event Action Stepped;
        /// <summary>Back on the ground after a real fall.</summary>
        public event Action Landed;

        /// <summary>The feet slide: true as it starts, then false again and again until it ends.</summary>
        public event Action<bool> Skidded;

        /// <summary>A work motion begins, at the given speed.</summary>
        public event Action<CharacterMotion, float> Acted;

        /// <summary>A work motion is playing.</summary>
        public bool IsActing { get; private set; }
        /// <summary>The blow has landed, so the rest is follow-through that may be cut short.</summary>
        public bool IsFollowingThrough => IsActing && hitDone;
        public CharacterMotion Motion => clip?.motion ?? CharacterMotion.None;

        public void SetClass(CharacterClassDefinition characterClass)
        {
            animations = characterClass.animations;
            Cancel();
            Play(CharacterMotion.Idle);
        }

        public void Act(CharacterMotion motion, float speed, Action landed)
        {
            Play(motion, true);
            IsActing = true;
            hitDone = false;
            onHit = landed;
            rate = speed;
            Acted?.Invoke(motion, speed);
        }

        /// <summary>Turns red for a moment: that hurt.</summary>
        public void Flash() => flash = FlashSeconds;

        public void Cancel()
        {
            IsActing = false;
            onHit = null;
        }

        public void Tick(float speed, float verticalSpeed, bool grounded, float facing, bool climbing = false, bool skidding = false)
        {
            transform.localScale = new Vector3(facing, 1f, 1f);
            flash -= Time.deltaTime;
            spriteRenderer.color = flash > 0f ? Pain : Color.white;
            if (climbing) ClimbOn(Mathf.Abs(verticalSpeed));
            else if (!IsActing && skidding && grounded) Skid();
            else if (!IsActing) Move(Mathf.Abs(speed), verticalSpeed, grounded);
            wasSkidding = skidding && grounded;
            grounded |= climbing;
            if (climbing) verticalSpeed = 0f;
            if (grounded && !wasGrounded && lastVerticalSpeed < LandingSpeed) Landed?.Invoke();
            wasGrounded = grounded;
            lastVerticalSpeed = verticalSpeed;

            int half = clip.frames.Length / 2;
            int before = (int)frame / Mathf.Max(1, half);
            frame += Time.deltaTime * clip.framesPerSecond * rate;
            // The run is drawn as two mirrored steps, each starting with a foot on the ground.
            if ((clip.motion == CharacterMotion.Run || clip.motion == CharacterMotion.Climb) && (int)frame / half != before) Stepped?.Invoke();
            if (IsActing && !hitDone && frame >= clip.hitFrame)
            {
                hitDone = true;
                var landed = onHit;
                onHit = null;
                landed?.Invoke();
            }
            int count = clip.frames.Length;
            if (frame >= count)
            {
                if (clip.loop) frame %= count;
                else
                {
                    frame = count - 1;
                    IsActing = false;
                }
            }
            spriteRenderer.sprite = clip.frames[(int)frame];
        }

        private void ClimbOn(float speed)
        {
            if (IsActing) Cancel();
            Play(CharacterMotion.Climb);
            rate = speed / referenceClimbSpeed;
        }

        private void Skid()
        {
            rate = 1f;
            Play(CharacterMotion.Skid);
            if (wasSkidding && Time.time < nextMark) return;
            nextMark = Time.time + MarkSeconds;
            Skidded?.Invoke(!wasSkidding);
        }

        private void Move(float speed, float verticalSpeed, bool grounded)
        {
            rate = 1f;
            if (!grounded) Play(verticalSpeed > 0.5f ? CharacterMotion.Jump : CharacterMotion.Fall);
            else if (speed > 0.1f)
            {
                Play(CharacterMotion.Run);
                rate = Mathf.Max(0.35f, speed / referenceRunSpeed);
            }
            else if (!wasGrounded && lastVerticalSpeed < LandingSpeed) Play(CharacterMotion.Land, true);
            else if (Motion != CharacterMotion.Land || frame >= clip.frames.Length - 1) Play(CharacterMotion.Idle);
        }

        private void Play(CharacterMotion motion, bool restart = false)
        {
            if (Motion == motion && !restart) return;
            clip = animations.Find(motion) ?? animations.Find(CharacterMotion.Idle);
            frame = 0f;
        }
    }
}
