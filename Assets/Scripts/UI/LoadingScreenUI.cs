using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn hình Loading toàn cục (DontDestroyOnLoad) hiển thị tên khu vực đích và thanh tiến độ khi chuyển map.
/// Tự động nạp từ Resources/LoadingScreenCanvas.prefab hoặc tự dựng UI dự phòng nếu chưa có Prefab.
/// </summary>
public class LoadingScreenUI : MonoBehaviour
{
    public static LoadingScreenUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup = null;
    [SerializeField] private TMP_Text areaTitleText = null;
    [SerializeField] private TMP_Text areaSubtitleText = null;
    [SerializeField] private Image progressFillImage = null;
    [SerializeField] private TMP_Text progressPercentText = null;

    [Header("Fade")]
    [SerializeField] private float fadeDuration = 0.22f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        SetVisibleImmediate(false);
    }

    public static LoadingScreenUI EnsureExists(Transform parent)
    {
        if (Instance != null)
            return Instance;

        LoadingScreenUI prefab = Resources.Load<LoadingScreenUI>(GameSession.DefaultLoadingPrefabResourcePath);
        if (prefab != null)
        {
            LoadingScreenUI spawned = Instantiate(prefab, parent);
            spawned.name = "LoadingScreenCanvas";
            Instance = spawned;
            return spawned;
        }

        return CreateFallbackUI(parent);
    }

    public IEnumerator ShowRoutine(string areaTitle, string areaSubtitle)
    {
        if (areaTitleText != null)
        {
            areaTitleText.text = string.IsNullOrWhiteSpace(areaTitle) ? "Đang chuyển khu vực..." : areaTitle;
        }

        if (areaSubtitleText != null)
        {
            bool hasSubtitle = !string.IsNullOrWhiteSpace(areaSubtitle);
            areaSubtitleText.gameObject.SetActive(hasSubtitle);
            areaSubtitleText.text = hasSubtitle ? areaSubtitle : string.Empty;
        }

        SetProgress(0f);
        gameObject.SetActive(true);
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

        yield return FadeToRoutine(1f);
    }

    public void SetProgress(float normalized)
    {
        float clamped = Mathf.Clamp01(normalized);
        if (progressFillImage != null)
        {
            progressFillImage.fillAmount = clamped;
        }

        if (progressPercentText != null)
        {
            progressPercentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        }
    }

    public IEnumerator HideRoutine()
    {
        yield return FadeToRoutine(0f);
        SetVisibleImmediate(false);
    }

    private IEnumerator FadeToRoutine(float targetAlpha)
    {
        if (canvasGroup == null)
            yield break;

        float startAlpha = canvasGroup.alpha;
        float duration = Mathf.Max(0.01f, fadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
    }

    private void SetVisibleImmediate(bool visible)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.blocksRaycasts = visible;
            canvasGroup.interactable = visible;
        }

        gameObject.SetActive(visible);
    }

    private static LoadingScreenUI CreateFallbackUI(Transform parent)
    {
        GameObject root = new GameObject("LoadingScreenCanvas");
        root.transform.SetParent(parent, false);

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

        // Nền tối toàn màn hình
        GameObject bgObj = new GameObject("Backdrop");
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color32(16, 18, 26, 255);

        // Khối nội dung căn giữa
        GameObject panelObj = new GameObject("CenterPanel");
        panelObj.transform.SetParent(root.transform, false);
        RectTransform panelRect = panelObj.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(760f, 220f);

        // Tên khu vực
        GameObject titleObj = new GameObject("AreaTitleText");
        titleObj.transform.SetParent(panelObj.transform, false);
        RectTransform titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -34f);
        titleRect.sizeDelta = new Vector2(740f, 64f);
        TextMeshProUGUI titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.fontSize = 48f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = new Color(0.97f, 0.95f, 0.88f, 1f);

        // Mô tả ngắn
        GameObject subObj = new GameObject("AreaSubtitleText");
        subObj.transform.SetParent(panelObj.transform, false);
        RectTransform subRect = subObj.AddComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 1f);
        subRect.anchorMax = new Vector2(0.5f, 1f);
        subRect.anchoredPosition = new Vector2(0f, -88f);
        subRect.sizeDelta = new Vector2(740f, 36f);
        TextMeshProUGUI subTmp = subObj.AddComponent<TextMeshProUGUI>();
        subTmp.alignment = TextAlignmentOptions.Center;
        subTmp.fontSize = 24f;
        subTmp.color = new Color(0.72f, 0.76f, 0.84f, 1f);

        // Thanh tiến độ (Track + Fill)
        Sprite whiteSprite = CreateSolidWhiteSprite();

        GameObject trackObj = new GameObject("ProgressTrack");
        trackObj.transform.SetParent(panelObj.transform, false);
        RectTransform trackRect = trackObj.AddComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0.5f, 0f);
        trackRect.anchorMax = new Vector2(0.5f, 0f);
        trackRect.anchoredPosition = new Vector2(0f, 52f);
        trackRect.sizeDelta = new Vector2(600f, 22f);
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

        // Chữ phần trăm
        GameObject pctObj = new GameObject("ProgressPercentText");
        pctObj.transform.SetParent(panelObj.transform, false);
        RectTransform pctRect = pctObj.AddComponent<RectTransform>();
        pctRect.anchorMin = new Vector2(0.5f, 0f);
        pctRect.anchorMax = new Vector2(0.5f, 0f);
        pctRect.anchoredPosition = new Vector2(0f, 18f);
        pctRect.sizeDelta = new Vector2(200f, 32f);
        TextMeshProUGUI pctTmp = pctObj.AddComponent<TextMeshProUGUI>();
        pctTmp.alignment = TextAlignmentOptions.Center;
        pctTmp.fontSize = 22f;
        pctTmp.color = new Color(0.85f, 0.90f, 0.98f, 1f);

        LoadingScreenUI ui = root.AddComponent<LoadingScreenUI>();
        ui.canvasGroup = group;
        ui.areaTitleText = titleTmp;
        ui.areaSubtitleText = subTmp;
        ui.progressFillImage = fillImg;
        ui.progressPercentText = pctTmp;
        ui.SetVisibleImmediate(false);
        return ui;
    }

    private static Sprite CreateSolidWhiteSprite()
    {
        Texture2D tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
    }
}
