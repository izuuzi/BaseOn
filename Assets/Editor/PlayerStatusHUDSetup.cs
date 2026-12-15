using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BaseOn.Editor.UISetup
{
    /// <summary>
    /// Dựng hoặc cập nhật khối StatusPanel (ô Level góc trên-trái + 3 thanh HP, MP, EXP theo bộ sprite pixel-art 2x và chữ TextMeshPro SDF mượt) ở Full HD (1920x1080).
    /// </summary>
    public static class PlayerStatusHUDSetup
    {
        private const string HudPrefabPath = "Assets/Prefabs/UI/SkillHUDCanvas.prefab";
        private const string WhiteSpritePath = "Assets/Sprites/UI/Common/ui_solid_white.png";
        private const string FrameSpritePath = "Assets/Sprites/UI/StatusBar/status_bar_frame.png";
        private const string HpFillSpritePath = "Assets/Sprites/UI/StatusBar/status_bar_hp_fill.png";
        private const string MpFillSpritePath = "Assets/Sprites/UI/StatusBar/status_bar_mp_fill.png";
        private const string ExpFillSpritePath = "Assets/Sprites/UI/StatusBar/status_bar_exp_fill.png";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string TmpDefaultFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string TmpOutlineMatPath = "Assets/Materials/StatusHUD_TMP_Outline.mat";

        private const float RefWidth = 1920f;
        private const float RefHeight = 1080f;
        private const float BaseRefHeight = 448f;
        private const float PixelScale = 2f;
        private const float MarginPx = 16f;

        // Màu nền rỗng đồng bộ với lòng ô vuông bên trái (#26262E)
        private static readonly Color BarTrackBgColor = new Color32(38, 38, 46, 255);
        private static bool _waitingForTmpImport;

        [MenuItem("Tools/LPC/Setup Player Status HUD", false, 141)]
        public static void SetupStatusHudInPrefab()
        {
            if (!File.Exists(TmpSettingsPath))
            {
                if (_waitingForTmpImport) return;
                _waitingForTmpImport = true;
                AssetDatabase.importPackageCompleted += OnTmpPackageImported;
                AssetDatabase.importPackageFailed += OnTmpPackageFailed;
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                Debug.Log("[PlayerStatusHUDSetup] Đang tự động import TMP Essential Resources để dùng TextMeshPro SDF...");
                return;
            }

            BuildStatusHudInPrefab();
        }

        private static void OnTmpPackageImported(string packageName)
        {
            if (packageName != "TMP Essential Resources") return;
            CleanupTmpImportCallbacks();
            EditorApplication.delayCall += () =>
            {
                AssetDatabase.Refresh();
                BuildStatusHudInPrefab();
            };
        }

        private static void OnTmpPackageFailed(string packageName, string errorMessage)
        {
            if (packageName != "TMP Essential Resources") return;
            CleanupTmpImportCallbacks();
            ReportError($"Import TMP Essential Resources thất bại: {errorMessage}");
        }

        private static void CleanupTmpImportCallbacks()
        {
            _waitingForTmpImport = false;
            AssetDatabase.importPackageCompleted -= OnTmpPackageImported;
            AssetDatabase.importPackageFailed -= OnTmpPackageFailed;
        }

        private static void BuildStatusHudInPrefab()
        {
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (prefabAsset == null)
            {
                ReportError($"Không tìm thấy {HudPrefabPath}");
                return;
            }

            ConfigurePixelArtSpriteImporter(FrameSpritePath);
            ConfigurePixelArtSpriteImporter(HpFillSpritePath);
            ConfigurePixelArtSpriteImporter(MpFillSpritePath);
            ConfigurePixelArtSpriteImporter(ExpFillSpritePath);

            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FrameSpritePath);
            Sprite hpFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HpFillSpritePath);
            Sprite mpFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(MpFillSpritePath);
            Sprite expFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ExpFillSpritePath);

            if (whiteSprite == null || frameSprite == null || hpFillSprite == null || mpFillSprite == null || expFillSprite == null)
            {
                ReportError(
                    $"Thiếu sprite UI tại:\n- {WhiteSpritePath}\n- {FrameSpritePath}\n- {HpFillSpritePath}\n- {MpFillSpritePath}\n- {ExpFillSpritePath}");
                return;
            }

            TMP_FontAsset fontAsset = TMP_Settings.defaultFontAsset;
            if (fontAsset == null)
            {
                fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpDefaultFontPath);
            }
            if (fontAsset == null)
            {
                ReportError($"Không tìm thấy TMP Font Asset tại {TmpDefaultFontPath}. Hãy mở Window > TextMeshPro > Import TMP Essential Resources.");
                return;
            }

            Material outlineMat = GetOrCreateTmpOutlineMaterial(fontAsset);

            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            try
            {
                // Đẩy CanvasScaler lên Full HD 1920x1080 và giữ nguyên tỉ lệ hiển thị của SkillBarRoot
                CanvasScaler scaler = root.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    if (scaler.referenceResolution.y < RefHeight - 1f)
                    {
                        Transform skillBarRoot = root.transform.Find("SkillBarRoot");
                        if (skillBarRoot != null && Mathf.Approximately(skillBarRoot.localScale.x, 1f))
                        {
                            float ratio = RefHeight / BaseRefHeight;
                            skillBarRoot.localScale = new Vector3(ratio, ratio, 1f);
                            RectTransform sbRt = skillBarRoot as RectTransform;
                            if (sbRt != null)
                            {
                                sbRt.anchoredPosition = new Vector2(sbRt.anchoredPosition.x, sbRt.anchoredPosition.y * ratio);
                            }
                        }
                    }
                    scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
                }

                Transform existing = root.transform.Find("StatusPanel");
                if (existing != null) Object.DestroyImmediate(existing.gameObject);

                // Neo góc trên-trái cách lề 16px, kích thước gốc 333x78 nhân 2x = 666x156
                GameObject panel = new GameObject("StatusPanel", typeof(RectTransform), typeof(PlayerStatusHUD));
                panel.layer = root.layer;
                RectTransform panelRt = panel.GetComponent<RectTransform>();
                panelRt.SetParent(root.transform, false);
                panelRt.anchorMin = new Vector2(0f, 1f);
                panelRt.anchorMax = new Vector2(0f, 1f);
                panelRt.pivot = new Vector2(0f, 1f);
                panelRt.anchoredPosition = new Vector2(MarginPx, -MarginPx);
                panelRt.sizeDelta = new Vector2(333f * PixelScale, 78f * PixelScale);

                // 1. Ba thanh nền + Fill nằm dưới lớp khung (HP: 248x20, MP: 222x19, EXP: 207x10 tại 1x)
                Vector2 hpPos = new Vector2(78f * PixelScale, -6f * PixelScale);
                Vector2 hpSize = new Vector2(248f * PixelScale, 20f * PixelScale);
                Image hpFill = CreateBar("HpBar", panelRt, whiteSprite, hpFillSprite, BarTrackBgColor, hpPos, hpSize);

                Vector2 mpPos = new Vector2(78f * PixelScale, -31f * PixelScale);
                Vector2 mpSize = new Vector2(222f * PixelScale, 19f * PixelScale);
                Image mpFill = CreateBar("MpBar", panelRt, whiteSprite, mpFillSprite, BarTrackBgColor, mpPos, mpSize);

                Vector2 expPos = new Vector2(78f * PixelScale, -55f * PixelScale);
                Vector2 expSize = new Vector2(207f * PixelScale, 10f * PixelScale);
                Image expFill = CreateBar("ExpBar", panelRt, whiteSprite, expFillSprite, BarTrackBgColor, expPos, expSize);

                // 2. Lớp khung pixel-art phủ bên trên (lỗ rỗng ở 3 thanh giúp viền luôn sắc nét)
                GameObject frameGo = new GameObject("FrameOverlay", typeof(RectTransform), typeof(Image));
                frameGo.layer = panel.layer;
                RectTransform frameRt = frameGo.GetComponent<RectTransform>();
                frameRt.SetParent(panelRt, false);
                StretchRect(frameRt);
                Image frameImg = frameGo.GetComponent<Image>();
                frameImg.sprite = frameSprite;
                frameImg.color = Color.white;
                frameImg.raycastTarget = false;

                // 3. Lớp chữ TextMeshPro SDF mượt nằm trên cùng: Lv. X trong ô vuông trái + số trên 3 thanh
                GameObject levelBoxGo = new GameObject("LevelBox", typeof(RectTransform));
                levelBoxGo.layer = panel.layer;
                RectTransform levelBoxRt = levelBoxGo.GetComponent<RectTransform>();
                levelBoxRt.SetParent(panelRt, false);
                ConfigureTopLeftRect(levelBoxRt, new Vector2(6f * PixelScale, -6f * PixelScale), new Vector2(66f * PixelScale, 66f * PixelScale));

                TMP_Text levelText = CreateTmpText("LevelText", levelBoxRt, fontAsset, outlineMat, 30f, "Lv. 1");
                StretchRect(levelText.rectTransform);

                TMP_Text hpText = CreateBarTmpText("HpText", panelRt, fontAsset, outlineMat, 24f, "100/100", hpPos, hpSize);
                TMP_Text mpText = CreateBarTmpText("MpText", panelRt, fontAsset, outlineMat, 22f, "100/100", mpPos, mpSize);
                TMP_Text expText = CreateBarTmpText("ExpText", panelRt, fontAsset, outlineMat, 18f, "0%", expPos, expSize);
                expText.overflowMode = TextOverflowModes.Overflow;

                PlayerStatusHUD hud = panel.GetComponent<PlayerStatusHUD>();
                SerializedObject so = new SerializedObject(hud);
                so.FindProperty("hpFillImage").objectReferenceValue = hpFill;
                so.FindProperty("hpText").objectReferenceValue = hpText;
                so.FindProperty("mpFillImage").objectReferenceValue = mpFill;
                so.FindProperty("mpText").objectReferenceValue = mpText;
                so.FindProperty("expFillImage").objectReferenceValue = expFill;
                so.FindProperty("expText").objectReferenceValue = expText;
                so.FindProperty("levelText").objectReferenceValue = levelText;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[PlayerStatusHUDSetup] Đã dựng StatusPanel mới (pixel-art 2x + TextMeshPro SDF mượt) trên SkillHUDCanvas.prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Material GetOrCreateTmpOutlineMaterial(TMP_FontAsset fontAsset)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(TmpOutlineMatPath);
            if (mat == null)
            {
                EnsureFolder("Assets/Materials");
                mat = new Material(fontAsset.material);
                AssetDatabase.CreateAsset(mat, TmpOutlineMatPath);
            }

            mat.EnableKeyword("OUTLINE_ON");
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
            }
            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
            }
            if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
            {
                mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            }
            ShaderUtilities.UpdateShaderRatios(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static TMP_Text CreateBarTmpText(
            string name,
            RectTransform parent,
            TMP_FontAsset fontAsset,
            Material sharedMaterial,
            float fontSize,
            string initialText,
            Vector2 pos,
            Vector2 size)
        {
            TMP_Text txt = CreateTmpText(name, parent, fontAsset, sharedMaterial, fontSize, initialText);
            ConfigureTopLeftRect(txt.rectTransform, pos, size);
            return txt;
        }

        private static TMP_Text CreateTmpText(
            string name,
            RectTransform parent,
            TMP_FontAsset fontAsset,
            Material sharedMaterial,
            float fontSize,
            string initialText)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);

            TextMeshProUGUI txt = go.GetComponent<TextMeshProUGUI>();
            txt.font = fontAsset;
            if (sharedMaterial != null)
            {
                txt.fontSharedMaterial = sharedMaterial;
            }
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.color = Color.white;
            txt.text = initialText;
            txt.raycastTarget = false;
            return txt;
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

        private static void ConfigurePixelArtSpriteImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, 32f))
            {
                importer.spritePixelsPerUnit = 32f;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static Image CreateBar(
            string name,
            RectTransform parent,
            Sprite trackSprite,
            Sprite fillSprite,
            Color trackBgColor,
            Vector2 pos,
            Vector2 size)
        {
            GameObject bgGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            bgGo.layer = parent.gameObject.layer;
            RectTransform barRt = bgGo.GetComponent<RectTransform>();
            barRt.SetParent(parent, false);
            ConfigureTopLeftRect(barRt, pos, size);

            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = trackSprite;
            bgImg.color = trackBgColor;
            bgImg.raycastTarget = false;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.layer = parent.gameObject.layer;
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.SetParent(barRt, false);
            StretchRect(fillRt);

            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = fillSprite;
            fillImg.color = Color.white;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            return fillImg;
        }

        private static void ConfigureTopLeftRect(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void StretchRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ReportError(string message)
        {
            Debug.LogError($"[PlayerStatusHUDSetup] {message}");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Setup Player Status HUD", message, "OK");
            }
        }
    }
}
