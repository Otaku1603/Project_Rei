using UnityEngine;
using ThatGameJam.Combat;
using ThatGameJam.Data;

namespace ThatGameJam.Enemy
{
    /// <summary>
    /// 两种基础敌人：追击型近战（ENM-01）、远程压制型（ENM-02）。
    /// 状态机：追踪/定位 → 预警 → 攻击 → 后摇 → 重新追踪。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public sealed class EnemyController : MonoBehaviour
    {
        private enum State { Chasing, Windup, Attacking, Recovering }

        public Health Health { get; private set; }
        public System.Action<EnemyController> OnDied;

        private EnemyType _type;
        private EnemyStats _stats;
        private Transform _player;
        private Rigidbody2D _rb;
        private SpriteRenderer _renderer;

        private State _state;
        private float _stateEnd;
        private float _attackTimer;

        // 寻路
        private ThatGameJam.Rooms.Pathfinder _pathfinder;
        private System.Collections.Generic.List<Vector2> _path;
        private int _pathIndex;
        private float _repathTimer;
        private Vector2 _lastPathTarget;
        private bool _hasPathTarget;
        private Vector2 _simulationTarget;

        public void SetPathfinder(ThatGameJam.Rooms.Pathfinder pf) => _pathfinder = pf;

        public bool HasActivePath => _path != null && _path.Count > 0;
        public Vector2 CurrentPathTarget =>
            _path != null && _pathIndex >= 0 && _pathIndex < _path.Count
                ? _path[_pathIndex]
                : (Vector2)transform.position;

        public readonly struct PathProbe
        {
            public readonly bool HasPath;
            public readonly bool DirectLineClear;
            public readonly int WaypointCount;

            public PathProbe(bool hasPath, bool directLineClear, int waypointCount)
            {
                HasPath = hasPath;
                DirectLineClear = directLineClear;
                WaypointCount = waypointCount;
            }
        }

        public static PathProbe Probe(ThatGameJam.Rooms.Pathfinder finder,
            Vector2 from, Vector2 to)
        {
            if (finder == null) return new PathProbe(false, true, 0);
            System.Collections.Generic.List<Vector2> probe = finder.Find(from, to);
            return new PathProbe(probe.Count > 0, finder.HasLineOfSight(from, to),
                probe.Count);
        }

        private void AdvancePathIfReached(Vector2 nextPosition)
        {
            if (_path == null) return;
            while (_pathIndex < _path.Count)
            {
                Vector2 waypoint = _path[_pathIndex];
                Vector2 toWaypoint = waypoint - _rb.position;
                float waypointDistance = toWaypoint.magnitude;
                if (waypointDistance <= 0.06f) { _pathIndex++; continue; }

                float step = Vector2.Distance(_rb.position, nextPosition);
                Vector2 stepDirection = (nextPosition - _rb.position).normalized;
                float projection = Vector2.Dot(toWaypoint, stepDirection);
                if (projection > 0f && projection <= step + 0.02f)
                {
                    _pathIndex++;
                    continue;
                }
                break;
            }
        }

        /// <summary>Deterministic movement probe for wall avoidance acceptance.</summary>
        public void SetSimulationTargetForTest(Vector2 target)
        {
            _simulationTarget = target;
        }

        public void SimulateStepForTest(float deltaTime)
        {
            if (_pathfinder == null || _rb == null) return;
            if (Vector2.Distance(_rb.position, _simulationTarget) < 0.08f) return;
            Vector2 target = _simulationTarget;
            if (_path == null || _pathIndex >= (_path != null ? _path.Count : 0) ||
                Vector2.Distance(_lastPathTarget, target) > 0.6f)
            {
                _path = _pathfinder.Find(_rb.position, target);
                _pathIndex = 0;
                _repathTimer = 0.25f;
                _lastPathTarget = target;
                _hasPathTarget = true;
            }

            if (_path == null || _path.Count == 0)
            {
                _path = null;
                _repathTimer = 0f;
                return;
            }
            while (_pathIndex < _path.Count &&
                   Vector2.Distance(_rb.position, _path[_pathIndex]) < 0.3f)
                _pathIndex++;
            if (_pathIndex >= _path.Count)
            {
                _path = null;
                _repathTimer = 0f;
                return;
            }

            Vector2 direction = (_path[_pathIndex] - _rb.position).normalized;
            Vector2 next = _rb.position + direction * _stats.MoveSpeed * deltaTime;
            if (!_pathfinder.CanMoveFromCurrent(_rb.position, next))
            {
                _path = null;
                _repathTimer = 0f;
                return;
            }
            AdvancePathIfReached(next);
            _rb.position = next;
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            _repathTimer -= deltaTime;
        }

        public static EnemyController Create(EnemyType type, EnemyStats stats, Vector2 pos, Transform player)
        {
            var go = new GameObject();
            // 纯 2D 对象：直接加 2D 组件，避免 CreatePrimitive 3D 碰撞体
            // 在物理回调里销毁导致 Unity 报错。
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            go.name = type == EnemyType.Chaser ? "ENM-01_追击型" : "ENM-02_远程压制型";
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.8f;
            var collider = go.AddComponent<CircleCollider2D>();
            // Enemies are dynamic actors, not navigation obstacles. If they
            // collide with each other, a group can form a physical plug while
            // every individual A* path is valid. Keep wall/player collisions.
            foreach (EnemyController other in FindObjectsOfType<EnemyController>())
            {
                if (other == null) continue;
                Collider2D otherCollider = other.GetComponent<Collider2D>();
                if (otherCollider != null)
                    Physics2D.IgnoreCollision(collider, otherCollider, true);
            }
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var c = go.AddComponent<EnemyController>();
            c._type = type;
            c._stats = stats;
            c._player = player;
            c._rb = rb;
            c._renderer = sr;
            c._renderer.color = type == EnemyType.Chaser
                ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.9f, 0.6f, 0.1f);
            c.Health = go.AddComponent<Health>();
            c.Health.Setup(stats.MaxHp);
            c.Health.OnDied += c.Die;
            c._pathfinder = null;
            return c;
        }

