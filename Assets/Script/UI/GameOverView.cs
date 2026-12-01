using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ThatGameJam.Data;
using ThatGameJam.Game;

namespace ThatGameJam.UI
{
    /// <summary>Paper result screen with real run statistics and a scrollable skill list.</summary>
    public sealed class GameOverView : MonoBehaviour
    {
        private const float ContentWidth = 1149f;
        private const float ViewportHeight = 604f;
        private GameOverStyle _style;
        private Font _font;
        private RectTransform _layout;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Text _roomValue, _waveValue, _killValue, _emptySkills;
        private Button _restartButton;
        private KeyValuePair<string, int>[] _displayedSkills;

        public void Initialize(GameOverStyle style, Font fallbackFont, UnityAction restart,
            UnityAction mainMenu, UnityAction quit)
        {
            _style = style;
            _font = style.Font != null ? style.Font : fallbackFont;
            Image background = GetComponent<Image>();
            background.color = style.BackgroundColor;
            background.sprite = style.BackgroundSprite;
            background.raycastTarget = true;

            _layout = new GameObject("Result", typeof(RectTransform)).GetComponent<RectTransform>();
            _layout.SetParent(transform, false);
            _layout.anchorMin = _layout.anchorMax = _layout.pivot = new Vector2(0.5f, 0.5f);
            _layout.sizeDelta = new Vector2(1920, 1080);

            Text title = Label(_layout, "Game Over Title", "游戏结束", 64, style.TitleTextColor);
            if (style.TitleFont != null) title.font = style.TitleFont;
            Place(title.rectTransform, 70, 140, 350, 112);
            _restartButton = MenuButton("重新开始", 272, restart);
            Button menuButton = MenuButton("返回主菜单", 352, mainMenu);
            Button quitButton = MenuButton("退出游戏", 432, quit);
            Button[] buttons = { _restartButton, menuButton, quitButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                Navigation navigation = buttons[i].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length];
                navigation.selectOnDown = buttons[(i + 1) % buttons.Length];
                buttons[i].navigation = navigation;
            }

            RectTransform list = Frame(_layout, "Skill List", style.SkillListSprite, 10);
            Place(list, 543, 135, 1264, 808);
            Image stats = Picture(_layout, "Result Stats", Color.white);
            stats.sprite = style.StatsFrameSprite;
            stats.type = stats.sprite != null && stats.sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            Place(stats.rectTransform, 436, 107, 552, 92);
            _roomValue = Label(_layout, "Room Value", string.Empty, 24, style.TextColor);
            Place(_roomValue.rectTransform, 452, 125, 178, 52);
            _waveValue = Label(_layout, "Wave Value", string.Empty, 24, style.TextColor);
            Place(_waveValue.rectTransform, 632, 125, 150, 52);
            _killValue = Label(_layout, "Kill Value", string.Empty, 24, style.TextColor);
            Place(_killValue.rectTransform, 790, 125, 180, 52);
            Text heading = Label(_layout, "Skills Heading", "持有技能", 34, style.TitleTextColor);
            heading.alignment = TextAnchor.MiddleCenter;
            Place(heading.rectTransform, 1040, 156, 630, 62);
            RectTransform viewport = Picture(list, "Viewport", Color.clear).rectTransform;
            Place(viewport, 56, 115, ContentWidth, ViewportHeight);
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            _content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            _content.SetParent(viewport, false);
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = Vector2.one;
            _content.pivot = new Vector2(0.5f, 1);
            _scroll = list.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40;
            _emptySkills = Label(viewport, "Empty Skills", "本局未获得技能", 30, style.MutedTextColor);
            _emptySkills.alignment = TextAnchor.MiddleCenter;
            Stretch(_emptySkills.rectTransform, 12);
        }

        public void ApplyLayout(Vector2 canvasSize)
        {
            if (_layout == null || canvasSize.x <= 0 || canvasSize.y <= 0) return;
            _layout.localScale = Vector3.one * Mathf.Min(canvasSize.x / 1920f, canvasSize.y / 1080f);
        }

        private void OnEnable()
        {
            OnRectTransformDimensionsChange();
            if (_restartButton != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_restartButton.gameObject);
        }

