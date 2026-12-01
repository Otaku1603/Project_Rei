using UnityEngine;

namespace ThatGameJam.UI
{
    /// <summary>Replaceable main-menu art and text colors.</summary>
    [CreateAssetMenu(menuName = "Rei/UI/Main Menu Style", fileName = "MainMenuStyle")]
    public sealed class MainMenuStyle : ScriptableObject
    {
        [Header("Optional art (9-sliced frames / buttons)")]
        public Sprite BackgroundSprite;
        public Sprite ButtonSprite;
        public string Title = "REI";
        public Font Font;
        public Font TitleFont;

        [Header("Wireframe colors")]
        public Color BackgroundColor = Color.white;
        public Color TextColor = Color.black;
        public Color SelectedTextColor = Color.black;
        public Color MutedTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        public Color ButtonColor = Color.white;
        public Color HoverColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        public Color PressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
    }
}
