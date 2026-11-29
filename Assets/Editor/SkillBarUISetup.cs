using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BaseOn.Editor.UISetup
{
    /// <summary>
    /// Tạo nhanh thanh Skill Bar UI (4 ô kỹ năng + 1 ô Dash bên phải) khớp chuẩn 32 PPU:
    /// - Khoảng cách giữa các khung = 0.2 đơn vị (6.4 px tại PPU = 32)
    /// - Mặc định ô 1 ở trạng thái selected (gắn art Slash của K9), ô 2-4 trống ở trạng thái none
    /// - Ô Dash nằm ngay cạnh phải, không chọn được (luôn none), hiển thị cooldown 1s khi bấm Space
    /// </summary>
    public static class SkillBarUISetup
    {
        private const float PixelsPerUnit = 32f;
        private const float SlotSpacingUnits = 0.2f;
        private const float FramePixelSize = 31f;
        private const float ArtPixelSize = 25f;

        private const string FrameNonePath = "Assets/Sprites/UI/SkillFrame/frame_none.png";
        private const string FrameSelectedPath = "Assets/Sprites/UI/SkillFrame/frame_selected.png";
        private const string K9Skill1ArtPath = "Assets/Sprites/UI/Characters/K9/Skill1/skill1_k9_art.png";
        private const string K9DashArtPath = "Assets/Sprites/UI/Characters/K9/Dash/dash.png";

        [MenuItem("Tools/LPC/Setup Skill Bar UI", false, 140)]
        public static void SetupSkillBarInActiveScene()
        {
            Sprite frameNone = LoadFirstSprite(FrameNonePath);
            Sprite frameSelected = LoadFirstSprite(FrameSelectedPath);
            Sprite k9Skill1Art = LoadFirstSprite(K9Skill1ArtPath);
            Sprite dashArt = LoadFirstSprite(K9DashArtPath);

            if (frameNone == null || frameSelected == null)
            {
                EditorUtility.DisplayDialog(
                    "Setup Skill Bar UI",
                    $"Không tìm thấy sprite khung tại:\n- {FrameNonePath}\n- {FrameSelectedPath}",
                    "OK");
                return;
            }

            EnsureEventSystem();

            // Tính độ phân giải tham chiếu để 32 UI pixels = đúng 1 đơn vị thế giới (World Unit)
            Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindAnyObjectByType<Camera>();
            float orthoSize = (cam != null && cam.orthographic) ? cam.orthographicSize : 7f;
            float refHeight = orthoSize * 2f * PixelsPerUnit; // vd: 7 * 2 * 32 = 448
            float refWidth = Mathf.Round(refHeight * 16f / 9f);

            Canvas canvas = FindOrCreateSkillCanvas(refWidth, refHeight);

            // Xóa SkillBarRoot cũ nếu chạy lại tool để cập nhật sạch sẽ
            Transform existingBar = canvas.transform.Find("SkillBarRoot");
            if (existingBar != null)
            {
                Undo.DestroyObjectImmediate(existingBar.gameObject);
            }

            GameObject barGo = new GameObject("SkillBarRoot", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter), typeof(SkillBarUI));
            Undo.RegisterCreatedObjectUndo(barGo, "Create Skill Bar UI");
            barGo.transform.SetParent(canvas.transform, false);

            RectTransform barRect = barGo.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.5f, 0f);
            barRect.anchorMax = new Vector2(0.5f, 0f);
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.anchoredPosition = new Vector2(0f, 0.5f * PixelsPerUnit); // Cách đáy màn hình 0.5 đơn vị

            HorizontalLayoutGroup layout = barGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = SlotSpacingUnits * PixelsPerUnit; // 0.2 * 32 = 6.4 px (đúng 0.2 đơn vị)
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = barGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Tạo 4 ô kỹ năng chính (ô 1 có Slash art & selected, ô 2-4 trống & none)
            var mainSlots = new SkillSlotUI[4];
            for (int i = 0; i < 4; i++)
            {
                Sprite art = (i == 0) ? k9Skill1Art : null;
                bool isDefaultSelected = (i == 0);
                mainSlots[i] = CreateSlotObject(
                    barGo.transform,
                    $"SkillSlot_{i + 1}",
                    i,
                    selectable: true,
                    isSelected: isDefaultSelected,
                    frameNone,
                    frameSelected,
                    art);
            }

            // Tạo ô Dash ngay bên phải khay skill (không chọn được, luôn none, gắn art dash)
            SkillSlotUI dashSlot = CreateSlotObject(
                barGo.transform,
                "DashSlot",
                -1,
                selectable: false,
                isSelected: false,
                frameNone,
                frameSelected,
                dashArt);

            // Gán tham chiếu cho SkillBarUI
            SkillBarUI skillBar = barGo.GetComponent<SkillBarUI>();
            PlayerController pc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            PlayerCombat combat = pc != null ? pc.GetComponent<PlayerCombat>() : UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();

            var barSo = new SerializedObject(skillBar);
            barSo.FindProperty("playerController").objectReferenceValue = pc;
            barSo.FindProperty("playerCombat").objectReferenceValue = combat;
            barSo.FindProperty("dashSlot").objectReferenceValue = dashSlot;
            barSo.FindProperty("defaultSelectedIndex").intValue = 0;

            SerializedProperty slotsProp = barSo.FindProperty("skillSlots");
            slotsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = mainSlots[i];
            }
            barSo.ApplyModifiedPropertiesWithoutUndo();

            // Đảm bảo Player trong Scene có dashCooldown = 1s và liên kết SkillBarUI
            if (pc != null)
            {
                var pcSo = new SerializedObject(pc);
                pcSo.FindProperty("dashCooldown").floatValue = 1f;
                pcSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pc);
            }
            if (combat != null)
            {
                var cbSo = new SerializedObject(combat);
                cbSo.FindProperty("skillBar").objectReferenceValue = skillBar;
                cbSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(combat);
            }

            EditorSceneManager.MarkSceneDirty(barGo.scene);
            Selection.activeGameObject = barGo;

            EditorUtility.DisplayDialog(
                "Setup Skill Bar UI Hoàn tất",
                "Đã tạo xong thanh Skill Bar (4 ô Skill + 1 ô Dash bên phải, khoảng cách 0.2 đơn vị):\n" +
                "- Ô 1: Selected + Art Slash (K9)\n" +
                "- Ô 2, 3, 4: None (Trống)\n" +
                "- Ô Dash: Cố định trạng thái None, Cooldown = 1 giây (Space)\n\n" +
                "Hãy bấm Ctrl+S lưu Scene và bấm Play để test!",
                "OK");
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
            slotRect.sizeDelta = new Vector2(FramePixelSize, FramePixelSize);

            // 1. Nền mờ của Art khi đang hồi chiêu (nằm dưới cùng)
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

            // 2. Art chính hiện dần từ trên xuống theo tiến độ hồi chiêu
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

            // 3. Khung viền (Frame: None / Selected) nằm trên cùng để nhận click chuột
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

        private static Canvas FindOrCreateSkillCanvas(float refWidth, float refHeight)
        {
            GameObject existing = GameObject.Find("SkillHUDCanvas");
            if (existing != null && existing.TryGetComponent(out Canvas existingCanvas))
            {
                if (existing.TryGetComponent(out CanvasScaler existingScaler))
                {
                    ConfigureScaler(existingScaler, refWidth, refHeight);
                }
                return existingCanvas;
            }

            GameObject canvasGo = new GameObject("SkillHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create SkillHUDCanvas");

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            ConfigureScaler(scaler, refWidth, refHeight);

            return canvas;
        }

        private static void ConfigureScaler(CanvasScaler scaler, float refWidth, float refHeight)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(refWidth, refHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // Khớp chiều cao Camera để 32 UI px = đúng 1 World Unit
            scaler.referencePixelsPerUnit = PixelsPerUnit;
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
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

            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (UnityEngine.Object obj in all)
            {
                if (obj is Sprite sp) return sp;
            }
            return null;
        }
    }
}
