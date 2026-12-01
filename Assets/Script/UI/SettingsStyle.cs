using UnityEngine;

namespace ThatGameJam.UI
{
    [CreateAssetMenu(menuName = "Rei/UI/Settings Style", fileName = "SettingsStyle")]
    public sealed class SettingsStyle : ScriptableObject
    {
        public Sprite PanelSprite;
        public Sprite CloseSprite;
        public Sprite PreviousSprite;
        public Sprite NextSprite;
        public Sprite SliderBackgroundSprite;
        public Sprite SliderFillSprite;
        public Sprite SliderHandleSprite;
        public Font Font;
        public Color OverlayColor = new Color(0f, 0f, 0f, 0.32f);
        public Color PanelColor = Color.white;
        public Color TextColor = Color.black;
        public Color MutedTextColor = new Color(0.2f, 0.25f, 0.28f, 1f);
    }
}
