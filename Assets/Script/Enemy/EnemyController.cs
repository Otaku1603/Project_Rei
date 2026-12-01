using UnityEngine;
using ThatGameJam.Art;
using ThatGameJam.Combat;
using ThatGameJam.Core;
using ThatGameJam.Data;

namespace ThatGameJam.Enemy
{
    /// <summary>
    /// 四种敌人原型的 Unity 适配器：ENM-01 书本文具远程、ENM-02 学生近战、
    /// ENM-03 老师精英混合、ENM-04 家长 BOSS。状态机由 ECS 系统推进：
    /// 追踪/定位 → 预警 → 有效攻击 → 后摇 → 重新追踪。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public sealed class EnemyController : MonoBehaviour, IEnemyEcsAgent
    {
        private enum State { Chasing, Windup, Attacking, Recovering }

        public Health Health { get; private set; }
        public System.Action<EnemyController> OnDied;
        public Entity EcsEntity { get; private set; } = Entity.Null;

        private EnemyType _type;
        private EnemyStats _stats;
        public string DisplayName => string.IsNullOrEmpty(_stats.DisplayName)
            ? _type.ToString() : _stats.DisplayName;
        public int Tier => _stats.Tier;
        private Transform _player;
        private Rigidbody2D _rb;
        private SpriteRenderer _renderer;
        private Animator _animator;
        private AnimationClip _attackClip;
        private float _attackAnimationEnd;
        private bool _hasArtVisual;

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

        private EcsWorldContext _ecsContext;
        private bool _ecsDriven;

        // 攻击预警是 Unity 表现适配，不参与伤害计算。预警的类型、位置和
        // 持续时间由 EcsEnemyAttackComponent 决定，这里只负责绘制占位图形。
        private GameObject _warningObject;
        private SpriteRenderer _warningRenderer;
        private LineRenderer _warningRing;
        private LineRenderer[] _warningLineBands;
        private float _warningStartTime;
        private float _warningEndTime;
        private float _warningImpactEndTime;
        private Vector3 _warningBaseScale;
        private bool _warningFollowsEnemy;
        private bool _warningUsesLine;
        private float _warningProgress;
        private Vector2 _warningTargetPosition;
        private EcsEnemyAttackComponent _warningAttack;

        // Greybox silhouette pieces keep the two basic enemy identities readable
        // while the final art is still unavailable. They are children of the
        // controller, so the ECS movement and collision footprint stay unchanged.
        private Transform[] _floatingFragments;
        private Vector3[] _fragmentBasePositions;
        private Transform[] _studentEyes;
        private SpriteRenderer[] _studentEyeRenderers;
        private Transform _bossCore;

        private static readonly Color BookStationeryColor =
            new Color(0.96f, 0.78f, 0.22f);
        private static readonly Color StudentColor =
            new Color(0.11f, 0.13f, 0.2f);
        private static readonly Color TeacherColor =
            new Color(0.35f, 0.68f, 0.95f);
        private static readonly Color ParentBossColor =
            new Color(0.54f, 0.16f, 0.72f);

        public void SetPathfinder(ThatGameJam.Rooms.Pathfinder pf)
        {
            _pathfinder = pf;
            _path = null;
            _hasPathTarget = false;
            _repathTimer = 0f;
        }

        /// <summary>
        /// 将敌人注册到本局 ECS World。敌人的寻路数据仍由房间提供，但更新
        /// 时机统一交给 EcsWorldContext 中的 EnemyBehaviorSystem 和
        /// EnemyMovementSystem。
        /// </summary>
        public void BindEcs(EcsWorldContext context)
        {
            if (_ecsDriven || context == null)
            {
                return;
            }

            _ecsContext = context;
            EcsEntity = context.RegisterActor(this, EcsActorKind.Enemy,
                transform.position);
            BindEcsComponents();
            _ecsDriven = true;

            if (Health != null)
            {
                Health.BindEcs(context, EcsEntity);
            }
        }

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

        /// <summary>Deterministic movement probe for wall avoidance acceptance.</summary>
        public void SetSimulationTargetForTest(Vector2 target)
        {
            _simulationTarget = target;
        }

        public void SimulateStepForTest(float deltaTime)
        {
            if (_pathfinder == null || _rb == null) return;
            Vector2 next = GetNextPathPosition(_simulationTarget,
                _simulationTarget - _rb.position, _stats.MoveSpeed, deltaTime);
            _rb.position = next;
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            _ecsContext?.SetPosition(EcsEntity, next);
        }

        public static EnemyController Create(EnemyType type, EnemyStats stats, Vector2 pos, Transform player)
        {
            var go = new GameObject();
            GameArtLibrary art = GameArtLibrary.Load();
            // 纯 2D 对象：直接加 2D 组件，避免 CreatePrimitive 3D 碰撞体
            // 在物理回调里销毁导致 Unity 报错。
            var sr = go.AddComponent<SpriteRenderer>();
            Sprite idleSprite = art == null ? null : art.GetEnemyIdle(type);
            sr.sprite = idleSprite != null
                ? idleSprite
                : ThatGameJam.Combat.PlaceholderSprite.Square;
            go.name = string.IsNullOrEmpty(stats.EnemyId)
                ? type.ToString()
                : $"{stats.EnemyId}_{stats.DisplayName}";
            go.transform.position = pos;
            float collisionRadius = Mathf.Max(0.2f, stats.CollisionRadius);
            go.transform.localScale = Vector3.one;
            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = collisionRadius;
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
            c._renderer.color = idleSprite != null ? Color.white : c.GetDefaultColor();
            if (!c.ApplyArtVisuals(art, idleSprite, collisionRadius))
            {
                go.transform.localScale = Vector3.one * collisionRadius * 2f;
                collider.radius = 0.5f;
                c.BuildGreyboxVisuals();
            }
            c.Health = go.AddComponent<Health>();
            c.Health.Setup(stats.MaxHp);
            EcsWorldContext ecsContext = ThatGameJam.Game.GameManager.Instance == null
                ? null
                : ThatGameJam.Game.GameManager.Instance.EcsRuntime;
            c.BindEcs(ecsContext);
            c.Health.DamageModifier = amount =>
            {
                ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
                return game == null || game.SkillRuntime == null
                    ? amount
                    : game.SkillRuntime.ModifyEnemyIncomingDamage(c, amount);
            };
            c.Health.OnDamageTaken += c.OnDamageTaken;
            c.Health.OnDied += c.Die;
            c._pathfinder = null;
            return c;
        }

        private bool ApplyArtVisuals(GameArtLibrary art, Sprite idleSprite,
            float collisionRadius)
        {
            if (art == null || idleSprite == null ||
                art.CharacterAnimatorController == null)
            {
                return false;
            }

            _hasArtVisual = true;
            _attackClip = art.GetEnemyAttack(_type);
            _animator = GetComponent<Animator>();
            if (_animator == null)
            {
                _animator = gameObject.AddComponent<Animator>();
            }

            _animator.runtimeAnimatorController = art.CharacterAnimatorController;
            _animator.enabled = false;
            _renderer.sprite = idleSprite;
            _renderer.color = Color.white;
            _renderer.flipX = false;

            float targetHeight;
            switch (_type)
            {
                case EnemyType.BookStationeryRanged:
                    targetHeight = 1.7f;
                    break;
                case EnemyType.TeacherElite:
                    targetHeight = 2.35f;
                    break;
                case EnemyType.ParentBoss:
                    targetHeight = 2.35f;
                    break;
                default:
                    targetHeight = 1.55f;
                    break;
            }

            float spriteHeight = Mathf.Max(0.01f, idleSprite.bounds.size.y);
            float scale = targetHeight / spriteHeight;
            transform.localScale = Vector3.one * scale;

            CircleCollider2D circle = GetComponent<CircleCollider2D>();
            if (circle != null)
            {
                circle.radius = collisionRadius / scale;
            }

            return true;
        }

        private void PlayAttackAnimation(float duration)
        {
            if (!_hasArtVisual || _animator == null ||
                _animator.runtimeAnimatorController == null)
            {
                return;
            }

            _animator.enabled = true;
            duration = Mathf.Max(0.08f, duration);
            _animator.speed = _attackClip == null ? 1f : _attackClip.length / duration;
            _animator.Play(GameArtLibrary.Load().GetEnemyAttackState(_type), 0, 0f);
            _attackAnimationEnd = Time.time + duration;
        }

        private void StopAttackAnimation()
        {
            if (!_hasArtVisual || _animator == null)
            {
                return;
            }

            _animator.enabled = false;
            _animator.speed = 1f;
            _attackAnimationEnd = 0f;
            if (_renderer != null)
            {
                GameArtLibrary art = GameArtLibrary.Load();
                _renderer.sprite = art == null ? _renderer.sprite : art.GetEnemyIdle(_type);
                _renderer.color = Color.white;
            }
        }

        private SpriteRenderer CreateGreyboxPart(string objectName, Color color,
            Vector3 localPosition, Vector3 localScale, int sortingOrder)
        {
            GameObject part = new GameObject(objectName);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        /// <summary>
        /// Builds the two basic silhouettes from geometric pieces. ENM-01 reads as
        /// a loose cloud of paper and stationery, while ENM-02 reads as a dark
        /// uniform silhouette with two fluorescent eyes.
        /// </summary>
        private void BuildGreyboxVisuals()
        {
            if (_type == EnemyType.BookStationeryRanged)
            {
                _fragmentBasePositions = new[]
                {
                    new Vector3(-0.26f, 0.08f, 0f),
                    new Vector3(0.22f, 0.18f, -0.01f),
                    new Vector3(0.03f, -0.24f, -0.02f),
                };
                _floatingFragments = new Transform[_fragmentBasePositions.Length];
                Color[] fragmentColors =
                {
                    new Color(1f, 0.9f, 0.4f),
                    new Color(1f, 0.68f, 0.24f),
                    new Color(0.98f, 0.96f, 0.72f),
                };
                Vector3[] fragmentScales =
                {
                    new Vector3(0.46f, 0.18f, 1f),
                    new Vector3(0.3f, 0.28f, 1f),
                    new Vector3(0.22f, 0.42f, 1f),
                };

                for (int index = 0; index < _floatingFragments.Length; index++)
                {
                    SpriteRenderer fragment = CreateGreyboxPart("PaperFragment_" + index,
                        fragmentColors[index], _fragmentBasePositions[index],
                        fragmentScales[index], 1);
                    _floatingFragments[index] = fragment.transform;
                }
                return;
            }

            if (_type == EnemyType.TeacherElite)
            {
                CreateGreyboxPart("SuitShadow", new Color(0.045f, 0.06f, 0.085f),
                    new Vector3(0f, -0.03f, -0.01f),
                    new Vector3(0.84f, 1.35f, 1f), 1);
                CreateGreyboxPart("Tie", new Color(0.22f, 0.28f, 0.35f),
                    new Vector3(0f, 0.05f, -0.03f),
                    new Vector3(0.13f, 0.62f, 1f), 2);
                CreateGreyboxPart("CaneBlade", new Color(0.86f, 0.1f, 0.14f),
                    new Vector3(0.45f, 0.12f, -0.04f),
                    new Vector3(0.08f, 1.05f, 1f), 3);
                return;
            }

            if (_type == EnemyType.ParentBoss)
            {
                CreateGreyboxPart("ParentMass", new Color(0.055f, 0.035f, 0.075f),
                    new Vector3(0f, -0.04f, -0.02f),
                    new Vector3(1.25f, 1.55f, 1f), 1);
                SpriteRenderer core = CreateGreyboxPart("ParentCore",
                    new Color(0.92f, 0.08f, 0.15f, 0.9f),
                    new Vector3(0f, 0.18f, -0.03f),
                    new Vector3(0.28f, 0.28f, 1f), 3);
                _bossCore = core.transform;
                return;
            }

            if (_type != EnemyType.StudentMelee)
            {
                return;
            }

            CreateGreyboxPart("UniformShadow", new Color(0.06f, 0.08f, 0.13f),
                new Vector3(0f, -0.02f, -0.01f),
                new Vector3(0.82f, 1.12f, 1f), 1);
            _studentEyes = new Transform[2];
            _studentEyeRenderers = new SpriteRenderer[2];
            Vector3[] eyePositions =
            {
                new Vector3(-0.16f, 0.18f, -0.03f),
                new Vector3(0.16f, 0.18f, -0.03f),
            };
            for (int index = 0; index < _studentEyes.Length; index++)
            {
                SpriteRenderer eye = CreateGreyboxPart("FluorescentEye_" + index,
                    new Color(1f, 0.08f, 0.12f, 0.98f), eyePositions[index],
                    new Vector3(0.11f, 0.07f, 1f), 2);
                _studentEyes[index] = eye.transform;
                _studentEyeRenderers[index] = eye;
            }
        }

        private void UpdateGreyboxVisuals()
        {
            if (_floatingFragments != null)
            {
                for (int index = 0; index < _floatingFragments.Length; index++)
                {
                    Transform fragment = _floatingFragments[index];
                    if (fragment == null) continue;
                    float phase = Time.time * (1.7f + index * 0.22f) + index * 1.9f;
                    Vector3 basePosition = _fragmentBasePositions[index];
                    fragment.localPosition = basePosition + new Vector3(
                        Mathf.Sin(phase) * 0.06f,
                        Mathf.Cos(phase * 0.83f) * 0.06f,
                        0f);
                    fragment.localRotation = Quaternion.Euler(0f, 0f,
                        Mathf.Sin(phase * 0.7f) * 14f);
                }
            }

            if (_studentEyeRenderers != null)
            {
                float alpha = Mathf.Lerp(0.72f, 1f,
                    0.5f + 0.5f * Mathf.Sin(Time.time * 7f));
                for (int index = 0; index < _studentEyeRenderers.Length; index++)
                {
                    SpriteRenderer eye = _studentEyeRenderers[index];
                    if (eye == null) continue;
                    Color color = eye.color;
                    color.a = alpha;
                    eye.color = color;
                }
            }

            if (_bossCore != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.08f;
                _bossCore.localScale = new Vector3(0.28f, 0.28f, 1f) * pulse;
            }
        }

        private void Die()
        {
            // 先从 ECS 移除，避免死亡回调触发下一波后，旧实体仍被系统查询。
            if (_ecsContext != null && EcsEntity != Entity.Null)
            {
                _ecsContext.Unregister(EcsEntity);
                EcsEntity = Entity.Null;
            }

            ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
            AudioManager.Instance?.PlayEnemyDeath();
            if (game != null)
            {
                game.SkillRuntime?.OnEnemyKilled(game, game.Player, this);
                game.CountKill();
            }
            OnDied?.Invoke(this);

            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDamageTaken()
        {
            AudioManager.Instance?.PlayEnemyDamaged();
        }

        public void ApplySkillKnockback(Vector2 direction, float distance)
        {
            if (_rb == null || Health == null || Health.IsDead || distance <= 0f)
                return;
            if (direction.sqrMagnitude <= 0.0001f)
                return;
            direction.Normalize();
            MoveWithPath(_rb.position + direction * distance, direction,
                Mathf.Max(1f, distance), 1f);
        }

        /// <summary>
        /// 未接入 ECS 的兼容状态机入口。正式运行时由 EnemyBehaviorSystem
        /// 读取 EcsEnemyStateComponent 执行同等状态转换。
        /// </summary>
        private void RunLegacyUpdate(float deltaTime)
        {
            if (_player == null || Health.IsDead) return;
            _ecsContext?.SetPosition(EcsEntity, transform.position);
            Vector2 toPlayer = (Vector2)_player.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;

            switch (_state)
            {
                case State.Chasing:
                    _attackTimer -= deltaTime;
                    if (dist <= _stats.AttackRange && _attackTimer <= 0f)
                    {
                        _state = State.Windup;
                        _stateEnd = Time.time + _stats.AttackWindup;
                        EcsEnemyAttackComponent warningAttack = SelectLegacyAttack(
                            CreateEcsStatsComponent(), dist);
                        SetEcsAttackWarning(true, warningAttack,
                            _player != null ? (Vector2)_player.position :
                            (Vector2)transform.position);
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
                        SetEcsAttackWarning(false);
                    }
                    break;
                case State.Recovering:
                    if (Time.time >= _stateEnd) _state = State.Chasing;
                    break;
            }
        }

        /// <summary>兼容未注册 ECS 的独立测试对象。</summary>
        private void Update()
        {
            if (_rb != null) _ecsContext?.SetPosition(EcsEntity, _rb.position);
            UpdateGreyboxVisuals();
            UpdateAttackWarningVisual();
            if (_attackAnimationEnd > 0f && Time.time >= _attackAnimationEnd)
            {
                StopAttackAnimation();
            }
            if (!_ecsDriven)
            {
                RunLegacyUpdate(Time.deltaTime);
            }
        }

        /// <summary>
        /// 未接入 ECS 的兼容寻路入口。正式运行时由 EnemyMovementSystem
        /// 把组件数据转换为 MoveEcsWithPath 命令。
        /// </summary>
        private void RunLegacyFixedUpdate(float fixedDeltaTime)
        {
            if (_player == null || Health.IsDead || _state != State.Chasing) return;
            Vector2 toPlayer = (Vector2)_player.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = toPlayer.normalized;

            // 远程、精英和 BOSS 保持优选距离带；学生直接压向玩家。
            bool keepPreferredDistance = _type == EnemyType.BookStationeryRanged ||
                _type == EnemyType.TeacherElite || _type == EnemyType.ParentBoss;
            if (keepPreferredDistance)
            {
                if (dist > _stats.PreferredMaxRange)
                    MoveWithPath(_player.position, dir, _stats.MoveSpeed, fixedDeltaTime);
                else if (dist < _stats.PreferredMinRange)
                {
                    float retreatDistance = Mathf.Max(1f, _stats.PreferredMinRange - dist);
                    MoveWithPath(_rb.position - dir * retreatDistance, -dir,
                        _stats.MoveSpeed, fixedDeltaTime);
                }
            }
            else
            {
                if (dist > _stats.AttackRange * 0.9f)
                    MoveWithPath(_player.position, dir, _stats.MoveSpeed, fixedDeltaTime);
            }
        }

        /// <summary>兼容未注册 ECS 的独立测试对象。</summary>
        private void FixedUpdate()
        {
            if (!_ecsDriven)
            {
                RunLegacyFixedUpdate(Time.fixedDeltaTime);
            }
        }

        /// <summary>沿 A* 路径移动；只有目标段清晰时才允许直线兜底。</summary>
        private void MoveWithPath(Vector2 target, Vector2 fallbackDirection,
            float moveSpeed, float fixedDeltaTime)
        {
            Vector2 current = _rb.position;
            Vector2 next = GetNextPathPosition(target, fallbackDirection, moveSpeed,
                fixedDeltaTime);
            UpdateFacingFromMovement(next - current);
            _rb.MovePosition(next);
            _ecsContext?.SetPosition(EcsEntity, next);
        }

        /// <summary>
        /// 敌人素材默认朝向左侧；根据实际横向位移翻转 Sprite。垂直移动或
        /// 被墙体阻挡时保留上一次朝向，避免敌人原地抖动时来回翻面。
        /// </summary>
        private void UpdateFacingFromMovement(Vector2 movement)
        {
            if (_renderer == null || Mathf.Abs(movement.x) <= 0.0001f)
            {
                return;
            }

            _renderer.flipX = movement.x > 0f;
        }

        private Vector2 GetNextPathPosition(Vector2 target, Vector2 fallbackDirection,
            float moveSpeed, float fixedDeltaTime)
        {
            Vector2 current = _rb.position;
            float step = Mathf.Max(0f, moveSpeed * fixedDeltaTime);
            fallbackDirection = fallbackDirection.sqrMagnitude > 0.0001f
                ? fallbackDirection.normalized
                : Vector2.zero;

            if (_pathfinder == null)
                return current + fallbackDirection * step;

            // 已到达被墙体截断的终点时保留路径，目标变化后再刷新。
            _repathTimer = Mathf.Max(0f, _repathTimer - fixedDeltaTime);
            bool pathFinished = _path != null && _pathIndex >= _path.Count;
            float targetChange = Vector2.Distance(_lastPathTarget, target);
            bool targetMoved = targetChange > 0.6f ||
                (pathFinished && targetChange > 0.08f);
            if (!_hasPathTarget ||
                (_repathTimer <= 0f && (_path == null || targetMoved)))
            {
                _path = _pathfinder.Find(current, target);
                _pathIndex = 0;
                _repathTimer = 0.25f;
                _lastPathTarget = target;
                _hasPathTarget = true;
            }

            if (_path != null)
            {
                // 路点只能在刚体实际到达后跳过，不能用预期位移提前确认。
                while (_pathIndex < _path.Count &&
                       Vector2.Distance(current, _path[_pathIndex]) <= 0.04f)
                    _pathIndex++;
            }

            if (_path == null || _pathIndex >= _path.Count) return current;

            Vector2 waypoint = _path[_pathIndex];
            Vector2 next = Vector2.MoveTowards(current, waypoint, step);
            if (!_pathfinder.CanMoveFromCurrent(current, next))
            {
                _path = null;
                _repathTimer = 0.25f;
                return current;
            }
            return next;
        }

        private void DoAttack(float dist, Vector2 toPlayer)
        {
            EcsEnemyStatsComponent stats = CreateEcsStatsComponent();
            EcsEnemyAttackComponent attack = SelectLegacyAttack(stats, dist);
            Vector2 targetPosition = _player != null
                ? (Vector2)_player.position
                : (Vector2)transform.position + toPlayer;
            ExecuteEcsAttack(stats, attack, dist, toPlayer, targetPosition);
        }

        /// <summary>
        /// 旧版独立场景的攻击入口。正式运行时由 ECS EnemyBehaviorSystem 调用
        /// 带攻击档案的重载；保留这个签名可以兼容原有测试和外部脚本。
        /// </summary>
        public void ExecuteEcsAttack(EcsEnemyStatsComponent stats, float dist,
            Vector2 toTarget)
        {
            ExecuteEcsAttack(stats, SelectLegacyAttack(stats, dist), dist, toTarget,
                _player != null ? (Vector2)_player.position :
                (Vector2)transform.position + toTarget);
        }

        /// <summary>
        /// ECS 敌人行为系统的 Unity 适配器。攻击类型、伤害、预警时间和弹道
        /// 参数均由 ECS 攻击组件传入；这里仅处理 Health、Projectile、Sprite
        /// 等引擎边界操作，攻击选择仍由 EnemyBehaviorSystem 决定。
        /// </summary>
        public void ExecuteEcsAttack(EcsEnemyStatsComponent stats,
            EcsEnemyAttackComponent attack, float dist, Vector2 toTarget,
            Vector2 targetPosition)
        {
            ThatGameJam.Player.PlayerController player = _player == null
                ? null
                : _player.GetComponent<ThatGameJam.Player.PlayerController>();
            if (player == null || player.Health == null || player.Health.IsDead)
            {
                return;
            }

            AudioManager.Instance?.PlayEnemyAttack(stats.Kind);

            Vector2 lockedTargetDelta = targetPosition - (Vector2)transform.position;
            Vector2 direction = toTarget.sqrMagnitude > 0.0001f
                ? toTarget.normalized
                : lockedTargetDelta.normalized;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = Vector2.right;
            }

            Vector2 enemyPosition = transform.position;
            if (_ecsContext != null &&
                _ecsContext.TryGetPosition(EcsEntity, out Vector2 ecsPosition))
            {
                enemyPosition = ecsPosition;
            }

            switch (attack.AttackKind)
            {
                case EcsEnemyAttackKind.MeleeRange:
                    if (dist <= attack.EffectiveRange + 0.1f)
                    {
                        player.Health.TakeDamage(attack.Damage);
                    }
                    break;

                case EcsEnemyAttackKind.DirectProjectile:
                    Projectile.Spawn(Projectile.OwnerSide.Enemy,
                        enemyPosition + direction * Mathf.Max(0.25f, _stats.CollisionRadius),
                        direction, Mathf.Max(0.1f, attack.ProjectileSpeed),
                        attack.Damage, Mathf.Max(0.1f, attack.ProjectileLifetime),
                        new Color(1f, 0.86f, 0.25f),
                        Mathf.Max(0.08f, attack.ProjectileRadius),
                        sprite: _type == EnemyType.BookStationeryRanged &&
                            GameArtLibrary.Load() != null
                                ? GameArtLibrary.Load().BookProjectile
                                : null,
                        visualSize: 0.75f);
                    break;

                case EcsEnemyAttackKind.PiercingLine:
                case EcsEnemyAttackKind.BossPiercingLine:
                    if (IsPointOnMultiAttackLines(enemyPosition, direction,
                        player.transform.position, attack.EffectiveRange))
                    {
                        player.Health.TakeDamage(attack.Damage);
                    }
                    break;

                case EcsEnemyAttackKind.BossShadowWave:
                    ShowShadowWaveImpact(attack, enemyPosition);
                    if (Vector2.Distance(enemyPosition, player.transform.position) <=
                        attack.EffectiveRange)
                    {
                        player.Health.TakeDamage(attack.Damage);
                    }
                    break;

                case EcsEnemyAttackKind.BossHomingFire:
                    SpawnBossHomingVolley(player, attack, enemyPosition, direction);
                    break;
            }
        }

        private void SpawnBossHomingVolley(
            ThatGameJam.Player.PlayerController player,
            EcsEnemyAttackComponent attack, Vector2 enemyPosition,
            Vector2 direction)
        {
            const int projectileCount = 3;
            float spread = Mathf.Max(6f, attack.ProjectileSpreadDegrees);
            float baseAngle = Mathf.Atan2(direction.y, direction.x) *
                Mathf.Rad2Deg;
            for (int index = 0; index < projectileCount; index++)
            {
                float normalized = projectileCount == 1
                    ? 0f
                    : index / (float)(projectileCount - 1) - 0.5f;
                float angle = (baseAngle + normalized * spread) * Mathf.Deg2Rad;
                Vector2 projectileDirection = new Vector2(
                    Mathf.Cos(angle), Mathf.Sin(angle));
                Projectile.Spawn(Projectile.OwnerSide.Enemy,
                    enemyPosition + projectileDirection *
                        Mathf.Max(0.55f, _stats.CollisionRadius),
                    projectileDirection, Mathf.Max(0.1f, attack.ProjectileSpeed),
                    attack.Damage, Mathf.Max(0.1f, attack.ProjectileLifetime),
                    new Color(0.78f, 0.2f, 1f),
                    Mathf.Max(0.1f, attack.ProjectileRadius),
                    homing: true, homingTurnSpeed: 1.5f);
            }
        }

        private bool IsPointOnAttackLine(Vector2 origin, Vector2 direction,
            Vector2 point, float range)
        {
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            direction.Normalize();
            Vector2 toPoint = point - origin;
            float projection = Vector2.Dot(toPoint, direction);
            if (projection < 0f || projection > range)
            {
                return false;
            }

            Vector2 closestPoint = origin + direction * projection;
            float hitWidth = Mathf.Max(0.35f, _stats.CollisionRadius * 0.75f);
            return Vector2.Distance(point, closestPoint) <= hitWidth;
        }

        private bool IsPointOnMultiAttackLines(Vector2 origin, Vector2 direction,
            Vector2 point, float range)
        {
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            float spacing = Mathf.Max(1f, _stats.CollisionRadius * 1.8f);
            for (int index = -1; index <= 1; index++)
            {
                Vector2 lineOrigin = origin + perpendicular * spacing * index;
                if (IsPointOnAttackLine(lineOrigin, direction, point, range))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>切换旧版预警入口，保留给独立测试对象。</summary>
        public void SetEcsAttackWarning(bool enabled)
        {
            SetEcsAttackWarning(enabled, ConvertAttack(GetPrimaryAttack()),
                _player != null ? (Vector2)_player.position : (Vector2)transform.position);
        }

        /// <summary>
        /// ECS 预警适配器。预警物体只负责占位显示，伤害判定仍由 ECS 的
        /// EnemyBehaviorSystem 在攻击状态中触发，避免“看见了但没有判定”的分叉。
        /// </summary>
        public void SetEcsAttackWarning(bool enabled, EcsEnemyAttackComponent attack,
            Vector2 targetPosition)
        {
            if (_renderer == null)
            {
                return;
            }

            if (!enabled)
            {
                _renderer.color = _hasArtVisual ? Color.white : GetDefaultColor();
                // ECS 在前摇结束的下一帧结算范围伤害，色块持续到命中高亮结束。
                if (attack.AttackKind == EcsEnemyAttackKind.BossShadowWave &&
                    _warningObject != null && _warningObject.activeSelf)
                {
                    return;
                }
                ClearAttackWarning();
                return;
            }

            ShowAttackWarning(attack, targetPosition);
            AudioManager.Instance?.PlayEnemyAttackWarning();
        }

        private void ShowAttackWarning(EcsEnemyAttackComponent attack, Vector2 targetPosition)
        {
            _renderer.color = Color.white;
            EnsureAttackWarningObject();
            _warningStartTime = Time.time;
            _warningImpactEndTime = 0f;
            _warningEndTime = Time.time + Mathf.Max(0.01f, attack.TelegraphDuration);
            _warningTargetPosition = targetPosition;
            _warningAttack = attack;
            _warningFollowsEnemy = attack.WarningKind ==
                    EcsEnemyWarningKind.MeleeCircle ||
                attack.WarningKind == EcsEnemyWarningKind.DirectionLine ||
                attack.WarningKind == EcsEnemyWarningKind.FullArena;
            _warningUsesLine = attack.WarningKind ==
                    EcsEnemyWarningKind.DirectionLine ||
                attack.WarningKind == EcsEnemyWarningKind.MultiLine;
            ConfigureAttackWarning(attack, targetPosition);
            // A single attack spans its windup and active window. Hiding the
            // warning at impact must not cancel the visible attack pose.
            if (_attackAnimationEnd <= Time.time)
            {
                PlayAttackAnimation(attack.TelegraphDuration + attack.ActiveDuration);
            }
        }

        private void EnsureAttackWarningObject()
        {
            if (_warningObject != null)
            {
                _warningObject.SetActive(true);
                return;
            }

            _warningObject = new GameObject("EnemyAttackWarning");
            _warningRenderer = _warningObject.AddComponent<SpriteRenderer>();
            _warningRenderer.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            _warningRenderer.sortingOrder = 2;

            // 近战预警使用真正的闭合环线。LineRenderer 与方块预警共用同一
            // GameObject，其他攻击类型仍沿用原来的几何占位表现。
            _warningRing = _warningObject.AddComponent<LineRenderer>();
            _warningRing.useWorldSpace = false;
            _warningRing.loop = false;
            _warningRing.startWidth = 0.045f;
            _warningRing.endWidth = 0.045f;
            _warningRing.sortingOrder = 3;
            Shader warningShader = Shader.Find("Sprites/Default");
            if (warningShader != null)
            {
                _warningRing.material = new Material(warningShader);
            }
            _warningRing.textureMode = LineTextureMode.Stretch;
            _warningRing.enabled = false;

            _warningLineBands = new LineRenderer[3];
            for (int index = 0; index < _warningLineBands.Length; index++)
            {
                GameObject bandObject = new GameObject("WarningLine_" + index);
                bandObject.transform.SetParent(_warningObject.transform, true);
                LineRenderer band = bandObject.AddComponent<LineRenderer>();
                band.useWorldSpace = true;
                band.loop = false;
                band.startWidth = 0.16f;
                band.endWidth = 0.16f;
                band.sortingOrder = 3;
                if (warningShader != null)
                {
                    band.material = new Material(warningShader);
                }
                band.textureMode = LineTextureMode.Stretch;
                band.startColor = new Color(1f, 0.08f, 0.12f, 0.8f);
                band.endColor = band.startColor;
                band.enabled = false;
                _warningLineBands[index] = band;
            }
        }

        /// <summary>
        /// 用色块绘制四种可读的灰盒预警：落点闪光、近战圆、方向红线和
        /// BOSS 全屏范围。正式特效到位后只需替换这个适配器，不改攻击系统。
        /// </summary>
        private void ConfigureAttackWarning(EcsEnemyAttackComponent attack,
            Vector2 targetPosition)
        {
            if (_warningObject == null || _warningRenderer == null)
            {
                return;
            }

            Transform warningTransform = _warningObject.transform;
            warningTransform.rotation = Quaternion.identity;
            warningTransform.position = transform.position;
            _warningRenderer.enabled = true;
            _warningRenderer.sprite = PlaceholderSprite.Square;
            _warningRenderer.sortingOrder = 2;
            if (_warningRing != null)
            {
                _warningRing.enabled = false;
                _warningRing.startWidth = 0.045f;
                _warningRing.endWidth = 0.045f;
            }
            SetWarningLineBandsProgress(0f, false);
            _warningUsesLine = false;

            Vector2 origin = transform.position;
            Vector2 direction = targetPosition - origin;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = Vector2.right;
            }
            direction.Normalize();

            float range = Mathf.Max(0.2f, attack.EffectiveRange);
            switch (attack.WarningKind)
            {
                case EcsEnemyWarningKind.FlashPoint:
                    warningTransform.position = targetPosition;
                    _warningBaseScale = new Vector3(0.36f, 0.36f, 1f);
                    _warningRenderer.color = new Color(1f, 1f, 1f, 0.75f);
                    break;

                case EcsEnemyWarningKind.MeleeCircle:
                    warningTransform.position = origin;
                    _warningBaseScale = new Vector3(range * 2f, range * 2f, 1f);
                    _warningRenderer.enabled = false;
                    if (_warningRing != null)
                    {
                        _warningRing.startColor = new Color(1f, 0.08f, 0.12f,
                            0.95f);
                        _warningRing.endColor = _warningRing.startColor;
                        _warningRing.enabled = true;
                        warningTransform.localScale = Vector3.one;
                        SetWarningRingProgress(0f);
                    }
                    break;

                case EcsEnemyWarningKind.DirectionLine:
                case EcsEnemyWarningKind.MultiLine:
                    _warningRenderer.enabled = false;
                    bool isMultiLine = attack.WarningKind ==
                        EcsEnemyWarningKind.MultiLine;
                    if (isMultiLine)
                    {
                        warningTransform.rotation = Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                        warningTransform.position = origin + direction *
                            range * 0.5f;
                        _warningBaseScale = new Vector3(range, 1f, 1f);
                        _warningUsesLine = true;
                        SetWarningLineBandsProgress(0f, true);
                        break;
                    }

                    if (_warningRing != null)
                    {
                        _warningRing.startColor = new Color(1f, 0.08f, 0.12f,
                            0.96f);
                        _warningRing.endColor = _warningRing.startColor;
                        _warningRing.enabled = true;
                        _warningBaseScale = new Vector3(range, 0.2f, 1f);
                        warningTransform.rotation = Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                        warningTransform.position = origin + direction *
                            range * 0.5f;
                        _warningUsesLine = true;
                        SetWarningLineProgress(0f);
                    }
                    break;

                case EcsEnemyWarningKind.FullArena:
                    // 地板在 z=1，角色在 z=0，让填色位于两者之间。
                    warningTransform.position = new Vector3(origin.x, origin.y, 0.1f);
                    _warningBaseScale = new Vector3(range * 2f,
                        range * 2f, 1f);
                    warningTransform.localScale = _warningBaseScale;
                    _warningRenderer.sprite = PlaceholderSprite.Circle;
                    _warningRenderer.sortingOrder = 0;
                    _warningRenderer.color = new Color(1f, 0.32f, 0.08f, 0.28f);
                    if (_warningRing != null)
                    {
                        _warningRing.startColor = new Color(1f, 0.4f, 0.08f, 1f);
                        _warningRing.endColor = _warningRing.startColor;
                        _warningRing.startWidth = 0.1f;
                        _warningRing.endWidth = 0.1f;
                        _warningRing.enabled = true;
                        SetWarningRingProgress(1f);
                    }
                    _warningObject.SetActive(true);
                    return;
            }

            warningTransform.localScale = _warningUsesLine
                ? new Vector3(range, 1f, 1f)
                : _warningBaseScale * 0.25f;
            _warningObject.SetActive(true);
        }

        /// <summary>
        /// 按预警进度绘制一段逐渐闭合的红色圆环。LineRenderer 使用单位圆，
        /// 实际半径由 warningTransform 的缩放决定，避免额外的纹理资源。
        /// </summary>
        private void SetWarningRingProgress(float progress)
        {
            if (_warningRing == null)
            {
                return;
            }

            progress = Mathf.Clamp01(progress);
            if (_warningUsesLine)
            {
                return;
            }

            const int maxSegments = 32;
            int pointCount = Mathf.Clamp(Mathf.CeilToInt(progress * maxSegments) + 1,
                2, maxSegments + 1);
            _warningRing.positionCount = pointCount;
            for (int index = 0; index < pointCount; index++)
            {
                float normalized = pointCount <= 1
                    ? 0f
                    : index / (float)(pointCount - 1);
                float angle = normalized * progress * Mathf.PI * 2f;
                _warningRing.SetPosition(index, new Vector3(
                    Mathf.Cos(angle) * 0.5f,
                    Mathf.Sin(angle) * 0.5f,
                    0f));
            }
        }

        private void UpdateAttackWarningVisual()
        {
            if (_warningObject == null || !_warningObject.activeSelf)
            {
                return;
            }

            if (_warningFollowsEnemy)
            {
                KeepWarningOnEnemy();
            }

            if (_warningImpactEndTime > 0f)
            {
                if (Time.time >= _warningImpactEndTime) ClearAttackWarning();
                return;
            }

            float duration = Mathf.Max(0.01f, _warningEndTime - _warningStartTime);
            float progress = Mathf.Clamp01((Time.time - _warningStartTime) / duration);
            _warningProgress = progress;
            if (_warningAttack.WarningKind == EcsEnemyWarningKind.FullArena)
            {
                // 完整圆形始终与实际半径一致，前摇只增强颜色，不缩小危险区。
                _warningObject.transform.localScale = _warningBaseScale;
                _warningRenderer.color = Color.Lerp(
                    new Color(1f, 0.32f, 0.08f, 0.28f),
                    new Color(1f, 0.12f, 0.03f, 0.48f), progress);
                return;
            }
            if (_warningUsesLine)
            {
                _warningObject.transform.localScale = new Vector3(
                    _warningBaseScale.x, 1f, 1f);
                if (_warningAttack.WarningKind == EcsEnemyWarningKind.MultiLine)
                {
                    SetWarningLineBandsProgress(progress, true);
                }
                else
                {
                    SetWarningLineProgress(progress);
                }
            }
            else
            {
                float scaleFactor = Mathf.Lerp(0.25f, 1f, progress);
                _warningObject.transform.localScale = _warningBaseScale * scaleFactor;
            }
            if (_warningRing != null && _warningRing.enabled &&
                _warningAttack.WarningKind != EcsEnemyWarningKind.MultiLine)
            {
                SetWarningRingProgress(progress);
            }
        }

        private void ShowShadowWaveImpact(EcsEnemyAttackComponent attack, Vector2 origin)
        {
            ShowAttackWarning(attack, origin);
            _warningObject.transform.position = new Vector3(origin.x, origin.y, 0.1f);
            _warningFollowsEnemy = false;
            _warningRenderer.color = new Color(1f, 0.08f, 0.02f, 0.65f);
            _warningImpactEndTime = Time.time + Mathf.Max(0.05f, attack.ActiveDuration);
        }

        private void SetWarningLineProgress(float progress)
        {
            if (_warningRing == null)
            {
                return;
            }

            progress = Mathf.Clamp01(progress);
            _warningRing.positionCount = 2;
            _warningRing.SetPosition(0, new Vector3(-0.5f, 0f, 0f));
            _warningRing.SetPosition(1, new Vector3(-0.5f + progress, 0f, 0f));
        }

        private void SetWarningLineBandsProgress(float progress, bool visible)
        {
            if (_warningLineBands == null)
            {
                return;
            }

            progress = Mathf.Clamp01(progress);
            float spacing = Mathf.Max(1f, _stats.CollisionRadius * 1.8f);
            for (int index = 0; index < _warningLineBands.Length; index++)
            {
                LineRenderer band = _warningLineBands[index];
                if (band == null)
                {
                    continue;
                }

                band.enabled = visible;
                if (!visible)
                {
                    continue;
                }

                float offset = (index - 1) * spacing;
                Vector3 forward = _warningObject.transform.right;
                Vector3 side = _warningObject.transform.up;
                Vector3 start = _warningObject.transform.position -
                    forward * _warningBaseScale.x * 0.5f + side * offset;
                band.positionCount = 2;
                band.SetPosition(0, start);
                band.SetPosition(1, start + forward * progress *
                    _warningBaseScale.x);
            }
        }

        private void KeepWarningOnEnemy()
        {
            if (_warningObject == null)
            {
                return;
            }

            Vector2 enemyPosition = transform.position;
            if (_ecsContext != null &&
                _ecsContext.TryGetPosition(EcsEntity, out Vector2 ecsPosition))
            {
                enemyPosition = ecsPosition;
            }

            if (_warningUsesLine)
            {
                Vector2 direction = _warningTargetPosition - enemyPosition;
                if (direction.sqrMagnitude <= 0.0001f)
                {
                    direction = _warningAttack.AttackKind ==
                        EcsEnemyAttackKind.DirectProjectile
                            ? Vector2.right
                            : Vector2.up;
                }
                direction.Normalize();
                float range = Mathf.Max(0.2f,
                    _warningAttack.EffectiveRange);
                _warningObject.transform.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                _warningObject.transform.position = enemyPosition +
                    direction * range * 0.5f;
                return;
            }

            _warningObject.transform.position = new Vector3(enemyPosition.x,
                enemyPosition.y, _warningObject.transform.position.z);
        }

        private void ClearAttackWarning()
        {
            _warningImpactEndTime = 0f;
            if (_renderer != null && !_hasArtVisual) _renderer.color = GetDefaultColor();
            if (_warningObject != null)
            {
                _warningObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            ClearAttackWarning();
            StopAttackAnimation();
        }

        /// <summary>把 ECS 移动命令交给原有 A* 与 Rigidbody2D 适配。</summary>
        public void MoveEcsWithPath(Entity enemyEntity, Vector2 target,
            Vector2 fallbackDirection, float moveSpeed, float deltaTime)
        {
            if (_rb == null || Health == null || Health.IsDead ||
                enemyEntity != EcsEntity)
            {
                return;
            }

            MoveWithPath(target, fallbackDirection, moveSpeed, deltaTime);
        }

        /// <summary>将配置转换为敌人的纯数据组件。</summary>
        private EcsEnemyStatsComponent CreateEcsStatsComponent()
        {
            EcsEnemyAttackComponent primaryAttack = ConvertAttack(GetPrimaryAttack());
            EcsEnemyAttackComponent secondaryAttack = ConvertAttack(_stats.SecondaryAttack);
            EcsEnemyAttackComponent tertiaryAttack = ConvertAttack(_stats.TertiaryAttack);

            return new EcsEnemyStatsComponent
            {
                Kind = ConvertEnemyKind(_type),
                CollisionRadius = Mathf.Max(0.1f, _stats.CollisionRadius),
                EarliestRoom = Mathf.Max(1, _stats.EarliestRoom),
                SpawnWeight = Mathf.Max(0, _stats.SpawnWeight),
                MaximumHitPoints = _stats.MaxHp,
                MoveSpeed = _stats.MoveSpeed,
                Damage = primaryAttack.Damage,
                AttackRange = primaryAttack.EffectiveRange,
                AttackInterval = primaryAttack.AttackInterval,
                AttackWindup = primaryAttack.TelegraphDuration,
                AttackRecover = primaryAttack.RecoveryDuration,
                KnockbackDistance = Mathf.Max(0f, _stats.KnockbackDistance),
                PreferredMinRange = _stats.PreferredMinRange,
                PreferredMaxRange = _stats.PreferredMaxRange,
                StrafeSpeedMultiplier = _type == EnemyType.BookStationeryRanged
                    ? 1.35f
                    : 1f,
                ChargeSpeedMultiplier = _type == EnemyType.StudentMelee
                    ? 2.8f
                    : 1f,
                ProjectileSpeed = primaryAttack.ProjectileSpeed,
                PrimaryAttack = primaryAttack,
                SecondaryAttack = secondaryAttack,
                TertiaryAttack = tertiaryAttack,
            };
        }

        private static EcsEnemyKind ConvertEnemyKind(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.BookStationeryRanged:
                    return EcsEnemyKind.BookStationeryRanged;
                case EnemyType.TeacherElite:
                    return EcsEnemyKind.TeacherElite;
                case EnemyType.ParentBoss:
                    return EcsEnemyKind.ParentBoss;
                default:
                    return EcsEnemyKind.StudentMelee;
            }
        }

        private EcsEnemyAttackComponent SelectLegacyAttack(EcsEnemyStatsComponent stats,
            float distance)
        {
            if (stats.Kind == EcsEnemyKind.ParentBoss && Health != null &&
                Health.Max > 0f)
            {
                float ratio = Health.Current / Health.Max;
                if (ratio <= 0.33f && stats.TertiaryAttack.IsConfigured)
                {
                    return stats.TertiaryAttack;
                }
                if (ratio <= 0.66f && stats.SecondaryAttack.IsConfigured)
                {
                    return stats.SecondaryAttack;
                }
            }

            if (stats.Kind == EcsEnemyKind.TeacherElite &&
                stats.SecondaryAttack.IsConfigured &&
                distance <= stats.SecondaryAttack.EffectiveRange)
            {
                return stats.SecondaryAttack;
            }

            return stats.PrimaryAttack;
        }

        private EnemyAttackConfig GetPrimaryAttack()
        {
            if (_stats.PrimaryAttack.IsConfigured)
            {
                return _stats.PrimaryAttack;
            }

            EnemyAttackType attackType = _type == EnemyType.BookStationeryRanged
                ? EnemyAttackType.DirectProjectile
                : EnemyAttackType.MeleeRange;
            EnemyWarningType warningType = attackType == EnemyAttackType.MeleeRange
                ? EnemyWarningType.MeleeCircle
                : EnemyWarningType.FlashPoint;
            return EnemyAttackConfig.Create("LEGACY", _stats.EnemyId, attackType,
                EnemyTargetRule.PlayerCurrentPosition, warningType,
                _stats.AttackRange, _stats.Damage, _stats.AttackInterval,
                _stats.AttackWindup, 0.1f, _stats.AttackRecover,
                _stats.ProjectileSpeed, 0.15f, 3f);
        }

        private static EcsEnemyAttackComponent ConvertAttack(EnemyAttackConfig attack)
        {
            if (!attack.IsConfigured)
            {
                return default;
            }

            EcsEnemyAttackKind attackKind;
            switch (attack.AttackType)
            {
                case EnemyAttackType.MeleeRange:
                    attackKind = EcsEnemyAttackKind.MeleeRange;
                    break;
                case EnemyAttackType.PiercingLine:
                    attackKind = EcsEnemyAttackKind.PiercingLine;
                    break;
                case EnemyAttackType.BossShadowWave:
                    attackKind = EcsEnemyAttackKind.BossShadowWave;
                    break;
                case EnemyAttackType.BossPiercingLine:
                    attackKind = EcsEnemyAttackKind.BossPiercingLine;
                    break;
                case EnemyAttackType.BossHomingFire:
                    attackKind = EcsEnemyAttackKind.BossHomingFire;
                    break;
                default:
                    attackKind = EcsEnemyAttackKind.DirectProjectile;
                    break;
            }

            EcsEnemyWarningKind warningKind;
            switch (attack.WarningType)
            {
                case EnemyWarningType.MeleeCircle:
                    warningKind = EcsEnemyWarningKind.MeleeCircle;
                    break;
                case EnemyWarningType.DirectionLine:
                    warningKind = EcsEnemyWarningKind.DirectionLine;
                    break;
                case EnemyWarningType.FullArena:
                    warningKind = EcsEnemyWarningKind.FullArena;
                    break;
                case EnemyWarningType.MultiLine:
                    warningKind = EcsEnemyWarningKind.MultiLine;
                    break;
                default:
                    warningKind = EcsEnemyWarningKind.FlashPoint;
                    break;
            }

            EcsEnemyTargetRule targetRule = attack.TargetRule ==
                EnemyTargetRule.PlayerLockedPosition
                ? EcsEnemyTargetRule.PlayerLockedPosition
                : EcsEnemyTargetRule.PlayerCurrentPosition;

            return new EcsEnemyAttackComponent
            {
                AttackConfigId = attack.AttackConfigId,
                AttackKind = attackKind,
                TargetRule = targetRule,
                WarningKind = warningKind,
                EffectiveRange = Mathf.Max(0f, attack.EffectiveRange),
                Damage = Mathf.Max(0f, attack.Damage),
                AttackInterval = Mathf.Max(0f, attack.AttackInterval),
                TelegraphDuration = Mathf.Max(0f, attack.TelegraphDuration),
                ActiveDuration = Mathf.Max(0f, attack.ActiveDuration),
                RecoveryDuration = Mathf.Max(0f, attack.RecoveryDuration),
                ProjectileSpeed = Mathf.Max(0f, attack.ProjectileSpeed),
                ProjectileRadius = Mathf.Max(0.01f, attack.ProjectileRadius),
                ProjectileLifetime = Mathf.Max(0.1f, attack.ProjectileLifetime),
                IsConfigured = true,
            };
        }

        private void BindEcsComponents()
        {
            if (_ecsContext == null || !_ecsContext.World.IsAlive(EcsEntity))
            {
                return;
            }

            _ecsContext.BindEnemy(EcsEntity, CreateEcsStatsComponent());
        }

        private Color GetDefaultColor()
        {
            switch (_type)
            {
                case EnemyType.BookStationeryRanged:
                    return BookStationeryColor;
                case EnemyType.TeacherElite:
                    return TeacherColor;
                case EnemyType.ParentBoss:
                    return ParentBossColor;
                default:
                    return StudentColor;
            }
        }

        /// <summary>IEcsActorAgent：敌人由自己的 Rigidbody2D 维护坐标。</summary>
        public void ApplyEcsPosition(Vector2 position)
        {
            UpdateFacingFromMovement(position - (Vector2)transform.position);
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            if (_rb != null)
            {
                _rb.position = position;
            }
        }

        /// <summary>由 ECS 生命周期系统提供的通用销毁入口。</summary>
        public void DestroyFromEcs()
        {
            if (gameObject == null)
            {
                return;
            }

            gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (_warningObject != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_warningObject);
                }
                else
                {
                    DestroyImmediate(_warningObject);
                }
            }

            if (_ecsContext != null && EcsEntity != Entity.Null)
            {
                _ecsContext.Unregister(EcsEntity);
                EcsEntity = Entity.Null;
            }
        }
    }
}
