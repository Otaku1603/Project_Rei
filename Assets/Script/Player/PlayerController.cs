using System.Collections.Generic;
using UnityEngine;
using ThatGameJam.Art;
using ThatGameJam.Combat;
using ThatGameJam.Core;
using ThatGameJam.Data;

namespace ThatGameJam.Player
{
    public enum AttackMode { Ranged, Melee }

    /// <summary>
    /// 玩家：WASD 移动、鼠标瞄准、远程投射物 / 近战扇形（AttackMode）、
    /// Shift 切换、Space 方向闪避（无敌帧 + 冷却）。俯视角 2D 平面。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public sealed class PlayerController : MonoBehaviour, IPlayerEcsAgent
    {
        public Health Health { get; private set; }
        public AttackMode Mode
        {
            get
            {
                if (TryGetEcsState(out EcsPlayerStateComponent state))
                {
                    return state.AttackMode == EcsAttackMode.Melee
                        ? AttackMode.Melee
                        : AttackMode.Ranged;
                }

                return _legacyMode;
            }
        }
        public Entity EcsEntity { get; private set; } = Entity.Null;
        public PlayerWeaponPlaceholderComponent WeaponPlaceholder { get; private set; }

        public float DodgeCooldownRemaining
        {
            get
            {
                if (TryGetEcsState(out EcsPlayerStateComponent state))
                {
                    return Mathf.Max(0f, state.DodgeCooldownRemaining);
                }

                return Mathf.Max(0f, _dodgeCooldownEnd - Time.time);
            }
        }

        public bool DodgeReady
        {
            get
            {
                if (TryGetEcsState(out EcsPlayerStateComponent state))
                {
                    return state.DodgeCooldownRemaining <= 0f && !state.IsDodging;
                }

                return DodgeCooldownRemaining <= 0f && !_dodging;
            }
        }

        public System.Action<AttackMode> OnModeChanged;

        private GameConfig _cfg;
        private Rigidbody2D _rb;
        private Camera _cam;
        private Animator _animator;
        private SpriteRenderer _characterRenderer;
        private AnimationClip _roleAttackClip;
        private Sprite _idleSprite;
        private bool _walkingAnimation;
        private float _attackAnimationEnd;

        private float _attackTimer;
        private bool _dodging;
        private Vector2 _dodgeDir;
        private float _dodgeStartTime;
        private float _dodgeCooldownEnd;
        private Vector2 _moveInput;
        private Vector2 _aimDir = Vector2.right;
        private AttackMode _legacyMode = AttackMode.Ranged;
        private EcsAttackMode _lastNotifiedEcsMode = EcsAttackMode.Ranged;

        private EcsWorldContext _ecsContext;
        private bool _ecsDriven;
        private readonly List<Entity> _enemyEntities = new List<Entity>(16);

        /// <summary>
        /// 将玩家注册到本局 ECS World。注册只做一次，允许控制器继续使用
        /// 原有 Init API，因此编辑器测试和旧场景调用方式都保持兼容。
        /// </summary>
        public void BindEcs(EcsWorldContext context)
        {
            if (_ecsDriven || context == null)
            {
                return;
            }

            _ecsContext = context;
            EcsEntity = context.RegisterActor(this, EcsActorKind.Player,
                transform.position);
            if (_cfg != null)
            {
                BindEcsComponents();
            }
            _ecsDriven = true;

            if (Health != null)
            {
                Health.BindEcs(context, EcsEntity);
            }
        }

        public void Init(GameConfig cfg, Sprite characterSprite = null,
            Sprite rangedWeaponSprite = null, Sprite meleeWeaponSprite = null)
        {
            _cfg = cfg;
            _cam = Camera.main;
            if (_cam == null)
            {
                var camGo = new GameObject("Main Camera");
                _cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
                _cam.orthographic = true;
                _cam.orthographicSize = 8f;
                _cam.transform.position = new Vector3(0, 0, -10);
            }
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            Health = GetComponent<Health>();
            if (Health == null)
            {
                Health = gameObject.AddComponent<Health>();
            }

            if (_ecsContext != null)
            {
                Health.BindEcs(_ecsContext, EcsEntity);
            }
            Health.Setup(cfg.PlayerMaxHp);
            Health.OnDamageTaken -= PlayDamageSound;
            Health.OnDamageTaken += PlayDamageSound;
            if (_ecsContext != null)
            {
                BindEcsComponents();
            }
            var sr = GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                foreach (SpriteRenderer candidate
                         in GetComponentsInChildren<SpriteRenderer>())
                {
                    if (WeaponPlaceholder == null ||
                        candidate != WeaponPlaceholder.Renderer)
                    {
                        sr = candidate;
                        break;
                    }
                }
            }
            if (sr != null)
            {
                _characterRenderer = sr;
                if (characterSprite != null) sr.sprite = characterSprite;
                sr.color = characterSprite != null ? Color.white : Color.cyan;
                NormalizeCharacterVisual(sr);
            }
            EnsureWeaponPlaceholder(rangedWeaponSprite, meleeWeaponSprite);
        }

