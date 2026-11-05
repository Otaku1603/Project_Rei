using UnityEngine;

namespace ThatGameJam.Combat
{
    /// <summary>占位美术：运行时生成的 1x1 白色 Sprite，供 SpriteRenderer 使用。</summary>
    public static class PlaceholderSprite
    {
        private static Sprite _square;

        public static Sprite Square
        {
            get
            {
                if (_square == null)
                {
                    var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    tex.SetPixel(0, 0, Color.white);
                    tex.Apply();
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    _square = Sprite.Create(tex, new Rect(0, 0, 1, 1),
                        new Vector2(0.5f, 0.5f), 1f);
                    _square.hideFlags = HideFlags.HideAndDontSave;
                }
                return _square;
            }
        }
    }
}
