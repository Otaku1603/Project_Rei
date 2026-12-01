using System;
using UnityEngine;
using ThatGameJam.Data;

namespace ThatGameJam.UI
{
    /// <summary>Art-only configuration. Empty sprite slots use the wireframe layout.</summary>
    [CreateAssetMenu(menuName = "Rei/UI/Pause Menu Style", fileName = "PauseMenuStyle")]
    public sealed class PauseMenuStyle : ScriptableObject
    {
        [Header("Optional art (use sliced sprites for frames and buttons)")]
        public Sprite PanelSprite;
        public Sprite ButtonSprite;
        public Sprite SkillListSprite;
        public Sprite SkillRowSprite;
        public Sprite SkillIconFrameSprite;
        public Sprite PlaceholderIcon;
        public Font Font;

        [Header("Wireframe colors")]
        public Color PanelColor = Color.white;
        public Color BorderColor = Color.black;
        public Color TextColor = Color.black;
        public Color MenuTextColor = Color.black;
        public Color SelectedTextColor = Color.black;
        public Color MutedTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        public Color ButtonColor = Color.white;
        public Color HoverColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        public Color PressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        public Color OverlayColor = new Color(0f, 0f, 0f, 0.55f);

        [Header("Match an upgrade key or part of its name, e.g. 远程伤害")]
        public SkillIcon[] SkillIcons = Array.Empty<SkillIcon>();

        public Sprite GetSkillIcon(string skillKey)
        {
            if (SkillIcons != null && !string.IsNullOrEmpty(skillKey))
            {
                foreach (SkillIcon entry in SkillIcons)
                {
                    if (entry != null && entry.Icon != null &&
                        !string.IsNullOrEmpty(entry.SkillKey))
                    {
                        PlayerSkillDefinition skill = SkillCatalog.FindSkill(skillKey);
                        if (entry.SkillKey == skillKey ||
                            (skill != null && (entry.SkillKey == skill.Name ||
                                entry.SkillKey == skill.EnglishName)) ||
                            skillKey.Contains(entry.SkillKey))
                            return entry.Icon;
                    }
                }
            }
            return PlaceholderIcon;
        }

        [Serializable]
        public sealed class SkillIcon
        {
            public string SkillKey;
            public Sprite Icon;
        }
    }
}
