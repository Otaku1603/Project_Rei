using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThatGameJam.Core
{
    /// <summary>
    /// 挂在池对象上的生命周期接口。
    /// OnSpawned 在对象重新激活后调用，OnDespawned 在对象回收前调用。
    /// </summary>
    public interface IPoolable
    {
        void OnSpawned();
        void OnDespawned();
    }

    /// <summary>
    /// 运行时添加到每个池对象根节点上的内部标记。
    /// 不需要手动添加到 Prefab，SimplePool 会在首次创建实例时自动添加。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SimplePoolItem : MonoBehaviour
    {
        private SimplePool _owner;
        private int _prefabId;
        private Transform _poolRoot;
        private IPoolable[] _poolables = Array.Empty<IPoolable>();
        private Vector3 _defaultLocalScale;
        private bool _spawned;

        internal SimplePool Owner => _owner;
        internal int PrefabId => _prefabId;
        internal bool IsSpawned => _spawned;

        internal void Initialize(SimplePool owner, int prefabId, Transform poolRoot)
        {
            _owner = owner;
            _prefabId = prefabId;
            _poolRoot = poolRoot;
            _spawned = false;
            _defaultLocalScale = transform.localScale;

            MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
            int poolableCount = 0;

            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IPoolable)
                {
                    poolableCount++;
                }
            }

            if (poolableCount == 0)
            {
                _poolables = Array.Empty<IPoolable>();
                return;
            }

            _poolables = new IPoolable[poolableCount];
            int poolableIndex = 0;

            for (int i = 0; i < behaviours.Length; i++)
            {
                IPoolable poolable = behaviours[i] as IPoolable;
                if (poolable != null)
                {
                    _poolables[poolableIndex++] = poolable;
                }
            }
        }

        internal void Spawn(Transform parent, Vector3 position, Quaternion rotation)
        {
            if (_spawned)
            {
                return;
            }

            _spawned = true;
            transform.SetParent(parent, false);
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = _defaultLocalScale;
            gameObject.SetActive(true);

            for (int i = 0; i < _poolables.Length; i++)
            {
                _poolables[i].OnSpawned();
            }
        }

        internal void Despawn()
        {
            if (!_spawned)
            {
                return;
            }

            _spawned = false;

            for (int i = 0; i < _poolables.Length; i++)
            {
                _poolables[i].OnDespawned();
            }

            gameObject.SetActive(false);
            transform.SetParent(_poolRoot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = _defaultLocalScale;
            _owner.Return(this);
        }
    }

    /// <summary>
    /// 轻量 GameObject 对象池。
    /// 所有 UnityEngine.Object 操作都应在 Unity 主线程调用。
    /// </summary>
    public sealed class SimplePool
    {
        private readonly Transform _poolRoot;
        private readonly Dictionary<int, PrefabPool> _pools =
            new Dictionary<int, PrefabPool>();

        public SimplePool(Transform poolRoot = null)
        {
            _poolRoot = poolRoot;
        }

        /// <summary>
        /// 预热一个 Prefab。count 表示该 Prefab 的目标容量，不是额外创建数量。
        /// </summary>
        public void Prewarm(GameObject prefab, int count)
        {
            ValidatePrefab(prefab);
            if (count <= 0)
            {
                return;
            }

            PrefabPool pool = GetOrCreatePool(prefab);
            while (pool.All.Count < count)
            {
                SimplePoolItem item = CreateItem(pool);
                pool.Available.Push(item);
            }
        }

        /// <summary>
        /// 使用世界坐标和世界旋转生成一个对象。池为空时自动扩容。
        /// </summary>
        public GameObject Spawn(
            GameObject prefab,
            Vector3 position,
            Quaternion rotation,
            Transform parent = null)
        {
            ValidatePrefab(prefab);

            PrefabPool pool = GetOrCreatePool(prefab);
            SimplePoolItem item = PopAvailable(pool);
            if (item == null)
            {
                item = CreateItem(pool);
            }

            item.Spawn(parent, position, rotation);
            return item.gameObject;
        }

        /// <summary>
        /// 在指定父节点的世界位置和旋转处生成一个对象。
        /// </summary>
        public GameObject Spawn(GameObject prefab, Transform parent = null)
        {
            if (parent == null)
            {
                return Spawn(prefab, Vector3.zero, Quaternion.identity);
            }

            return Spawn(prefab, parent.position, parent.rotation, parent);
        }

        /// <summary>
        /// 回收 Spawn 返回的根 GameObject。重复回收会被安全忽略。
        /// </summary>
        public void Despawn(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            SimplePoolItem item = instance.GetComponent<SimplePoolItem>();
            if (item == null)
            {
                throw new ArgumentException(
                    "The GameObject was not created by this SimplePool.",
                    nameof(instance));
            }

            if (item.Owner != this)
            {
                throw new ArgumentException(
                    "The GameObject belongs to another SimplePool.",
                    nameof(instance));
            }

            item.Despawn();
        }

        /// <summary>
        /// 回收当前池中所有仍处于激活状态的对象。
        /// </summary>
        public void DespawnAll()
        {
            foreach (PrefabPool pool in _pools.Values)
            {
                for (int i = 0; i < pool.All.Count; i++)
                {
                    SimplePoolItem item = pool.All[i];
                    if (item != null && item.IsSpawned)
                    {
                        item.Despawn();
                    }
                }
            }
        }

        internal void Return(SimplePoolItem item)
        {
            PrefabPool pool;
            if (_pools.TryGetValue(item.PrefabId, out pool))
            {
                pool.Available.Push(item);
            }
        }

        private SimplePoolItem PopAvailable(PrefabPool pool)
        {
            while (pool.Available.Count > 0)
            {
                SimplePoolItem item = pool.Available.Pop();
                if (item != null)
                {
                    return item;
                }
            }

            return null;
        }

        private SimplePoolItem CreateItem(PrefabPool pool)
        {
            GameObject instance = Instantiate(pool.Prefab);
            instance.transform.SetParent(_poolRoot, false);
            instance.SetActive(false);

            SimplePoolItem item = instance.GetComponent<SimplePoolItem>();
            if (item == null)
            {
                item = instance.AddComponent<SimplePoolItem>();
            }

            item.Initialize(this, pool.PrefabId, _poolRoot);
            pool.All.Add(item);
            return item;
        }

        private PrefabPool GetOrCreatePool(GameObject prefab)
        {
            int prefabId = prefab.GetInstanceID();
            PrefabPool pool;

            if (_pools.TryGetValue(prefabId, out pool))
            {
                return pool;
            }

            pool = new PrefabPool(prefab, prefabId);
            _pools.Add(prefabId, pool);
            return pool;
        }

        private static void ValidatePrefab(GameObject prefab)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }
        }

        private sealed class PrefabPool
        {
            public readonly GameObject Prefab;
            public readonly int PrefabId;
            public readonly Stack<SimplePoolItem> Available =
                new Stack<SimplePoolItem>();
            public readonly List<SimplePoolItem> All =
                new List<SimplePoolItem>();

            public PrefabPool(GameObject prefab, int prefabId)
            {
                Prefab = prefab;
                PrefabId = prefabId;
            }
        }

        private static GameObject Instantiate(GameObject prefab)
        {
            return UnityEngine.Object.Instantiate(prefab);
        }
    }
}
