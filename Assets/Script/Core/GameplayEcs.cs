using System;
using System.Collections.Generic;
using UnityEngine;

namespace ThatGameJam.Core
{
    /// <summary>
    /// 游戏实体的最小分类。
    ///
    /// 这个枚举只描述“实体由哪一类 ECS 系统处理”，不等同于 Unity 的
    /// GameObject 类型。GameObject 是视图和物理适配器，运行时状态放在
    /// World 的结构化组件中。
    /// </summary>
    public enum EcsActorKind
    {
        Player,
        Enemy,
        Projectile,
    }

    /// <summary>投射物所属阵营。</summary>
    public enum EcsProjectileOwner
    {
        Player,
        Enemy,
    }

    /// <summary>玩家当前攻击形态的 ECS 表示。</summary>
    public enum EcsAttackMode
    {
        Ranged,
        Melee,
    }

    /// <summary>敌人类型的 ECS 表示，避免系统依赖 Data 层的控制器类型。</summary>
    public enum EcsEnemyKind
    {
        BookStationeryRanged,
        StudentMelee,
        TeacherElite,
        ParentBoss,

        // 旧版调用方别名：Chaser 对应学生，Ranged 对应书本文具。
        Ranged = BookStationeryRanged,
        Chaser = StudentMelee,
    }

    /// <summary>敌人攻击判定的 ECS 类型。</summary>
    public enum EcsEnemyAttackKind
    {
        DirectProjectile,
        MeleeRange,
        PiercingLine,
        BossShadowWave,
        BossPiercingLine,
        BossHomingFire,
    }

    /// <summary>敌人攻击预警的 ECS 类型。</summary>
    public enum EcsEnemyWarningKind
    {
        FlashPoint,
        MeleeCircle,
        DirectionLine,
        FullArena,
        MultiLine,
    }

    /// <summary>敌人攻击是否使用当前目标位置，或锁定预警开始时的位置。</summary>
    public enum EcsEnemyTargetRule
    {
        PlayerCurrentPosition,
        PlayerLockedPosition,
    }

    /// <summary>敌人状态机状态。</summary>
    public enum EcsEnemyBehaviorState
    {
        Chasing,
        Windup,
        Attacking,
        Recovering,
    }

    /// <summary>标识实体类别，供 ECS 系统查询。</summary>
    public struct EcsActorComponent
    {
        public EcsActorKind Kind;

        public EcsActorComponent(EcsActorKind kind)
        {
            Kind = kind;
        }
    }

    /// <summary>
    /// 实体的世界坐标。
    ///
    /// Rigidbody2D 和 Transform 仍由 Unity 负责最终呈现，但系统使用这个
    /// 组件传递逻辑坐标，避免业务代码到处直接读写 Transform。
    /// </summary>
    public struct EcsPositionComponent
    {
        public Vector2 WorldPosition;
        public float WorldZ;

        public EcsPositionComponent(Vector2 worldPosition, float worldZ = 0f)
        {
            WorldPosition = worldPosition;
            WorldZ = worldZ;
        }
    }

    /// <summary>实体生命状态的唯一运行时数据源。</summary>
    public struct EcsHealthComponent
    {
        public float MaximumHitPoints;
        public float CurrentHitPoints;
        public bool IsDead;
        public bool IsInvincible;

        public EcsHealthComponent(float maximumHitPoints)
        {
            MaximumHitPoints = maximumHitPoints;
            CurrentHitPoints = maximumHitPoints;
            IsDead = false;
            IsInvincible = false;
        }
    }

    /// <summary>
    /// 投射物的纯数据组件。ProjectileMovementSystem 根据它更新位置和寿命，
    /// Projectile MonoBehaviour 只负责碰撞回调和把坐标同步到 Unity。
    /// </summary>
    public struct EcsProjectileComponent
    {
        public EcsProjectileOwner Owner;
        public Vector2 Direction;
        public float Speed;
        public float Damage;
        public float RemainingLifetime;
        public bool Homing;
        public float HomingTurnSpeed;

        public EcsProjectileComponent(EcsProjectileOwner owner, Vector2 direction,
            float speed, float damage, float lifetime, bool homing = false,
            float homingTurnSpeed = 0f)
        {
            Owner = owner;
            Direction = direction;
            Speed = speed;
            Damage = damage;
            RemainingLifetime = lifetime;
            Homing = homing;
            HomingTurnSpeed = homingTurnSpeed;
        }
    }

    /// <summary>玩家的静态战斗参数，由配置转换后写入 ECS。</summary>
    public struct EcsPlayerStatsComponent
    {
        public float MaximumHitPoints;
        public float MoveSpeed;
        public float RangedDamage;
        public float RangedAttackInterval;
        public float ProjectileSpeed;
        public float ProjectileLifetime;
        public float MeleeDamage;
        public float MeleeAttackInterval;
        public float MeleeRange;
        public float MeleeArcDegrees;
        public float DodgeDistance;
        public float DodgeDuration;
        public float DodgeIFramesStart;
        public float DodgeIFramesEnd;
        public float DodgeCooldown;
    }

    /// <summary>玩家本局强化产生的运行时倍率。</summary>
    public struct EcsPlayerModifierComponent
    {
        public float RangedDamageMultiplier;
        public float MeleeDamageMultiplier;
        public float AllDamageMultiplier;
        public float MoveSpeedMultiplier;
        public float RangedIntervalMultiplier;
        public float MeleeIntervalMultiplier;
        public float DodgeCooldownMultiplier;
        public float IncomingDamageMultiplier;
        public float MeleeRangeMultiplier;
        public float NextAttackDamageMultiplier;
        public float RangedSubsequentDamageMultiplier;
        public int RangedAdditionalTargets;
        public float BonusMaximumHitPoints;

        public static EcsPlayerModifierComponent Default =>
            new EcsPlayerModifierComponent
            {
                RangedDamageMultiplier = 1f,
                MeleeDamageMultiplier = 1f,
                AllDamageMultiplier = 1f,
                MoveSpeedMultiplier = 1f,
                RangedIntervalMultiplier = 1f,
                MeleeIntervalMultiplier = 1f,
                DodgeCooldownMultiplier = 1f,
                IncomingDamageMultiplier = 1f,
                MeleeRangeMultiplier = 1f,
                NextAttackDamageMultiplier = 1f,
                RangedSubsequentDamageMultiplier = 1f,
                RangedAdditionalTargets = 0,
                BonusMaximumHitPoints = 0f,
            };
    }

    /// <summary>
    /// 玩家输入快照。输入采集由 PlayerController 适配器完成，后续逻辑系统只
    /// 读取这个组件，因此攻击和移动逻辑不再直接依赖 Unity Input API。
    /// </summary>
    public struct EcsPlayerInputComponent
    {
        public Vector2 MoveDirection;
        public Vector2 AimDirection;
        public bool InputAvailable;
        public bool AttackHeld;
        public bool ToggleModeRequested;
        public bool DodgeRequested;
    }

