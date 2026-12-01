using System;
using UnityEngine;

namespace ThatGameJam.UI
{
    /// <summary>Art-only configuration for the prototype result screen.</summary>
    [CreateAssetMenu(menuName = "Rei/UI/Game Over Style", fileName = "GameOverStyle")]
    public sealed class GameOverStyle : ScriptableObject
    {
        [Header("Optional art (9-sliced list / row / button sprites)")]
        public Sprite BackgroundSprite;
        public Sprite StatsFrameSprite;
        public Sprite SkillListSprite;
        public Sprite SkillRowSprite;
        public Sprite SkillIconFrameSprite;
        public Sprite ButtonSprite;
        public Sprite PlaceholderIcon;
        public Font Font;
        public Font TitleFont;
        public PauseMenuStyle.SkillIcon[] SkillIcons = Array.Empty<PauseMenuStyle.SkillIcon>();

        [Header("Wireframe colors / art tint")]
        public Color BackgroundColor = Color.white;
        public Color PanelColor = Color.white;
        public Color BorderColor = Color.black;
        public Color TextColor = Color.black;
        public Color TitleTextColor = Color.black;
        public Color MenuTextColor = Color.black;
        public Color SelectedTextColor = Color.black;
        public Color MutedTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        public Color ButtonColor = Color.white;
        public Color HoverColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        public Color PressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);

        public Sprite GetSkillIcon(string key)
        {
            if (SkillIcons != null && !string.IsNullOrEmpty(key))
                foreach (PauseMenuStyle.SkillIcon entry in SkillIcons)
                    if (entry != null && entry.Icon != null &&
                        !string.IsNullOrEmpty(entry.SkillKey) && key.Contains(entry.SkillKey))
                        return entry.Icon;
            return PlaceholderIcon;
        }
    }
}
