using System.Collections;
using UnityEngine;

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

    [Header("Obstacle Avoidance (Tự tìm đường vòng)")]
    [SerializeField] private float avoidanceLookAhead = 1.25f;
    [SerializeField] private float obstacleAvoidWeight = 2.2f;
    [SerializeField] private float steeringMomentum = 0.25f;
    [SerializeField] private float steeringTurnSpeed = 12f;
    [SerializeField] private float stuckCheckDuration = 0.55f;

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

    [Header("Hit Flash")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.45f, 0.45f, 1f);
    [SerializeField] private float hitFlashDuration = 0.1f;

    private static readonly int IsChasingHash   = Animator.StringToHash("IsChasing");
    private static readonly int AttackLeftHash  = Animator.StringToHash("AttackLeft");
    private static readonly int AttackRightHash = Animator.StringToHash("AttackRight");
    private static readonly int DieHash         = Animator.StringToHash("Die");
    private static readonly int RespawnHash     = Animator.StringToHash("Respawn");

    private const int SteeringRayCount = 16;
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
    }

    private Rigidbody2D _rb;
    private Collider2D _col;
    private Color _baseColor = Color.white;

    private Vector2 _spawnPosition;
    private AiState _state = AiState.NeutralPatrol;
    private float _currentHp;
    private Transform _hostileTarget;
    private Collider2D _hostileTargetCollider;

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
    public SlimeElement Element => element;
    public float CurrentHp => _currentHp;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _col = GetComponent<Collider2D>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) _baseColor = spriteRenderer.color;

        if (_rb != null)
        {
            _rb.gravityScale = 0f;
            _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            if (_rb.interpolation == RigidbodyInterpolation2D.None)
            {
                _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            }
        }

        _spawnPosition = transform.position;
        _lastStuckCheckPos = _spawnPosition;
        _currentHp = maxHp;
        _patrolWaitTimer = Random.Range(0.4f, 1.4f);
    }

    private void Update()
    {
        if (_state == AiState.Dead)
        {
            _desiredVelocity = Vector2.zero;
            return;
        }

        if (_meleeCooldownTimer > 0f) _meleeCooldownTimer -= Time.deltaTime;
        if (_rangedCooldownTimer > 0f) _rangedCooldownTimer -= Time.deltaTime;
        if (_escapeOverrideTimer > 0f) _escapeOverrideTimer -= Time.deltaTime;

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
        UpdateStuckDetection();
    }

    private void FixedUpdate()
    {
        if (_rb == null) return;

        if (_state == AiState.Dead || _isPerformingAttack)
        {
            _rb.linearVelocity = Vector2.zero;
            return;
        }

        _rb.linearVelocity = _desiredVelocity;
    }

    /*private void OnCollisionEnter2D(Collision2D collision)
    {
        // Nếu đang đi tuần chạm vật cản thì hủy điểm đến hiện tại để chọn hướng khác
        if (_state == AiState.NeutralPatrol && _hasMoveDestination)
        {
            int mask = 1 << collision.gameObject.layer;
            if ((obstacleLayers.value & mask) != 0)
            {
                _hasMoveDestination = false;
                _patrolWaitTimer = Random.Range(patrolWaitTimeRange.x, patrolWaitTimeRange.y);
            }
        }
    }*/

    // ── Nhận sát thương (IDamageable) ────────────────────────────

    public void TakeDamage(float amount, Vector2 hitDirection)
    {
        if (_state == AiState.Dead || amount <= 0f) return;

        _currentHp = Mathf.Max(0f, _currentHp - amount);
        TriggerHitFlash();

        if (_currentHp <= 0f)
        {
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
        // Khi đi tuần luôn gọi animation "idle" trong "Idle & move"
        SetChasingAnim(false);

        if (!_hasMoveDestination)
        {
            _desiredVelocity = Vector2.zero;
            _patrolWaitTimer -= Time.deltaTime;
            if (_patrolWaitTimer <= 0f)
            {
                _moveDestination = PickRandomPointNearSpawn(patrolRadius);
                _hasMoveDestination = true;
                _patrolMoveTimeout = 4.5f;
            }
            return;
        }

        _patrolMoveTimeout -= Time.deltaTime;
        Vector2 toDest = _moveDestination - GetSelfCenterPoint();
        if (toDest.sqrMagnitude <= 0.0225f || _patrolMoveTimeout <= 0f)
        {
            _hasMoveDestination = false;
            _desiredVelocity = Vector2.zero;
            _patrolWaitTimer = Random.Range(patrolWaitTimeRange.x, patrolWaitTimeRange.y);
            return;
        }

        _desiredVelocity = ComputeAvoidanceVelocity(toDest.normalized, patrolMoveSpeed);
    }

    private void UpdateHostile()
    {
        if (!IsHostileTargetValid())
        {
            EnterSemiHostileReturning();
            return;
        }

        // Nếu truy đuổi vượt quá 10 đơn vị quanh điểm spawn -> rơi vào trạng thái Bán thù địch
        float distFromSpawn = Vector2.Distance(transform.position, _spawnPosition);
        if (distFromSpawn > leashRadius)
        {
            CancelActiveAttack();
            EnterSemiHostileReturning();
            return;
        }

        if (_isPerformingAttack)
        {
            _desiredVelocity = Vector2.zero;
            return;
        }

        SetChasingAnim(true);

        Vector2 toTarget = GetTargetAimPoint() - GetSelfCenterPoint();
        float distToTarget = toTarget.magnitude;

        // 1. Ưu tiên Đánh gần khi mục tiêu vào tầm bán kính <= 1 đơn vị và hết CD 2s
        if (distToTarget <= meleeTriggerRadius && _meleeCooldownTimer <= 0f)
        {
            _desiredVelocity = Vector2.zero;
            _attackRoutine = StartCoroutine(PerformMeleeAttackRoutine());
            return;
        }

        // 2. Đánh xa khi mục tiêu trong bán kính <= 6 đơn vị (ngoài tầm sát người) và hết CD 4s
        if (distToTarget > rangedMinDistance && distToTarget <= rangedTriggerRadius && _rangedCooldownTimer <= 0f && rangedProjectilePrefab != null)
        {
            _desiredVelocity = Vector2.zero;
            _attackRoutine = StartCoroutine(PerformRangedAttackRoutine());
            return;
        }

        // 3. Cố áp sát người chơi (dừng nhẹ khi đã chạm sát < 0.75 đơn vị để không đẩy văng vật lý)
        if (distToTarget > 0.75f)
        {
            Vector2 rawDir = toTarget / Mathf.Max(0.001f, distToTarget);
            _desiredVelocity = ComputeAvoidanceVelocity(rawDir, chaseMoveSpeed);
        }
        else
        {
            _desiredVelocity = Vector2.zero;
        }
    }

    private void UpdateSemiHostileReturning()
    {
        SetChasingAnim(true);

        // Khi đã rút vào lại bên trong vùng hoạt động, nếu kẻ địch chủ động tiến vào tầm 5 đơn vị (và trong vòng leash) thì tái chiến
        float distFromSpawn = Vector2.Distance(transform.position, _spawnPosition);
        if (distFromSpawn <= leashRadius - 2.5f && IsHostileTargetWithinReaggroAndLeash())
        {
            EnterHostileState();
            return;
        }

        Vector2 toReturnPos = _moveDestination - GetSelfCenterPoint();
        if (toReturnPos.sqrMagnitude <= 0.04f)
        {
            // Đã quay lại vị trí ngẫu nhiên <= 3 đơn vị quanh điểm spawn -> bắt đầu đếm 5s Bán thù địch
            _state = AiState.SemiHostileAlert;
            _semiHostileTimer = semiHostileDuration;
            _desiredVelocity = Vector2.zero;
            SetChasingAnim(false);
            return;
        }

        _desiredVelocity = ComputeAvoidanceVelocity(toReturnPos.normalized, returnMoveSpeed);
    }

    private void UpdateSemiHostileAlert()
    {
        _desiredVelocity = Vector2.zero;
        SetChasingAnim(false);

        // Trong 5s Bán thù địch: nếu đối tượng thù địch di chuyển vào tầm 5 đơn vị quanh Slime -> quay lại Thù địch!
        if (IsHostileTargetWithinRadius(semiHostileReaggroRadius))
        {
            EnterHostileState();
            return;
        }

        _semiHostileTimer -= Time.deltaTime;
        if (_semiHostileTimer <= 0f)
        {
            // Kết thúc Bán thù địch -> quay về Trung lập và hồi đầy máu!
            _currentHp = maxHp;
            _hostileTarget = null;
            _state = AiState.NeutralPatrol;
            _hasMoveDestination = false;
            _patrolWaitTimer = Random.Range(0.5f, 1.5f);
        }
    }
    // ── Context-Based Steering (Né địa hình & tìm đường vòng) ────

    private Vector2 ComputeAvoidanceVelocity(Vector2 targetDir, float moveSpeed)
    {
        if (targetDir.sqrMagnitude < 0.0001f) return Vector2.zero;
        targetDir.Normalize();

        if (obstacleLayers.value == 0)
        {
            _currentMoveDir = targetDir;
            return targetDir * moveSpeed;
        }

        Vector2 effectiveInterestDir = targetDir;
        if (_escapeOverrideTimer > 0f)
        {
            Vector2 perp = new Vector2(-targetDir.y, targetDir.x) * _escapeSideSign;
            effectiveInterestDir = (targetDir * 0.25f + perp * 0.95f).normalized;
        }

        Vector2 origin = GetSelfCenterPoint();
        float bodyRadius = GetAvoidanceBodyRadius();
        float castDist = Mathf.Max(bodyRadius + 0.25f, avoidanceLookAhead);

        for (int i = 0; i < SteeringRayCount; i++)
            _dangerBuffer[i] = 0f;

        for (int i = 0; i < SteeringRayCount; i++)
        {
            Vector2 dir = SteeringDirections[i];
            RaycastHit2D hit = Physics2D.CircleCast(origin, bodyRadius, dir, castDist, obstacleLayers);
            if (hit.collider != null && hit.collider != _col)
            {
                float proximity = 1f - Mathf.Clamp01(hit.distance / castDist);
                if (proximity > _dangerBuffer[i]) _dangerBuffer[i] = proximity;

                int leftIdx = (i + 1) % SteeringRayCount;
                int rightIdx = (i - 1 + SteeringRayCount) % SteeringRayCount;
                float sideDanger = proximity * 0.45f;
                if (sideDanger > _dangerBuffer[leftIdx]) _dangerBuffer[leftIdx] = sideDanger;
                if (sideDanger > _dangerBuffer[rightIdx]) _dangerBuffer[rightIdx] = sideDanger;
            }
        }

        int bestIndex = 0;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < SteeringRayCount; i++)
        {
            Vector2 dir = SteeringDirections[i];
            float interest = Vector2.Dot(dir, effectiveInterestDir);
            float danger = _dangerBuffer[i];
            float momentum = Vector2.Dot(dir, _currentMoveDir) * steeringMomentum;

            float score = (danger >= 0.85f)
                ? -10f - danger
                : interest - (danger * obstacleAvoidWeight) + momentum;

            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        Vector2 chosenDir = SteeringDirections[bestIndex];
        _currentMoveDir = (_currentMoveDir.sqrMagnitude < 0.001f)
            ? chosenDir
            : Vector2.Lerp(_currentMoveDir, chosenDir, Time.deltaTime * steeringTurnSpeed).normalized;

        return _currentMoveDir * moveSpeed;
    }

    private void UpdateStuckDetection()
    {
        if (_isPerformingAttack || _desiredVelocity.sqrMagnitude < 0.05f)
        {
            _stuckTimer = 0f;
            _lastStuckCheckPos = transform.position;
            return;
        }

        _stuckTimer += Time.deltaTime;
        if (_stuckTimer < stuckCheckDuration) return;

        float movedDistSq = ((Vector2)transform.position - _lastStuckCheckPos).sqrMagnitude;
        _lastStuckCheckPos = transform.position;
        _stuckTimer = 0f;

        if (movedDistSq < 0.0036f)
        {
            if (_state == AiState.NeutralPatrol)
            {
                _hasMoveDestination = false;
                _patrolWaitTimer = 0.25f;
            }
            else
            {
                _escapeSideSign = (_escapeSideSign == 0f) ? (Random.value < 0.5f ? 1f : -1f) : -_escapeSideSign;
                _escapeOverrideTimer = 0.65f;
            }
        }
    }

    private float GetAvoidanceBodyRadius()
    {
        if (_col is CircleCollider2D circle)
        {
            float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            return Mathf.Max(0.12f, circle.radius * scale * 0.92f);
        }
        if (_col != null && _col.enabled)
        {
            float minExtent = Mathf.Min(_col.bounds.extents.x, _col.bounds.extents.y);
            return Mathf.Max(0.12f, minExtent * 0.92f);
        }
        return 0.22f;
    }

    // ── Chuyển trạng thái & Đòn đánh ─────────────────────────────

    private void EnterHostileState()
    {
        _state = AiState.Hostile;
        _hasMoveDestination = false;
        _escapeOverrideTimer = 0f;
        SetChasingAnim(true);
    }

    private void EnterSemiHostileReturning()
    {
        _state = AiState.SemiHostileReturning;
        _moveDestination = PickRandomPointNearSpawn(patrolRadius);
        _hasMoveDestination = true;
        _escapeOverrideTimer = 0f;
        SetChasingAnim(true);
    }

    private IEnumerator PerformMeleeAttackRoutine()
    {
        _isPerformingAttack = true;
        _meleeCooldownTimer = meleeCooldown;
        _desiredVelocity = Vector2.zero;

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
                    dmg.TakeDamage(meleeDamage, lockedDir);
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
        _desiredVelocity = Vector2.zero;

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
            Vector2 targetPosNow = IsHostileTargetValid() ? GetTargetAimPoint() : lockedTargetPos;
            Vector2 spawnPos = GetSelfCenterPoint() + lockedDir * 0.25f;
            SlimeArcProjectile proj = Instantiate(rangedProjectilePrefab, spawnPos, Quaternion.identity);
            proj.Launch(spawnPos, targetPosNow, rangedDamage, rangedTriggerRadius, playerTargetLayers, GetElementTrailColor());
        }

        float recovery = Mathf.Max(0f, attackTotalDuration - windup);
        if (recovery > 0f)
        {
            yield return new WaitForSeconds(recovery);
        }

        _isPerformingAttack = false;
        _attackRoutine = null;
    }

    private void EnterDeadState()
    {
        CancelActiveAttack();
        _state = AiState.Dead;
        _desiredVelocity = Vector2.zero;
        if (_rb != null) _rb.linearVelocity = Vector2.zero;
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

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
        }

        float minWait = Mathf.Min(respawnDelayRange.x, respawnDelayRange.y);
        float maxWait = Mathf.Max(respawnDelayRange.x, respawnDelayRange.y);
        float respawnWait = Random.Range(minWait, maxWait);
        yield return new WaitForSeconds(Mathf.Max(0.5f, respawnWait));

        // Hồi sinh tại điểm spawn ở trạng thái Trung lập đầy máu
        transform.position = _spawnPosition;
        if (_rb != null)
        {
            _rb.position = _spawnPosition;
            _rb.linearVelocity = Vector2.zero;
        }

        _currentHp = maxHp;
        _hostileTarget = null;
        _hostileTargetCollider = null;
        _hasMoveDestination = false;
        _escapeOverrideTimer = 0f; 
        _stuckTimer = 0f;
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
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 candidate = _spawnPosition + Random.insideUnitCircle * maxRad;
            if (obstacleLayers.value == 0 || Physics2D.OverlapCircle(candidate, 0.25f, obstacleLayers) == null)
            {
                return candidate;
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
        if (spriteRenderer != null) spriteRenderer.color = _baseColor;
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
