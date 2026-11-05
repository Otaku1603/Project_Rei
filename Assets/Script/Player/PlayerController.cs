using UnityEngine;
using ThatGameJam.Combat;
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
    public sealed class PlayerController : MonoBehaviour
    {
        public Health Health { get; private set; }
        public AttackMode Mode { get; private set; } = AttackMode.Ranged;

        public float DodgeCooldownRemaining => Mathf.Max(0f, _dodgeCooldownEnd - Time.time);
        public bool DodgeReady => DodgeCooldownRemaining <= 0f && !_dodging;

        public System.Action<AttackMode> OnModeChanged;

        private GameConfig _cfg;
        private Rigidbody2D _rb;
        private Camera _cam;

        private float _attackTimer;
        private bool _dodging;
        private Vector2 _dodgeDir;
        private float _dodgeStartTime;
        private float _dodgeCooldownEnd;
        private Vector2 _moveInput;
        private Vector2 _aimDir = Vector2.right;

        public void Init(GameConfig cfg)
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
            Health = gameObject.AddComponent<Health>();
            Health.Setup(cfg.PlayerMaxHp);
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = Color.cyan;
        }

        private void Update()
        {
            if (Health == null || Health.IsDead) return;
            var game = ThatGameJam.Game.GameManager.Instance;
            if (game != null && game.State != ThatGameJam.Game.GameManager.GameState.Playing)
                return;

            // 输入
            _moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).normalized;

            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return; // 无摄像机时本帧跳过瞄准，不崩溃
            Vector2 mouseWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 toMouse = mouseWorld - (Vector2)transform.position;
            if (toMouse.sqrMagnitude > 0.001f) _aimDir = toMouse.normalized;

            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                Mode = Mode == AttackMode.Ranged ? AttackMode.Melee : AttackMode.Ranged;
                OnModeChanged?.Invoke(Mode);
            }

            var gm = game;
            float dodgeCd = _cfg.DodgeCooldown * (gm != null ? gm.DodgeCooldownMul : 1f);

            if (Input.GetKeyDown(KeyCode.Space) && DodgeReady && _moveInput.sqrMagnitude > 0f)
            {
                _dodging = true;
                _dodgeDir = _moveInput;
                _dodgeStartTime = Time.time;
                _dodgeCooldownEnd = Time.time + dodgeCd;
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
                }
            }

            // 攻击（按住连发）
            _attackTimer -= Time.deltaTime;
            if (Input.GetMouseButton(0) && _attackTimer <= 0f && !_dodging)
            {
                if (Mode == AttackMode.Ranged)
                {
                    float dmg = _cfg.RangedDamage * (gm != null ? gm.RangedDamageMul : 1f);
                    Projectile.Spawn(Projectile.OwnerSide.Player,
                        transform.position + (Vector3)(_aimDir * 0.6f), _aimDir,
                        _cfg.ProjectileSpeed, dmg, _cfg.ProjectileLifetime,
                        Color.yellow);
                    _attackTimer = _cfg.RangedAttackInterval;
                }
                else
                {
                    float dmg = _cfg.MeleeDamage * (gm != null ? gm.MeleeDamageMul : 1f);
                    MeleeAttack(dmg);
                    _attackTimer = _cfg.MeleeAttackInterval;
                }
            }
        }

        private void FixedUpdate()
        {
            if (Health == null || Health.IsDead) return;
            var game = ThatGameJam.Game.GameManager.Instance;
            if (game != null && game.State != ThatGameJam.Game.GameManager.GameState.Playing)
                return;
            if (_dodging)
            {
                float speed = _cfg.DodgeDistance / _cfg.DodgeDuration;
                _rb.MovePosition(_rb.position + _dodgeDir * speed * Time.fixedDeltaTime);
            }
            else
            {
                float spd = _cfg.PlayerMoveSpeed * (game != null ? game.MoveSpeedMul : 1f);
                _rb.MovePosition(_rb.position + _moveInput * spd * Time.fixedDeltaTime);
            }
        }

        private void MeleeAttack(float damage)
        {
            // 前向扇形判定：半径 + 角度内敌人各结算一次伤害
            float halfArc = _cfg.MeleeArcDegrees * 0.5f;
            float aimAngle = Mathf.Atan2(_aimDir.y, _aimDir.x) * Mathf.Rad2Deg;

            // 挥砍视觉占位：在扇形方向画一个短暂亮区
            SpawnMeleeFlash(aimAngle);

            var enemies = FindObjectsOfType<ThatGameJam.Enemy.EnemyController>();
            foreach (var e in enemies)
            {
                if (e.Health.IsDead) continue;
                Vector2 to = (Vector2)e.transform.position - (Vector2)transform.position;
                if (to.magnitude > _cfg.MeleeRange) continue;
                float ang = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(aimAngle, ang)) <= halfArc)
                {
                    e.Health.TakeDamage(damage);
                }
            }
        }

        /// <summary>近战挥砍占位视觉：一个朝瞄准方向的短暂半透明扇形（用拉伸方块近似）。</summary>
        private void SpawnMeleeFlash(float aimAngle)
        {
            var go = new GameObject("MeleeFlash");
            float rad = aimAngle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            go.transform.position = transform.position + (Vector3)(dir * _cfg.MeleeRange * 0.6f);
            go.transform.rotation = Quaternion.Euler(0, 0, aimAngle);
            go.transform.localScale = new Vector3(_cfg.MeleeRange, _cfg.MeleeRange * 0.6f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            sr.color = new Color(1f, 0.85f, 0.3f, 0.55f);
            Destroy(go, 0.12f);
        }
    }
}
