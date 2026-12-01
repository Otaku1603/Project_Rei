using UnityEngine;

namespace ThatGameJam.UI
{
    /// <summary>Optional HUD art. Unassigned sprites fall back to the prototype's wireframes.</summary>
    [CreateAssetMenu(menuName = "Rei/UI/Battle HUD Style", fileName = "BattleHudStyle")]
    public sealed class BattleHudStyle : ScriptableObject
    {
        [Header("Frames (9-sliced sprites recommended)")]
        public Sprite RoomFrameSprite;
        public Sprite EnemyFrameSprite;
        public Sprite StatusFrameSprite;
        public Sprite WeaponFrameSprite;
        public Sprite PauseButtonSprite;
        public Sprite HintFrameSprite;
        public Sprite WeaponIconFrameSprite;
        public bool ShowFallbackFrames = true;

        [Header("Gauges")]
        public Sprite BarBackgroundSprite;
        public Sprite HealthFillSprite;
        public Sprite DodgeFillSprite;
        public Sprite EnemyFillSprite;

        [Header("Weapon icons (aspect ratio preserved)")]
        public Sprite RangedWeaponSprite;
        public Sprite MeleeWeaponSprite;
        public Font Font;

        [Header("Wireframe colors / art tint")]
        public Color PanelColor = Color.white;
        public Color BorderColor = Color.black;
        public Color TextColor = Color.black;
        public Color EnemyTextColor = Color.black;
        public Color MutedTextColor = new Color(0.4f, 0.4f, 0.4f, 1f);
        public Color BarBackgroundColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        public Color HealthColor = new Color(1f, 0.2f, 0.72f, 1f);
        public Color LowHealthColor = new Color(1f, 0.2f, 0.72f, 1f);
        public Color DodgeColor = new Color(0.3f, 0.85f, 1f, 1f);
        public Color EnemyHealthColor = new Color(0.55f, 0.55f, 0.55f, 1f);
        public Color HoverColor = new Color(0.87f, 0.87f, 0.87f, 1f);
        public Color PressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
    }
}
