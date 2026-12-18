using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Xử lý combat của Player (hỗ trợ cận chiến Melee, bắn đạn RangedProjectile và kỹ năng theo từng ô trên Skill Bar).
/// - Đọc Input Action "Player/Attack" và kích hoạt đúng ô kỹ năng đang chọn trên SkillBarUI
/// - Tiêu hao MP từ PlayerStats, tính sát thương theo AD/AP và roll Crit độc lập theo từng đòn / từng mục tiêu
/// - Quản lý thời gian cast (khóa di chuyển/hành động) tách biệt với thời gian hồi chiêu cho từng ô (Slot 1..4)
/// - Hỗ trợ Skill 2 đa chế độ:
///   + DoubleMeleeAoE (K9 Back Slash): chém 2 lần liên tiếp về phía trước, gây sát thương phạm vi (AoE) 2 lần
///   + CastProjectile (Wand FireArrow): đứng vận chiêu 3 giai đoạn (Enter -> Idle -> Release) khớp đúng castTime (>= 1s) rồi bắn đạn
///
/// Thiết kế: tách Input -> TryUseSkill(slotIndex) để dễ chuyển sang Online (Rpc) sau này.
/// </summary>
[RequireComponent(typeof(AimController))]
public class PlayerCombat : MonoBehaviour
{
    public enum AttackMode
    {
        Melee = 0,
        RangedProjectile = 1
    }

    public enum Skill2Mode
    {
        DoubleMeleeAoE = 0,
        CastProjectile = 1
    }

    private const int MaxSkillSlots = 4;
    private const float MinCastTimeSeconds = 1f;

    // ── Inspector ────────────────────────────────────────────────
    [Header("Mode & Input")]
    [SerializeField] private AttackMode attackMode = AttackMode.Melee;
    [SerializeField] private InputActionReference attackAction = null;

    [Header("Animators")]
    [SerializeField] private Animator bodyAnimator = null;
    [SerializeField] private Animator headAnimator = null;

    [Header("Skill 1 - Timing & Cost")]
    [Tooltip("MP tiêu hao khi dùng Kỹ năng số 1")]
    [Min(0f)]
    [SerializeField] private float skill1MpCost = 0f;

    [Tooltip("Thời gian cast / khóa di chuyển của Kỹ năng số 1 (giây)")]
    [Min(0f)]
    [SerializeField] private float skill1CastTime = 0.4f;

    [Tooltip("Độ trễ từ lúc bắt đầu animation đến lúc đòn đánh / đạn kích hoạt (giây)")]
    [SerializeField] private float windupDelay = 0.15f;

    [Tooltip("Thời gian cooldown sau mỗi đòn Skill 1 (giây).")]
    [SerializeField] private float attackCooldown = 0.5f;

