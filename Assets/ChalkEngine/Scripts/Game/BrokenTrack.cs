using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    public sealed class BrokenTrack : Interactable
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private SpriteRenderer warning;

        private TrackBreak state;
        private float warningHeight;

        public TrackBreak State => state;

        public void Setup(RunController run, TrackBreak trackBreak)
        {
            Bind(run);
            state = trackBreak;
        }

        private void Awake() => warningHeight = warning.transform.localPosition.y;

        public override bool IsAvailable =>
            state != null && !state.IsRepaired && transform.position.x < Run.Session.FrontierX;

        public override CharacterMotion Motion => CharacterMotion.Hammer;
        protected override bool NeedsFacing => true;
        public override float MotionSpeed(PlayerState player) => Run.Session.WorkSpeed(player, ActionKind.RepairTrack);

        public override float HoldSeconds(PlayerState player) =>
            Run.Session.Balance.repairSeconds / Run.Session.WorkSpeed(player, ActionKind.RepairTrack);

        public override string Title => "broken track";
        public override string Prompt(PlayerState player) => Key("E", "hold to fix", CanInteract(player));
        public override string Details(PlayerState player) =>
            $"{RunSession.Describe(Run.Session.TrackRepairPrice(player, state))}  {EnergyNote(player, ActionKind.RepairTrack)}".TrimEnd();

        public override ActionResult CanInteract(PlayerState player) => Run.Session.CanRepairTrack(player, state);
        public override ActionResult Interact(PlayerState player) =>
            Run.Request(player, new RunCommand(CommandKind.RepairTrack, state.Id));

        private void Update()
        {
            bool visible = IsAvailable;
            spriteRenderer.enabled = visible;
            bool targeted = Run.LocalPlayer != null && Run.LocalPlayer.Target == this;
            warning.enabled = visible && !targeted;
            warning.transform.localPosition = new Vector3(0f, warningHeight + Mathf.Abs(Mathf.Sin(Time.time * 3f)) * 0.12f, 0f);
        }
    }
}
