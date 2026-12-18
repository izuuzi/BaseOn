using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vũng lầy độc do quả cầu của Boss Slime phát nổ tạo thành:
/// - Tồn tại trong 5s (explode -> loop -> fade_out).
/// - Gây sát thương duy trì theo chu kỳ (vd: 4 sát thương mỗi 0.5s) cho người chơi giẫm phải.
/// - Làm chậm tốc độ di chuyển người chơi (vd: -40%) thông qua PlayerController.SetSlowMultiplier để không xung đột với WaterWader.
/// </summary>
public class SlimeBossPuddle : MonoBehaviour
{
    [Header("Duration & Damage")]
    [SerializeField] private float totalDuration = 5f;
    [SerializeField] private float fadeOutLeadTime = 0.5f;
    [SerializeField] private float damagePerTick = 15f;
    [SerializeField] private float tickInterval = 0.25f;
    [SerializeField, Range(0.1f, 1f)] private float slowSpeedMultiplier = 0.6f;

    [Header("Hit Area (Top-down ellipse matching 96x96 puddle sprite)")]
    [SerializeField] private Vector2 puddleHalfExtents = new Vector2(1.18f, 0.72f);
    [SerializeField] private Vector2 puddleCenterOffset = new Vector2(0f, -0.08f);
    [SerializeField] private LayerMask targetLayers = new LayerMask();

    [Header("Animation")]
    [SerializeField] private Animator animator = null;
    [SerializeField] private string fadeOutTrigger = "FadeOut";

    private static readonly Collider2D[] OverlapBuffer = new Collider2D[16];

    private SlimeBossEnemy _owner;
    private float _elapsed;
    private float _tickTimer;
    private bool _fadeTriggered;
    private bool _initialized;

    private readonly HashSet<PlayerController> _slowedPlayers = new HashSet<PlayerController>();
    private readonly HashSet<PlayerController> _currentFramePlayers = new HashSet<PlayerController>();
    private readonly List<PlayerController> _toRemoveCache = new List<PlayerController>();

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    public void Initialize(
        SlimeBossEnemy owner,
        float duration,
        float tickDamage,
        float interval,
        float slowMultiplier,
        LayerMask hitMask)
    {
        _owner = owner;
        totalDuration = Mathf.Max(0.8f, duration);
        damagePerTick = Mathf.Max(0f, tickDamage);
        tickInterval = Mathf.Max(0.1f, interval);
        slowSpeedMultiplier = Mathf.Clamp(slowMultiplier, 0.1f, 1f);
        if (hitMask.value != 0) targetLayers = hitMask;

        _elapsed = 0f;
        _tickTimer = 0.1f; // nhịp sát thương đầu tiên gần như ngay khi vừa nổ
        _fadeTriggered = false;
        _initialized = true;
    }

    private void Update()
    {
        if (!_initialized)
        {
            _initialized = true;
            _tickTimer = 0.1f;
        }

        _elapsed += Time.deltaTime;

        if (!_fadeTriggered && _elapsed >= Mathf.Max(0.1f, totalDuration - fadeOutLeadTime))
        {
            _fadeTriggered = true;
            if (animator != null && !string.IsNullOrEmpty(fadeOutTrigger))
            {
                animator.SetTrigger(fadeOutTrigger);
            }
        }

        if (_elapsed >= totalDuration)
        {
            CleanupAndDestroy();
            return;
        }

        UpdateSlowAndDamage();
    }

    private void UpdateSlowAndDamage()
    {
        _currentFramePlayers.Clear();

        Vector2 center = (Vector2)transform.position + puddleCenterOffset;
        float checkRadius = Mathf.Max(puddleHalfExtents.x, puddleHalfExtents.y);

        ContactFilter2D filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = targetLayers,
            useTriggers = true
        };

        int count = Physics2D.OverlapCircle(center, checkRadius, filter, OverlapBuffer);

        _tickTimer -= Time.deltaTime;
        bool shouldDamageThisFrame = _tickTimer <= 0f;
        if (shouldDamageThisFrame)
        {
            _tickTimer = tickInterval;
        }

        bool damagedAny = false;
        for (int i = 0; i < count; i++)
        {
            Collider2D col = OverlapBuffer[i];
            if (col == null) continue;

            // Kiểm tra theo hình elip dẹt 2.5D khớp mặt vũng lầy
            Vector2 closest = col.ClosestPoint(center);
            Vector2 delta = closest - center;
            float normDistSq =
                (delta.x * delta.x) / Mathf.Max(0.01f, puddleHalfExtents.x * puddleHalfExtents.x) +
                (delta.y * delta.y) / Mathf.Max(0.01f, puddleHalfExtents.y * puddleHalfExtents.y);

            if (normDistSq > 1f) continue;

            PlayerController pc = col.GetComponent<PlayerController>() ?? col.GetComponentInParent<PlayerController>();
            if (pc != null)
            {
                _currentFramePlayers.Add(pc);
                if (_slowedPlayers.Add(pc))
                {
                    pc.SetSlowMultiplier(this, slowSpeedMultiplier);
                }
            }

            if (shouldDamageThisFrame && !damagedAny && damagePerTick > 0f)
            {
                IDamageable dmg = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    float dmgMult = _owner != null ? _owner.CurrentDamageMultiplier : 1f;
                    Vector2 pushDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.down;
                    dmg.TakeDamage(damagePerTick * dmgMult, pushDir);
                    damagedAny = true;
                }
            }
        }

        // Gỡ làm chậm nếu người chơi bước ra khỏi vũng lầy
        _toRemoveCache.Clear();
        foreach (PlayerController pc in _slowedPlayers)
        {
            if (pc == null || !_currentFramePlayers.Contains(pc))
            {
                _toRemoveCache.Add(pc);
            }
        }
        for (int i = 0; i < _toRemoveCache.Count; i++)
        {
            PlayerController pc = _toRemoveCache[i];
            if (pc != null) pc.ClearSlowMultiplier(this);
            _slowedPlayers.Remove(pc);
        }
    }

    public void ForceExpire()
    {
        CleanupAndDestroy();
    }

    private void CleanupAndDestroy()
    {
        ClearAllSlows();
        if (_owner != null)
        {
            _owner.NotifyPuddleRemoved(this);
        }
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        ClearAllSlows();
    }

    private void ClearAllSlows()
    {
        foreach (PlayerController pc in _slowedPlayers)
        {
            if (pc != null) pc.ClearSlowMultiplier(this);
        }
        _slowedPlayers.Clear();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 0.2f, 0.9f, 0.45f);
        Vector3 c = transform.position + (Vector3)puddleCenterOffset;
        Gizmos.DrawWireCube(c, new Vector3(puddleHalfExtents.x * 2f, puddleHalfExtents.y * 2f, 0f));
    }
}
