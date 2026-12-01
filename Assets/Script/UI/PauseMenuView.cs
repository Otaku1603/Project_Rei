using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ThatGameJam.Data;

namespace ThatGameJam.UI
{
    /// <summary>
    /// Pause presentation only: fixed prototype proportions, scrollable real skill
    /// data, and replaceable art. GameUI supplies all navigation actions.
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        private const float PanelWidth = 1264f;
        private const float PanelHeight = 808f;
        private const float RowHeight = 92f;
        private const float RowGap = 10f;
        private const float ContentWidth = 829f;
        private const float ViewportHeight = 704f;
        private PauseMenuStyle _style;
        private Font _font;
        private RectTransform _panel;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Button _resumeButton;
        private KeyValuePair<string, int>[] _displayedSkills;

        public void Initialize(PauseMenuStyle style, Font fallbackFont,
            UnityAction resume, UnityAction settings, UnityAction mainMenu,
            UnityAction quit)
        {
            _style = style;
            _font = style.Font != null ? style.Font : fallbackFont;
            GetComponent<Image>().color = style.OverlayColor;
            GetComponent<Image>().raycastTarget = true;

            _panel = Frame(transform, "Pause Panel", style.PanelSprite);
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            Button resumeButton = MenuButton("继续游戏", 42f, resume);
            _resumeButton = resumeButton;
            Button settingsButton = MenuButton("设置选项", 120f, settings);
            Button mainMenuButton = MenuButton("返回主菜单", 198f, mainMenu);
            Button quitButton = MenuButton("退出游戏", 276f, quit);
            Button[] buttons = { resumeButton, settingsButton, mainMenuButton, quitButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                Navigation navigation = buttons[i].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length];
                navigation.selectOnDown = buttons[(i + 1) % buttons.Length];
                buttons[i].navigation = navigation;
            }

            Text title = Label(_panel, "Skills Heading", "持有技能", 26, style.MenuTextColor);
            Place(title.rectTransform, 58f, 380f, 250f, 48f);

            RectTransform list = Frame(_panel, "Skill List", style.SkillListSprite);
            Place(list, 364f, 42f, ContentWidth, ViewportHeight);
            var viewport = new GameObject("Viewport", typeof(RectTransform),
                typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(list, false);
            RectTransform viewportRect = (RectTransform)viewport.transform;
            Stretch(viewportRect, 0f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);

            _content = new GameObject("Content", typeof(RectTransform))
                .GetComponent<RectTransform>();
            _content.SetParent(viewportRect, false);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _scroll = list.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewportRect;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 36f;

            Text hint = Label(_panel, "Pause Hint", "Esc 返回游戏\n滚轮查看全部技能", 20,
                style.MenuTextColor);
            Place(hint.rectTransform, 58f, 646f, 250f, 70f);
        }

        public void ApplyLayout(Vector2 canvasSize)
        {
            if (_panel == null) return;
            float scale = Mathf.Min(canvasSize.x / 1920f, canvasSize.y / 1080f);
            _panel.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            _panel.anchoredPosition = new Vector2(0, 17 * scale);
        }

