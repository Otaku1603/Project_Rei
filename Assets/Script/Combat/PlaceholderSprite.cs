using UnityEngine;

namespace ThatGameJam.Combat
{
    /// <summary>运行时生成的白色几何占位，供 SpriteRenderer 着色使用。</summary>
    public static class PlaceholderSprite
    {
        private static Sprite _square;
        private static Sprite _circle;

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

        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                {
                    const int size = 128;
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    var pixels = new Color[size * size];
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            float distance = Vector2.Distance(
                                new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size * 0.5f);
                            pixels[y * size + x] = new Color(1f, 1f, 1f,
                                Mathf.Clamp01(size * 0.5f - distance));
                        }
                    }
                    tex.SetPixels(pixels);
                    tex.Apply();
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    _circle = Sprite.Create(tex, new Rect(0, 0, size, size),
                        new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
                    _circle.hideFlags = HideFlags.HideAndDontSave;
                }
                return _circle;
            }
        }
    }
}
