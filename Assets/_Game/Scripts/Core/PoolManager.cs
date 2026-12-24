using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace CartoonSurvivor
{
    public class PoolManager : MonoBehaviour
    {
        public static PoolManager Instance { get; private set; }

        private readonly Dictionary<string, ObjectPool<Component>> _pools = new Dictionary<string, ObjectPool<Component>>();
        private readonly Dictionary<string, Func<Component>> _factories = new Dictionary<string, Func<Component>>();
        private readonly HashSet<int> _pooledIds = new HashSet<int>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public T Get<T>(string key, Func<T> createFunc) where T : Component
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Pool key cannot be null or empty.", nameof(key));
            }

            if (createFunc != null)
            {
                _factories[key] = () => createFunc();
            }

            if (!_pools.TryGetValue(key, out ObjectPool<Component> pool))
            {
                pool = new ObjectPool<Component>(
                    createFunc: () => _factories[key](),
                    actionOnGet: item =>
                    {
                        if (item != null)
                        {
                            _pooledIds.Remove(item.GetInstanceID());
                            item.gameObject.SetActive(true);
                        }
                    },
                    actionOnRelease: item =>
                    {
                        if (item != null)
                        {
                            item.gameObject.SetActive(false);
                            if (this != null)
                            {
                                item.transform.SetParent(transform, false);
                            }
                        }
                    },
                    actionOnDestroy: item =>
                    {
                        if (item != null)
                        {
                            _pooledIds.Remove(item.GetInstanceID());
                            Destroy(item.gameObject);
                        }
                    },
                    collectionCheck: false,
                    defaultCapacity: 16,
                    maxSize: 256);

                _pools[key] = pool;
            }

            // Skip any externally destroyed object left in the pool
            Component obj = pool.Get();
            int guard = 0;
            while (obj == null && guard < 16)
            {
                obj = _factories[key]();
                guard++;
            }

            if (obj != null)
            {
                _pooledIds.Remove(obj.GetInstanceID());
                obj.gameObject.SetActive(true);
            }

            return obj as T;
        }

        public void Release<T>(string key, T item) where T : Component
        {
            if (item == null) return;

            int id = item.GetInstanceID();
            if (!_pooledIds.Add(id)) return;

            if (!string.IsNullOrEmpty(key) && _pools.TryGetValue(key, out ObjectPool<Component> pool))
            {
                pool.Release(item);
            }
            else
            {
                _pooledIds.Remove(id);
                Destroy(item.gameObject);
            }
        }

        public void ClearAll()
        {
            foreach (var kv in _pools)
            {
                kv.Value.Clear();
            }

            _pools.Clear();
            _factories.Clear();
            _pooledIds.Clear();

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }
        }
    }
}
