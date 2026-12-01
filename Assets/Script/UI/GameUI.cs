using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ThatGameJam.Game;
using ThatGameJam.Data;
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
        private GameObject _settings;
        private GameObject _hud;
        private GameObject _pause;
        private GameObject _upgrade;
        private GameObject _gameOver;
        [SerializeField] private MainMenuStyle _mainMenuStyle;
        private MainMenuView _mainMenuView;
        [SerializeField] private BattleHudStyle _battleHudStyle;
        private BattleHudView _battleHudView;
        [SerializeField] private UpgradeChoiceStyle _upgradeChoiceStyle;
        private UpgradeChoiceView _upgradeView;
        [SerializeField] private PauseMenuStyle _pauseMenuStyle;
        private PauseMenuView _pauseView;
        [SerializeField] private SettingsStyle _settingsStyle;
        private SettingsView _settingsView;
        [SerializeField] private GameOverStyle _gameOverStyle;
        private GameOverView _gameOverView;
        private Font _font;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private bool _settingsVisible;
        private bool _showingLastResult;
        private bool _hasLastResult;
        private bool _capturedCurrentResult;
        private PlayerController _capturedResultPlayer;
        private bool _lastResultIsTestRoom;
        private EnemyType _lastResultTestEnemy;
        private int _lastResultTestCount;
        private string _lastResultRoom;
        private string _lastResultWave;
        private string _lastResultKills;
        private KeyValuePair<string, int>[] _lastResultSkills =
            new KeyValuePair<string, int>[0];
        private int _resolutionIndex;
        private int _musicVolume = 100;
        private int _sfxVolume = 100;

        private static readonly Vector2Int[] ResolutionOptions =
        {
            new Vector2Int(1920, 1080),
            new Vector2Int(1600, 900),
            new Vector2Int(1280, 720),
            new Vector2Int(1024, 576),
        };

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
                BuildSettings();
                BuildHud();
                BuildPause();
                BuildUpgrade();
                BuildGameOver();
                _settings.transform.SetAsLastSibling();
                ShowOnly(_mainMenu);
                ApplyResponsiveLayout();
                GameLanguageSettings.ApplyTo(_canvasRoot);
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
            bool noSelection = EventSystem.current == null ||
                EventSystem.current.currentSelectedGameObject == null;
            if (Game.State == GameManager.GameState.MainMenu && !_settingsVisible &&
                !_showingLastResult && noSelection &&
                (Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.KeypadEnter) ||
                 Input.GetKeyDown(KeyCode.Space)))
            {
                StartRun();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_showingLastResult && Game.State == GameManager.GameState.MainMenu)
                {
                    _showingLastResult = false;
                    RefreshNow();
                    return;
                }
                if (_settingsVisible && (Game.State == GameManager.GameState.MainMenu ||
                    Game.State == GameManager.GameState.Paused))
                {
                    CloseSettings();
                    return;
                }
                TogglePause();
            }

            RefreshState();
            if (Game.State == GameManager.GameState.Playing && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void RefreshState()
        {
            if (Game.State != GameManager.GameState.MainMenu &&
                Game.State != GameManager.GameState.Paused)
                _settingsVisible = false;

            switch (Game.State)
            {
                case GameManager.GameState.MainMenu:
                    if (_settingsVisible)
                    {
                        ShowOnly(_mainMenu, _settings);
                        RefreshSettings();
                    }
                    else if (_showingLastResult && _hasLastResult)
                    {
                        ShowOnly(_gameOver);
                        _gameOverView.RefreshSnapshot(_lastResultRoom, _lastResultWave,
                            _lastResultKills, _lastResultSkills);
                    }
                    else
                    {
                        ShowOnly(_mainMenu);
                        _mainMenuView.SetLastResultAvailable(_hasLastResult);
                    }
                    break;
                case GameManager.GameState.Playing:
                    _capturedCurrentResult = false;
                    ShowOnly(_hud);
                    RefreshHud();
                    break;
                case GameManager.GameState.Paused:
                    RefreshHud();
                    if (_settingsVisible)
                    {
                        ShowOnly(_hud, _pause, _settings);
                        _pauseView.Refresh(Game.GetSkills());
                        RefreshSettings();
                    }
                    else
                    {
                        ShowOnly(_hud, _pause);
                        _pauseView.Refresh(Game.GetSkills());
                    }
                    break;
                case GameManager.GameState.UpgradeChoice:
                    ShowOnly(_hud, _upgrade);
                    RefreshHud();
                    RefreshUpgrade();
                    break;
                case GameManager.GameState.GameOver:
                    ShowOnly(_gameOver);
                    RefreshGameOver();
                    break;
            }
        }

        /// <summary>Applies the current game state immediately for deterministic tests.</summary>
        public void RefreshNow()
        {
            if (Game == null) return;
            Initialize();
            ApplyCanvasLayout();
            ApplyResponsiveLayout();
            RefreshState();
            GameLanguageSettings.ApplyTo(_canvasRoot);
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
            scaler.referenceResolution = new Vector2(1920f, 1080f);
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
            _mainMenu = CreateScreen("Main Menu", Color.white);
            if (_mainMenuStyle == null)
                _mainMenuStyle = Resources.Load<MainMenuStyle>("UI/MainMenuStyle");
            if (_mainMenuStyle == null)
                _mainMenuStyle = ScriptableObject.CreateInstance<MainMenuStyle>();
            _mainMenuView = _mainMenu.AddComponent<MainMenuView>();
            _mainMenuView.Initialize(_mainMenuStyle, _font, StartRun, OpenLastResult,
                OpenSettings, QuitGame);
        }

        private void StartRun()
        {
            _settingsVisible = false;
            _showingLastResult = false;
            _capturedCurrentResult = false;
            ClearSelection();
            Game.StartRun();
            RefreshNow();
        }

        private void StartTestRoom(EnemyType enemyType, int count)
        {
            _settingsVisible = false;
            _showingLastResult = false;
            _capturedCurrentResult = false;
            ClearSelection();
            Game.StartTestRoom(enemyType, Mathf.Clamp(count, 1, 50));
            RefreshNow();
        }

        private void OpenLastResult()
        {
            if (!_hasLastResult || Game.State != GameManager.GameState.MainMenu) return;
            _settingsVisible = false;
            _showingLastResult = true;
            RefreshNow();
        }

        private void BuildSettings()
        {
            _settings = CreateScreen("Settings", new Color(0f, 0f, 0f, 0.32f));
            if (_settingsStyle == null)
                _settingsStyle = Resources.Load<SettingsStyle>("UI/SettingsStyle");
            if (_settingsStyle == null)
                _settingsStyle = ScriptableObject.CreateInstance<SettingsStyle>();
            _settingsView = _settings.AddComponent<SettingsView>();
            _settingsView.Initialize(_settingsStyle, _font, CloseSettings, CycleResolution,
                value => SetVolume(true, value), value => SetVolume(false, value), CycleLanguage);
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            if (_settingsView != null)
                _settingsView.Refresh(ResolutionOptions[_resolutionIndex], _musicVolume,
                    _sfxVolume, Game != null && Game.State == GameManager.GameState.Paused);
        }

        private void CycleResolution(int delta)
        {
            _resolutionIndex = (_resolutionIndex + delta) % ResolutionOptions.Length;
            if (_resolutionIndex < 0) _resolutionIndex += ResolutionOptions.Length;
            Vector2Int resolution = ResolutionOptions[_resolutionIndex];
            Screen.SetResolution(resolution.x, resolution.y, Screen.fullScreenMode);
            RefreshSettings();
        }

        private void SetVolume(bool music, int value)
        {
            if (music)
            {
                _musicVolume = Mathf.Clamp(value, 0, 100);
                Game?.SetMusicVolume(_musicVolume / 100f);
            }
            else
            {
                _sfxVolume = Mathf.Clamp(value, 0, 100);
                Game?.SetSfxVolume(_sfxVolume / 100f);
            }
            RefreshSettings();
        }

        private void CycleLanguage(int delta)
        {
            GameLanguageSettings.Cycle(delta);
            RefreshNow();
        }

        private void OpenSettings()
        {
            if (Game.State != GameManager.GameState.MainMenu &&
                Game.State != GameManager.GameState.Paused) return;
            _settingsVisible = true;
            _showingLastResult = false;
            RefreshNow();
            _settingsView.Focus();
        }

        private void CloseSettings()
        {
            _settingsVisible = false;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            RefreshNow();
            if (Game.State == GameManager.GameState.Paused)
                ClearSelection();
            else
                _mainMenuView.FocusStart();
        }

        /// <summary>
        /// Recomputes edge panels from the current Canvas bounds rather than from
        /// assumed screen coordinates. This keeps HUD content fully visible when
        /// the Game View changes aspect ratio or resolution.
        /// </summary>
        public void ApplyResponsiveLayout()
        {
            if (_canvasRoot == null) return;
            // CanvasScaler can rebuild after the root reports a zero-sized rect.
            Vector2 canvasSize = _canvas.pixelRect.size / Mathf.Max(0.001f, _canvas.scaleFactor);
            if (_mainMenuView != null) _mainMenuView.ApplyLayout(canvasSize);
            if (_battleHudView != null) _battleHudView.ApplyLayout(canvasSize);
            if (_pauseView != null) _pauseView.ApplyLayout(canvasSize);
            if (_settingsView != null) _settingsView.ApplyLayout(canvasSize);

            if (_upgradeView != null) _upgradeView.ApplyLayout(canvasSize);

            if (_gameOverView != null) _gameOverView.ApplyLayout(canvasSize);
        }

        private void BuildHud()
        {
            _hud = CreateScreen("HUD", Color.clear);
            if (_battleHudStyle == null)
                _battleHudStyle = Resources.Load<BattleHudStyle>("UI/BattleHudStyle");
            if (_battleHudStyle == null)
                _battleHudStyle = ScriptableObject.CreateInstance<BattleHudStyle>();
            _battleHudView = _hud.AddComponent<BattleHudView>();
            _battleHudView.Initialize(_battleHudStyle, _font, TogglePause);
        }

        private void BuildPause()
        {
            _pause = CreateScreen("Pause Overlay", new Color(0f, 0f, 0f, 0.55f));
            if (_pauseMenuStyle == null)
                _pauseMenuStyle = Resources.Load<PauseMenuStyle>("UI/PauseMenuStyle");
            if (_pauseMenuStyle == null)
                _pauseMenuStyle = ScriptableObject.CreateInstance<PauseMenuStyle>();
            _pauseView = _pause.AddComponent<PauseMenuView>();
            _pauseView.Initialize(_pauseMenuStyle, _font, ResumeRun, OpenSettings,
                ReturnToMainMenu, QuitGame);
        }

        private void TogglePause()
        {
            if (Game.State == GameManager.GameState.Playing) Game.PauseGame();
            else if (Game.State == GameManager.GameState.Paused)
            {
                ResumeRun();
                return;
            }
            RefreshNow();
        }

        private void ResumeRun()
        {
            _settingsVisible = false;
            Game.ResumeGame();
            RefreshNow();
        }

        private void ReturnToMainMenu()
        {
            _settingsVisible = false;
            _showingLastResult = false;
            ClearSelection();
            Game.ReturnToMainMenu();
            RefreshNow();
            // Re-enabling the main menu can cause Unity's input module to restore
            // the previously selected button during the same event callback. The
            // main menu should reopen without a stale selection highlight.
            ClearSelection();
        }

        private static void ClearSelection()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private static void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void BuildUpgrade()
        {
            _upgrade = CreateScreen("Upgrade", new Color(0f, 0f, 0f, 0.5f));
            if (_upgradeChoiceStyle == null)
                _upgradeChoiceStyle = Resources.Load<UpgradeChoiceStyle>("UI/UpgradeChoiceStyle");
            if (_upgradeChoiceStyle == null)
                _upgradeChoiceStyle = ScriptableObject.CreateInstance<UpgradeChoiceStyle>();
            _upgradeView = _upgrade.AddComponent<UpgradeChoiceView>();
            _upgradeView.Initialize(_upgradeChoiceStyle, _font, ConfirmUpgrade);
        }

        private void ConfirmUpgrade(int index)
        {
            if (Game.State != GameManager.GameState.UpgradeChoice) return;
            Game.ChooseUpgrade(index);
            RefreshNow();
        }

        private void BuildGameOver()
        {
            _gameOver = CreateScreen("Game Over", Color.white);
            if (_gameOverStyle == null)
                _gameOverStyle = Resources.Load<GameOverStyle>("UI/GameOverStyle");
            if (_gameOverStyle == null)
                _gameOverStyle = ScriptableObject.CreateInstance<GameOverStyle>();
            _gameOverView = _gameOver.AddComponent<GameOverView>();
            _gameOverView.Initialize(_gameOverStyle, _font, RestartRun, ReturnToMainMenu, QuitGame);
        }

        private void RestartRun()
        {
            if (_showingLastResult && Game.State == GameManager.GameState.MainMenu)
            {
                if (_lastResultIsTestRoom)
                    StartTestRoom(_lastResultTestEnemy, _lastResultTestCount);
                else
                    StartRun();
                return;
            }
            if (Game.State != GameManager.GameState.GameOver) return;
            if (Game.IsTestRoom)
                StartTestRoom(Game.TestEnemyType, Game.TestEnemyCount);
            else
                StartRun();
        }

        private void RefreshHud()
        {
            if (_battleHudView != null) _battleHudView.Refresh(Game);
        }

        private void RefreshUpgrade()
        {
            if (_upgradeView != null) _upgradeView.Refresh(Game);
        }

        private void RefreshGameOver()
        {
            if (!_capturedCurrentResult || _capturedResultPlayer != Game.Player)
            {
                int room = Game.ActiveRoom != null ? Game.ActiveRoom.EncounterIndex : Game.RoomNumber;
                _lastResultRoom = Game.IsTestRoom ? "关卡 测试房间" : $"关卡 {room}";
                _lastResultWave = Game.ActiveRoom == null ? "波次 —" :
                    $"波次 {Game.ActiveRoom.WaveNumber}/{Game.ActiveRoom.TotalWaves}";
                _lastResultKills = $"击杀数 {Game.KillCount}";
                _lastResultSkills = Game.GetSkills();
                _lastResultIsTestRoom = Game.IsTestRoom;
                _lastResultTestEnemy = Game.TestEnemyType;
                _lastResultTestCount = Game.TestEnemyCount;
                _hasLastResult = true;
                _capturedCurrentResult = true;
                _capturedResultPlayer = Game.Player;
            }
            if (_gameOverView != null) _gameOverView.Refresh(Game);
        }

        private void ShowOnly(params GameObject[] views)
        {
            var visible = new HashSet<GameObject>(views);
            foreach (GameObject view in new[] { _mainMenu, _settings, _hud, _pause, _upgrade, _gameOver })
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

    }
}
