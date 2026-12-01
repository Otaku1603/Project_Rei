using System.Collections.Generic;
using UnityEngine;
using ThatGameJam.Data;
using ThatGameJam.Enemy;

namespace ThatGameJam.Rooms
{
    public enum Dir { Right, Up, Left, Down }

    /// <summary>
    /// A data-driven room placed on a shared world grid. Neighbouring rooms use
    /// matching door openings, and enemies do not activate until the player enters.
    /// </summary>
    public sealed class RoomController : MonoBehaviour
    {
        public const float DoorHalfWidth = 1.25f;

        private readonly List<EnemyController> _alive = new List<EnemyController>();
        private readonly Dictionary<Dir, List<GameObject>> _sideParts =
            new Dictionary<Dir, List<GameObject>>();
        private readonly HashSet<Dir> _connectedSides = new HashSet<Dir>();
        private readonly HashSet<GameObject> _ownedObjects = new HashSet<GameObject>();

        private GameConfig _config;
        private RoomLayout _layout;
        private RoomTilemapView _mapView;
        private Vector2 _roomSize;
        private Transform _player;
        private Pathfinder _pathfinder;
        private readonly Dictionary<float, Pathfinder> _enemyPathfinders =
            new Dictionary<float, Pathfinder>();
        private int _waveIndex;
        private bool _active;
        private bool _cleared;

        public Vector2Int Grid { get; private set; }
        public Vector2 Center { get; private set; }
        public int EncounterIndex { get; private set; }
        public bool IsActive => _active;
        public int AliveCount => _alive.Count;
        public System.Collections.Generic.List<EnemyController> GetEnemiesForTest() =>
            new System.Collections.Generic.List<EnemyController>(_alive);
        public int WaveNumber => Mathf.Clamp(_waveIndex + 1, 1, TotalWaves);
        public int TotalWaves => _layout != null && _layout.Wave2.Count > 0 ? 2 : 1;
        public System.Action<RoomController> OnRoomCleared;

        /// <summary>HUD target from this room only: boss / elite priority, then nearest.</summary>
        public EnemyController FindHudTarget(Vector2 playerPosition)
        {
            EnemyController target = null;
            float closest = float.PositiveInfinity;
            foreach (EnemyController enemy in _alive)
            {
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.Health == null ||
                    enemy.Health.IsDead) continue;
                float distance = ((Vector2)enemy.transform.position - playerPosition).sqrMagnitude;
                int priority = Mathf.Max(0, enemy.Tier - 2);
                int targetPriority = target == null ? -1 : Mathf.Max(0, target.Tier - 2);
                if (priority < targetPriority ||
                    (priority == targetPriority && distance >= closest)) continue;
                target = enemy;
                closest = distance;
            }
            return target;
        }

        private float Width => _roomSize.x;
        private float Height => _roomSize.y;

        public static RoomController Load(GameConfig config, RoomLayout layout,
            Transform player, Vector2Int grid, bool spawnPlayerHere,
            int encounterIndex = 1, RoomTilemapView mapTemplate = null)
        {
            var root = new GameObject($"Room_{grid.x}_{grid.y}_{layout.Name}");
            var room = root.AddComponent<RoomController>();
            room._config = config;
            room._layout = layout;
            room._player = player;
            room.Grid = grid;
            room.EncounterIndex = Mathf.Max(1, encounterIndex);
            room._roomSize = config.RoomSize;
            Vector2 origin = Vector2.zero;
            if (mapTemplate != null && mapTemplate.TryGetRoomBounds(out Bounds mapBounds))
            {
                // Match room spacing to the authored floor so neighbouring floors
                // meet at doorways without stretching or moving individual layers.
                room._roomSize = mapBounds.size;
                origin = mapBounds.center;
            }
            room.Center = origin + new Vector2(grid.x * room.Width, grid.y * room.Height);
            room.Build(mapTemplate);
            room._pathfinder = new Pathfinder(room.Center, room.RoomSize, layout.Obstacles);

            if (spawnPlayerHere)
                player.position = room.Center + layout.PlayerSpawn;

            return room;
        }

        public Pathfinder GetPathfinder() => _pathfinder;

