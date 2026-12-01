using System;
using UnityEngine;
using ThatGameJam.Data;

namespace ThatGameJam.UI
{
    /// <summary>Replaceable art for the four-card upgrade overlay.</summary>
    [CreateAssetMenu(menuName = "Rei/UI/Upgrade Choice Style", fileName = "UpgradeChoiceStyle")]
    public sealed class UpgradeChoiceStyle : ScriptableObject
    {
        [Header("Optional art (9-sliced frames / button)")]
        public Sprite PanelSprite;
        public Sprite CardSprite;
        public Sprite SelectedCardSprite;
        public Sprite ConfirmButtonSprite;
        public Sprite PlaceholderIcon;
        public Sprite SkillIconFrameSprite;
        public Font Font;
        public PauseMenuStyle.SkillIcon[] SkillIcons = Array.Empty<PauseMenuStyle.SkillIcon>();

        [Header("Wireframe colors / art tint")]
        public Color OverlayColor = new Color(0f, 0f, 0f, 0.5f);
        public Color PanelColor = Color.white;
        public Color CardColor = Color.white;
        public Color SelectedCardColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        public Color BorderColor = Color.black;
        public Color TextColor = Color.black;
        public Color MutedTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        public Color ButtonColor = Color.white;
        public Color HoverColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        public Color PressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);

        public Sprite GetSkillIcon(string key)
        {
            if (SkillIcons != null && !string.IsNullOrEmpty(key))
                foreach (PauseMenuStyle.SkillIcon entry in SkillIcons)
                    if (entry != null && entry.Icon != null &&
                        !string.IsNullOrEmpty(entry.SkillKey))
                    {
                        PlayerSkillDefinition skill = SkillCatalog.FindSkill(key);
                        if (entry.SkillKey == key ||
                            (skill != null && (entry.SkillKey == skill.Name ||
                                entry.SkillKey == skill.EnglishName)) ||
                            key.Contains(entry.SkillKey))
                            return entry.Icon;
                    }
            return PlaceholderIcon;
        }
    }
}
