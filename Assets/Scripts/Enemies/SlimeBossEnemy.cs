using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// AI & Combat cho Boss Slime (kích thước 3x3 đơn vị):
/// - Đi tuần trong phạm vi 8x8 đơn vị quanh điểm spawn bằng animation "idle" 4 hướng với tốc độ chậm.
/// - Phát hiện người chơi trong bán kính 10 đơn vị (hoặc khi bị đánh) -> Thù địch, truy đuổi vô hạn đến khi người chơi chết hoặc rời map.
/// - Sau mỗi lần cast bất kỳ chiêu nào, Boss bị khóa cast chiêu tiếp theo trong 2-4s (vẫn di chuyển truy đuổi chậm).
/// - Kỹ năng (ưu tiên: Roar -> Quả cầu Puddle -> Cận chiến 2x2 -> Acid Beam):
///   + Cận chiến ("attack_A"): phạm vi 2x2 ô phía trước, hồi chiêu 3s.
///   + Tầm xa 1 ("attack_A" + projectile -> puddle): tầm 9 đơn vị, hồi chiêu 8s; va chạm tạo Puddle 5s gây DoT + làm chậm.
///   + Tầm xa 2 ("attack_B" -> acid_beam): tầm <= 6 đơn vị, bám hướng người chơi trong lúc gồng attack_B rồi khóa bắn beam 1.2s (tối đa 3 hit), hồi chiêu 12s.
///   + Triệu hồi ("roar"): khi HP <= 70%, hồi chiêu 30s, tầm không giới hạn; gọi 3-5 Slime_Hydro (ID riêng, đuổi vô hạn, chết cùng Boss) trong 3x3 quanh người chơi.
/// - Chết ("die"): chạy anim die rồi ẩn & tắt va chạm (kèm hàm public TriggerRevive() gọi "revive" để gắn điều kiện hồi sinh/xuất hiện sau).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(NavMeshAgent))]
public class SlimeBossEnemy : MonoBehaviour, IDamageable
{
    public enum BossState
    {
        Patrol = 0,
        Hostile = 1,
        Dead = 2,
        Reviving = 3
    }

    [Header("Stats & Territory")]
    [SerializeField] private float maxHp = 4500f;
    [SerializeField] private float baseArmor = 0f;
    [Tooltip("Phạm vi đi tuần hình vuông 8x8 quanh điểm spawn (nửa cạnh = 4 đơn vị)")]
    [SerializeField] private float patrolHalfSize = 4f;
    [Tooltip("Bán kính phát hiện người chơi để vào trạng thái Thù địch (10 đơn vị)")]
    [SerializeField] private float aggroRadius = 10f;

    [Header("Movement (Di chuyển chậm & dùng animation idle 4 mặt)")]
    [SerializeField] private float patrolMoveSpeed = 0.7f;
    [SerializeField] private float chaseMoveSpeed = 1.4f;
    [SerializeField] private float chaseStopDistance = 1.4f;
    [SerializeField] private Vector2 patrolWaitTimeRange = new Vector2(1.5f, 3.0f);

    [Header("Global Cast Lockout (2-2.5s sau mỗi chiêu)")]
    [SerializeField] private Vector2 globalCastLockoutRange = new Vector2(2.0f, 2.5f);

    [Header("Melee Attack (2x2 ô, attack_A, CD 2s)")]
    [SerializeField] private float meleeTriggerRadius = 2.25f;
    [SerializeField] private float meleeCooldown = 2.0f;
    [SerializeField] private float meleeDamage = 40f;
    [SerializeField] private Vector2 meleeBoxSize = new Vector2(2.0f, 2.0f);
    [SerializeField] private float meleeBoxOffset = 1.35f;
    [SerializeField] private float attackAWindupDelay = 0.30f;
    [SerializeField] private float attackATotalDuration = 0.60f;

    [Header("Ranged 1: Slime Orb -> Puddle (tầm 9, attack_A, CD 6s)")]
    [SerializeField] private float projectileRange = 9.0f;
    [SerializeField] private float projectileCooldown = 6.0f;
    [SerializeField] private float projectileDamage = 30f;
    [SerializeField] private float projectileSpawnOffset = 0.75f;
    [Tooltip("Tỉ lệ máu kích hoạt bắn thêm cầu nhầy (dưới 50% HP)")]
    [SerializeField, Range(0.1f, 0.99f)] private float extraProjectileHpRatio = 0.5f;
    [SerializeField] private int extraProjectileCountBelowHalfHp = 2;
    [Tooltip("Nửa cạnh vùng 3x3 quanh người chơi cho các quả cầu bắn thêm (1.5 = 3x3 ô)")]
    [SerializeField] private float extraProjectileSpreadHalfSize = 1.5f;
    [SerializeField] private SlimeBossProjectile projectilePrefab = null;
    [SerializeField] private SlimeBossPuddle puddlePrefab = null;

