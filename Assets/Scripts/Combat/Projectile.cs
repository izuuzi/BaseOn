using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Đạn bay theo đường thẳng (dùng cho Fireball, FireArrow của Wand và các kỹ năng bắn thẳng).
/// Hỗ trợ bay đều hoặc tăng tốc theo quãng đường, nổ AoE (Circle hoặc Box) và roll Crit độc lập cho từng mục tiêu.
/// Tự hủy khi bay đủ tầm bắn tối đa (maxRange), hoặc phát nổ (Boom) rồi hủy khi va chạm mục tiêu / vật cản.
/// Yêu cầu: Collider2D (Is Trigger = true) + Rigidbody2D (Kinematic, Gravity Scale = 0).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    public enum ExplosionShape
    {
        None = 0,
        Circle = 1,
        Box = 2
    }

    [Header("Defaults (nếu không truyền từ Initialize)")]
    [SerializeField] private float speed = 8f;
    [SerializeField] private float maxRange = 6f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private LayerMask hitLayers = new LayerMask();
    [SerializeField] private LayerMask obstacleLayers = new LayerMask();

    [Header("Explosion AoE")]
    [Tooltip("Hình dạng vùng nổ khi va chạm (None = đơn mục tiêu, Circle = hình tròn, Box = hình chữ nhật)")]
    [SerializeField] private ExplosionShape explosionShape = ExplosionShape.None;
    [Tooltip("Bán kính vùng nổ khi chọn Circle (vd: 0.5 = đường kính 1 ô)")]
    [Min(0.05f)]
    [SerializeField] private float explosionRadius = 0.5f;
    [Tooltip("Kích thước vùng nổ khi chọn Box (vd: 2x2 ô)")]
    [SerializeField] private Vector2 explosionBoxSize = new Vector2(2f, 2f);
    [Tooltip("Xoay vùng nổ Box theo hướng bay của đạn")]
    [SerializeField] private bool rotateExplosionBox = true;

    [Header("Distance Acceleration (Bay chậm đầu -> nhanh dần sau)")]
    [Tooltip("Bật để đạn bay chậm ở slowPhaseDistance đơn vị đầu rồi tăng tốc dần lên maxSpeed")]
    [SerializeField] private bool useAcceleration = false;

    [Tooltip("Tốc độ bay chậm ở giai đoạn đầu (units/giây)")]
    [SerializeField] private float initialSpeed = 2.5f;

    [Tooltip("Tốc độ tối đa đạt được ở các đơn vị sau (units/giây)")]
    [SerializeField] private float maxSpeed = 18f;

    [Tooltip("Quãng đường đầu bay chậm (mặc định 1 đơn vị)")]
    [SerializeField] private float slowPhaseDistance = 1f;

    [Tooltip("Độ dốc gia tốc sau mốc bay chậm (< 1: bứt tốc mạnh ngay sau đơn vị 1; 1: tăng tuyến tính)")]
    [SerializeField] private float accelerationExponent = 0.8f;

    [Header("Visual Rotation")]
    [SerializeField] private bool rotateToDirection = true;
    [Tooltip("Góc bù (độ) nếu sprite mặc định không hướng sang phải (vd: -90 nếu hướng lên, 0 nếu hướng phải)")]
    [SerializeField] private float rotationOffsetDegrees = 0f;

    [Header("Impact Animation")]
    [SerializeField] private Animator animator = null;
    [SerializeField] private string hitTriggerName = "Boom";
    [SerializeField] private float destroyDelayOnHit = 0.45f;
    [SerializeField] private bool resetRotationOnHit = true;

    private Vector2 _direction = Vector2.right;
    private float _traveledDistance;
    private bool _hasHit;
    private float _critRateNormalized;
    private float _critDamageMultiplier = 1f;
    private Collider2D _col;
    private readonly HashSet<IDamageable> _hitTargetsBuffer = new HashSet<IDamageable>();

    private void Awake()
    {
        _col = GetComponent<Collider2D>();
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
    }

    /// <summary>
    /// Khởi tạo thông số bay cho viên đạn ngay sau khi Instantiate (không Crit).
    /// </summary>
    public void Initialize(Vector2 direction, float damageAmount, float moveSpeed, float range, LayerMask targetLayers)
    {
        Initialize(direction, damageAmount, 0f, 1f, moveSpeed, range, targetLayers);
    }

    /// <summary>
    /// Khởi tạo thông số bay kèm cấu hình Crit để roll độc lập cho từng mục tiêu trúng vụ nổ.
    /// Nếu viên đạn bật useAcceleration, moveSpeed truyền vào sẽ đóng vai trò tốc độ tối đa (maxSpeed).
    /// </summary>
    public void Initialize(
        Vector2 direction,
        float rawDamageAmount,
        float critRateNormalized,
        float critDamageMultiplier,
        float moveSpeed,
        float range,
        LayerMask targetLayers)
    {
        _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        damage = rawDamageAmount;
        _critRateNormalized = Mathf.Clamp01(critRateNormalized);
        _critDamageMultiplier = Mathf.Max(1f, critDamageMultiplier);

        speed = Mathf.Max(0.1f, moveSpeed);
        if (useAcceleration && moveSpeed > initialSpeed)
        {
            maxSpeed = moveSpeed;
        }
        maxRange = Mathf.Max(0.1f, range);
        if (targetLayers.value != 0)
        {
            hitLayers = targetLayers;
        }
        _traveledDistance = 0f;
        _hasHit = false;

        ApplyRotation();
    }

    private void Start()
    {
        ApplyRotation();
    }

    private void Update()
    {
        if (_hasHit) return;

        float currentSpeed = EvaluateCurrentSpeed();
        float step = currentSpeed * Time.deltaTime;
        float remaining = maxRange - _traveledDistance;
        if (step >= remaining)
        {
            transform.position += (Vector3)(_direction * remaining);
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(_direction * step);
        _traveledDistance += step;
    }

    private float EvaluateCurrentSpeed()
    {
        if (!useAcceleration)
        {
            return Mathf.Max(0.1f, speed);
        }

        float safeInitial = Mathf.Max(0.1f, initialSpeed);
        float safeMax = Mathf.Max(safeInitial, maxSpeed);
        float slowDist = Mathf.Clamp(slowPhaseDistance, 0f, maxRange);

        // Trong 1 đơn vị đầu: bay chậm ổn định (nhích nhẹ 15% cuối đơn vị 1 để chuyển pha mượt)
        if (_traveledDistance <= slowDist)
        {
            float slowRatio = slowDist > 0.001f ? Mathf.Clamp01(_traveledDistance / slowDist) : 1f;
            return Mathf.Lerp(safeInitial, safeInitial * 1.15f, slowRatio * slowRatio);
        }

        // Các đơn vị sau (từ đơn vị 1 đến maxRange): bay nhanh dần liên tục lên maxSpeed
        float accelSpan = Mathf.Max(0.01f, maxRange - slowDist);
        float t = Mathf.Clamp01((_traveledDistance - slowDist) / accelSpan);
        float curvedT = Mathf.Pow(t, Mathf.Max(0.1f, accelerationExponent));
        return Mathf.Lerp(safeInitial * 1.15f, safeMax, curvedT);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_hasHit) return;

        int otherMask = 1 << other.gameObject.layer;

        // Va chạm vật cản (tường, cây...)
        if ((obstacleLayers.value & otherMask) != 0)
        {
            TriggerImpact(directTarget: null);
            return;
        }

        // Va chạm mục tiêu nhận damage
        if ((hitLayers.value & otherMask) != 0)
        {
            IDamageable directTarget = ResolveDamageable(other);
            TriggerImpact(directTarget);
        }
    }

    private void TriggerImpact(IDamageable directTarget)
    {
        _hasHit = true;
        if (_col != null) _col.enabled = false;

        ApplyImpactDamage(directTarget);

        if (CameraController2D.Instance != null)
        {
            CameraController2D.Instance.TriggerShake(0.08f, 0.1f);
        }

        if (animator != null && !string.IsNullOrEmpty(hitTriggerName) && destroyDelayOnHit > 0f)
        {
            if (resetRotationOnHit)
            {
                transform.rotation = Quaternion.identity;
            }
            animator.SetTrigger(hitTriggerName);
            Destroy(gameObject, destroyDelayOnHit);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void ApplyImpactDamage(IDamageable directTarget)
    {
        _hitTargetsBuffer.Clear();

        if (directTarget != null && _hitTargetsBuffer.Add(directTarget))
        {
            DealRolledDamage(directTarget);
        }

        if (explosionShape == ExplosionShape.None)
        {
            return;
        }

        Vector2 center = transform.position;
        Collider2D[] hits;
        if (explosionShape == ExplosionShape.Circle)
        {
            hits = Physics2D.OverlapCircleAll(center, Mathf.Max(0.05f, explosionRadius), hitLayers);
        }
        else
        {
            float angle = rotateExplosionBox ? Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg : 0f;
            hits = Physics2D.OverlapBoxAll(center, explosionBoxSize, angle, hitLayers);
        }

        for (int i = 0; i < hits.Length; i++)
        {
            IDamageable target = ResolveDamageable(hits[i]);
            if (target != null && _hitTargetsBuffer.Add(target))
            {
                DealRolledDamage(target);
            }
        }
    }

    private void DealRolledDamage(IDamageable target)
    {
        bool isCrit = _critRateNormalized > 0f && Random.value < _critRateNormalized;
        float finalDamage = isCrit ? damage * _critDamageMultiplier : damage;
        target.TakeDamage(finalDamage, _direction);
    }

    private static IDamageable ResolveDamageable(Collider2D col)
    {
        if (col == null) return null;
        IDamageable target = col.GetComponent<IDamageable>();
        if (target == null)
        {
            target = col.GetComponentInParent<IDamageable>();
        }
        return target;
    }

    private void ApplyRotation()
    {
        if (!rotateToDirection) return;

        float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg + rotationOffsetDegrees;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void OnDrawGizmosSelected()
    {
        if (explosionShape == ExplosionShape.None) return;

        Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.7f);
        if (explosionShape == ExplosionShape.Circle)
        {
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
        else
        {
            float angle = rotateExplosionBox ? Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg : 0f;
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, 0f, angle), Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, explosionBoxSize);
            Gizmos.matrix = prev;
        }
    }
}
