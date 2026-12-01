using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ThatGameJam.Data;
using ThatGameJam.Game;

namespace ThatGameJam.UI
{
    /// <summary>Prototype layout and selection only; confirmation applies the upgrade in GameManager.</summary>
    public sealed class UpgradeChoiceView : MonoBehaviour
    {
        private UpgradeChoiceStyle _style;
        private Font _font;
        private RectTransform _panel;
        private readonly RectTransform[] _cards = new RectTransform[4];
        private readonly Button[] _cardButtons = new Button[4];
        private readonly Text[] _names = new Text[4];
        private readonly Text[] _levels = new Text[4];
        private readonly Text[] _effects = new Text[4];
        private readonly Image[] _icons = new Image[4];
        private readonly Text[] _iconPlaceholders = new Text[4];
        private readonly Text[] _selectionMarkers = new Text[4];
        private Button _confirmButton;
        private Action<int> _onConfirm;
        private string[] _displayedChoices;
        private int _selectedIndex = -1;
        private bool _confirmationSent;

        public void Initialize(UpgradeChoiceStyle style, Font fallbackFont, Action<int> onConfirm)
        {
            _style = style;
            _font = style.Font != null ? style.Font : fallbackFont;
            _onConfirm = onConfirm;
            Image overlay = GetComponent<Image>();
            overlay.color = style.OverlayColor;
            overlay.raycastTarget = true;
            _panel = Frame(transform, "Upgrade Panel", style.PanelSprite, style.PanelColor, 10);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(1356, 708);

            for (int i = 0; i < _cards.Length; i++)
            {
                int index = i;
                RectTransform card = Frame(_panel, "Upgrade Card " + i, style.CardSprite, style.CardColor, 4);
                _cards[i] = card;
                Place(card, 70 + i * 314, 40, 284, 532);
                _cardButtons[i] = MakeButton(card, () => SelectChoice(index));
                _names[i] = Label(card, "Skill Name", string.Empty, 32);
                Place(_names[i].rectTransform, 16, 40, 252, 56);
                _levels[i] = Label(card, "Skill Level", string.Empty, 28);
                Place(_levels[i].rectTransform, 16, 104, 252, 40);
                RectTransform iconFrame = Frame(card, "Skill Icon Frame", style.SkillIconFrameSprite, Color.white, 2);
                Place(iconFrame, 78, 160, 128, 128);
                _icons[i] = Picture(card, "Skill Icon", Color.white);
                Place(_icons[i].rectTransform, 92, 174, 100, 100);
                _icons[i].preserveAspect = true;
                _iconPlaceholders[i] = Label(card, "Icon Placeholder", "+", 48);
                _iconPlaceholders[i].color = style.SkillIconFrameSprite != null ? Color.white : style.MutedTextColor;
                Place(_iconPlaceholders[i].rectTransform, 92, 174, 100, 100);
                _effects[i] = Label(card, "Skill Effect", string.Empty, 26);
                Place(_effects[i].rectTransform, 16, 326, 252, 112);
                _selectionMarkers[i] = Label(card, "Selection Marker", "已选择", 20);
                Place(_selectionMarkers[i].rectTransform, 16, 474, 252, 34);
                _selectionMarkers[i].gameObject.SetActive(false);
            }

            RectTransform confirm = Frame(_panel, "Button 确认", style.ConfirmButtonSprite, style.ButtonColor, 5);
            Place(confirm, 446, 601, 464, 80);
            _confirmButton = MakeButton(confirm, ConfirmSelection);
            Text label = Label(confirm, "Label", "确认", 36);
            Stretch(label.rectTransform, 6);
            _confirmButton.interactable = false;
        }

        public void ApplyLayout(Vector2 canvasSize)
        {
            if (_panel == null || canvasSize.x <= 0 || canvasSize.y <= 0) return;
            float scale = Mathf.Min(canvasSize.x / 1920f, canvasSize.y / 1080f);
            _panel.localScale = Vector3.one * scale;
            _panel.anchoredPosition = new Vector2(0, -6 * scale);
        }

        private void OnRectTransformDimensionsChange()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                ApplyLayout(canvas.pixelRect.size / Mathf.Max(0.001f, canvas.scaleFactor));
        }