    /// <summary>玩家状态机数据，包括形态、攻击冷却和闪避状态。</summary>
    public struct EcsPlayerStateComponent
    {
        public EcsAttackMode AttackMode;
        public float AttackCooldownRemaining;
        public bool IsDodging;
        public Vector2 DodgeDirection;
        public float DodgeElapsed;
        public float DodgeCooldownRemaining;
        public Vector2 PendingKnockbackDirection;
        public float PendingKnockbackDistance;
    }

    /// <summary>敌人的静态战斗参数。</summary>
    public struct EcsEnemyStatsComponent
    {
        public EcsEnemyKind Kind;
        public float CollisionRadius;
        public int EarliestRoom;
        public int SpawnWeight;
        public float MaximumHitPoints;
        public float MoveSpeed;
        public float Damage;
        public float AttackRange;
        public float AttackInterval;
        public float AttackWindup;
        public float AttackRecover;
        public float KnockbackDistance;
        public float PreferredMinRange;
        public float PreferredMaxRange;
        public float StrafeSpeedMultiplier;
        public float ChargeSpeedMultiplier;
        public float ProjectileSpeed;
        public EcsEnemyAttackComponent PrimaryAttack;
        public EcsEnemyAttackComponent SecondaryAttack;
        public EcsEnemyAttackComponent TertiaryAttack;
    }

    /// <summary>
    /// 敌人的单个攻击档案。它是纯 ECS 数据，不持有 Transform、GameObject 或
    /// 其他 Unity 对象；EnemyAttackSystem 只根据它选择判定，视图由适配器绘制。
    /// </summary>
    public struct EcsEnemyAttackComponent
    {
        public string AttackConfigId;
        public EcsEnemyAttackKind AttackKind;
        public EcsEnemyTargetRule TargetRule;
        public EcsEnemyWarningKind WarningKind;
        public float EffectiveRange;
        public float Damage;
        public float AttackInterval;
        public float TelegraphDuration;
        public float ActiveDuration;
        public float RecoveryDuration;
        public float ProjectileSpeed;
        public float ProjectileRadius;
        public float ProjectileLifetime;
        public float ProjectileSpreadDegrees;
        public int ProjectileCount;
        public bool IsConfigured;
    }

    /// <summary>敌人状态机数据，状态转换由 EnemyBehaviorSystem 负责。</summary>
    public struct EcsEnemyStateComponent
    {
        public EcsEnemyBehaviorState State;
        public float StateTimeRemaining;
        public float AttackCooldownRemaining;
        /// <summary>
        /// Per-enemy phase used by the floating ranged movement pattern. Keeping
        /// it in ECS state gives each ENM-01 instance a different drift direction
        /// without putting timers on the Unity view adapter.
        /// </summary>
        public float MovementTime;
        public int CurrentAttackIndex;
        public int BossStage;
        public int BossPatternStep;
        public float PersistentAttackCooldown;
        public Vector2 AttackTargetPosition;
        public Vector2 AttackDirection;
        public Vector2 ChargeTargetPosition;
        public bool AttackHasResolved;
    }

    /// <summary>
    /// Unity 视图对 ECS 实体的最小适配接口。
    ///
    /// ECS 系统不依赖具体的 PlayerController、EnemyController 或 Projectile，
    /// 只在需要读写 Unity 输入、物理和渲染时调用适配接口。
    /// </summary>
    public interface IEcsActorAgent
    {
        /// <summary>把 ECS 计算出的坐标应用到 Unity 视图。</summary>
        void ApplyEcsPosition(Vector2 position);

        /// <summary>实体被 ECS 生命周期系统移除时销毁视图。</summary>
        void DestroyFromEcs();
    }

    /// <summary>玩家控制器需要提供的 Unity 输入、物理和攻击适配能力。</summary>
    public interface IPlayerEcsAgent : IEcsActorAgent
    {
        void CaptureEcsInput(EcsWorldContext context, Entity entity);
        void NotifyEcsModeChanged(EcsAttackMode mode);
        void NotifyEcsDodgeStarted();
        void NotifyEcsDodgeFinished();
        void SetEcsInvincible(bool value);
        void ExecuteEcsAttack(EcsPlayerStatsComponent stats, EcsAttackMode mode,
            Vector2 aimDirection, float damage);
        void ApplyEcsMovement(Vector2 nextPosition);
    }

    /// <summary>敌人控制器需要提供的 Unity 寻路、物理和表现适配能力。</summary>
    public interface IEnemyEcsAgent : IEcsActorAgent
    {
        void SetEcsAttackWarning(bool enabled, EcsEnemyAttackComponent attack,
            Vector2 targetPosition);
        void ExecuteEcsAttack(EcsEnemyStatsComponent stats,
            EcsEnemyAttackComponent attack, float distance, Vector2 toTarget,
            Vector2 targetPosition);
        void MoveEcsWithPath(Entity enemyEntity, Vector2 target,
            Vector2 fallbackDirection, float moveSpeed, float deltaTime);
    }

    /// <summary>
    /// 一局游戏对应的 ECS 运行时。
    ///
    /// GameManager 负责创建和清理它；控制器保留 Unity 视图引用和适配接口，
    /// 独立测试回退所需的配置快照不会成为正式 ECS 规则的数据源。真正的输入、
    /// 状态机、攻击和移动逻辑由下方的 *System 类处理。
    /// </summary>
    public sealed class EcsWorldContext
    {
        private readonly Dictionary<Entity, IEcsActorAgent> _agents =
            new Dictionary<Entity, IEcsActorAgent>();
        private Entity _primaryPlayerEntity = Entity.Null;
        private readonly SystemGroup _updateSystems = new SystemGroup();
        private readonly SystemGroup _fixedUpdateSystems = new SystemGroup();

        public World World { get; }

        /// <summary>当前 World 中存活的实体数量，供调试和运行时检查使用。</summary>
        public int AliveEntityCount => World.AliveEntityCount;

        public EcsWorldContext(int initialCapacity = 128)
        {
            World = new World(initialCapacity);

            // Update 阶段严格按“输入 → 状态 → 攻击 → AI → 投射物”的顺序执行。
            _updateSystems.Add(new PlayerInputSystem(this));
            _updateSystems.Add(new PlayerStateSystem(this));
            _updateSystems.Add(new PlayerAttackSystem(this));
            _updateSystems.Add(new EnemyBehaviorSystem(this));
            _updateSystems.Add(new ProjectileMovementSystem(this));

            // FixedUpdate 阶段只处理 Rigidbody2D 对应的移动。
            _fixedUpdateSystems.Add(new PlayerMovementSystem(this));
            _fixedUpdateSystems.Add(new EnemyMovementSystem(this));

            _updateSystems.Init(World);
            _fixedUpdateSystems.Init(World);
        }