    [Header("Skill 1 - Melee Hitbox")]
    [Tooltip("Kích thước hitbox cận chiến xoay theo hướng chém: X = vươn tới trước, Y = bề ngang")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(1.3f, 1.0f);

    [Tooltip("Khoảng cách từ Player center đến tâm hitbox theo hướng nhắm")]
    [SerializeField] private float hitboxOffset = 0.7f;

    [Header("Skill 1 - Ranged / Projectile (Wand)")]
    [SerializeField] private Projectile projectilePrefab = null;
    [SerializeField] private float projectileSpeed = 8f;
    [SerializeField] private float projectileRange = 6f;
    [SerializeField] private float projectileSpawnOffset = 0.5f;

    [Header("Target & Damage Scaling (Skill 1)")]
    [Tooltip("LayerMask các đối tượng có thể bị hit (vd: Enemy)")]
    [SerializeField] private LayerMask hitLayers = new LayerMask();
    [Tooltip("Sát thương fallback nếu nhân vật không gắn PlayerStats")]
    [SerializeField] private float baseDamage = 10f;
    [Tooltip("Hệ số AD cho Skill 1 (vd: Slash = 1.0, Fire ball = 0.1)")]
    [SerializeField] private float skill1AdRatio = 1f;
    [Tooltip("Hệ số AP cho Skill 1 (vd: Slash = 0, Fire ball = 0.95)")]
    [SerializeField] private float skill1ApRatio = 0f;

    [Header("Skill 2 - General")]
    [Tooltip("Bật nếu nhân vật sở hữu Kỹ năng số 2")]
    [SerializeField] private bool hasSkill2 = false;

    [Tooltip("Chế độ Kỹ năng số 2: DoubleMeleeAoE (K9 chém đôi) hoặc CastProjectile (Wand đứng vận chiêu bắn đạn)")]
    [SerializeField] private Skill2Mode skill2Mode = Skill2Mode.DoubleMeleeAoE;

    [Tooltip("MP tiêu hao khi dùng Kỹ năng số 2")]
    [Min(0f)]
    [SerializeField] private float skill2MpCost = 20f;

    [Tooltip("Thời gian hồi chiêu của Kỹ năng số 2 (giây)")]
    [SerializeField] private float skill2Cooldown = 4f;

    [Header("Skill 2 - Double AoE Strike (K9 Back Slash)")]
    [Tooltip("Tên Trigger trên Body/Head Animator cho chiêu chém đôi")]
    [SerializeField] private string skill2TriggerName = "Strike";

    [Tooltip("Thời gian cast / khóa di chuyển của Kỹ năng số 2 cận chiến (giây)")]
    [SerializeField] private float skill2ActionDuration = 1.0f;

    [Tooltip("Độ trễ từ lúc bắt đầu tung chiêu đến nhát chém phạm vi thứ 1 (giây)")]
    [SerializeField] private float skill2FirstHitDelay = 0.25f;

    [Tooltip("Khoảng thời gian từ nhát chém thứ 1 đến nhát chém phạm vi thứ 2 (giây)")]
    [SerializeField] private float skill2SecondHitDelay = 0.45f;

    [Tooltip("Kích thước vùng sát thương phạm vi xoay theo hướng chém: X = vươn tới trước, Y = bề ngang")]
    [SerializeField] private Vector2 skill2AoESize = new Vector2(2.0f, 1.5f);

    [Tooltip("Khoảng cách từ tâm nhân vật đến tâm vùng AoE phía trước")]
    [SerializeField] private float skill2AoEOffset = 1.0f;

    [Tooltip("Sát thương fallback nếu không gắn PlayerStats")]
    [SerializeField] private float skill2DamagePerHit = 12f;
    [Tooltip("Hệ số AD cho đòn 1 của Back Slash (vd: 0.9)")]
    [SerializeField] private float skill2Hit1AdRatio = 0.9f;
    [Tooltip("Hệ số AD cho đòn 2 của Back Slash (vd: 1.3)")]
    [SerializeField] private float skill2Hit2AdRatio = 1.3f;
    [Tooltip("Hệ số AP cho đòn 1 & 2 của Skill 2 cận chiến")]
    [SerializeField] private float skill2HitApRatio = 0f;

    [Header("Common Cast State (Enter -> Idle -> Release)")]
    [Tooltip("Trigger bắt đầu vận chiêu (vào CastEnter, hết Enter tự chuyển qua CastIdle)")]
    [SerializeField] private string castStartTriggerName = "CastStart";

    [Tooltip("Trigger xả chiêu khi gần hết cast time (chuyển từ CastIdle sang CastRelease)")]
    [SerializeField] private string castReleaseTriggerName = "CastRelease";

    [Tooltip("Thời lượng clip CastRelease (4 frame @ 12 FPS = 0.3333s) để canh thời điểm thoát CastIdle vừa khít castTime")]
    [SerializeField] private float castReleaseClipDuration = 0.33333334f;

    [Tooltip("Tỉ lệ thời điểm phóng đạn trong giai đoạn CastRelease (0.5 = giữa clip Release khi tia sáng bùng ra ở đầu trượng)")]
    [Range(0f, 1f)]
    [SerializeField] private float castReleaseFirePointNormalized = 0.5f;

    [Header("Skill 2 - Cast Projectile (Wand FireArrow)")]
    [Tooltip("Tổng thời gian đứng vận chiêu (Enter + Idle + Release), tối thiểu 1 giây")]
    [Min(1f)]
    [SerializeField] private float skill2CastTime = 1.5f;

    [SerializeField] private Projectile skill2ProjectilePrefab = null;
    [SerializeField] private float skill2ProjectileMaxSpeed = 18f;
    [SerializeField] private float skill2ProjectileRange = 8f;
    [SerializeField] private float skill2ProjectileSpawnOffset = 0.55f;
    [Tooltip("Sát thương fallback nếu không gắn PlayerStats")]
    [SerializeField] private float skill2ProjectileDamage = 18f;
    [Tooltip("Hệ số AD cho Skill 2 bắn đạn")]
    [SerializeField] private float skill2ProjectileAdRatio = 0f;
    [Tooltip("Hệ số AP cho Skill 2 bắn đạn (vd: Fire arrow = 1.2)")]
    [SerializeField] private float skill2ProjectileApRatio = 1.2f;

    // ── Animator hashes ─────────────────────────────────────────
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int MoveXHash  = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash  = Animator.StringToHash("MoveY");

    // ── Private state ────────────────────────────────────────────
    [Header("UI Skill Icons (Riêng cho từng nhân vật)")]
    [Tooltip("Danh sách 4 icon kỹ năng (ô 1..4) của nhân vật này. Ô nào để trống trên UI sẽ trống.")]
    [SerializeField] private Sprite[] skillIcons = new Sprite[MaxSkillSlots];

    [Tooltip("Icon Dash riêng (nếu để trống sẽ dùng icon Dash chung trên SkillBarUI).")]
    [SerializeField] private Sprite dashIcon = null;

    [Header("UI Skill Bar (Tự động kết nối)")]
    [SerializeField] private SkillBarUI skillBar = null;

    private AimController _aim;
    private PlayerController _playerController;
    private PlayerStats _stats;
    private readonly float[] _slotCooldownTimers = new float[MaxSkillSlots];
    private readonly float[] _slotTotalCooldowns = new float[] { 0.5f, 4f, 1f, 1f };
    private readonly HashSet<IDamageable> _hitTargetsBuffer = new HashSet<IDamageable>();
    private bool _isAttacking;

    /// <summary>True khi nhân vật đang trong thời gian cast (vung đòn hoặc đứng vận chiêu).</summary>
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

    /// <summary>Tiến độ hồi chiêu của ô kỹ năng chỉ định (0 = vừa dùng, 1 = đã hồi xong).</summary>
    public float GetSlotCooldownNormalized(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slotCooldownTimers.Length)
            return 1f;

        if (_slotCooldownTimers[slotIndex] <= 0f)
            return 1f;

        return 1f - Mathf.Clamp01(_slotCooldownTimers[slotIndex] / Mathf.Max(0.001f, _slotTotalCooldowns[slotIndex]));
    }