        private void OnEnable()
        {
            _displayedChoices = null;
            _selectedIndex = -1;
            _confirmationSent = false;
            if (_confirmButton != null) _confirmButton.interactable = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void Refresh(GameManager game)
        {
            string[] choices = game.PendingUpgrades ?? Array.Empty<string>();
            bool changed = _displayedChoices == null || _displayedChoices.Length != choices.Length;
            if (!changed)
                for (int i = 0; i < choices.Length; i++)
                    if (_displayedChoices[i] != choices[i]) { changed = true; break; }
            if (changed)
            {
                _displayedChoices = (string[])choices.Clone();
                _selectedIndex = -1;
                _confirmationSent = false;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }

            for (int i = 0; i < _cards.Length; i++)
            {
                bool available = i < choices.Length && !string.IsNullOrEmpty(choices[i]);
                _cardButtons[i].interactable = available && !_confirmationSent;
                _names[i].text = GameLanguageSettings.Translate(
                    available ? SkillName(choices[i]) : "暂无选项");
                _names[i].color = available ? _style.TextColor : _style.MutedTextColor;
                int level = available ? game.GetSkillLevel(choices[i]) : 0;
                _levels[i].text = GameLanguageSettings.Translate(
                    available ? $"等级 {level} → {level + 1}" : string.Empty);
                _effects[i].text = GameLanguageSettings.Translate(available
                    ? SkillEffect(choices[i], level + 1)
                    : string.Empty);
                Sprite icon = available ? _style.GetSkillIcon(choices[i]) : null;
                _icons[i].sprite = icon;
                _icons[i].gameObject.SetActive(icon != null);
                _iconPlaceholders[i].gameObject.SetActive(available && icon == null);
            }
            RefreshSelection();
        }

        private void SelectChoice(int index)
        {
            if (_confirmationSent || index < 0 || index >= _cardButtons.Length ||
                !_cardButtons[index].interactable) return;
            _selectedIndex = index;
            RefreshSelection();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_confirmButton.gameObject);
        }

        private void RefreshSelection()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                bool selected = i == _selectedIndex;
                Sprite sprite = selected && _style.SelectedCardSprite != null ?
                    _style.SelectedCardSprite : _style.CardSprite;
                _cards[i].GetComponent<Image>().color = sprite == null ? _style.BorderColor : Color.clear;
                Image art = _cards[i].Find("Artwork").GetComponent<Image>();
                art.sprite = sprite;
                art.type = sprite != null && sprite.border != Vector4.zero
                    ? Image.Type.Sliced : Image.Type.Simple;
                art.color = selected ? _style.SelectedCardColor : _style.CardColor;
                Stretch(art.rectTransform, sprite != null ? 0 : selected ? 7 : 4);
                _selectionMarkers[i].gameObject.SetActive(selected);
            }
            _confirmButton.interactable = _selectedIndex >= 0 && !_confirmationSent;
        }

        private void ConfirmSelection()
        {
            if (_selectedIndex < 0 || _confirmationSent || !_confirmButton.interactable) return;
            _confirmationSent = true;
            _confirmButton.interactable = false;
            _onConfirm?.Invoke(_selectedIndex);
        }

        private void Update()
        {
            if (_displayedChoices == null || _confirmationSent) return;
            for (int i = 0; i < _cardButtons.Length; i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) ||
                    Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i)))
                { SelectChoice(i); return; }
            int direction = Input.GetKeyDown(KeyCode.RightArrow) ? 1 :
                Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
            if (direction == 0) return;
            int start = _selectedIndex >= 0 ? _selectedIndex : direction > 0 ? -1 : 0;
            for (int offset = 1; offset <= _cardButtons.Length; offset++)
            {
                int index = (start + direction * offset + _cardButtons.Length * 2) % _cardButtons.Length;
                if (!_cardButtons[index].interactable) continue;
                SelectChoice(index);
                return;
            }
        }

        private Button MakeButton(RectTransform frame, UnityEngine.Events.UnityAction action)
        {
            Image graphic = frame.Find("Artwork").GetComponent<Image>();
            graphic.raycastTarget = true;
            Button button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = _style.HoverColor;
            colors.selectedColor = Color.white;
            colors.pressedColor = _style.PressedColor;
            colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 1);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return button;
        }

        private RectTransform Frame(Transform parent, string name, Sprite sprite, Color color, float borderWidth)
        {
            Image border = Picture(parent, name, sprite == null ? _style.BorderColor : Color.clear);
            Image art = Picture(border.transform, "Artwork", color);
            Stretch(art.rectTransform, sprite == null ? borderWidth : 0);
            art.sprite = sprite;
            art.type = sprite != null && sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            return border.rectTransform;
        }

        private Text Label(Transform parent, string name, string value, int size)
        {
            Text label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = _font;
            label.fontSize = size;
            label.color = _style.TextColor;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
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

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        private static string SkillEffect(string key, int level)
        {
            return SkillCatalog.DescriptionOf(key, level);
        }

        private static string SkillName(string key)
        {
            PlayerSkillDefinition skill = SkillCatalog.FindSkill(key);
            if (skill == null) return key;
            return GameLanguageSettings.CurrentLanguage == GameLanguage.English
                ? skill.EnglishName : skill.Name;
        }
    }
}
