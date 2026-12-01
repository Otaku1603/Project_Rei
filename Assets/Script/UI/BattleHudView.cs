using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ThatGameJam.Data;
using ThatGameJam.Enemy;
using ThatGameJam.Game;
using ThatGameJam.Player;

namespace ThatGameJam.UI
{
    /// <summary>Transparent HUD arranged at the edges of the 1920 x 1080 art reference.</summary>
    public sealed class BattleHudView : MonoBehaviour
    {
        private BattleHudStyle _style;
        private Font _font;
        private RectTransform _room, _enemy, _health, _dodge, _weapon, _pause, _hint;
        private Text _roomText, _waveText, _countText, _enemyText;
        private Text _weaponName, _weaponMode, _weaponPlaceholder, _pauseText, _hintText;
        private Image _healthFill, _dodgeFill, _enemyFill, _weaponArt;
        private AttackMode? _displayedMode;

        public void Initialize(BattleHudStyle style, Font fallbackFont, UnityAction pause)
        {
            _style = style;
            _font = style.Font != null ? style.Font : fallbackFont;
            _room = Frame(transform, "Room", style.RoomFrameSprite);
            _roomText = Label(_room, "Room Value", "房间 01", 28);
            Place(_roomText.rectTransform, 86, 40, 236, 58);
            _waveText = Label(_room, "Wave Value", "波次 1 / 1", 28);
            Place(_waveText.rectTransform, 332, 40, 192, 58);
            _countText = Label(_room, "Enemy Count", "剩余敌人 0", 28);
            Place(_countText.rectTransform, 536, 40, 242, 58);

            _enemy = Frame(transform, "Enemy Health", style.EnemyFrameSprite);
            _enemyText = Label(_enemy, "Enemy Value", string.Empty, 25);
            _enemyText.color = style.EnemyTextColor;
            Place(_enemyText.rectTransform, 12, 0, 556, 38);
            _enemyFill = Gauge(_enemy, "Enemy Bar", 16, 43, 548, 4,
                style.EnemyFillSprite, style.EnemyHealthColor);

            _pause = Frame(transform, "Button 暂停", style.PauseButtonSprite);
            Image pauseGraphic = _pause.Find("Artwork").GetComponent<Image>();
            pauseGraphic.raycastTarget = true;
            Button button = _pause.gameObject.AddComponent<Button>();
            button.targetGraphic = pauseGraphic;
            ColorBlock colors = button.colors;
            colors.highlightedColor = style.HoverColor;
            colors.selectedColor = style.HoverColor;
            colors.pressedColor = style.PressedColor;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(pause);
            _pauseText = Label(_pause, "Label", "暂停", 30);
            Stretch(_pauseText.rectTransform, 5);
            _pauseText.gameObject.SetActive(style.PauseButtonSprite == null);

            _dodge = Container(transform, "Dodge");
            _dodgeFill = Gauge(_dodge, "Dodge Bar", 0, 34, 440, 4,
                style.DodgeFillSprite, style.DodgeColor, false);

            _health = Container(transform, "Health");
            _healthFill = Gauge(_health, "Health Bar", 0, 0, 440, 20,
                style.HealthFillSprite, style.HealthColor, false);

            _weapon = Frame(transform, "Weapon", style.WeaponFrameSprite);
            Text weaponTitle = Label(_weapon, "Weapon Label", "当前武器", 18);
            Place(weaponTitle.rectTransform, 211, 35, 210, 30);
            RectTransform iconFrame = Frame(_weapon, "Weapon Icon Frame", style.WeaponIconFrameSprite);
            Place(iconFrame, 58, 58, 128, 120);
            _weaponArt = Picture(iconFrame, "Weapon Icon", Color.white);
            Stretch(_weaponArt.rectTransform, 18);
            _weaponArt.preserveAspect = true;
            _weaponPlaceholder = Label(iconFrame, "Icon Placeholder", "图标", 21);
            _weaponPlaceholder.color = style.MutedTextColor;
            Stretch(_weaponPlaceholder.rectTransform, 18);
            _weaponName = Label(_weapon, "Weapon Name", string.Empty, 26);
            Place(_weaponName.rectTransform, 211, 70, 210, 36);
            _weaponMode = Label(_weapon, "Weapon Mode", string.Empty, 21);
            Place(_weaponMode.rectTransform, 211, 112, 210, 30);
            Text weaponHint = Label(_weapon, "Weapon Hint", "Shift 切换 · 鼠标左键攻击", 18);
            Place(weaponHint.rectTransform, 58, 182, 366, 24);

            _hint = Frame(transform, "Next Room Hint", style.HintFrameSprite);
            _hintText = Label(_hint, "Hint Value", string.Empty, 20);
            _hintText.color = Color.black;
            Stretch(_hintText.rectTransform, 6);
            _hint.gameObject.SetActive(false);
        }

        public void ApplyLayout(Vector2 canvasSize)
        {
            if (_room == null || canvasSize.x <= 0 || canvasSize.y <= 0) return;
            float scale = Mathf.Min(canvasSize.x / 1920f, canvasSize.y / 1080f);
            Edge(_room, new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(852, 160), scale);
            Edge(_enemy, new Vector2(0.5f, 1), new Vector2(0, -192), new Vector2(580, 52), scale);
            Edge(_pause, new Vector2(0, 1), new Vector2(50, -36), new Vector2(72, 72), scale);
            Edge(_health, Vector2.zero, new Vector2(71, 47), new Vector2(440, 54), scale);
            Edge(_dodge, Vector2.zero, new Vector2(71, 121), new Vector2(440, 38), scale);
            Edge(_weapon, new Vector2(1, 0), new Vector2(-60, 72), new Vector2(460, 220), scale);
            Edge(_hint, new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(464, 80), scale);
        }

