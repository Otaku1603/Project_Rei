using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ThatGameJam.Rooms
{
    /// <summary>Preserves the authored classroom layout and updates door tiles.</summary>
    public sealed class RoomTilemapView : MonoBehaviour
    {
        [SerializeField] private Tilemap _floor;
        [SerializeField] private Tilemap _upperWalls;
        [SerializeField] private Tilemap _lowerWalls;

        private readonly Dictionary<Dir, List<(Tilemap Layer, TileChangeData Tile, TileFlags Flags)>>
            _doorTiles = new Dictionary<Dir, List<(Tilemap, TileChangeData, TileFlags)>>();
        private Vector2 _center;
        private Vector2 _size;

        public bool TryGetRoomBounds(out Bounds bounds)
        {
            bounds = default;
            return _floor != null && _upperWalls != null && _lowerWalls != null &&
                IncludeTiles(_floor, ref bounds) && bounds.size.x > 0f && bounds.size.y > 0f;
        }

        internal bool Place(Vector2 offset)
        {
            if (!TryGetRoomBounds(out Bounds bounds)) return false;

            // Only translate the complete map for adjacent rooms. The first room
            // keeps its authored world position, including every child transform.
            transform.position += (Vector3)offset;
            _center = (Vector2)bounds.center + offset;
            _size = bounds.size;
            return true;
        }

        private static bool IncludeTiles(Tilemap layer, ref Bounds result)
        {
            // The scene template is inactive during play. Tilemap.layoutGrid and
            // GetCellCenterLocal are unavailable then, but its parent Grid can
            // still convert authored cell coordinates without enabling the map.
            Grid grid = layer.GetComponentInParent<Grid>(true);
            if (grid == null)
            {
                Debug.LogWarning($"[Room] Tilemap {layer.name} needs a parent Grid.",
                    layer);
                return false;
            }

            Matrix4x4 toWorld = layer.transform.localToWorldMatrix;
            bool first = true;
            foreach (Vector3Int cell in layer.cellBounds.allPositionsWithin)
            {
                Sprite sprite = layer.GetSprite(cell);
                if (sprite == null) continue;

                Vector3 center = grid.CellToLocalInterpolated((Vector3)cell + layer.tileAnchor);
                Bounds bounds = sprite.bounds;
                Matrix4x4 tileTransform = layer.orientationMatrix * layer.GetTransformMatrix(cell);
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 vertex = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y, 0f);
                    Vector3 point = toWorld.MultiplyPoint3x4(center +
                        tileTransform.MultiplyPoint3x4(vertex));
                    if (first)
                    {
                        result = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else result.Encapsulate(point);
                }
            }
            return !first;
        }

        internal void SetDoor(Dir direction, bool open)
        {
            if (_doorTiles.TryGetValue(direction, out var tiles))
            {
                if (open) return;
                foreach (var entry in tiles)
                {
                    entry.Layer.SetTile(entry.Tile, true);
                    entry.Layer.SetTileFlags(entry.Tile.position, entry.Flags);
                }
                _doorTiles.Remove(direction);
            }
            else if (open)
            {
                tiles = new List<(Tilemap, TileChangeData, TileFlags)>();
                Vector2 normal = RoomController.DirectionVector(direction);
                CutDoor(_upperWalls, normal, tiles);
                CutDoor(_lowerWalls, normal, tiles);
                _doorTiles.Add(direction, tiles);
            }
        }

        private void CutDoor(Tilemap layer, Vector2 normal,
            List<(Tilemap, TileChangeData, TileFlags)> tiles)
        {
            Vector2 tangent = new Vector2(-normal.y, normal.x);
            Vector3 origin = layer.CellToWorld(Vector3Int.zero);
            Vector3 cellX = layer.CellToWorld(Vector3Int.right) - origin;
            Vector3 cellY = layer.CellToWorld(Vector3Int.up) - origin;
            float depth = Mathf.Abs(Vector2.Dot(cellX, normal)) +
                Mathf.Abs(Vector2.Dot(cellY, normal));
            float span = Mathf.Abs(Vector2.Dot(cellX, tangent)) +
                Mathf.Abs(Vector2.Dot(cellY, tangent));
            float edge = Mathf.Abs(Vector2.Dot(_size, normal)) * 0.5f;

            foreach (Vector3Int cell in layer.cellBounds.allPositionsWithin)
            {
                Vector2 delta = (Vector2)layer.GetCellCenterWorld(cell) - _center;
                if (Vector2.Dot(delta, normal) <= edge - depth ||
                    Mathf.Abs(Vector2.Dot(delta, tangent)) >=
                    RoomController.DoorHalfWidth + span * 0.5f - 0.0001f) continue;

                TileBase tile = layer.GetTile(cell);
                if (tile == null) continue;
                tiles.Add((layer, new TileChangeData(cell, tile, layer.GetColor(cell),
                    layer.GetTransformMatrix(cell)), layer.GetTileFlags(cell)));
                layer.SetTile(cell, null);
            }
        }
    }
}
