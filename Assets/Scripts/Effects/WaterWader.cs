using UnityEngine;

/// <summary>
/// Xử lý khi nhân vật hoặc quái đi xuống mặt nước:
/// - Kiểm tra chính xác tại điểm chân (footPivot) bằng Physics2D.OverlapCircle (không bị Hurtbox trên đầu kích hoạt nhầm)
/// - Cắt phần chân bị ngập bằng shader BaseOn/SpriteWaterClip (world Y < footY + submergeDepth)
/// - Hiện bóng nước elip tối màu bám ngay dưới mặt cắt chân (Ground, order -5)
/// - Sinh các vệt/vòng sóng trắng lan tỏa phía sau khi di chuyển hoặc lướt (Ground, order -6)
/// - Giảm nhẹ tốc độ di chuyển khi ở trong vùng WaterZone
/// </summary>
public class WaterWader : MonoBehaviour
{
    private static readonly int WaterClipEnabledId = Shader.PropertyToID("_WaterClipEnabled");
    private static readonly int WaterPlaneYId = Shader.PropertyToID("_WaterPlaneY");

    [Header("Depth & Pivot")]
    [Tooltip("Điểm gốc dưới chân (nên trỏ vào SortPivot; để trống sẽ tự tìm SortPivot hoặc dùng transform)")]
    [SerializeField] private Transform footPivot = null;

    [Tooltip("Độ sâu ngập nước tính từ chân lên (nhân vật ~0.30, Slime ~0.18)")]
    [SerializeField] private float submergeDepth = 0.30f;

    [Tooltip("Bán kính kiểm tra mặt nước ngay tại điểm chân")]
    [SerializeField] private float footCheckRadius = 0.12f;

    [Header("Movement")]
    [SerializeField, Range(0.2f, 1.5f)] private float defaultWadeSpeedMultiplier = 0.82f;
    [Tooltip("Nếu tắt (vd: Boss Slime sống ở vùng nước), chỉ cắt mặt nước & tạo sóng mà không bị làm chậm tốc độ")]
    [SerializeField] private bool applySpeedPenalty = true;

    [Header("Water Shadow (Bóng nước bám dưới chân)")]
    [SerializeField] private Sprite waterShadowSprite = null;
    [SerializeField] private Color waterShadowColor = new Color(0.03f, 0.05f, 0.08f, 0.68f);
    [SerializeField] private float waterShadowScale = 0.85f;
    [SerializeField] private float waterShadowYOffset = -0.02f;

    [Header("Water Ripple Trail (Vệt sóng lan tỏa khi bước đi)")]
    [SerializeField] private Sprite rippleSprite = null;
    [SerializeField] private Color rippleTrailColor = new Color(0.85f, 0.96f, 1f, 0.78f);
    [SerializeField] private float stepRippleInterval = 0.22f;
    [SerializeField] private float dashRippleInterval = 0.08f;
    [SerializeField] private float rippleDuration = 0.45f;
    [SerializeField] private float rippleStartScale = 0.55f;
    [SerializeField] private float rippleEndScale = 1.05f;
    [SerializeField] private string rippleSortingLayer = "Ground";
    [SerializeField] private int rippleSortingOrder = -6;

    private static Sprite s_fallbackShadowSprite;

    private SpriteRenderer[] _renderers;
    private MaterialPropertyBlock _mpb;
    private SpriteRenderer _waterShadowRenderer;
    private PlayerController _playerController;
    private SlimeEnemy _slimeEnemy;

    private Vector3 _lastPos;
    private float _rippleTimer;
    private bool _isWading;
    private int _waterLayerMask;

    private void Awake()
    {
        int waterLayer = LayerMask.NameToLayer("Water");
        _waterLayerMask = waterLayer >= 0 ? (1 << waterLayer) : 0;

        _mpb = new MaterialPropertyBlock();
        _playerController = GetComponent<PlayerController>();
        _slimeEnemy = GetComponent<SlimeEnemy>();

        if (footPivot == null)
        {
            Transform found = transform.Find("SortPivot");
            footPivot = found != null ? found : transform;
        }

        _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        CreateWaterShadow();
        _lastPos = transform.position;
    }

    private void OnDisable()
    {
        SetWadingState(false, 1f);
    }

