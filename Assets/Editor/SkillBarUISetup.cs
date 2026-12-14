using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BaseOn.Editor.UISetup
{
    /// <summary>
    /// Tạo thanh SkillHUDCanvas dùng chung (lưu thành Assets/Prefabs/UI/SkillHUDCanvas.prefab và đặt vào Scene)
    /// đồng thời tự gắn icon kỹ năng riêng lên Prefab K9 và Wand:
    /// - Frame nằm lớp dưới cùng -> ArtDim -> ArtFill nằm trên cùng (không bị lòng khung trắng che mất Art)
    /// - Khoảng cách giữa các khung = 0.2 đơn vị (6.4 px tại PPU = 32)
    /// - Chuyển đổi qua lại giữa K9 và Wand sẽ tự động đổi bộ icon trên cùng 1 Skill Bar!
    /// </summary>
    public static class SkillBarUISetup
    {
        private const float PixelsPerUnit = 32f;
        private const float SlotSpacingUnits = 0.2f;
        private const float FramePixelSize = 31f;
        private const float ArtPixelSize = 25f;

        private const string FrameNonePath = "Assets/Sprites/UI/SkillFrame/frame_none.png";
        private const string FrameSelectedPath = "Assets/Sprites/UI/SkillFrame/frame_selected.png";
        private const string CommonDashArtPath = "Assets/Sprites/UI/Common/dash.png";
        private const string K9Skill1ArtPath = "Assets/Sprites/UI/Characters/K9/k9_skill1_slash.png";
        private const string K9Skill2ArtPath = "Assets/Sprites/UI/Characters/K9/K9_skill2_strike.png";
        private const string WandSkill1ArtPath = "Assets/Sprites/UI/Characters/Wand/wand_skill1_fireball.png";
        private const string WandSkill2ArtPath = "Assets/Sprites/UI/Characters/Wand/wand_skill2_firearrow.png";

        private const string K9PrefabPath = "Assets/Prefabs/Characters/K9.prefab";
        private const string WandPrefabPath = "Assets/Prefabs/Characters/Wand.prefab";
        private const string HudPrefabFolder = "Assets/Prefabs/UI";
        private const string HudPrefabPath = "Assets/Prefabs/UI/SkillHUDCanvas.prefab";

        [MenuItem("Tools/LPC/Setup Skill Bar UI", false, 140)]
        public static void SetupSkillBarInActiveScene()
        {
            Sprite frameNone = LoadFirstSprite(FrameNonePath);
            Sprite frameSelected = LoadFirstSprite(FrameSelectedPath);
            Sprite dashArt = LoadFirstSprite(CommonDashArtPath);
            Sprite k9Skill1Art = LoadFirstSprite(K9Skill1ArtPath);
            Sprite k9Skill2Art = LoadFirstSprite(K9Skill2ArtPath);
            Sprite wandSkill1Art = LoadFirstSprite(WandSkill1ArtPath);
            Sprite wandSkill2Art = LoadFirstSprite(WandSkill2ArtPath);

            if (frameNone == null || frameSelected == null)
            {
                EditorUtility.DisplayDialog(
                    "Setup Skill Bar UI",
                    $"Không tìm thấy sprite khung tại:\n- {FrameNonePath}\n- {FrameSelectedPath}",
                    "OK");
                return;
            }

            // 1. Gán sẵn bộ icon riêng lên Prefab K9 và Wand
            AssignIconsToCharacterPrefab(K9PrefabPath, k9Skill1Art, k9Skill2Art);
            AssignIconsToCharacterPrefab(WandPrefabPath, wandSkill1Art, wandSkill2Art);

            EnsureEventSystem();
            EnsureFolder(HudPrefabFolder);

            // 2. Xóa SkillHUDCanvas cũ trong Scene (nếu có) trước khi dựng và lưu Prefab dùng chung
            GameObject oldSceneHud = GameObject.Find("SkillHUDCanvas");
            if (oldSceneHud != null)
            {
                Undo.DestroyObjectImmediate(oldSceneHud);
            }

            float refWidth = 1920f;
            float refHeight = 1080f;

            // 3. Dựng cấu trúc SkillHUDCanvas tạm, lưu thành Prefab dùng chung tại Assets/Prefabs/UI/SkillHUDCanvas.prefab
            GameObject tempCanvasGo = BuildHudCanvasHierarchy(refWidth, refHeight, frameNone, frameSelected, dashArt, k9Skill1Art);
            GameObject savedHudPrefab;
            try
            {
                savedHudPrefab = PrefabUtility.SaveAsPrefabAsset(tempCanvasGo, HudPrefabPath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                Object.DestroyImmediate(tempCanvasGo);
            }

            // 4. Đặt instance của SkillHUDCanvas.prefab vào Scene hiện tại và kết nối với nhân vật đang Active
            GameObject sceneHudInstance = (GameObject)PrefabUtility.InstantiatePrefab(savedHudPrefab);
            Undo.RegisterCreatedObjectUndo(sceneHudInstance, "Instantiate SkillHUDCanvas");

            SkillBarUI skillBar = sceneHudInstance.GetComponentInChildren<SkillBarUI>();
            PlayerController activePc = Object.FindAnyObjectByType<PlayerController>();
            PlayerCombat activeCombat = activePc != null ? activePc.GetComponent<PlayerCombat>() : Object.FindAnyObjectByType<PlayerCombat>();

            if (activePc != null)
            {
                var pcSo = new SerializedObject(activePc);
                pcSo.FindProperty("dashCooldown").floatValue = 1f;
                pcSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(activePc);
            }

            if (skillBar != null && activeCombat != null)
            {
                // Đồng bộ icon ngay trong Edit Mode theo nhân vật đang Active trong Scene
                Sprite activeSkill1 = activeCombat.GetSkillIcon(0);
                if (activeSkill1 == null)
                {
                    bool isWand = activePc != null && activePc.name.ToLowerInvariant().Contains("wand");
                    AssignSkillIconsToComponent(activeCombat, isWand ? wandSkill1Art : k9Skill1Art, isWand ? wandSkill2Art : k9Skill2Art);
                }

                skillBar.BindToCharacter(activePc, activeCombat);
                EditorUtility.SetDirty(skillBar);
            }

            EditorSceneManager.MarkSceneDirty(sceneHudInstance.scene);
            Selection.activeGameObject = sceneHudInstance;

            EditorUtility.DisplayDialog(
                "Setup Skill Bar UI Hoàn tất",
                $"Đã tạo Prefab UI dùng chung '{HudPrefabPath}' và cập nhật vào Scene:\n" +
                "- Gắn sẵn icon Slash lên K9.prefab và icon Fireball lên Wand.prefab\n" +
                "- Khi bật K9 hoặc Wand trong Scene, thanh Skill Bar tự động đổi sang đúng bộ icon của nhân vật đó!\n\n" +
                "Hãy bấm Ctrl+S lưu Scene và bấm Play để test!",
                "OK");
        }

        private static GameObject BuildHudCanvasHierarchy(
            float refWidth,
            float refHeight,
            Sprite frameNone,
            Sprite frameSelected,
            Sprite dashArt,
            Sprite previewSkill1Art)
        {
            GameObject canvasGo = new GameObject("SkillHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(refWidth, refHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = PixelsPerUnit;

            GameObject barGo = new GameObject("SkillBarRoot", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter), typeof(SkillBarUI));
            barGo.transform.SetParent(canvasGo.transform, false);

            RectTransform barRect = barGo.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.5f, 0f);
            barRect.anchorMax = new Vector2(0.5f, 0f);
            barRect.pivot = new Vector2(0.5f, 0f);
            float uiScale = refHeight / (7f * 2f * PixelsPerUnit);
            barRect.anchoredPosition = new Vector2(0f, 0.5f * PixelsPerUnit * uiScale);
            barRect.localScale = new Vector3(uiScale, uiScale, 1f);

            HorizontalLayoutGroup layout = barGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = SlotSpacingUnits * PixelsPerUnit; // 0.2 * 32 = 6.4 px
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = barGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var mainSlots = new SkillSlotUI[4];
            for (int i = 0; i < 4; i++)
            {
                Sprite art = (i == 0) ? previewSkill1Art : null;
                mainSlots[i] = CreateSlotObject(
                    barGo.transform,
                    $"SkillSlot_{i + 1}",
                    i,
                    selectable: true,
                    isSelected: i == 0,
                    frameNone,
                    frameSelected,
                    art);
            }

            SkillSlotUI dashSlot = CreateSlotObject(
                barGo.transform,
                "DashSlot",
                -1,
                selectable: false,
                isSelected: false,
                frameNone,
                frameSelected,
                dashArt);

            SkillBarUI skillBar = barGo.GetComponent<SkillBarUI>();
            var barSo = new SerializedObject(skillBar);
            barSo.FindProperty("dashSlot").objectReferenceValue = dashSlot;
            barSo.FindProperty("defaultDashIcon").objectReferenceValue = dashArt;
            barSo.FindProperty("defaultSelectedIndex").intValue = 0;

            SerializedProperty slotsProp = barSo.FindProperty("skillSlots");
            slotsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = mainSlots[i];
            }
            barSo.ApplyModifiedPropertiesWithoutUndo();

            return canvasGo;
        }

        private static SkillSlotUI CreateSlotObject(
            Transform parent,
            string objName,
            int index,
            bool selectable,
            bool isSelected,
            Sprite frameNone,
            Sprite frameSelected,
            Sprite artSprite)
        {
            GameObject slotGo = new GameObject(objName, typeof(RectTransform), typeof(SkillSlotUI));
            slotGo.transform.SetParent(parent, false);

            RectTransform slotRect = slotGo.GetComponent<RectTransform>();
            float slotW = Mathf.Max(
            frameNone != null ? frameNone.rect.width : FramePixelSize,
            frameSelected != null ? frameSelected.rect.width : FramePixelSize);
            float slotH = Mathf.Max(
                frameNone != null ? frameNone.rect.height : FramePixelSize,
                frameSelected != null ? frameSelected.rect.height : FramePixelSize);

            slotRect.sizeDelta = new Vector2(slotW, slotH);

            // 1. Frame tạo ĐẦU TIÊN -> nằm lớp dưới cùng làm nền và nhận click chuột
            GameObject frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(slotGo.transform, false);
            RectTransform frameRect = frameGo.GetComponent<RectTransform>();
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;

            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = (selectable && isSelected) ? frameSelected : frameNone;
            frameImg.raycastTarget = true;
            frameImg.preserveAspect = true;

            // 2. ArtDim nằm ở giữa (bóng mờ icon khi đang hồi chiêu)
            GameObject dimGo = new GameObject("ArtDim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(slotGo.transform, false);
            RectTransform dimRect = dimGo.GetComponent<RectTransform>();
            dimRect.anchorMin = new Vector2(0.5f, 0.5f);
            dimRect.anchorMax = new Vector2(0.5f, 0.5f);
            dimRect.pivot = new Vector2(0.5f, 0.5f);
            dimRect.sizeDelta = new Vector2(ArtPixelSize, ArtPixelSize);

            Image dimImg = dimGo.GetComponent<Image>();
            dimImg.sprite = artSprite;
            dimImg.raycastTarget = false;
            dimImg.enabled = false;

            // 3. ArtFill tạo CUỐI CÙNG -> nằm lớp trên cùng, hiện dần từ trên xuống dưới
            GameObject fillGo = new GameObject("ArtFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(slotGo.transform, false);
            RectTransform fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0.5f, 0.5f);
            fillRect.anchorMax = new Vector2(0.5f, 0.5f);
            fillRect.pivot = new Vector2(0.5f, 0.5f);
            fillRect.sizeDelta = new Vector2(ArtPixelSize, ArtPixelSize);

            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = artSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Vertical;
            fillImg.fillOrigin = (int)Image.OriginVertical.Top;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            fillImg.enabled = artSprite != null;

            SkillSlotUI slotUi = slotGo.GetComponent<SkillSlotUI>();
            var so = new SerializedObject(slotUi);
            so.FindProperty("frameImage").objectReferenceValue = frameImg;
            so.FindProperty("backgroundDimArtImage").objectReferenceValue = dimImg;
            so.FindProperty("fillArtImage").objectReferenceValue = fillImg;
            so.FindProperty("frameNoneSprite").objectReferenceValue = frameNone;
            so.FindProperty("frameSelectedSprite").objectReferenceValue = frameSelected;
            so.FindProperty("slotIndex").intValue = index;
            so.FindProperty("selectable").boolValue = selectable;
            so.FindProperty("skillArtSprite").objectReferenceValue = artSprite;
            so.FindProperty("cooldownDimAlpha").floatValue = 0.2f;
            so.ApplyModifiedPropertiesWithoutUndo();

            return slotUi;
        }

        private static void AssignIconsToCharacterPrefab(string prefabPath, Sprite skill1Sprite, Sprite skill2Sprite)
        {
            if (skill1Sprite == null && skill2Sprite == null) return;
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefabAsset == null) return;

            PlayerCombat combat = prefabAsset.GetComponent<PlayerCombat>();
            if (combat != null)
            {
                AssignSkillIconsToComponent(combat, skill1Sprite, skill2Sprite);
            }

            PlayerController pc = prefabAsset.GetComponent<PlayerController>();
            if (pc != null)
            {
                var pcSo = new SerializedObject(pc);
                pcSo.FindProperty("dashCooldown").floatValue = 1f;
                pcSo.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SavePrefabAsset(prefabAsset);
        }

        private static void AssignSkillIconsToComponent(PlayerCombat combat, Sprite skill1Sprite, Sprite skill2Sprite)
        {
            var so = new SerializedObject(combat);
            SerializedProperty arr = so.FindProperty("skillIcons");
            arr.arraySize = 4;
            if (skill1Sprite != null)
            {
                arr.GetArrayElementAtIndex(0).objectReferenceValue = skill1Sprite;
            }
            if (skill2Sprite != null)
            {
                arr.GetArrayElementAtIndex(1).objectReferenceValue = skill2Sprite;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(combat);
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = Object.FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<BaseInputModule>() == null)
                {
                    Undo.AddComponent<InputSystemUIInputModule>(existing.gameObject);
                }
                return;
            }

            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
        }

        private static Sprite LoadFirstSprite(string assetPath)
        {
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (direct != null) return direct;

            Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (Object obj in all)
            {
                if (obj is Sprite sp) return sp;
            }
            return null;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string[] segments = assetFolderPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }
    }
}