        /// <summary>创建一个由 Unity 控制器适配的 ECS 实体。</summary>
        public Entity RegisterActor(IEcsActorAgent agent, EcsActorKind kind,
            Vector2 initialPosition)
        {
            if (agent == null)
            {
                throw new ArgumentNullException(nameof(agent));
            }

            Entity entity = World.CreateEntity();
            World.Add(entity, new EcsActorComponent(kind));
            World.Add(entity, new EcsPositionComponent(initialPosition));
            _agents[entity] = agent;
            if (kind == EcsActorKind.Player)
            {
                _primaryPlayerEntity = entity;
            }
            return entity;
        }

        /// <summary>把玩家的配置参数和状态组件一次性写入实体。</summary>
        public void BindPlayer(Entity entity, EcsPlayerStatsComponent stats)
        {
            if (!World.IsAlive(entity))
            {
                return;
            }

            World.Add(entity, stats);
            World.Add(entity, new EcsPlayerInputComponent
            {
                AimDirection = Vector2.right,
                InputAvailable = true,
            });
            World.Add(entity, new EcsPlayerStateComponent
            {
                AttackMode = EcsAttackMode.Ranged,
            });
            World.Add(entity, EcsPlayerModifierComponent.Default);
        }

        /// <summary>把敌人的配置参数和状态组件一次性写入实体。</summary>
        public void BindEnemy(Entity entity, EcsEnemyStatsComponent stats)
        {
            if (!World.IsAlive(entity))
            {
                return;
            }

            World.Add(entity, stats);
            World.Add(entity, new EcsEnemyStateComponent
            {
                State = EcsEnemyBehaviorState.Chasing,
                MovementTime = entity.Id * 0.73f,
                CurrentAttackIndex = 0,
                BossStage = 1,
                AttackDirection = Vector2.right,
                ChargeTargetPosition =
                    World.Get<EcsPositionComponent>(entity).WorldPosition,
                AttackHasResolved = false,
            });
        }

        /// <summary>创建投射物实体并写入其完整运行时数据。</summary>
        public Entity RegisterProjectile(IEcsActorAgent agent, EcsProjectileOwner owner,
            Vector2 initialPosition, Vector2 direction, float speed, float damage,
            float lifetime, bool homing = false, float homingTurnSpeed = 0f)
        {
            Entity entity = RegisterActor(agent, EcsActorKind.Projectile, initialPosition);
            World.Add(entity, new EcsProjectileComponent(owner, direction, speed, damage,
                lifetime, homing, homingTurnSpeed));
            return entity;
        }

        /// <summary>将生命组件绑定到已经创建的实体。</summary>
        public void BindHealth(Entity entity, float maximumHitPoints)
        {
            if (!World.IsAlive(entity))
            {
                return;
            }

            World.Add(entity, new EcsHealthComponent(maximumHitPoints));
        }

        /// <summary>写入玩家当前强化倍率，供 Upgrade 逻辑使用。</summary>
        public void SetPlayerModifiers(Entity entity, float rangedDamageMultiplier,
            float meleeDamageMultiplier, float allDamageMultiplier,
            float moveSpeedMultiplier, float rangedIntervalMultiplier,
            float meleeIntervalMultiplier, float dodgeCooldownMultiplier,
            float incomingDamageMultiplier, float meleeRangeMultiplier,
            float nextAttackDamageMultiplier, float rangedSubsequentDamageMultiplier,
            int rangedAdditionalTargets, float bonusMaximumHitPoints)
        {
            if (!World.IsAlive(entity))
            {
                return;
            }

            World.Add(entity, new EcsPlayerModifierComponent
            {
                RangedDamageMultiplier = rangedDamageMultiplier,
                MeleeDamageMultiplier = meleeDamageMultiplier,
                AllDamageMultiplier = allDamageMultiplier,
                MoveSpeedMultiplier = moveSpeedMultiplier,
                RangedIntervalMultiplier = rangedIntervalMultiplier,
                MeleeIntervalMultiplier = meleeIntervalMultiplier,
                DodgeCooldownMultiplier = dodgeCooldownMultiplier,
                IncomingDamageMultiplier = incomingDamageMultiplier,
                MeleeRangeMultiplier = meleeRangeMultiplier,
                NextAttackDamageMultiplier = nextAttackDamageMultiplier,
                RangedSubsequentDamageMultiplier = rangedSubsequentDamageMultiplier,
                RangedAdditionalTargets = rangedAdditionalTargets,
                BonusMaximumHitPoints = bonusMaximumHitPoints,
            });
        }

        public bool TryGetAgent(Entity entity, out IEcsActorAgent agent)
        {
            return _agents.TryGetValue(entity, out agent);
        }

        /// <summary>
        /// 更新实体的逻辑坐标。控制器在 Rigidbody2D 移动后调用它，保证数据
        /// 层和 Unity 视图下一帧仍然保持一致。
        /// </summary>
        public void SetPosition(Entity entity, Vector2 position)
        {
            if (!World.IsAlive(entity) || !World.Has<EcsPositionComponent>(entity))
            {
                return;
            }

            ref EcsPositionComponent positionComponent =
                ref World.Get<EcsPositionComponent>(entity);
            positionComponent.WorldPosition = position;
        }

        public bool TryGetPosition(Entity entity, out Vector2 position)
        {
            EcsPositionComponent positionComponent;
            if (World.TryGet(entity, out positionComponent))
            {
                position = positionComponent.WorldPosition;
                return true;
            }

            position = default;
            return false;
        }

        /// <summary>Returns the primary actor entity for the requested kind.</summary>
        public bool TryGetActorEntity(EcsActorKind kind, out Entity entity)
        {
            if (kind == EcsActorKind.Player && World.IsAlive(_primaryPlayerEntity))
            {
                entity = _primaryPlayerEntity;
                return true;
            }

            ComponentPool<EcsActorComponent> actorPool =
                World.GetPool<EcsActorComponent>();
            for (int index = 0; index < actorPool.Count; index++)
            {
                if (actorPool.GetComponent(index).Kind == kind)
                {
                    entity = actorPool.GetEntity(index);
                    return true;
                }
            }

            entity = Entity.Null;
            return false;
        }

        /// <summary>
        /// 读取指定类别实体的第一个逻辑坐标。敌人系统通过 World 获取玩家
        /// 位置，避免用 Unity Transform 作为游戏规则的隐藏数据源。
        /// </summary>
        public bool TryGetActorPosition(EcsActorKind kind, out Vector2 position)
        {
            if (kind == EcsActorKind.Player && World.IsAlive(_primaryPlayerEntity) &&
                TryGetPosition(_primaryPlayerEntity, out position))
            {
                return true;
            }

            ComponentPool<EcsActorComponent> actorPool = World.GetPool<EcsActorComponent>();
            for (int index = 0; index < actorPool.Count; index++)
            {
                if (actorPool.GetComponent(index).Kind != kind)
                {
                    continue;
                }

                Entity entity = actorPool.GetEntity(index);
                if (TryGetPosition(entity, out position))
                {
                    return true;
                }
            }

            position = default;
            return false;
        }

