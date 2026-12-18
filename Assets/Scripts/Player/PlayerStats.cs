using System;
using UnityEngine;

/// <summary>
/// Quản lý toàn bộ chỉ số nhân vật theo cấp độ (HP, MP, Regen, Giáp, Speed, AD, AP, Crit) và Level/EXP cho K9, Wand.
/// Đọc cấu hình gốc LV1 & tăng trưởng mỗi cấp từ CharacterStatsProfile.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [Header("Character Stats Profile")]
    [SerializeField] private CharacterStatsProfile statsProfile = null;

    [Header("Fallback MP (khi chưa gán Profile)")]
    [SerializeField] private float maxMp = 100f;
    [SerializeField] private float mpRegenPerSecond = 2f;

    [Header("Level & EXP")]
    [Min(1)]
    [SerializeField] private int level = 1;
    [Min(1)]
    [SerializeField] private int maxLevel = 100;
    [SerializeField] private float currentExp = 0f;
    [Tooltip("Hệ số k trong công thức cần EXP từ lv(i) lên lv(i+1): k * i * (i + 1)")]
    [Min(1f)]
    [SerializeField] private float expFormulaFactor = 25f;
    [SerializeField] private bool refillOnLevelUp = true;

    private const float RegenTickIntervalSeconds = 1f;

    private float _currentMp;
    private float _expToNextLevel;
    private float _regenTimer;
    private PlayerHealth _health;
    private PlayerController _controller;

    public event Action<float, float> OnManaChanged;
    public event Action<int, float, float> OnExpChanged;
    public event Action<int, int> OnLevelUp;
    public event Action OnStatsChanged;

    public CharacterStatsProfile Profile => statsProfile;

    public float CurrentMp => _currentMp;
    public float MaxMp => statsProfile != null ? statsProfile.GetMaxMp(level) : maxMp;
    public float NormalizedMp => MaxMp > 0f ? Mathf.Clamp01(_currentMp / MaxMp) : 0f;

    public float MaxHp => statsProfile != null ? statsProfile.GetMaxHp(level) : (_health != null ? _health.MaxHp : 100f);
    public float BaseHpRegenPerSecond => statsProfile != null ? statsProfile.GetBaseHpRegen(level) : 0f;
    public float MissingHpRegenRatio => statsProfile != null ? statsProfile.MissingHpRegenRatio : 0f;

    public float BaseMpRegenPerSecond => statsProfile != null ? statsProfile.GetBaseMpRegen(level) : mpRegenPerSecond;
    public float MissingMpRegenRatio => statsProfile != null ? statsProfile.MissingMpRegenRatio : 0f;

    public float Armor => statsProfile != null ? statsProfile.GetArmor(level) : 0f;
    public float MoveSpeed => statsProfile != null ? statsProfile.GetMoveSpeed(level) : (_controller != null ? _controller.BaseMoveSpeed : 3.5f);
    public float AttackDamage => statsProfile != null ? statsProfile.GetAttackDamage(level) : 10f;
    public float AbilityPower => statsProfile != null ? statsProfile.GetAbilityPower(level) : 0f;
    public float CritRateNormalized => statsProfile != null ? statsProfile.CritRateNormalized : 0.05f;
    public float CritDamageMultiplier => statsProfile != null ? statsProfile.CritDamageMultiplier : 1.75f;

    public int Level => level;
    public int MaxLevel => maxLevel;
    public bool IsMaxLevel => level >= maxLevel;
    public float CurrentExp => currentExp;
    public float ExpToNextLevel => _expToNextLevel;
    public float NormalizedExp => IsMaxLevel ? 1f : (_expToNextLevel > 0f ? Mathf.Clamp01(currentExp / _expToNextLevel) : 0f);

    private void Awake()
    {
        _health = GetComponent<PlayerHealth>();
        _controller = GetComponent<PlayerController>();

        maxLevel = Mathf.Max(1, maxLevel);
        level = Mathf.Clamp(level, 1, maxLevel);
        _expToNextLevel = CalculateExpRequirement(level);
        if (IsMaxLevel)
        {
            currentExp = 0f;
        }

        ApplyLevelStats(refillVitals: true);
    }

    private void Update()
    {
        bool needsMpRegen = MaxMp > 0f && _currentMp < MaxMp;
        bool needsHpRegen = _health != null && _health.CurrentHp > 0f && _health.CurrentHp < _health.MaxHp;

        if (!needsMpRegen && !needsHpRegen)
        {
            _regenTimer = 0f;
            return;
        }

        _regenTimer += Time.deltaTime;
        while (_regenTimer >= RegenTickIntervalSeconds)
        {
            _regenTimer -= RegenTickIntervalSeconds;
            if (needsMpRegen) RegenerateMpTick();
            if (needsHpRegen) RegenerateHpTick();
        }
    }

    private void RegenerateMpTick()
    {
        float cap = MaxMp;
        if (cap <= 0f || _currentMp >= cap) return;

        float missing = Mathf.Max(0f, cap - _currentMp);
        float rate = BaseMpRegenPerSecond + MissingMpRegenRatio * missing;
        if (rate <= 0f) return;

        _currentMp = Mathf.Min(cap, _currentMp + rate * RegenTickIntervalSeconds);
        OnManaChanged?.Invoke(_currentMp, cap);
    }

    private void RegenerateHpTick()
    {
        if (_health == null || _health.CurrentHp <= 0f || _health.CurrentHp >= _health.MaxHp) return;

        float missing = Mathf.Max(0f, _health.MaxHp - _health.CurrentHp);
        float rate = BaseHpRegenPerSecond + MissingHpRegenRatio * missing;
        if (rate <= 0f) return;

        _health.Heal(rate * RegenTickIntervalSeconds);
    }

    public bool HasEnoughMp(float amount)
    {
        return amount <= 0f || _currentMp >= amount;
    }

    public bool TryConsumeMp(float amount)
    {
        if (amount <= 0f) return true;
        if (_currentMp < amount) return false;

        _currentMp -= amount;
        OnManaChanged?.Invoke(_currentMp, MaxMp);
        return true;
    }

    public void RestoreMp(float amount)
    {
        if (amount <= 0f) return;
        float cap = MaxMp;
        _currentMp = Mathf.Min(cap, _currentMp + amount);
        OnManaChanged?.Invoke(_currentMp, cap);
    }

    /// <summary>
    /// Tính sát thương thô trước Crit dựa trên tỉ lệ AD & AP hiện tại theo cấp.
    /// </summary>
    public float ComputeRawDamage(float adRatio, float apRatio)
    {
        return Mathf.Max(0f, adRatio * AttackDamage + apRatio * AbilityPower);
    }

    /// <summary>
    /// Roll chí mạng độc lập trên một lượng sát thương thô.
    /// </summary>
    public float RollCritDamage(float rawDamage, out bool isCrit)
    {
        if (rawDamage <= 0f)
        {
            isCrit = false;
            return 0f;
        }

        isCrit = UnityEngine.Random.value < CritRateNormalized;
        return isCrit ? rawDamage * CritDamageMultiplier : rawDamage;
    }

    /// <summary>
    /// Nạp lại MP, Level và EXP từ GameSession khi chuyển map, đồng thời tính lại toàn bộ chỉ số theo cấp.
    /// </summary>
    public void RestoreState(float savedMp, int savedLevel, float savedExp)
    {
        maxLevel = Mathf.Max(1, maxLevel);
        level = Mathf.Clamp(savedLevel, 1, maxLevel);
        _expToNextLevel = CalculateExpRequirement(level);
        currentExp = IsMaxLevel ? 0f : Mathf.Max(0f, savedExp);

        ApplyLevelStats(refillVitals: false);
        _currentMp = Mathf.Clamp(savedMp, 0f, MaxMp);

        OnManaChanged?.Invoke(_currentMp, MaxMp);
        OnExpChanged?.Invoke(level, currentExp, _expToNextLevel);
    }

    public void GainExp(float amount)
    {
        if (amount <= 0f || IsMaxLevel) return;

        int previousLevel = level;
        currentExp += amount;

        while (!IsMaxLevel && _expToNextLevel > 0f && currentExp >= _expToNextLevel)
        {
            currentExp -= _expToNextLevel;
            level++;
            _expToNextLevel = CalculateExpRequirement(level);
        }

        if (IsMaxLevel)
        {
            currentExp = 0f;
            _expToNextLevel = 0f;
        }

        if (level > previousLevel)
        {
            ApplyLevelStats(refillVitals: refillOnLevelUp);
            OnLevelUp?.Invoke(previousLevel, level);
        }

        OnExpChanged?.Invoke(level, currentExp, _expToNextLevel);
    }

    private void ApplyLevelStats(bool refillVitals)
    {
        maxMp = MaxMp;
        mpRegenPerSecond = BaseMpRegenPerSecond;

        if (refillVitals)
        {
            _currentMp = maxMp;
        }
        else
        {
            _currentMp = Mathf.Clamp(_currentMp, 0f, maxMp);
        }

        if (_health != null)
        {
            _health.SetMaxHp(MaxHp, healFull: refillVitals);
        }

        if (_controller != null && statsProfile != null)
        {
            _controller.SetBaseMoveSpeed(MoveSpeed);
        }

        OnManaChanged?.Invoke(_currentMp, maxMp);
        OnStatsChanged?.Invoke();
    }

    public static void GrantExpToActivePlayer(float amount, Transform preferredTarget = null)
    {
        if (amount <= 0f) return;

        PlayerStats targetStats = preferredTarget != null
            ? preferredTarget.GetComponentInParent<PlayerStats>()
            : null;

        if (targetStats == null || !targetStats.gameObject.activeInHierarchy)
        {
            PlayerController[] players = FindObjectsByType<PlayerController>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && players[i].gameObject.activeInHierarchy)
                {
                    targetStats = players[i].GetComponent<PlayerStats>();
                    if (targetStats != null) break;
                }
            }
        }

        if (targetStats != null)
        {
            targetStats.GainExp(amount);
        }
    }

    public float CalculateExpRequirement(int lv)
    {
        int safeMax = Mathf.Max(1, maxLevel);
        if (lv >= safeMax) return 0f;

        int clampedLv = Mathf.Max(1, lv);
        return Mathf.Round(expFormulaFactor * clampedLv * (clampedLv + 1));
    }
}
