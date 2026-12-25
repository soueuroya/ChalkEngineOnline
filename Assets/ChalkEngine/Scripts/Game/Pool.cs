using System.Collections.Generic;
using UnityEngine;

namespace ChalkEngine.Game
{
    /// <summary>Keeps scene objects that have done their job and hands them out again, instead of creating new ones all run long.</summary>
    public sealed class Pool<T> where T : Component
    {
        private readonly T prefab;
        private readonly Transform home;
        private readonly Stack<T> idle = new Stack<T>();
        private readonly List<T> live = new List<T>();

        /// <summary>Everything in use right now.</summary>
        public IReadOnlyList<T> Live => live;
        /// <summary>How many were ever made.</summary>
        public int Made { get; private set; }

        public Pool(T prefab, Transform parent)
        {
            this.prefab = prefab;
            home = new GameObject(prefab.name + " Pool").transform;
            home.SetParent(parent, false);
        }

        /// <summary>Whoever takes one has to set it up from scratch.</summary>
        public T Take(Vector3 position)
        {
            T item;
            if (idle.Count > 0)
            {
                item = idle.Pop();
                item.transform.SetPositionAndRotation(position, Quaternion.identity);
                item.gameObject.SetActive(true);
            }
            else
            {
                item = Object.Instantiate(prefab, position, Quaternion.identity, home);
                Made++;
            }
            live.Add(item);
            return item;
        }

        public void Give(T item)
        {
            if (!live.Remove(item)) return;
            item.gameObject.SetActive(false);
            idle.Push(item);
        }

        public void GiveAll()
        {
            while (live.Count > 0) Give(live[live.Count - 1]);
        }
    }
}
