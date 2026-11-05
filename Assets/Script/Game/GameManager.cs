using System.Collections.Generic;
using UnityEngine;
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
        public PlayerController Player { get; private set; }
        public RoomController ActiveRoom { get; private set; }
        public RoomController PendingRoom { get; private set; }
        public Dir? NextRoomDirection { get; private set; }
        public int RoomNumber { get; private set; }
        public int KillCount { get; private set; }
        public float RunTime =>
            _runStartTime > 0f ? Mathf.Max(0f, Time.time - _runStartTime) : 0f;

        public string[] PendingUpgrades { get; private set; } = new string[0];
        public string LastUpgrade { get; private set; } = "无";

        private readonly Dictionary<string, int> _skills = new Dictionary<string, int>();
        private Camera _camera;
        private GameState _stateBeforePause;
        private float _runStartTime;

        public float RangedDamageMul { get; private set; } = 1f;
        public float MeleeDamageMul { get; private set; } = 1f;
        public float MoveSpeedMul { get; private set; } = 1f;
        public float DodgeCooldownMul { get; private set; } = 1f;
        public float BonusMaxHp { get; private set; }

        private static readonly string[] PlaceholderSkillPool =
        {
            "占位强化 A：远程伤害 +10%",
            "占位强化 B：近战伤害 +10%",
            "占位强化 C：移动速度 +5%",
            "占位强化 D：最大 HP +10",
            "占位强化 E：闪避冷却 -10%",
            "占位强化 F：远程伤害 +15%",
        };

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
            Config = DefaultGameConfig.Create();
            Application.targetFrameRate = 60;
            Time.timeScale = 1f;

            EnsureUI();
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
            _camera.orthographicSize = Config.RoomSize.y * 0.5f + 2.2f;
            _camera.backgroundColor = new Color(0.035f, 0.052f, 0.067f);

            if (Player != null)
                _camera.transform.position = new Vector3(Player.transform.position.x,
                    Player.transform.position.y, -10f);
            else
                _camera.transform.position = new Vector3(0f, 0f, -10f);
        }

        public void StartRun()
        {
            if (Config == null) Config = DefaultGameConfig.Create();
            Time.timeScale = 1f;
            EnsureUI();
            CleanupRun();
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
            ActiveRoom.Activate();
            State = GameState.Playing;
            Time.timeScale = 1f;
        }

        private PlayerController CreatePlayer()
        {
            var playerObject = new GameObject("Player");
            var renderer = playerObject.AddComponent<SpriteRenderer>();
            renderer.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            renderer.color = new Color(0.29f, 0.87f, 0.81f);
            playerObject.transform.localScale = Vector3.one * 0.72f;
            playerObject.AddComponent<CircleCollider2D>();

            var body = playerObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            var controller = playerObject.AddComponent<PlayerController>();
            controller.Init(Config);
            if (controller.Health == null)
            {
                Debug.LogError("[Game] Player initialization failed: Health is missing.");
                Destroy(playerObject);
                return null;
            }

            controller.Health.OnDied += OnPlayerDied;
            return controller;
        }

        private RoomController SpawnRoom(Vector2Int grid, bool spawnPlayerHere)
        {
            RoomLayout layout = Config.Rooms[(RoomNumber - 1) % Config.Rooms.Count];
            RoomController room = RoomController.Load(Config, layout, Player.transform, grid,
                spawnPlayerHere);
            room.OnRoomCleared += OnRoomCleared;
            Debug.Log($"[Room] {RoomNumber}: {layout.Name} at grid {grid}");
            return room;
        }

        private void OnRoomCleared(RoomController room)
        {
            room.OnRoomCleared -= OnRoomCleared;
            if (room != ActiveRoom || State != GameState.Playing) return;

            PendingUpgrades = PickFour();
            State = GameState.UpgradeChoice;
            Time.timeScale = 0f;
        }

        private static string[] PickFour()
        {
            var pool = new List<string>(PlaceholderSkillPool);
            var picks = new string[4];
            for (int i = 0; i < picks.Length; i++)
            {
                int index = Random.Range(0, pool.Count);
                picks[i] = pool[index];
                pool.RemoveAt(index);
            }
            return picks;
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
                    (PendingRoom != null && PendingRoom.Grid == targetGrid))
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
            if (PendingRoom == null || Player == null) return;
            Vector2 playerPosition = Player.transform.position;
            if (!PendingRoom.HasEnteredFrom(ActiveRoom, playerPosition)) return;

            RoomController oldRoom = ActiveRoom;
            ActiveRoom = PendingRoom;
            PendingRoom = null;
            NextRoomDirection = null;
            // The previous room is about to disappear, so no side is traversable
            // until the next adjacent room is generated after the upgrade choice.
            ActiveRoom.SealUnapprovedSides(new HashSet<Vector2Int>());
            ActiveRoom.Activate();

            if (oldRoom != null)
            {
                oldRoom.OnRoomCleared -= OnRoomCleared;
                oldRoom.Teardown();
            }
        }

        private void ApplyUpgrade(string upgrade)
        {
            int level = _skills.TryGetValue(upgrade, out int known) ? known + 1 : 1;
            _skills[upgrade] = level;

            if (upgrade.Contains("远程伤害 +15%")) RangedDamageMul += 0.15f;
            else if (upgrade.Contains("远程伤害")) RangedDamageMul += 0.10f;
            else if (upgrade.Contains("近战伤害")) MeleeDamageMul += 0.10f;
            else if (upgrade.Contains("移动速度")) MoveSpeedMul += 0.05f;
            else if (upgrade.Contains("最大 HP"))
            {
                BonusMaxHp += 10f;
                Player.Health.Setup(Config.PlayerMaxHp + BonusMaxHp);
            }
            else if (upgrade.Contains("闪避冷却"))
                DodgeCooldownMul = Mathf.Max(0.4f, DodgeCooldownMul - 0.10f);

            Debug.Log($"[Upgrade] Lv{level}: {upgrade} | Ranged {RangedDamageMul:F2}, " +
                      $"Melee {MeleeDamageMul:F2}, Move {MoveSpeedMul:F2}, " +
                      $"DodgeCooldown {DodgeCooldownMul:F2}, BonusHP {BonusMaxHp:F0}");
        }

        public int GetSkillLevel(string upgrade) =>
            upgrade != null && _skills.TryGetValue(upgrade, out int level) ? level : 0;

        public KeyValuePair<string, int>[] GetSkills()
        {
            var result = new KeyValuePair<string, int>[_skills.Count];
            int index = 0;
            foreach (var pair in _skills)
                result[index++] = pair;
            return result;
        }

        private void ResetUpgrades()
        {
            _skills.Clear();
            RangedDamageMul = 1f;
            MeleeDamageMul = 1f;
            MoveSpeedMul = 1f;
            DodgeCooldownMul = 1f;
            BonusMaxHp = 0f;
            LastUpgrade = "无";
        }

        private void OnPlayerDied()
        {
            if (State != GameState.Playing) return;
            Debug.Log("[Game] Player died.");
            State = GameState.GameOver;
        }

        public void PauseGame()
        {
            if (State != GameState.Playing) return;
            _stateBeforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;
        }

        public void ResumeGame()
        {
            if (State != GameState.Paused) return;
            State = _stateBeforePause;
            Time.timeScale = 1f;
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            CleanupRun();
            State = GameState.MainMenu;
            SetupCamera();
        }

        private void CleanupRun()
        {
            State = GameState.MainMenu;
            Time.timeScale = 1f;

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
            // Keep the public state transition independent from Physics2D ticking
            // so doorway crossing behaves the same in play mode and editor tests.
            if (State == GameState.Playing) CheckRoomTransition();
            if (State != GameState.Playing) return;
            FollowPlayerWithCamera();
        }

        private void FollowPlayerWithCamera()
        {
            if (_camera == null || Player == null) return;
            Vector3 target = new Vector3(Player.transform.position.x,
                Player.transform.position.y, -10f);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target,
                1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        }

        public void CountKill() => KillCount++;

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
