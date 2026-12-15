using System;
using UnityEngine;

/// <summary>
/// Quản lý MP, Level và EXP cho nhân vật người chơi (K9, Wand...).
/// Tách riêng khỏi PlayerHealth để dễ mở rộng sau này.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [Header("MP")]
    [SerializeField] private float maxMp = 100f;
    [SerializeField] private float mpRegenPerSecond = 2f;

    [Header("Level & EXP")]
    [SerializeField] private int level = 1;
    [SerializeField] private float currentExp = 0f;
    [SerializeField] private float baseExpToLevel = 100f;
    [SerializeField] private float expGrowthMultiplier = 1.25f;
    [SerializeField] private bool refillOnLevelUp = true;

    private float _currentMp;
    private float _expToNextLevel;

    public event Action<float, float> OnManaChanged;
    public event Action<int, float, float> OnExpChanged;

    public float CurrentMp => _currentMp;
    public float MaxMp => maxMp;
    public float NormalizedMp => maxMp > 0f ? Mathf.Clamp01(_currentMp / maxMp) : 0f;

    public int Level => level;
    public float CurrentExp => currentExp;
    public float ExpToNextLevel => _expToNextLevel;
    public float NormalizedExp => _expToNextLevel > 0f ? Mathf.Clamp01(currentExp / _expToNextLevel) : 0f;

    private void Awake()
    {
        _currentMp = maxMp;
        _expToNextLevel = CalculateExpRequirement(level);
    }

    private void Update()
    {
        if (mpRegenPerSecond > 0f && _currentMp < maxMp)
        {
            _currentMp = Mathf.Min(maxMp, _currentMp + mpRegenPerSecond * Time.deltaTime);
            OnManaChanged?.Invoke(_currentMp, maxMp);
        }
    }

    public bool TryConsumeMp(float amount)
    {
        if (amount <= 0f) return true;
        if (_currentMp < amount) return false;

        _currentMp -= amount;
        OnManaChanged?.Invoke(_currentMp, maxMp);
        return true;
    }

    public void RestoreMp(float amount)
    {
        if (amount <= 0f) return;
        _currentMp = Mathf.Min(maxMp, _currentMp + amount);
        OnManaChanged?.Invoke(_currentMp, maxMp);
    }

    /// <summary>
    /// Nạp lại MP, Level và EXP từ GameSession khi chuyển map.
    /// </summary>
    public void RestoreState(float savedMp, int savedLevel, float savedExp)
    {
        level = Mathf.Max(1, savedLevel);
        _expToNextLevel = CalculateExpRequirement(level);
        currentExp = Mathf.Max(0f, savedExp);
        _currentMp = Mathf.Clamp(savedMp, 0f, maxMp);

        OnManaChanged?.Invoke(_currentMp, maxMp);
        OnExpChanged?.Invoke(level, currentExp, _expToNextLevel);
    }

    public void GainExp(float amount)
    {
        if (amount <= 0f) return;

        currentExp += amount;
        bool leveledUp = false;

        while (currentExp >= _expToNextLevel && _expToNextLevel > 0f)
        {
            currentExp -= _expToNextLevel;
            level++;
            _expToNextLevel = CalculateExpRequirement(level);
            leveledUp = true;
        }

        if (leveledUp && refillOnLevelUp)
        {
            _currentMp = maxMp;
            OnManaChanged?.Invoke(_currentMp, maxMp);

            PlayerHealth health = GetComponent<PlayerHealth>();
            if (health != null) health.HealFull();
        }

        OnExpChanged?.Invoke(level, currentExp, _expToNextLevel);
    }

    private float CalculateExpRequirement(int lv)
    {
        int expIndex = Mathf.Max(0, lv - 1);
        return Mathf.Round(baseExpToLevel * Mathf.Pow(expGrowthMultiplier, expIndex));
    }
}
