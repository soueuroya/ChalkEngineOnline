using ChalkEngine.Game;
using UnityEngine;

namespace ChalkEngine.Tests
{
    /// <summary>Plays whatever the test tells it to.</summary>
    internal sealed class BotInput : IPlayerInput
    {
        public float Move { get; set; }
        public float Climb { get; set; }
        public bool InteractHeld { get; set; }
        public bool SecondaryHeld { get; set; }
        public bool EatHeld { get; set; }
        public bool AttackHeld { get; set; }
        public Vector2? Cursor { get; set; }
        public bool Jump, Interact, Secondary, Eat, Down, Drop, Attack, Switch;
        /// <summary>Holds the key unless a test wants a short tap.</summary>
        public bool JumpHeld { get; set; } = true;
        public bool JumpPressed => Take(ref Jump);
        public bool SwitchPressed => Take(ref Switch);
        public bool DownPressed => Take(ref Down);
        // Read more than once per frame by the agent, so this one is cleared by the test instead.
        public bool InteractPressed => Interact;
        public bool SecondaryPressed => Take(ref Secondary);
        public bool EatPressed => Take(ref Eat);
        public bool DropPressed => Take(ref Drop);
        public bool AttackPressed => Take(ref Attack);
        public int SlotPressed { get; set; } = -1;
        public int SlotScroll => 0;

        private static bool Take(ref bool flag)
        {
            bool value = flag;
            flag = false;
            return value;
        }
    }
}