        private void OnEnable()
        {
            OnRectTransformDimensionsChange();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        public void FocusResume()
        {
            if (_resumeButton != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_resumeButton.gameObject);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (transform is RectTransform rect) ApplyLayout(rect.rect.size);
        }

        public void Refresh(KeyValuePair<string, int>[] skills)
        {
            bool changed = _displayedSkills == null || _displayedSkills.Length != skills.Length;
            if (!changed)
            {
                for (int i = 0; i < skills.Length; i++)
                {
                    if (!_displayedSkills[i].Equals(skills[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }
            if (!changed) return;
            _displayedSkills = skills;

            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                GameObject oldRow = _content.GetChild(i).gameObject;
                oldRow.SetActive(false);
                if (Application.isPlaying) Destroy(oldRow);
                else DestroyImmediate(oldRow);
            }

            int rowCount = Mathf.Max(7, skills.Length);
            float top = 0f;
            for (int i = 0; i < rowCount; i++)
            {
                bool occupied = i < skills.Length;
                string key = occupied ? skills[i].Key : null;
                string effect = occupied
                    ? SkillCatalog.DescriptionOf(key, skills[i].Value)
                    : "尚未获得技能";
                RectTransform row = Frame(_content, "Skill Row " + i, _style.SkillRowSprite);
                Text effectText = Label(row, "Skill Effect", effect, 22,
                    occupied ? _style.TextColor : _style.MutedTextColor);
                Place(effectText.rectTransform, 108f, 44f, ContentWidth - 126f, 32f);
                effectText.horizontalOverflow = HorizontalWrapMode.Wrap;
                float effectHeight = Mathf.Max(32f, effectText.preferredHeight);
                effectText.rectTransform.sizeDelta = new Vector2(ContentWidth - 126f, effectHeight);
                float height = Mathf.Max(RowHeight, effectHeight + 56f);
                Place(row, 0f, top, ContentWidth, height);

                RectTransform icon = Frame(row, "Skill Icon Frame", _style.SkillIconFrameSprite);
                Place(icon, 18f, 10f, 76f, 72f);
                Sprite sprite = occupied ? _style.GetSkillIcon(key) : _style.PlaceholderIcon;
                if (sprite != null)
                {
                    Image art = Image(icon, "Skill Icon", Color.white);
                    Stretch(art.rectTransform, 5f);
                    art.sprite = sprite;
                    art.preserveAspect = true;
                }
                else
                {
                    Text placeholder = Label(icon, "Icon Placeholder", occupied ? SkillName(key) : "—", 19,
                        _style.SkillIconFrameSprite != null ? Color.white : _style.MutedTextColor);
                    placeholder.alignment = TextAnchor.MiddleCenter;
                    placeholder.resizeTextForBestFit = true;
                    placeholder.resizeTextMinSize = 12;
                    placeholder.resizeTextMaxSize = 19;
                    Stretch(placeholder.rectTransform, 4f);
                }

                Text name = Label(row, "Skill Name", occupied ? SkillName(key) : "空技能槽",
                    24, occupied ? _style.TextColor : _style.MutedTextColor);
                Place(name.rectTransform, 108f, 6f, ContentWidth - 252f, 34f);
                Text level = Label(row, "Skill Level", occupied ? "等级 " + skills[i].Value : "等级 —",
                    23, occupied ? _style.TextColor : _style.MutedTextColor);
                level.alignment = TextAnchor.MiddleRight;
                Place(level.rectTransform, ContentWidth - 138f, 6f, 120f, 34f);
                top += height + RowGap;
            }
            _content.sizeDelta = new Vector2(0f, top - RowGap);
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f;
            _scroll.vertical = top - RowGap > ViewportHeight;
        }

        private Button MenuButton(string text, float y, UnityAction action)
        {
            Image image = Image(_panel, "Button " + text, _style.ButtonColor);
            image.raycastTarget = true;
            image.sprite = _style.ButtonSprite;
            image.type = image.sprite != null && image.sprite.border != Vector4.zero
                ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            Place(image.rectTransform, 26f, y, 300f, 52f);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = _style.HoverColor;
            colors.selectedColor = _style.HoverColor;
            colors.pressedColor = _style.PressedColor;
            button.colors = colors;
            button.onClick.AddListener(action);
            Text label = Label(image.transform, "Label", text, 32, _style.MenuTextColor);
            Place(label.rectTransform, 32, 0, 260, 52);
            if (image.sprite != null)
                image.gameObject.AddComponent<PaperMenuButton>().Initialize(image, label,
                    _style.MenuTextColor, _style.SelectedTextColor, _style.MutedTextColor);
            return button;
        }

        private RectTransform Frame(Transform parent, string name, Sprite sprite)
        {
            bool fallback = sprite == null && _style.PanelSprite == null;
            Image border = Image(parent, name, fallback ? _style.BorderColor : Color.clear);
            Image fill = Image(border.transform, "Artwork", sprite != null || fallback ? _style.PanelColor : Color.clear);
            Stretch(fill.rectTransform, fallback ? 4f : 0f);
            fill.sprite = sprite;
            fill.type = sprite != null && sprite.border != Vector4.zero
                ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            return border.rectTransform;
        }

        private Text Label(Transform parent, string name, string value, int size, Color color)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = _font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = GameLanguageSettings.Translate(value);
            return label;
        }

        private static Image Image(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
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

        private static string SkillEffect(string key)
        {
            return SkillCatalog.DescriptionOf(key);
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
