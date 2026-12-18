using UnityEngine;

/// <summary>
/// Quả cầu chất nhầy của Boss Slime bay theo quỹ đạo vòng cung Parabol (tối đa 9 đơn vị).
/// Khi chạm người chơi ở pha hạ cánh hoặc chạm đất ở cuối quỹ đạo sẽ gây sát thương va chạm
/// và sinh ra vũng lầy SlimeBossPuddle tồn tại 5s.
/// </summary>
public class SlimeBossProjectile : MonoBehaviour
{
    [Header("Arc & Flight")]
    [SerializeField] private float groundSpeed = 6.2f;
    [SerializeField] private float maxRange = 9f;
    [SerializeField] private float baseArcHeight = 2.1f;
    [SerializeField] private float minFlightDuration = 0.45f;

    [Header("Impact & Puddle")]
    [SerializeField] private float impactDamage = 30f;
    [SerializeField] private float hitRadius = 0.55f;
    [SerializeField] private float hitableMaxHeight = 0.65f;
    [SerializeField] private LayerMask targetLayers = new LayerMask();
    [SerializeField] private SlimeBossPuddle puddlePrefab = null;
    [SerializeField] private float puddleDuration = 5f;
    [SerializeField] private float puddleTickDamage = 15f;
    [SerializeField] private float puddleTickInterval = 0.25f;
    [SerializeField, Range(0.1f, 1f)] private float puddleSlowMultiplier = 0.6f;

    [Header("Visual & Trail")]
    [SerializeField] private Transform visualTransform = null;
    [SerializeField] private SpriteRenderer visualRenderer = null;
    [SerializeField] private SpriteRenderer shadowRenderer = null;
    [SerializeField] private float ghostSpawnInterval = 0.045f;
    [SerializeField] private float ghostFadeDuration = 0.22f;
    [SerializeField] private Color ghostTintColor = new Color(0.55f, 0.25f, 0.95f, 0.55f);

    private static Sprite _cachedShadowSprite;

    private SlimeBossEnemy _owner;
    private Vector2 _startGroundPos;
    private Vector2 _targetGroundPos;
    private Vector2 _travelDir = Vector2.right;
    private float _flightDuration = 0.8f;
    private float _currentArcHeight = 2.1f;
    private float _elapsed;
    private float _ghostTimer;
    private bool _initialized;
    private bool _hasImpacted;

    private void Awake()
    {
        EnsureHierarchyAndReferences();
    }

    public void Launch(
        SlimeBossEnemy owner,
        Vector2 startPos,
        Vector2 targetPos,
        float damageAmount,
        float maxLobRange,
        LayerMask hitMask,
        SlimeBossPuddle overridePuddlePrefab = null)
    {
        EnsureHierarchyAndReferences();

        _owner = owner;
        _startGroundPos = startPos;
        maxRange = Mathf.Max(0.5f, maxLobRange);
        impactDamage = damageAmount;
        if (hitMask.value != 0) targetLayers = hitMask;
        if (overridePuddlePrefab != null) puddlePrefab = overridePuddlePrefab;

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

        float distFactor = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(clampedDist / maxRange));
        _currentArcHeight = baseArcHeight * distFactor;

        _elapsed = 0f;
        _ghostTimer = ghostSpawnInterval;
        _hasImpacted = false;
        _initialized = true;

        transform.position = _startGroundPos;
        if (visualTransform != null) visualTransform.localPosition = Vector3.zero;
        if (shadowRenderer != null) shadowRenderer.enabled = true;
    }

    private void Update()
    {
        if (!_initialized || _hasImpacted) return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _flightDuration));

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
            float s = Mathf.Lerp(1.1f, 0.65f, heightRatio);
            shadowRenderer.transform.localScale = new Vector3(s, s, 1f);
        }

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

        if (t >= 0.65f && arcY <= hitableMaxHeight)
        {
            if (TryDamageTargetAt(groundPos))
            {
                DetonateIntoPuddle(groundPos);
                return;
            }
        }

        if (t >= 1f)
        {
            TryDamageTargetAt(_targetGroundPos);
            DetonateIntoPuddle(_targetGroundPos);
        }
    }

    private bool TryDamageTargetAt(Vector2 checkCenter)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(checkCenter, hitRadius, targetLayers);
        for (int i = 0; i < hits.Length; i++)
        {
            IDamageable dmg = hits[i].GetComponent<IDamageable>() ?? hits[i].GetComponentInParent<IDamageable>();
            if (dmg != null)
            {
                float dmgMult = _owner != null ? _owner.CurrentDamageMultiplier : 1f;
                dmg.TakeDamage(impactDamage * dmgMult, _travelDir);
                return true;
            }
        }
        return false;
    }

    private void DetonateIntoPuddle(Vector2 impactPos)
    {
        if (_hasImpacted) return;
        _hasImpacted = true;

        if (puddlePrefab != null)
        {
            SlimeBossPuddle puddle = Instantiate(puddlePrefab, new Vector3(impactPos.x, impactPos.y, 0f), Quaternion.identity);
            puddle.Initialize(_owner, puddleDuration, puddleTickDamage, puddleTickInterval, puddleSlowMultiplier, targetLayers);
            if (_owner != null)
            {
                _owner.RegisterPuddle(puddle);
            }
        }

        Destroy(gameObject);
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
                shadowGo.transform.localPosition = new Vector3(0f, -0.15f, 0f);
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
            shadowRenderer.color = new Color(0f, 0f, 0f, 0.35f);
        }
    }

    private static Sprite GetOrCreateShadowSprite()
    {
        if (_cachedShadowSprite != null) return _cachedShadowSprite;

        const int size = 16;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[size * size];
        Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c.x) / (size * 0.45f);
                float dy = (y - c.y) / (size * 0.26f);
                float d = dx * dx + dy * dy;
                pixels[y * size + x] = d <= 1f ? Color.white : Color.clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        _cachedShadowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return _cachedShadowSprite;
    }
}
