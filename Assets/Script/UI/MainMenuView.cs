using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ThatGameJam.UI
{
    /// <summary>
    /// Main menu arranged against the supplied 1920 x 1080 art reference.
    /// </summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        private MainMenuStyle _style;
        private Font _font;
        private RectTransform _layout;
        private Button _startButton;
        private Button _lastResultButton;
        private readonly Button[] _menuButtons = new Button[4];

        public void Initialize(MainMenuStyle style, Font fallbackFont, Action start,
            Action lastResult, Action settings, Action quit)
        {
            _style = style;
            _font = style.Font != null ? style.Font : fallbackFont;

            Image background = GetComponent<Image>();
            background.color = style.BackgroundColor;
            background.sprite = style.BackgroundSprite;
            background.raycastTarget = true;

            _layout = new GameObject("Main Layout", typeof(RectTransform)).GetComponent<RectTransform>();
            _layout.SetParent(transform, false);
            _layout.anchorMin = _layout.anchorMax = _layout.pivot = new Vector2(0.5f, 0.5f);
            _layout.sizeDelta = new Vector2(1920f, 1080f);

            // Main Panel is intentionally transparent; its name and hierarchy
            // remain stable for editor smoke tests and future UI art wiring.
            RectTransform mainPanel = new GameObject("Main Panel", typeof(RectTransform))
                .GetComponent<RectTransform>();
            mainPanel.SetParent(_layout, false);
            Stretch(mainPanel);

            Text title = Label(mainPanel, "Title", style.Title, 224, style.TextColor,
                TextAnchor.MiddleLeft);
            if (style.TitleFont != null) title.font = style.TitleFont;
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 83, 90, 800, 250);

            _menuButtons[0] = _startButton = MenuButton(mainPanel, "开始游戏", 463, start);
            _menuButtons[1] = _lastResultButton = MenuButton(mainPanel, "上次结算", 567, lastResult);
            _menuButtons[2] = MenuButton(mainPanel, "设置选项", 671, settings);
            _menuButtons[3] = MenuButton(mainPanel, "退出游戏", 775, quit);

            SetLastResultAvailable(false);
        }

        public void ApplyLayout(Vector2 canvasSize)
        {
            if (_layout == null || canvasSize.x <= 0f || canvasSize.y <= 0f) return;
            _layout.localScale = Vector3.one * Mathf.Min(canvasSize.x / 1920f, canvasSize.y / 1080f);
        }

        private void OnEnable()
        {
            OnRectTransformDimensionsChange();
        }

        public void FocusStart()
        {
            if (_startButton != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_startButton.gameObject);
        }

        private void OnRectTransformDimensionsChange()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                ApplyLayout(canvas.pixelRect.size / Mathf.Max(0.001f, canvas.scaleFactor));
        }

        public void SetLastResultAvailable(bool available)
        {
            if (_lastResultButton == null) return;
            bool changed = _lastResultButton.interactable != available;
            _lastResultButton.interactable = available;
            Text label = _lastResultButton.GetComponentInChildren<Text>();
            if (label != null) label.color = available ? _style.TextColor : _style.MutedTextColor;
            _lastResultButton.GetComponent<PaperMenuButton>()?.Refresh();
            if (changed || _startButton.navigation.mode == Navigation.Mode.None) RefreshNavigation();
        }

        private void RefreshNavigation()
        {
            for (int i = 0; i < _menuButtons.Length; i++)
            {
                Button button = _menuButtons[i];
                if (button == null) continue;
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                for (int offset = 1; offset <= _menuButtons.Length; offset++)
                {
                    Button up = _menuButtons[(i - offset + _menuButtons.Length) % _menuButtons.Length];
                    if (up != null && up.interactable) { navigation.selectOnUp = up; break; }
                }
                for (int offset = 1; offset <= _menuButtons.Length; offset++)
                {
                    Button down = _menuButtons[(i + offset) % _menuButtons.Length];
                    if (down != null && down.interactable) { navigation.selectOnDown = down; break; }
                }
                button.navigation = navigation;
            }
        }

        private Button MenuButton(Transform parent, string value, float y, Action action)
        {
            Image image = Picture(parent, "Button " + value, _style.ButtonColor);
            image.sprite = _style.ButtonSprite;
            image.type = image.sprite != null && image.sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = true;
            Place(image.rectTransform, 83, y, 464, 80);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = _style.HoverColor;
            colors.pressedColor = _style.PressedColor;
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action?.Invoke());
            Text label = Label(image.transform, "Label", value, 34, _style.TextColor,
                TextAnchor.MiddleLeft);
            Place(label.rectTransform, 58, 0, 386, 80);
            if (image.sprite != null)
                image.gameObject.AddComponent<PaperMenuButton>().Initialize(image, label,
                    _style.TextColor, _style.SelectedTextColor, _style.MutedTextColor);
            return button;
        }

        private Text Label(Transform parent, string name, string value, int size,
            Color color, TextAnchor alignment)
        {
            Text label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = _font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(13, size);
            label.resizeTextMaxSize = size;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = GameLanguageSettings.Translate(value);
            return label;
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

        private static void Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

    }
}
