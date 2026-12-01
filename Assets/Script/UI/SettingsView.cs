using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ThatGameJam.UI
{
    /// <summary>Settings paper, resolution arrows and draggable volume sliders.</summary>
    public sealed class SettingsView : MonoBehaviour
    {
        private SettingsStyle _style;
        private Font _font;
        private RectTransform _panel;
        private Text _resolution, _musicValue, _sfxValue, _languageValue, _returnHint;
        private Slider _musicSlider, _sfxSlider;
        private Button _previous, _next, _languagePrevious, _languageNext, _close;

        public void Initialize(SettingsStyle style, Font fallbackFont, UnityAction close,
            Action<int> cycleResolution, Action<int> musicVolume, Action<int> sfxVolume,
            Action<int> cycleLanguage)
        {
            _style = style;
            _font = style.Font != null ? style.Font : fallbackFont;
            Image overlay = GetComponent<Image>();
            overlay.color = style.OverlayColor;
            overlay.raycastTarget = true;

            Image paper = Picture(transform, "Settings Panel", style.PanelColor);
            paper.sprite = style.PanelSprite;
            _panel = paper.rectTransform;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(948f, 608f);

            Label("Resolution Label", "分辨率", 64, 40, 236, 52, 30);
            _resolution = Label("Resolution Value", string.Empty, 374, 40, 232, 52, 24);
            _resolution.alignment = TextAnchor.MiddleCenter;
            _previous = Arrow("Button 上一分辨率", style.PreviousSprite, "<", 310, 42,
                () => cycleResolution?.Invoke(-1));
            _next = Arrow("Button 下一分辨率", style.NextSprite, ">", 582, 42,
                () => cycleResolution?.Invoke(1));

            Label("Music Label", "音乐音量", 64, 118, 236, 52, 30);
            Label("SFX Label", "音效音量", 64, 196, 236, 52, 30);
            _musicSlider = VolumeSlider("Music Volume", 128, musicVolume);
            _sfxSlider = VolumeSlider("SFX Volume", 206, sfxVolume);
            _musicValue = Label("Music Value", string.Empty, 648, 118, 112, 52, 24);
            _sfxValue = Label("SFX Value", string.Empty, 648, 196, 112, 52, 24);

            Label("Language Label", "语言", 64, 258, 236, 52, 30);
            _languageValue = Label("Language Value", string.Empty, 374, 258, 232, 52, 24);
            _languageValue.alignment = TextAnchor.MiddleCenter;
            _languagePrevious = Arrow("Button Language Previous", style.PreviousSprite,
                "<", 310, 258, () => cycleLanguage?.Invoke(-1));
            _languageNext = Arrow("Button Language Next", style.NextSprite,
                ">", 582, 258, () => cycleLanguage?.Invoke(1));

            Label("Bindings Heading", "键位绑定", 64, 316, 240, 52, 28);
            Label("Keyboard Heading", "键盘键位", 366, 316, 200, 52, 24);
            string[] actions = { "向前移动", "向后移动", "向左移动", "向右移动" };
            string[] keys = { "W", "S", "A", "D" };
            for (int i = 0; i < actions.Length; i++)
            {
                float y = 382 + i * 34;
                Label("Action " + keys[i], actions[i], 78, y, 256, 34, 23);
                Text keyboard = Label("Key " + keys[i], keys[i], 368, y, 160, 34, 23);
                keyboard.alignment = TextAnchor.MiddleCenter;
            }
            _returnHint = Label("Return Hint", string.Empty, 64, 548, 500, 32, 18);
            _returnHint.color = style.MutedTextColor;

            Image closeArt = Picture(_panel, "Button 关闭设置", Color.white);
            closeArt.sprite = style.CloseSprite;
            closeArt.raycastTarget = true;
            Place(closeArt.rectTransform, 908, -40, 80, 80);
            _close = closeArt.gameObject.AddComponent<Button>();
            _close.targetGraphic = closeArt;
            _close.onClick.AddListener(close);
            if (style.CloseSprite == null)
            {
                Text text = Label("Close Label", "×", 908, -40, 80, 80, 40);
                text.alignment = TextAnchor.MiddleCenter;
            }
            SetNavigation(_previous, _close, _musicSlider, _languagePrevious, _next);
            SetNavigation(_next, _close, _musicSlider, _previous, _languageNext);
            SetNavigation(_languagePrevious, _previous, _musicSlider, _next, _languageNext);
            SetNavigation(_languageNext, _next, _musicSlider, _languagePrevious, _previous);
            SetNavigation(_musicSlider, _previous, _sfxSlider, _previous, _next);
            SetNavigation(_sfxSlider, _musicSlider, _close, _previous, _next);
            SetNavigation(_close, _sfxSlider, _previous, _next, _previous);
        }

        public void Refresh(Vector2Int resolution, int music, int sfx, bool paused)
        {
            _resolution.text = resolution.x + "X" + resolution.y;
            _musicValue.text = music + "%";
            _sfxValue.text = sfx + "%";
            _languageValue.text = GameLanguageSettings.LanguageName;
            _musicSlider.SetValueWithoutNotify(music);
            _sfxSlider.SetValueWithoutNotify(sfx);
            _returnHint.text = GameLanguageSettings.Translate(
                paused ? "Esc 返回暂停菜单" : "Esc 返回主菜单");
        }

        public void Focus()
        {
            if (_previous != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_previous.gameObject);
        }

        public void ApplyLayout(Vector2 canvasSize)
        {
            if (_panel == null || canvasSize.x <= 0 || canvasSize.y <= 0) return;
            float scale = Mathf.Min(canvasSize.x / 1920f, canvasSize.y / 1080f);
            _panel.localScale = Vector3.one * scale;
            _panel.anchoredPosition = new Vector2(0, 25 * scale);
        }

        private void OnEnable() { OnRectTransformDimensionsChange(); Focus(); }

        private void OnRectTransformDimensionsChange()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                ApplyLayout(canvas.pixelRect.size / Mathf.Max(0.001f, canvas.scaleFactor));
        }

        private Button Arrow(string name, Sprite sprite, string fallback, float x, float y,
            UnityAction action)
        {
            Image hitArea = Picture(_panel, name, Color.clear);
            hitArea.raycastTarget = true;
            Place(hitArea.rectTransform, x, y, 48, 48);
            Image art = Picture(hitArea.transform, "Artwork", Color.white);
            art.sprite = sprite;
            Place(art.rectTransform, 12, 10, 24, 28);
            Button button = hitArea.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.onClick.AddListener(action);
            if (sprite == null)
            {
                art.color = Color.clear;
                Text label = Label(name + " Label", fallback, x, y, 48, 48, 28);
                label.alignment = TextAnchor.MiddleCenter;
            }
            return button;
        }

        private Slider VolumeSlider(string name, float y, Action<int> changed)
        {
            Image hitArea = Picture(_panel, name, Color.clear);
            hitArea.raycastTarget = true;
            Place(hitArea.rectTransform, 306, y, 320, 36);
            Image background = Picture(hitArea.transform, "Background", Color.white);
            background.sprite = _style.SliderBackgroundSprite;
            Place(background.rectTransform, 0, 14, 320, 8);
            RectTransform fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(hitArea.transform, false);
            Place(fillArea, 0, 14, 320, 8);
            Image fill = Picture(fillArea, "Fill", Color.white);
            fill.sprite = _style.SliderFillSprite;
            Stretch(fill.rectTransform);
            RectTransform handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(hitArea.transform, false);
            Place(handleArea, 14, 0, 292, 36);
            Image handle = Picture(handleArea, "Handle", Color.white);
            handle.sprite = _style.SliderHandleSprite;
            handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0, 0.5f);
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            handle.rectTransform.sizeDelta = new Vector2(28, 28);
            Slider slider = hitArea.gameObject.AddComponent<Slider>();
            slider.minValue = 0;
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.onValueChanged.AddListener(value => changed?.Invoke(Mathf.RoundToInt(value)));
            return slider;
        }

        private Text Label(string name, string value, float x, float y, float width, float height, int size)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(_panel, false);
            text.font = _font;
            text.fontSize = size;
            text.color = _style.TextColor;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.text = GameLanguageSettings.Translate(value);
            Place(text.rectTransform, x, y, width, height);
            return text;
        }

        private static void SetNavigation(Selectable item, Selectable up, Selectable down,
            Selectable left, Selectable right)
        {
            item.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        }

        private static Image Picture(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