        /// <summary>
        /// Applies the shared character controller and the supplied walk/attack art
        /// after the runtime player object has been created.
        /// </summary>
        public void ApplyArt(GameArtLibrary art)
        {
            if (art == null || art.CharacterAnimatorController == null)
            {
                return;
            }

            _animator = GetComponent<Animator>();
            if (_animator == null)
            {
                _animator = gameObject.AddComponent<Animator>();
            }

            _animator.runtimeAnimatorController = art.CharacterAnimatorController;
            _animator.enabled = true;
            _roleAttackClip = art.RoleAttack;
            _idleSprite = art.PlayerIdle;
            _walkingAnimation = false;
            _attackAnimationEnd = 0f;

            SpriteRenderer renderer = GetComponent<SpriteRenderer>();
            _characterRenderer = renderer;
            if (renderer != null && art.PlayerIdle != null)
            {
                renderer.sprite = art.PlayerIdle;
                renderer.color = Color.white;
                NormalizeCharacterVisual(renderer);
            }

            _animator.Play("RoleWalK", 0, 0f);
            _animator.Update(0f);
            _animator.speed = 0f;
        }

        /// <summary>
        /// 未接入 ECS 的兼容逻辑入口。正式运行时输入由 PlayerInputSystem
        /// 采集，状态和攻击分别由 PlayerStateSystem、PlayerAttackSystem 处理。
        /// </summary>
        private void RunLegacyUpdate(float deltaTime)
        {
            if (Health == null || Health.IsDead) return;
            _ecsContext?.SetPosition(EcsEntity, transform.position);
            var game = ThatGameJam.Game.GameManager.Instance;
            var legacyGame = game;
            if (game != null && game.State != ThatGameJam.Game.GameManager.GameState.Playing)
                return;

            // 键盘输入
            _moveInput = ReadKeyboardMoveInput();

            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return; // 无摄像机时本帧跳过瞄准，不崩溃
            Vector2 mouseWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
            UpdateFacingFromMouse(mouseWorld.x);
            Vector2 toMouse = mouseWorld - (Vector2)transform.position;
            if (toMouse.sqrMagnitude > 0.001f) _aimDir = toMouse.normalized;
            WeaponPlaceholder?.SetAimDirection(_aimDir);

            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                _legacyMode = _legacyMode == AttackMode.Ranged
                    ? AttackMode.Melee
                    : AttackMode.Ranged;
                WeaponPlaceholder?.SetAttackMode(_legacyMode);
                OnModeChanged?.Invoke(_legacyMode);
                legacyGame?.SkillRuntime?.OnModeChanged(legacyGame, this,
                    _legacyMode == AttackMode.Melee ? EcsAttackMode.Melee : EcsAttackMode.Ranged,
                    _legacyMode == AttackMode.Melee ? EcsAttackMode.Ranged : EcsAttackMode.Melee);
            }

            var gm = game;
            float dodgeCd = _cfg.DodgeCooldown * (gm != null ? gm.DodgeCooldownMul : 1f);