    [Header("Ranged 2: Acid Beam (trigger <= 8, tầm bắn 10, attack_B -> acid_beam, CD 10s)")]
    [SerializeField] private float beamTriggerRadius = 8.0f;
    [SerializeField] private float beamLength = 10.0f;
    [SerializeField] private float beamCooldown = 10.0f;
    [SerializeField] private float attackBWindupDuration = 0.60f;
    [SerializeField] private float beamRecoveryDuration = 0.25f;
    [SerializeField] private float beamActiveDuration = 1.45f;
    [SerializeField] private float beamDamagePerHit = 20f;
    [SerializeField] private float beamHitInterval = 0.35f;
    [SerializeField] private int beamMaxHits = 4;
    [SerializeField] private float beamMuzzleOffset = 0.85f;
    [SerializeField] private SlimeBossAcidBeam acidBeamPrefab = null;

    [Header("Summon Skill: Roar (mất >= 30% HP, CD 25s, gọi 3-5 Slime_Hydro)")]
    [SerializeField, Range(0.1f, 0.99f)] private float roarHpThresholdRatio = 0.70f;
    [SerializeField] private float roarCooldown = 25.0f;
    [SerializeField] private float roarAnimDuration = 0.80f;
    [SerializeField] private Vector2Int summonCountRange = new Vector2Int(3, 5);
    [SerializeField] private float summonBoxHalfSize = 1.5f; // vùng 3x3 quanh người chơi
    [SerializeField] private int maxActiveMinions = 12;
    [SerializeField] private float minionMaxHp = 600f;
    [SerializeField] private float minionMeleeDamage = 20f;
    [SerializeField] private float minionRangedDamage = 25f;
    [SerializeField] private float minionDeathHealBossAmount = 75f;
    [SerializeField, Range(0.01f, 0.5f)] private float doubleHealHpThresholdRatio = 0.10f;
    [SerializeField] private SlimeEnemy hydroMinionPrefab = null;

    [Header("Low HP Enrage Buff (<= 30% HP: +30 giáp & +100% sát thương cho Boss + Slime con)")]
    [SerializeField, Range(0.05f, 0.99f)] private float lowHpBuffThresholdRatio = 0.30f;
    [SerializeField] private float lowHpBonusArmor = 30f;
    [SerializeField] private float lowHpBonusDamageRatio = 1.0f;
    [SerializeField] private Color enragedTintColor = new Color(1f, 0.74f, 0.78f, 1f);

    [Header("Death & Revive")]
    [SerializeField] private float dieAnimDuration = 1.6f;
    [SerializeField] private float reviveAnimDuration = 1.2f;

    [Header("EXP Reward")]
    [Min(0f)]
    [SerializeField] private float expReward = 5000f;

