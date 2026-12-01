using System;
using System.Collections.Generic;

namespace ThatGameJam.Core
{
    /// <summary>
    /// ECS 实体句柄。Id 负责定位，Version 防止旧句柄误操作被复用的 Id。
    /// </summary>
    public readonly struct Entity : IEquatable<Entity>
    {
        public static readonly Entity Null = new Entity(-1, 0);

        public readonly int Id;
        public readonly int Version;

        public int ID => Id;

        public Entity(int id, int version)
        {
            Id = id;
            Version = version;
        }

        public bool Equals(Entity other)
        {
            return Id == other.Id && Version == other.Version;
        }

        public override bool Equals(object obj)
        {
            return obj is Entity other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Id * 397) ^ Version;
            }
        }

        public static bool operator ==(Entity left, Entity right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(Entity left, Entity right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// 所有组件池的非泛型内部接口，供 World 在销毁实体时统一移除组件。
    /// </summary>
    internal interface IComponentPool
    {
        void RemoveEntity(int entityId);
    }

    /// <summary>
    /// 单一组件类型的 Sparse Set 存储。
    /// sparse[entityId] 保存 denseIndex + 1，0 表示没有该组件。
    /// ComponentPool 是存储基础设施本身；实际游戏数据类型由调用方传入的
    /// T 负责命名，并统一使用 *Component 后缀。
    /// </summary>
    public sealed class ComponentPool<T> : IComponentPool where T : struct
    {
        private int[] _sparse = new int[16];
        private Entity[] _denseEntities = new Entity[16];
        private T[] _denseComponents = new T[16];
        private int _count;

        public int Count => _count;

        internal ComponentPool()
        {
        }

        /// <summary>
        /// 按紧凑数组下标读取实体，适合 for 循环遍历。
        /// </summary>
        public Entity GetEntity(int denseIndex)
        {
            if ((uint)denseIndex >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(denseIndex));
            }

            return _denseEntities[denseIndex];
        }

        /// <summary>
        /// 按紧凑数组下标返回组件引用，不会复制结构体。
        /// 结构发生 Add/Remove 后不要长期保存该引用。
        /// </summary>
        public ref T GetComponent(int denseIndex)
        {
            if ((uint)denseIndex >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(denseIndex));
            }

            return ref _denseComponents[denseIndex];
        }

        public bool Has(Entity entity)
        {
            return TryGetIndex(entity, out _);
        }

        public bool TryGet(Entity entity, out T component)
        {
            int denseIndex;
            if (!TryGetIndex(entity, out denseIndex))
            {
                component = default;
                return false;
            }

            component = _denseComponents[denseIndex];
            return true;
        }

        public ref T Get(Entity entity)
        {
            int denseIndex;
            if (!TryGetIndex(entity, out denseIndex))
            {
                throw new InvalidOperationException(
                    "The entity does not contain this component type.");
            }

            return ref _denseComponents[denseIndex];
        }

        internal ref T Add(Entity entity)
        {
            EnsureSparseCapacity(entity.Id);

            int sparseValue = _sparse[entity.Id];
            if (sparseValue != 0)
            {
                return ref _denseComponents[sparseValue - 1];
            }

            EnsureDenseCapacity(_count + 1);

            int denseIndex = _count++;
            _sparse[entity.Id] = denseIndex + 1;
            _denseEntities[denseIndex] = entity;
            _denseComponents[denseIndex] = default;
            return ref _denseComponents[denseIndex];
        }

        internal bool Remove(Entity entity)
        {
            int denseIndex;
            if (!TryGetIndex(entity, out denseIndex))
            {
                return false;
            }

            RemoveAt(denseIndex);
            return true;
        }

        void IComponentPool.RemoveEntity(int entityId)
        {
            if ((uint)entityId >= (uint)_sparse.Length)
            {
                return;
            }

            int sparseValue = _sparse[entityId];
            if (sparseValue != 0)
            {
                RemoveAt(sparseValue - 1);
            }
        }

        private bool TryGetIndex(Entity entity, out int denseIndex)
        {
            if (entity.Id < 0 || entity.Id >= _sparse.Length)
            {
                denseIndex = -1;
                return false;
            }

            int sparseValue = _sparse[entity.Id];
            if (sparseValue == 0)
            {
                denseIndex = -1;
                return false;
            }

            denseIndex = sparseValue - 1;
            return _denseEntities[denseIndex].Version == entity.Version;
        }

        private void RemoveAt(int denseIndex)
        {
            int lastIndex = _count - 1;
            Entity removedEntity = _denseEntities[denseIndex];

            if (denseIndex != lastIndex)
            {
                Entity movedEntity = _denseEntities[lastIndex];
                _denseEntities[denseIndex] = movedEntity;
                _denseComponents[denseIndex] = _denseComponents[lastIndex];
                _sparse[movedEntity.Id] = denseIndex + 1;
            }

            _denseEntities[lastIndex] = Entity.Null;
            _denseComponents[lastIndex] = default;
            _sparse[removedEntity.Id] = 0;
            _count = lastIndex;
        }

        private void EnsureSparseCapacity(int entityId)
        {
            if (entityId < _sparse.Length)
            {
                return;
            }

            int capacity = _sparse.Length;
            while (capacity <= entityId)
            {
                capacity *= 2;
            }

            Array.Resize(ref _sparse, capacity);
        }

        private void EnsureDenseCapacity(int requiredCapacity)
        {
            if (requiredCapacity <= _denseEntities.Length)
            {
                return;
            }

            int capacity = _denseEntities.Length * 2;
            while (capacity < requiredCapacity)
            {
                capacity *= 2;
            }

            Array.Resize(ref _denseEntities, capacity);
            Array.Resize(ref _denseComponents, capacity);
        }
    }

    /// <summary>
    /// 纯 C# ECS World，负责实体生命周期和组件池管理。
    /// </summary>
    public sealed class World
    {
        private readonly Dictionary<Type, IComponentPool> _componentPools =
            new Dictionary<Type, IComponentPool>();
        private readonly Stack<int> _freeEntityIds = new Stack<int>();

        private int[] _versions;
        private bool[] _alive;
        private int _nextEntityId;
        private int _aliveCount;

        public int AliveEntityCount => _aliveCount;
        public int EntityCapacity => _versions.Length;

        public World(int initialCapacity = 64)
        {
            if (initialCapacity < 1)
            {
                initialCapacity = 1;
            }

            _versions = new int[initialCapacity];
            _alive = new bool[initialCapacity];
        }

        public Entity CreateEntity()
        {
            int id;
            if (_freeEntityIds.Count > 0)
            {
                id = _freeEntityIds.Pop();
            }
            else
            {
                id = _nextEntityId++;
                EnsureEntityCapacity(id);
            }

            int version = _versions[id];
            if (version == 0)
            {
                version = 1;
                _versions[id] = version;
            }

            _alive[id] = true;
            _aliveCount++;
            return new Entity(id, version);
        }

        public bool DestroyEntity(Entity entity)
        {
            if (!IsAlive(entity))
            {
                return false;
            }

            _alive[entity.Id] = false;
            _versions[entity.Id] = NextVersion(_versions[entity.Id]);
            _freeEntityIds.Push(entity.Id);
            _aliveCount--;

            foreach (IComponentPool pool in _componentPools.Values)
            {
                pool.RemoveEntity(entity.Id);
            }

            return true;
        }

        /// <summary>
        /// 清空 World 中的所有实体和组件。
        ///
        /// 运行时每局游戏都会重新创建一套实体。把清理逻辑放在 World 内部，
        /// 可以保证所有组件池都使用同一套生命周期规则，也避免业务层只清理
        /// 了 GameObject 却遗留旧的组件数据。
        /// </summary>
        public void Clear()
        {
            // Entity 的 Id 只会在当前 World 内递增；遍历已分配的 Id 即可覆盖
            // 仍存活的实体，DestroyEntity 会同时移除每个组件池中的数据。
            for (int entityId = 0; entityId < _nextEntityId; entityId++)
            {
                if (!_alive[entityId])
                {
                    continue;
                }

                DestroyEntity(new Entity(entityId, _versions[entityId]));
            }
        }

        public bool IsAlive(Entity entity)
        {
            return entity.Id >= 0
                && entity.Id < _versions.Length
                && _alive[entity.Id]
                && _versions[entity.Id] == entity.Version;
        }

        /// <summary>
        /// 添加或取得组件槽位。若组件已存在，返回原有槽位。
        /// </summary>
        public ref T Add<T>(Entity entity) where T : struct
        {
            ValidateEntity(entity);
            return ref GetOrCreatePool<T>().Add(entity);
        }

        /// <summary>
        /// 添加或覆盖组件数据。
        /// </summary>
        public void Add<T>(Entity entity, in T component) where T : struct
        {
            ref T target = ref Add<T>(entity);
            target = component;
        }

        public bool Remove<T>(Entity entity) where T : struct
        {
            if (!IsAlive(entity))
            {
                return false;
            }

            ComponentPool<T> pool;
            if (!TryGetPool(out pool))
            {
                return false;
            }

            return pool.Remove(entity);
        }

        public bool Has<T>(Entity entity) where T : struct
        {
            if (!IsAlive(entity))
            {
                return false;
            }

            ComponentPool<T> pool;
            return TryGetPool(out pool) && pool.Has(entity);
        }

        public ref T Get<T>(Entity entity) where T : struct
        {
            ValidateEntity(entity);

            ComponentPool<T> pool;
            if (!TryGetPool(out pool))
            {
                throw new InvalidOperationException(
                    "The entity does not contain this component type.");
            }

            return ref pool.Get(entity);
        }

        public bool TryGet<T>(Entity entity, out T component) where T : struct
        {
            if (!IsAlive(entity))
            {
                component = default;
                return false;
            }

            ComponentPool<T> pool;
            if (!TryGetPool(out pool))
            {
                component = default;
                return false;
            }

            return pool.TryGet(entity, out component);
        }

        /// <summary>
        /// 获取某一种组件的紧凑池，用于高效 for 循环遍历。
        /// </summary>
        public ComponentPool<T> GetPool<T>() where T : struct
        {
            return GetOrCreatePool<T>();
        }

        private ComponentPool<T> GetOrCreatePool<T>() where T : struct
        {
            Type type = typeof(T);
            IComponentPool existing;

            if (_componentPools.TryGetValue(type, out existing))
            {
                return (ComponentPool<T>)existing;
            }

            ComponentPool<T> created = new ComponentPool<T>();
            _componentPools.Add(type, created);
            return created;
        }

        private bool TryGetPool<T>(out ComponentPool<T> pool) where T : struct
        {
            IComponentPool existing;
            if (_componentPools.TryGetValue(typeof(T), out existing))
            {
                pool = (ComponentPool<T>)existing;
                return true;
            }

            pool = null;
            return false;
        }

        private void ValidateEntity(Entity entity)
        {
            if (!IsAlive(entity))
            {
                throw new InvalidOperationException(
                    "The entity is null, destroyed, or not alive in this World.");
            }
        }

        private void EnsureEntityCapacity(int entityId)
        {
            if (entityId < _versions.Length)
            {
                return;
            }

            int capacity = _versions.Length * 2;
            while (capacity <= entityId)
            {
                capacity *= 2;
            }

            Array.Resize(ref _versions, capacity);
            Array.Resize(ref _alive, capacity);
        }

        private static int NextVersion(int version)
        {
            version++;
            return version <= 0 ? 1 : version;
        }
    }

    public interface ISystem
    {
        void Init(World world);
        void Update(World world, float dt);
    }

    /// <summary>
    /// ECS 系统调度容器，按 Add 顺序依次初始化和更新具体 System。
    ///
    /// 这个类型只负责编排，不直接处理游戏规则；真正查询组件并修改状态的
    /// 处理类统一使用以 System 结尾的命名，例如 PlayerMovementSystem。
    /// </summary>
    public sealed class SystemGroup : ISystem
    {
        private readonly List<ISystem> _systems = new List<ISystem>(8);
        private World _world;
        private bool _initialized;

        public int Count => _systems.Count;

        public void Add(ISystem system)
        {
            if (system == null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            _systems.Add(system);

            if (_initialized)
            {
                system.Init(_world);
            }
        }

        public void Init(World world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            if (_initialized)
            {
                if (!ReferenceEquals(_world, world))
                {
                    throw new InvalidOperationException(
                        "A SystemGroup cannot be initialized with another World.");
                }

                return;
            }

            _world = world;
            _initialized = true;

            int systemCount = _systems.Count;
            for (int i = 0; i < systemCount; i++)
            {
                _systems[i].Init(world);
            }
        }

        public void Update(World world, float dt)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            if (!_initialized)
            {
                Init(world);
            }
            else if (!ReferenceEquals(_world, world))
            {
                throw new InvalidOperationException(
                    "A SystemGroup cannot update with another World.");
            }

            int systemCount = _systems.Count;
            for (int i = 0; i < systemCount; i++)
            {
                _systems[i].Update(world, dt);
            }
        }
    }
}