    /// <summary>Tiến độ hồi chiêu của Skill 1 (tương thích ngược).</summary>
    public float CooldownNormalized => GetSlotCooldownNormalized(0);

    public void SetSkillBar(SkillBarUI bar)
    {
        skillBar = bar;
    }

    /// <summary>
    /// Hủy ngay đòn đánh hoặc trạng thái vận chiêu đang dở (dùng khi chuyển map).
    /// </summary>
    public void CancelActiveAction()
    {
        StopAllCoroutines();
        _isAttacking = false;
    }

    // ── Unity Lifecycle ──────────────────────────────────────────
    private void Awake()
    {
        _aim = GetComponent<AimController>();
        _playerController = GetComponent<PlayerController>();
        _stats = GetComponent<PlayerStats>();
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

        _isAttacking = false;
    }

    private void Update()
    {
        // Đếm ngược thời gian hồi chiêu độc lập cho cả 4 ô kỹ năng
        for (int i = 0; i < _slotCooldownTimers.Length; i++)
        {
            if (_slotCooldownTimers[i] > 0f)
            {
                _slotCooldownTimers[i] -= Time.deltaTime;
            }
        }

        // Nhận input (bỏ qua nếu đang chiếu Cutscene, click lên UI hoặc đang chọn ô skill trống)
        if (_playerController != null && _playerController.IsInputLocked)
            return;

        if (attackAction != null && attackAction.action.WasPressedThisFrame())
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (skillBar != null && !skillBar.CanActivateSelectedSkill())
                return;

            int selectedSlot = skillBar != null ? skillBar.SelectedSlotIndex : 0;
            TryUseSkill(selectedSlot);
        }
    }

    // ── Public (dễ gọi từ Online Rpc sau này) ───────────────────

    /// <summary>
    /// Kích hoạt kỹ năng tương ứng với ô đang chọn (0..3).
    /// </summary>
    public bool TryUseSkill(int slotIndex)
    {
        switch (slotIndex)
        {
            case 0:
                return TryAttack();
            case 1:
                return TrySkill2();
            default:
                return false;
        }
    }

    /// <summary>
    /// Thử thực hiện đòn tấn công cơ bản (Ô kỹ năng số 1 - index 0).
    /// Trả về true nếu thành công, false nếu đang hồi chiêu, đang cast/lướt hoặc không đủ MP.
    /// </summary>
    public bool TryAttack()
    {
        if (_isAttacking || _slotCooldownTimers[0] > 0f)
            return false;

        if (_playerController != null && _playerController.IsDashing)
            return false;

        if (_stats != null && !_stats.TryConsumeMp(skill1MpCost))
            return false;

        StartCoroutine(AttackRoutine(_aim.AimDirection));
        return true;
    }

    /// <summary>
    /// Thử thực hiện Kỹ năng số 2 (Ô kỹ năng số 2 - index 1: K9 Back Slash hoặc Wand FireArrow Cast).
    /// </summary>
    public bool TrySkill2()
    {
        if (!hasSkill2 || _isAttacking || _slotCooldownTimers[1] > 0f)
            return false;

        if (_playerController != null && _playerController.IsDashing)
            return false;

        if (_stats != null && !_stats.TryConsumeMp(skill2MpCost))
            return false;

        if (skill2Mode == Skill2Mode.CastProjectile)
        {
            StartCoroutine(Skill2CastProjectileRoutine(_aim.AimDirection));
        }
        else
        {
            StartCoroutine(Skill2StrikeRoutine(_aim.AimDirection));
        }
        return true;
    }

    // ── Internal ─────────────────────────────────────────────────

    private IEnumerator AttackRoutine(Vector2 aimDir)
    {
        _isAttacking = true;
        _slotTotalCooldowns[0] = Mathf.Max(0.01f, attackCooldown);
        _slotCooldownTimers[0] = _slotTotalCooldowns[0];

        Vector2 snapped = SnapToCardinal(aimDir);
        if (_playerController != null)
        {
            _playerController.SetFacingDirection(snapped);
        }
        SetAnimatorDirection(snapped);

        if (bodyAnimator != null) bodyAnimator.SetTrigger(AttackHash);
        if (headAnimator != null) headAnimator.SetTrigger(AttackHash);

        float totalCast = Mathf.Max(0f, skill1CastTime);
        float hitDelay = totalCast > 0f ? Mathf.Clamp(windupDelay, 0f, totalCast) : Mathf.Max(0f, windupDelay);
        if (hitDelay > 0f)
        {
            yield return new WaitForSeconds(hitDelay);
        }

        Vector2 dir = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : snapped;
        float rawDamage = ComputeRawDamage(skill1AdRatio, skill1ApRatio, baseDamage);

        if (attackMode == AttackMode.RangedProjectile)
        {
            SpawnCustomProjectile(projectilePrefab, dir, projectileSpawnOffset, rawDamage, projectileSpeed, projectileRange);
        }
        else
        {
            PerformMeleeHitbox(dir, hitboxOffset, hitboxSize, rawDamage, 0.07f, 0.08f);
        }

        float remainingCast = Mathf.Max(0f, totalCast - hitDelay);
        if (remainingCast > 0f)
        {
            yield return new WaitForSeconds(remainingCast);
        }
        _isAttacking = false;
    }

    private IEnumerator Skill2StrikeRoutine(Vector2 aimDir)
    {
        _isAttacking = true;
        _slotTotalCooldowns[1] = Mathf.Max(0.01f, skill2Cooldown);
        _slotCooldownTimers[1] = _slotTotalCooldowns[1];

        Vector2 snapped = SnapToCardinal(aimDir);
        if (_playerController != null)
        {
            _playerController.SetFacingDirection(snapped);
        }
        SetAnimatorDirection(snapped);

        if (!string.IsNullOrEmpty(skill2TriggerName))
        {
            int strikeHash = Animator.StringToHash(skill2TriggerName);
            if (bodyAnimator != null) bodyAnimator.SetTrigger(strikeHash);
            if (headAnimator != null) headAnimator.SetTrigger(strikeHash);
        }

        Vector2 dir = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : snapped;

        // Nhát chém phạm vi thứ 1 (Đòn 1)
        float firstDelay = Mathf.Max(0f, skill2FirstHitDelay);
        if (firstDelay > 0f)
        {
            yield return new WaitForSeconds(firstDelay);
        }
        float hit1RawDamage = ComputeRawDamage(skill2Hit1AdRatio, skill2HitApRatio, skill2DamagePerHit);
        PerformMeleeHitbox(dir, skill2AoEOffset, skill2AoESize, hit1RawDamage, 0.08f, 0.09f);

        // Nhát chém phạm vi thứ 2 (Đòn 2)
        float secondDelay = Mathf.Max(0f, skill2SecondHitDelay);
        if (secondDelay > 0f)
        {
            yield return new WaitForSeconds(secondDelay);
        }
        float hit2RawDamage = ComputeRawDamage(skill2Hit2AdRatio, skill2HitApRatio, skill2DamagePerHit);
        PerformMeleeHitbox(dir, skill2AoEOffset, skill2AoESize, hit2RawDamage, 0.09f, 0.10f);

        // Giải phóng khóa di chuyển ngay khi hết thời gian cast (1.0s), không khóa suốt 4s hồi chiêu
        float remainingAction = Mathf.Max(0f, skill2ActionDuration - firstDelay - secondDelay);
        if (remainingAction > 0f)
        {
            yield return new WaitForSeconds(remainingAction);
        }
        _isAttacking = false;
    }

    /// <summary>
    /// Chu trình đứng vận chiêu 3 giai đoạn dùng chung (Enter -> Idle -> Release):
    /// - Đường bay và hướng vận chiêu được khóa cứng ngay tại thời điểm kích hoạt kỹ năng.
    /// - Tổng thời gian 3 trạng thái kéo dài đúng bằng totalCastTime (tối thiểu 1 giây).
    /// - Bắt đầu: kích hoạt CastStart -> chạy hết các frame của Enter rồi tự sang Idle lặp.
    /// - Khi thời gian còn lại bằng đúng thời lượng clip Release: kích hoạt CastRelease và phóng đạn theo đường bay đã khóa.
    /// </summary>
    private IEnumerator Skill2CastProjectileRoutine(Vector2 initialAimDir)
    {
        _isAttacking = true;
        float totalCastTime = Mathf.Max(MinCastTimeSeconds, skill2CastTime);
        _slotTotalCooldowns[1] = Mathf.Max(totalCastTime, skill2Cooldown);
        _slotCooldownTimers[1] = _slotTotalCooldowns[1];

        // Khóa cứng đường bay và hướng quay mặt ngay tại thời điểm bấm kích hoạt
        Vector2 lockedFacing = SnapToCardinal(initialAimDir);
        Vector2 lockedTrajectory = initialAimDir.sqrMagnitude > 0.0001f
            ? initialAimDir.normalized
            : lockedFacing;

        if (_playerController != null)
        {
            _playerController.SetFacingDirection(lockedFacing);
        }
        SetAnimatorDirection(lockedFacing);

        if (!string.IsNullOrEmpty(castReleaseTriggerName))
        {
            int resetReleaseHash = Animator.StringToHash(castReleaseTriggerName);
            if (bodyAnimator != null) bodyAnimator.ResetTrigger(resetReleaseHash);
            if (headAnimator != null) headAnimator.ResetTrigger(resetReleaseHash);
        }

        if (!string.IsNullOrEmpty(castStartTriggerName))
        {
            int castStartHash = Animator.StringToHash(castStartTriggerName);
            if (bodyAnimator != null) bodyAnimator.SetTrigger(castStartHash);
            if (headAnimator != null) headAnimator.SetTrigger(castStartHash);
        }

        float releaseDuration = Mathf.Clamp(castReleaseClipDuration, 0.05f, totalCastTime);
        float channelBeforeRelease = Mathf.Max(0f, totalCastTime - releaseDuration);

        // Giữ nguyên hướng đã khóa trong suốt giai đoạn Enter -> Idle
        if (channelBeforeRelease > 0f)
        {
            yield return new WaitForSeconds(channelBeforeRelease);
        }

        // Chuyển sang giai đoạn Release vừa khít phần cuối của castTime
        if (!string.IsNullOrEmpty(castReleaseTriggerName))
        {
            int castReleaseHash = Animator.StringToHash(castReleaseTriggerName);
            if (bodyAnimator != null) bodyAnimator.SetTrigger(castReleaseHash);
            if (headAnimator != null) headAnimator.SetTrigger(castReleaseHash);
        }

        float fireDelayInRelease = releaseDuration * Mathf.Clamp01(castReleaseFirePointNormalized);
        if (fireDelayInRelease > 0f)
        {
            yield return new WaitForSeconds(fireDelayInRelease);
        }

        float rawDamage = ComputeRawDamage(skill2ProjectileAdRatio, skill2ProjectileApRatio, skill2ProjectileDamage);
        SpawnCustomProjectile(
            skill2ProjectilePrefab,
            lockedTrajectory,
            skill2ProjectileSpawnOffset,
            rawDamage,
            skill2ProjectileMaxSpeed,
            skill2ProjectileRange);

        float remainingRelease = Mathf.Max(0f, releaseDuration - fireDelayInRelease);
        if (remainingRelease > 0f)
        {
            yield return new WaitForSeconds(remainingRelease);
        }

        _isAttacking = false;
    }

    private float ComputeRawDamage(float adRatio, float apRatio, float fallbackDamage)
    {
        if (_stats != null)
        {
            return _stats.ComputeRawDamage(adRatio, apRatio);
        }
        return fallbackDamage;
    }

    private void PerformMeleeHitbox(
        Vector2 dir,
        float offset,
        Vector2 boxSize,
        float rawDamage,
        float shakeDuration,
        float shakeMagnitude)
    {
        Vector2 origin = (Vector2)transform.position + dir * offset;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Collider2D[] hits = Physics2D.OverlapBoxAll(origin, boxSize, angle, hitLayers);

        _hitTargetsBuffer.Clear();
        bool hitAny = false;
        foreach (Collider2D col in hits)
        {
            IDamageable target = col.GetComponent<IDamageable>();
            if (target == null)
            {
                target = col.GetComponentInParent<IDamageable>();
            }

            if (target != null && _hitTargetsBuffer.Add(target))
            {
                float finalDamage = _stats != null
                    ? _stats.RollCritDamage(rawDamage, out _)
                    : rawDamage;
                target.TakeDamage(finalDamage, dir);
                hitAny = true;
            }
        }

        if (hitAny && CameraController2D.Instance != null)
        {
            CameraController2D.Instance.TriggerShake(shakeDuration, shakeMagnitude);
        }
    }

    private void SpawnCustomProjectile(
        Projectile prefab,
        Vector2 dir,
        float spawnOffset,
        float rawDamage,
        float moveSpeed,
        float range)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[PlayerCombat] Chưa gán Projectile Prefab cho kỹ năng bắn đạn.");
            return;
        }

        Vector2 spawnPos = (Vector2)transform.position + dir * spawnOffset;
        Projectile proj = Instantiate(prefab, spawnPos, Quaternion.identity);
        float critRate = _stats != null ? _stats.CritRateNormalized : 0f;
        float critMult = _stats != null ? _stats.CritDamageMultiplier : 1f;
        proj.Initialize(dir, rawDamage, critRate, critMult, moveSpeed, range, hitLayers);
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
        Vector2 aimDir = _aim != null ? _aim.AimDirection : Vector2.down;
        if (aimDir.sqrMagnitude < 0.0001f) aimDir = Vector2.down;
        float aimAngle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;

        if (attackMode == AttackMode.RangedProjectile)
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.8f);
            Vector3 start = transform.position + (Vector3)(aimDir * projectileSpawnOffset);
            Vector3 end = start + (Vector3)(aimDir * projectileRange);
            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(end, 0.15f);
        }
        else
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Vector2 origin = (Vector2)transform.position + aimDir * hitboxOffset;
            DrawRotatedWireBox(origin, hitboxSize, aimAngle);
        }

        if (hasSkill2)
        {
            if (skill2Mode == Skill2Mode.CastProjectile)
            {
                Gizmos.color = new Color(1f, 0.25f, 0.15f, 0.85f);
                Vector3 start = transform.position + (Vector3)(aimDir * skill2ProjectileSpawnOffset);
                Vector3 slowMark = start + (Vector3)(aimDir * Mathf.Min(1f, skill2ProjectileRange));
                Vector3 end = start + (Vector3)(aimDir * skill2ProjectileRange);
                Gizmos.DrawLine(start, end);
                Gizmos.DrawWireSphere(slowMark, 0.09f);
                Gizmos.DrawWireSphere(end, 0.18f);
            }
            else
            {
                Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.65f);
                Vector2 aoeOrigin = (Vector2)transform.position + aimDir * skill2AoEOffset;
                DrawRotatedWireBox(aoeOrigin, skill2AoESize, aimAngle);
            }
        }
    }

    private static void DrawRotatedWireBox(Vector2 center, Vector2 size, float angleDegrees)
    {
        Matrix4x4 prev = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, angleDegrees), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, size);
        Gizmos.matrix = prev;
    }
}
