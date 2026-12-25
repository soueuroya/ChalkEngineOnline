using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Something the crew can use by standing near it and tapping (or, for repairs, holding) interact.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        private const float ArmsLength = 0.35f;
        private static readonly List<Interactable> Active = new List<Interactable>();

        [SerializeField, Min(0.1f)] private float reach = 0.9f;
        [Tooltip("Where the floating prompt sits, relative to this object.")]
        [SerializeField] private float promptHeight = 1.3f;

        protected RunController Run { get; private set; }

        public virtual void Bind(RunController run) => Run = run;

        protected virtual void OnEnable() => Active.Add(this);
        protected virtual void OnDisable() => Active.Remove(this);

        /// <summary>Whether this can currently be targeted at all.</summary>
        public virtual bool IsAvailable => Run != null;

        /// <summary>Seconds interact must be held. 0 acts on every tap.</summary>
        public virtual float HoldSeconds(PlayerState player) => 0f;

        /// <summary>Whether it is done again and again while the key is held.</summary>
        public virtual bool Repeats => true;

        /// <summary>The motion a crew member goes through. The interaction happens when its blow lands.</summary>
        public virtual CharacterMotion Motion => CharacterMotion.None;
        public virtual float MotionSpeed(PlayerState player) => 1f;

        protected virtual float Reach => reach;
        /// <summary>Below 1 it goes before other things that are just as close.</summary>
        protected virtual float Farness(PlayerState player) => 1f;

        /// <summary>Work that is done with a tool in front of the body. Within arm's length either way will do.</summary>
        protected virtual bool NeedsFacing => false;

        public virtual Vector3 PromptPosition => transform.position + Vector3.up * promptHeight;

        /// <summary>Small caption, e.g. "tree".</summary>
        public abstract string Title { get; }
        /// <summary>Keys and what they do. Empty when there is nothing to do here right now.</summary>
        public abstract string Prompt(PlayerState player);
        /// <summary>Cost or state, shown under the keys. May be empty.</summary>
        public virtual string Details(PlayerState player) => "";
        public abstract ActionResult CanInteract(PlayerState player);
        public abstract ActionResult Interact(PlayerState player);
        public virtual ActionResult InteractSecondary(PlayerState player) => ActionResult.Fail(null);

        /// <summary>The closest thing that has something to offer. Never moves or turns the player.</summary>
        public static Interactable FindNearest(RunController run, PlayerState player, Vector2 position, float facing)
        {
            Interactable best = null;
            float bestScore = float.PositiveInfinity;
            foreach (var candidate in Active)
            {
                if (candidate.Run != run || !candidate.IsAvailable) continue;
                float score = Vector2.Distance(position, candidate.transform.position) / candidate.Reach;
                if (score > 1f) continue;
                score *= candidate.Farness(player);
                if (score > bestScore) continue;
                float ahead = (candidate.transform.position.x - position.x) * facing;
                if (candidate.NeedsFacing && ahead < -ArmsLength) continue;
                if (candidate.Prompt(player).Length == 0) continue;
                bestScore = score;
                best = candidate;
            }
            return best;
        }

        /// <summary>One key prompt: hidden when there is nothing to offer, grey when it is refused for a reason.</summary>
        protected static string Key(string key, string action, ActionResult allowed)
        {
            string text = $"<b>{key}</b> <size=24>{action}</size>";
            if (allowed.Success) return text;
            return string.IsNullOrEmpty(allowed.Message) ? "" : $"<color=#FFFFFF60>{text}</color>";
        }

        /// <summary>Two prompts side by side, as the keys lie on the keyboard: Q always left, E always right.</summary>
        protected static string Keys(string q, string e) => q.Length > 0 && e.Length > 0 ? q + "   " + e : q + e;

        protected string EnergyNote(PlayerState player, ActionKind action)
        {
            int cost = Run.Session.EnergyCost(player, action);
            return cost == 0 ? "" : $"-{cost} energy";
        }
    }
}