        private void Die()
        {
            OnDied?.Invoke(this);
            if (_player != null && ThatGameJam.Game.GameManager.Instance != null)
                ThatGameJam.Game.GameManager.Instance.CountKill();
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void Update()
        {
            if (_player == null || Health.IsDead) return;
            Vector2 toPlayer = (Vector2)_player.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;

            switch (_state)
            {
                case State.Chasing:
                    _attackTimer -= Time.deltaTime;
                    if (dist <= _stats.AttackRange && _attackTimer <= 0f)
                    {
                        _state = State.Windup;
                        _stateEnd = Time.time + _stats.AttackWindup;
                        _renderer.color = Color.white; // 预警表现占位
                    }
                    break;
                case State.Windup:
                    if (Time.time >= _stateEnd)
                    {
                        _state = State.Attacking;
                        DoAttack(dist, toPlayer);
                        _state = State.Recovering;
                        _stateEnd = Time.time + _stats.AttackRecover;
                        _attackTimer = _stats.AttackInterval;
                        _renderer.color = _type == EnemyType.Chaser
                            ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.9f, 0.6f, 0.1f);
                    }
                    break;
                case State.Recovering:
                    if (Time.time >= _stateEnd) _state = State.Chasing;
                    break;
            }
        }

        private void FixedUpdate()
        {
            if (_player == null || Health.IsDead || _state != State.Chasing) return;
            Vector2 toPlayer = (Vector2)_player.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = toPlayer.normalized;

            // 远程压制型保持在优选距离带内；追击型直接接近
            if (_type == EnemyType.Ranged)
            {
                if (dist > _stats.PreferredMaxRange)
                    MoveWithPath(_player.position, dir);
                else if (dist < _stats.PreferredMinRange)
                {
                    float retreatDistance = Mathf.Max(1f, _stats.PreferredMinRange - dist);
                    MoveWithPath(_rb.position - dir * retreatDistance, -dir);
                }
            }
            else
            {
                if (dist > _stats.AttackRange * 0.9f)
                    MoveWithPath(_player.position, dir);
            }
        }

        /// <summary>沿 A* 路径移动；只有目标段清晰时才允许直线兜底。</summary>
        private void MoveWithPath(Vector2 target, Vector2 fallbackDirection)
        {
            float step = _stats.MoveSpeed * Time.fixedDeltaTime;
            fallbackDirection = fallbackDirection.sqrMagnitude > 0.0001f
                ? fallbackDirection.normalized
                : Vector2.zero;

            if (_pathfinder == null)
            {
                _rb.MovePosition(_rb.position + fallbackDirection * step);
                return;
            }

            // 仅在没有路径、路径走完或目标明显移动时重算，避免拐角抖动。
            _repathTimer -= Time.fixedDeltaTime;
            if (_path == null || _pathIndex >= (_path != null ? _path.Count : 0) ||
                !_hasPathTarget ||
                Vector2.Distance(_lastPathTarget, target) > 0.6f)
            {
                _path = _pathfinder.Find(_rb.position, target);
                _pathIndex = 0;
                _repathTimer = 0.25f;
                _lastPathTarget = target;
                _hasPathTarget = true;
            }

            if (_path != null)
            {
                while (_pathIndex < _path.Count &&
                       Vector2.Distance(_rb.position, _path[_pathIndex]) < 0.24f)
                    _pathIndex++;
            }

            if (_path == null || _path.Count == 0 || _pathIndex >= _path.Count)
            {
                _path = null;
                _repathTimer = 0f;
                // Never substitute a direct move across an obstacle. The fallback
                // is allowed only when the direct segment is visibly clear.
                if (_pathfinder.HasLineOfSight(_rb.position, target))
                    _rb.MovePosition(_rb.position + fallbackDirection * step);
                return;
            }

            Vector2 waypoint = _path[_pathIndex];
            Vector2 to = waypoint - _rb.position;
            if (to.magnitude < 0.08f)
            {
                _pathIndex++;
                return;
            }

            Vector2 next = _rb.position + to.normalized * step;
            if (!_pathfinder.CanMoveFromCurrent(_rb.position, next))
            {
                _path = null;
                _repathTimer = 0f;
                return;
            }
            AdvancePathIfReached(next);
            _rb.MovePosition(next);
        }

        private void DoAttack(float dist, Vector2 toPlayer)
        {
            if (_type == EnemyType.Chaser)
            {
                if (dist <= _stats.AttackRange * 1.1f)
                {
                    var ph = _player.GetComponent<ThatGameJam.Player.PlayerController>().Health;
                    ph.TakeDamage(_stats.Damage);
                }
            }
            else
            {
                Projectile.Spawn(Projectile.OwnerSide.Enemy, transform.position,
                    toPlayer.normalized, _stats.ProjectileSpeed, _stats.Damage, 3f,
                    new Color(1f, 0.4f, 0.8f));
            }
        }
    }
}
