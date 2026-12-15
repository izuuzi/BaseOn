using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Nhãn nhắc phím tương tác [E] hiển thị trên Sorting Layer WorldUI phía trên cổng dịch chuyển.
/// </summary>
public class PortalPromptUI : MonoBehaviour
{
    [SerializeField] private Canvas worldCanvas = null;
    [SerializeField] private CanvasGroup canvasGroup = null;
    [SerializeField] private TMP_Text labelText = null;
    [SerializeField] private float fadeSpeed = 12f;

    private float _targetAlpha;

    private void Awake()
    {
        if (worldCanvas == null) worldCanvas = GetComponent<Canvas>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

        if (worldCanvas != null)
        {
            worldCanvas.renderMode = RenderMode.WorldSpace;
            worldCanvas.sortingLayerName = "WorldUI";
            worldCanvas.sortingOrder = 10;
        }
    }

    private void Update()
    {
        if (canvasGroup == null) return;

        if (!Mathf.Approximately(canvasGroup.alpha, _targetAlpha))
        {
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, _targetAlpha, fadeSpeed * Time.unscaledDeltaTime);
        }

        if (canvasGroup.alpha <= 0.001f && _targetAlpha <= 0.001f && gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void Show(string message)
    {
        if (labelText != null)
        {
            labelText.text = message;
        }

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        _targetAlpha = 1f;
    }

    public void Hide()
    {
        _targetAlpha = 0f;
    }

    public void HideImmediate()
    {
        _targetAlpha = 0f;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Tạo nhanh WorldUI prompt làm con của MapPortal nếu Prefab/Scene chưa gắn sẵn.
    /// </summary>
    public static PortalPromptUI CreateRuntimeChild(Transform parent, Vector3 localOffset)
    {
        GameObject root = new GameObject("PortalPromptUI");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localOffset;
        root.transform.localScale = new Vector3(0.01f, 0.01f, 1f);

        RectTransform rootRect = root.AddComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(360f, 52f);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingLayerName = "WorldUI";
        canvas.sortingOrder = 10;

        CanvasGroup group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.08f, 0.09f, 0.14f, 0.85f);
        bgImg.raycastTarget = false;

        GameObject textObj = new GameObject("Label");
        textObj.transform.SetParent(root.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12f, 4f);
        textRect.offsetMax = new Vector2(-12f, -4f);

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 24f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(0.98f, 0.96f, 0.85f, 1f);
        tmp.raycastTarget = false;

        PortalPromptUI prompt = root.AddComponent<PortalPromptUI>();
        prompt.worldCanvas = canvas;
        prompt.canvasGroup = group;
        prompt.labelText = tmp;
        prompt.HideImmediate();
        return prompt;
    }
}
