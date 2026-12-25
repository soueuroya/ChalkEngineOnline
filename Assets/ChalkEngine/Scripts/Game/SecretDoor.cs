using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Vines or a boulder in the way. One blow for those who know their trade, a few for anybody else.</summary>
    public sealed class SecretDoor : Interactable
    {
        [SerializeField] private SpriteRenderer art;

        private SecretState secret;
        private float jolt;

        public void Setup(RunController run, SecretState state)
        {
            Bind(run);
            secret = state;
            Show();
        }

        private SecretDefinition Kind => secret.Definition;

        public override bool IsAvailable => secret != null && !secret.IsOpen && transform.position.x < Run.Session.FrontierX;
        public override CharacterMotion Motion => Kind.doorAction == ActionKind.Mine ? CharacterMotion.Mine : CharacterMotion.Chop;
        public override float MotionSpeed(PlayerState player) => Run.Session.WorkSpeed(player, Kind.doorAction);
        public override string Title => Kind.doorName;
        public override string Prompt(PlayerState player) => Key("E", Kind.doorVerb, CanInteract(player));

        public override string Details(PlayerState player)
        {
            string cost = EnergyNote(player, Kind.doorAction);
            return cost.Length == 0 ? "" : $"{cost}   {Kind.doorHits - secret.Hits} to go";
        }

        public override ActionResult CanInteract(PlayerState player) => Run.Session.CanOpenDoor(player, secret);
        public override ActionResult Interact(PlayerState player) => Run.Request(player, new RunCommand(CommandKind.OpenDoor, secret.Id));

        /// <summary>Somebody hits it.</summary>
        public void Strike()
        {
            bool stone = Kind.doorAction == ActionKind.Mine;
            jolt = 1f;
            Run.World.Dust(transform.position, 8);
            Run.Audio.Play(stone ? Sound.Mine : Sound.Chop, transform.position);
        }

        /// <summary>The run says how much of it is left.</summary>
        public void Show()
        {
            bool gives = art.enabled && secret.IsOpen;
            art.enabled = !secret.IsOpen;
            int left = Kind.doorStages.Length;
            if (left > 0) art.sprite = Kind.doorStages[Mathf.Clamp(secret.Hits * left / Kind.doorHits, 0, left - 1)];
            if (!gives) return;
            // Vines come down along the whole ladder.
            for (float height = 2f; height < art.sprite.bounds.max.y; height += 0.8f)
                Run.World.Dust(transform.position + new Vector3(Mathf.Sin(height * 5f) * 0.5f, height - 0.75f, 0f), 5);
            for (int i = 0; i < 6; i++) Run.World.Dust(transform.position + new Vector3((i - 2.5f) * 0.35f, i % 2 * 0.8f - 0.4f, 0f), 7);
            Run.Audio.Play(Kind.doorAction == ActionKind.Mine ? Sound.RockCrumble : Sound.Rustle, transform.position);
        }

        private void Update()
        {
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 3.5f);
            art.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(jolt * 14f) * jolt * jolt * 2f);
        }
    }
}
