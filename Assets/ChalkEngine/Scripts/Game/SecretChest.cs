using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    public sealed class SecretChest : Interactable
    {
        [SerializeField] private SpriteRenderer art;
        [SerializeField] private Sprite closed;
        [SerializeField] private Sprite open;

        private SecretState secret;
        private int index;

        public void Setup(RunController run, SecretState state, int chest)
        {
            Bind(run);
            secret = state;
            index = chest;
            Show();
        }

        public override bool IsAvailable => secret != null && secret.IsOpen && !secret.IsEmptied(index);
        public override CharacterMotion Motion => CharacterMotion.Gather;
        public override string Title => "chest";
        public override string Prompt(PlayerState player) => Key("E", "open", CanInteract(player));
        public override ActionResult CanInteract(PlayerState player) => Run.Session.CanOpenChest(player, secret, index);

        public override ActionResult Interact(PlayerState player) =>
            Run.Request(player, new RunCommand(CommandKind.OpenChest, RunSession.Address(secret.Id, index)));

        public void Show() => art.sprite = secret.IsEmptied(index) ? open : closed;
    }
}
