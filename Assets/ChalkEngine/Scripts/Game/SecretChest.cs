using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A chest, or the treasure of the place, which lies in the open.</summary>
    public sealed class SecretChest : Interactable
    {
        [SerializeField] private SpriteRenderer art;
        [SerializeField] private Sprite closed;
        [SerializeField] private Sprite open;

        private SecretState secret;
        private int index;
        private float restHeight;

        private bool IsRelic => secret.Definition.chests[index].relic;

        public void Setup(RunController run, SecretState state, int chest)
        {
            Bind(run);
            secret = state;
            index = chest;
            restHeight = art.transform.localPosition.y;
            Show();
        }

        public override bool IsAvailable => secret != null && secret.IsOpen && !secret.IsEmptied(index);
        public override CharacterMotion Motion => CharacterMotion.Gather;
        public override string Title => IsRelic ? secret.Definition.relicName : "chest";
        public override string Prompt(PlayerState player) => Key("E", IsRelic ? "take" : "open", CanInteract(player));
        public override ActionResult CanInteract(PlayerState player) => Run.Session.CanOpenChest(player, secret, index);

        public override ActionResult Interact(PlayerState player) =>
            Run.Request(player, new RunCommand(CommandKind.OpenChest, RunSession.Address(secret.Id, index)));

        public void Show()
        {
            bool emptied = secret.IsEmptied(index);
            art.sprite = IsRelic ? emptied ? null : secret.Definition.relicArt : emptied ? open : closed;
        }

        private void Update()
        {
            if (!IsRelic) return;
            float height = restHeight + 0.12f + Mathf.Sin(Time.time * 2f) * 0.07f;
            art.transform.localPosition = new Vector3(art.transform.localPosition.x, height, 0f);
        }
    }
}
