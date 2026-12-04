using UnityEngine;

/// <summary>
/// Đạn bay theo đường thẳng (dùng cho Fireball của Wand và các kỹ năng bắn thẳng).
/// Tự hủy khi bay đủ tầm bắn tối đa (maxRange), hoặc khi va chạm mục tiêu / vật cản.
/// Yêu cầu: Collider2D (Is Trigger = true) + Rigidbody2D (Kinematic, Gravity Scale = 0).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    [Header("Defaults (nếu không truyền từ Initialize)")]
    [SerializeField] private float speed = 8f;
    [SerializeField] private float maxRange = 6f;
    [SerializeField] private float damage = 10f;
    [SerializeField] private LayerMask hitLayers = new LayerMask();
    [SerializeField] private LayerMask obstacleLayers = new LayerMask();

    [Header("Visual Rotation")]
    [SerializeField] private bool rotateToDirection = true;
    [Tooltip("Góc bù (độ) nếu sprite mặc định không hướng sang phải (vd: -90 nếu hướng lên, 180 nếu hướng trái)")]
    [SerializeField] private float rotationOffsetDegrees = 0f;

    [Header("Impact Animation")]
    [SerializeField] private Animator animator = null;
    [SerializeField] private string hitTriggerName = "Boom";
    [SerializeField] private float destroyDelayOnHit = 0.45f;
    [SerializeField] private bool resetRotationOnHit = true;

    private Vector2 _direction = Vector2.right;
    private float _traveledDistance;
    private bool _hasHit;
    private Collider2D _col;

    private void Awake()
    {
        _col = GetComponent<Collider2D>();
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
    }

    /// <summary>
    /// Khởi tạo thông số bay cho viên đạn ngay sau khi Instantiate.
    /// </summary>
    public void Initialize(Vector2 direction, float damageAmount, float moveSpeed, float range, LayerMask targetLayers)
    {
        _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        damage = damageAmount;
        speed = Mathf.Max(0.1f, moveSpeed);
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

        float step = speed * Time.deltaTime;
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

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_hasHit) return;

        int otherMask = 1 << other.gameObject.layer;

        // Va chạm vật cản (tường, cây...)
        if ((obstacleLayers.value & otherMask) != 0)
        {
            TriggerImpact();
            return;
        }

        // Va chạm mục tiêu nhận damage
        if ((hitLayers.value & otherMask) != 0)
        {
            IDamageable target = other.GetComponent<IDamageable>();
            if (target != null)
            {
                target.TakeDamage(damage, _direction);
            }
            TriggerImpact();
        }
    }

    private void TriggerImpact()
    {
        _hasHit = true;
        if (_col != null) _col.enabled = false;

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

    private void ApplyRotation()
    {
        if (!rotateToDirection) return;

        float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg + rotationOffsetDegrees;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