            if (Input.GetKeyDown(KeyCode.Space) && DodgeReady && _moveInput.sqrMagnitude > 0f)
            {
                _dodging = true;
                _dodgeDir = _moveInput;
                _dodgeStartTime = Time.time;
                _dodgeCooldownEnd = Time.time + dodgeCd;
                PlayDodgeSound();
            }

            // 闪避无敌窗口（0.05 - 0.21s）
            if (_dodging)
            {
                float t = Time.time - _dodgeStartTime;
                Health.Invincible = t >= _cfg.DodgeIFramesStart && t <= _cfg.DodgeIFramesEnd;
                if (t >= _cfg.DodgeDuration)
                {
                    _dodging = false;
                    Health.Invincible = false;
                    legacyGame?.SkillRuntime?.OnDodgeFinished(legacyGame, this);
                }
            }

            // 攻击（按住连发）
            _attackTimer -= deltaTime;
            if (Input.GetMouseButton(0) && _attackTimer <= 0f && !_dodging)
            {
                PlayAttackAnimation();
                if (Mode == AttackMode.Ranged)
                {
                    AudioManager.Instance?.PlayPlayerAttack(EcsAttackMode.Ranged);
                    float dmg = _cfg.RangedDamage * (gm != null ? gm.RangedDamageMul : 1f);
                    Vector2 spawnPosition = FindRangedSpawnPosition(
                        transform.position, _aimDir);
                    Projectile.Spawn(Projectile.OwnerSide.Player,
                        spawnPosition, _aimDir,
                        _cfg.ProjectileSpeed, dmg, _cfg.ProjectileLifetime,
                        Color.yellow, mode: EcsAttackMode.Ranged);
                    _attackTimer = _cfg.RangedAttackInterval;
                }
                else
                {
                    AudioManager.Instance?.PlayPlayerAttack(EcsAttackMode.Melee);
                    float dmg = _cfg.MeleeDamage * (gm != null ? gm.MeleeDamageMul : 1f);
                    MeleeAttack(dmg);
                    _attackTimer = _cfg.MeleeAttackInterval;
                }
            }
        }

        /// <summary>兼容未接入 ECS 的独立场景，同时避免运行时重复更新。</summary>
        private void Update()
        {
            UpdateVisualAnimation();
            if (!_ecsDriven)
            {
                RunLegacyUpdate(Time.deltaTime);
            }
        }

        private void UpdateVisualAnimation()
        {
            if (_animator == null || !_animator.enabled)
            {
                return;
            }

            if (_attackAnimationEnd > Time.time)
            {
                return;
            }

            bool attackFinished = _attackAnimationEnd > 0f;
            _attackAnimationEnd = 0f;
            bool walking = _moveInput.sqrMagnitude > 0.001f;
            if (attackFinished || walking != _walkingAnimation)
            {
                _walkingAnimation = walking;
                _animator.speed = walking ? 1f : 0f;
                _animator.Play("RoleWalK", 0, 0f);
                _animator.Update(0f);
                if (!walking && _idleSprite != null)
                {
                    GetComponent<SpriteRenderer>().sprite = _idleSprite;
                }
            }
        }

        /// <summary>
        /// 角色素材默认朝向左侧。根据鼠标在角色左侧还是右侧翻转 Sprite，
        /// 避免改变碰撞体、武器瞄准和整体缩放。鼠标正好在角色正上方或正下方时
        /// 保留上一次朝向。
        /// </summary>
        private void UpdateFacingFromMouse(float mouseWorldX)
        {
            float horizontal = mouseWorldX - transform.position.x;
            if (Mathf.Abs(horizontal) <= 0.001f)
            {
                return;
            }

            if (_characterRenderer == null)
            {
                _characterRenderer = GetComponent<SpriteRenderer>();
            }

            if (_characterRenderer != null)
            {
                _characterRenderer.flipX = horizontal > 0f;
            }
        }

        private static Vector2 ReadKeyboardMoveInput()
        {
            float horizontal = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            {
                horizontal -= 1f;
            }
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            {
                horizontal += 1f;
            }

            float vertical = 0f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
            {
                vertical -= 1f;
            }
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
            {
                vertical += 1f;
            }

            return new Vector2(horizontal, vertical).normalized;
        }

        private void PlayAttackAnimation()
        {
            if (_animator == null || !_animator.enabled)
            {
                return;
            }

            _animator.speed = 1f;
            _animator.Play("RoleAttack", 0, 0f);
            float duration = _roleAttackClip == null ? 0.2f : _roleAttackClip.length;
            _attackAnimationEnd = Time.time + Mathf.Max(0.08f, duration);
        }

        private void NormalizeCharacterVisual(SpriteRenderer renderer)
        {
            if (renderer == null || renderer.sprite == null ||
                renderer.sprite == PlaceholderSprite.Square)
            {
                return;
            }

            float visualHeight = Mathf.Max(0.01f, renderer.sprite.bounds.size.y);
            float scale = 1.65f / visualHeight;
            transform.localScale = Vector3.one * scale;

            CircleCollider2D circle = GetComponent<CircleCollider2D>();
            if (circle != null)
            {
                circle.radius = 0.38f / scale;
            }
        }

        /// <summary>未接入 ECS 的兼容物理位移入口。</summary>
        private void RunLegacyFixedUpdate(float fixedDeltaTime)
        {
            if (Health == null || Health.IsDead) return;
            var game = ThatGameJam.Game.GameManager.Instance;
            if (game != null && game.State != ThatGameJam.Game.GameManager.GameState.Playing)
                return;
            if (_dodging)
            {
                float speed = _cfg.DodgeDistance / _cfg.DodgeDuration;
                Vector2 nextPosition = _rb.position + _dodgeDir * speed * fixedDeltaTime;
                _rb.MovePosition(nextPosition);
                _ecsContext?.SetPosition(EcsEntity, nextPosition);
            }
            else
            {
                float spd = _cfg.PlayerMoveSpeed * (game != null ? game.MoveSpeedMul : 1f);
                Vector2 nextPosition = _rb.position + _moveInput * spd * fixedDeltaTime;
                _rb.MovePosition(nextPosition);
                _ecsContext?.SetPosition(EcsEntity, nextPosition);
            }
        }

        /// <summary>兼容未接入 ECS 的独立场景。</summary>
        private void FixedUpdate()
        {
            if (!_ecsDriven)
            {
                RunLegacyFixedUpdate(Time.fixedDeltaTime);
            }
        }

        private void MeleeAttack(float damage)
        {
            MeleeAttack(damage, _cfg.MeleeRange, _cfg.MeleeArcDegrees);
        }

        /// <summary>
        /// 执行一次近战适配。攻击距离和扇形角度由 ECS 玩家参数组件传入，
        /// 这样运行时判定不会重新从 MonoBehaviour 配置读取数值。
        /// </summary>
        private void MeleeAttack(float damage, float meleeRange, float meleeArcDegrees)
        {
            // 前向扇形判定：半径 + 角度内敌人各结算一次伤害
            float halfArc = meleeArcDegrees * 0.5f;
            float aimAngle = Mathf.Atan2(_aimDir.y, _aimDir.x) * Mathf.Rad2Deg;

            // 挥砍视觉占位：在扇形方向画一个短暂亮区
            SpawnMeleeFlash(aimAngle, meleeRange);

            Vector2 attackerPosition = transform.position;
            if (_ecsContext != null &&
                _ecsContext.TryGetPosition(EcsEntity, out Vector2 ecsPosition))
            {
                attackerPosition = ecsPosition;
            }

            // 战斗目标优先从 ECS 的 Enemy 实体池查询。没有 ECS World 时才回退到
            // Unity 查询，这样 PlayerController 仍可在单独的测试场景中工作。
            if (_ecsContext != null)
            {
                _ecsContext.CollectEntities(EcsActorKind.Enemy, _enemyEntities);
                for (int index = 0; index < _enemyEntities.Count; index++)
                {
                    Entity entity = _enemyEntities[index];
                    if (!_ecsContext.World.IsAlive(entity) ||
                        !_ecsContext.TryGetAgent(entity, out IEcsActorAgent agent))
                    {
                        continue;
                    }

                    var enemy = agent as ThatGameJam.Enemy.EnemyController;
                    if (enemy == null || enemy.Health == null || enemy.Health.IsDead ||
                        !_ecsContext.TryGetPosition(entity, out Vector2 enemyPosition))
                    {
                        continue;
                    }

                    ApplyMeleeDamage(enemy, attackerPosition, enemyPosition, aimAngle,
                        halfArc, damage, meleeRange);
                }

                return;
            }

            foreach (ThatGameJam.Enemy.EnemyController enemy
                     in FindObjectsOfType<ThatGameJam.Enemy.EnemyController>())
            {
                if (enemy == null || enemy.Health == null || enemy.Health.IsDead)
                {
                    continue;
                }

                ApplyMeleeDamage(enemy, attackerPosition, enemy.transform.position, aimAngle,
                    halfArc, damage, meleeRange);
            }
        }

        private void ApplyMeleeDamage(ThatGameJam.Enemy.EnemyController enemy,
            Vector2 attackerPosition, Vector2 enemyPosition, float aimAngle,
            float halfArc, float damage, float meleeRange)
        {
            Vector2 to = enemyPosition - attackerPosition;
            if (to.magnitude > meleeRange)
            {
                return;
            }

            float enemyAngle = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(aimAngle, enemyAngle)) <= halfArc)
            {
                ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
                game?.SkillRuntime?.OnAttackHit(game, this, EcsAttackMode.Melee, enemy,
                    damage, enemyPosition);
                enemy.Health.TakeDamage(damage);
            }
        }

        /// <summary>近战挥砍占位视觉：一个朝瞄准方向的短暂半透明扇形（用拉伸方块近似）。</summary>
        private void SpawnMeleeFlash(float aimAngle, float meleeRange)
        {
            var go = new GameObject("MeleeFlash");
            float rad = aimAngle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            go.transform.position = transform.position + (Vector3)(dir * meleeRange * 0.6f);
            go.transform.rotation = Quaternion.Euler(0, 0, aimAngle);
            go.transform.localScale = new Vector3(meleeRange, meleeRange * 0.6f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            sr.color = new Color(1f, 0.85f, 0.3f, 0.55f);
            Destroy(go, 0.12f);
        }

        /// <summary>
        /// 将配置转换为 ECS 组件。配置只在实体创建时读取，之后玩家系统只
        /// 访问结构化数据，不再从 MonoBehaviour 取数值。
        /// </summary>
        private void BindEcsComponents()
        {
            if (_ecsContext == null || !_ecsContext.World.IsAlive(EcsEntity) || _cfg == null)
            {
                return;
            }

            _ecsContext.BindPlayer(EcsEntity, new EcsPlayerStatsComponent
            {
                MaximumHitPoints = _cfg.PlayerMaxHp,
                MoveSpeed = _cfg.PlayerMoveSpeed,
                RangedDamage = _cfg.RangedDamage,
                RangedAttackInterval = _cfg.RangedAttackInterval,
                ProjectileSpeed = _cfg.ProjectileSpeed,
                ProjectileLifetime = _cfg.ProjectileLifetime,
                MeleeDamage = _cfg.MeleeDamage,
                MeleeAttackInterval = _cfg.MeleeAttackInterval,
                MeleeRange = _cfg.MeleeRange,
                MeleeArcDegrees = _cfg.MeleeArcDegrees,
                DodgeDistance = _cfg.DodgeDistance,
                DodgeDuration = _cfg.DodgeDuration,
                DodgeIFramesStart = _cfg.DodgeIFramesStart,
                DodgeIFramesEnd = _cfg.DodgeIFramesEnd,
                DodgeCooldown = _cfg.DodgeCooldown,
            });
        }

        /// <summary>
        /// ECS 输入系统的 Unity 适配器。这里只采集输入并写入组件，不执行
        /// 攻击、闪避或移动逻辑。
        /// </summary>
        public void CaptureEcsInput(EcsWorldContext context, Entity entity)
        {
            if (context == null || !context.World.IsAlive(entity))
            {
                return;
            }

            // 攻击系统读取上一物理步实际落点，包含墙体阻挡后的结果。
            if (_rb != null) context.SetPosition(entity, _rb.position);

            EcsPlayerInputComponent input = new EcsPlayerInputComponent
            {
                MoveDirection = ReadKeyboardMoveInput(),
                AimDirection = Vector2.right,
                InputAvailable = false,
                AttackHeld = false,
                ToggleModeRequested = false,
                DodgeRequested = false,
            };

            if (_cam == null)
            {
                _cam = Camera.main;
            }

            if (_cam != null)
            {
                Vector2 mouseWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
                UpdateFacingFromMouse(mouseWorld.x);
                Vector2 toMouse = mouseWorld - (Vector2)transform.position;
                if (toMouse.sqrMagnitude > 0.001f)
                {
                    _aimDir = toMouse.normalized;
                }

                input.AimDirection = _aimDir;
                input.InputAvailable = true;
                input.AttackHeld = Input.GetMouseButton(0);
                input.ToggleModeRequested = Input.GetKeyDown(KeyCode.LeftShift) ||
                    Input.GetKeyDown(KeyCode.RightShift);
                input.DodgeRequested = Input.GetKeyDown(KeyCode.Space);
            }

            _moveInput = input.MoveDirection;
            WeaponPlaceholder?.SetAimDirection(_aimDir);
            context.World.Add(entity, in input);
        }

        /// <summary>把 ECS 形态切换通知转发给旧 UI/事件监听器。</summary>
        public void NotifyEcsModeChanged(EcsAttackMode mode)
        {
            EcsAttackMode previous = _lastNotifiedEcsMode;
            _lastNotifiedEcsMode = mode;
            AttackMode attackMode = mode == EcsAttackMode.Melee
                ? AttackMode.Melee
                : AttackMode.Ranged;
            WeaponPlaceholder?.SetAttackMode(attackMode);
            OnModeChanged?.Invoke(attackMode);
            ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
            game?.SkillRuntime?.OnModeChanged(game, this, mode, previous);
        }

        public void NotifyEcsDodgeStarted()
        {
            PlayDodgeSound();
        }

        public void NotifyEcsDodgeFinished()
        {
            ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
            game?.SkillRuntime?.OnDodgeFinished(game, this);
        }

        public void SetEcsInvincible(bool value)
        {
            if (Health != null)
            {
                Health.Invincible = value;
            }
        }

        /// <summary>
        /// ECS 攻击系统的 Unity 适配器。伤害、冷却和目标查询已经在 ECS 系统
        /// 中决定，这里只生成投射物或执行近战表现/命中检测。
        /// </summary>
        public void ExecuteEcsAttack(EcsPlayerStatsComponent stats, EcsAttackMode mode,
            Vector2 aimDirection, float damage)
        {
            if (Health == null || Health.IsDead)
            {
                return;
            }

            _aimDir = aimDirection.sqrMagnitude > 0.0001f
                ? aimDirection.normalized
                : Vector2.right;
            WeaponPlaceholder?.SetAimDirection(_aimDir);
            PlayAttackAnimation();
            AudioManager.Instance?.PlayPlayerAttack(mode);

            EcsPlayerModifierComponent modifiers = EcsPlayerModifierComponent.Default;
            if (_ecsContext != null && _ecsContext.World.IsAlive(EcsEntity) &&
                _ecsContext.World.TryGet(EcsEntity,
                    out EcsPlayerModifierComponent storedModifiers))
            {
                modifiers = storedModifiers;
            }
            ThatGameJam.Game.GameManager game = ThatGameJam.Game.GameManager.Instance;
            game?.SkillRuntime?.OnAttackFired(game, this, mode, _aimDir, damage);

            if (mode == EcsAttackMode.Ranged)
            {
                Vector2 spawnPosition = FindRangedSpawnPosition(transform.position,
                    _aimDir);
                Projectile.Spawn(Projectile.OwnerSide.Player,
                    spawnPosition, _aimDir,
                    stats.ProjectileSpeed, damage, stats.ProjectileLifetime,
                    Color.yellow,
                    mode: EcsAttackMode.Ranged,
                    maxTargets: 1 + Mathf.Max(0, modifiers.RangedAdditionalTargets),
                    subsequentDamageMultiplier: modifiers.RangedSubsequentDamageMultiplier);
            }
            else
            {
                MeleeAttack(damage, stats.MeleeRange * modifiers.MeleeRangeMultiplier,
                    stats.MeleeArcDegrees);
                game?.SkillRuntime?.ConsumeMeleeRangeBuff();
            }
        }

        public void SpawnSkillProjectile(Vector2 direction, float damage, int maxTargets,
            float subsequentDamageMultiplier)
        {
            if (_cfg == null || Health == null || Health.IsDead)
                return;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Vector2 spawnPosition = FindRangedSpawnPosition(transform.position, direction);
            Projectile.Spawn(Projectile.OwnerSide.Player, spawnPosition, direction,
                _cfg.ProjectileSpeed, damage, _cfg.ProjectileLifetime, Color.yellow,
                mode: EcsAttackMode.Ranged, maxTargets: Mathf.Max(1, maxTargets),
                subsequentDamageMultiplier: subsequentDamageMultiplier,
                countsAsAttack: false);
        }

        /// <summary>
        /// Finds a projectile origin that does not start inside room geometry.
        /// The player's transform is authoritative because Rigidbody2D may have
        /// been blocked by a wall after the ECS movement target was recorded.
        /// </summary>
        public static Vector2 ResolveRangedSpawnPosition(Vector2 playerPosition,
            Vector2 aimDirection, Vector2 bodyExtents, LayerMask wallMask)
        {
            if (aimDirection.sqrMagnitude <= 0.0001f)
            {
                aimDirection = Vector2.right;
            }
            aimDirection.Normalize();

            float bodyRadius = Mathf.Max(bodyExtents.x, bodyExtents.y);
            float preferredOffset = Mathf.Max(0.6f, bodyRadius + 0.12f);
            float clearance = Mathf.Max(0.6f, bodyRadius + 0.08f);
            Collider2D[] hits = new Collider2D[16];
            float[] offsets = { preferredOffset, bodyRadius + 0.04f, 0.18f };
            for (int index = 0; index < offsets.Length; index++)
            {
                Vector2 candidate = playerPosition + aimDirection * offsets[index];
                int hitCount = Physics2D.OverlapCircleNonAlloc(candidate, clearance,
                    hits, wallMask);
                bool blocked = false;
                for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
                {
                    Collider2D hit = hits[hitIndex];
                    if (hit == null || hit.isTrigger ||
                        hit.GetComponentInParent<
                            ThatGameJam.Enemy.EnemyController>() != null ||
                        hit.GetComponentInParent<PlayerController>() != null ||
                        hit.GetComponentInParent<Health>() != null)
                    {
                        continue;
                    }

                    blocked = true;
                    break;
                }

                if (!blocked)
                {
                    return candidate;
                }
            }

            // A wall directly in front of the player is a valid blocking shot.
            // Starting at the body prevents the projectile from clipping through.
            return playerPosition;
        }

        private Vector2 FindRangedSpawnPosition(Vector2 playerPosition,
            Vector2 aimDirection)
        {
            return ResolveRangedSpawnPosition(playerPosition, aimDirection,
                GetBodyWorldExtents(), Physics2D.AllLayers);
        }

        private Vector2 GetBodyWorldExtents()
        {
            Collider2D body = GetComponent<Collider2D>();
            if (body == null)
            {
                return Vector2.zero;
            }

            Vector2 scale = transform.lossyScale;
            if (body is CircleCollider2D circle)
            {
                float radius = circle.radius * Mathf.Max(Mathf.Abs(scale.x),
                    Mathf.Abs(scale.y));
                return Vector2.one * radius;
            }
            if (body is CapsuleCollider2D capsule)
            {
                return new Vector2(capsule.size.x * Mathf.Abs(scale.x),
                    capsule.size.y * Mathf.Abs(scale.y)) * 0.5f;
            }
            if (body is BoxCollider2D box)
            {
                return new Vector2(box.size.x * Mathf.Abs(scale.x),
                    box.size.y * Mathf.Abs(scale.y)) * 0.5f;
            }

            return body.bounds.extents;
        }

        /// <summary>ECS 移动系统的 Rigidbody2D 适配器。</summary>
        public void ApplyEcsMovement(Vector2 nextPosition)
        {
            if (_rb == null || Health == null || Health.IsDead)
            {
                return;
            }

            // ECS 给出本步的目标位置。用本步增量从实际刚体位置出发，
            // 避免墙角阻挡后把未完成的位移累积到下一步。
            if (_ecsContext != null &&
                _ecsContext.TryGetPosition(EcsEntity, out Vector2 logicalPosition))
            {
                nextPosition = _rb.position + (nextPosition - logicalPosition);
            }
            _rb.MovePosition(nextPosition);
            _ecsContext?.SetPosition(EcsEntity, nextPosition);
        }

        /// <summary>IEcsActorAgent：把逻辑坐标同步到玩家视图。</summary>
        public void ApplyEcsPosition(Vector2 position)
        {
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            if (_rb != null)
            {
                _rb.position = position;
            }
        }

        /// <summary>玩家通常由 GameManager 清理；该入口用于 ECS 生命周期兜底。</summary>
        public void DestroyFromEcs()
        {
            if (gameObject == null)
            {
                return;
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

        private void OnDestroy()
        {
            if (Health != null)
            {
                Health.OnDamageTaken -= PlayDamageSound;
            }

            if (_ecsContext != null && EcsEntity != Entity.Null)
            {
                _ecsContext.Unregister(EcsEntity);
                EcsEntity = Entity.Null;
            }
        }

        private void PlayDamageSound() => AudioManager.Instance?.PlayPlayerDamaged();

        private void PlayDodgeSound() => AudioManager.Instance?.PlayPlayerDodge();

        /// <summary>
        /// 创建或接管玩家的武器占位子物体。武器渲染器与主角渲染器分离，
        /// 后续替换正式素材时不会影响角色本体的颜色、缩放或碰撞体。
        /// </summary>
        private void EnsureWeaponPlaceholder(Sprite rangedWeaponSprite = null,
            Sprite meleeWeaponSprite = null)
        {
            Transform weaponTransform = transform.Find("Weapon_Placeholder");
            if (weaponTransform == null)
            {
                var weaponObject = new GameObject("Weapon_Placeholder");
                weaponTransform = weaponObject.transform;
                weaponTransform.SetParent(transform, false);
            }

            SpriteRenderer existingRenderer = weaponTransform.GetComponent<SpriteRenderer>();
            Sprite existingSprite = existingRenderer != null ? existingRenderer.sprite : null;
            Color existingColor = existingRenderer != null
                ? existingRenderer.color
                : new Color(1f, 0.68f, 0.18f);

            WeaponPlaceholder = weaponTransform.GetComponent<PlayerWeaponPlaceholderComponent>();
            if (WeaponPlaceholder == null)
            {
                WeaponPlaceholder = weaponTransform.gameObject.AddComponent<
                    PlayerWeaponPlaceholderComponent>();
            }

            // Body sprites have different pixels-per-unit. Preserve the weapon's
            // world size and aim offset when the actor root is normalized.
            float inverseBodyScale = 1f / Mathf.Max(0.001f, transform.lossyScale.x);
            WeaponPlaceholder.Initialize(rangedWeaponSprite, meleeWeaponSprite,
                new Vector2(0.34f, 0.09f) * inverseBodyScale,
                0.45f * inverseBodyScale);

            // 如果未来改成预制体并提前配置了正式 Sprite，则保留该素材；
            // 当前运行时创建的子物体没有 Sprite，才使用方块占位。
            if (existingSprite != null && rangedWeaponSprite == null &&
                meleeWeaponSprite == null)
            {
                WeaponPlaceholder.ReplaceSprite(existingSprite);
                WeaponPlaceholder.SetColor(existingColor);
            }
        }

        private bool TryGetEcsState(out EcsPlayerStateComponent state)
        {
            if (_ecsContext != null && _ecsContext.World.IsAlive(EcsEntity) &&
                _ecsContext.World.TryGet(EcsEntity, out state))
            {
                return true;
            }

            state = default;
            return false;
        }
    }
}