        /// <summary>
        /// 收集指定类型的实体快照。
        ///
        /// 系统执行期间可能会因为死亡而移除实体。先复制句柄再处理，避免
        /// SparseSet 的“末尾元素搬到删除位置”改变遍历顺序并跳过实体。
        /// </summary>
        public void CollectEntities(EcsActorKind kind, List<Entity> result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            result.Clear();
            ComponentPool<EcsActorComponent> pool = World.GetPool<EcsActorComponent>();
            for (int index = 0; index < pool.Count; index++)
            {
                if (pool.GetComponent(index).Kind == kind)
                {
                    result.Add(pool.GetEntity(index));
                }
            }
        }

        public void Update(float deltaTime)
        {
            _updateSystems.Update(World, Mathf.Max(0f, deltaTime));
        }

        public void FixedUpdate(float fixedDeltaTime)
        {
            _fixedUpdateSystems.Update(World, Mathf.Max(0f, fixedDeltaTime));
        }

        /// <summary>移除实体及其全部组件，但不销毁 Unity 视图。</summary>
        public void Unregister(Entity entity)
        {
            _agents.Remove(entity);
            World.DestroyEntity(entity);
            if (entity == _primaryPlayerEntity)
            {
                _primaryPlayerEntity = Entity.Null;
            }
        }

        /// <summary>
        /// 移除实体并销毁对应视图，供具有明确寿命的实体（当前为投射物）使用。
        /// </summary>
        internal void DestroyEntityAndView(Entity entity)
        {
            IEcsActorAgent agent;
            _agents.TryGetValue(entity, out agent);
            Unregister(entity);
            if (agent != null)
            {
                agent.DestroyFromEcs();
            }
        }

        /// <summary>
        /// 重置整局运行时。GameManager 会随后清理 Unity GameObject，因此这里
        /// 只清组件和绑定表，不主动触碰视图，避免重复 Destroy。
        /// </summary>
        public void Reset()
        {
            World.Clear();
            _agents.Clear();
        }

        /// <summary>
        /// 读取 Unity 输入适配器写入玩家输入组件。这个系统只负责采集快照，
        /// 不直接移动、攻击或切换状态，保证后续系统使用同一帧输入数据。
        /// </summary>
        private sealed class PlayerInputSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(4);

            public PlayerInputSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float deltaTime)
            {
                _context.CollectEntities(EcsActorKind.Player, _entities);
                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !_context.TryGetAgent(entity, out IEcsActorAgent genericAgent))
                    {
                        continue;
                    }

