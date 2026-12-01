using System.Collections.Generic;
using UnityEngine;
using ThatGameJam.Data;

namespace ThatGameJam.Rooms
{
    /// <summary>
    /// Room-local A* pathfinder. The room is rasterized once into a small grid;
    /// every query then searches that grid with eight-way movement and prevents
    /// diagonal corner cutting. Returned points are smoothed only when the whole
    /// segment is clear for the enemy body.
    /// </summary>
    public sealed class Pathfinder
    {
        private const float CellSize = 0.5f;
        private const float RoomWallDepth = 0.32f;
        private const float VisibilityStep = 0.1f;
        private const float DiagonalCost = 1.41421356f;

        private readonly Vector2 _origin;
        private readonly Vector2 _roomSize;
        private readonly int _width;
        private readonly int _height;
        private readonly bool[,] _blocked;
        private readonly List<Obstacle> _obstacles;
        private readonly float _agentRadius;
        private readonly float _obstaclePadding;
        private readonly float _boundaryPadding;

        public Pathfinder(Vector2 roomCenter, Vector2 size, List<Obstacle> obstacles,
            float agentRadius = 0.4f)
        {
            _agentRadius = Mathf.Max(0.05f, agentRadius);
            _obstaclePadding = _agentRadius + 0.05f;
            _boundaryPadding = _agentRadius + RoomWallDepth;
            _width = Mathf.Max(1, Mathf.CeilToInt(size.x / CellSize));
            _height = Mathf.Max(1, Mathf.CeilToInt(size.y / CellSize));
            _origin = roomCenter - size * 0.5f;
            _roomSize = size;
            _blocked = new bool[_width, _height];
            _obstacles = new List<Obstacle>();

            if (obstacles != null)
            {
                foreach (Obstacle obstacle in obstacles)
                {
                    _obstacles.Add(new Obstacle
                    {
                        Center = roomCenter + obstacle.Center,
                        Size = obstacle.Size
                    });
                }
            }

            foreach (Obstacle obstacle in _obstacles)
                RasterizeObstacle(obstacle);
            RasterizeRoomBoundary();
        }

        /// <summary>Checks the configured obstacle shape with enemy clearance.</summary>
        public bool IsBlockedByObstacle(Vector2 worldPosition)
        {
            foreach (Obstacle obstacle in _obstacles)
            {
                Vector2 half = obstacle.Size * 0.5f + Vector2.one * _obstaclePadding;
                if (Mathf.Abs(worldPosition.x - obstacle.Center.x) <= half.x &&
                    Mathf.Abs(worldPosition.y - obstacle.Center.y) <= half.y)
                    return true;
            }
            return false;
        }

        /// <summary>Circle-vs-rectangle test for the moving enemy body.</summary>
        public bool IsBodyBlocked(Vector2 worldPosition)
        {
            foreach (Obstacle obstacle in _obstacles)
            {
                Vector2 half = obstacle.Size * 0.5f;
                Vector2 closest = new Vector2(
                    Mathf.Clamp(worldPosition.x, obstacle.Center.x - half.x,
                        obstacle.Center.x + half.x),
                    Mathf.Clamp(worldPosition.y, obstacle.Center.y - half.y,
                        obstacle.Center.y + half.y));
                if (Vector2.Distance(worldPosition, closest) < _agentRadius)
                    return true;
            }
            return false;
        }

