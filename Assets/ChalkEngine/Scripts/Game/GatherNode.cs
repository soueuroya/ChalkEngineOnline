using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Tree, bush or rock. Each tap knocks one resource out; the empty node falls and turns to dust.</summary>
    public sealed class GatherNode : Interactable
    {
        private const float RevealSeconds = 0.5f;
        private const float BrushDistance = 0.75f;
        private const float RustleFramesPerSecond = 20f;
        private const float CollapseSeconds = 0.55f;
        private const int DrawnOrder = 10;

        [SerializeField] private Transform art;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private NodeState state;
        private GatherNodeDefinition definition;
        private float reveal;
        private float clock;
        private float rustle = -1f;
        private float jolt;
        private float joltSide = 1f;
        private float collapse = -1f;
        private bool wasNear;

        public NodeState State => state;

        public void Setup(RunController run, NodeState node)
        {
            Bind(run);
            state = node;
            definition = node.Definition;
            name = definition.displayName;
            clock = Random.Range(0f, 10f);
            reveal = jolt = 0f;
            rustle = collapse = -1f;
            joltSide = 1f;
            wasNear = false;
            art.localRotation = Quaternion.identity;
            spriteRenderer.sortingOrder = DrawnOrder;
            spriteRenderer.color = Color.clear;
            ShowFrame();
        }

        /// <summary>Back in the pool, so nobody may work on it any more.</summary>
        public void Retire() => state = null;

        public override bool IsAvailable =>
            state != null && !state.IsDepleted && reveal >= 1f && !Run.Session.IsBehindEngine(transform.position.x);
        public override string Title => definition.displayName.ToLowerInvariant();
        public override string Prompt(PlayerState player) => Key("E", definition.verb, CanInteract(player));
        public override string Details(PlayerState player) => state.Taken > 0 ? "" : EnergyNote(player, definition.action);
        public override Vector3 PromptPosition => new Vector3(transform.position.x, definition.promptHeight, 0f);
        protected override float Reach => definition.reach;
        protected override bool NeedsFacing => true;
        public override float MotionSpeed(PlayerState player) => Run.Session.WorkSpeed(player, definition.action);

        public override CharacterMotion Motion => definition.action switch
        {
            ActionKind.Chop => CharacterMotion.Chop,
            ActionKind.Mine => CharacterMotion.Mine,
            _ => CharacterMotion.Gather
        };

        public override ActionResult CanInteract(PlayerState player) => Run.Session.CanGather(player, state);

        public override ActionResult Interact(PlayerState player)
        {
            return Run.Request(player, new RunCommand(CommandKind.Gather, state.Id));
        }

        /// <summary>A blow from somebody standing at x: the node shakes, crumbs fly and it is heard.</summary>
        public void Strike(float x)
        {
            jolt = 1f;
            joltSide = x < transform.position.x ? -1f : 1f;
            rustle = 0f;
            Run.World.Dust(transform.position + new Vector3(joltSide * 0.35f, 0.25f, 0f), 7);
            Run.Audio.Play(definition.action switch
            {
                ActionKind.Chop => Sound.Chop,
                ActionKind.Mine => Sound.Mine,
                _ => Sound.Rustle
            }, transform.position);
        }

        private void StartCollapse()
        {
            if (definition.action == ActionKind.Chop) Run.Audio.Play(Sound.TreeFall, transform.position, 0.15f);
            if (definition.action == ActionKind.Mine) Run.Audio.Play(Sound.RockCrumble, transform.position, 0.05f);
            collapse = 0f;
            spriteRenderer.sortingOrder = -1; // Falls behind the rail instead of wiping it out.
        }

        private void Update()
        {
            if (state == null) return;
            float delta = Time.deltaTime;
            if (reveal < 1f && transform.position.x < Run.Session.FrontierX)
            {
                reveal = Mathf.Min(1f, reveal + delta / RevealSeconds);
                spriteRenderer.color = new Color(1f, 1f, 1f, reveal);
            }
            if (state.IsDepleted && collapse < 0f) StartCollapse();
            clock += delta;
            FeelPassersBy();
            if (rustle >= 0f) rustle += delta * RustleFramesPerSecond;

            jolt = Mathf.MoveTowards(jolt, 0f, delta * 3.5f);
            float angle = -joltSide * Mathf.Sin(jolt * 14f) * jolt * jolt * 2.5f;
            if (collapse >= 0f) angle = Collapse(delta);
            art.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (state == null) return;
            if (collapse < 0f || definition.action != ActionKind.Forage) ShowFrame();
        }

        /// <summary>Trees topple away from the blow; everything ends as chalk dust.</summary>
        private float Collapse(float delta)
        {
            bool topples = definition.action == ActionKind.Chop;
            collapse += delta / (topples ? CollapseSeconds : CollapseSeconds * 0.4f);
            spriteRenderer.color = new Color(1f, 1f, 1f, 1f - Mathf.InverseLerp(0.7f, 1f, collapse));
            float angle = topples ? joltSide * 84f * collapse * collapse : 0f;
            if (collapse < 1f) return angle;
            for (int i = 0; i < 4; i++)
                Run.World.Dust(topples
                    ? transform.position + new Vector3(-joltSide * (0.4f + i), -0.4f, 0f)
                    : transform.position + new Vector3((i - 1.5f) * 0.4f, -0.3f, 0f), 5);
            Run.World.Release(this);
            return angle;
        }

        private void FeelPassersBy()
        {
            bool near = false;
            foreach (var member in Run.Crew)
                near |= member.IsWalking && !member.State.IsErased
                    && Mathf.Abs(member.Position.x - transform.position.x) < BrushDistance
                    && member.Position.y < transform.position.y + 1f;
            if (near && rustle < 0f)
            {
                rustle = 0f;
                if (!wasNear && definition.action == ActionKind.Forage)
                    Run.Audio.Play(Sound.Rustle, transform.position, 0f, 0.5f);
            }
            wasNear = near;
        }

        private void ShowFrame()
        {
            var stages = definition.stages;
            var stage = stages[Mathf.Min(state.Taken, stages.Length - 1)];
            if (rustle >= 0f && stage.rustle.Length > 0 && rustle < stage.rustle.Length)
            {
                spriteRenderer.sprite = stage.rustle[(int)rustle];
                return;
            }
            rustle = -1f;
            spriteRenderer.sprite = stage.idle[(int)(clock * definition.framesPerSecond) % stage.idle.Length];
        }
    }
}
