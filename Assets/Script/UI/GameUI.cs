using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ThatGameJam.Game;
using ThatGameJam.Player;

namespace ThatGameJam.UI
{
    /// <summary>
    /// Runtime-built UGUI presentation. Game rules remain in GameManager; this
    /// component only reflects state and turns button presses into public actions.
    /// </summary>
    public sealed class GameUI : MonoBehaviour
    {
        private Canvas _canvas;
        private RectTransform _canvasRoot;
        private GameObject _mainMenu;
        private GameObject _hud;
        private GameObject _pause;
        private GameObject _upgrade;
        private GameObject _gameOver;
        private Text _hpText;
        private Image _hpFill;
        private Text _modeText;
        private Text _dodgeText;
        private Text _roomText;
        private Text _roomDetail;
        private Text _nextRoom;
        private GameObject _nextRoomHint;
        private Text _skills;
        private RectTransform _healthPanel;
        private RectTransform _modePanel;
        private RectTransform _roomPanel;
        private RectTransform _skillsPanel;
        private RectTransform _nextRoomPanel;
        private RectTransform _upgradeGrid;
        private RectTransform _upgradeHeader;
        private RectTransform _pausePanel;
        private RectTransform _gameOverPanel;
        private readonly Text[] _gameOverValues = new Text[3];
        private readonly Text[] _gameOverLabels = new Text[3];
        private readonly Button[] _gameOverButtons = new Button[2];
        private readonly Text[] _upgradeTitles = new Text[4];
        private readonly Text[] _upgradeDetails = new Text[4];
        private Font _font;
        private Button _startButton;
        private int _lastScreenWidth;
        private int _lastScreenHeight;

        private static readonly Color Background = new Color(0.024f, 0.038f, 0.049f, 1f);
        private static readonly Color Panel = new Color(0.048f, 0.075f, 0.09f, 0.97f);
        private static readonly Color Border = new Color(0.17f, 0.31f, 0.33f, 1f);
        private static readonly Color Accent = new Color(0.36f, 0.9f, 0.77f, 1f);
        private static readonly Color TextMain = new Color(0.9f, 0.95f, 0.94f, 1f);
        private static readonly Color TextMuted = new Color(0.53f, 0.65f, 0.66f, 1f);
        private static readonly Color Danger = new Color(0.93f, 0.36f, 0.37f, 1f);

        private GameManager Game => GameManager.Instance;

        private void Awake()
        {
            if (Game != null && Game.UI != null && Game.UI != this)
            {
                enabled = false;
                return;
            }
            Initialize();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_canvasRoot != null) ApplyCanvasLayout();
        }

        /// <summary>Builds the canvas. Safe to call again if the component was re-enabled.</summary>
        public void Initialize()
        {
            if (_canvasRoot != null) return;
            try
            {
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                BuildCanvas();
                BuildMainMenu();
                BuildHud();
                BuildPause();
                BuildUpgrade();
                BuildGameOver();
                ShowOnly(_mainMenu);
                ApplyResponsiveLayout();
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
                throw;
            }
        }

