using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A cart behind the engine, and the place on it where the crew works. Origin is its rear.</summary>
    public sealed class CartView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer art;
        [SerializeField] private Transform[] wheels;
        [SerializeField] private GameObject roof;
        [SerializeField] private CartStation station;

        public CartDefinition Cart { get; private set; }
        public CartStation Station => station;

        public void Setup(RunController run, CartDefinition cart)
        {
            Cart = cart;
            name = cart.displayName;
            art.sprite = cart.sprite;
            roof.SetActive(cart.hasRoof);
            station.transform.localPosition = new Vector3(cart.workplaceX, station.transform.localPosition.y, 0f);
            station.Setup(run, cart);
        }

        public void Roll(float angle)
        {
            foreach (var wheel in wheels) wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