        public Pathfinder GetPathfinder(float collisionRadius)
        {
            float radius = Mathf.Max(0.2f, collisionRadius);
            if (!_enemyPathfinders.TryGetValue(radius, out Pathfinder finder))
            {
                finder = new Pathfinder(Center, RoomSize, _layout.Obstacles, radius);
                _enemyPathfinders.Add(radius, finder);
            }
            return finder;
        }

        private void Build(RoomTilemapView mapTemplate)
        {
            if (mapTemplate != null)
            {
                var map = Instantiate(mapTemplate, transform, true);
                // The runtime template is hidden. Enable its clone before asking
                // Tilemap for layoutGrid or cell coordinates; those need OnEnable.
                map.gameObject.SetActive(true);
                if (map.Place(new Vector2(Grid.x * Width, Grid.y * Height)))
                {
                    map.name = mapTemplate.name;
                    _mapView = map;
                }
                else DestroyRoomObject(map.gameObject);
            }

            if (_mapView == null) BuildPlaceholderFloor();

            foreach (Dir direction in Directions)
                RebuildSide(direction, false);

            foreach (Obstacle obstacle in _layout.Obstacles)
            {
                CreateWorldRect("Obstacle", Center + obstacle.Center, obstacle.Size,
                    new Color(0.19f, 0.25f, 0.29f), true);
            }
        }

        private void BuildPlaceholderFloor()
        {
            var floor = new GameObject("Floor");
            _ownedObjects.Add(floor);
            floor.transform.SetParent(transform, false);
            floor.transform.position = new Vector3(Center.x, Center.y, 1f);
            floor.transform.localScale = new Vector3(Width, Height, 1f);
            var floorRenderer = floor.AddComponent<SpriteRenderer>();
            floorRenderer.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
            floorRenderer.color = (Grid.x + Grid.y) % 2 == 0
                ? new Color(0.055f, 0.078f, 0.098f)
                : new Color(0.065f, 0.089f, 0.11f);
        }

        public void Connect(Dir direction)
        {
            if (!_connectedSides.Add(direction)) return;
            RebuildSide(direction, true);
        }

        public bool HasOpening(Dir direction) => _connectedSides.Contains(direction);
        public int OpeningCount => _connectedSides.Count;

        public Vector2 RoomSize => new Vector2(Width, Height);

        public Vector2 GetSidePoint(Dir direction)
        {
            Vector2 normal = DirectionVector(direction);
            bool horizontal = direction == Dir.Up || direction == Dir.Down;
            float halfDepth = horizontal ? Height * 0.5f : Width * 0.5f;
            return Center + normal * (halfDepth + 1.05f);
        }

        /// <summary>
        /// Permanently closes a shared doorway after the player crosses into this
        /// room. The visit previous room is destroyed, so leaving through that edge
        /// would otherwise expose empty world space.
        /// </summary>
        public void SealSide(Dir direction)
        {
            _connectedSides.Remove(direction);
            RebuildSide(direction, false);
        }

        /// <summary>
        /// After arriving, the previous room is gone. Close every side that has no
        /// generated neighbour so the player cannot leave the playable region.
        /// </summary>
        public void SealUnapprovedSides(System.Collections.Generic.HashSet<Vector2Int> neighbours)
        {
            foreach (Dir direction in Directions)
            {
                Vector2Int neighbour = Grid + Offset(direction);
                if (!neighbours.Contains(neighbour))
                {
                    _connectedSides.Remove(direction);
                    RebuildSide(direction, false);
                }
            }
        }

        public void Activate()
        {
            if (_active) return;
            _active = true;
            StartWave(0);
        }

        /// <summary>
        /// Keeps the room's floor and walls visible while the camera crosses the
        /// doorway, but retires its combat actors immediately.
        /// </summary>
        public void RetireForTransition()
        {
            _active = false;
            for (int index = 0; index < _alive.Count; index++)
            {
                EnemyController enemy = _alive[index];
                if (enemy != null) enemy.DestroyFromEcs();
            }
            _alive.Clear();
        }

