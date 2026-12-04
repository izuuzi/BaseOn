using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Xử lý combat của Player (hỗ trợ cả cận chiến Melee lẫn bắn đạn RangedProjectile như Wand).
/// - Đọc Input Action "Player/Attack"
/// - Trigger animation tấn công trên Body &amp; Head animator
/// - Sau windup delay: quét OverlapBox (Melee) hoặc spawn Projectile bay thẳng (Ranged)
/// - Cooldown = thời lượng animation
///
/// Thiết kế: tách Input → Logic để dễ chuyển sang Online (Rpc) sau này.
/// </summary>
[RequireComponent(typeof(AimController))]
public class PlayerCombat : MonoBehaviour
{
    public enum AttackMode
    {
        Melee = 0,
        RangedProjectile = 1
    }

    // ── Inspector ────────────────────────────────────────────────
    [Header("Mode &amp; Input")]
    [SerializeField] private AttackMode attackMode = AttackMode.Melee;
    [SerializeField] private InputActionReference attackAction = null;

    [Header("Animators")]
    [SerializeField] private Animator bodyAnimator = null;
    [SerializeField] private Animator headAnimator = null;

    [Header("Timing")]
    [Tooltip("Độ trễ từ lúc bắt đầu animation đến lúc đòn đánh / đạn kích hoạt (giây)")]
    [SerializeField] private float windupDelay = 0.15f;

    [Tooltip("Thời gian cooldown sau mỗi đòn (giây). Nên khớp với thời lượng animation.")]
    [SerializeField] private float attackCooldown = 0.5f;

    [Header("Melee Hitbox")]
    [Tooltip("Kích thước hitbox cận chiến (world units)")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(1.0f, 0.8f);

    [Tooltip("Khoảng cách từ Player center đến tâm hitbox theo hướng nhắm")]
    [SerializeField] private float hitboxOffset = 0.7f;

    [Header("Ranged / Projectile (Wand)")]
    [SerializeField] private Projectile projectilePrefab = null;
    [SerializeField] private float projectileSpeed = 8f;
    [SerializeField] private float projectileRange = 6f;
    [SerializeField] private float projectileSpawnOffset = 0.5f;

    [Header("Target &amp; Damage")]
    [Tooltip("LayerMask các đối tượng có thể bị hit (vd: Enemy)")]
    [SerializeField] private LayerMask hitLayers = new LayerMask();
    [SerializeField] private float baseDamage = 10f;

    // ── Animator hashes ─────────────────────────────────────────
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int MoveXHash  = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash  = Animator.StringToHash("MoveY");

    // ── Private state ────────────────────────────────────────────
    [Header("UI Skill Icons (Riêng cho từng nhân vật)")]
    [Tooltip("Danh sách 4 icon kỹ năng (ô 1..4) của nhân vật này. Ô nào để trống trên UI sẽ trống.")]
    [SerializeField] private Sprite[] skillIcons = new Sprite[4];

    [Tooltip("Icon Dash riêng (nếu để trống sẽ dùng icon Dash chung trên SkillBarUI).")]
    [SerializeField] private Sprite dashIcon = null;

    [Header("UI Skill Bar (Tự động kết nối)")]
    [SerializeField] private SkillBarUI skillBar = null;

    private AimController _aim;
    private PlayerController _playerController;
    private float _cooldownTimer;
    private float _totalCooldown = 0.5f;
    private bool _isAttacking;

    /// <summary>True khi nhân vật đang trong thời gian thực hiện đòn đánh.</summary>
    public bool IsAttacking => _isAttacking;

    /// <summary>Icon Dash riêng của nhân vật (hoặc null nếu dùng icon chung).</summary>
    public Sprite DashIcon => dashIcon;

    /// <summary>Lấy icon kỹ năng tại ô chỉ định (0..3).</summary>
    public Sprite GetSkillIcon(int slotIndex)
    {
        if (skillIcons == null || slotIndex < 0 || slotIndex >= skillIcons.Length)
            return null;
        return skillIcons[slotIndex];
    }

    /// <summary>Tiến độ hồi chiêu từ 0 (vừa đánh) đến 1 (đã hồi xong).</summary>
    public float CooldownNormalized => _cooldownTimer <= 0f
        ? 1f
        : 1f - Mathf.Clamp01(_cooldownTimer / Mathf.Max(0.001f, _totalCooldown));

    public void SetSkillBar(SkillBarUI bar)
    {
        skillBar = bar;
    }

    // ── Unity Lifecycle ──────────────────────────────────────────
    private void Awake()
    {
        _aim = GetComponent<AimController>();
        _playerController = GetComponent<PlayerController>();
    }

    private void OnEnable()
    {
        if (attackAction != null)
            attackAction.action.Enable();

        if (skillBar == null)
        {
            skillBar = Object.FindAnyObjectByType<SkillBarUI>();
        }
        if (skillBar != null)
        {
            skillBar.BindToCharacter(_playerController, this);
        }
    }

    private void OnDisable()
    {
        if (attackAction != null)
            attackAction.action.Disable();
    }

    private void Update()
    {
        // Đếm cooldown
        if (_cooldownTimer > 0f)
            _cooldownTimer -= Time.deltaTime;

        // Nhận input (bỏ qua nếu đang chiếu Cutscene, click lên UI hoặc đang chọn ô skill trống)
        if (_playerController != null && _playerController.IsInputLocked)
            return;

        if (attackAction != null && attackAction.action.WasPressedThisFrame())
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (skillBar != null && !skillBar.CanActivateSelectedSkill())
                return;

            TryAttack();
        }
    }

