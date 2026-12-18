using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// AI & Combat cho quái Slime 4 chủng nguyên tố (Hydro, Pyro, Cryo, Geo):
/// - Trung lập (NeutralPatrol): di chuyển ngẫu nhiên quanh điểm spawn bán kính <= 3 đơn vị, gọi animation "idle", không chủ động đánh trước.
/// - Thù địch (Hostile): bị người chơi tấn công trước -> truy đuổi áp sát bằng animation "walk":
///   + Đánh gần: mục tiêu trong bán kính <= 1 đơn vị, gây sát thương AoE nhỏ ngay trước mặt, CD = 2s.
///   + Đánh xa: mục tiêu trong bán kính <= 6 đơn vị, bắn đạn nguyên tố quỹ đạo vòng cung hướng lên có bóng mờ, CD = 4s.
///   + Cả 2 đòn đều gọi "attack_left" hoặc "attack_right" theo hướng mục tiêu.
/// - Bán thù địch (SemiHostileReturning -> SemiHostileAlert):
///   + Khi truy đuổi vượt quá 10 đơn vị quanh điểm spawn: ngừng đuổi, quay về vị trí ngẫu nhiên <= 3 đơn vị quanh điểm spawn.
///   + Sau khi về vùng 3 đơn vị, kéo dài trạng thái bán thù địch 5s: nếu kẻ địch vào tầm <= 5 đơn vị quanh Slime thì quay lại Thù địch;
///     nếu hết 5s không có địch thì về Trung lập và hồi đầy máu.
/// - Chết & Hồi sinh (Dead): hết máu -> gọi animation "die", sau đó respawn ngẫu nhiên trong 8-12s tại điểm spawn.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(NavMeshAgent))]
public class SlimeEnemy : MonoBehaviour, IDamageable
{
    public enum SlimeElement
    {
        Hydro = 0,
        Pyro = 1,
        Cryo = 2,
        Geo = 3
    }

    public enum AiState
    {
        NeutralPatrol = 0,
        Hostile = 1,
        SemiHostileReturning = 2,
        SemiHostileAlert = 3,
        Dead = 4
    }

    [Header("Element & Stats")]
    [SerializeField] private SlimeElement element = SlimeElement.Hydro;
    [SerializeField] private float maxHp = 60f;

    [Header("Spawn & Territory Radii")]
    [Tooltip("Bán kính đi tuần ngẫu nhiên quanh điểm spawn (mặc định 3 đơn vị)")]
    [SerializeField] private float patrolRadius = 3f;
    [Tooltip("Khoảng cách tối đa tính từ điểm spawn trước khi rơi vào trạng thái Bán thù địch (mặc định 10 đơn vị)")]
    [SerializeField] private float leashRadius = 10f;
    [Tooltip("Tầm phát hiện tái chiến quanh Slime khi đang ở trạng thái Bán thù địch (mặc định 5 đơn vị)")]
    [SerializeField] private float semiHostileReaggroRadius = 5f;
    [Tooltip("Thời gian duy trì trạng thái Bán thù địch sau khi quay về vùng 3 đơn vị quanh điểm spawn (mặc định 5s)")]
    [SerializeField] private float semiHostileDuration = 5f;

    [Header("Movement Speeds")]
    [SerializeField] private float patrolMoveSpeed = 1.1f;
    [SerializeField] private float chaseMoveSpeed = 2.2f;
    [SerializeField] private float returnMoveSpeed = 2.8f;
    [SerializeField] private Vector2 patrolWaitTimeRange = new Vector2(1.5f, 3.0f);

    /*[Header("Obstacle Avoidance (Tự tìm đường vòng)")]
    [SerializeField] private float avoidanceLookAhead = 1.25f;
    [SerializeField] private float obstacleAvoidWeight = 2.2f;
    [SerializeField] private float steeringMomentum = 0.25f;
    [SerializeField] private float steeringTurnSpeed = 12f;
    [SerializeField] private float stuckCheckDuration = 0.55f;*/