        private void Update()
        {
            if (Game == null) return;
            Initialize();
            if (_canvasRoot != null && _canvasRoot.rect.width <= 0f)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_canvasRoot);
            }
            if (_lastScreenWidth != Screen.width || _lastScreenHeight != Screen.height)
            {
                ApplyCanvasLayout();
                ApplyResponsiveLayout();
            }
            HandlePointerFallback();

            if (Game.State == GameManager.GameState.MainMenu &&
                (Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.KeypadEnter) ||
                 Input.GetKeyDown(KeyCode.Space)))
            {
                StartRun();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (Game.State == GameManager.GameState.Playing) Game.PauseGame();
                else if (Game.State == GameManager.GameState.Paused) Game.ResumeGame();
            }

            switch (Game.State)
            {
                case GameManager.GameState.MainMenu:
                    ShowOnly(_mainMenu);
                    break;
                case GameManager.GameState.Playing:
                    ShowOnly(_hud);
                    RefreshHud();
                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(null);
                    break;
                case GameManager.GameState.Paused:
                    ShowOnly(_hud, _pause);
                    RefreshHud();
                    break;
                case GameManager.GameState.UpgradeChoice:
                    ShowOnly(_upgrade);
                    RefreshUpgrade();
                    break;
                case GameManager.GameState.GameOver:
                    ShowOnly(_gameOver);
                    RefreshGameOver();
                    break;
            }
        }

        private void HandlePointerFallback()
        {
            if (Game.State != GameManager.GameState.MainMenu ||
                !Input.GetMouseButtonDown(0))
                return;

            float screenHeight = Mathf.Max(1f, Screen.height);
            if (Input.mousePosition.y > screenHeight * 0.4f &&
                Input.mousePosition.y < screenHeight * 0.8f &&
                Mathf.Abs(Input.mousePosition.x - Screen.width * 0.5f) <
                Screen.width * 0.2f)
            {
                StartRun();
            }
        }

        /// <summary>Applies the current game state immediately for deterministic tests.</summary>
        public void RefreshNow()
        {
            if (Game == null) return;
            Initialize();
            ApplyCanvasLayout();
            ApplyResponsiveLayout();
            switch (Game.State)
            {
                case GameManager.GameState.MainMenu:
                    ShowOnly(_mainMenu);
                    break;
                case GameManager.GameState.Playing:
                    ShowOnly(_hud);
                    RefreshHud();
                    break;
                case GameManager.GameState.Paused:
                    ShowOnly(_hud, _pause);
                    RefreshHud();
                    break;
                case GameManager.GameState.UpgradeChoice:
                    ShowOnly(_upgrade);
                    RefreshUpgrade();
                    break;
                case GameManager.GameState.GameOver:
                    ShowOnly(_gameOver);
                    RefreshGameOver();
                    break;
            }
        }

        /// <summary>Returns the current Canvas-space bounds for runtime layout checks.</summary>
        public Rect GetCanvasRect() =>
            _canvasRoot == null || _canvasRoot.rect.width <= 0f ||
            _canvasRoot.rect.height <= 0f
                ? new Rect(0f, 0f, Mathf.Max(1f, Screen.width),
                    Mathf.Max(1f, Screen.height))
                : _canvasRoot.rect;

        public RectTransform GetCanvasTransform() => _canvasRoot;

        public RectTransform GetHudTransform() => _hud == null ? null :
            (RectTransform)_hud.transform;

        private void BuildCanvas()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var eventObject = new GameObject("EventSystem");
                eventObject.AddComponent<EventSystem>();
                eventObject.AddComponent<StandaloneInputModule>();
            }

            var canvasObject = new GameObject("Rei UI");
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            _canvasRoot = canvasObject.GetComponent<RectTransform>();
            ApplyCanvasLayout();
        }

        private void ApplyCanvasLayout()
        {
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _canvasRoot.anchorMin = Vector2.zero;
            _canvasRoot.anchorMax = Vector2.one;
            _canvasRoot.offsetMin = Vector2.zero;
            _canvasRoot.offsetMax = Vector2.zero;
            _canvasRoot.pivot = new Vector2(0.5f, 0.5f);
            _canvasRoot.sizeDelta = Vector2.zero;
            ApplyResponsiveLayout();
        }

        private void BuildMainMenu()
        {
            _mainMenu = CreateScreen("Main Menu", Background);
            Text title = CreateText(_mainMenu.transform, "REI", 76, FontStyle.Bold,
                TextAnchor.MiddleCenter, TextMain);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -92f), new Vector2(720f, 96f));

            Text subtitle = CreateText(_mainMenu.transform, "节奏之外，生存之内", 23,
                FontStyle.Bold, TextAnchor.MiddleCenter, Accent);
            Anchor(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -164f), new Vector2(600f, 38f));

            RectTransform panel = CreatePanel(_mainMenu.transform, "Main Panel", Panel, Border);
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -52f), new Vector2(470f, 286f));

            Text heading = CreateText(panel, "无尽生存", 22, FontStyle.Bold,
                TextAnchor.MiddleLeft, TextMain);
            heading.rectTransform.anchorMin = new Vector2(0f, 1f);
            heading.rectTransform.anchorMax = new Vector2(1f, 1f);
            heading.rectTransform.offsetMin = new Vector2(28f, -62f);
            heading.rectTransform.offsetMax = new Vector2(-28f, -22f);

            Text description = CreateText(panel, "清理房间，选择强化，继续深入", 16,
                FontStyle.Normal, TextAnchor.MiddleLeft, TextMuted);
            description.rectTransform.anchorMin = new Vector2(0f, 1f);
            description.rectTransform.anchorMax = new Vector2(1f, 1f);
            description.rectTransform.offsetMin = new Vector2(28f, -103f);
            description.rectTransform.offsetMax = new Vector2(-28f, -69f);

            _startButton = CreateButton(panel, "开始游戏", new Vector2(0f, 28f),
                new Vector2(414f, 50f), Accent, StartRun);
            CreateButton(panel, "退出", new Vector2(0f, -36f), new Vector2(414f, 50f),
                Border, Application.Quit);

            Text controls = CreateText(_mainMenu.transform,
                "WASD 移动   鼠标攻击   Shift 切换形态   Space 闪避   Esc 暂停", 13,
                FontStyle.Normal, TextAnchor.MiddleCenter, TextMuted);
            Anchor(controls.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(800f, 26f));
        }

        private void StartRun()
        {
            Game.StartRun();
            ShowOnly(_hud);
            RefreshHud();
        }

        /// <summary>
        /// Recomputes edge panels from the current Canvas bounds rather than from
        /// assumed screen coordinates. This keeps HUD content fully visible when
        /// the Game View changes aspect ratio or resolution.
        /// </summary>
        public void ApplyResponsiveLayout()
        {
            if (_canvasRoot == null) return;
            Vector2 size = GetCanvasRect().size;
            float width = Mathf.Max(320f, size.x);
            float height = Mathf.Max(240f, size.y);
            float margin = Mathf.Clamp(Mathf.Min(width, height) * 0.018f, 10f, 24f);
            float healthWidth = Mathf.Clamp(width * 0.22f, 210f, 282f);
            float modeWidth = Mathf.Clamp(width * 0.2f, 200f, 260f);
            float bottomPanelWidth = Mathf.Clamp(width * 0.36f, 250f, 460f);
            float roomWidth = Mathf.Clamp(width * 0.23f, 220f, 300f);

            if (_healthPanel != null)
                SizeEdge(_healthPanel, new Vector2(0f, 1f), new Vector2(margin, -margin),
                    new Vector2(healthWidth, 96f));
            if (_modePanel != null)
                SizeEdge(_modePanel, new Vector2(1f, 0f), new Vector2(-margin, margin),
                    new Vector2(modeWidth, 106f));
            if (_roomPanel != null)
                SizeEdge(_roomPanel, new Vector2(0.5f, 1f), new Vector2(0f, -margin),
                    new Vector2(roomWidth, 66f));
            if (_skillsPanel != null)
                SizeEdge(_skillsPanel, new Vector2(0f, 0f), new Vector2(margin, margin),
                    new Vector2(bottomPanelWidth, 104f));
            if (_nextRoomPanel != null)
                SizeEdge(_nextRoomPanel, new Vector2(0.5f, 0f),
                    new Vector2(0f, margin + 92f), new Vector2(310f, 42f));

            if (_pausePanel != null)
            {
                _pausePanel.anchorMin = new Vector2(0.5f, 0.5f);
                _pausePanel.anchorMax = new Vector2(0.5f, 0.5f);
                _pausePanel.pivot = new Vector2(0.5f, 0.5f);
                _pausePanel.anchoredPosition = Vector2.zero;
                _pausePanel.sizeDelta = new Vector2(
                    Mathf.Min(372f, width - margin * 2f),
                    Mathf.Min(264f, height - margin * 2f));
            }

            if (_upgradeHeader != null)
            {
                SizeEdge(_upgradeHeader, new Vector2(0.5f, 1f),
                    new Vector2(0f, -margin),
                    new Vector2(Mathf.Min(700f, width - margin * 2f), 102f));
            }

            if (_upgradeGrid != null)
            {
                float available = Mathf.Max(320f, width - margin * 2f);
                float cardWidth = Mathf.Clamp((available - 48f) / 4f, 180f, 254f);
                float totalWidth = cardWidth * 4f + 16f * 3f;
                _upgradeGrid.anchorMin = new Vector2(0.5f, 0.5f);
                _upgradeGrid.anchorMax = new Vector2(0.5f, 0.5f);
                _upgradeGrid.pivot = new Vector2(0.5f, 0.5f);
                _upgradeGrid.anchoredPosition = new Vector2(0f, -Mathf.Min(34f, height * 0.08f));
                _upgradeGrid.sizeDelta = new Vector2(totalWidth, Mathf.Min(382f, height - 190f));

                for (int i = 0; i < _upgradeGrid.childCount; i++)
                {
                    var card = _upgradeGrid.GetChild(i) as RectTransform;
                    if (card == null) continue;
                    card.anchorMin = new Vector2(0f, 0.5f);
                    card.anchorMax = new Vector2(0f, 0.5f);
                    card.pivot = new Vector2(0.5f, 0.5f);
                    card.anchoredPosition = new Vector2(cardWidth * 0.5f +
                        i * (cardWidth + 16f), 0f);
                    card.sizeDelta = new Vector2(cardWidth,
                        Mathf.Max(220f, Mathf.Min(382f, height - 190f)));
                }
            }

            if (_gameOverPanel != null)
            {
                _gameOverPanel.anchorMin = new Vector2(0.5f, 0.5f);
                _gameOverPanel.anchorMax = new Vector2(0.5f, 0.5f);
                _gameOverPanel.pivot = new Vector2(0.5f, 0.5f);
                _gameOverPanel.anchoredPosition = Vector2.zero;
                float panelWidth = Mathf.Min(610f, width - margin * 2f);
                float panelHeight = Mathf.Min(410f, height - margin * 2f);
                _gameOverPanel.sizeDelta = new Vector2(panelWidth, panelHeight);
                for (int i = 0; i < _gameOverButtons.Length; i++)
                {
                    if (_gameOverButtons[i] == null) continue;
                    RectTransform button = _gameOverButtons[i].GetComponent<RectTransform>();
                    button.anchoredPosition = new Vector2((i == 0 ? -1f : 1f) *
                        (panelWidth * 0.25f + 4f), -182f);
                    button.sizeDelta = new Vector2(
                        Mathf.Min(270f, panelWidth * 0.42f), 48f);
                }

                if (_gameOverValues[0] != null)
                {
                    float statWidth = Mathf.Clamp((panelWidth - 66f) / 3f, 120f, 166f);
                    float gap = Mathf.Clamp((panelWidth - 56f - statWidth * 3f) / 2f,
                        6f, 12f);
                    for (int i = 0; i < _gameOverValues.Length; i++)
                    {
                        if (_gameOverValues[i] == null) continue;
                        RectTransform stat = _gameOverValues[i].rectTransform;
                        stat.anchorMin = new Vector2(0.5f, 0.5f);
                        stat.anchorMax = new Vector2(0.5f, 0.5f);
                        stat.pivot = new Vector2(0.5f, 0.5f);
                        stat.anchoredPosition = new Vector2(
                            (i - 1) * (statWidth + gap), 72f);
                        stat.sizeDelta = new Vector2(statWidth, 72f);
                        if (_gameOverLabels[i] != null)
                        {
                            RectTransform labelRect = _gameOverLabels[i].rectTransform;
                            labelRect.anchorMin = new Vector2(0.5f, 0.5f);
                            labelRect.anchorMax = new Vector2(0.5f, 0.5f);
                            labelRect.pivot = new Vector2(0.5f, 0.5f);
                            labelRect.anchoredPosition = new Vector2(
                                (i - 1) * (statWidth + gap), 17f);
                            labelRect.sizeDelta = new Vector2(statWidth, 24f);
                        }
                    }
                }
            }
        }

        private static void SizeEdge(RectTransform rect, Vector2 anchor, Vector2 position,
            Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private void BuildHud()
        {
            _hud = CreateScreen("HUD", Color.clear);

            _healthPanel = CreatePanel(_hud.transform, "Health", Panel, Border);
            AnchorRect(_healthPanel, new Vector2(0f, 1f), new Vector2(20f, -20f),
                new Vector2(264f, 96f));

            Text healthLabel = CreateText(_healthPanel, "生命值", 13, FontStyle.Normal,
                TextAnchor.MiddleLeft, TextMuted);
            healthLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            healthLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
            healthLabel.rectTransform.anchoredPosition = new Vector2(18f, -17f);
            healthLabel.rectTransform.sizeDelta = new Vector2(120f, 22f);

            _hpText = CreateText(_healthPanel, "100 / 100", 23, FontStyle.Bold,
                TextAnchor.MiddleLeft, TextMain);
            _hpText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _hpText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _hpText.rectTransform.anchoredPosition = new Vector2(18f, -47f);
            _hpText.rectTransform.sizeDelta = new Vector2(226f, 30f);

            RectTransform hpBar = CreatePanel(_healthPanel, "Health Bar Background",
                new Color(0.14f, 0.19f, 0.21f), Color.clear);
            hpBar.anchorMin = new Vector2(0f, 0f);
            hpBar.anchorMax = new Vector2(1f, 0f);
            hpBar.offsetMin = new Vector2(18f, 13f);
            hpBar.offsetMax = new Vector2(-18f, 27f);

            var fillObject = new GameObject("Health Fill");
            fillObject.transform.SetParent(hpBar, false);
            _hpFill = fillObject.AddComponent<Image>();
            _hpFill.color = Accent;
            RectTransform fillRect = _hpFill.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            _modePanel = CreatePanel(_hud.transform, "Mode", Panel, Border);
            AnchorRect(_modePanel, new Vector2(1f, 0f), new Vector2(-20f, 20f),
                new Vector2(246f, 106f));

            _modeText = CreateText(_modePanel, "远程形态", 19, FontStyle.Bold,
                TextAnchor.MiddleLeft, Accent);
            _modeText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _modeText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _modeText.rectTransform.offsetMin = new Vector2(18f, -58f);
            _modeText.rectTransform.offsetMax = new Vector2(-18f, -12f);

            _dodgeText = CreateText(_modePanel, "SHIFT 切换形态\nSPACE 闪避 · 就绪", 13,
                FontStyle.Normal, TextAnchor.MiddleLeft, TextMuted);
            _dodgeText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _dodgeText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _dodgeText.rectTransform.offsetMin = new Vector2(18f, 10f);
            _dodgeText.rectTransform.offsetMax = new Vector2(-18f, -56f);

            _roomPanel = CreatePanel(_hud.transform, "Room", Panel, Border);
            Anchor(_roomPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(260f, 66f));
            _roomText = CreateText(_roomPanel, "房间 01", 20, FontStyle.Bold,
                TextAnchor.MiddleCenter, TextMain);
            Anchor(_roomText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -18f), new Vector2(-24f, 28f));
            _roomDetail = CreateText(_roomPanel, "波次 1/1 · 敌人 0", 13,
                FontStyle.Normal, TextAnchor.MiddleCenter, TextMuted);
            Anchor(_roomDetail.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 14f), new Vector2(-24f, 20f));

            _skillsPanel = CreatePanel(_hud.transform, "Skills", Panel, Border);
            _skills = CreateText(_skillsPanel, "本局强化\n尚无强化", 13, FontStyle.Normal,
                TextAnchor.LowerLeft, TextMuted);
            Stretch(_skills.rectTransform, 16f);

            RectTransform hint = CreatePanel(_hud.transform, "Next Room Hint",
                Panel, new Color(0.22f, 0.69f, 0.61f, 0.85f));
            _nextRoomPanel = hint;
            _nextRoomHint = hint.gameObject;
            Anchor(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(310f, 42f));
            _nextRoom = CreateText(hint, string.Empty, 15, FontStyle.Bold,
                TextAnchor.MiddleCenter, Accent);
            RectTransform hintLabel = _nextRoom.rectTransform;
            hintLabel.anchorMin = Vector2.zero;
            hintLabel.anchorMax = Vector2.one;
            hintLabel.offsetMin = Vector2.zero;
            hintLabel.offsetMax = Vector2.zero;
            _nextRoomHint.SetActive(false);
        }

        private void BuildPause()
        {
            _pause = CreateScreen("Pause Overlay", new Color(0f, 0f, 0f, 0.55f));
            RectTransform panel = CreatePanel(_pause.transform, "Pause Panel", Panel, Border);
            _pausePanel = panel;
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(372f, 264f));
            Text title = CreateText(panel, "已暂停", 25, FontStyle.Bold,
                TextAnchor.MiddleLeft, TextMain);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.offsetMin = new Vector2(28f, -78f);
            title.rectTransform.offsetMax = new Vector2(-28f, -24f);
            CreateButton(panel, "继续游戏", new Vector2(0f, 26f), new Vector2(314f, 48f),
                Accent, () => Game.ResumeGame());
            CreateButton(panel, "回到主菜单", new Vector2(0f, -38f), new Vector2(314f, 48f),
                Border, () => Game.ReturnToMainMenu());
        }

        private void BuildUpgrade()
        {
            _upgrade = CreateScreen("Upgrade", new Color(0.024f, 0.04f, 0.05f, 0.98f));
            RectTransform titlePanel = CreatePanel(_upgrade.transform, "Upgrade Header",
                Panel, Border);
            _upgradeHeader = titlePanel;
            Anchor(titlePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -62f), new Vector2(700f, 102f));
            Text title = CreateText(titlePanel, "选择强化", 25, FontStyle.Bold,
                TextAnchor.MiddleLeft, TextMain);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.offsetMin = new Vector2(22f, -52f);
            title.rectTransform.offsetMax = new Vector2(-22f, -12f);
            Text subtitle = CreateText(titlePanel, "本轮房间已清理。当前为流程占位选项。",
                13, FontStyle.Normal, TextAnchor.MiddleLeft, TextMuted);
            subtitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            subtitle.rectTransform.anchorMax = new Vector2(1f, 0f);
            subtitle.rectTransform.offsetMin = new Vector2(22f, 12f);
            subtitle.rectTransform.offsetMax = new Vector2(-22f, 36f);

            _upgradeGrid = new GameObject("Upgrade Grid").AddComponent<RectTransform>();
            _upgradeGrid.SetParent(_upgrade.transform, false);
            _upgradeGrid.anchorMin = new Vector2(0.5f, 0.5f);
            _upgradeGrid.anchorMax = new Vector2(0.5f, 0.5f);
            _upgradeGrid.pivot = new Vector2(0.5f, 0.5f);

            const float cardWidth = 254f;
            const float spacing = 16f;
            const float total = cardWidth * 4f + spacing * 3f;
            for (int i = 0; i < 4; i++)
            {
                RectTransform card = CreatePanel(_upgradeGrid, "Upgrade Card " + i,
                    Panel, Border);
                card.anchorMin = new Vector2(0f, 0.5f);
                card.anchorMax = new Vector2(0f, 0.5f);
                card.pivot = new Vector2(0.5f, 0.5f);
                card.anchoredPosition = new Vector2(
                    cardWidth * 0.5f + i * (cardWidth + spacing), 0f);
                card.sizeDelta = new Vector2(cardWidth, 382f);

                Image categoryImage = CreateImage(card, "Accent", Accent);
                Anchor(categoryImage.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(44f, -44f), new Vector2(42f, 42f));

                _upgradeTitles[i] = CreateText(card, "强化", 18, FontStyle.Bold,
                    TextAnchor.UpperLeft, TextMain);
                _upgradeTitles[i].rectTransform.anchorMin = new Vector2(0f, 1f);
                _upgradeTitles[i].rectTransform.anchorMax = new Vector2(1f, 1f);
                _upgradeTitles[i].rectTransform.offsetMin = new Vector2(18f, -146f);
                _upgradeTitles[i].rectTransform.offsetMax = new Vector2(-18f, -82f);

                _upgradeDetails[i] = CreateText(card, "类别\n等级 0 → 1", 14,
                    FontStyle.Normal, TextAnchor.UpperLeft, TextMuted);
                _upgradeDetails[i].rectTransform.anchorMin = Vector2.zero;
                _upgradeDetails[i].rectTransform.anchorMax = Vector2.one;
                _upgradeDetails[i].rectTransform.offsetMin = new Vector2(18f, 18f);
                _upgradeDetails[i].rectTransform.offsetMax = new Vector2(-18f, -154f);

                int index = i;
                Button choose = CreateButton(card, "选择", new Vector2(0f, -154f),
                    new Vector2(cardWidth - 36f, 42f), Accent,
                    () => Game.ChooseUpgrade(index));
                choose.gameObject.name = "Button Choose";
            }
            _upgradeGrid.sizeDelta = new Vector2(total, 382f);
            _upgradeGrid.anchoredPosition = new Vector2(0f, -34f);
        }

        private void BuildGameOver()
        {
            _gameOver = CreateScreen("Game Over", new Color(0.024f, 0.038f, 0.049f, 0.98f));
            RectTransform panel = CreatePanel(_gameOver.transform, "Result", Panel, Border);
            _gameOverPanel = panel;
            Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(610f, 432f));
            Text title = CreateText(panel, "本局结算", 25, FontStyle.Bold,
                TextAnchor.MiddleLeft, TextMain);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.offsetMin = new Vector2(28f, -72f);
            title.rectTransform.offsetMax = new Vector2(-28f, -18f);

            string[] labels = { "到达房间", "击杀", "存活时间" };
            const float statsTop = -146f;
            const float statWidth = 166f;
            const float statsGap = 10f;
            for (int i = 0; i < labels.Length; i++)
            {
                Text value = CreateText(panel, "--", 32, FontStyle.Bold,
                    TextAnchor.MiddleCenter, Accent);
                _gameOverValues[i] = value;
                value.name = "Result " + i;
                Anchor(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f),
                    new Vector2((i - 1) * (statWidth + statsGap), statsTop),
                    new Vector2(statWidth, 72f));
                Text label = CreateText(panel, labels[i], 13, FontStyle.Normal,
                    TextAnchor.LowerCenter, TextMuted);
                _gameOverLabels[i] = label;
                Anchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f),
                    new Vector2((i - 1) * (statWidth + statsGap), statsTop - 54f),
                    new Vector2(statWidth, 24f));
            }

            Text lastUpgrade = CreateText(panel, "最后强化：无", 15, FontStyle.Normal,
                TextAnchor.MiddleLeft, TextMuted);
            lastUpgrade.name = "Last Upgrade";
            lastUpgrade.rectTransform.anchorMin = new Vector2(0f, 1f);
            lastUpgrade.rectTransform.anchorMax = new Vector2(1f, 1f);
            lastUpgrade.rectTransform.offsetMin = new Vector2(28f, -260f);
            lastUpgrade.rectTransform.offsetMax = new Vector2(-28f, -226f);

            _gameOverButtons[0] = CreateButton(panel, "再来一局",
                new Vector2(-167f, -182f), new Vector2(270f, 48f), Accent,
                () => Game.StartRun());
            _gameOverButtons[1] = CreateButton(panel, "回到主菜单",
                new Vector2(167f, -182f), new Vector2(270f, 48f), Border,
                () => Game.ReturnToMainMenu());
        }

        private void RefreshHud()
        {
            if (Game.Player == null || Game.Player.Health == null) return;
            PlayerController player = Game.Player;
            _hpText.text = $"{player.Health.Current:0} / {player.Health.Max:0}";
            float ratio = Mathf.Clamp01(player.Health.Current / Mathf.Max(1f, player.Health.Max));
            _hpFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            _hpFill.color = ratio <= 0.3f ? Danger : Accent;
            bool ranged = player.Mode == AttackMode.Ranged;
            _modeText.text = ranged ? "远程形态  KEYTAR" : "近战形态  电吉他";
            _modeText.color = ranged ? new Color(0.97f, 0.79f, 0.34f)
                : new Color(0.43f, 0.82f, 0.98f);
            _dodgeText.text = player.DodgeReady
                ? "SHIFT 切换形态\nSPACE 闪避 · 就绪"
                : $"SHIFT 切换形态\nSPACE 闪避 · {player.DodgeCooldownRemaining:0.0}s";
            _roomText.text = $"房间 {Game.RoomNumber:00}";
            _roomDetail.text = Game.ActiveRoom == null
                ? string.Empty
                : $"波次 {Game.ActiveRoom.WaveNumber}/{Game.ActiveRoom.TotalWaves} · 敌人 {Game.ActiveRoom.AliveCount}";

            KeyValuePair<string, int>[] skills = Game.GetSkills();
            string skillText = "本局强化";
            if (skills.Length == 0) skillText += "\n尚无强化";
            else
            {
                for (int i = 0; i < skills.Length && i < 4; i++)
                    skillText += $"\n{ShortSkillName(skills[i].Key)}  Lv{skills[i].Value}";
            }
            _skills.text = skillText;

            _nextRoomHint.SetActive(Game.PendingRoom != null);
            if (Game.PendingRoom != null)
                _nextRoom.text = $"下一房间 · 前往{Game.GetNextRoomLabel()}";
        }

        private void RefreshUpgrade()
        {
            for (int i = 0; i < 4; i++)
            {
                if (Game.PendingUpgrades == null || i >= Game.PendingUpgrades.Length)
                {
                    _upgradeTitles[i].text = "暂无选项";
                    _upgradeDetails[i].text = string.Empty;
                    continue;
                }

                string upgrade = Game.PendingUpgrades[i];
                int level = Game.GetSkillLevel(upgrade);
                _upgradeTitles[i].text = UpgradeName(upgrade);
                _upgradeDetails[i].text =
                    $"类别  {UpgradeCategory(upgrade)}\n\n等级  {level} → {level + 1}\n\n" +
                    "选择后进入下一房间。";
            }
        }

        private void RefreshGameOver()
        {
            if (_gameOverValues[0] == null) return;
            _gameOverValues[0].text = Game.RoomNumber.ToString("00");
            _gameOverValues[1].text = Game.KillCount.ToString("00");
            _gameOverValues[2].text = FormatTime(Game.RunTime);
            Transform last = _gameOverPanel == null ? null : _gameOverPanel.Find("Last Upgrade");
            if (last != null)
                last.GetComponent<Text>().text =
                    "最后强化：" + ShortSkillName(Game.LastUpgrade);
        }

        private void ShowOnly(params GameObject[] views)
        {
            var visible = new HashSet<GameObject>(views);
            foreach (GameObject view in new[] { _mainMenu, _hud, _pause, _upgrade, _gameOver })
            {
                if (view != null) view.SetActive(visible.Contains(view));
            }
        }

        private GameObject CreateScreen(string name, Color background)
        {
            var screenObject = new GameObject(name);
            screenObject.transform.SetParent(_canvasRoot, false);
            var rect = screenObject.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            screenObject.AddComponent<StretchToParent>();
            if (background.a > 0.001f)
            {
                Image image = screenObject.AddComponent<Image>();
                image.color = background;
                image.raycastTarget = background.a > 0.5f;
            }
            return screenObject;
        }

        private RectTransform CreatePanel(Transform parent, string name, Color fill,
            Color border)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            Image image = go.AddComponent<Image>();
            image.color = border;

            var inner = new GameObject("Fill");
            inner.transform.SetParent(go.transform, false);
            var innerRect = inner.AddComponent<RectTransform>();
            Stretch(innerRect, 1f);
            var innerImage = inner.AddComponent<Image>();
            innerImage.color = fill;
            innerImage.raycastTarget = false;
            return rect;
        }

        private Button CreateButton(Transform parent, string text, Vector2 position,
            Vector2 size, Color accent, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject("Button " + text);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            Anchor(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                position, size);
            Image image = go.AddComponent<Image>();
            image.color = accent;
            var button = go.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.07f, 1.07f, 1.07f);
            colors.pressedColor = new Color(0.77f, 0.77f, 0.77f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            button.targetGraphic = image;
            button.onClick.AddListener(action);

            // A visible initial selection makes keyboard and gamepad navigation
            // deterministic; mouse input remains independent of this focus.
            if (parent.name == "Main Panel" && text == "开始游戏")
            {
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(go);
            }

            Text label = CreateText(go.transform, text, 16, FontStyle.Bold,
                TextAnchor.MiddleCenter, text == "退出" || text == "回到主菜单" ? TextMain : Background);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            return button;
        }

        private Text CreateText(Transform parent, string text, int size, FontStyle style,
            TextAnchor alignment, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            Text label = go.AddComponent<Text>();
            label.font = _font;
            label.fontSize = size;
            label.fontStyle = style;
            label.alignment = alignment;
            label.color = color;
            label.text = text;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void AnchorRect(RectTransform rect, Vector2 anchor,
            Vector2 position, Vector2 size)
        {
            SizeEdge(rect, anchor, position, size);
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{total / 60}:{total % 60:00}";
        }

        private static string ShortSkillName(string upgrade)
        {
            if (string.IsNullOrEmpty(upgrade)) return "无";
            if (upgrade.Contains("远程伤害")) return "远程";
            if (upgrade.Contains("近战伤害")) return "近战";
            if (upgrade.Contains("移动速度")) return "移速";
            if (upgrade.Contains("最大 HP")) return "生命";
            if (upgrade.Contains("闪避")) return "闪避";
            return upgrade.Length > 6 ? upgrade.Substring(0, 6) : upgrade;
        }

        private static string UpgradeName(string upgrade)
        {
            if (string.IsNullOrEmpty(upgrade)) return string.Empty;
            int separator = upgrade.IndexOf('：');
            return separator < 0 ? upgrade : upgrade.Substring(separator + 1);
        }

        private static string UpgradeCategory(string upgrade)
        {
            if (upgrade.Contains("伤害")) return "攻击";
            if (upgrade.Contains("移动") || upgrade.Contains("闪避")) return "机动";
            if (upgrade.Contains("HP")) return "生存";
            return "属性";
        }
    }
}
