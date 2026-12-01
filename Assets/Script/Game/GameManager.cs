using System.Collections.Generic;
using UnityEngine;
using ThatGameJam.Art;
using ThatGameJam.Core;
using ThatGameJam.Data;
using ThatGameJam.Enemy;
using ThatGameJam.Player;
using ThatGameJam.Rooms;
using ThatGameJam.UI;

namespace ThatGameJam.Game
{
    /// <summary>
    /// Owns run state and progression. Presentation and menu input live in GameUI;
    /// room construction and combat stay in their own modules.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public enum GameState { MainMenu, Playing, UpgradeChoice, GameOver, Paused }

        public static GameManager Instance { get; private set; }
        public GameUI UI { get; private set; }
        public GameState State { get; private set; } = GameState.MainMenu;
        public GameConfig Config { get; private set; }
        public EcsWorldContext EcsRuntime { get; private set; }
        public SkillRuntime SkillRuntime { get; private set; }
        public SkillModifierSnapshot SkillModifiers { get; private set; } =
            SkillModifierSnapshot.Default;
        public PlayerController Player { get; private set; }
        public RoomController ActiveRoom { get; private set; }
        public RoomController PendingRoom { get; private set; }
        public Dir? NextRoomDirection { get; private set; }
        public int RoomNumber { get; private set; }
        public int KillCount { get; private set; }
        public bool IsTestRoom { get; private set; }
        public EnemyType TestEnemyType { get; private set; } = EnemyType.StudentMelee;
        public int TestEnemyCount { get; private set; } = 1;
        public float RunTime =>
            _runStartTime > 0f ? Mathf.Max(0f, Time.time - _runStartTime) : 0f;

        public string[] PendingUpgrades { get; private set; } = new string[0];
        public string LastUpgrade { get; private set; } = "无";

        private readonly List<RoomController> _retiringRooms = new List<RoomController>();
        [SerializeField] private RoomTilemapView _roomMap;
        [SerializeField] private Sprite _playerSprite;
        [SerializeField] private Sprite _keytarSprite;
        [SerializeField] private Sprite _electricGuitarSprite;
        [Header("Camera")]
        [Tooltip("镜头可见范围的半高，数值越小，人物在画面中越大。")]
        [SerializeField, Min(1f)] private float _cameraOrthographicSize = 6.5f;
        [Tooltip("镜头平时追踪玩家的平滑时间。")]
        [SerializeField, Min(0.05f)] private float _cameraFollowSmoothTime = 0.18f;
        [Tooltip("跨房间时镜头移动到新房间的平滑时间。")]
        [SerializeField, Min(0.05f)] private float _cameraTransitionSmoothTime = 0.22f;
        [Tooltip("镜头平时追踪玩家的最大移动速度。")]
        [SerializeField, Min(0.1f)] private float _cameraFollowMaxSpeed = 30f;
        [Tooltip("跨房间时镜头的最大移动速度。")]
        [SerializeField, Min(0.1f)] private float _cameraTransitionMaxSpeed = 32f;
        private Camera _camera;
        private Vector3 _cameraVelocity;
        private bool _cameraTransitioning;
        private GameState _stateBeforePause;
        private float _runStartTime;
        [Header("Audio")]
        [SerializeField] private AudioClip _combatMusic;
        [SerializeField] private AudioClip _menuMusic;
        [SerializeField, Min(0f)] private float _musicFadeDuration = 0.35f;
        private AudioManager _audioManager;
        private AudioClip _lastRequestedMusic;
        private bool _audioWarningLogged;

        // 兼容旧 UI/编辑器测试的公开倍率入口，实际来源是正式技能运行时。
        public float RangedDamageMul => SkillModifiers.RangedDamageMultiplier;
        public float MeleeDamageMul => SkillModifiers.MeleeDamageMultiplier;
        public float MoveSpeedMul => SkillModifiers.MoveSpeedMultiplier;
        public float DodgeCooldownMul => SkillModifiers.DodgeCooldownMultiplier;
        public float BonusMaxHp => SkillModifiers.BonusMaximumHitPoints;