                    IPlayerEcsAgent playerAgent = genericAgent as IPlayerEcsAgent;
                    if (playerAgent != null)
                    {
                        playerAgent.CaptureEcsInput(_context, entity);
                    }
                }
            }
        }

        /// <summary>
        /// 根据输入组件推进玩家形态和闪避状态机，并把无敌帧结果同步给
        /// Unity Health 适配器。所有冷却和计时数据都保存在状态组件中。
        /// </summary>
        private sealed class PlayerStateSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(4);

            public PlayerStateSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float deltaTime)
            {
                _context.CollectEntities(EcsActorKind.Player, _entities);
                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !world.TryGet(entity, out EcsPlayerInputComponent input) ||
                        !world.Has<EcsPlayerStateComponent>(entity) ||
                        !world.Has<EcsPlayerStatsComponent>(entity) ||
                        !_context.TryGetAgent(entity, out IEcsActorAgent genericAgent))
                    {
                        continue;
                    }

                    IPlayerEcsAgent playerAgent = genericAgent as IPlayerEcsAgent;
                    if (playerAgent == null || !input.InputAvailable)
                    {
                        continue;
                    }

                    ref EcsPlayerStateComponent state =
                        ref world.Get<EcsPlayerStateComponent>(entity);
                    EcsPlayerStatsComponent stats = world.Get<EcsPlayerStatsComponent>(entity);
                    EcsPlayerModifierComponent modifiers =
                        world.Has<EcsPlayerModifierComponent>(entity)
                            ? world.Get<EcsPlayerModifierComponent>(entity)
                            : EcsPlayerModifierComponent.Default;

                    if (input.ToggleModeRequested)
                    {
                        state.AttackMode = state.AttackMode == EcsAttackMode.Ranged
                            ? EcsAttackMode.Melee
                            : EcsAttackMode.Ranged;
                        playerAgent.NotifyEcsModeChanged(state.AttackMode);
                    }

                    state.DodgeCooldownRemaining = Mathf.Max(0f,
                        state.DodgeCooldownRemaining - deltaTime);

                    if (state.IsDodging)
                    {
                        state.DodgeElapsed += deltaTime;
                        bool invincible = state.DodgeElapsed >= stats.DodgeIFramesStart &&
                            state.DodgeElapsed <= stats.DodgeIFramesEnd;
                        playerAgent.SetEcsInvincible(invincible);

                        if (state.DodgeElapsed >= stats.DodgeDuration)
                        {
                            state.IsDodging = false;
                            playerAgent.SetEcsInvincible(false);
                            playerAgent.NotifyEcsDodgeFinished();
                        }
                    }
                    else if (input.DodgeRequested &&
                             state.DodgeCooldownRemaining <= 0f &&
                             input.MoveDirection.sqrMagnitude > 0f)
                    {
                        state.IsDodging = true;
                        state.DodgeDirection = input.MoveDirection;
                        state.DodgeElapsed = 0f;
                        state.DodgeCooldownRemaining = stats.DodgeCooldown *
                            modifiers.DodgeCooldownMultiplier;
                        playerAgent.SetEcsInvincible(false);
                        playerAgent.NotifyEcsDodgeStarted();
                    }
                }
            }
        }

        /// <summary>
        /// 查询玩家输入、状态、参数和强化组件，计算攻击伤害与冷却，随后把
        /// 已经确定的攻击命令交给控制器适配器生成投射物或执行近战命中。
        /// </summary>
        private sealed class PlayerAttackSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(4);

            public PlayerAttackSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float deltaTime)
            {
                _context.CollectEntities(EcsActorKind.Player, _entities);
                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !world.TryGet(entity, out EcsPlayerInputComponent input) ||
                        !world.Has<EcsPlayerStateComponent>(entity) ||
                        !world.Has<EcsPlayerStatsComponent>(entity) ||
                        !_context.TryGetAgent(entity, out IEcsActorAgent genericAgent))
                    {
                        continue;
                    }

                    IPlayerEcsAgent playerAgent = genericAgent as IPlayerEcsAgent;
                    if (playerAgent == null || !input.InputAvailable)
                    {
                        continue;
                    }

                    ref EcsPlayerStateComponent state =
                        ref world.Get<EcsPlayerStateComponent>(entity);
                    EcsPlayerStatsComponent stats = world.Get<EcsPlayerStatsComponent>(entity);
                    EcsPlayerModifierComponent modifiers =
                        world.Has<EcsPlayerModifierComponent>(entity)
                            ? world.Get<EcsPlayerModifierComponent>(entity)
                            : EcsPlayerModifierComponent.Default;

                    state.AttackCooldownRemaining = Mathf.Max(0f,
                        state.AttackCooldownRemaining - deltaTime);
                    if (!input.AttackHeld || state.AttackCooldownRemaining > 0f ||
                        state.IsDodging)
                    {
                        continue;
                    }

                    float damage;
                    float interval;
                    if (state.AttackMode == EcsAttackMode.Ranged)
                    {
                        damage = stats.RangedDamage * modifiers.RangedDamageMultiplier *
                            modifiers.AllDamageMultiplier * modifiers.NextAttackDamageMultiplier;
                        interval = stats.RangedAttackInterval * modifiers.RangedIntervalMultiplier;
                    }
                    else
                    {
                        damage = stats.MeleeDamage * modifiers.MeleeDamageMultiplier *
                            modifiers.AllDamageMultiplier * modifiers.NextAttackDamageMultiplier;
                        interval = stats.MeleeAttackInterval * modifiers.MeleeIntervalMultiplier;
                    }

                    playerAgent.ExecuteEcsAttack(stats, state.AttackMode, input.AimDirection,
                        damage);
                    state.AttackCooldownRemaining = interval;
                }
            }
        }

        /// <summary>
        /// 在固定步进中根据玩家位置、输入、闪避状态和强化参数计算下一位置，
        /// 再由适配器调用 Rigidbody2D。系统本身不直接持有 Unity 物理对象。
        /// </summary>
        private sealed class PlayerMovementSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(4);

            public PlayerMovementSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float fixedDeltaTime)
            {
                _context.CollectEntities(EcsActorKind.Player, _entities);
                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !world.TryGet(entity, out EcsPlayerInputComponent input) ||
                        !world.Has<EcsPlayerStateComponent>(entity) ||
                        !world.Has<EcsPlayerStatsComponent>(entity) ||
                        !_context.TryGetAgent(entity, out IEcsActorAgent genericAgent) ||
                        !_context.TryGetPosition(entity, out Vector2 currentPosition))
                    {
                        continue;
                    }

                    IPlayerEcsAgent playerAgent = genericAgent as IPlayerEcsAgent;
                    if (playerAgent == null)
                    {
                        continue;
                    }

                    ref EcsPlayerStateComponent state =
                        ref world.Get<EcsPlayerStateComponent>(entity);
                    EcsPlayerStatsComponent stats = world.Get<EcsPlayerStatsComponent>(entity);
                    EcsPlayerModifierComponent modifiers =
                        world.Has<EcsPlayerModifierComponent>(entity)
                            ? world.Get<EcsPlayerModifierComponent>(entity)
                            : EcsPlayerModifierComponent.Default;

                    Vector2 direction = state.IsDodging
                        ? state.DodgeDirection
                        : input.MoveDirection;
                    float speed = state.IsDodging
                        ? stats.DodgeDistance / Mathf.Max(0.0001f, stats.DodgeDuration)
                        : stats.MoveSpeed * modifiers.MoveSpeedMultiplier;
                    Vector2 nextPosition = currentPosition +
                        direction * speed * fixedDeltaTime;
                    if (!state.IsDodging && state.PendingKnockbackDistance > 0f)
                    {
                        float knockbackStep = Mathf.Min(state.PendingKnockbackDistance,
                            Mathf.Max(6f, stats.MoveSpeed) * fixedDeltaTime);
                        nextPosition += state.PendingKnockbackDirection *
                            knockbackStep;
                        state.PendingKnockbackDistance = Mathf.Max(0f,
                            state.PendingKnockbackDistance - knockbackStep);
                    }

                    playerAgent.ApplyEcsMovement(nextPosition);
                }
            }
        }

        /// <summary>
        /// 推进敌人的追踪、预警、攻击和后摇状态机。敌人位置与玩家位置都从
        /// EcsPositionComponent 读取，控制器只负责最终伤害和表现适配。
        /// </summary>
        private sealed class EnemyBehaviorSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(32);

            public EnemyBehaviorSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float deltaTime)
            {
                _context.CollectEntities(EcsActorKind.Enemy, _entities);
                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !world.Has<EcsEnemyStateComponent>(entity) ||
                        !world.Has<EcsEnemyStatsComponent>(entity) ||
                        !_context.TryGetAgent(entity, out IEcsActorAgent genericAgent))
                    {
                        continue;
                    }

                    IEnemyEcsAgent enemyAgent = genericAgent as IEnemyEcsAgent;
                    if (enemyAgent == null ||
                        !_context.TryGetActorPosition(EcsActorKind.Player,
                            out Vector2 targetPosition) ||
                        !_context.TryGetPosition(entity, out Vector2 enemyPosition))
                    {
                        continue;
                    }

                    ref EcsEnemyStateComponent state =
                        ref world.Get<EcsEnemyStateComponent>(entity);
                    EcsEnemyStatsComponent stats = world.Get<EcsEnemyStatsComponent>(entity);
                    UpdateBossStage(world, entity, stats, ref state);
                    Vector2 toTarget = targetPosition - enemyPosition;
                    float distance = toTarget.magnitude;

                    switch (state.State)
                    {
                        case EcsEnemyBehaviorState.Chasing:
                            state.AttackCooldownRemaining = Mathf.Max(0f,
                                state.AttackCooldownRemaining - deltaTime);
                            state.PersistentAttackCooldown = Mathf.Max(0f,
                                state.PersistentAttackCooldown - deltaTime);
                            if (distance <= GetAttackTriggerRange(stats, state, distance) &&
                                state.AttackCooldownRemaining <= 0f)
                            {
                                state.CurrentAttackIndex = SelectAttackIndex(stats, state, distance);
                                EcsEnemyAttackComponent attack = GetAttack(stats,
                                    state.CurrentAttackIndex);
                                state.AttackTargetPosition = targetPosition;
                                state.AttackDirection = toTarget.sqrMagnitude > 0.0001f
                                    ? toTarget.normalized
                                    : Vector2.right;
                                state.ChargeTargetPosition = enemyPosition;
                                state.AttackHasResolved = false;
                                state.State = EcsEnemyBehaviorState.Windup;
                                state.StateTimeRemaining = Mathf.Max(0f,
                                    attack.TelegraphDuration);
                                if (stats.Kind == EcsEnemyKind.ParentBoss)
                                {
                                    state.BossPatternStep++;
                                }
                                enemyAgent.SetEcsAttackWarning(true, attack,
                                    state.AttackTargetPosition);
                            }
                            break;

                        case EcsEnemyBehaviorState.Windup:
                            if (state.AttackHasResolved && state.StateTimeRemaining > 0f)
                            {
                                // A training dummy neutralizes the hit, so the ECS
                                // still needs to finish its attack timing window.
                                state.StateTimeRemaining -= deltaTime;
                                break;
                            }

                            state.StateTimeRemaining -= deltaTime;
                            if (state.StateTimeRemaining <= 0f)
                            {
                                state.State = EcsEnemyBehaviorState.Attacking;
                                EcsEnemyAttackComponent attack = GetAttack(stats,
                                    state.CurrentAttackIndex);
                                if (attack.TargetRule ==
                                    EcsEnemyTargetRule.PlayerCurrentPosition)
                                {
                                    state.AttackTargetPosition = targetPosition;
                                    state.AttackDirection =
                                        toTarget.sqrMagnitude > 0.0001f
                                            ? toTarget.normalized
                                            : Vector2.right;
                                }

                                if (stats.Kind == EcsEnemyKind.StudentMelee &&
                                    attack.AttackKind == EcsEnemyAttackKind.MeleeRange)
                                {
                                    BeginStudentCharge(ref state, targetPosition,
                                        enemyPosition, attack);
                                }
                                else
                                {
                                    state.StateTimeRemaining = Mathf.Max(0f,
                                        attack.ActiveDuration);
                                }
                                enemyAgent.SetEcsAttackWarning(false, attack,
                                    state.AttackTargetPosition);
                            }
                            break;

                        case EcsEnemyBehaviorState.Attacking:
                            if (state.AttackHasResolved)
                            {
                                state.StateTimeRemaining -= deltaTime;
                                if (state.StateTimeRemaining <= 0f)
                                {
                                    state.State = EcsEnemyBehaviorState.Recovering;
                                    state.StateTimeRemaining = GetActiveAttack(
                                        stats, state).RecoveryDuration;
                                }
                                break;
                            }

                            EcsEnemyAttackComponent activeAttack = GetAttack(stats,
                                state.CurrentAttackIndex);
                            if (!state.AttackHasResolved)
                            {
                                Vector2 currentToTarget = targetPosition - enemyPosition;
                                float currentDistance = currentToTarget.magnitude;
                                bool isStudentCharge =
                                    stats.Kind == EcsEnemyKind.StudentMelee &&
                                    activeAttack.AttackKind == EcsEnemyAttackKind.MeleeRange;
                                // The student first closes the gap, then resolves one
                                // radial swipe at the charge endpoint. Movement itself
                                // runs in FixedUpdate through the pathfinding adapter.
                                bool chargeReachedTarget = !isStudentCharge ||
                                    Vector2.Distance(enemyPosition,
                                        state.ChargeTargetPosition) <= 0.12f;
                                bool chargeWindowEnding = state.StateTimeRemaining <= deltaTime;

                                if (chargeReachedTarget || chargeWindowEnding)
                                {
                                    bool useCurrentTarget = activeAttack.TargetRule ==
                                        EcsEnemyTargetRule.PlayerCurrentPosition;
                                    Vector2 attackDirection = useCurrentTarget &&
                                        currentToTarget.sqrMagnitude > 0.0001f
                                        ? currentToTarget.normalized
                                        : state.AttackDirection;
                                    Vector2 resolvedTargetPosition = useCurrentTarget
                                        ? targetPosition
                                        : state.AttackTargetPosition;
                                    enemyAgent.ExecuteEcsAttack(stats, activeAttack,
                                        currentDistance, attackDirection,
                                        resolvedTargetPosition);
                                    if (activeAttack.AttackKind ==
                                            EcsEnemyAttackKind.MeleeRange &&
                                        (stats.Kind == EcsEnemyKind.TeacherElite ||
                                            stats.Kind == EcsEnemyKind.ParentBoss))
                                    {
                                        QueuePlayerKnockback(_context, enemyPosition,
                                            targetPosition, stats.KnockbackDistance);
                                    }
                                    state.AttackHasResolved = true;
                                }
                            }

                            state.StateTimeRemaining -= deltaTime;
                            if (state.StateTimeRemaining <= 0f)
                            {
                                state.State = EcsEnemyBehaviorState.Recovering;
                                state.StateTimeRemaining = Mathf.Max(0f,
                                    activeAttack.RecoveryDuration);
                                state.AttackCooldownRemaining = Mathf.Max(0f,
                                    activeAttack.AttackInterval);
                            }
                            break;

                        case EcsEnemyBehaviorState.Recovering:
                            state.StateTimeRemaining -= deltaTime;
                            if (state.StateTimeRemaining <= 0f)
                            {
                                state.State = EcsEnemyBehaviorState.Chasing;
                            }
                            break;
                    }
                }
            }

            private static void BeginStudentCharge(ref EcsEnemyStateComponent state,
                Vector2 targetPosition, Vector2 enemyPosition,
                EcsEnemyAttackComponent attack)
            {
                Vector2 direction = state.AttackDirection;
                direction = direction.sqrMagnitude > 0.0001f
                    ? direction.normalized
                    : targetPosition - enemyPosition;
                if (direction.sqrMagnitude <= 0.0001f)
                {
                    direction = Vector2.right;
                }

                float safeRange = Mathf.Max(0.25f, attack.EffectiveRange * 0.78f);
                float chargeDistance = Mathf.Clamp(Vector2.Distance(
                    enemyPosition, targetPosition) - safeRange, 0.35f, 5.5f);
                Vector2 chargeTarget = enemyPosition + direction * chargeDistance;
                state.ChargeTargetPosition = chargeTarget;
                state.StateTimeRemaining = Mathf.Clamp(
                    Vector2.Distance(enemyPosition, chargeTarget) / 9f, 0.15f, 0.35f);
            }

            private static EcsEnemyAttackComponent GetActiveAttack(
                EcsEnemyStatsComponent stats, EcsEnemyStateComponent state)
            {
                return GetAttack(stats, state.CurrentAttackIndex);
            }

            private static void QueuePlayerKnockback(EcsWorldContext context,
                Vector2 sourcePosition, Vector2 playerPosition, float distance)
            {
                if (distance <= 0f ||
                    !context.TryGetActorEntity(EcsActorKind.Player, out Entity player) ||
                    !context.World.Has<EcsPlayerStateComponent>(player))
                {
                    return;
                }

                Vector2 direction = playerPosition - sourcePosition;
                if (direction.sqrMagnitude <= 0.0001f)
                {
                    return;
                }

                ref EcsPlayerStateComponent state =
                    ref context.World.Get<EcsPlayerStateComponent>(player);
                state.PendingKnockbackDistance = Mathf.Max(0f, distance);
                state.PendingKnockbackDirection = direction.normalized;
            }

            /// <summary>
            /// BOSS 的阶段只由 ECS 生命组件决定。这样血量阈值不会藏在
            /// EnemyController 的视图逻辑中，后续调整阶段仍然只改系统规则。
            /// </summary>
            private static void UpdateBossStage(World world, Entity entity,
                EcsEnemyStatsComponent stats, ref EcsEnemyStateComponent state)
            {
                int stage = 1;
                if (stats.Kind == EcsEnemyKind.ParentBoss &&
                    world.TryGet(entity, out EcsHealthComponent health) &&
                    health.MaximumHitPoints > 0f)
                {
                    float healthRatio = health.CurrentHitPoints /
                        health.MaximumHitPoints;
                    stage = healthRatio <= 0.33f ? 3 : healthRatio <= 0.66f ? 2 : 1;
                }

                if (state.BossStage != stage)
                {
                    state.BossStage = stage;
                    state.BossPatternStep = 0;
                }
            }

            private static float GetAttackTriggerRange(EcsEnemyStatsComponent stats,
                EcsEnemyStateComponent state, float distance)
            {
                EcsEnemyAttackComponent attack = GetAttack(stats,
                    SelectAttackIndex(stats, state, distance));
                return attack.EffectiveRange > 0f ? attack.EffectiveRange : stats.AttackRange;
            }

            private static int SelectAttackIndex(EcsEnemyStatsComponent stats,
                EcsEnemyStateComponent state, float distance)
            {
                if (stats.Kind == EcsEnemyKind.ParentBoss)
                {
                    int stage = Mathf.Clamp(state.BossStage, 1, 3);
                    if (stage == 1)
                    {
                        return 0;
                    }

                    if (stage == 2)
                    {
                        return stats.SecondaryAttack.IsConfigured ? 1 : 0;
                    }

                    if (state.BossPatternStep % 2 == 1 &&
                        stats.SecondaryAttack.IsConfigured)
                    {
                        return 1;
                    }

                    return stats.TertiaryAttack.IsConfigured
                        ? 2
                        : stats.SecondaryAttack.IsConfigured ? 1 : 0;
                }

                if (stats.Kind == EcsEnemyKind.TeacherElite &&
                    stats.SecondaryAttack.IsConfigured &&
                    distance <= stats.SecondaryAttack.EffectiveRange)
                {
                    return 1;
                }

                return 0;
            }

            private static EcsEnemyAttackComponent GetAttack(
                EcsEnemyStatsComponent stats, int attackIndex)
            {
                switch (attackIndex)
                {
                    case 1:
                        return stats.SecondaryAttack.IsConfigured
                            ? stats.SecondaryAttack
                            : stats.PrimaryAttack;
                    case 2:
                        return stats.TertiaryAttack.IsConfigured
                            ? stats.TertiaryAttack
                            : stats.PrimaryAttack;
                    default:
                        return stats.PrimaryAttack;
                }
            }
        }

        /// <summary>
        /// 在固定步进中读取敌人参数和位置组件，决定追击或保持远程距离，
        /// 再把路径移动命令交给寻路适配器。
        /// </summary>
        private sealed class EnemyMovementSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(32);

            public EnemyMovementSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float fixedDeltaTime)
            {
                _context.CollectEntities(EcsActorKind.Enemy, _entities);
                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !world.Has<EcsEnemyStateComponent>(entity) ||
                        !world.Has<EcsEnemyStatsComponent>(entity) ||
                        !_context.TryGetAgent(entity, out IEcsActorAgent genericAgent))
                    {
                        continue;
                    }

                    IEnemyEcsAgent enemyAgent = genericAgent as IEnemyEcsAgent;
                    ref EcsEnemyStateComponent state =
                        ref world.Get<EcsEnemyStateComponent>(entity);
                    EcsEnemyStatsComponent stats = world.Get<EcsEnemyStatsComponent>(entity);
                    // 学生的近战攻击在预警结束后进入一个很短的冲刺窗口。
                    // 仍然复用 EnemyController 的 A* 移动适配，因此冲刺不能穿墙。
                    bool isStudentCharge = stats.Kind == EcsEnemyKind.StudentMelee &&
                        state.State == EcsEnemyBehaviorState.Attacking;
                    bool isFloatingRanged =
                        stats.Kind == EcsEnemyKind.BookStationeryRanged;
                    bool isParentBoss = stats.Kind == EcsEnemyKind.ParentBoss;
                    bool isTeacher = stats.Kind == EcsEnemyKind.TeacherElite;
                    if (enemyAgent == null ||
                        !_context.TryGetActorPosition(EcsActorKind.Player,
                            out Vector2 targetPosition) ||
                        !_context.TryGetPosition(entity, out Vector2 currentPosition))
                    {
                        continue;
                    }

                    Vector2 toTarget = targetPosition - currentPosition;
                    float distance = toTarget.magnitude;
                    Vector2 direction = toTarget.normalized;

                    if (state.State != EcsEnemyBehaviorState.Chasing &&
                        !isStudentCharge && !isFloatingRanged && !isParentBoss)
                    {
                        continue;
                    }

                    if (isTeacher && state.State != EcsEnemyBehaviorState.Chasing)
                    {
                        continue;
                    }

                    if (isParentBoss)
                    {
                        state.MovementTime += fixedDeltaTime;
                        MoveParentBoss(entity, enemyAgent, state, stats,
                            targetPosition, currentPosition, distance, direction,
                            fixedDeltaTime);
                        continue;
                    }

                    if (isFloatingRanged)
                    {
                        // ENM-01 does not park at a fixed point. It drifts around
                        // the player while preserving a readable ranged distance,
                        // so standing still in an open area keeps drawing fire.
                        state.MovementTime += fixedDeltaTime;
                        float preferredMin = Mathf.Max(0.5f,
                            stats.PreferredMinRange);
                        float preferredMax = Mathf.Max(preferredMin + 0.5f,
                            stats.PreferredMaxRange);
                        float preferredRadius = (preferredMin + preferredMax) * 0.5f;
                        bool canDrift = state.State ==
                            EcsEnemyBehaviorState.Chasing;
                        float movementScale = canDrift ? 1f : 0.35f;

                        if (distance > preferredMax)
                        {
                            enemyAgent.MoveEcsWithPath(entity, targetPosition, direction,
                                stats.MoveSpeed * movementScale, fixedDeltaTime);
                        }
                        else if (distance < preferredMin)
                        {
                            float retreatDistance = Mathf.Max(1f,
                                preferredMin - distance);
                            enemyAgent.MoveEcsWithPath(entity,
                                currentPosition - direction * retreatDistance, -direction,
                                stats.MoveSpeed * movementScale,
                                fixedDeltaTime);
                        }
                        else
                        {
                            Vector2 radial = direction.sqrMagnitude > 0.0001f
                                ? direction
                                : Vector2.right;
                            Vector2 tangent = new Vector2(-radial.y, radial.x);
                            float driftAmplitude = Mathf.Max(0.75f,
                                (preferredMax - preferredMin) * 0.5f);
                            float drift = Mathf.Sin(state.MovementTime * 1.8f) *
                                driftAmplitude;
                            Vector2 orbitTarget = targetPosition - radial * preferredRadius +
                                tangent * drift;
                            Vector2 orbitOffset = orbitTarget - currentPosition;
                            if (orbitOffset.sqrMagnitude > 0.04f)
                            {
                                enemyAgent.MoveEcsWithPath(entity, orbitTarget,
                                    orbitOffset.normalized,
                                    stats.MoveSpeed * Mathf.Max(1f,
                                        stats.StrafeSpeedMultiplier) *
                                    movementScale,
                                    fixedDeltaTime);
                            }
                        }
                        continue;
                    }

                    if (isStudentCharge)
                    {
                        Vector2 chargeOffset = state.ChargeTargetPosition -
                            currentPosition;
                        if (chargeOffset.sqrMagnitude > 0.0025f)
                        {
                            float chargeSpeed = Mathf.Max(stats.MoveSpeed *
                                Mathf.Max(1f, stats.ChargeSpeedMultiplier), 6f);
                            enemyAgent.MoveEcsWithPath(entity,
                                state.ChargeTargetPosition,
                                chargeOffset.normalized, chargeSpeed, fixedDeltaTime);
                        }
                        continue;
                    }

                    bool keepPreferredDistance =
                        stats.Kind == EcsEnemyKind.BookStationeryRanged ||
                        stats.Kind == EcsEnemyKind.TeacherElite ||
                        stats.Kind == EcsEnemyKind.ParentBoss;

                    if (keepPreferredDistance)
                    {
                        float preferredMaxRange = Mathf.Max(stats.PreferredMaxRange,
                            stats.AttackRange * 0.75f);
                        if (distance > preferredMaxRange)
                        {
                            enemyAgent.MoveEcsWithPath(entity, targetPosition, direction,
                                stats.MoveSpeed, fixedDeltaTime);
                        }
                        else if (distance < stats.PreferredMinRange)
                        {
                            float retreatDistance = Mathf.Max(1f,
                                stats.PreferredMinRange - distance);
                            enemyAgent.MoveEcsWithPath(entity,
                                currentPosition - direction * retreatDistance,
                                -direction, stats.MoveSpeed, fixedDeltaTime);
                        }
                    }
                    else if (distance > stats.AttackRange * 0.9f)
                    {
                        enemyAgent.MoveEcsWithPath(entity, targetPosition, direction,
                            stats.MoveSpeed, fixedDeltaTime);
                    }
                }
            }

            private static void MoveParentBoss(Entity entity,
                IEnemyEcsAgent enemyAgent, EcsEnemyStateComponent state,
                EcsEnemyStatsComponent stats, Vector2 targetPosition,
                Vector2 currentPosition, float distance, Vector2 direction,
                float fixedDeltaTime)
            {
                bool isCommitted = state.State == EcsEnemyBehaviorState.Windup ||
                    state.State == EcsEnemyBehaviorState.Recovering;
                if (isCommitted)
                {
                    return;
                }

                if (state.BossStage == 1)
                {
                    if (distance > stats.AttackRange * 0.9f)
                    {
                        enemyAgent.MoveEcsWithPath(entity, targetPosition, direction,
                            stats.MoveSpeed, fixedDeltaTime);
                        return;
                    }

                    Vector2 tangent = new Vector2(-direction.y, direction.x);
                    float phase = state.MovementTime * 0.9f;
                    Vector2 orbitTarget = targetPosition - direction * 3.2f +
                        tangent * Mathf.Sin(phase) * 1.4f;
                    Vector2 offset = orbitTarget - currentPosition;
                    if (offset.sqrMagnitude > 0.04f)
                    {
                        enemyAgent.MoveEcsWithPath(entity, orbitTarget,
                            offset.normalized, stats.MoveSpeed, fixedDeltaTime);
                    }
                    return;
                }

                float preferredMin = Mathf.Max(3f, stats.PreferredMinRange);
                float preferredMax = Mathf.Max(preferredMin + 1f,
                    stats.PreferredMaxRange);
                if (distance > preferredMax)
                {
                    enemyAgent.MoveEcsWithPath(entity, targetPosition, direction,
                        stats.MoveSpeed, fixedDeltaTime);
                }
                else if (distance < preferredMin)
                {
                    enemyAgent.MoveEcsWithPath(entity, currentPosition -
                        direction * Mathf.Max(1f, preferredMin - distance),
                        -direction, stats.MoveSpeed, fixedDeltaTime);
                }
            }
        }

        /// <summary>
        /// 更新投射物的逻辑坐标和剩余寿命。到期时先移除 ECS 实体，再销毁
        /// Unity 视图；碰撞伤害仍由投射物的 Unity 2D 回调处理。
        /// </summary>
        private sealed class ProjectileMovementSystem : ISystem
        {
            private readonly EcsWorldContext _context;
            private readonly List<Entity> _entities = new List<Entity>(32);

            public ProjectileMovementSystem(EcsWorldContext context)
            {
                _context = context;
            }

            public void Init(World world)
            {
            }

            public void Update(World world, float deltaTime)
            {
                _context.CollectEntities(EcsActorKind.Projectile, _entities);

                for (int index = 0; index < _entities.Count; index++)
                {
                    Entity entity = _entities[index];
                    if (!world.IsAlive(entity) ||
                        !world.Has<EcsProjectileComponent>(entity))
                    {
                        continue;
                    }

                    ref EcsProjectileComponent projectile =
                        ref world.Get<EcsProjectileComponent>(entity);
                    projectile.RemainingLifetime -= deltaTime;
                    if (projectile.RemainingLifetime <= 0f)
                    {
                        _context.DestroyEntityAndView(entity);
                        continue;
                    }

                    ref EcsPositionComponent position =
                        ref world.Get<EcsPositionComponent>(entity);
                    if (projectile.Homing &&
                        _context.TryGetActorPosition(EcsActorKind.Player,
                            out Vector2 targetPosition))
                    {
                        Vector2 toTarget = targetPosition - position.WorldPosition;
                        if (toTarget.sqrMagnitude > 0.0001f)
                        {
                            float currentAngle = Mathf.Atan2(projectile.Direction.y,
                                projectile.Direction.x) * Mathf.Rad2Deg;
                            float targetAngle = Mathf.Atan2(toTarget.y, toTarget.x) *
                                Mathf.Rad2Deg;
                            float maxTurn = projectile.HomingTurnSpeed * 180f * deltaTime;
                            float angle = Mathf.MoveTowardsAngle(currentAngle, targetAngle,
                                maxTurn);
                            projectile.Direction = new Vector2(
                                Mathf.Cos(angle * Mathf.Deg2Rad),
                                Mathf.Sin(angle * Mathf.Deg2Rad)).normalized;

                            if (_context.TryGetAgent(entity,
                                    out IEcsActorAgent projectileAgent))
                            {
                                ThatGameJam.Combat.Projectile view =
                                    projectileAgent as ThatGameJam.Combat.Projectile;
                                if (view != null)
                                {
                                    view.SetEcsDirection(projectile.Direction);
                                }
                            }
                        }
                    }

                    position.WorldPosition += projectile.Direction * projectile.Speed * deltaTime;

                    if (_context.TryGetAgent(entity, out IEcsActorAgent agent))
                    {
                        agent.ApplyEcsPosition(position.WorldPosition);
                    }
                }
            }
        }
    }
}