        private void OnRectTransformDimensionsChange()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                ApplyLayout(canvas.pixelRect.size / Mathf.Max(0.001f, canvas.scaleFactor));
        }

        public void Refresh(GameManager game)
        {
            // RoomNumber advances as soon as an upgrade is confirmed; the player may
            // still be in the previous room. Report the room actually occupied at death.
            int room = game.ActiveRoom != null ? game.ActiveRoom.EncounterIndex : game.RoomNumber;
            RefreshSnapshot(
                game.IsTestRoom ? "关卡 测试房间" : $"关卡 {room}",
                game.ActiveRoom == null ? "波次 —" :
                    $"波次 {game.ActiveRoom.WaveNumber}/{game.ActiveRoom.TotalWaves}",
                $"击杀数 {game.KillCount}", game.GetSkills());
        }

        public void RefreshSnapshot(string room, string wave, string kills,
            KeyValuePair<string, int>[] skills)
        {
            _roomValue.text = GameLanguageSettings.Translate(room);
            _waveValue.text = GameLanguageSettings.Translate(wave);
            _killValue.text = GameLanguageSettings.Translate(kills);
            RefreshSkills(skills ?? System.Array.Empty<KeyValuePair<string, int>>());
        }

        public void RefreshSkills(KeyValuePair<string, int>[] skills)
        {
            bool changed = _displayedSkills == null || _displayedSkills.Length != skills.Length;
            if (!changed)
                for (int i = 0; i < skills.Length; i++)
                    if (!_displayedSkills[i].Equals(skills[i])) { changed = true; break; }
            if (!changed) return;
            _displayedSkills = (KeyValuePair<string, int>[])skills.Clone();
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                GameObject row = _content.GetChild(i).gameObject;
                row.SetActive(false);
                if (Application.isPlaying) Destroy(row);
                else DestroyImmediate(row);
            }
            _emptySkills.gameObject.SetActive(skills.Length == 0);
            float top = 0;
            for (int i = 0; i < skills.Length; i++)
            {
                string key = skills[i].Key;
                RectTransform row = Frame(_content, "Skill Row " + i, _style.SkillRowSprite, 2);
                Text name = Label(row, "Skill Name", SkillName(key), 26, _style.TextColor);
                Place(name.rectTransform, 112, 6, ContentWidth - 282, 34);
                Text level = Label(row, "Skill Level", "等级 " + skills[i].Value, 24, _style.TextColor);
                level.alignment = TextAnchor.MiddleRight;
                Place(level.rectTransform, ContentWidth - 154, 6, 136, 34);
                Text effect = Label(row, "Skill Effect",
                    SkillCatalog.DescriptionOf(key, skills[i].Value), 22, _style.TextColor);
                effect.resizeTextForBestFit = false;
                Place(effect.rectTransform, 112, 44, ContentWidth - 132, 32);
                float effectHeight = Mathf.Max(32, effect.preferredHeight);
                effect.rectTransform.sizeDelta = new Vector2(ContentWidth - 132, effectHeight);
                float height = Mathf.Max(92, effectHeight + 56);
                Place(row, 0, top, ContentWidth, height);
                RectTransform iconFrame = Frame(row, "Skill Icon Frame", _style.SkillIconFrameSprite, 2);
                Place(iconFrame, 16, 10, 76, 72);
                Sprite sprite = _style.GetSkillIcon(key);
                if (sprite != null)
                {
                    Image icon = Picture(iconFrame, "Skill Icon", Color.white);
                    Stretch(icon.rectTransform, 5);
                    icon.sprite = sprite;
                    icon.preserveAspect = true;
                }
                else
                {
                    Text placeholder = Label(iconFrame, "Icon Placeholder", SkillName(key), 19,
                        _style.SkillIconFrameSprite != null ? Color.white : _style.MutedTextColor);
                    placeholder.alignment = TextAnchor.MiddleCenter;
                    Stretch(placeholder.rectTransform, 4);
                }
                top += height + 10;
            }
            float contentHeight = Mathf.Max(0, top - 10);
            _content.sizeDelta = new Vector2(0, contentHeight);
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1;
            _scroll.vertical = contentHeight > ViewportHeight;
        }

        private Button MenuButton(string value, float y, UnityAction action)
        {
            Image image = Picture(_layout, "Button " + value, _style.ButtonColor);
            image.raycastTarget = true;
            image.sprite = _style.ButtonSprite;
            image.type = image.sprite != null && image.sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            Place(image.rectTransform, 70, y, 300, 52);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.selectedColor = _style.HoverColor;
            colors.pressedColor = _style.PressedColor;
            button.colors = colors;
            button.onClick.AddListener(action);
            Text text = Label(image.transform, "Label", value, 32, _style.MenuTextColor);
            Place(text.rectTransform, 32, 0, 260, 52);
            if (image.sprite != null)
                image.gameObject.AddComponent<PaperMenuButton>().Initialize(image, text,
                    _style.MenuTextColor, _style.SelectedTextColor, _style.MutedTextColor);
            return button;
        }

        private RectTransform Frame(Transform parent, string name, Sprite sprite, float borderWidth)
        {
            bool fallback = sprite == null && _style.SkillListSprite == null;
            Image border = Picture(parent, name, fallback ? _style.BorderColor : Color.clear);
            Image art = Picture(border.transform, "Artwork", sprite != null || fallback ? _style.PanelColor : Color.clear);
            Stretch(art.rectTransform, fallback ? borderWidth : 0);
            art.sprite = sprite;
            art.type = sprite != null && sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            return border.rectTransform;
        }

        private Text Label(Transform parent, string name, string value, int size, Color color)
        {
            Text label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = _font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleLeft;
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
