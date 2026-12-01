using System.Collections.Generic;
using UnityEngine;
using ThatGameJam.Core;

namespace ThatGameJam.Combat
{
    /// <summary>占位投射物：直线飞行、生命周期、命中带 Health 的目标。</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Projectile : MonoBehaviour, IEcsActorAgent
    {
        public enum OwnerSide { Player, Enemy }

        private OwnerSide _owner;
        private float _speed;
        private float _damage;
        private float _life;
        private Vector2 _dir;
        private bool _homing;
        private float _homingTurnSpeed;
        private EcsAttackMode _attackMode = EcsAttackMode.Ranged;
        private int _maxTargets = 1;
        private float _subsequentDamageMultiplier = 1f;
        private bool _countsAsAttack = true;
        private int _hitTargetCount;
        private readonly HashSet<int> _hitTargets = new HashSet<int>();

        private EcsWorldContext _ecsContext;
        private Entity _ecsEntity = Entity.Null;
        private bool _ecsDriven;
        private bool _isDestroying;

        public static Projectile Spawn(OwnerSide owner, Vector2 pos, Vector2 dir,
            float speed, float damage, float lifetime, Color color, float radius = 0.15f,
            bool homing = false, float homingTurnSpeed = 0f, Sprite sprite = null,
            EcsAttackMode mode = EcsAttackMode.Ranged, int maxTargets = 1,
            float subsequentDamageMultiplier = 1f, bool countsAsAttack = true,
            float visualSize = 0f)
        {
            var go = new GameObject();
            go.name = owner + "Projectile";
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * radius * 2f;
            // Imported art has its own visual transform: transparent padding must
            // not shrink the flame or move it away from the collision circle.
            var visual = sprite != null ? new GameObject("Visual") : go;
            if (sprite != null) visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : PlaceholderSprite.Square;
            sr.color = sprite != null ? Color.white : color;
            var col = go.AddComponent<CircleCollider2D>();
            if (sprite != null)
            {
                Vector2[] vertices = sprite.vertices;
                Bounds visibleBounds = sprite.bounds;
                if (vertices.Length > 0)
                {
                    visibleBounds = new Bounds(vertices[0], Vector3.zero);
                    foreach (Vector2 vertex in vertices) visibleBounds.Encapsulate(vertex);
                }
                float longestSide = Mathf.Max(visibleBounds.size.x, visibleBounds.size.y);
                float scale = (visualSize > 0f ? visualSize : radius * 2f) /
                    Mathf.Max(0.01f, longestSide);
                go.transform.localScale = Vector3.one;
                visual.transform.localScale = Vector3.one * scale;
                visual.transform.localPosition = -visibleBounds.center * scale;
                // Above actors/weapons, below the foreground wall layer (order 4).
                sr.sortingOrder = 2;
                col.radius = radius;
            }
            col.isTrigger = true;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.isKinematic = true;
            // 标记为"投射物"，墙体碰撞检测用它区分
            var p = go.AddComponent<Projectile>();
            p._owner = owner;
            p._dir = dir.normalized;
            p._speed = speed;
            p._damage = damage;
            p._life = lifetime;
            p._homing = homing;
            p._homingTurnSpeed = homingTurnSpeed;
            p._attackMode = mode;
            p._maxTargets = Mathf.Max(1, maxTargets);
            p._subsequentDamageMultiplier = Mathf.Max(0f, subsequentDamageMultiplier);
            p._countsAsAttack = countsAsAttack;

            // 运行时存在 GameManager 时，投射物完全由 ECS 的生命周期和移动
            // 系统驱动；独立测试场景仍保留 MonoBehaviour 回退路径。
            EcsWorldContext ecsContext = ThatGameJam.Game.GameManager.Instance == null
                ? null
                : ThatGameJam.Game.GameManager.Instance.EcsRuntime;
            p.BindEcs(ecsContext);
            return p;
        }

        private void Update()
        {
            if (_ecsDriven)
            {
                return;
            }

            float dt = Time.deltaTime;
            _life -= dt;
            if (_life <= 0f) { DestroyProjectile(); return; }
            UpdateHomingDirection(dt);
            transform.position += (Vector3)(_dir * _speed * dt);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            OwnerSide owner = _owner;
            float damage = _damage;
            if (_ecsContext != null && _ecsContext.World.IsAlive(_ecsEntity) &&
                _ecsContext.World.TryGet(_ecsEntity, out EcsProjectileComponent projectile))
            {
                owner = projectile.Owner == EcsProjectileOwner.Player
                    ? OwnerSide.Player
                    : OwnerSide.Enemy;
                damage = projectile.Damage;
            }

            // Only static room geometry is a wall. Actor colliders must never
            // block the muzzle frame, especially when the player is wall-adjacent.
            bool hitWall =
                other.GetComponentInParent<ThatGameJam.Enemy.EnemyController>() == null &&
                other.GetComponentInParent<ThatGameJam.Player.PlayerController>() == null &&
                other.GetComponentInParent<Health>() == null &&
                other.GetComponentInParent<Projectile>() == null;
            if (hitWall)
            {
                DestroyProjectile();
                return;
            }

            if (owner == OwnerSide.Player)
            {
                var e = other.GetComponentInParent<ThatGameJam.Enemy.EnemyController>();
                if (e != null)
                {
                    int targetId = e.GetInstanceID();
                    if (!_hitTargets.Add(targetId))
                        return;
                    float hitDamage = _hitTargetCount == 0
                        ? damage
                        : damage * _subsequentDamageMultiplier;
                    ThatGameJam.Game.GameManager game =
                        ThatGameJam.Game.GameManager.Instance;
                    game?.SkillRuntime?.OnAttackHit(game,
                        game.Player, _attackMode, e, hitDamage, e.transform.position);
                    e.Health.TakeDamage(hitDamage);
                    _hitTargetCount++;
                    if (_hitTargetCount >= _maxTargets)
                        DestroyProjectile();
                }
            }
            else
            {
                var pc = other.GetComponentInParent<ThatGameJam.Player.PlayerController>();
                if (pc != null)
                {
                    pc.Health.TakeDamage(damage);
                    DestroyProjectile();
                }
            }
        }

        /// <summary>把投射物注册到 ECS，并把旧字段同步为组件数据。</summary>
        public void BindEcs(EcsWorldContext context)
        {
            if (_ecsDriven || context == null)
            {
                return;
            }

            _ecsContext = context;
            EcsProjectileOwner owner = _owner == OwnerSide.Player
                ? EcsProjectileOwner.Player
                : EcsProjectileOwner.Enemy;
            _ecsEntity = context.RegisterProjectile(this, owner, transform.position,
                _dir, _speed, _damage, _life, _homing, _homingTurnSpeed);
            _ecsDriven = true;
        }

        /// <summary>
        /// 灰盒追踪弹只负责轻微修正方向，不瞬移到目标方向，给玩家保留
        /// 移动和闪避窗口。正式弹道到位后仍可沿用同一 ECS 字段替换表现。
        /// </summary>
        public void SetEcsDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f)
            {
                _dir = direction.normalized;
            }
        }

        private void UpdateHomingDirection(float deltaTime)
        {
            if (!_homing || _homingTurnSpeed <= 0f)
            {
                return;
            }

            ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
            Transform target = game != null && game.Player != null
                ? game.Player.transform
                : null;
            if (target == null)
            {
                return;
            }

            Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
            if (toTarget.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            float currentAngle = Mathf.Atan2(_dir.y, _dir.x) * Mathf.Rad2Deg;
            float targetAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            float angle = Mathf.MoveTowardsAngle(currentAngle, targetAngle,
                _homingTurnSpeed * 180f * deltaTime);
            _dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad),
                Mathf.Sin(angle * Mathf.Deg2Rad)).normalized;
        }

        /// <summary>ProjectileMovementSystem 计算位置后调用。</summary>
        public void ApplyEcsPosition(Vector2 position)
        {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
        }

        /// <summary>由碰撞回调或 ECS 生命周期系统调用的幂等销毁入口。</summary>
        private void DestroyProjectile()
        {
            if (_isDestroying)
            {
                return;
            }

            _isDestroying = true;
            if (_countsAsAttack && _owner == OwnerSide.Player && _hitTargetCount == 0)
            {
                ThatGameJam.Game.GameManager.Instance?.SkillRuntime?.OnAttackMiss(_attackMode);
            }
            if (_ecsContext != null && _ecsEntity != Entity.Null)
            {
                _ecsContext.Unregister(_ecsEntity);
                _ecsEntity = Entity.Null;
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        /// <summary>IEcsActorAgent：ECS 到期后销毁 Unity 视图。</summary>
        public void DestroyFromEcs()
        {
            DestroyProjectile();
        }

        private void OnDestroy()
        {
            if (_ecsContext != null && _ecsEntity != Entity.Null)
            {
                _ecsContext.Unregister(_ecsEntity);
                _ecsEntity = Entity.Null;
            }
        }
    }
}
