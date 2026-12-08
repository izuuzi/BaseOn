using UnityEngine;

/// <summary>
/// Đạn nguyên tố của Slime bay theo quỹ đạo vòng cung hướng lên (2.5D Parabolic Lob) trong không gian 2D Top-Down:
/// - Tọa độ gốc (transform.position) di chuyển trên mặt đất tới điểm rơi mục tiêu (tối đa 6 đơn vị), kèm bóng đổ nhỏ dưới đất.
/// - Phần Visual của đạn bay vồng lên theo đường Parabol h(t) = 4 * H * t * (1 - t) và sinh bóng mờ (AfterimageGhost) liên tục.
/// - Khi chạm đất hoặc đánh trúng Player ở giai đoạn hạ cánh thì kích hoạt animation "_hit" rồi tự hủy.
/// </summary>
public class SlimeArcProjectile : MonoBehaviour
{
    [Header("Arc & Flight")]
    [SerializeField] private float groundSpeed = 5.5f;
    [SerializeField] private float maxRange = 6f;
    [SerializeField] private float baseArcHeight = 1.6f;
    [SerializeField] private float minFlightDuration = 0.45f;

    [Header("Damage & Collision")]
    [SerializeField] private float damage = 8f;
    [SerializeField] private float hitRadius = 0.38f;
    [Tooltip("Độ cao giả lập tối đa mà viên đạn có thể va trúng thân người chơi khi đang hạ xuống")]
    [SerializeField] private float hitableMaxHeight = 0.55f;
    [SerializeField] private LayerMask targetLayers = new LayerMask();

    [Header("Visual & Hit Animation")]
    [SerializeField] private Transform visualTransform = null;
    [SerializeField] private SpriteRenderer visualRenderer = null;
    [SerializeField] private Animator visualAnimator = null;
    [SerializeField] private SpriteRenderer shadowRenderer = null;
    [SerializeField] private string hitTriggerName = "Hit";
    [SerializeField] private float hitAnimDuration = 0.5f;

    [Header("Afterimage Trail")]
    [SerializeField] private float ghostSpawnInterval = 0.045f;
    [SerializeField] private float ghostFadeDuration = 0.22f;
    [SerializeField] private Color ghostTintColor = new Color(0.45f, 0.85f, 1f, 0.55f);

    private static Sprite _cachedShadowSprite;

    private Vector2 _startGroundPos;
    private Vector2 _targetGroundPos;
    private Vector2 _travelDir = Vector2.right;
    private float _flightDuration = 0.8f;
    private float _currentArcHeight = 1.6f;
    private float _elapsed;
    private float _ghostTimer;
    private bool _initialized;
    private bool _hasImpacted;

    private void Awake()
    {
        EnsureHierarchyAndReferences();
    }

    /// <summary>
    /// Khởi tạo đường bay hình vòng cung từ vị trí xuất phát tới vị trí mục tiêu (giới hạn trong maxRange = 6 đơn vị).
    /// </summary>
    public void Launch(Vector2 startPos, Vector2 targetPos, float damageAmount, float maxLobRange, LayerMask hitMask, Color trailTint)
    {
        EnsureHierarchyAndReferences();

        _startGroundPos = startPos;
        maxRange = Mathf.Max(0.5f, maxLobRange);
        damage = damageAmount;
        if (hitMask.value != 0)
        {
            targetLayers = hitMask;
        }
        ghostTintColor = trailTint;

        Vector2 delta = targetPos - startPos;
        float dist = delta.magnitude;
        if (dist < 0.01f)
        {
            _travelDir = Vector2.right;
            dist = 1f;
        }
        else
        {
            _travelDir = delta / dist;
        }

        float clampedDist = Mathf.Min(dist, maxRange);
        _targetGroundPos = _startGroundPos + _travelDir * clampedDist;

        float safeSpeed = Mathf.Max(0.5f, groundSpeed);
        _flightDuration = Mathf.Max(minFlightDuration, clampedDist / safeSpeed);

        // Độ cao vòm tỉ lệ hợp lý theo cự ly bắn (bắn gần vòm vừa phải, bắn xa 6 đơn vị vòm cao rõ rệt)
        float distFactor = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(clampedDist / maxRange));
        _currentArcHeight = baseArcHeight * distFactor;

        _elapsed = 0f;
        _ghostTimer = ghostSpawnInterval;
        _hasImpacted = false;
        _initialized = true;

