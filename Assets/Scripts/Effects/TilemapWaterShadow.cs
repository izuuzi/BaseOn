using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Tự động tạo bóng nước ôm theo viền ngoài từng sprite của Tilemap này (vd: đá, cọc rào trên Fence)
/// cho riêng những ô nằm trên vùng Tilemap Layer "Water" (Water_Shallow / Water_Deep).
/// Chạy được cả trong Edit Mode lẫn Play Mode và tự cập nhật khi bạn vẽ/xóa tile.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Tilemap))]
public class TilemapWaterShadow : MonoBehaviour
{
    private const string ShadowChildName = "WaterShadowOverlay";

    [Header("Water Detection")]
    [Tooltip("Các Tilemap mặt nước (nếu để trống sẽ tự tìm mọi Tilemap thuộc Layer Water trong cùng Grid)")]
    [SerializeField] private Tilemap[] waterTilemaps = null;

    [Header("Shadow Look")]
    [SerializeField] private Material shadowMaterial = null;
    [SerializeField] private string shadowSortingLayer = "Ground";
    [SerializeField] private int shadowSortingOrder = -5;
    [SerializeField] private Vector3 shadowOffset = new Vector3(0f, -0.02f, 0f);

    private Tilemap _sourceTilemap;
    private Tilemap _shadowTilemap;
    private TilemapRenderer _shadowRenderer;
    private readonly List<Tilemap> _cachedWaterMaps = new List<Tilemap>();
    private bool _dirty;

    private void OnEnable()
    {
        _sourceTilemap = GetComponent<Tilemap>();
        RefreshWaterMapsCache();
        EnsureShadowTilemap();
        Tilemap.tilemapTileChanged += HandleTilemapChanged;
        RebuildShadows();
    }

    private void OnDisable()
    {
        Tilemap.tilemapTileChanged -= HandleTilemapChanged;
    }

    private void Update()
    {
        if (_dirty)
        {
            _dirty = false;
            RebuildShadows();
        }
    }

    private void HandleTilemapChanged(Tilemap map, Tilemap.SyncTile[] tiles)
    {
        if (map == _shadowTilemap) return;
        if (map == _sourceTilemap || IsTrackedWaterTilemap(map))
        {
            _dirty = true;
        }
    }

    [ContextMenu("Cập nhật bóng nước ngay")]
    public void RebuildShadows()
    {
        if (_sourceTilemap == null) _sourceTilemap = GetComponent<Tilemap>();
        if (_sourceTilemap == null) return;

        RefreshWaterMapsCache();
        EnsureShadowTilemap();
        if (_shadowTilemap == null) return;

        _shadowTilemap.ClearAllTiles();
        _shadowTilemap.tileAnchor = _sourceTilemap.tileAnchor;

        if (_cachedWaterMaps.Count == 0) return;

        _sourceTilemap.CompressBounds();
        BoundsInt bounds = _sourceTilemap.cellBounds;
        if (bounds.size.x <= 0 || bounds.size.y <= 0) return;

        for (int y = bounds.yMin; y < bounds.yMax; y++)
        {
            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                Vector3Int cellPos = new Vector3Int(x, y, 0);
                TileBase tile = _sourceTilemap.GetTile(cellPos);
                if (tile == null) continue;

                Vector3 worldCenter = _sourceTilemap.GetCellCenterWorld(cellPos);
                if (!IsInAnyWaterTilemap(worldCenter)) continue;

                _shadowTilemap.SetTile(cellPos, tile);
                _shadowTilemap.SetTileFlags(cellPos, TileFlags.None);
                _shadowTilemap.SetTransformMatrix(cellPos, _sourceTilemap.GetTransformMatrix(cellPos));
                _shadowTilemap.SetColor(cellPos, Color.white);
            }
        }
    }

    private void RefreshWaterMapsCache()
    {
        _cachedWaterMaps.Clear();
        if (waterTilemaps != null && waterTilemaps.Length > 0)
        {
            for (int i = 0; i < waterTilemaps.Length; i++)
            {
                if (waterTilemaps[i] != null && waterTilemaps[i] != _sourceTilemap)
                {
                    _cachedWaterMaps.Add(waterTilemaps[i]);
                }
            }
            return;
        }

        int waterLayer = LayerMask.NameToLayer("Water");
        if (waterLayer < 0) return;

        Transform searchRoot = transform.parent != null ? transform.parent : transform;
        Tilemap[] allMaps = searchRoot.GetComponentsInChildren<Tilemap>(true);
        for (int i = 0; i < allMaps.Length; i++)
        {
            if (allMaps[i] != null && allMaps[i] != _sourceTilemap && allMaps[i] != _shadowTilemap && allMaps[i].gameObject.layer == waterLayer)
            {
                _cachedWaterMaps.Add(allMaps[i]);
            }
        }
    }

    private bool IsTrackedWaterTilemap(Tilemap map)
    {
        if (map == null) return false;
        for (int i = 0; i < _cachedWaterMaps.Count; i++)
        {
            if (_cachedWaterMaps[i] == map) return true;
        }
        return false;
    }

    private bool IsInAnyWaterTilemap(Vector3 worldPos)
    {
        for (int i = 0; i < _cachedWaterMaps.Count; i++)
        {
            Tilemap waterMap = _cachedWaterMaps[i];
            if (waterMap == null || !waterMap.gameObject.activeInHierarchy) continue;

            Vector3Int waterCell = waterMap.WorldToCell(worldPos);
            if (waterMap.HasTile(waterCell)) return true;
        }
        return false;
    }

    private void EnsureShadowTilemap()
    {
        Transform existing = transform.Find(ShadowChildName);
        GameObject childGo;
        if (existing != null)
        {
            childGo = existing.gameObject;
        }
        else
        {
            childGo = new GameObject(ShadowChildName);
            childGo.transform.SetParent(transform, false);
        }

        childGo.transform.localPosition = shadowOffset;
        childGo.transform.localRotation = Quaternion.identity;
        childGo.transform.localScale = Vector3.one;

        _shadowTilemap = childGo.GetComponent<Tilemap>();
        if (_shadowTilemap == null) _shadowTilemap = childGo.AddComponent<Tilemap>();

        _shadowRenderer = childGo.GetComponent<TilemapRenderer>();
        if (_shadowRenderer == null) _shadowRenderer = childGo.AddComponent<TilemapRenderer>();

        _shadowRenderer.sortingLayerName = shadowSortingLayer;
        _shadowRenderer.sortingOrder = shadowSortingOrder;
        _shadowRenderer.mode = TilemapRenderer.Mode.Chunk;
        if (shadowMaterial != null)
        {
            _shadowRenderer.sharedMaterial = shadowMaterial;
        }
    }
}
