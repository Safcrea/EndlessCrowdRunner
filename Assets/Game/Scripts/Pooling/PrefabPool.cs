using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EndlessCrowd
{
    /// <summary>
    /// Reuses instances of one prefab. Every instance is created while the scene loads (prewarm), then
    /// handed out and taken back by toggling it active, so gameplay never instantiates or destroys objects.
    /// If a pool runs dry it grows by one and warns in development builds: raise its prewarm count.
    /// </summary>
    [Serializable]
    public sealed class PrefabPool<T> where T : Component
    {
        [SerializeField] T prefab;
        [SerializeField, Min(0)] int prewarm = 8;

        Stack<T> free;
        Transform root;
        Action<T> created;

        public T Prefab => prefab;
        public int Created { get; private set; }

        /// <param name="parent">Inactive instances wait under this transform.</param>
        /// <param name="onCreated">Runs once per new instance (registration, wiring).</param>
        public void Prewarm(Transform parent, Action<T> onCreated)
        {
            root = parent;
            created = onCreated;
            free = new Stack<T>(Mathf.Max(prewarm, 4) * 2);
            for (int i = 0; i < prewarm; i++) free.Push(Create());
        }

        public T Get()
        {
            T item = free.Count > 0 ? free.Pop() : Grow();
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            item.gameObject.SetActive(false);
            free.Push(item);
        }

        T Grow()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.LogWarning($"[EndlessCrowd] Pool '{prefab.name}' ran dry after {Created} instances; raise its prewarm count.", root);
#endif
            return Create();
        }

        T Create()
        {
            T item = Object.Instantiate(prefab, root);
            item.gameObject.SetActive(false);
            Created++;
            created?.Invoke(item);
            return item;
        }
    }
}