        private void RebuildSide(Dir direction, bool hasDoor)
        {
            if (_sideParts.TryGetValue(direction, out List<GameObject> oldParts))
            {
                foreach (GameObject part in oldParts)
                {
                    if (part == null) continue;
                    DestroyRoomObject(part);
                }
            }

            if (_mapView != null)
            {
                _mapView.SetDoor(direction, hasDoor);
                return;
            }

            var parts = new List<GameObject>();
            _sideParts[direction] = parts;

            bool horizontal = direction == Dir.Up || direction == Dir.Down;
            float length = horizontal ? Width : Height;
            Vector2 normal = DirectionVector(direction);
            float halfDepth = horizontal ? Height * 0.5f : Width * 0.5f;
            Vector2 boundary = Center + normal * halfDepth;
            Vector2 inside = boundary - normal * 0.16f;
            const float wallDepth = 0.32f;
            var wallColor = new Color(0.22f, 0.29f, 0.33f);

            if (!hasDoor)
            {
                Vector2 size = horizontal
                    ? new Vector2(length + wallDepth, wallDepth)
                    : new Vector2(wallDepth, length + wallDepth);
                parts.Add(CreateWorldRect("Wall", inside, size, wallColor, true));
                return;
            }

            float segmentLength = (length - DoorHalfWidth * 2f) * 0.5f;
            Vector2 tangent = horizontal ? Vector2.right : Vector2.up;
            Vector2 offset = tangent * (DoorHalfWidth + segmentLength * 0.5f);
            Vector2 segmentSize = horizontal
                ? new Vector2(segmentLength, wallDepth)
                : new Vector2(wallDepth, segmentLength);

            parts.Add(CreateWorldRect("Wall", inside + offset, segmentSize, wallColor, true));
            parts.Add(CreateWorldRect("Wall", inside - offset, segmentSize, wallColor, true));

            Vector2 thresholdSize = horizontal
                ? new Vector2(DoorHalfWidth * 2f, 0.12f)
                : new Vector2(0.12f, DoorHalfWidth * 2f);
            parts.Add(CreateWorldRect("DoorThreshold", boundary - normal * 0.45f,
                thresholdSize, new Color(0.18f, 0.83f, 0.76f, 0.72f), false));
        }

        private GameObject CreateWorldRect(string objectName, Vector2 center, Vector2 size,
            Color color, bool collider, bool visible = true)
        {
            var go = new GameObject(objectName);
            _ownedObjects.Add(go);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(center.x, center.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            if (visible)
            {
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = ThatGameJam.Combat.PlaceholderSprite.Square;
                renderer.color = color;
            }

            if (collider) go.AddComponent<BoxCollider2D>();
            return go;
        }

        private void StartWave(int waveIndex)
        {
            if (!_active || _cleared) return;
            _waveIndex = waveIndex;

            while (_waveIndex < 2 && CurrentWaveCount(_waveIndex) == 0)
                _waveIndex++;

            if (_waveIndex >= 2)
            {
                CompleteRoom();
                return;
            }

            foreach (EnemyType type in CurrentWave)
            {
                EnemyStats stats = EnemyConfigCatalog.Get(_config, type);
                // 老场景可能仍使用只有旧字段的 GameConfig 资产。只要 HP 有效，
                // 就允许它走 EnemyController 的兼容攻击档案，不因新增字段为空
                // 而让原来的波次悄悄消失。
                if (stats.MaxHp <= 0f ||
                    (stats.EarliestRoom > 0 && EncounterIndex < stats.EarliestRoom))
                {
                    Debug.LogWarning($"[Room] Skip enemy {type}: not available in " +
                        $"encounter {EncounterIndex}.");
                    continue;
                }

                Pathfinder finder = GetPathfinder(stats.CollisionRadius);
                Vector2 spawnPosition = FindSpawnPosition(finder);
                EnemyController enemy = EnemyController.Create(type, stats, spawnPosition, _player);
                enemy.SetPathfinder(finder);
                enemy.OnDied += OnEnemyDied;
                _alive.Add(enemy);
            }
        }

        /// <summary>Deterministic test hook for validating configured reinforcement.</summary>
        public void StartWaveForTest(int waveIndex)
        {
            foreach (EnemyController enemy in _alive)
                if (enemy != null)
                    DestroyRoomObject(enemy.gameObject);
            _alive.Clear();
            StartWave(waveIndex);
        }

        private List<EnemyType> CurrentWave =>
            _waveIndex == 0 ? _layout.Wave1 : _layout.Wave2;

        private int CurrentWaveCount(int wave) =>
            wave == 0 ? _layout.Wave1.Count : _layout.Wave2.Count;

        private Vector2 FindSpawnPosition(Pathfinder finder)
        {
            Vector2 half = RoomSize * 0.5f - Vector2.one;
            for (int attempt = 0; attempt < 64; attempt++)
            {
                Vector2 local = new Vector2(
                    Random.Range(-half.x, half.x),
                    Random.Range(-half.y, half.y));
                Vector2 world = Center + local;

                if (Vector2.Distance(world, _player.position) < _config.SpawnSafeDistance)
                    continue;
                if (!finder.IsWalkable(world) || !finder.CanMoveFromCurrent(world, world))
                    continue;
                return world;
            }

            return Center + new Vector2(0f, half.y);
        }

        private void OnEnemyDied(EnemyController enemy)
        {
            _alive.Remove(enemy);
            if (!_active || _cleared || _alive.Count > 0) return;

            int nextWave = _waveIndex + 1;
            if (nextWave >= 2 || CurrentWaveCount(nextWave) == 0) CompleteRoom();
            else StartWave(nextWave);
        }

        private void CompleteRoom()
        {
            if (_cleared) return;
            _cleared = true;
            OnRoomCleared?.Invoke(this);
        }

        public bool PlayerInside(Vector2 worldPosition, float margin = 0f)
        {
            return Mathf.Abs(worldPosition.x - Center.x) < Width * 0.5f + margin &&
                   Mathf.Abs(worldPosition.y - Center.y) < Height * 0.5f + margin;
        }

        /// <summary>
        /// True once the player has crossed this room's shared edge from the
        /// adjacent room. The whole interior counts, including an off-centre entry.
        /// This only observes the doorway; it never moves the player.
        /// </summary>
        public bool HasEnteredFrom(RoomController previous, Vector2 worldPosition,
            float depth = 0f)
        {
            if (previous == null || !PlayerInside(worldPosition)) return false;

            Vector2Int delta = Grid - previous.Grid;
            if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) != 1) return false;

