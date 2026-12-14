using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BaseOn.Editor.UISetup
{
    /// <summary>
    /// Dựng hoặc cập nhật khối StatusPanel (khối Level góc trên-trái + 3 thanh HP, MP, EXP 5 vạch giật cấp) ở Full HD (1920x1080).
    /// </summary>
    public static class PlayerStatusHUDSetup
    {
        private const string HudPrefabPath = "Assets/Prefabs/UI/SkillHUDCanvas.prefab";
        private const string WhiteSpritePath = "Assets/Sprites/UI/Common/ui_solid_white.png";
        private const string LevelBadgeSpritePath = "Assets/Sprites/UI/Common/level_badge_yellow.png";
        private const float RefWidth = 1920f;
        private const float RefHeight = 1080f;
        private const float BaseRefHeight = 448f;

        private static readonly Color BarBgColor = new Color(0.12f, 0.12f, 0.14f, 0.90f);
        private static readonly Color HpColor = new Color(0.93f, 0.11f, 0.14f, 1f);
        private static readonly Color MpColor = new Color(0.00f, 0.64f, 0.91f, 1f);
        private static readonly Color ExpColor = new Color(0.65f, 0.90f, 0.12f, 1f);
        private static readonly Color DividerColor = new Color(0.05f, 0.05f, 0.07f, 0.90f);

        [MenuItem("Tools/LPC/Setup Player Status HUD", false, 141)]
        public static void SetupStatusHudInPrefab()
        {
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (prefabAsset == null)
            {
                EditorUtility.DisplayDialog("Setup Player Status HUD", $"Không tìm thấy {HudPrefabPath}", "OK");
                return;
            }

            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            Sprite badgeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LevelBadgeSpritePath);
            if (whiteSprite == null || badgeSprite == null)
            {
                EditorUtility.DisplayDialog("Setup Player Status HUD", $"Thiếu sprite UI tại:\n- {WhiteSpritePath}\n- {LevelBadgeSpritePath}", "OK");
                return;
            }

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

                // Neo sát góc trên-trái như bản nháp
                GameObject panel = new GameObject("StatusPanel", typeof(RectTransform), typeof(PlayerStatusHUD));
                panel.layer = root.layer;
                RectTransform panelRt = panel.GetComponent<RectTransform>();
                panelRt.SetParent(root.transform, false);
                panelRt.anchorMin = new Vector2(0f, 1f);
                panelRt.anchorMax = new Vector2(0f, 1f);
                panelRt.pivot = new Vector2(0f, 1f);
                panelRt.anchoredPosition = Vector2.zero;
                panelRt.sizeDelta = new Vector2(584f, 126f);

                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                // Khối Level màu vàng bo góc dưới-phải ở góc trên-trái (124 x 126)
                GameObject badgeGo = new GameObject("LevelBox", typeof(RectTransform), typeof(Image));
                badgeGo.layer = panel.layer;
                RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
                badgeRt.SetParent(panelRt, false);
                badgeRt.anchorMin = new Vector2(0f, 1f);
                badgeRt.anchorMax = new Vector2(0f, 1f);
                badgeRt.pivot = new Vector2(0f, 1f);
                badgeRt.anchoredPosition = Vector2.zero;
                badgeRt.sizeDelta = new Vector2(124f, 126f);

                Image badgeImg = badgeGo.GetComponent<Image>();
                badgeImg.sprite = badgeSprite;
                badgeImg.type = Image.Type.Sliced;
                badgeImg.raycastTarget = false;

                Text levelText = CreateOutlinedText("LevelText", badgeRt, font, 30, TextAnchor.MiddleCenter, "Lv. 1");
                StretchRect(levelText.rectTransform);

                // 3 thanh xếp sát bên phải LevelBox (x = 124), dài ngắn giật cấp
                const float barsX = 124f;

                // HP Bar (460 x 44)
                Image hpFill = CreateBar("HpBar", panelRt, whiteSprite, BarBgColor, HpColor, new Vector2(barsX, 0f), new Vector2(460f, 44f), out RectTransform hpRt);
                Text hpText = CreateOutlinedText("HpText", hpRt, font, 24, TextAnchor.MiddleCenter, "100/100");
                StretchRect(hpText.rectTransform);

                // MP Bar (412 x 40) ngay dưới HP
                Image mpFill = CreateBar("MpBar", panelRt, whiteSprite, BarBgColor, MpColor, new Vector2(barsX, -44f), new Vector2(412f, 40f), out RectTransform mpRt);
                Text mpText = CreateOutlinedText("MpText", mpRt, font, 22, TextAnchor.MiddleCenter, "100/100");
                StretchRect(mpText.rectTransform);

                // EXP Bar (388 x 18) ngay dưới MP, chia 5 vạch, % nổi giữa thanh
                Image expFill = CreateBar("ExpBar", panelRt, whiteSprite, BarBgColor, ExpColor, new Vector2(barsX, -84f), new Vector2(388f, 18f), out RectTransform expRt);
                for (int i = 1; i <= 4; i++)
                {
                    float normX = i * 0.2f;
                    GameObject div = new GameObject($"Div_{i}", typeof(RectTransform), typeof(Image));
                    div.layer = panelRt.gameObject.layer;
                    RectTransform drt = div.GetComponent<RectTransform>();
                    drt.SetParent(expRt, false);
                    drt.anchorMin = new Vector2(normX, 0f);
                    drt.anchorMax = new Vector2(normX, 1f);
                    drt.pivot = new Vector2(0.5f, 0.5f);
                    drt.anchoredPosition = Vector2.zero;
                    drt.sizeDelta = new Vector2(2f, 0f);
                    Image dim = div.GetComponent<Image>();
                    dim.sprite = whiteSprite;
                    dim.color = DividerColor;
                    dim.raycastTarget = false;
                }

                Text expText = CreateOutlinedText("ExpText", expRt, font, 22, TextAnchor.MiddleCenter, "0%");
                expText.verticalOverflow = VerticalWrapMode.Overflow;
                expText.horizontalOverflow = HorizontalWrapMode.Overflow;
                RectTransform expTextRt = expText.rectTransform;
                expTextRt.anchorMin = new Vector2(0.5f, 0.5f);
                expTextRt.anchorMax = new Vector2(0.5f, 0.5f);
                expTextRt.pivot = new Vector2(0.5f, 0.5f);
                expTextRt.anchoredPosition = Vector2.zero;
                expTextRt.sizeDelta = new Vector2(120f, 32f);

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
                Debug.Log("[PlayerStatusHUDSetup] Đã dựng StatusPanel theo bản nháp (Full HD 1920x1080) trên SkillHUDCanvas.prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Image CreateBar(string name, RectTransform parent, Sprite sprite, Color bgColor, Color fillColor, Vector2 pos, Vector2 size, out RectTransform barRt)
        {
            GameObject bgGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            bgGo.layer = parent.gameObject.layer;
            barRt = bgGo.GetComponent<RectTransform>();
            barRt.SetParent(parent, false);
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 1f);
            barRt.anchoredPosition = pos;
            barRt.sizeDelta = size;

            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = sprite;
            bgImg.color = bgColor;
            bgImg.raycastTarget = false;

            Outline outline = bgGo.GetComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.layer = parent.gameObject.layer;
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.SetParent(barRt, false);
            StretchRect(fillRt);

            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = sprite;
            fillImg.color = fillColor;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            return fillImg;
        }

        private static Text CreateOutlinedText(string name, RectTransform parent, Font font, int fontSize, TextAnchor alignment, string initialText)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);

            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = alignment;
            txt.color = Color.white;
            txt.text = initialText;
            txt.raycastTarget = false;

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);
            return txt;
        }

        private static void StretchRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
