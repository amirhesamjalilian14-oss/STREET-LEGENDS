using System;
using System.Collections.Generic;
using UnityEngine;

namespace StreetLegends.Core
{
    /// <summary>
    /// Minimal, allocation friendly object pool used by traffic, police and particle effects.
    /// Objects are returned to the pool instead of being destroyed, which keeps the
    /// Android GC from stuttering during a chase.
    /// </summary>
    public sealed class ObjectPool<T> where T : Component
    {
        private readonly Func<T> _factory;
        private readonly Stack<T> _idle = new Stack<T>(32);
        private readonly HashSet<T> _active = new HashSet<T>();

        public int ActiveCount => _active.Count;
        public int TotalCreated { get; private set; }

        public ObjectPool(Func<T> factory, int prewarm = 0)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            for (int i = 0; i < prewarm; i++)
            {
                var item = _factory();
                item.gameObject.SetActive(false);
                _idle.Push(item);
                TotalCreated++;
            }
        }

        public T Get(Vector3 position, Quaternion rotation, Transform parent = null)
        {
            T item = _idle.Count > 0 ? _idle.Pop() : Create();
            if (parent != null) item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(position, rotation);
            item.gameObject.SetActive(true);
            _active.Add(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !_active.Remove(item)) return;
            item.gameObject.SetActive(false);
            _idle.Push(item);
        }

        public void ReleaseAll()
        {
            foreach (var item in _active) item.gameObject.SetActive(false);
            foreach (var item in _active) _idle.Push(item);
            _active.Clear();
        }

        /// <summary>Calls <paramref name="action"/> on every live object (no LINQ).</summary>
        public void ForEachActive(Action<T> action)
        {
            if (action == null) return;
            foreach (var item in _active) action(item);
        }

        private T Create()
        {
            var item = _factory();
            TotalCreated++;
            return item;
        }
    }
}
