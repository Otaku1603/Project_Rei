using UnityEngine;

namespace ThatGameJam.Combat
{
    /// <summary>占位投射物：直线飞行、生命周期、命中带 Health 的目标。</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Projectile : MonoBehaviour
    {
        public enum OwnerSide { Player, Enemy }

        private OwnerSide _owner;
        private float _speed;
        private float _damage;
        private float _life;
        private Vector2 _dir;

        public static Projectile Spawn(OwnerSide owner, Vector2 pos, Vector2 dir,
            float speed, float damage, float lifetime, Color color, float radius = 0.15f)
        {
            var go = new GameObject();
            go.name = owner + "Projectile";
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * radius * 2f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprite.Square;
            sr.color = color;
            var col = go.AddComponent<CircleCollider2D>();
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
            return p;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _life -= dt;
            if (_life <= 0f) { Destroy(gameObject); return; }
            transform.position += (Vector3)(_dir * _speed * dt);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // 撞墙（非玩家、非敌人的实体碰撞体）即销毁，修复"子弹穿墙"
            bool hitWall = other.GetComponentInParent<ThatGameJam.Enemy.EnemyController>() == null
                && other.GetComponentInParent<ThatGameJam.Player.PlayerController>() == null;
            if (hitWall)
            {
                Destroy(gameObject);
                return;
            }

            if (_owner == OwnerSide.Player)
            {
                var e = other.GetComponentInParent<ThatGameJam.Enemy.EnemyController>();
                if (e != null)
                {
                    e.Health.TakeDamage(_damage);
                    Destroy(gameObject);
                }
            }
            else
            {
                var pc = other.GetComponentInParent<ThatGameJam.Player.PlayerController>();
                if (pc != null)
                {
                    pc.Health.TakeDamage(_damage);
                    Destroy(gameObject);
                }
            }
        }
    }
}