    private void LateUpdate()
    {
        Vector3 delta = transform.position - _lastPos;
        float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        _lastPos = transform.position;

        CheckFootInWater(out bool inWater, out float speedMult);
        if (inWater != _isWading)
        {
            SetWadingState(inWater, speedMult);
        }

        if (!_isWading) return;

        float planeY = GetWaterPlaneY();
        ApplyClipPropertyBlock(true, planeY);

        if (_waterShadowRenderer != null)
        {
            float bob = Mathf.Sin(Time.time * 4.5f) * 0.025f;
            _waterShadowRenderer.transform.position = new Vector3(footPivot.position.x, planeY + waterShadowYOffset, 0f);
            float pulse = waterShadowScale * (1f + bob);
            _waterShadowRenderer.transform.localScale = new Vector3(pulse, pulse, 1f);
            _waterShadowRenderer.color = waterShadowColor;
        }

        bool isDashing = _playerController != null && _playerController.IsDashing;
        if (speed > 0.2f || isDashing)
        {
            _rippleTimer -= Time.deltaTime;
            if (_rippleTimer <= 0f)
            {
                _rippleTimer = isDashing ? dashRippleInterval : stepRippleInterval;
                WaterRippleEffect.Spawn(
                    rippleSprite,
                    new Vector3(footPivot.position.x, planeY, 0f),
                    rippleTrailColor,
                    rippleDuration,
                    rippleStartScale,
                    rippleEndScale,
                    rippleSortingLayer,
                    rippleSortingOrder);
            }
        }
        else
        {
            _rippleTimer = 0f;
        }
    }

    private void CheckFootInWater(out bool inWater, out float speedMult)
    {
        inWater = false;
        speedMult = defaultWadeSpeedMultiplier;
        if (_waterLayerMask == 0 || footPivot == null) return;

        Collider2D hit = Physics2D.OverlapCircle(footPivot.position, footCheckRadius, _waterLayerMask);
        if (hit == null) return;

        inWater = true;
        WaterZone zone = hit.GetComponent<WaterZone>();
        if (zone != null)
        {
            speedMult = zone.SpeedMultiplier;
        }
    }

    private void SetWadingState(bool wading, float speedMultiplier)
    {
        _isWading = wading;

        if (_waterShadowRenderer != null)
        {
            _waterShadowRenderer.enabled = wading;
        }

        ApplyClipPropertyBlock(wading, wading ? GetWaterPlaneY() : 0f);

        if (applySpeedPenalty)
        {
            float mult = wading ? speedMultiplier : 1f;
            if (_playerController != null) _playerController.SetSpeedMultiplier(mult);
            if (_slimeEnemy != null) _slimeEnemy.SetSpeedMultiplier(mult);
        }
    }

    private float GetWaterPlaneY()
    {
        Vector3 basePos = footPivot != null ? footPivot.position : transform.position;
        return basePos.y + submergeDepth;
    }

    private void ApplyClipPropertyBlock(bool enabled, float planeY)
    {
        if (_renderers == null) return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            SpriteRenderer sr = _renderers[i];
            if (sr == null || sr == _waterShadowRenderer) continue;

            sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(WaterClipEnabledId, enabled ? 1f : 0f);
            _mpb.SetFloat(WaterPlaneYId, planeY);
            sr.SetPropertyBlock(_mpb);
        }
    }

    private void CreateWaterShadow()
    {
        Sprite shadowSpr = waterShadowSprite != null ? waterShadowSprite : GetOrCreateFallbackShadowSprite();
        if (shadowSpr == null) return;

        GameObject shadowGo = new GameObject("WaterShadow");
        shadowGo.transform.SetParent(transform, false);
        _waterShadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
        _waterShadowRenderer.sprite = shadowSpr;
        _waterShadowRenderer.color = waterShadowColor;
        _waterShadowRenderer.sortingLayerName = rippleSortingLayer;
        _waterShadowRenderer.sortingOrder = rippleSortingOrder + 1;
        _waterShadowRenderer.enabled = false;
    }

    private static Sprite GetOrCreateFallbackShadowSprite()
    {
        if (s_fallbackShadowSprite != null) return s_fallbackShadowSprite;

        const int w = 32;
        const int h = 16;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[w * h];
        const float cx = 15.5f;
        const float cy = 7.5f;
        const float rx = 14.5f;
        const float ry = 6.5f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x - cx) / rx;
                float dy = (y - cy) / ry;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d <= 0.82f) pixels[y * w + x] = Color.white;
                else if (d <= 1.0f) pixels[y * w + x] = new Color(1f, 1f, 1f, 0.67f);
                else pixels[y * w + x] = Color.clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        s_fallbackShadowSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 32f);
        return s_fallbackShadowSprite;
    }
}