    [Header("References & Hit Flash")]
    [SerializeField] private LayerMask playerTargetLayers = new LayerMask();
    [SerializeField] private Animator animator = null;
    [SerializeField] private SpriteRenderer spriteRenderer = null;
    [SerializeField] private WaterWader waterWader = null;
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.45f, 0.45f, 1f);
    [SerializeField] private float hitFlashDuration = 0.1f;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int AttackAHash = Animator.StringToHash("AttackA");
    private static readonly int AttackBHash = Animator.StringToHash("AttackB");
    private static readonly int RoarHash = Animator.StringToHash("Roar");
    private static readonly int DieHash = Animator.StringToHash("Die");
    private static readonly int ReviveHash = Animator.StringToHash("Revive");

    private Rigidbody2D _rb;
    private Collider2D _col;
    private NavMeshAgent _agent;
    private Color _baseColor = Color.white;

    private Vector2 _spawnPosition;
    private Vector2 _facingDir = Vector2.down;
    private BossState _state = BossState.Patrol;
    private float _currentHp;

    private Transform _hostileTarget;
    private Collider2D _hostileTargetCollider;

    // Patrol
    private Vector2 _patrolDest;
    private bool _hasPatrolDest;
    private float _patrolWaitTimer;
    private float _patrolMoveTimeout;

    // Cooldowns & Cast Lockout
    private float _globalLockoutTimer;
    private float _meleeCooldownTimer;
    private float _projectileCooldownTimer;
    private float _beamCooldownTimer;
    private float _roarCooldownTimer;
    private bool _isCasting;

    private Coroutine _castRoutine;
    private Coroutine _deathOrReviveRoutine;
    private Coroutine _flashRoutine;

    private static int s_bossInstanceCounter;
    private int _bossUniqueId;

    private SlimeBossAcidBeam _activeBeam;
    private int _summonSequenceCounter;
    private readonly List<SlimeEnemy> _activeMinions = new List<SlimeEnemy>();
    private readonly List<SlimeBossPuddle> _activePuddles = new List<SlimeBossPuddle>();

    public bool IsDead => _state == BossState.Dead;
    public float CurrentHp => _currentHp;
    public float MaxHp => maxHp;
    public bool IsLowHpEnraged => _state == BossState.Hostile && _currentHp > 0f && _currentHp <= maxHp * lowHpBuffThresholdRatio;
    public float CurrentBonusArmor => IsLowHpEnraged ? lowHpBonusArmor : 0f;
    public float CurrentArmor => baseArmor + CurrentBonusArmor;
    public float CurrentDamageMultiplier => IsLowHpEnraged ? (1f + Mathf.Max(0f, lowHpBonusDamageRatio)) : 1f;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _col = GetComponent<Collider2D>();
        _agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (waterWader == null) waterWader = GetComponent<WaterWader>();
        if (spriteRenderer != null) _baseColor = spriteRenderer.color;

        if (_rb != null)
        {
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.gravityScale = 0f;
            _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        if (_agent != null)
        {
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;
            _agent.autoBraking = true;
        }

        _bossUniqueId = ++s_bossInstanceCounter;
        _currentHp = maxHp;
        _patrolWaitTimer = Random.Range(0.5f, 1.5f);
        UpdateAnimatorFacing(_facingDir);
    }

    private void OnEnable()
    {
        PlayerHealth.OnAnyPlayerDied += HandleAnyPlayerDied;
    }

    private void OnDisable()
    {
        PlayerHealth.OnAnyPlayerDied -= HandleAnyPlayerDied;
        if (spriteRenderer != null) spriteRenderer.color = _baseColor;
        _flashRoutine = null;
    }

    private void Start()
    {
        Vector3 pos2D = new Vector3(transform.position.x, transform.position.y, 0f);
        transform.position = pos2D;
        _spawnPosition = pos2D;

        if (_agent != null)
        {
            if (NavMesh.SamplePosition(pos2D, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                Vector3 snapped = new Vector3(hit.position.x, hit.position.y, 0f);
                transform.position = snapped;
                _spawnPosition = snapped;
                _agent.enabled = true;
                _agent.Warp(snapped);
            }
            else
            {
                Debug.LogWarning($"[{name}] Không tìm thấy NavMesh trong bán kính 5 đơn vị quanh {pos2D}. Hãy kiểm tra Bake NavMesh trên vùng nước Map 1.");
            }
        }
    }

    private void Update()
    {
        if (_state == BossState.Dead || _state == BossState.Reviving)
        {
            StopAgent();
            return;
        }

        float dt = Time.deltaTime;
        if (_globalLockoutTimer > 0f) _globalLockoutTimer -= dt;
        if (_meleeCooldownTimer > 0f) _meleeCooldownTimer -= dt;
        if (_projectileCooldownTimer > 0f) _projectileCooldownTimer -= dt;
        if (_beamCooldownTimer > 0f) _beamCooldownTimer -= dt;
        if (_roarCooldownTimer > 0f) _roarCooldownTimer -= dt;

        if (_state == BossState.Patrol)
        {
            UpdatePatrol();
        }
        else if (_state == BossState.Hostile)
        {
            UpdateHostile();
        }
    }

    private void LateUpdate()
    {
        if (!Mathf.Approximately(transform.position.z, 0f))
        {
            transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
        }
    }

    // ── IDamageable ──────────────────────────────────────────────

    public void TakeDamage(float amount, Vector2 hitDirection)
    {
        if (_state == BossState.Dead || _state == BossState.Reviving || amount <= 0f) return;

        float mitigated = CharacterStatsProfile.ApplyArmorMitigation(amount, CurrentArmor);
        _currentHp = Mathf.Max(0f, _currentHp - mitigated);
        TriggerHitFlash();

        if (_currentHp <= 0f)
        {
            PlayerStats.GrantExpToActivePlayer(expReward, _hostileTarget);
            EnterDeadState();
            return;
        }

        if (_state == BossState.Patrol)
        {
            AcquireNearestPlayer();
            if (_hostileTarget != null)
            {
                EnterHostileState();
            }
        }

        RefreshEnrageVisualState();
    }

    // ── AI Patrol & Hostile ──────────────────────────────────────

    private void UpdatePatrol()
    {
        // Phát hiện người chơi trong phạm vi 10 đơn vị -> luôn vào trạng thái Thù địch
        if (TryFindPlayerWithinRadius(aggroRadius, out Transform detectedPlayer))
        {
            SetHostileTarget(detectedPlayer);
            EnterHostileState();
            return;
        }

        if (!_hasPatrolDest)
        {
            StopAgent();
            _patrolWaitTimer -= Time.deltaTime;
            if (_patrolWaitTimer <= 0f)
            {
                _patrolDest = PickRandomPointInPatrolBox();
                _hasPatrolDest = true;
                _patrolMoveTimeout = 6.0f;
                MoveTo(_patrolDest, patrolMoveSpeed, 0.1f);
            }
            return;
        }

        _patrolMoveTimeout -= Time.deltaTime;
        UpdateFacingFromVelocity();

        if (HasReached(_patrolDest, 0.25f) || _patrolMoveTimeout <= 0f)
        {
            _hasPatrolDest = false;
            StopAgent();
            _patrolWaitTimer = Random.Range(patrolWaitTimeRange.x, patrolWaitTimeRange.y);
            return;
        }

        MoveTo(_patrolDest, patrolMoveSpeed, 0.1f);
    }

    private void UpdateHostile()
    {
        // Truy đuổi đến khi người chơi chết hoặc rời map (không còn player hợp lệ trong scene)
        if (!IsHostileTargetValid())
        {
            ResetToPatrolAndRestore();
            return;
        }

        if (_isCasting)
        {
            StopAgent();
            return;
        }

        Vector2 selfCenter = GetSelfCenterPoint();
        Vector2 targetPos = GetTargetAimPoint();
        Vector2 delta = targetPos - selfCenter;
        float dist = delta.magnitude;

        if (delta.sqrMagnitude > 0.0001f)
        {
            UpdateAnimatorFacing(delta.normalized);
        }

        // Chỉ kiểm tra tung chiêu khi hết thời gian nghỉ giữa chiêu (2-4s)
        if (_globalLockoutTimer <= 0f)
        {
            // 1. Roar (HP <= 70%, CD 25s, tầm không giới hạn)
            if (_roarCooldownTimer <= 0f &&
                _currentHp <= maxHp * roarHpThresholdRatio &&
                hydroMinionPrefab != null &&
                CountAliveMinions() < maxActiveMinions)
            {
                _castRoutine = StartCoroutine(PerformRoarRoutine());
                return;
            }

            // 2. Tầm xa 1: Quả cầu Puddle (attack_A -> projectile -> puddle, tầm <= 9, CD 6s)
            if (dist <= projectileRange && _projectileCooldownTimer <= 0f && projectilePrefab != null)
            {
                _castRoutine = StartCoroutine(PerformProjectileRoutine());
                return;
            }

            // 3. Đánh tầm gần 2x2 (attack_A, CD 2s)
            if (dist <= meleeTriggerRadius && _meleeCooldownTimer <= 0f)
            {
                _castRoutine = StartCoroutine(PerformMeleeRoutine());
                return;
            }

            // 4. Tầm xa 2: Acid Beam (attack_B -> acid_beam, tầm <= 8, CD 10s)
            if (dist <= beamTriggerRadius && _beamCooldownTimer <= 0f && acidBeamPrefab != null)
            {
                _castRoutine = StartCoroutine(PerformAcidBeamRoutine());
                return;
            }
        }

        // Trong lúc khóa cast (2-4s) hoặc khi chưa vào tầm chiêu: tiếp tục di chuyển truy đuổi chậm (dùng anim idle)
        if (dist > chaseStopDistance)
        {
            MoveTo(targetPos, chaseMoveSpeed, chaseStopDistance);
        }
        else
        {
            StopAgent();
        }
    }

    // ── Skill Coroutines ─────────────────────────────────────────

    private IEnumerator PerformMeleeRoutine()
    {
        _isCasting = true;
        _meleeCooldownTimer = meleeCooldown;
        StopAgent();

        Vector2 lockedDir = GetCardinalOrRawDirectionToTarget();
        UpdateAnimatorFacing(lockedDir);
        TriggerAnim(AttackAHash);

        float windup = Mathf.Clamp(attackAWindupDelay, 0.05f, attackATotalDuration);
        yield return new WaitForSeconds(windup);

        if (_state == BossState.Hostile)
        {
            Vector2 boxCenter = GetSelfCenterPoint() + lockedDir * meleeBoxOffset;
            float angleDeg = Mathf.Atan2(lockedDir.y, lockedDir.x) * Mathf.Rad2Deg;
            Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, meleeBoxSize, angleDeg, playerTargetLayers);
            for (int i = 0; i < hits.Length; i++)
            {
                IDamageable dmg = hits[i].GetComponent<IDamageable>() ?? hits[i].GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    dmg.TakeDamage(meleeDamage * CurrentDamageMultiplier, lockedDir);
                    break;
                }
            }
        }

        float rem = Mathf.Max(0f, attackATotalDuration - windup);
        if (rem > 0f) yield return new WaitForSeconds(rem);

        FinishCastAndApplyGlobalLockout();
    }

    private IEnumerator PerformProjectileRoutine()
    {
        _isCasting = true;
        _projectileCooldownTimer = projectileCooldown;
        StopAgent();

        Vector2 lockedDir = GetCardinalOrRawDirectionToTarget();
        UpdateAnimatorFacing(lockedDir);
        TriggerAnim(AttackAHash);

        float windup = Mathf.Clamp(attackAWindupDelay, 0.05f, attackATotalDuration);
        yield return new WaitForSeconds(windup);

        if (_state == BossState.Hostile && projectilePrefab != null)
        {
            Vector2 selfCenter = GetSelfCenterPoint();
            Vector2 targetNow = IsHostileTargetValid() ? GetTargetAimPoint() : selfCenter + lockedDir * 4f;
            SpawnBossProjectileToward(selfCenter, targetNow, lockedDir, projectileRange);

            if (_currentHp < maxHp * extraProjectileHpRatio && extraProjectileCountBelowHalfHp > 0)
            {
                for (int i = 0; i < extraProjectileCountBelowHalfHp; i++)
                {
                    Vector2 extraTarget = PickOffsetTargetInBox(targetNow, extraProjectileSpreadHalfSize);
                    float extraRange = Mathf.Max(projectileRange, projectileRange + extraProjectileSpreadHalfSize * 1.45f);
                    SpawnBossProjectileToward(selfCenter, extraTarget, lockedDir, extraRange);
                }
            }
        }

        float rem = Mathf.Max(0f, attackATotalDuration - windup);
        if (rem > 0f) yield return new WaitForSeconds(rem);

        FinishCastAndApplyGlobalLockout();
    }

    private void SpawnBossProjectileToward(Vector2 selfCenter, Vector2 targetPos, Vector2 fallbackDir, float maxLobRange)
    {
        Vector2 delta = targetPos - selfCenter;
        Vector2 shootDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : fallbackDir;
        Vector2 spawnPos = selfCenter + shootDir * projectileSpawnOffset;
        SlimeBossProjectile proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        proj.Launch(this, spawnPos, targetPos, projectileDamage, maxLobRange, playerTargetLayers, puddlePrefab);
    }

    private static Vector2 PickOffsetTargetInBox(Vector2 center, float halfSize)
    {
        float safeHalf = Mathf.Max(0.1f, halfSize);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            Vector2 offset = new Vector2(Random.Range(-safeHalf, safeHalf), Random.Range(-safeHalf, safeHalf));
            if (offset.sqrMagnitude >= 0.25f)
            {
                return center + offset;
            }
        }
        return center + new Vector2(Random.Range(-safeHalf, safeHalf), Random.Range(-safeHalf, safeHalf));
    }

    private IEnumerator PerformAcidBeamRoutine()
    {
        _isCasting = true;
        _beamCooldownTimer = beamCooldown;
        StopAgent();

        TriggerAnim(AttackBHash);

        // Bám hướng người chơi trong suốt lúc gồng attack_B
        float elapsed = 0f;
        Vector2 lockedAimDir = GetCardinalOrRawDirectionToTarget();
        while (elapsed < attackBWindupDuration)
        {
            if (_state != BossState.Hostile) yield break;

            if (IsHostileTargetValid())
            {
                Vector2 delta = GetTargetAimPoint() - GetSelfCenterPoint();
                if (delta.sqrMagnitude > 0.0001f)
                {
                    lockedAimDir = delta.normalized;
                    UpdateAnimatorFacing(lockedAimDir);
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Khóa hướng ngay tại thời điểm kết thúc attack_B và bắn luồng acid_beam
        if (_state == BossState.Hostile && acidBeamPrefab != null)
        {
            if (IsHostileTargetValid())
            {
                Vector2 delta = GetTargetAimPoint() - GetSelfCenterPoint();
                if (delta.sqrMagnitude > 0.0001f)
                {
                    lockedAimDir = delta.normalized;
                    UpdateAnimatorFacing(lockedAimDir);
                }
            }

            Vector2 muzzlePos = GetSelfCenterPoint() + lockedAimDir * beamMuzzleOffset;
            _activeBeam = Instantiate(acidBeamPrefab, muzzlePos, Quaternion.identity);
            _activeBeam.Initialize(
                this,
                muzzlePos,
                lockedAimDir,
                beamActiveDuration,
                beamLength,
                beamDamagePerHit,
                beamHitInterval,
                beamMaxHits,
                playerTargetLayers);
        }

        if (beamRecoveryDuration > 0f)
        {
            yield return new WaitForSeconds(beamRecoveryDuration);
        }

        FinishCastAndApplyGlobalLockout();
    }

    private IEnumerator PerformRoarRoutine()
    {
        _isCasting = true;
        _roarCooldownTimer = roarCooldown;
        StopAgent();

        Vector2 dir = GetCardinalOrRawDirectionToTarget();
        UpdateAnimatorFacing(dir);
        TriggerAnim(RoarHash);

        yield return new WaitForSeconds(Mathf.Max(0.1f, roarAnimDuration));

        if (_state == BossState.Hostile && hydroMinionPrefab != null)
        {
            SpawnHydroMinionsAroundPlayer();
        }

        FinishCastAndApplyGlobalLockout();
    }

    private void FinishCastAndApplyGlobalLockout()
    {
        _isCasting = false;
        _castRoutine = null;
        float minLock = Mathf.Min(globalCastLockoutRange.x, globalCastLockoutRange.y);
        float maxLock = Mathf.Max(globalCastLockoutRange.x, globalCastLockoutRange.y);
        _globalLockoutTimer = Random.Range(minLock, maxLock);
    }

    // ── Minion & Puddle Management ───────────────────────────────

    private void SpawnHydroMinionsAroundPlayer()
    {
        CleanupNullMinions();
        int room = Mathf.Max(0, maxActiveMinions - _activeMinions.Count);
        if (room <= 0) return;

        int minCount = Mathf.Min(summonCountRange.x, summonCountRange.y);
        int maxCount = Mathf.Max(summonCountRange.x, summonCountRange.y);
        int count = Mathf.Min(room, Random.Range(minCount, maxCount + 1));

        Vector2 center = IsHostileTargetValid() ? GetTargetAimPoint() : GetSelfCenterPoint();

        for (int i = 0; i < count; i++)
        {
            Vector2 spawnPos = PickNavMeshPointInBox(center, summonBoxHalfSize);
            SlimeEnemy minion = Instantiate(hydroMinionPrefab, new Vector3(spawnPos.x, spawnPos.y, 0f), Quaternion.identity);
            _summonSequenceCounter++;
            string uniqueId = $"BossMinion_{_bossUniqueId}_{_summonSequenceCounter}";
            minion.name = $"Slime_Hydro_{uniqueId}";
            minion.ConfigureAsBossMinion(
                this,
                uniqueId,
                _hostileTarget,
                minionMaxHp,
                minionMeleeDamage,
                minionRangedDamage,
                minionDeathHealBossAmount);
            _activeMinions.Add(minion);
        }
    }

    public void OnMinionKilled(SlimeEnemy minion, float baseHealAmount)
    {
        _activeMinions.Remove(minion);
        if (_state != BossState.Hostile || _currentHp <= 0f || baseHealAmount <= 0f) return;

        float mult = _currentHp <= maxHp * doubleHealHpThresholdRatio ? 2f : 1f;
        _currentHp = Mathf.Min(maxHp, _currentHp + baseHealAmount * mult);
        RefreshEnrageVisualState();
    }

    public void NotifyMinionRemoved(SlimeEnemy minion)
    {
        _activeMinions.Remove(minion);
    }

    private int CountAliveMinions()
    {
        CleanupNullMinions();
        return _activeMinions.Count;
    }

    private void CleanupNullMinions()
    {
        for (int i = _activeMinions.Count - 1; i >= 0; i--)
        {
            if (_activeMinions[i] == null || _activeMinions[i].CurrentState == SlimeEnemy.AiState.Dead)
            {
                _activeMinions.RemoveAt(i);
            }
        }
    }

    private void KillAllMinionsByBossDeath()
    {
        for (int i = _activeMinions.Count - 1; i >= 0; i--)
        {
            if (_activeMinions[i] != null)
            {
                _activeMinions[i].KillByOwnerDeath();
            }
        }
        _activeMinions.Clear();
    }

    private void DestroyAllMinionsAndPuddlesImmediately()
    {
        for (int i = _activeMinions.Count - 1; i >= 0; i--)
        {
            if (_activeMinions[i] != null)
            {
                Destroy(_activeMinions[i].gameObject);
            }
        }
        _activeMinions.Clear();

        for (int i = _activePuddles.Count - 1; i >= 0; i--)
        {
            if (_activePuddles[i] != null)
            {
                _activePuddles[i].ForceExpire();
            }
        }
        _activePuddles.Clear();
    }

    public void RegisterPuddle(SlimeBossPuddle puddle)
    {
        if (puddle != null && !_activePuddles.Contains(puddle))
        {
            _activePuddles.Add(puddle);
        }
    }

    public void NotifyPuddleRemoved(SlimeBossPuddle puddle)
    {
        _activePuddles.Remove(puddle);
    }

    // ── Death, Revive & Player Reset ─────────────────────────────

    private void HandleAnyPlayerDied(PlayerHealth deadPlayer)
    {
        if (_state != BossState.Hostile) return;
        if (deadPlayer != null && (_hostileTarget == null || deadPlayer.transform == _hostileTarget))
        {
            ResetToPatrolAndRestore();
        }
    }

    private void ResetToPatrolAndRestore()
    {
        CancelActiveCastAndBeam();
        DestroyAllMinionsAndPuddlesImmediately();

        _hostileTarget = null;
        _hostileTargetCollider = null;
        _bossUniqueId = ++s_bossInstanceCounter;
        _currentHp = maxHp;
        _globalLockoutTimer = 0f;
        _meleeCooldownTimer = 0f;
        _projectileCooldownTimer = 0f;
        _beamCooldownTimer = 0f;
        _roarCooldownTimer = 0f;

        _state = BossState.Patrol;
        _hasPatrolDest = false;
        _patrolWaitTimer = Random.Range(0.5f, 1.5f);
        StopAgent();
        UpdateAnimatorFacing(Vector2.down);
        RefreshEnrageVisualState();
    }

    private void EnterDeadState()
    {
        CancelActiveCastAndBeam();
        KillAllMinionsByBossDeath();

        _state = BossState.Dead;
        StopAgent();
        if (_agent != null) _agent.enabled = false;
        if (_col != null) _col.enabled = false;

        if (animator != null)
        {
            animator.ResetTrigger(AttackAHash);
            animator.ResetTrigger(AttackBHash);
            animator.ResetTrigger(RoarHash);
            animator.ResetTrigger(ReviveHash);
            animator.SetTrigger(DieHash);
        }

        if (_deathOrReviveRoutine != null) StopCoroutine(_deathOrReviveRoutine);
        _deathOrReviveRoutine = StartCoroutine(DeathRoutine());
        RefreshEnrageVisualState();
    }

    private IEnumerator DeathRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0.1f, dieAnimDuration));

        if (spriteRenderer != null) spriteRenderer.enabled = false;
        if (waterWader != null) waterWader.enabled = false;
        _deathOrReviveRoutine = null;
    }

    /// <summary>
    /// Hàm công khai để bạn gọi khi triển khai điều kiện hồi sinh/xuất hiện của Boss về sau.
    /// </summary>
    public void TriggerRevive(bool fullHeal = true)
    {
        if (_state == BossState.Reviving) return;
        if (_deathOrReviveRoutine != null) StopCoroutine(_deathOrReviveRoutine);
        _deathOrReviveRoutine = StartCoroutine(ReviveRoutine(fullHeal));
    }

    private IEnumerator ReviveRoutine(bool fullHeal)
    {
        _state = BossState.Reviving;
        CancelActiveCastAndBeam();

        if (fullHeal) _currentHp = maxHp;

        if (spriteRenderer != null)
        {
            spriteRenderer.color = _baseColor;
            spriteRenderer.enabled = true;
        }
        if (waterWader != null) waterWader.enabled = true;

        if (animator != null)
        {
            animator.ResetTrigger(DieHash);
            animator.SetTrigger(ReviveHash);
        }

        yield return new WaitForSeconds(Mathf.Max(0.1f, reviveAnimDuration));

        if (_col != null) _col.enabled = true;
        if (_agent != null)
        {
            _agent.enabled = true;
            _agent.Warp(new Vector3(transform.position.x, transform.position.y, 0f));
        }

        _globalLockoutTimer = 0.5f;
        _meleeCooldownTimer = 0f;
        _projectileCooldownTimer = 0f;
        _beamCooldownTimer = 0f;
        _roarCooldownTimer = 0f;

        if (TryFindPlayerWithinRadius(aggroRadius, out Transform player))
        {
            SetHostileTarget(player);
            EnterHostileState();
        }
        else
        {
            _hostileTarget = null;
            _hostileTargetCollider = null;
            _state = BossState.Patrol;
            _hasPatrolDest = false;
        }

        _deathOrReviveRoutine = null;
    }

    // ── Helpers & NavMesh ────────────────────────────────────────

    private void EnterHostileState()
    {
        _state = BossState.Hostile;
        _hasPatrolDest = false;
    }

    private void CancelActiveCastAndBeam()
    {
        if (_castRoutine != null)
        {
            StopCoroutine(_castRoutine);
            _castRoutine = null;
        }
        _isCasting = false;

        if (_activeBeam != null)
        {
            Destroy(_activeBeam.gameObject);
            _activeBeam = null;
        }
    }

    private void MoveTo(Vector2 destination, float speed, float stoppingDist)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        _agent.isStopped = false;
        _agent.speed = speed;
        _agent.stoppingDistance = stoppingDist;
        _agent.SetDestination(new Vector3(destination.x, destination.y, 0f));
    }

    private void StopAgent()
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        if (!_agent.isStopped)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
        }
        _agent.velocity = Vector3.zero;
    }

    private bool HasReached(Vector2 dest, float tol)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
        {
            return Vector2.Distance(transform.position, dest) <= tol;
        }
        if (_agent.pathPending) return false;
        return _agent.remainingDistance <= Mathf.Max(tol, _agent.stoppingDistance);
    }

    private void UpdateFacingFromVelocity()
    {
        if (_agent != null && _agent.enabled && _agent.velocity.sqrMagnitude > 0.01f)
        {
            UpdateAnimatorFacing(_agent.velocity.normalized);
        }
    }

    private void UpdateAnimatorFacing(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;

        Vector2 cardinal;
        if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
        {
            cardinal = dir.x >= 0f ? Vector2.right : Vector2.left;
        }
        else
        {
            cardinal = dir.y >= 0f ? Vector2.up : Vector2.down;
        }

        _facingDir = cardinal;
        if (animator != null)
        {
            animator.SetFloat(MoveXHash, cardinal.x);
            animator.SetFloat(MoveYHash, cardinal.y);
        }
    }

    private void TriggerAnim(int hash)
    {
        if (animator == null) return;
        animator.ResetTrigger(AttackAHash);
        animator.ResetTrigger(AttackBHash);
        animator.ResetTrigger(RoarHash);
        animator.SetTrigger(hash);
    }

    private bool TryFindPlayerWithinRadius(float radius, out Transform found)
    {
        found = null;
        PlayerController[] players = FindObjectsByType<PlayerController>();
        float bestSq = radius * radius;
        Vector2 self = GetSelfCenterPoint();

        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null || !players[i].gameObject.activeInHierarchy) continue;
            float dSq = ((Vector2)players[i].transform.position - self).sqrMagnitude;
            if (dSq <= bestSq)
            {
                bestSq = dSq;
                found = players[i].transform;
            }
        }
        return found != null;
    }

    private void AcquireNearestPlayer()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>();
        float bestSq = float.MaxValue;
        Transform best = null;
        Vector2 self = GetSelfCenterPoint();

        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null || !players[i].gameObject.activeInHierarchy) continue;
            float dSq = ((Vector2)players[i].transform.position - self).sqrMagnitude;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = players[i].transform;
            }
        }
        SetHostileTarget(best);
    }

    private void SetHostileTarget(Transform target)
    {
        _hostileTarget = target;
        _hostileTargetCollider = target != null ? ResolveTargetCollider(target) : null;
    }

    private bool IsHostileTargetValid()
    {
        if (_hostileTarget == null || !_hostileTarget.gameObject.activeInHierarchy)
        {
            _hostileTarget = null;
            _hostileTargetCollider = null;
            return false;
        }
        return true;
    }

    private static Collider2D ResolveTargetCollider(Transform target)
    {
        PlayerHealth health = target.GetComponent<PlayerHealth>();
        if (health != null && health.Hurtbox != null) return health.Hurtbox;
        return target.GetComponent<Collider2D>();
    }

    private Vector2 GetSelfCenterPoint()
    {
        return _col != null && _col.enabled ? (Vector2)_col.bounds.center : (Vector2)transform.position;
    }

    private Vector2 GetTargetAimPoint()
    {
        if (_hostileTarget == null) return GetSelfCenterPoint();
        if (_hostileTargetCollider == null) _hostileTargetCollider = ResolveTargetCollider(_hostileTarget);
        return _hostileTargetCollider != null ? (Vector2)_hostileTargetCollider.bounds.center : (Vector2)_hostileTarget.position;
    }

    private Vector2 GetCardinalOrRawDirectionToTarget()
    {
        if (!IsHostileTargetValid()) return _facingDir;
        Vector2 delta = GetTargetAimPoint() - GetSelfCenterPoint();
        return delta.sqrMagnitude > 0.0001f ? delta.normalized : _facingDir;
    }

    private Vector2 PickRandomPointInPatrolBox()
    {
        return PickNavMeshPointInBox(_spawnPosition, patrolHalfSize);
    }

    private static Vector2 PickNavMeshPointInBox(Vector2 center, float halfSize)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 candidate = center + new Vector2(
                Random.Range(-halfSize, halfSize),
                Random.Range(-halfSize, halfSize));
            if (NavMesh.SamplePosition(new Vector3(candidate.x, candidate.y, 0f), out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
            {
                return new Vector2(hit.position.x, hit.position.y);
            }
        }
        if (NavMesh.SamplePosition(new Vector3(center.x, center.y, 0f), out NavMeshHit fallback, 3.0f, NavMesh.AllAreas))
        {
            return new Vector2(fallback.position.x, fallback.position.y);
        }
        return center;
    }

    private Color GetRestoredColor()
    {
        return IsLowHpEnraged ? enragedTintColor : _baseColor;
    }

    private void RefreshEnrageVisualState()
    {
        if (spriteRenderer != null && _flashRoutine == null)
        {
            spriteRenderer.color = GetRestoredColor();
        }
    }

    private void TriggerHitFlash()
    {
        if (spriteRenderer == null || !gameObject.activeInHierarchy) return;
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);
        if (spriteRenderer != null) spriteRenderer.color = GetRestoredColor();
        _flashRoutine = null;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = Application.isPlaying ? (Vector3)_spawnPosition : transform.position;

        // Vùng đi tuần 8x8 (xanh lá)
        Gizmos.color = new Color(0.25f, 1f, 0.4f, 0.5f);
        Gizmos.DrawWireCube(center, new Vector3(patrolHalfSize * 2f, patrolHalfSize * 2f, 0f));

        // Tầm phát hiện thù địch 10 đơn vị (vàng)
        Gizmos.color = new Color(1f, 0.8f, 0.15f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, aggroRadius);

        // Tầm cận chiến (đỏ), Acid Beam (xanh lá mạ), Projectile (xanh dương)
        Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, meleeTriggerRadius);

        Gizmos.color = new Color(0.5f, 1f, 0.3f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, beamTriggerRadius);

        Gizmos.color = new Color(0.3f, 0.75f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, projectileRange);
    }
}