        private void Awake()
        {
            InitializeRuntime();
        }

        /// <summary>Explicit initialization for runtime and deterministic tests.</summary>
        public void InitializeRuntime()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && _roomMap != null)
                _roomMap.gameObject.SetActive(false);
            Config = DefaultGameConfig.Create();
            SkillRuntime = new SkillRuntime(Config.Skills);
            if (EcsRuntime == null)
            {
                EcsRuntime = new EcsWorldContext();
            }
            Application.targetFrameRate = 60;
            Time.timeScale = 1f;

            EnsureAudio();
            EnsureUI();
            UpdateMusicForState(true);
        }

        private void Start()
        {
            EnsureUI();
            SetupCamera();
        }

        private void EnsureUI()
        {
            if (UI != null) return;
            UI = GetComponent<GameUI>();
            if (UI == null) UI = gameObject.AddComponent<GameUI>();
            UI.Initialize();
        }

        private void SetupCamera()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                _camera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
                cameraObject.AddComponent<AudioListener>();
            }

            _camera.orthographic = true;
            _camera.orthographicSize = Mathf.Max(1f, _cameraOrthographicSize);
            _camera.backgroundColor = new Color(0.035f, 0.052f, 0.067f);

            if (Player != null)
                _camera.transform.position = new Vector3(Player.transform.position.x,
                    Player.transform.position.y, -10f);
            else
                _camera.transform.position = new Vector3(0f, 0f, -10f);

            ResetCameraMotion();
            _camera.transform.position = ClampCameraToMap(_camera.transform.position);
        }

        private void ResetCameraMotion()
        {
            _cameraVelocity = Vector3.zero;
            _cameraTransitioning = false;
        }

        public void StartRun()
        {
            StartSession(false, EnemyType.StudentMelee, 1);
        }

        /// <summary>
        /// Starts a single-room behavior test. The regular room, progression and
        /// upgrade flow remain unchanged when this mode is not selected.
        /// </summary>
        public void StartTestRoom(EnemyType enemyType, int enemyCount)
        {
            StartSession(true, enemyType, enemyCount);
        }

        private void StartSession(bool testRoom, EnemyType enemyType, int enemyCount)
        {
            if (Config == null) Config = DefaultGameConfig.Create();
            Time.timeScale = 1f;
            EnsureUI();
            CleanupRun();
            IsTestRoom = testRoom;
            TestEnemyType = enemyType;
            TestEnemyCount = Mathf.Clamp(enemyCount, 1, 50);
            RoomNumber = 1;
            KillCount = 0;
            _runStartTime = Time.time;
            ResetUpgrades();
            PendingUpgrades = new string[0];
            NextRoomDirection = null;

            SetupCamera();
            Player = CreatePlayer();
            if (Player == null) return;

            ActiveRoom = SpawnRoom(Vector2Int.zero, spawnPlayerHere: true);
            EcsRuntime?.SetPosition(Player.EcsEntity, Player.transform.position);
            SyncPlayerEcsModifiers();
            ActiveRoom.Activate();
            _camera.transform.position = ClampCameraToMap(new Vector3(
                Player.transform.position.x, Player.transform.position.y, -10f));
            State = GameState.Playing;
            Time.timeScale = 1f;
            UpdateMusicForState();
        }

        private PlayerController CreatePlayer()
        {
            var playerObject = new GameObject("Player");
            GameArtLibrary art = GameArtLibrary.Load();
            Sprite playerSprite = art != null && art.PlayerIdle != null
                ? art.PlayerIdle
                : _playerSprite;
            var renderer = playerObject.AddComponent<SpriteRenderer>();
            renderer.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            renderer.color = playerSprite != null ? Color.white
                : new Color(0.29f, 0.87f, 0.81f);
            playerObject.transform.localScale = Vector3.one;
            playerObject.AddComponent<CircleCollider2D>();

            var body = playerObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            var controller = playerObject.AddComponent<PlayerController>();
            controller.Init(Config, playerSprite, _keytarSprite, _electricGuitarSprite);
            controller.ApplyArt(art);
            // 先建立兼容 API（Health、Rigidbody2D 等），再注册到 ECS。
            // 这样 BindEcs 可以把配置和初始生命值一次性写入组件。
            controller.BindEcs(EcsRuntime);
            if (controller.Health == null)
            {
                Debug.LogError("[Game] Player initialization failed: Health is missing.");
                Destroy(playerObject);
                return null;
            }

            controller.Health.OnDied += OnPlayerDied;
            controller.Health.DamageModifier = amount =>
                SkillRuntime == null ? amount : SkillRuntime.ModifyPlayerIncomingDamage(this, amount);
            controller.Health.DamageAbsorber = amount =>
                SkillRuntime == null ? amount : SkillRuntime.AbsorbPlayerDamage(amount);
            controller.Health.OnDamaged += OnPlayerDamaged;
            return controller;
        }

        private RoomController SpawnRoom(Vector2Int grid, bool spawnPlayerHere)
        {
            RoomLayout layout = IsTestRoom
                ? CreateTestRoomLayout()
                : Config.Rooms[(RoomNumber - 1) % Config.Rooms.Count];
            RoomController room = RoomController.Load(Config, layout, Player.transform, grid,
                spawnPlayerHere, IsTestRoom ? int.MaxValue : RoomNumber, _roomMap);
            room.OnRoomCleared += OnRoomCleared;
            Debug.Log($"[Room] {RoomNumber}: {layout.Name} at grid {grid}");
            return room;
        }

        private RoomLayout CreateTestRoomLayout()
        {
            RoomLayout source = Config.Rooms.Count > 0 ? Config.Rooms[0] : null;
            var layout = new RoomLayout
            {
                Name = "测试房间",
                PlayerSpawn = source == null ? new Vector2(0f, -4f) : source.PlayerSpawn,
            };

            if (source != null)
                layout.Obstacles.AddRange(source.Obstacles);

            for (int i = 0; i < TestEnemyCount; i++)
                layout.Wave1.Add(TestEnemyType);
            return layout;
        }

        private void OnRoomCleared(RoomController room)
        {
            room.OnRoomCleared -= OnRoomCleared;
            if (room != ActiveRoom || State != GameState.Playing) return;

            if (IsTestRoom)
            {
                Debug.Log($"[TestRoom] Cleared {TestEnemyType} x{TestEnemyCount}.");
                return;
            }

            SkillRuntime?.OnRoomCleared(Player);
            PendingUpgrades = SkillRuntime == null ? new string[0] : SkillRuntime.PickFour();
            State = GameState.UpgradeChoice;
            Time.timeScale = 0f;
            UpdateMusicForState();
        }

        public void ChooseUpgrade(int index)
        {
            if (State != GameState.UpgradeChoice ||
                PendingUpgrades == null ||
                index < 0 ||
                index >= PendingUpgrades.Length)
                return;

            LastUpgrade = PendingUpgrades[index];
            ApplyUpgrade(LastUpgrade);
            PendingUpgrades = new string[0];
            Time.timeScale = 1f;
            RoomNumber++;
            SpawnAdjacentRoom(ActiveRoom);
            State = GameState.Playing;
            UpdateMusicForState();
        }

        private void SpawnAdjacentRoom(RoomController fromRoom)
        {
            if (fromRoom == null) return;

            var directions = new List<Dir> { Dir.Right, Dir.Up, Dir.Left, Dir.Down };
            for (int i = 0; i < directions.Count; i++)
            {
                int swap = Random.Range(i, directions.Count);
                (directions[i], directions[swap]) = (directions[swap], directions[i]);
            }

            foreach (Dir direction in directions)
            {
                Vector2Int targetGrid = fromRoom.Grid + RoomController.Offset(direction);
                if ((ActiveRoom != null && ActiveRoom.Grid == targetGrid) ||
                    (PendingRoom != null && PendingRoom.Grid == targetGrid) ||
                    _retiringRooms.Exists(room => room != null && room.Grid == targetGrid))
                    continue;

                fromRoom.Connect(direction);
                PendingRoom = SpawnRoom(targetGrid, spawnPlayerHere: false);
                PendingRoom.Connect(RoomController.Opposite(direction));
                NextRoomDirection = direction;
                return;
            }
        }

        private void CheckRoomTransition()
        {
            if (ActiveRoom == null || PendingRoom == null || Player == null) return;
            Vector2 playerPosition = Player.transform.position;
            Collider2D playerBody = Player.GetComponent<Collider2D>();
            if (playerBody != null)
            {
                // Trigger as soon as the body clears the shared edge, so closing
                // the entrance cannot push the player back into the old room.
                Vector2Int direction = PendingRoom.Grid - ActiveRoom.Grid;
                Bounds bodyBounds = playerBody.bounds;
                playerPosition = (Vector2)bodyBounds.center - new Vector2(
                    direction.x * bodyBounds.extents.x,
                    direction.y * bodyBounds.extents.y);
            }
            if (!PendingRoom.HasEnteredFrom(ActiveRoom, playerPosition)) return;

            RoomController oldRoom = ActiveRoom;
            ActiveRoom = PendingRoom;
            PendingRoom = null;
            NextRoomDirection = null;
            // Close the entrance immediately; the previous room stays visible
            // only until the camera has finished moving past it.
            ActiveRoom.SealUnapprovedSides(new HashSet<Vector2Int>());
            ActiveRoom.Activate();
            EcsRuntime?.SetPosition(Player.EcsEntity, Player.transform.position);
            // Keep the current velocity so the camera eases through the doorway
            // instead of restarting from a static point when the target changes.
            _cameraTransitioning = true;

            if (oldRoom != null)
            {
                oldRoom.OnRoomCleared -= OnRoomCleared;
                oldRoom.RetireForTransition();
                oldRoom.enabled = false;
                _retiringRooms.Add(oldRoom);
            }
        }

        private void ApplyUpgrade(string skillId)
        {
            if (SkillRuntime == null || string.IsNullOrEmpty(skillId)) return;
            int level = SkillRuntime.AddSkill(skillId);
            SyncPlayerEcsModifiers();
            Debug.Log($"[Upgrade] Lv{level}: {SkillCatalog.NameOf(skillId)} ({skillId})");
        }

        /// <summary>
        /// 把本局强化倍率同步到玩家的 ECS 修饰组件。强化数值仍由 GameManager
        /// 负责累计，但战斗和移动系统只读取 ECS 数据，避免两套倍率来源漂移。
        /// </summary>
        private void SyncPlayerEcsModifiers()
        {
            if (EcsRuntime == null || Player == null)
            {
                return;
            }

            SkillModifiers = SkillRuntime == null
                ? SkillModifierSnapshot.Default
                : SkillRuntime.BuildModifiers(this);
            EcsRuntime.SetPlayerModifiers(Player.EcsEntity,
                SkillModifiers.RangedDamageMultiplier,
                SkillModifiers.MeleeDamageMultiplier,
                SkillModifiers.AllDamageMultiplier,
                SkillModifiers.MoveSpeedMultiplier,
                SkillModifiers.RangedIntervalMultiplier,
                SkillModifiers.MeleeIntervalMultiplier,
                SkillModifiers.DodgeCooldownMultiplier,
                SkillModifiers.IncomingDamageMultiplier,
                SkillModifiers.MeleeRangeMultiplier,
                SkillModifiers.NextAttackDamageMultiplier,
                SkillModifiers.RangedSubsequentDamageMultiplier,
                SkillModifiers.RangedAdditionalTargets,
                SkillModifiers.BonusMaximumHitPoints);
        }

        public int GetSkillLevel(string skillId) =>
            SkillRuntime == null ? 0 : SkillRuntime.GetLevel(skillId);

        public KeyValuePair<string, int>[] GetSkills()
        {
            return SkillRuntime == null ? new KeyValuePair<string, int>[0] : SkillRuntime.Snapshot();
        }

        private void ResetUpgrades()
        {
            SkillRuntime?.Reset();
            SkillModifiers = SkillModifierSnapshot.Default;
            LastUpgrade = "无";
        }

        private void OnPlayerDied()
        {
            if (State != GameState.Playing) return;
            Debug.Log("[Game] Player died.");
            State = GameState.GameOver;
            Time.timeScale = 0f;
            UpdateMusicForState();
        }

        public void PauseGame()
        {
            if (State != GameState.Playing) return;
            _stateBeforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;
            UpdateMusicForState();
        }

        public void ResumeGame()
        {
            if (State != GameState.Paused) return;
            State = _stateBeforePause;
            Time.timeScale = 1f;
            UpdateMusicForState();
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            CleanupRun();
            IsTestRoom = false;
            State = GameState.MainMenu;
            SetupCamera();
            UpdateMusicForState();
        }

        private void CleanupRun()
        {
            State = GameState.MainMenu;
            Time.timeScale = 1f;
            _audioManager?.StopAllSfx();

            if (ActiveRoom != null)
            {
                ActiveRoom.OnRoomCleared -= OnRoomCleared;
                ActiveRoom.Teardown();
            }
            if (PendingRoom != null)
            {
                PendingRoom.OnRoomCleared -= OnRoomCleared;
                PendingRoom.Teardown();
            }
            ActiveRoom = null;
            PendingRoom = null;
            NextRoomDirection = null;
            foreach (RoomController room in _retiringRooms)
            {
                if (room != null) room.Teardown();
            }
            _retiringRooms.Clear();

            DestroyTrackedRunObjects();
            if (Player != null)
            {
                DestroyRuntimeObject(Player.gameObject);
            }
            Player = null;

            DestroyTrackedRunObjects();
            foreach (RoomController room in FindObjectsOfType<RoomController>())
            {
                if (room == null) continue;
                DestroyRuntimeObject(room.gameObject);
            }
            foreach (EnemyController enemy in FindObjectsOfType<EnemyController>())
            {
                if (enemy == null) continue;
                DestroyRuntimeObject(enemy.gameObject);
            }

            // GameObject 清理和 ECS 清理分开执行。前者处理 Unity 视图，后者
            // 一次性移除所有实体及组件，保证下一局不会复用旧句柄或旧生命值。
            if (EcsRuntime != null)
            {
                EcsRuntime.Reset();
            }

            Time.timeScale = 1f;
            _runStartTime = 0f;
            RoomNumber = 0;
        }

        private static void DestroyTrackedRunObjects()
        {
            foreach (ThatGameJam.Combat.Projectile projectile
                     in FindObjectsOfType<ThatGameJam.Combat.Projectile>())
            {
                if (projectile == null) continue;
                DestroyRuntimeObject(projectile.gameObject);
            }
        }

        private static void DestroyRuntimeObject(GameObject target)
        {
            if (target == null) return;
            target.SetActive(false);
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void Update()
        {
            UpdateMusicForState();

            if (State == GameState.Playing && EcsRuntime != null)
            {
                SkillRuntime?.Tick(Time.deltaTime);
                SyncPlayerEcsModifiers();
                // ECS 先推进一帧逻辑，随后再检测房间门口。这样玩家在本帧
                // 走过门时，状态切换仍然只发生一次，并且编辑器测试可以
                // 继续直接调用 CheckRoomTransition 验证同一条路径。
                EcsRuntime.Update(Time.deltaTime);
            }

            // Keep the public state transition independent from Physics2D ticking
            // so doorway crossing behaves the same in play mode and editor tests.
            if (State == GameState.Playing) CheckRoomTransition();
        }

        public void SetMusicVolume(float normalizedVolume)
        {
            EnsureAudio();
            if (_audioManager != null)
            {
                _audioManager.SetBgmVolume(normalizedVolume);
            }
        }

        public void SetSfxVolume(float normalizedVolume)
        {
            EnsureAudio();
            if (_audioManager != null)
            {
                _audioManager.SetSfxVolume(normalizedVolume);
            }
        }

        public AudioClip CurrentMusicClip => _audioManager == null
            ? null
            : _audioManager.CurrentBgmClip;

        private void EnsureAudio()
        {
            if (_audioManager == null)
            {
                _audioManager = GetComponent<AudioManager>();
                if (_audioManager == null)
                {
                    _audioManager = gameObject.AddComponent<AudioManager>();
                }
            }

            if (_combatMusic == null)
            {
                _combatMusic = Resources.Load<AudioClip>("Audio/Project_71");
            }

            if (_menuMusic == null)
            {
                _menuMusic = Resources.Load<AudioClip>("Audio/untitled");
            }

            if ((_combatMusic == null || _menuMusic == null) && !_audioWarningLogged)
            {
                Debug.LogWarning("[Audio] BGM clips are missing. Expected " +
                    "Resources/Audio/Project_71.wav and Resources/Audio/untitled.wav.");
                _audioWarningLogged = true;
            }
        }

        private void UpdateMusicForState(bool force = false)
        {
            EnsureAudio();
            if (_audioManager == null) return;

            bool combatState = State == GameState.Playing || State == GameState.UpgradeChoice;
            AudioClip desired = combatState ? _combatMusic : _menuMusic;
            if (!force && desired == _lastRequestedMusic) return;

            _lastRequestedMusic = desired;
            if (desired == null)
            {
                _audioManager.StopBgm(_musicFadeDuration);
                return;
            }

            _audioManager.PlayBgm(desired, _musicFadeDuration);
        }

        private void LateUpdate()
        {
            if (_camera == null || ActiveRoom == null) return;
            if (State == GameState.Playing) FollowPlayerWithCamera(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Unity 固定步进只负责把时间交给 ECS 固定更新系统；玩家和敌人的
        /// MonoBehaviour FixedUpdate 在接入 ECS 后会自动让出驱动权。
        /// </summary>
        private void FixedUpdate()
        {
            if (State == GameState.Playing && EcsRuntime != null)
            {
                EcsRuntime.FixedUpdate(Time.fixedDeltaTime);
            }
        }

        private void FollowPlayerWithCamera(float deltaTime)
        {
            if (_camera == null || Player == null) return;
            Vector3 target = ClampCameraToMap(new Vector3(Player.transform.position.x,
                Player.transform.position.y, -10f));

            // Room creation and tilemap work can produce one long frame exactly
            // when the player crosses a doorway. Cap the integration step so that
            // a hitch cannot turn into a visible camera teleport.
            float stepDelta = Mathf.Clamp(deltaTime, 0f, 1f / 30f);
            float smoothTime = _cameraTransitioning
                ? Mathf.Max(0.05f, _cameraTransitionSmoothTime)
                : Mathf.Max(0.05f, _cameraFollowSmoothTime);
            float maxSpeed = _cameraTransitioning
                ? Mathf.Max(0.1f, _cameraTransitionMaxSpeed)
                : Mathf.Max(0.1f, _cameraFollowMaxSpeed);
            Vector3 position = Vector3.SmoothDamp(_camera.transform.position, target,
                ref _cameraVelocity, smoothTime, maxSpeed, stepDelta);
            position.z = -10f;

            // Avoid leaving a sub-pixel tail forever. The snap is only allowed
            // after the damped motion is already visually at its destination.
            if (_cameraTransitioning && Vector3.Distance(position, target) < 0.05f)
            {
                position = target;
                _cameraVelocity = Vector3.zero;
            }
            _camera.transform.position = position;
            CleanupRetiringRooms();

            if (_cameraTransitioning && _retiringRooms.Count == 0 &&
                Vector3.Distance(_camera.transform.position, target) < 0.05f)
            {
                _cameraTransitioning = false;
            }
        }

        private void CleanupRetiringRooms()
        {
            Vector2 halfView = new Vector2(_camera.orthographicSize * _camera.aspect,
                _camera.orthographicSize);
            Vector2 viewMin = (Vector2)_camera.transform.position - halfView;
            Vector2 viewMax = (Vector2)_camera.transform.position + halfView;
            const float edgeTolerance = 0.01f;
            for (int i = _retiringRooms.Count - 1; i >= 0; i--)
            {
                RoomController room = _retiringRooms[i];
                if (room != null)
                {
                    Vector2 roomMin = room.Center - room.RoomSize * 0.5f;
                    Vector2 roomMax = room.Center + room.RoomSize * 0.5f;
                    if (viewMin.x < roomMax.x - edgeTolerance &&
                        viewMax.x > roomMin.x + edgeTolerance &&
                        viewMin.y < roomMax.y - edgeTolerance &&
                        viewMax.y > roomMin.y + edgeTolerance) continue;
                    room.Teardown();
                }
                _retiringRooms.RemoveAt(i);
            }
        }

        private Vector3 ClampCameraToMap(Vector3 position)
        {
            if (!TryGetCameraBounds(out Bounds bounds)) return position;

            float aspect = Mathf.Max(0.0001f, _camera.aspect);
            // Fit the zoom to one room so opening/closing a connection cannot
            // change the orthographic size midway through the transition.
            Vector2 roomSize = ActiveRoom != null ? ActiveRoom.RoomSize : (Vector2)bounds.size;
            float maxHalfHeight = Mathf.Min(roomSize.y * 0.5f, roomSize.x * 0.5f / aspect);
            _camera.orthographicSize = Mathf.Min(Mathf.Max(1f, _cameraOrthographicSize),
                maxHalfHeight);
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * aspect;
            float horizontalRange = Mathf.Max(0f, bounds.extents.x - halfWidth);
            float verticalRange = Mathf.Max(0f, bounds.extents.y - halfHeight);
            position.x = Mathf.Clamp(position.x, bounds.center.x - horizontalRange,
                bounds.center.x + horizontalRange);
            position.y = Mathf.Clamp(position.y, bounds.center.y - verticalRange,
                bounds.center.y + verticalRange);
            return position;
        }

        private bool TryGetCameraBounds(out Bounds bounds)
        {
            if (ActiveRoom != null)
            {
                bounds = new Bounds(ActiveRoom.Center, ActiveRoom.RoomSize);
                // Adjacent rooms share an edge and dimensions, so their combined
                // floor remains a rectangle while the connecting door is open.
                if (PendingRoom != null)
                    bounds.Encapsulate(new Bounds(PendingRoom.Center, PendingRoom.RoomSize));
                return bounds.size.x > 0f && bounds.size.y > 0f;
            }

            if (_roomMap != null && _roomMap.TryGetRoomBounds(out bounds)) return true;
            bounds = new Bounds(Vector3.zero, Config != null ? (Vector3)Config.RoomSize : Vector3.zero);
            return bounds.size.x > 0f && bounds.size.y > 0f;
        }

        public void CountKill() => KillCount++;

        private void OnPlayerDamaged(float current, float maximum)
        {
            SkillRuntime?.OnPlayerDamaged(this, current, maximum);
        }

        public void DamageEnemiesInRadius(Vector2 center, float radius, float damage,
            EnemyController excluded)
        {
            if (damage <= 0f || radius <= 0f) return;
            float sqrRadius = radius * radius;
            IEnumerable<EnemyController> enemies = ActiveRoom == null
                ? FindObjectsOfType<EnemyController>()
                : ActiveRoom.GetEnemiesForTest();
            foreach (EnemyController enemy in enemies)
            {
                if (enemy == null || enemy == excluded || enemy.Health == null ||
                    enemy.Health.IsDead) continue;
                if (((Vector2)enemy.transform.position - center).sqrMagnitude > sqrRadius)
                    continue;
                enemy.Health.TakeDamage(damage);
            }
        }

        public string GetNextRoomLabel()
        {
            if (!NextRoomDirection.HasValue) return string.Empty;
            switch (NextRoomDirection.Value)
            {
                case Dir.Right: return "右侧";
                case Dir.Left: return "左侧";
                case Dir.Up: return "上方";
                default: return "下方";
            }
        }
    }
}
