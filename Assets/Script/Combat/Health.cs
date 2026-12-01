using System;
using UnityEngine;
using ThatGameJam.Core;

namespace ThatGameJam.Combat
{
    /// <summary>
    /// 生命值视图与 ECS 生命组件之间的兼容适配器。
    ///
    /// 旧代码仍然可以通过 Health.TakeDamage、Health.Current 等熟悉的 API
    /// 交互；当对象绑定到 EcsWorldContext 后，实际数据改由
    /// EcsHealthComponent 持有，MonoBehaviour 只负责转发事件和提供 Unity
    /// 侧的访问入口。这样 UI、投射物和敌人共享同一份生命状态。
    /// </summary>
    public sealed class Health : MonoBehaviour
    {
        private float _legacyMaximumHitPoints;
        private float _legacyCurrentHitPoints;
        private bool _legacyIsDead;
        private bool _legacyIsInvincible;

        private EcsWorldContext _ecsContext;
        private Entity _ecsEntity = Entity.Null;

        public float Max => TryReadEcsState(out EcsHealthComponent state)
            ? state.MaximumHitPoints
            : _legacyMaximumHitPoints;

        public float Current => TryReadEcsState(out EcsHealthComponent state)
            ? state.CurrentHitPoints
            : _legacyCurrentHitPoints;

        public bool IsDead => TryReadEcsState(out EcsHealthComponent state)
            ? state.IsDead
            : _legacyIsDead;

        public bool Invincible
        {
            get => TryReadEcsState(out EcsHealthComponent state)
                ? state.IsInvincible
                : _legacyIsInvincible;
            set
            {
                if (TryReadEcsState(out EcsHealthComponent state))
                {
                    state.IsInvincible = value;
                    WriteEcsState(state);
                }
                else
                {
                    _legacyIsInvincible = value;
                }
            }
        }

        public event Action<float, float> OnDamaged; // (current, max)
        public event Action OnDamageTaken;
        public event Action OnDied;
        public Func<float, float> DamageModifier;
        public Func<float, float> DamageAbsorber;

        /// <summary>
        /// 把这个组件绑定到实体的生命池。绑定前已经调用过 Setup 时，会保留
        /// 原来的数值；首次绑定则由随后调用的 Setup 写入 ECS。
        /// </summary>
        public void BindEcs(EcsWorldContext context, Entity entity)
        {
            _ecsContext = context;
            _ecsEntity = entity;

            if (_legacyMaximumHitPoints > 0f &&
                context != null && context.World.IsAlive(entity))
            {
                context.BindHealth(entity, _legacyMaximumHitPoints);
                EcsHealthComponent state = new EcsHealthComponent(_legacyMaximumHitPoints)
                {
                    CurrentHitPoints = _legacyCurrentHitPoints,
                    IsDead = _legacyIsDead,
                    IsInvincible = _legacyIsInvincible,
                };
                context.World.Add(entity, in state);
            }
        }

        /// <summary>初始化或重置生命值；强化最大生命值时也复用此入口。</summary>
        public void Setup(float maximumHitPoints)
        {
            _legacyMaximumHitPoints = maximumHitPoints;
            _legacyCurrentHitPoints = maximumHitPoints;
            _legacyIsDead = false;
            _legacyIsInvincible = false;

            if (_ecsContext != null && _ecsContext.World.IsAlive(_ecsEntity))
            {
                _ecsContext.BindHealth(_ecsEntity, maximumHitPoints);
            }
        }

        public void Heal(float amount)
        {
            if (TryReadEcsState(out EcsHealthComponent state))
            {
                if (state.IsDead)
                {
                    return;
                }

                state.CurrentHitPoints = Mathf.Min(state.MaximumHitPoints,
                    state.CurrentHitPoints + amount);
                WriteEcsState(state);
                OnDamaged?.Invoke(state.CurrentHitPoints, state.MaximumHitPoints);
                return;
            }

            if (_legacyIsDead)
            {
                return;
            }

            _legacyCurrentHitPoints = Mathf.Min(_legacyMaximumHitPoints,
                _legacyCurrentHitPoints + amount);
            OnDamaged?.Invoke(_legacyCurrentHitPoints, _legacyMaximumHitPoints);
        }

        public void TakeDamage(float amount)
        {
            bool hasEcsState = TryReadEcsState(out EcsHealthComponent currentState);
            if (hasEcsState &&
                (currentState.IsDead || currentState.IsInvincible))
                return;
            if (!hasEcsState && (_legacyIsDead || _legacyIsInvincible))
                return;

            amount = Mathf.Max(0f, amount);
            if (DamageModifier != null)
                amount = Mathf.Max(0f, DamageModifier(amount));
            if (DamageAbsorber != null)
                amount = Mathf.Max(0f, DamageAbsorber(amount));
            if (amount <= 0f)
                return;

            if (TryReadEcsState(out EcsHealthComponent state))
            {
                if (state.IsDead || state.IsInvincible)
                {
                    return;
                }

                state.CurrentHitPoints = Mathf.Max(0f, state.CurrentHitPoints - amount);
                WriteEcsState(state);
                OnDamageTaken?.Invoke();
                OnDamaged?.Invoke(state.CurrentHitPoints, state.MaximumHitPoints);

                // 事件监听器可能在 OnDamaged 中立刻治疗或重置生命值；重新从
                // ECS 读取，保持旧版“事件执行完再判断死亡”的行为顺序。
                if (TryReadEcsState(out EcsHealthComponent stateAfterDamage) &&
                    stateAfterDamage.CurrentHitPoints <= 0f)
                {
                    stateAfterDamage.IsDead = true;
                    WriteEcsState(stateAfterDamage);
                    OnDied?.Invoke();
                }
                return;
            }

            if (_legacyIsDead || _legacyIsInvincible)
            {
                return;
            }

            _legacyCurrentHitPoints = Mathf.Max(0f, _legacyCurrentHitPoints - amount);
            OnDamageTaken?.Invoke();
            OnDamaged?.Invoke(_legacyCurrentHitPoints, _legacyMaximumHitPoints);
            if (_legacyCurrentHitPoints <= 0f)
            {
                _legacyIsDead = true;
                OnDied?.Invoke();
            }
        }

        private bool TryReadEcsState(out EcsHealthComponent state)
        {
            if (_ecsContext != null && _ecsContext.World.IsAlive(_ecsEntity) &&
                _ecsContext.World.TryGet(_ecsEntity, out state))
            {
                return true;
            }

            state = default;
            return false;
        }

        private void WriteEcsState(EcsHealthComponent state)
        {
            // 保留一份轻量回退快照。实体销毁或整局重置后，Unity 侧仍能安全
            // 读取最后状态，且旧场景中直接持有 Health 引用的代码不会看到
            // 不符合预期的默认值。
            _legacyMaximumHitPoints = state.MaximumHitPoints;
            _legacyCurrentHitPoints = state.CurrentHitPoints;
            _legacyIsDead = state.IsDead;
            _legacyIsInvincible = state.IsInvincible;

            if (_ecsContext == null || !_ecsContext.World.IsAlive(_ecsEntity))
            {
                return;
            }

            _ecsContext.World.Add(_ecsEntity, in state);
        }
    }
}