    [Header("Melee Attack (Đánh gần <= 1 đơn vị, CD 2s)")]
    [SerializeField] private float meleeTriggerRadius = 1.0f;
    [SerializeField] private float meleeCooldown = 2.0f;
    [SerializeField] private float meleeDamage = 10f;
    [SerializeField] private float meleeHitboxOffset = 0.55f;
    [SerializeField] private float meleeHitboxRadius = 0.55f;

    [Header("Ranged Lob Attack (Đánh xa <= 6 đơn vị, CD 4s)")]
    [SerializeField] private float rangedTriggerRadius = 6.0f;
    [SerializeField] private float rangedMinDistance = 1.05f;
    [SerializeField] private float rangedCooldown = 4.0f;
    [SerializeField] private float rangedDamage = 8f;
    [SerializeField] private SlimeArcProjectile rangedProjectilePrefab = null;

    [Header("Attack Timing & References")]
    [SerializeField] private float attackWindupDelay = 0.28f;
    [SerializeField] private float attackTotalDuration = 0.67f;
    [SerializeField] private LayerMask playerTargetLayers = new LayerMask();
    [SerializeField] private LayerMask obstacleLayers = new LayerMask();
    [SerializeField] private Animator animator = null;
    [SerializeField] private SpriteRenderer spriteRenderer = null;

    [Header("Death & Respawn (8 - 12s)")]
    [SerializeField] private float dieAnimDuration = 0.7f;
    [SerializeField] private Vector2 respawnDelayRange = new Vector2(8f, 12f);

    [Header("Boss Minion Mode (Quái triệu hồi bởi Boss)")]
    [SerializeField] private bool isBossMinion = false;
    [SerializeField] private string summonId = string.Empty;
    [SerializeField] private int minionExtraProjectileCount = 2;
    [Tooltip("Nửa cạnh vùng 3x3 quanh người chơi cho các quả cầu bắn thêm của Slime con")]
    [SerializeField] private float minionExtraProjectileSpreadHalfSize = 1.5f;
    [SerializeField] private Color bossEnragedTintColor = new Color(1f, 0.72f, 0.78f, 1f);

    [Header("EXP Reward")]
    [SerializeField] private Vector2Int normalExpRewardRange = new Vector2Int(10, 20);
    [SerializeField] private Vector2Int bossMinionExpRewardRange = new Vector2Int(40, 60);

    [Header("Hit Flash")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.45f, 0.45f, 1f);
    [SerializeField] private float hitFlashDuration = 0.1f;

    private static readonly int IsChasingHash   = Animator.StringToHash("IsChasing");
    private static readonly int AttackLeftHash  = Animator.StringToHash("AttackLeft");
    private static readonly int AttackRightHash = Animator.StringToHash("AttackRight");
    private static readonly int DieHash         = Animator.StringToHash("Die");
    private static readonly int RespawnHash     = Animator.StringToHash("Respawn");

    /*private const int SteeringRayCount = 16;
    private static readonly Vector2[] SteeringDirections = BuildSteeringDirections();
    private readonly float[] _dangerBuffer = new float[SteeringRayCount];

    private Vector2 _currentMoveDir = Vector2.down;
    private Vector2 _lastStuckCheckPos;
    private float _stuckTimer;
    private float _escapeSideSign;
    private float _escapeOverrideTimer;

    private static Vector2[] BuildSteeringDirections()
    {
        Vector2[] dirs = new Vector2[SteeringRayCount];
        float stepRad = (Mathf.PI * 2f) / SteeringRayCount;
        for (int i = 0; i < SteeringRayCount; i++)
        {
            float angle = i * stepRad;
            dirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return dirs;
    }*/

    private Rigidbody2D _rb;
    private Collider2D _col;
    private NavMeshAgent _agent;
    private Color _baseColor = Color.white;

