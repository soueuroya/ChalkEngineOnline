using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ChalkEngine.Game
{
    /// <summary>An inventory slot that can be clicked. Not a Button: that would keep the focus and answer to the jump key.</summary>
    public sealed class SlotButton : MonoBehaviour, IPointerDownHandler
    {
        public event Action Pressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Pressed?.Invoke();
        }
    }
}