        private void OnRectTransformDimensionsChange()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
                ApplyLayout(canvas.pixelRect.size / Mathf.Max(0.001f, canvas.scaleFactor));
        }

        public void Refresh(GameManager game)
        {
            PlayerController player = game.Player;
            if (player == null || player.Health == null) return;
            _pauseText.text = GameLanguageSettings.Translate(
                game.State == GameManager.GameState.Paused ? "暂停中" : "暂停");
            _roomText.text = GameLanguageSettings.Translate(game.IsTestRoom
                ? "测试房间" : $"房间 {game.RoomNumber:00}");
            _waveText.text = GameLanguageSettings.Translate(game.ActiveRoom == null ? "波次 —" :
                $"波次 {game.ActiveRoom.WaveNumber} / {game.ActiveRoom.TotalWaves}");
            _countText.text = GameLanguageSettings.Translate(
                $"剩余敌人 {(game.ActiveRoom == null ? 0 : game.ActiveRoom.AliveCount)}");

            float healthRatio = Mathf.Clamp01(player.Health.Current / Mathf.Max(1, player.Health.Max));
            SetGauge(_healthFill, healthRatio);
            _healthFill.color = healthRatio <= 0.3f ? _style.LowHealthColor : _style.HealthColor;
            float cooldown = Mathf.Max(0.001f, game.Config.DodgeCooldown * game.DodgeCooldownMul);
            SetGauge(_dodgeFill, player.DodgeReady ? 1 :
                1 - Mathf.Clamp01(player.DodgeCooldownRemaining / cooldown));

            EnemyController target = game.ActiveRoom == null ? null :
                game.ActiveRoom.FindHudTarget(player.transform.position);
            _enemyText.text = GameLanguageSettings.Translate(target == null
                ? "敌人类型与血量 · 暂无敌人"
                : $"{target.DisplayName}   {target.Health.Current:0} / {target.Health.Max:0}");
            SetGauge(_enemyFill, target == null ? 0 :
                target.Health.Current / Mathf.Max(1, target.Health.Max));

            if (_displayedMode != player.Mode)
            {
                _displayedMode = player.Mode;
                bool ranged = player.Mode == AttackMode.Ranged;
                _weaponName.text = GameLanguageSettings.Translate(ranged ? "KEYTAR" : "电吉他");
                _weaponMode.text = GameLanguageSettings.Translate(ranged ? "远程形态" : "近战形态");
                _weaponArt.sprite = ranged ? _style.RangedWeaponSprite : _style.MeleeWeaponSprite;
                _weaponArt.gameObject.SetActive(_weaponArt.sprite != null);
                _weaponPlaceholder.gameObject.SetActive(_weaponArt.sprite == null);
            }
            _hint.gameObject.SetActive(game.PendingRoom != null);
            if (game.PendingRoom != null)
                _hintText.text = GameLanguageSettings.Translate(
                    $"下一房间 · 前往{game.GetNextRoomLabel()}");
        }

        private RectTransform Frame(Transform parent, string name, Sprite sprite)
        {
            bool fallback = sprite == null && _style.ShowFallbackFrames;
            Image border = Picture(parent, name, fallback ? _style.BorderColor : Color.clear);
            Image artwork = Picture(border.transform, "Artwork", sprite != null || fallback ? _style.PanelColor : Color.clear);
            Stretch(artwork.rectTransform, fallback ? 4 : 0);
            artwork.sprite = sprite;
            artwork.type = sprite != null && sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            return border.rectTransform;
        }

        private static RectTransform Container(Transform parent, string name)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private Image Gauge(Transform parent, string name, float x, float y, float width,
            float height, Sprite fillSprite, Color fillColor, bool showBackground = true)
        {
            Image background = Picture(parent, name, showBackground ? _style.BarBackgroundColor : Color.clear);
            background.sprite = showBackground ? _style.BarBackgroundSprite : null;
            background.type = Image.Type.Simple;
            Place(background.rectTransform, x, y, width, height);
            Image fill = Picture(background.transform, "Fill", fillColor);
            fill.sprite = fillSprite;
            fill.type = fillSprite == null ? Image.Type.Simple : Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            Stretch(fill.rectTransform, 0);
            return fill;
        }

        private Text Label(Transform parent, string name, string value, int size)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = _font;
            text.fontSize = size;
            text.color = _style.TextColor;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(size, 12);
            text.resizeTextMaxSize = size;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = GameLanguageSettings.Translate(value);
            return text;
        }

        private static Image Picture(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void SetGauge(Image image, float ratio)
        {
            image.fillAmount = Mathf.Clamp01(ratio);
            if (image.type != Image.Type.Filled)
                image.rectTransform.anchorMax = new Vector2(image.fillAmount, 1);
        }

        private static void Edge(RectTransform rect, Vector2 anchor, Vector2 position,
            Vector2 size, float scale)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position * scale;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * scale;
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
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