    private Vector2 _spawnPosition;
    private AiState _state = AiState.NeutralPatrol;
    private float _currentHp;
    private Transform _hostileTarget;
    private Collider2D _hostileTargetCollider;
    private SlimeBossEnemy _bossOwner;
    private float _minionDeathHealBossAmount = 75f;
    private bool _killedByOwnerDeath;

    // Patrol & Semi-Hostile movement targets
    private Vector2 _moveDestination;
    private bool _hasMoveDestination;
    private float _patrolWaitTimer;
    private float _patrolMoveTimeout;
    private float _semiHostileTimer;

    // Combat timers & state
    private float _meleeCooldownTimer;
    private float _rangedCooldownTimer;
    private bool _isPerformingAttack;
    private Vector2 _desiredVelocity;

    private Coroutine _attackRoutine;
    private Coroutine _deathRespawnRoutine;
    private Coroutine _flashRoutine;

    public AiState CurrentState => _state;
    private float _externalSpeedMultiplier = 1f;

    public void SetSpeedMultiplier(float multiplier)
    {
        _externalSpeedMultiplier = Mathf.Clamp(multiplier, 0.1f, 3f);
    }

    public SlimeElement Element => element;
    public float CurrentHp => _currentHp;
    public bool IsBossMinion => isBossMinion;
    public string SummonId => summonId;

    /// <summary>
    /// Cấu hình Slime này thành quái triệu hồi của Boss Slime:
    /// - Mang ID riêng (tách biệt quái map), luôn ở trạng thái thù địch và truy đuổi không giới hạn phạm vi.
    /// - Không tự hồi sinh khi chết; tự chết theo Boss nếu Boss bị tiêu diệt.
    /// </summary>
    public void ConfigureAsBossMinion(
        SlimeBossEnemy owner,
        string customSummonId,
        Transform initialTarget,
        float customMaxHp = 600f,
        float customMeleeDamage = 20f,
        float customRangedDamage = 25f,
        float deathHealBossAmount = 75f)
    {
        _bossOwner = owner;
        isBossMinion = true;
        summonId = customSummonId ?? string.Empty;
        leashRadius = float.PositiveInfinity;
        _killedByOwnerDeath = false;

        maxHp = Mathf.Max(1f, customMaxHp);
        _currentHp = maxHp;
        meleeDamage = Mathf.Max(0f, customMeleeDamage);
        rangedDamage = Mathf.Max(0f, customRangedDamage);
        _minionDeathHealBossAmount = Mathf.Max(0f, deathHealBossAmount);

        _hostileTarget = initialTarget;
        _hostileTargetCollider = initialTarget != null ? ResolveTargetCollider(initialTarget) : null;
        if (_hostileTarget == null)
        {
            AcquireHostileTarget();
        }

        if (_state != AiState.Dead)
        {
            EnterHostileState();
        }
    }

    public void KillByOwnerDeath()
    {
        if (_state == AiState.Dead) return;
        _killedByOwnerDeath = true;
        EnterDeadState();
    }

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _col = GetComponent<Collider2D>();
        _agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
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

