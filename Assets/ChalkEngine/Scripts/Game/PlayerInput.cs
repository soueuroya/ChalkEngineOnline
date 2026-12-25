using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ChalkEngine.Game
{
    /// <summary>What the player wants this frame. Swappable for tests, NPC crew and remote players.</summary>
    public interface IPlayerInput
    {
        float Move { get; }
        /// <summary>Up (1) or down (-1) a ladder, for as long as it is held.</summary>
        float Climb { get; }
        bool JumpPressed { get; }
        /// <summary>Letting go early makes for a low jump.</summary>
        bool JumpHeld { get; }
        bool DownPressed { get; }
        bool InteractPressed { get; }
        bool InteractHeld { get; }
        bool SecondaryPressed { get; }
        bool SecondaryHeld { get; }
        bool EatPressed { get; }
        bool EatHeld { get; }
        bool DropPressed { get; }
        bool AttackPressed { get; }
        bool AttackHeld { get; }
        /// <summary>The spot in the world the cursor is on, or null for whoever has none. A bow then finds its own mark.</summary>
        Vector2? Cursor { get; }
        /// <summary>Take over the next crew member, when travelling with hired hands.</summary>
        bool SwitchPressed { get; }
        /// <summary>Slot chosen directly this frame, or -1.</summary>
        int SlotPressed { get; }
        int SlotScroll { get; }
    }

    /// <summary>Hands off, for as long as a menu is open.</summary>
    public sealed class NoInput : IPlayerInput
    {
        public static readonly NoInput Instance = new NoInput();
        public float Move => 0f;
        public float Climb => 0f;
        public bool JumpPressed => false;
        public bool JumpHeld => false;
        public bool DownPressed => false;
        public bool InteractPressed => false;
        public bool InteractHeld => false;
        public bool SecondaryPressed => false;
        public bool SecondaryHeld => false;
        public bool EatPressed => false;
        public bool EatHeld => false;
        public bool DropPressed => false;
        public bool AttackPressed => false;
        public bool AttackHeld => false;
        public Vector2? Cursor => null;
        public bool SwitchPressed => false;
        public int SlotPressed => -1;
        public int SlotScroll => 0;
    }

    public sealed class DevicePlayerInput : IPlayerInput, IDisposable
    {
        private readonly InputActionMap map = new InputActionMap("Player");
        private readonly InputAction move, jump, down, interact, secondary, eat, drop, attack, next, previous, scroll, climb, change;
        private readonly InputAction[] slots = new InputAction[6];
        private readonly Camera view;
        /// <summary>Whoever attacks with a gamepad is not looking at the mouse.</summary>
        private bool onPad;

        public DevicePlayerInput(Camera view)
        {
            this.view = view;
            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            move.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick/x");
            climb = map.AddAction("Climb", InputActionType.Value);
            climb.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/s").With("Positive", "<Keyboard>/w");
            climb.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/downArrow").With("Positive", "<Keyboard>/upArrow");
            climb.AddBinding("<Gamepad>/leftStick/y");
            change = Button("Switch", "<Keyboard>/tab", "<Gamepad>/select");
            jump = Button("Jump", "<Keyboard>/w", "<Keyboard>/space", "<Keyboard>/upArrow", "<Gamepad>/buttonSouth");
            down = Button("Down", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
            interact = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonWest");
            secondary = Button("Secondary", "<Keyboard>/q", "<Gamepad>/buttonNorth");
            eat = Button("Eat", "<Keyboard>/f", "<Gamepad>/buttonEast");
            drop = Button("Drop", "<Keyboard>/g", "<Gamepad>/dpad/up");
            attack = Button("Attack", "<Mouse>/leftButton", "<Keyboard>/r", "<Gamepad>/rightTrigger");
            next = Button("Next Slot", "<Gamepad>/rightShoulder");
            previous = Button("Previous Slot", "<Gamepad>/leftShoulder");
            scroll = map.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
            for (int i = 0; i < slots.Length; i++) slots[i] = Button("Slot " + (i + 1), "<Keyboard>/" + (i + 1));
            map.Enable();
        }

        public float Move => move.ReadValue<float>();
        public float Climb => climb.ReadValue<float>();
        public bool SwitchPressed => change.WasPressedThisFrame();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool JumpHeld => jump.IsPressed();
        public bool DownPressed => down.WasPressedThisFrame();
        public bool InteractPressed => interact.WasPressedThisFrame();
        public bool InteractHeld => interact.IsPressed();
        public bool SecondaryPressed => secondary.WasPressedThisFrame();
        public bool SecondaryHeld => secondary.IsPressed();
        public bool EatPressed => eat.WasPressedThisFrame();
        public bool EatHeld => eat.IsPressed();
        public bool DropPressed => drop.WasPressedThisFrame();
        /// <summary>A click on the inventory or a button is not a blow.</summary>
        public bool AttackPressed
        {
            get
            {
                if (!attack.WasPressedThisFrame()) return false;
                var device = attack.activeControl?.device;
                onPad = device is Gamepad;
                return !(device is Mouse && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            }
        }
        public bool AttackHeld => attack.IsPressed();

        public Vector2? Cursor
        {
            get
            {
                var mouse = Mouse.current;
                if (mouse == null || view == null || onPad) return null;
                return view.ScreenToWorldPoint(mouse.position.ReadValue());
            }
        }

        public int SlotPressed
        {
            get
            {
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i].WasPressedThisFrame()) return i;
                return -1;
            }
        }

        public int SlotScroll
        {
            get
            {
                if (next.WasPressedThisFrame()) return 1;
                if (previous.WasPressedThisFrame()) return -1;
                float value = scroll.ReadValue<float>();
                return value > 0.01f ? -1 : value < -0.01f ? 1 : 0;
            }
        }

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }

        private InputAction Button(string name, params string[] bindings)
        {
            var action = map.AddAction(name, InputActionType.Button);
            foreach (string binding in bindings) action.AddBinding(binding);
            return action;
        }
    }
}
