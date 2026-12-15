using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BaseOn.Editor.MapSetup
{
    /// <summary>
    /// Công cụ Editor tự động khởi tạo hệ thống cổng dịch chuyển:
    /// - Tạo/cập nhật Assets/Resources/MapCatalog.asset (map TrainingRoom, Map 1 + Prefab K9, Wand)
    /// - Tạo Assets/Resources/LoadingScreenCanvas.prefab
    /// - Tạo Assets/Prefabs/Environment/MapPortal.prefab và MapSpawnPoint.prefab
    /// - Cung cấp menu đặt nhanh cổng mới vào Scene đang mở.
    /// </summary>
    public static class MapPortalSetup
    {
        private const string ResourcesDir = "Assets/Resources";
        private const string EnvPrefabsDir = "Assets/Prefabs/Environment";
        private const string MapCatalogPath = "Assets/Resources/MapCatalog.asset";
        private const string LoadingPrefabPath = "Assets/Resources/LoadingScreenCanvas.prefab";
        private const string PortalPrefabPath = "Assets/Prefabs/Environment/MapPortal.prefab";
        private const string SpawnPrefabPath = "Assets/Prefabs/Environment/MapSpawnPoint.prefab";
        private const string K9PrefabPath = "Assets/Prefabs/Characters/K9.prefab";
        private const string WandPrefabPath = "Assets/Prefabs/Characters/Wand.prefab";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const string WhiteSpritePath = "Assets/Sprites/UI/Common/ui_solid_white.png";
        private const string TmpDefaultFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("Tools/LPC/Setup Map Portal System", false, 150)]
        public static void SetupPortalSystem()
        {
            EnsureFolderExists(ResourcesDir);
            EnsureFolderExists(EnvPrefabsDir);

            MapCatalog catalog = CreateOrUpdateMapCatalog();
            GameObject loadingPrefab = CreateOrUpdateLoadingScreenPrefab();
            GameObject spawnPrefab = CreateOrUpdateSpawnPointPrefab();
            GameObject portalPrefab = CreateOrUpdatePortalPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = catalog;
            Debug.Log(
                $"[MapPortalSetup] Hoàn tất khởi tạo hệ thống Cổng dịch chuyển:\n" +
                $"- Catalog: {MapCatalogPath}\n" +
                $"- Loading UI: {(loadingPrefab != null ? LoadingPrefabPath : "Lỗi")}\n" +
                $"- Portal Prefab: {(portalPrefab != null ? PortalPrefabPath : "Lỗi")}\n" +
                $"- SpawnPoint Prefab: {(spawnPrefab != null ? SpawnPrefabPath : "Lỗi")}");
        }

        [MenuItem("Tools/LPC/Create Portal In Current Scene", false, 151)]
        public static void CreatePortalInCurrentScene()
        {
            GameObject portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPrefabPath);
            if (portalPrefab == null)
            {
                SetupPortalSystem();
                portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPrefabPath);
            }

            if (portalPrefab == null)
            {
                Debug.LogError($"[MapPortalSetup] Không tìm thấy Prefab tại {PortalPrefabPath}");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(portalPrefab);
            if (instance != null)
            {
                Undo.RegisterCreatedObjectUndo(instance, "Create Map Portal");
                if (SceneView.lastActiveSceneView != null)
                {
                    Vector3 pivot = SceneView.lastActiveSceneView.pivot;
                    instance.transform.position = new Vector3(pivot.x, pivot.y, 0f);
                }
                Selection.activeGameObject = instance;
            }
        }

        private static MapCatalog CreateOrUpdateMapCatalog()
        {
            MapCatalog catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>(MapCatalogPath);
            bool isNew = catalog == null;
            if (isNew)
            {
                catalog = ScriptableObject.CreateInstance<MapCatalog>();
            }

            var maps = new List<MapCatalog.MapEntry>(catalog.Maps);
            EnsureMapEntry(maps, "TrainingRoom", "Phòng Huấn Luyện", "Khu vực tập luyện kỹ năng");
            EnsureMapEntry(maps, "Map 1", "Thảo Nguyên Slime", "Khu vực săn quái cơ bản");

            var chars = new List<MapCatalog.CharacterEntry>(catalog.Characters);
            EnsureCharacterEntry(chars, "K9", K9PrefabPath);
            EnsureCharacterEntry(chars, "Wand", WandPrefabPath);

            catalog.SetEntries(maps, chars);

            if (isNew)
            {
                AssetDatabase.CreateAsset(catalog, MapCatalogPath);
            }
            else
            {
                EditorUtility.SetDirty(catalog);
            }

            return catalog;
        }

        private static void EnsureMapEntry(List<MapCatalog.MapEntry> list, string sceneName, string displayName, string subtitle)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].sceneName, sceneName, System.StringComparison.OrdinalIgnoreCase))
                    return;
            }

            list.Add(new MapCatalog.MapEntry
            {
                sceneName = sceneName,
                displayName = displayName,
                subtitle = subtitle
            });
        }

        private static void EnsureCharacterEntry(List<MapCatalog.CharacterEntry> list, string charId, string prefabPath)
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            PlayerController pc = prefabGo != null ? prefabGo.GetComponent<PlayerController>() : null;
            if (pc == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].characterId, charId, System.StringComparison.OrdinalIgnoreCase))
                {
                    if (list[i].playerPrefab == null)
                    {
                        var updated = list[i];
                        updated.playerPrefab = pc;
                        list[i] = updated;
                    }
                    return;
                }
            }

            list.Add(new MapCatalog.CharacterEntry
            {
                characterId = charId,
                playerPrefab = pc
            });
        }

        private static GameObject CreateOrUpdatePortalPrefab()
        {
            GameObject root = new GameObject("MapPortal");
            BoxCollider2D col = root.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.4f, 1.4f);

            GameObject exitObj = new GameObject("ExitPoint");
            exitObj.transform.SetParent(root.transform, false);
            exitObj.transform.localPosition = new Vector3(0f, -1.35f, 0f);

            PortalPromptUI prompt = PortalPromptUI.CreateRuntimeChild(root.transform, new Vector3(0f, 0.9f, 0f));
            TMP_FontAsset defaultFont = ResolveDefaultTmpFont();
            if (defaultFont != null && prompt != null)
            {
                TMP_Text label = prompt.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.font = defaultFont;
            }

            MapPortal portal = root.AddComponent<MapPortal>();
            InputActionReference interactRef = FindInteractActionReference();
            portal.Configure(
                id: "portal_default",
                mode: MapPortal.TriggerMode.AutoEnter,
                destScene: "",
                destSpawnId: "",
                customExitPoint: exitObj.transform,
                arrivalFacing: Vector2.down,
                interactRef: interactRef);

            SerializedObject so = new SerializedObject(portal);
            SerializedProperty promptProp = so.FindProperty("promptUi");
            if (promptProp != null)
            {
                promptProp.objectReferenceValue = prompt;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PortalPrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static GameObject CreateOrUpdateSpawnPointPrefab()
        {
            GameObject root = new GameObject("MapSpawnPoint");
            MapSpawnPoint spawn = root.AddComponent<MapSpawnPoint>();
            spawn.Configure("default", true, Vector2.down);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, SpawnPrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static GameObject CreateOrUpdateLoadingScreenPrefab()
        {
            GameObject root = new GameObject("LoadingScreenCanvas");

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();

            CanvasGroup group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            TMP_FontAsset defaultFont = ResolveDefaultTmpFont();

            GameObject bgObj = new GameObject("Backdrop");
            bgObj.transform.SetParent(root.transform, false);
            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color32(16, 18, 26, 255);

            GameObject panelObj = new GameObject("CenterPanel");
            panelObj.transform.SetParent(root.transform, false);
            RectTransform panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(780f, 230f);

            TextMeshProUGUI titleTmp = CreateTmpChild(panelObj.transform, "AreaTitleText",
                new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(760f, 64f),
                48f, FontStyles.Bold, new Color(0.97f, 0.95f, 0.88f, 1f), defaultFont);

            TextMeshProUGUI subTmp = CreateTmpChild(panelObj.transform, "AreaSubtitleText",
                new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(760f, 36f),
                24f, FontStyles.Normal, new Color(0.72f, 0.76f, 0.84f, 1f), defaultFont);

            GameObject trackObj = new GameObject("ProgressTrack");
            trackObj.transform.SetParent(panelObj.transform, false);
            RectTransform trackRect = trackObj.AddComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0.5f, 0f);
            trackRect.anchorMax = new Vector2(0.5f, 0f);
            trackRect.anchoredPosition = new Vector2(0f, 56f);
            trackRect.sizeDelta = new Vector2(620f, 22f);
            Image trackImg = trackObj.AddComponent<Image>();
            trackImg.sprite = whiteSprite;
            trackImg.color = new Color32(42, 46, 62, 255);

            GameObject fillObj = new GameObject("ProgressFill");
            fillObj.transform.SetParent(trackObj.transform, false);
            RectTransform fillRect = fillObj.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.sprite = whiteSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0f;
            fillImg.color = new Color32(94, 198, 255, 255);

            TextMeshProUGUI pctTmp = CreateTmpChild(panelObj.transform, "ProgressPercentText",
                new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(200f, 32f),
                22f, FontStyles.Normal, new Color(0.85f, 0.90f, 0.98f, 1f), defaultFont);

            LoadingScreenUI loadingUi = root.AddComponent<LoadingScreenUI>();
            SerializedObject so = new SerializedObject(loadingUi);
            so.FindProperty("canvasGroup").objectReferenceValue = group;
            so.FindProperty("areaTitleText").objectReferenceValue = titleTmp;
            so.FindProperty("areaSubtitleText").objectReferenceValue = subTmp;
            so.FindProperty("progressFillImage").objectReferenceValue = fillImg;
            so.FindProperty("progressPercentText").objectReferenceValue = pctTmp;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, LoadingPrefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static TextMeshProUGUI CreateTmpChild(
            Transform parent,
            string name,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            float fontSize,
            FontStyles style,
            Color color,
            TMP_FontAsset font)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static TMP_FontAsset ResolveDefaultTmpFont()
        {
            if (TMP_Settings.defaultFontAsset != null)
                return TMP_Settings.defaultFontAsset;
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpDefaultFontPath);
        }

        private static InputActionReference FindInteractActionReference()
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference actionRef &&
                    actionRef.action != null &&
                    actionRef.action.actionMap != null &&
                    actionRef.action.actionMap.name == "Player" &&
                    actionRef.action.name == "Interact")
                {
                    return actionRef;
                }
            }

            return null;
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
                return;

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