        _spawnPosition = transform.position;
        _currentHp = maxHp;
        _patrolWaitTimer = Random.Range(0.4f, 1.4f);
    }

    private void Start()
    {
        Vector3 pos2D = new Vector3(transform.position.x, transform.position.y, 0f);
        transform.position = pos2D;
        _spawnPosition = pos2D;

        if (_agent != null)
        {
            if (NavMesh.SamplePosition(pos2D, out NavMeshHit hit, 5.0f, NavMesh.AllAreas))
            {
                Vector3 snappedPos = new Vector3(hit.position.x, hit.position.y, 0f);
                transform.position = snappedPos;
                _spawnPosition = snappedPos;
                _agent.enabled = true;
                _agent.Warp(snappedPos);
            }
            else
            {
                Debug.LogWarning($"[{name}] Không tìm thấy lưới NavMesh trong bán kính 5 đơn vị quanh {pos2D}. Hãy kiểm tra lại nút Bake trên NavMeshSurface.");
            }
        }
    }

    private void Update()
    {
        if (_state == AiState.Dead)
        {
            StopAgent();
            return;
        }

        if (isBossMinion && (_bossOwner == null || _bossOwner.IsDead))
        {
            _killedByOwnerDeath = true;
            EnterDeadState();
            return;
        }

        if (isBossMinion && spriteRenderer != null && _flashRoutine == null)
        {
            spriteRenderer.color = GetRestoredColor();
        }

        if (_meleeCooldownTimer > 0f) _meleeCooldownTimer -= Time.deltaTime;
        if (_rangedCooldownTimer > 0f) _rangedCooldownTimer -= Time.deltaTime;

        switch (_state)
        {
            case AiState.NeutralPatrol:
                UpdateNeutralPatrol();
                break;

            case AiState.Hostile:
                UpdateHostile();
                break;

            case AiState.SemiHostileReturning:
                UpdateSemiHostileReturning();
                break;

            case AiState.SemiHostileAlert:
                UpdateSemiHostileAlert();
                break;
        }
    }

    private void LateUpdate()
    {
        if (!Mathf.Approximately(transform.position.z, 0f))
        {
            transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
        }
    }

    // ── Nhận sát thương (IDamageable) ────────────────────────────

    public void TakeDamage(float amount, Vector2 hitDirection)
    {
        if (_state == AiState.Dead || amount <= 0f) return;

        float mitigated = CharacterStatsProfile.ApplyArmorMitigation(amount, GetEffectiveArmor());
        _currentHp = Mathf.Max(0f, _currentHp - mitigated);
        TriggerHitFlash();

        if (_currentHp <= 0f)
        {
            GrantKillExp();
            if (isBossMinion && _bossOwner != null && !_killedByOwnerDeath)
            {
                _bossOwner.OnMinionKilled(this, _minionDeathHealBossAmount);
            }
            EnterDeadState();
            return;
        }

        // Bị người chơi tấn công -> xác lập mục tiêu thù địch
        AcquireHostileTarget();

        if (_state == AiState.NeutralPatrol || _state == AiState.SemiHostileAlert)
        {
            EnterHostileState();
        }
        else if (_state == AiState.SemiHostileReturning && _hostileTarget != null)
        {
            // Nếu đang rút về mà người chơi cũng đang đứng trong vùng hoạt động (< leashRadius - 1) thì quay lại chiến đấu ngay
            float targetDistFromSpawn = Vector2.Distance(_hostileTarget.position, _spawnPosition);
            if (targetDistFromSpawn < leashRadius - 1f)
            {
                EnterHostileState();
            }
        }
    }

    // ── Logic từng trạng thái AI ─────────────────────────────────

    private void UpdateNeutralPatrol()
    {
        SetChasingAnim(false);

        if (!_hasMoveDestination)
        {
            StopAgent();
            _patrolWaitTimer -= Time.deltaTime;
            if (_patrolWaitTimer <= 0f)
            {
                _moveDestination = PickRandomPointNearSpawn(patrolRadius);
                _hasMoveDestination = true;
                _patrolMoveTimeout = 5.0f;
                MoveToDestination(_moveDestination, patrolMoveSpeed, 0.05f);
            }
            return;
        }

        _patrolMoveTimeout -= Time.deltaTime;
        if (HasAgentReachedDestination(0.18f) || _patrolMoveTimeout <= 0f)
        {
            _hasMoveDestination = false;
            StopAgent();
            _patrolWaitTimer = Random.Range(patrolWaitTimeRange.x, patrolWaitTimeRange.y);
            return;
        }

        MoveToDestination(_moveDestination, patrolMoveSpeed, 0.05f);
    }

    private void UpdateHostile()
    {
        if (!IsHostileTargetValid())
        {
            if (isBossMinion)
            {
                StopAgent();
                SetChasingAnim(false);
            }
            else
            {
                EnterSemiHostileReturning();
            }
            return;
        }

        if (!isBossMinion)
        {
            float distFromSpawn = Vector2.Distance(transform.position, _spawnPosition);
            if (distFromSpawn > leashRadius)
            {
                CancelActiveAttack();
                EnterSemiHostileReturning();
                return;
            }
        }

        if (_isPerformingAttack)
        {
            StopAgent();
            return;
        }

        SetChasingAnim(true);

        Vector2 targetPos = GetTargetAimPoint();
        float distToTarget = Vector2.Distance(GetSelfCenterPoint(), targetPos);

        if (distToTarget <= meleeTriggerRadius && _meleeCooldownTimer <= 0f)
        {
            StopAgent();
            _attackRoutine = StartCoroutine(PerformMeleeAttackRoutine());
            return;
        }

        if (distToTarget > rangedMinDistance && distToTarget <= rangedTriggerRadius && _rangedCooldownTimer <= 0f && rangedProjectilePrefab != null)
        {
            StopAgent();
            _attackRoutine = StartCoroutine(PerformRangedAttackRoutine());
            return;
        }

        if (distToTarget > 0.75f)
        {
            MoveToDestination(targetPos, chaseMoveSpeed, 0.7f);
        }
        else
        {
            StopAgent();
        }
    }

    private void UpdateSemiHostileReturning()
    {
        SetChasingAnim(true);

        float distFromSpawn = Vector2.Distance(transform.position, _spawnPosition);
        if (distFromSpawn <= leashRadius - 2.5f && IsHostileTargetWithinReaggroAndLeash())
        {
            EnterHostileState();
            return;
        }

        if (HasAgentReachedDestination(0.22f))
        {
            _state = AiState.SemiHostileAlert;
            _semiHostileTimer = semiHostileDuration;
            StopAgent();
            SetChasingAnim(false);
            return;
        }

        MoveToDestination(_moveDestination, returnMoveSpeed, 0.05f);
    }

    private void UpdateSemiHostileAlert()
    {
        StopAgent();
        SetChasingAnim(false);

        if (IsHostileTargetWithinRadius(semiHostileReaggroRadius))
        {
            EnterHostileState();
            return;
        }

        _semiHostileTimer -= Time.deltaTime;
        if (_semiHostileTimer <= 0f)
        {
            _currentHp = maxHp;
            _hostileTarget = null;
            _state = AiState.NeutralPatrol;
            _hasMoveDestination = false;
            _patrolWaitTimer = Random.Range(0.5f, 1.5f);
        }
    }
    // ── Điều khiển NavMeshAgent ──────────────────────────────────

    private void MoveToDestination(Vector2 destination, float moveSpeed, float stoppingDist)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;

        _agent.isStopped = false;
        _agent.speed = moveSpeed * _externalSpeedMultiplier;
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

    private bool HasAgentReachedDestination(float tolerance)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
        {
            return Vector2.Distance(transform.position, _moveDestination) <= tolerance;
        }

        if (_agent.pathPending) return false;
        return _agent.remainingDistance <= Mathf.Max(tolerance, _agent.stoppingDistance);
    }

    // ── Chuyển trạng thái & Đòn đánh ─────────────────────────────

    private void EnterHostileState()
    {
        _state = AiState.Hostile;
        _hasMoveDestination = false;
        SetChasingAnim(true);
    }

    private void EnterSemiHostileReturning()
    {
        _state = AiState.SemiHostileReturning;
        _moveDestination = PickRandomPointNearSpawn(patrolRadius);
        _hasMoveDestination = true;
        SetChasingAnim(true);
        MoveToDestination(_moveDestination, returnMoveSpeed, 0.05f);
    }

    private IEnumerator PerformMeleeAttackRoutine()
    {
        _isPerformingAttack = true;
        _meleeCooldownTimer = meleeCooldown;
        StopAgent();

        Vector2 lockedDir = GetDirectionToHostileTarget();
        PlayDirectionalAttackAnimation(lockedDir);

        float windup = Mathf.Clamp(attackWindupDelay, 0.02f, attackTotalDuration);
        yield return new WaitForSeconds(windup);

        if (_state == AiState.Hostile)
        {
            Vector2 hitCenter = GetSelfCenterPoint() + lockedDir * meleeHitboxOffset;
            Collider2D[] hits = Physics2D.OverlapCircleAll(hitCenter, meleeHitboxRadius, playerTargetLayers);
            for (int i = 0; i < hits.Length; i++)
            {
                IDamageable dmg = hits[i].GetComponent<IDamageable>();
                if (dmg == null) dmg = hits[i].GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    dmg.TakeDamage(meleeDamage * GetEffectiveDamageMultiplier(), lockedDir);
                    break;
                }
            }
        }

        float recovery = Mathf.Max(0f, attackTotalDuration - windup);
        if (recovery > 0f)
        {
            yield return new WaitForSeconds(recovery);
        }

        _isPerformingAttack = false;
        _attackRoutine = null;
    }

    private IEnumerator PerformRangedAttackRoutine()
    {
        _isPerformingAttack = true;
        _rangedCooldownTimer = rangedCooldown;
        StopAgent();

        Vector2 selfCenter = GetSelfCenterPoint();
        Vector2 lockedTargetPos = IsHostileTargetValid()
            ? GetTargetAimPoint()
            : selfCenter + Vector2.right * 2f;
        Vector2 lockedDir = (lockedTargetPos - selfCenter);
        if (lockedDir.sqrMagnitude < 0.0001f) lockedDir = Vector2.right;
        lockedDir.Normalize();

        PlayDirectionalAttackAnimation(lockedDir);

        float windup = Mathf.Clamp(attackWindupDelay, 0.02f, attackTotalDuration);
        yield return new WaitForSeconds(windup);

        if (_state == AiState.Hostile && rangedProjectilePrefab != null)
        {
            // Chốt vị trí điểm rơi mục tiêu tại thời điểm nhả đạn (giới hạn bán kính 6 đơn vị)
            Vector2 selfNow = GetSelfCenterPoint();
            Vector2 targetPosNow = IsHostileTargetValid() ? GetTargetAimPoint() : lockedTargetPos;
            SpawnRangedProjectileToward(selfNow, targetPosNow, lockedDir, rangedTriggerRadius);

            // Slime con do Boss sinh ra bắn thêm 2 quả cầu ngẫu nhiên trong vùng 3x3 quanh người chơi
            if (isBossMinion && minionExtraProjectileCount > 0)
            {
                float extraRange = rangedTriggerRadius + minionExtraProjectileSpreadHalfSize * 1.45f;
                for (int i = 0; i < minionExtraProjectileCount; i++)
                {
                    Vector2 extraTarget = PickMinionExtraTargetInBox(targetPosNow, minionExtraProjectileSpreadHalfSize);
                    SpawnRangedProjectileToward(selfNow, extraTarget, lockedDir, extraRange);
                }
            }
        }

        float recovery = Mathf.Max(0f, attackTotalDuration - windup);
        if (recovery > 0f)
        {
            yield return new WaitForSeconds(recovery);
        }

        _isPerformingAttack = false;
        _attackRoutine = null;
    }

    private void SpawnRangedProjectileToward(Vector2 selfCenter, Vector2 targetPos, Vector2 fallbackDir, float maxLobRange)
    {
        Vector2 delta = targetPos - selfCenter;
        Vector2 dir = delta.sqrMagnitude > 0.0001f ? delta.normalized : fallbackDir;
        Vector2 spawnPos = selfCenter + dir * 0.25f;
        SlimeArcProjectile proj = Instantiate(rangedProjectilePrefab, spawnPos, Quaternion.identity);
        proj.Launch(spawnPos, targetPos, rangedDamage * GetEffectiveDamageMultiplier(), maxLobRange, playerTargetLayers, GetElementTrailColor());
    }

    private float GetEffectiveArmor()
    {
        return isBossMinion && _bossOwner != null ? _bossOwner.CurrentBonusArmor : 0f;
    }

    private float GetEffectiveDamageMultiplier()
    {
        return isBossMinion && _bossOwner != null ? _bossOwner.CurrentDamageMultiplier : 1f;
    }

    private Color GetRestoredColor()
    {
        if (isBossMinion && _bossOwner != null && _bossOwner.IsLowHpEnraged)
        {
            return bossEnragedTintColor;
        }
        return _baseColor;
    }

    private static Vector2 PickMinionExtraTargetInBox(Vector2 center, float halfSize)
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

    private void GrantKillExp()
    {
        Vector2Int range = isBossMinion ? bossMinionExpRewardRange : normalExpRewardRange;
        int minExp = Mathf.Max(0, Mathf.Min(range.x, range.y));
        int maxExp = Mathf.Max(minExp, Mathf.Max(range.x, range.y));
        int reward = Random.Range(minExp, maxExp + 1);
        PlayerStats.GrantExpToActivePlayer(reward, _hostileTarget);
    }

    private void EnterDeadState()
    {
        CancelActiveAttack();
        _state = AiState.Dead;
        StopAgent();
        if (_agent != null) _agent.enabled = false;
        if (_col != null) _col.enabled = false;

        SetChasingAnim(false);
        if (animator != null)
        {
            animator.ResetTrigger(AttackLeftHash);
            animator.ResetTrigger(AttackRightHash);
            animator.SetTrigger(DieHash);
        }

        if (_deathRespawnRoutine != null)
        {
            StopCoroutine(_deathRespawnRoutine);
        }
        _deathRespawnRoutine = StartCoroutine(DeathAndRespawnRoutine());
    }

    private IEnumerator DeathAndRespawnRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0.1f, dieAnimDuration));

        if (isBossMinion)
        {
            if (_bossOwner != null)
            {
                _bossOwner.NotifyMinionRemoved(this);
            }
            Destroy(gameObject);
            yield break;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
        }

        float minWait = Mathf.Min(respawnDelayRange.x, respawnDelayRange.y);
        float maxWait = Mathf.Max(respawnDelayRange.x, respawnDelayRange.y);
        float respawnWait = Random.Range(minWait, maxWait);
        yield return new WaitForSeconds(Mathf.Max(0.5f, respawnWait));

        // Hồi sinh tại điểm spawn ở trạng thái Trung lập đầy máu
        Vector3 spawnPos3D = new Vector3(_spawnPosition.x, _spawnPosition.y, 0f);
        transform.position = spawnPos3D;
        if (_rb != null) _rb.position = _spawnPosition;
        if (_agent != null)
        {
            _agent.enabled = true;
            _agent.Warp(spawnPos3D);
        }

        _currentHp = maxHp;
        _hostileTarget = null;
        _hostileTargetCollider = null;
        _hasMoveDestination = false;
        _patrolWaitTimer = Random.Range(0.8f, 1.8f);
        _meleeCooldownTimer = 0f;
        _rangedCooldownTimer = 0f;
        _state = AiState.NeutralPatrol;

        if (spriteRenderer != null)
        {
            spriteRenderer.color = _baseColor;
            spriteRenderer.enabled = true;
        }
        if (_col != null)
        {
            _col.enabled = true;
        }
        if (animator != null)
        {
            animator.ResetTrigger(DieHash);
            animator.SetBool(IsChasingHash, false);
            animator.SetTrigger(RespawnHash);
        }

        _deathRespawnRoutine = null;
    }

    // ── Helpers ──────────────────────────────────────────────────

    private void PlayDirectionalAttackAnimation(Vector2 dirToTarget)
    {
        if (animator == null) return;
        animator.ResetTrigger(AttackLeftHash);
        animator.ResetTrigger(AttackRightHash);

        if (dirToTarget.x < 0f)
            animator.SetTrigger(AttackLeftHash);
        else
            animator.SetTrigger(AttackRightHash);
    }

    private void SetChasingAnim(bool chasing)
    {
        if (animator != null)
        {
            animator.SetBool(IsChasingHash, chasing);
        }
    }

    private void CancelActiveAttack()
    {
        if (_attackRoutine != null)
        {
            StopCoroutine(_attackRoutine);
            _attackRoutine = null;
        }
        _isPerformingAttack = false;
    }

    private void AcquireHostileTarget()
    {
        if (_hostileTarget != null && _hostileTarget.gameObject.activeInHierarchy)
            return;

        PlayerController[] players = Object.FindObjectsByType<PlayerController>();
        float bestDistSq = float.MaxValue;
        Transform best = null;
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null || !players[i].gameObject.activeInHierarchy) continue;
            float dSq = (players[i].transform.position - transform.position).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = players[i].transform;
            }
        }
        _hostileTarget = best;
        _hostileTargetCollider = best != null ? ResolveTargetCollider(best) : null;
    }

    // Ưu tiên Hurtbox (hộp nhận sát thương) của Player; nếu không có thì dùng collider chặn đường.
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

    private bool IsHostileTargetValid()
    {
        if (_hostileTarget == null || !_hostileTarget.gameObject.activeInHierarchy)
        {
            _hostileTarget = null;
            _hostileTargetCollider = null;
            AcquireHostileTarget();
        }
        return _hostileTarget != null && _hostileTarget.gameObject.activeInHierarchy;
    }

    private bool IsHostileTargetWithinRadius(float radius)
    {
        if (!IsHostileTargetValid()) return false;
        return (GetTargetAimPoint() - GetSelfCenterPoint()).sqrMagnitude <= radius * radius;
    }

    private bool IsHostileTargetWithinReaggroAndLeash()
    {
        if (!IsHostileTargetWithinRadius(semiHostileReaggroRadius)) return false;
        float targetDistFromSpawn = Vector2.Distance(GetTargetAimPoint(), _spawnPosition);
        return targetDistFromSpawn <= leashRadius - 0.5f;
    }

    private Vector2 GetDirectionToHostileTarget()
    {
        if (!IsHostileTargetValid()) return Vector2.right;
        Vector2 delta = GetTargetAimPoint() - GetSelfCenterPoint();
        return delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.right;
    }

    private Vector2 PickRandomPointNearSpawn(float maxRad)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector2 candidate = _spawnPosition + Random.insideUnitCircle * maxRad;
            if (NavMesh.SamplePosition(new Vector3(candidate.x, candidate.y, 0f), out NavMeshHit navHit, 1.5f, NavMesh.AllAreas))
            {
                return new Vector2(navHit.position.x, navHit.position.y);
            }
        }
        return _spawnPosition;
    }

    private Color GetElementTrailColor()
    {
        switch (element)
        {
            case SlimeElement.Hydro: return new Color(0.25f, 0.72f, 1.0f, 0.55f);
            case SlimeElement.Pyro:  return new Color(1.0f, 0.48f, 0.15f, 0.58f);
            case SlimeElement.Cryo:  return new Color(0.65f, 0.92f, 1.0f, 0.55f);
            case SlimeElement.Geo:   return new Color(0.85f, 0.68f, 0.35f, 0.55f);
            default:                 return new Color(0.5f, 0.85f, 1f, 0.55f);
        }
    }

    private void OnDisable()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = _baseColor;
        }
        _flashRoutine = null;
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

        // Vùng tuần tra 3 đơn vị (xanh lá)
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.45f);
        Gizmos.DrawWireSphere(center, patrolRadius);

        // Vùng truy đuổi tối đa 10 đơn vị (vàng cam)
        Gizmos.color = new Color(1f, 0.75f, 0.15f, 0.35f);
        Gizmos.DrawWireSphere(center, leashRadius);

        // Vùng đánh gần 1 đơn vị (đỏ) & đánh xa 6 đơn vị (xanh dương) quanh Slime
        Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.55f);
        Gizmos.DrawWireSphere(transform.position, meleeTriggerRadius);

        Gizmos.color = new Color(0.3f, 0.75f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, rangedTriggerRadius);
    }
}
