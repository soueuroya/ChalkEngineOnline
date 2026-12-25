using System.Collections.Generic;
using ChalkEngine.Core;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>A cart behind the engine, and the place on it where the crew works. Origin is its rear.</summary>
    public sealed class CartView : MonoBehaviour
    {
        /// <summary>A little in front of the cart.</summary>
        private const int GoodsOrder = 21;

        [SerializeField] private SpriteRenderer art;
        [SerializeField] private Transform[] wheels;
        [SerializeField] private GameObject roof;
        [SerializeField] private CartStation station;

        private readonly List<SpriteRenderer[]> goods = new List<SpriteRenderer[]>();
        private RunController run;

        public CartDefinition Cart { get; private set; }
        public CartStation Station => station;

        public void Setup(RunController controller, CartDefinition cart)
        {
            run = controller;
            Cart = cart;
            name = cart.displayName;
            art.sprite = cart.sprite;
            roof.SetActive(cart.hasRoof);
            station.transform.localPosition = new Vector3(cart.workplaceX, station.transform.localPosition.y, 0f);
            station.Setup(run, cart);
            foreach (var display in cart.displays) goods.Add(LayOut(display));
            ShowGoods();
        }

        public void Roll(float angle)
        {
            foreach (var wheel in wheels) wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private SpriteRenderer[] LayOut(GoodsDisplay display)
        {
            var pictures = new SpriteRenderer[display.spots.Length];
            for (int i = 0; i < pictures.Length; i++)
            {
                var picture = new GameObject(display.resource.displayName).AddComponent<SpriteRenderer>();
                picture.transform.SetParent(transform, false);
                picture.transform.localPosition = display.spots[i];
                picture.transform.localScale = Vector3.one * display.scale;
                picture.sprite = display.sprites[i % display.sprites.Length];
                picture.sharedMaterial = art.sharedMaterial;
                picture.sortingOrder = GoodsOrder;
                pictures[i] = picture;
            }
            return pictures;
        }

        private void Update() => ShowGoods();

        /// <summary>What lies in the cart can be seen in it.</summary>
        private void ShowGoods()
        {
            var stock = run.Session.StockOf(Cart);
            for (int i = 0; i < goods.Count; i++)
            {
                int amount = stock.Count(Cart.displays[i].resource);
                for (int k = 0; k < goods[i].Length; k++) goods[i][k].enabled = amount > k * Cart.displays[i].each;
            }
        }
    }
}