            Vector2 previousHalf = new Vector2(previous.Width, previous.Height) * 0.5f;
            if (delta.x > 0)
            {
                return worldPosition.x > previous.Center.x + previousHalf.x + depth;
            }
            if (delta.x < 0)
            {
                return worldPosition.x < previous.Center.x - previousHalf.x - depth;
            }
            if (delta.y > 0)
            {
                return worldPosition.y > previous.Center.y + previousHalf.y + depth;
            }

            return worldPosition.y < previous.Center.y - previousHalf.y - depth;
        }

        public void Teardown()
        {
            if (this == null) return;
            _active = false;
            foreach (GameObject owned in _ownedObjects)
            {
                if (owned == null) continue;
                DestroyRoomObject(owned);
            }
            foreach (EnemyController enemy in _alive)
            {
                if (enemy == null) continue;
                DestroyRoomObject(enemy.gameObject);
            }
            _alive.Clear();
            _ownedObjects.Clear();
            DestroyRoomObject(gameObject);
        }

        private static void DestroyRoomObject(GameObject target)
        {
            if (target == null) return;
            target.SetActive(false);
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        public static Vector2Int Offset(Dir direction)
        {
            switch (direction)
            {
                case Dir.Right: return Vector2Int.right;
                case Dir.Left: return Vector2Int.left;
                case Dir.Up: return Vector2Int.up;
                default: return Vector2Int.down;
            }
        }

        public static Dir Opposite(Dir direction)
        {
            switch (direction)
            {
                case Dir.Right: return Dir.Left;
                case Dir.Left: return Dir.Right;
                case Dir.Up: return Dir.Down;
                default: return Dir.Up;
            }
        }

        internal static Vector2 DirectionVector(Dir direction)
        {
            switch (direction)
            {
                case Dir.Right: return Vector2.right;
                case Dir.Left: return Vector2.left;
                case Dir.Up: return Vector2.up;
                default: return Vector2.down;
            }
        }

        private static readonly Dir[] Directions =
        {
            Dir.Right, Dir.Up, Dir.Left, Dir.Down
        };
    }
}
