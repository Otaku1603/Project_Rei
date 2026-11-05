using System;
using UnityEngine;

namespace ThatGameJam.Combat
{
    /// <summary>HP 与受击、无敌窗口、死亡。玩家和敌人共用。</summary>
    public sealed class Health : MonoBehaviour
    {
        public float Max { get; private set; }
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public bool Invincible { get; set; }

        public event Action<float, float> OnDamaged; // (current, max)
        public event Action OnDied;

        public void Setup(float maxHp)
        {
            Max = maxHp;
            Current = maxHp;
            IsDead = false;
            Invincible = false;
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(Max, Current + amount);
            OnDamaged?.Invoke(Current, Max);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || Invincible) return;
            Current = Mathf.Max(0f, Current - amount);
            OnDamaged?.Invoke(Current, Max);
            if (Current <= 0f)
            {
                IsDead = true;
                OnDied?.Invoke();
            }
        }
    }
}