        transform.position = _startGroundPos;
        if (visualTransform != null)
        {
            visualTransform.localPosition = Vector3.zero;
        }
        if (shadowRenderer != null)
        {
            shadowRenderer.enabled = true;
        }
    }

    private void Update()
    {
        if (!_initialized || _hasImpacted) return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _flightDuration));

        // 1. Cập nhật vị trí mặt đất và độ cao vòng cung Parabol hướng lên
        Vector2 groundPos = Vector2.Lerp(_startGroundPos, _targetGroundPos, t);
        transform.position = groundPos;

        float arcY = 4f * _currentArcHeight * t * (1f - t);
        if (visualTransform != null)
        {
            visualTransform.localPosition = new Vector3(0f, arcY, 0f);
        }

        if (shadowRenderer != null)
        {
            float heightRatio = _currentArcHeight > 0.01f ? Mathf.Clamp01(arcY / _currentArcHeight) : 0f;
            float s = Mathf.Lerp(1f, 0.6f, heightRatio);
            shadowRenderer.transform.localScale = new Vector3(s, s, 1f);
        }

        // 2. Sinh bóng mờ (Afterimage) dọc theo đường cong Parabol trên không
        _ghostTimer -= Time.deltaTime;
        if (_ghostTimer <= 0f && visualRenderer != null)
        {
            AfterimageGhost.Spawn(
                visualRenderer,
                null,
                visualRenderer.transform.position,
                ghostTintColor,
                ghostFadeDuration,
                visualRenderer.sortingLayerName,
                visualRenderer.sortingOrder - 1);
            _ghostTimer = Mathf.Max(0.015f, ghostSpawnInterval);
        }

        // 3. Kiểm tra đánh trúng Player khi đạn đang hạ độ cao ở nửa sau quỹ đạo
        if (t >= 0.65f && arcY <= hitableMaxHeight)
        {
            if (TryDamageTargetAt(groundPos))
            {
                TriggerImpact(keepVisualOffset: true);
                return;
            }
        }

        // 4. Chạm đất ở cuối quỹ đạo vòng cung (t >= 1)
        if (t >= 1f)
        {
            TryDamageTargetAt(_targetGroundPos);
            TriggerImpact(keepVisualOffset: false);
        }
    }

    private bool TryDamageTargetAt(Vector2 checkCenter)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(checkCenter, hitRadius, targetLayers);
        bool hitAny = false;
        for (int i = 0; i < hits.Length; i++)
        {
            IDamageable dmg = hits[i].GetComponent<IDamageable>();
            if (dmg == null)
            {
                dmg = hits[i].GetComponentInParent<IDamageable>();
            }
            if (dmg != null)
            {
                dmg.TakeDamage(damage, _travelDir);
                hitAny = true;
                break;
            }
        }
        return hitAny;
    }

    private void TriggerImpact(bool keepVisualOffset)
    {
        if (_hasImpacted) return;
        _hasImpacted = true;

        if (shadowRenderer != null)
        {
            shadowRenderer.enabled = false;
        }

        if (!keepVisualOffset && visualTransform != null)
        {
            visualTransform.localPosition = Vector3.zero;
        }

        if (visualAnimator != null && !string.IsNullOrEmpty(hitTriggerName) && hitAnimDuration > 0f)
        {
            visualAnimator.SetTrigger(hitTriggerName);
            Destroy(gameObject, hitAnimDuration);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void EnsureHierarchyAndReferences()
    {
        if (visualTransform == null)
        {
            Transform foundVis = transform.Find("Visual");
            visualTransform = foundVis != null ? foundVis : transform;
        }
        if (visualRenderer == null && visualTransform != null)
        {
            visualRenderer = visualTransform.GetComponent<SpriteRenderer>();
        }
        if (visualAnimator == null && visualTransform != null)
        {
            visualAnimator = visualTransform.GetComponent<Animator>();
        }

        if (shadowRenderer == null)
        {
            Transform foundShadow = transform.Find("GroundShadow");
            if (foundShadow != null)
            {
                shadowRenderer = foundShadow.GetComponent<SpriteRenderer>();
            }
            else if (visualTransform != transform)
            {
                GameObject shadowGo = new GameObject("GroundShadow");
                shadowGo.transform.SetParent(transform, false);
                shadowGo.transform.localPosition = new Vector3(0f, -0.12f, 0f);
                shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
                if (visualRenderer != null)
                {
                    shadowRenderer.sharedMaterial = visualRenderer.sharedMaterial;
                    shadowRenderer.sortingLayerID = visualRenderer.sortingLayerID;
                    shadowRenderer.sortingOrder = visualRenderer.sortingOrder - 2;
                }
            }
        }

        if (shadowRenderer != null && shadowRenderer.sprite == null)
        {
            shadowRenderer.sprite = GetOrCreateShadowSprite();
            shadowRenderer.color = new Color(0f, 0f, 0f, 0.32f);
        }
    }

    private static Sprite GetOrCreateShadowSprite()
    {
        if (_cachedShadowSprite != null) return _cachedShadowSprite;

        const int w = 14, h = 7;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float rx = w * 0.5f;
        float ry = h * 0.5f;

        Color32[] pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - cx) / rx;
                float ny = (y - cy) / ry;
                pixels[y * w + x] = (nx * nx + ny * ny <= 1f)
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(0, 0, 0, 0);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        _cachedShadowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
        return _cachedShadowSprite;
    }
}
