using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace BaseOn.Editor.BuildSprite
{
    public enum OutputMode
    {
        SpriteSheetPerAnimation = 0,
        IndividualFramePngs = 1
    }

    public enum PivotPreset
    {
        Center = 0,
        BottomCenter = 1,
        Custom = 2
    }

    public enum LayerSplitMode
    {
        Merged = 0,
        SplitBodyAndHead = 1
    }

    [Serializable]
    public class BuildSpriteSettings
    {
        public string sourceFolderPath = "Assets/LPC/K9";
        public string outputFolderPath = "Assets/Sprites/Characters/K9";
        public OutputMode outputMode = OutputMode.SpriteSheetPerAnimation;
        public LayerSplitMode layerSplitMode = LayerSplitMode.Merged;
        public bool preserveSubfolders = false;
        public bool trimEmptyTrailingFrames = true;
        public bool overwriteExisting = true;
        public bool useCharacterJsonLayerOrder = true;

        public float pixelsPerUnit = 32f;
        public FilterMode filterMode = FilterMode.Point;
        public TextureImporterCompression compression = TextureImporterCompression.Uncompressed;
        public PivotPreset pivotPreset = PivotPreset.Center;
        public Vector2 customPivot = new Vector2(0.5f, 0.5f);
        public string spriteNameFormat = "{anim}_{dir}_{frame}";

        public Vector2 GetPivot(out SpriteAlignment alignment)
        {
            switch (pivotPreset)
            {
                case PivotPreset.BottomCenter:
                    alignment = SpriteAlignment.BottomCenter;
                    return new Vector2(0.5f, 0f);
                case PivotPreset.Custom:
                    alignment = SpriteAlignment.Custom;
                    return customPivot;
                case PivotPreset.Center:
                default:
                    alignment = SpriteAlignment.Center;
                    return new Vector2(0.5f, 0.5f);
            }
        }
    }

#pragma warning disable 0649
    [Serializable]
    internal class CharacterJsonRoot
    {
        public int version;
        public string bodyType;
        public CharacterJsonLayer[] layers;
    }

    [Serializable]
    internal class CharacterJsonLayer
    {
        public string itemId;
        public string name;
        public int zPos;
        public int layerNum;
    }
#pragma warning restore 0649

    [Serializable]
    public class LayerEntry
    {
        public string fullPath;
        public string fileName;
        public int filePrefixOrder;
        public int sortingOrder;
        public int tieBreakIndex;
        public bool isHeadLayer;
        public string sourceNote;
    }

    [Serializable]
    public class AnimationScanEntry
    {
        public bool enabled = true;
        public bool expanded;
        public string category;
        public string animationName;
        public string sourceDirectory;
        public int cellSize;
        public int rowCount;
        public int maxCols;
        public int effectiveFrameCount;
        public int imageWidth;
        public int imageHeight;
        public bool hasError;
        public string statusMessage;
        public List<LayerEntry> layers = new List<LayerEntry>();
    }

    public class BuildReport
    {
        public int processedAnimations;
        public int skippedAnimations;
        public int createdFiles;
        public int createdSprites;
        public bool cancelled;
        public readonly List<string> warnings = new List<string>();
        public readonly List<string> errors = new List<string>();
    }

    internal sealed class LayerOrderResolver
    {
        private readonly List<CharacterLayerInfo> _characterLayers = new List<CharacterLayerInfo>();
        private int _shadowZPos = 0;

        private struct CharacterLayerInfo
        {
            public string itemId;
            public string normalizedName;
            public int zPos;
            public int layerNum;
            public int index;
        }

        public bool HasCharacterData => _characterLayers.Count > 0;

        public static LayerOrderResolver LoadFromFolder(string sourceAssetFolder, bool useCharacterJson)
        {
            var resolver = new LayerOrderResolver();
            if (!useCharacterJson || string.IsNullOrEmpty(sourceAssetFolder))
            {
                return resolver;
            }

            string jsonPath = Path.Combine(sourceAssetFolder, "character.json");
            if (!File.Exists(jsonPath))
            {
                return resolver;
            }

            try
            {
                string json = File.ReadAllText(jsonPath, Encoding.UTF8);
                CharacterJsonRoot root = JsonUtility.FromJson<CharacterJsonRoot>(json);
                if (root?.layers != null)
                {
                    for (int i = 0; i < root.layers.Length; i++)
                    {
                        CharacterJsonLayer layer = root.layers[i];
                        if (layer == null) continue;

                        string norm = NormalizeName(layer.name);
                        resolver._characterLayers.Add(new CharacterLayerInfo
                        {
                            itemId = layer.itemId ?? string.Empty,
                            normalizedName = norm,
                            zPos = layer.zPos,
                            layerNum = layer.layerNum,
                            index = i
                        });

                        if (string.Equals(layer.itemId, "shadow", StringComparison.OrdinalIgnoreCase))
                        {
                            resolver._shadowZPos = layer.zPos;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BuildSprite] Không thể đọc character.json tại '{jsonPath}': {ex.Message}");
            }

            return resolver;
        }

        public LayerEntry CreateLayerEntry(string fullFilePath)
        {
            string fileName = Path.GetFileName(fullFilePath);
            string nameNoExt = Path.GetFileNameWithoutExtension(fileName);
            ParseFilePrefix(nameNoExt, out int prefixOrder, out string basePart);

            string normalizedBase = NormalizeName(basePart);
            bool isShadow = normalizedBase.StartsWith("shadow", StringComparison.OrdinalIgnoreCase);

            int sortingOrder = prefixOrder;
            int tieBreak = int.MaxValue;
            string matchedItemId = string.Empty;
            string note = "Prefix";

            if (_characterLayers.Count > 0)
            {
                if (isShadow)
                {
                    sortingOrder = _shadowZPos;
                    tieBreak = FindIndexByItemId("shadow");
                    matchedItemId = "shadow";
                    note = $"character.json (shadow zPos={sortingOrder})";
                }
                else
                {
                    int exactIdx = FindBestMatchIndex(normalizedBase, prefixOrder);
                    if (exactIdx >= 0)
                    {
                        CharacterLayerInfo info = _characterLayers[exactIdx];
                        sortingOrder = info.zPos;
                        tieBreak = info.index;
                        matchedItemId = info.itemId;
                        note = $"character.json (zPos={sortingOrder})";
                    }
                    else
                    {
                        sortingOrder = prefixOrder;
                        note = $"Prefix fallback ({prefixOrder})";
                    }
                }
            }
            else if (isShadow)
            {
                sortingOrder = 0;
                tieBreak = -1;
                matchedItemId = "shadow";
                note = "Shadow override (0)";
            }

            bool isHead = IsHeadLayer(matchedItemId, normalizedBase, sortingOrder, isShadow);

            return new LayerEntry
            {
                fullPath = fullFilePath,
                fileName = fileName,
                filePrefixOrder = prefixOrder,
                sortingOrder = sortingOrder,
                tieBreakIndex = tieBreak,
                isHeadLayer = isHead,
                sourceNote = isHead ? $"{note} [Head]" : $"{note} [Body]"
            };
        }

        private static bool IsHeadLayer(string itemId, string normalizedBase, int sortingOrder, bool isShadow)
        {
            if (isShadow)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(itemId))
            {
                string id = itemId.ToLowerInvariant();
                if (id.StartsWith("head") || id.StartsWith("face") || id.StartsWith("hair")
                    || id.StartsWith("hat") || id.StartsWith("beard") || id.StartsWith("ear")
                    || id.StartsWith("eye") || id.StartsWith("nose") || id.StartsWith("glasses")
                    || id.StartsWith("facial"))
                {
                    return true;
                }
            }

            if (sortingOrder >= 100 && sortingOrder < 140)
            {
                return true;
            }

            return normalizedBase.Contains("human_male")
                || normalizedBase.Contains("human_female")
                || normalizedBase.Contains("neutral")
                || normalizedBase.Contains("hair")
                || normalizedBase.Contains("head")
                || normalizedBase.Contains("face")
                || normalizedBase.Contains("beard");
        }

        public static void SortLayers(List<LayerEntry> layers)
        {
            layers.Sort((a, b) =>
            {
                int cmp = a.sortingOrder.CompareTo(b.sortingOrder);
                if (cmp != 0) return cmp;

                cmp = a.tieBreakIndex.CompareTo(b.tieBreakIndex);
                if (cmp != 0) return cmp;

                return string.Compare(a.fileName, b.fileName, StringComparison.OrdinalIgnoreCase);
            });
        }

        private int FindIndexByItemId(string itemId)
        {
            for (int i = 0; i < _characterLayers.Count; i++)
            {
                if (string.Equals(_characterLayers[i].itemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return _characterLayers[i].index;
                }
            }
            return -1;
        }

        private int FindBestMatchIndex(string normalizedBase, int prefixOrder)
        {
            int closestIdx = -1;
            int closestDelta = int.MaxValue;

            for (int i = 0; i < _characterLayers.Count; i++)
            {
                CharacterLayerInfo info = _characterLayers[i];
                if (!string.Equals(info.normalizedName, normalizedBase, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (info.zPos == prefixOrder)
                {
                    return i;
                }

                int delta = Mathf.Abs(info.zPos - prefixOrder);
                if (delta < closestDelta)
                {
                    closestDelta = delta;
                    closestIdx = i;
                }
            }

            // Chỉ dùng fallback khi chênh lệch zPos nhỏ (ví dụ weapon 008 vs 009),
            // nếu lệch quá lớn giữ nguyên prefixOrder của file.
            return closestDelta <= 2 ? closestIdx : -1;
        }

        private static void ParseFilePrefix(string nameWithoutExt, out int prefixOrder, out string basePart)
        {
            Match m = Regex.Match(nameWithoutExt, @"^(\d+)\s+(.+)$");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int parsed))
            {
                prefixOrder = parsed;
                basePart = m.Groups[2].Value;
                return;
            }

            prefixOrder = 100;
            basePart = nameWithoutExt;
        }

        private static string NormalizeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = char.ToLowerInvariant(raw[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }
            return sb.ToString();
        }
    }
}
