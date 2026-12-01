using UnityEngine;
using ThatGameJam.Combat;

namespace ThatGameJam.Player
{
    /// <summary>
    /// Player weapon renderers that follow the current aim direction.
    ///
    /// This component handles presentation only. Attack behavior stays in the
    /// existing player and ECS systems.
    /// </summary>
    public sealed class PlayerWeaponPlaceholderComponent : MonoBehaviour
    {
        public SpriteRenderer Renderer { get; private set; }

        private float _forwardOffset;
        private float _artAngleOffset = -45f;
        private Sprite _rangedSprite;
        private Sprite _meleeSprite;
        private Vector2 _localSize = new Vector2(0.68f, 0.18f);
        private AttackMode _attackMode = AttackMode.Ranged;

        public void Initialize(Sprite rangedSprite, Sprite meleeSprite,
            Vector2 localSize, float forwardOffset)
        {
            Renderer = GetComponent<SpriteRenderer>();
            if (Renderer == null)
            {
                Renderer = gameObject.AddComponent<SpriteRenderer>();
            }

            _rangedSprite = rangedSprite;
            _meleeSprite = meleeSprite;
            _localSize = localSize;
            _forwardOffset = Mathf.Max(0f, forwardOffset);
            transform.localScale = Vector3.one;
            SetAttackMode(AttackMode.Ranged);
            SetAimDirection(Vector2.right);
        }





        public void SetAttackMode(AttackMode mode)
        {
            _attackMode = mode;
            if (Renderer == null)
            {
                Renderer = GetComponent<SpriteRenderer>();
                if (Renderer == null)
                {
                    Renderer = gameObject.AddComponent<SpriteRenderer>();
                }
            }

            Sprite sprite = mode == AttackMode.Ranged ? _rangedSprite : _meleeSprite;
            Color fallback = mode == AttackMode.Ranged
                ? new Color(1f, 0.68f, 0.18f)
                : new Color(0.23f, 0.88f, 0.82f);
            ApplySprite(sprite, fallback);
        }

        private void ApplySprite(Sprite sprite, Color fallbackColor)
        {
            Renderer.sprite = sprite != null ? sprite : PlaceholderSprite.Square;
            Renderer.color = sprite != null ? Color.white : fallbackColor;
            Renderer.sortingOrder = 1;
            Bounds bounds = Renderer.sprite.bounds;
            float longestSide = Mathf.Max(bounds.size.x, bounds.size.y);
            float targetSize = Mathf.Max(_localSize.x, _localSize.y) * 2.8f;
            float scale = targetSize / Mathf.Max(0.01f, longestSide);
            transform.localScale = Vector3.one * scale;
        }


        /// <summary>
        /// 让武器图像朝向瞄准方向；位置和旋转会随玩家移动。
        /// 这里只更新相对于玩家的前方偏移和角度。
        /// </summary>
        public void SetAimDirection(Vector2 aimDirection)
        {
            if (aimDirection.sqrMagnitude <= 0.0001f)
            {
                aimDirection = Vector2.right;
            }

            aimDirection.Normalize();
            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg +
                _artAngleOffset;
            transform.localPosition = aimDirection * _forwardOffset;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        public void ReplaceSprite(Sprite weaponSprite)
        {
            if (Renderer == null) SetAttackMode(_attackMode);
            Color fallback = _attackMode == AttackMode.Ranged
                ? new Color(1f, 0.68f, 0.18f)
                : new Color(0.23f, 0.88f, 0.82f);
            ApplySprite(weaponSprite, fallback);
        }

        public void SetColor(Color color)
        {
            if (Renderer == null) SetAttackMode(_attackMode);
            Renderer.color = color;
        }
    }
}
