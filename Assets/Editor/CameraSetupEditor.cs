using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.U2D;

namespace BaseOn.Editor.CameraSetup
{
    public static class CameraSetupEditor
    {
        private const string TilesetFolder = "Assets/Sprites/Environment/Pipoya RPG Tileset 32x32";
        private const string AtlasPath = "Assets/Sprites/Environment/EnvironmentTileset.spriteatlas";

        [MenuItem("Tools/LPC/Setup Main Camera 2D", false, 150)]
        public static void SetupMainCameraInActiveScene()
        {
            Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                EditorUtility.DisplayDialog("Setup Main Camera 2D", "Không tìm thấy Camera nào trong Scene hiện tại.", "OK");
                return;
            }

            // Đảm bảo Main Camera nằm độc lập ở gốc Scene (không làm con của nhân vật)
            if (cam.transform.parent != null)
            {
                Undo.SetTransformParent(cam.transform, null, "Detach Main Camera From Parent");
            }

            // Tắt MSAA trên Camera (MSAA gây viền nhiễu giữa các ô gạch Pixel Art Tilemap)
            cam.allowMSAA = false;

            CameraController2D controller = cam.GetComponent<CameraController2D>();
            if (controller == null)
            {
                controller = Undo.AddComponent<CameraController2D>(cam.gameObject);
            }

            PlayerController activePlayer = Object.FindAnyObjectByType<PlayerController>();
            var so = new SerializedObject(controller);
            so.FindProperty("snapToPixelGrid").boolValue = true;
            so.FindProperty("assetsPixelsPerUnit").floatValue = 32f;
            if (activePlayer != null)
            {
                so.FindProperty("followTarget").objectReferenceValue = activePlayer.transform;
                Vector3 p = activePlayer.transform.position;
                Undo.RecordObject(cam.transform, "Align Camera To Player");
                cam.transform.position = new Vector3(p.x, p.y, cam.transform.position.z);

                if (activePlayer.TryGetComponent(out Rigidbody2D rb))
                {
                    Undo.RecordObject(rb, "Enable Player Rigidbody2D Interpolate");
                    rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                    EditorUtility.SetDirty(rb);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            CreateOrUpdateEnvironmentSpriteAtlas();

            EditorUtility.SetDirty(cam);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            Selection.activeGameObject = cam.gameObject;

            EditorUtility.DisplayDialog(
                "Setup Main Camera 2D Hoàn tất",
                "Đã cấu hình Main Camera & chống nhiễu Tilemap:\n" +
                "- Bật Snap To Pixel Grid (32 PPU) & tắt MSAA trên Camera\n" +
                "- Bật Rigidbody2D Interpolate cho nhân vật\n" +
                "- Tạo SpriteAtlas có Padding = 4 cho bộ Tileset môi trường\n\n" +
                "Lưu ý: Trong cửa sổ Game của Unity Editor, hãy để thanh trượt Scale = 1x (tránh số lẻ như 1.13x) để hình pixel sắc nét nhất!",
                "OK");
        }

        [MenuItem("Tools/LPC/Fix Tilemap Shimmer (Sprite Atlas)", false, 152)]
        public static void CreateOrUpdateEnvironmentSpriteAtlas()
        {
            if (!AssetDatabase.IsValidFolder(TilesetFolder)) return;

            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            bool isNew = atlas == null;
            if (isNew)
            {
                atlas = new SpriteAtlas();
                AssetDatabase.CreateAsset(atlas, AtlasPath);
            }

            Object folderObj = AssetDatabase.LoadAssetAtPath<Object>(TilesetFolder);
            if (folderObj != null)
            {
                var so = new SerializedObject(atlas);
                SerializedProperty packables = so.FindProperty("m_EditorData.packables");
                if (packables != null)
                {
                    packables.arraySize = 1;
                    packables.GetArrayElementAtIndex(0).objectReferenceValue = folderObj;
                }

                SerializedProperty padding = so.FindProperty("m_EditorData.packingSettings.padding");
                if (padding != null) padding.intValue = 4;

                SerializedProperty enableRot = so.FindProperty("m_EditorData.packingSettings.enableRotation");
                if (enableRot != null) enableRot.boolValue = false;

                SerializedProperty tightPack = so.FindProperty("m_EditorData.packingSettings.enableTightPacking");
                if (tightPack != null) tightPack.boolValue = false;

                SerializedProperty filterMode = so.FindProperty("m_EditorData.textureSettings.filterMode");
                if (filterMode != null) filterMode.intValue = (int)FilterMode.Point;

                SerializedProperty generateMipMaps = so.FindProperty("m_EditorData.textureSettings.generateMipMaps");
                if (generateMipMaps != null) generateMipMaps.boolValue = false;

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/LPC/Create Camera Focus Zone", false, 151)]
        public static void CreateSampleCameraFocusZone()
        {
            GameObject zoneGo = new GameObject("CameraFocusZone");
            Undo.RegisterCreatedObjectUndo(zoneGo, "Create CameraFocusZone");

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 center = cam.transform.position;
                zoneGo.transform.position = new Vector3(center.x + 2f, center.y, 0f);
            }

            BoxCollider2D triggerCol = zoneGo.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(1.5f, 1.5f);

            GameObject pointGo = new GameObject("CamPoint_Target");
            pointGo.transform.SetParent(zoneGo.transform, false);
            pointGo.transform.localPosition = new Vector3(4f, 2f, 0f);

            CameraFocusTrigger2D focusTrigger = zoneGo.AddComponent<CameraFocusTrigger2D>();
            var so = new SerializedObject(focusTrigger);
            SerializedProperty stepsProp = so.FindProperty("focusSteps");
            stepsProp.arraySize = 1;
            SerializedProperty firstStep = stepsProp.GetArrayElementAtIndex(0);
            firstStep.FindPropertyRelative("targetPoint").objectReferenceValue = pointGo.transform;
            firstStep.FindPropertyRelative("holdDuration").floatValue = 2f;
            firstStep.FindPropertyRelative("panSmoothTime").floatValue = 0.35f;
            firstStep.FindPropertyRelative("customOrthoSize").floatValue = 5.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(zoneGo.scene);
            Selection.activeGameObject = zoneGo;
        }
    }
}
