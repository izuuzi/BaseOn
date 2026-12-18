using UnityEngine;

/// <summary>
/// Luồng Acid Beam do Boss Slime bắn theo một hướng cố định sau khi kết thúc động tác attack_B:
/// - Duy trì ~1.2s (beam_start -> beam_loop -> beam_end).
/// - Gây tối đa 3 lần sát thương nếu va chạm người chơi (mỗi 0.35s tối đa 1 hit).
/// </summary>
public class SlimeBossAcidBeam : MonoBehaviour
{
    [Header("Timing & Damage")]
    [SerializeField] private float totalDuration = 1.45f;
    [SerializeField] private float fadeOutLeadTime = 0.18f;
    [SerializeField] private float damagePerHit = 20f;
    [SerializeField] private float hitInterval = 0.35f;
    [SerializeField] private int maxHits = 4;

    [Header("Beam Hitbox (10 units long along +X)")]
    [SerializeField] private float beamLength = 10.0f;
    [SerializeField] private float spriteNativeLength = 6.0f;
    [SerializeField] private float beamWidth = 1.05f;
    [SerializeField] private float beamStartOffset = 0.2f;
    [SerializeField] private LayerMask targetLayers = new LayerMask();

    [Header("Animation")]
    [SerializeField] private Animator animator = null;
    [SerializeField] private string beamEndTrigger = "End";

    private static readonly Collider2D[] OverlapBuffer = new Collider2D[16];

    private SlimeBossEnemy _owner;
    private Vector2 _direction = Vector2.right;
    private float _elapsed;
    private float _nextHitTimer;
    private int _hitsDealt;
    private bool _endTriggered;
    private bool _initialized;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    public void Initialize(
        SlimeBossEnemy owner,
        Vector2 origin,
        Vector2 direction,
        float duration,
        float length,
        float hitDamage,
        float tickInterval,
        int hitLimit,
        LayerMask hitMask)
    {
        _owner = owner;
        _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        totalDuration = Mathf.Max(0.4f, duration);
        beamLength = Mathf.Max(1f, length);
        damagePerHit = Mathf.Max(0f, hitDamage);
        hitInterval = Mathf.Max(0.1f, tickInterval);
        maxHits = Mathf.Max(1, hitLimit);
        if (hitMask.value != 0) targetLayers = hitMask;

        transform.position = new Vector3(origin.x, origin.y, 0f);
        float angleDeg = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
        float scaleX = beamLength / Mathf.Max(0.1f, spriteNativeLength);
        transform.localScale = new Vector3(scaleX, 1f, 1f);

        _elapsed = 0f;
        _nextHitTimer = 0.06f; // cho phép hit đầu ngay khi tia vừa phóng ra
        _hitsDealt = 0;
        _endTriggered = false;
        _initialized = true;
    }

    private void Update()
    {
        if (!_initialized) return;

        if (_owner != null && _owner.IsDead)
        {
            Destroy(gameObject);
            return;
        }

        _elapsed += Time.deltaTime;

        if (!_endTriggered && _elapsed >= Mathf.Max(0.1f, totalDuration - fadeOutLeadTime))
        {
            _endTriggered = true;
            if (animator != null && !string.IsNullOrEmpty(beamEndTrigger))
            {
                animator.SetTrigger(beamEndTrigger);
            }
        }

        if (_elapsed >= totalDuration)
        {
            Destroy(gameObject);
            return;
        }

        if (_hitsDealt >= maxHits) return;

        _nextHitTimer -= Time.deltaTime;
        if (_nextHitTimer <= 0f)
        {
            if (TryHitTargetInBeam())
            {
                _hitsDealt++;
                _nextHitTimer = hitInterval;
            }
            else
            {
                // Chưa chạm ở frame này -> tiếp tục kiểm tra mượt các frame sau mà không khóa hết nhịp tick
                _nextHitTimer = 0.04f;
            }
        }
    }

    private bool TryHitTargetInBeam()
    {
        Vector2 boxCenter = (Vector2)transform.position + _direction * (beamStartOffset + beamLength * 0.5f);
        Vector2 boxSize = new Vector2(beamLength, beamWidth);
        float angleDeg = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;

        ContactFilter2D filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = targetLayers,
            useTriggers = true
        };

        int count = Physics2D.OverlapBox(boxCenter, boxSize, angleDeg, filter, OverlapBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D col = OverlapBuffer[i];
            if (col == null) continue;

            IDamageable dmg = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
            if (dmg != null)
            {
                float dmgMult = _owner != null ? _owner.CurrentDamageMultiplier : 1f;
                dmg.TakeDamage(damagePerHit * dmgMult, _direction);
                return true;
            }
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.45f, 1f, 0.3f, 0.55f);
        Vector2 dir = _direction.sqrMagnitude > 0.001f ? _direction.normalized : (Vector2)transform.right;
        Vector2 c = (Vector2)transform.position + dir * (beamStartOffset + beamLength * 0.5f);
        Matrix4x4 prev = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(c, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(beamLength, beamWidth, 0f));
        Gizmos.matrix = prev;
    }
}
