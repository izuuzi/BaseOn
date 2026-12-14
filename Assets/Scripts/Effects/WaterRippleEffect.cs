using UnityEngine;

/// <summary>
/// Hiệu ứng vòng gợn sóng pixel lan tỏa và mờ dần tại vị trí chân khi lội nước.
/// </summary>
public class WaterRippleEffect : MonoBehaviour
{
    private SpriteRenderer _sr;
    private float _duration;
    private float _elapsed;
    private Vector3 _startScale;
    private Vector3 _endScale;
    private Color _baseColor;

    public static void Spawn(
        Sprite rippleSprite,
        Vector3 position,
        Color color,
        float duration,
        float startScale,
        float endScale,
        string sortingLayerName,
        int sortingOrder)
    {
        if (rippleSprite == null) return;

        GameObject go = new GameObject("WaterRipple");
        go.transform.position = position;

        WaterRippleEffect fx = go.AddComponent<WaterRippleEffect>();
        fx.Init(rippleSprite, color, duration, startScale, endScale, sortingLayerName, sortingOrder);
    }

    private void Init(
        Sprite sprite,
        Color color,
        float duration,
        float startScale,
        float endScale,
        string sortingLayerName,
        int sortingOrder)
    {
        _sr = gameObject.AddComponent<SpriteRenderer>();
        _sr.sprite = sprite;
        _sr.color = color;
        _sr.sortingLayerName = sortingLayerName;
        _sr.sortingOrder = sortingOrder;

        _duration = Mathf.Max(0.05f, duration);
        _elapsed = 0f;
        _baseColor = color;
        _startScale = new Vector3(startScale, startScale, 1f);
        _endScale = new Vector3(endScale, endScale, 1f);
        transform.localScale = _startScale;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);

        transform.localScale = Vector3.Lerp(_startScale, _endScale, t);
        if (_sr != null)
        {
            Color c = _baseColor;
            c.a = _baseColor.a * (1f - t);
            _sr.color = c;
        }

        if (t >= 1f)
        {
            Destroy(gameObject);
        }
    }
}