    // ── Public (dễ gọi từ Online Rpc sau này) ───────────────────

    /// <summary>
    /// Thử thực hiện một đòn tấn công.
    /// Trả về true nếu thành công, false nếu đang cooldown hoặc đang attack.
    /// </summary>
    public bool TryAttack()
    {
        if (_isAttacking || _cooldownTimer > 0f)
            return false;

        if (_playerController != null && _playerController.IsDashing)
            return false;

        StartCoroutine(AttackRoutine(_aim.AimDirection));
        return true;
    }

    // ── Internal ─────────────────────────────────────────────────

    private IEnumerator AttackRoutine(Vector2 aimDir)
    {
        _isAttacking = true;
        _totalCooldown = Mathf.Max(0.01f, attackCooldown);
        _cooldownTimer = _totalCooldown;

        // --- Cập nhật MoveX/MoveY trên animator theo hướng nhắm ---
        // để BlendTree chọn đúng clip slash_{dir} và đồng bộ hướng quay của PlayerController
        Vector2 snapped = SnapToCardinal(aimDir);
        if (_playerController != null)
        {
            _playerController.SetFacingDirection(snapped);
        }
        SetAnimatorDirection(snapped);

        // --- Trigger animation ---
        if (bodyAnimator != null) bodyAnimator.SetTrigger(AttackHash);
        if (headAnimator != null) headAnimator.SetTrigger(AttackHash);

        // --- Windup delay ---
        yield return new WaitForSeconds(windupDelay);

        // --- Thực thi đòn đánh theo chế độ ---
        Vector2 dir = aimDir.normalized;
        if (attackMode == AttackMode.RangedProjectile)
        {
            SpawnProjectile(dir);
        }
        else
        {
            PerformMeleeHitbox(dir);
        }

        // --- Chờ hết cooldown rồi mới cho attack lại ---
        float remainingCooldown = Mathf.Max(0f, attackCooldown - windupDelay);
        if (remainingCooldown > 0f)
        {
            yield return new WaitForSeconds(remainingCooldown);
        }
        _isAttacking = false;
    }

    private void PerformMeleeHitbox(Vector2 dir)
    {
        Vector2 origin = (Vector2)transform.position + dir * hitboxOffset;
        Collider2D[] hits = Physics2D.OverlapBoxAll(origin, hitboxSize, 0f, hitLayers);

        bool hitAny = false;
        foreach (Collider2D col in hits)
        {
            IDamageable target = col.GetComponent<IDamageable>();
            if (target != null)
            {
                target.TakeDamage(baseDamage, dir);
                hitAny = true;
            }
        }

        if (hitAny && CameraController2D.Instance != null)
        {
            CameraController2D.Instance.TriggerShake(0.07f, 0.08f);
        }
    }

    private void SpawnProjectile(Vector2 dir)
    {
        if (projectilePrefab == null)
        {
            Debug.LogWarning("[PlayerCombat] Chưa gán Projectile Prefab cho chế độ RangedProjectile.");
            return;
        }

        Vector2 spawnPos = (Vector2)transform.position + dir * projectileSpawnOffset;
        Projectile proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        proj.Initialize(dir, baseDamage, projectileSpeed, projectileRange, hitLayers);
    }

    private void SetAnimatorDirection(Vector2 dir)
    {
        if (bodyAnimator != null)
        {
            bodyAnimator.SetFloat(MoveXHash, dir.x);
            bodyAnimator.SetFloat(MoveYHash, dir.y);
        }
        if (headAnimator != null)
        {
            headAnimator.SetFloat(MoveXHash, dir.x);
            headAnimator.SetFloat(MoveYHash, dir.y);
        }
    }

    /// <summary>
    /// Làm tròn vector về một trong 4 hướng chính (Up/Down/Left/Right).
    /// </summary>
    private static Vector2 SnapToCardinal(Vector2 dir)
    {
        if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
            return new Vector2(Mathf.Sign(dir.x), 0f);
        else
            return new Vector2(0f, Mathf.Sign(dir.y));
    }

    // ── Debug Gizmo ──────────────────────────────────────────────
    private void OnDrawGizmosSelected()
    {
        if (_aim == null) return;

        if (attackMode == AttackMode.RangedProjectile)
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.8f);
            Vector3 start = transform.position + (Vector3)(_aim.AimDirection * projectileSpawnOffset);
            Vector3 end = start + (Vector3)(_aim.AimDirection * projectileRange);
            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(end, 0.15f);
        }
        else
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Vector2 origin = (Vector2)transform.position + _aim.AimDirection * hitboxOffset;
            Gizmos.DrawWireCube(origin, hitboxSize);
        }
    }
}