        /// <summary>Raw obstacle intersection used by deterministic movement tests.</summary>
        public bool SegmentCrossesObstacle(Vector2 from, Vector2 to)
        {
            float distance = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / VisibilityStep));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                foreach (Obstacle obstacle in _obstacles)
                {
                    Vector2 half = obstacle.Size * 0.5f;
                    if (Mathf.Abs(point.x - obstacle.Center.x) <= half.x &&
                        Mathf.Abs(point.y - obstacle.Center.y) <= half.y)
                        return true;
                }
            }
            return false;
        }

        public bool IsWalkable(Vector2 worldPosition)
        {
            Vector2Int cell = WorldToCell(worldPosition);
            return InBounds(cell) && IsCellWalkable(cell);
        }

        /// <summary>
        /// Checks the full segment against both the rasterized obstacles and the
        /// enemy body clearance. This is the only test used by path smoothing and
        /// direct movement fallback, so smoothing cannot reintroduce wall cutting.
        /// </summary>
        public bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            if (!IsInsideNavigationBounds(from) || !IsInsideNavigationBounds(to) ||
                IsBlocked(from) || IsBlocked(to) ||
                IsBodyBlocked(from) || IsBodyBlocked(to))
                return false;

            float distance = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / VisibilityStep));
            for (int i = 1; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                if (IsBlocked(point) || IsBodyBlocked(point)) return false;
            }
            return true;
        }

        /// <summary>
        /// Movement check for a step that starts at the enemy's actual position.
        /// The current position may be in a conservatively blocked grid cell after
        /// physics pushed the enemy against a wall. Future samples still need to
        /// stay inside the room and outside real obstacle geometry.
        /// </summary>
        public bool CanMoveFromCurrent(Vector2 from, Vector2 to)
        {
            if (!IsInsideNavigationBounds(to) || IsBodyBlocked(to)) return false;

            float distance = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / VisibilityStep));
            for (int i = 1; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                if (!IsInsideNavigationBounds(point) || IsBodyBlocked(point)) return false;
            }
            return true;
        }

        /// <summary>
        /// Returns world-space waypoints excluding the start and, when reachable,
        /// ending at the requested target. A blocked target is replaced by the
        /// closest walkable cell so callers never receive an invalid final point.
        /// </summary>
        public List<Vector2> Find(Vector2 from, Vector2 to)
        {
            var result = new List<Vector2>();
            bool startIsSafe = IsInsideNavigationBounds(from) && !IsBodyBlocked(from);
            if (!TryFindNearestWalkableCell(from, startIsSafe, out Vector2Int start) ||
                !TryFindNearestWalkableCell(to, false, out Vector2Int goal))
                return result;

            bool exactGoal = IsInsideNavigationBounds(to) &&
                IsWalkable(to) && !IsBodyBlocked(to);
            if (start == goal)
            {
                if (exactGoal && Vector2.Distance(from, to) > 0.08f &&
                    CanMoveFromCurrent(from, to))
                    result.Add(to);
                return result;
            }

            var open = new MinHeap();
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            var cost = new Dictionary<Vector2Int, float> { [start] = 0f };
            var closed = new HashSet<Vector2Int>();
            int sequence = 0;
            open.Push(new OpenNode(start, 0f, Heuristic(start, goal), sequence++));

            while (open.Count > 0)
            {
                OpenNode currentNode = open.Pop();
                Vector2Int current = currentNode.Position;
                if (closed.Contains(current)) continue;
                if (!cost.TryGetValue(current, out float bestCost) ||
                    currentNode.G > bestCost + 0.0001f)
                    continue;

                if (current == goal)
                    return BuildWaypoints(Reconstruct(cameFrom, current), from, to,
                        exactGoal);

                closed.Add(current);
                foreach (Neighbor neighbor in Neighbors)
                {
                    Vector2Int next = current + neighbor.Offset;
                    if (!CanTraverse(current, next, neighbor.Offset)) continue;
                    if (closed.Contains(next)) continue;

                    float nextCost = bestCost + neighbor.Cost;
                    if (cost.TryGetValue(next, out float knownCost) &&
                        nextCost >= knownCost - 0.0001f)
                        continue;

                    cost[next] = nextCost;
                    cameFrom[next] = current;
                    open.Push(new OpenNode(next, nextCost, Heuristic(next, goal), sequence++));
                }
            }

            return result;
        }

        private void RasterizeObstacle(Obstacle obstacle)
        {
            Vector2 half = obstacle.Size * 0.5f + Vector2.one * _obstaclePadding;
            int minX = Mathf.Max(0,
                Mathf.FloorToInt((obstacle.Center.x - half.x - _origin.x) / CellSize));
            int maxX = Mathf.Min(_width - 1,
                Mathf.CeilToInt((obstacle.Center.x + half.x - _origin.x) / CellSize));
            int minY = Mathf.Max(0,
                Mathf.FloorToInt((obstacle.Center.y - half.y - _origin.y) / CellSize));
            int maxY = Mathf.Min(_height - 1,
                Mathf.CeilToInt((obstacle.Center.y + half.y - _origin.y) / CellSize));

            for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                _blocked[x, y] = true;
        }

        private void RasterizeRoomBoundary()
        {
            Vector2 roomMax = _origin + _roomSize;
            for (int x = 0; x < _width; x++)
            for (int y = 0; y < _height; y++)
            {
                Vector2 center = CellToWorld(new Vector2Int(x, y));
                if (center.x < _origin.x + _boundaryPadding ||
                    center.x > roomMax.x - _boundaryPadding ||
                    center.y < _origin.y + _boundaryPadding ||
                    center.y > roomMax.y - _boundaryPadding)
                    _blocked[x, y] = true;
            }
        }

        private List<Vector2> BuildWaypoints(List<Vector2Int> cells, Vector2 from,
            Vector2 to, bool exactGoal)
        {
            var points = new List<Vector2>();
            if (cells.Count < 2) return points;

            var raw = new List<Vector2>(cells.Count);
            foreach (Vector2Int cell in cells) raw.Add(CellToWorld(cell));
            // 精确终点也参加路径平滑，避免先超过目标到格心、再倒退回目标。
            if (exactGoal) raw.Add(to);

            Vector2 anchorPosition = from;
            int anchorIndex = 0;
            bool canSkipStart = IsWalkable(from)
                ? HasLineOfSight(from, raw[1])
                : CanMoveFromCurrent(from, raw[1]);
            // 只有无法安全到达下一格时才绕经起始格中心，避免重规划时折返。
            if (Vector2.Distance(from, raw[0]) > 0.04f && !canSkipStart)
            {
                AddWaypoint(points, raw[0]);
                anchorPosition = raw[0];
            }
            while (anchorIndex < raw.Count - 1)
            {
                int furthest = anchorIndex + 1;
                for (int candidate = raw.Count - 1; candidate > anchorIndex; candidate--)
                {
                    bool clear = anchorIndex == 0 && !IsWalkable(anchorPosition)
                        ? CanMoveFromCurrent(anchorPosition, raw[candidate])
                        : HasLineOfSight(anchorPosition, raw[candidate]);
                    if (!clear) continue;
                    furthest = candidate;
                    break;
                }

                AddWaypoint(points, raw[furthest]);
                anchorPosition = raw[furthest];
                anchorIndex = furthest;
            }

            return points;
        }

        private static void AddWaypoint(List<Vector2> points, Vector2 point)
        {
            if (points.Count == 0 || Vector2.Distance(points[points.Count - 1], point) > 0.04f)
                points.Add(point);
        }

        private List<Vector2Int> Reconstruct(Dictionary<Vector2Int, Vector2Int> cameFrom,
            Vector2Int current)
        {
            var cells = new List<Vector2Int> { current };
            while (cameFrom.TryGetValue(current, out Vector2Int previous))
            {
                current = previous;
                cells.Add(current);
            }
            cells.Reverse();
            return cells;
        }

        private bool TryFindNearestWalkableCell(Vector2 worldPosition,
            bool requireReachableFromPoint, out Vector2Int result)
        {
            Vector2Int desired = WorldToCell(worldPosition);
            desired.x = Mathf.Clamp(desired.x, 0, _width - 1);
            desired.y = Mathf.Clamp(desired.y, 0, _height - 1);

            var queue = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            queue.Enqueue(desired);
            visited.Add(desired);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                if (IsCellWalkable(current) &&
                    (!requireReachableFromPoint ||
                     CanMoveFromCurrent(worldPosition, CellToWorld(current))))
                {
                    result = current;
                    return true;
                }

                foreach (Vector2Int direction in SearchDirections)
                {
                    Vector2Int next = current + direction;
                    if (!InBounds(next) || !visited.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }

            result = default;
            return false;
        }

        private bool CanTraverse(Vector2Int current, Vector2Int next, Vector2Int offset)
        {
            if (!InBounds(next) || !IsCellWalkable(next)) return false;
            if (Mathf.Abs(offset.x) == 1 && Mathf.Abs(offset.y) == 1)
            {
                Vector2Int horizontal = new Vector2Int(current.x + offset.x, current.y);
                Vector2Int vertical = new Vector2Int(current.x, current.y + offset.y);
                if (!InBounds(horizontal) || !InBounds(vertical) ||
                    !IsCellWalkable(horizontal) || !IsCellWalkable(vertical))
                    return false;
            }
            return true;
        }

        private bool IsCellWalkable(Vector2Int cell) =>
            InBounds(cell) && !_blocked[cell.x, cell.y] &&
            !IsBodyBlocked(CellToWorld(cell));

        private bool IsBlocked(Vector2 worldPosition)
        {
            Vector2Int cell = WorldToCell(worldPosition);
            return !InBounds(cell) || !IsCellWalkable(cell);
        }

        private bool IsInsideNavigationBounds(Vector2 worldPosition)
        {
            Vector2 roomMax = _origin + _roomSize;
            return worldPosition.x >= _origin.x + _boundaryPadding &&
                   worldPosition.x <= roomMax.x - _boundaryPadding &&
                   worldPosition.y >= _origin.y + _boundaryPadding &&
                   worldPosition.y <= roomMax.y - _boundaryPadding;
        }

        private Vector2Int WorldToCell(Vector2 worldPosition) => new Vector2Int(
            Mathf.FloorToInt((worldPosition.x - _origin.x) / CellSize),
            Mathf.FloorToInt((worldPosition.y - _origin.y) / CellSize));

        private Vector2 CellToWorld(Vector2Int cell) =>
            _origin + new Vector2((cell.x + 0.5f) * CellSize,
                (cell.y + 0.5f) * CellSize);

        private bool InBounds(Vector2Int cell) =>
            cell.x >= 0 && cell.x < _width && cell.y >= 0 && cell.y < _height;

        private static float Heuristic(Vector2Int from, Vector2Int to)
        {
            float dx = Mathf.Abs(from.x - to.x);
            float dy = Mathf.Abs(from.y - to.y);
            float diagonal = Mathf.Min(dx, dy);
            return diagonal * DiagonalCost + Mathf.Max(dx, dy) - diagonal;
        }

        private static readonly Vector2Int[] SearchDirections =
        {
            Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        private static readonly Neighbor[] Neighbors =
        {
            new Neighbor(Vector2Int.right, 1f),
            new Neighbor(Vector2Int.left, 1f),
            new Neighbor(Vector2Int.up, 1f),
            new Neighbor(Vector2Int.down, 1f),
            new Neighbor(new Vector2Int(1, 1), DiagonalCost),
            new Neighbor(new Vector2Int(-1, 1), DiagonalCost),
            new Neighbor(new Vector2Int(1, -1), DiagonalCost),
            new Neighbor(new Vector2Int(-1, -1), DiagonalCost)
        };

        private readonly struct Neighbor
        {
            public readonly Vector2Int Offset;
            public readonly float Cost;

            public Neighbor(Vector2Int offset, float cost)
            {
                Offset = offset;
                Cost = cost;
            }
        }

        private readonly struct OpenNode
        {
            public readonly Vector2Int Position;
            public readonly float G;
            public readonly float H;
            public readonly float F;
            public readonly int Sequence;

            public OpenNode(Vector2Int position, float g, float h, int sequence)
            {
                Position = position;
                G = g;
                H = h;
                F = g + h;
                Sequence = sequence;
            }
        }

        private sealed class MinHeap
        {
            private readonly List<OpenNode> _items = new List<OpenNode>();

            public int Count => _items.Count;

            public void Push(OpenNode node)
            {
                _items.Add(node);
                int index = _items.Count - 1;
                while (index > 0)
                {
                    int parent = (index - 1) / 2;
                    if (!HigherPriority(_items[index], _items[parent])) break;
                    Swap(index, parent);
                    index = parent;
                }
            }

            public OpenNode Pop()
            {
                OpenNode root = _items[0];
                int last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);

                int index = 0;
                while (true)
                {
                    int left = index * 2 + 1;
                    if (left >= _items.Count) break;
                    int right = left + 1;
                    int best = right < _items.Count &&
                        HigherPriority(_items[right], _items[left]) ? right : left;
                    if (!HigherPriority(_items[best], _items[index])) break;
                    Swap(index, best);
                    index = best;
                }
                return root;
            }

            private static bool HigherPriority(OpenNode a, OpenNode b)
            {
                if (!Mathf.Approximately(a.F, b.F)) return a.F < b.F;
                if (!Mathf.Approximately(a.H, b.H)) return a.H < b.H;
                return a.Sequence < b.Sequence;
            }

            private void Swap(int first, int second)
            {
                OpenNode temp = _items[first];
                _items[first] = _items[second];
                _items[second] = temp;
            }
        }
    }
}
