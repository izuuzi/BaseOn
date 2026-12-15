using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScriptableObject lưu danh mục các bản đồ (SceneName -> Tên khu vực hiển thị)
/// và danh sách Prefab nhân vật dùng để spawn đúng nhân vật đang chơi khi chuyển map.
/// Đặt tại Assets/Resources/MapCatalog.asset để GameSession tự nạp khi khởi động.
/// </summary>
[CreateAssetMenu(fileName = "MapCatalog", menuName = "BaseOn/Map/Map Catalog")]
public class MapCatalog : ScriptableObject
{
    [Serializable]
    public struct MapEntry
    {
        [Tooltip("Tên Scene chính xác trong Build Settings (vd: TrainingRoom, Map 1)")]
        public string sceneName;

        [Tooltip("Tên khu vực hiển thị trên Loading Screen và nhãn [E] (vd: Phòng Huấn Luyện)")]
        public string displayName;

        [Tooltip("Mô tả ngắn hiển thị bên dưới tên khu vực trên màn hình Loading (tùy chọn)")]
        public string subtitle;
    }

    [Serializable]
    public struct CharacterEntry
    {
        [Tooltip("Mã định danh nhân vật (khớp tên Prefab, vd: K9, Wand)")]
        public string characterId;

        [Tooltip("Prefab nhân vật tương ứng để spawn khi sang Scene mới")]
        public PlayerController playerPrefab;
    }

    [Header("Danh sách bản đồ")]
    [SerializeField] private List<MapEntry> maps = new List<MapEntry>();

    [Header("Danh sách Prefab nhân vật (dùng khi giữ nhân vật qua cổng)")]
    [SerializeField] private List<CharacterEntry> characters = new List<CharacterEntry>();

    public IReadOnlyList<MapEntry> Maps => maps;
    public IReadOnlyList<CharacterEntry> Characters => characters;

    public bool TryGetMap(string sceneName, out MapEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(sceneName))
        {
            for (int i = 0; i < maps.Count; i++)
            {
                if (string.Equals(maps[i].sceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    entry = maps[i];
                    return true;
                }
            }
        }

        entry = default;
        return false;
    }

    public string GetDisplayName(string sceneName)
    {
        if (TryGetMap(sceneName, out MapEntry entry) && !string.IsNullOrWhiteSpace(entry.displayName))
        {
            return entry.displayName;
        }

        return string.IsNullOrWhiteSpace(sceneName) ? "Khu vực mới" : sceneName;
    }

    public string GetSubtitle(string sceneName)
    {
        if (TryGetMap(sceneName, out MapEntry entry))
        {
            return entry.subtitle ?? string.Empty;
        }

        return string.Empty;
    }

    public PlayerController GetCharacterPrefab(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return null;

        for (int i = 0; i < characters.Count; i++)
        {
            if (string.Equals(characters[i].characterId, characterId, StringComparison.OrdinalIgnoreCase))
            {
                return characters[i].playerPrefab;
            }
        }

        return null;
    }

    public void SetEntries(List<MapEntry> newMaps, List<CharacterEntry> newCharacters)
    {
        maps = newMaps ?? new List<MapEntry>();
        characters = newCharacters ?? new List<CharacterEntry>();
    }

    /// <summary>
    /// Tạo bản dự phòng trong bộ nhớ nếu chưa có Assets/Resources/MapCatalog.asset.
    /// </summary>
    public static MapCatalog CreateRuntimeFallback()
    {
        MapCatalog fallback = CreateInstance<MapCatalog>();
        fallback.maps = new List<MapEntry>
        {
            new MapEntry
            {
                sceneName = "TrainingRoom",
                displayName = "Phòng Huấn Luyện",
                subtitle = "Khu vực tập luyện kỹ năng"
            },
            new MapEntry
            {
                sceneName = "Map 1",
                displayName = "Thảo Nguyên Slime",
                subtitle = "Khu vực săn quái cơ bản"
            }
        };
        return fallback;
    }
}
