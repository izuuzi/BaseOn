using UnityEngine;

/// <summary>
/// Hồ sơ chỉ số gốc (LV1) và chỉ số cộng thêm mỗi khi lên 1 cấp cho từng nhân vật (Wand, K9...).
/// Công thức theo cấp: Stat(lv) = BaseLv1 + (lv - 1) * PerLevel.
/// </summary>
[CreateAssetMenu(fileName = "NewCharacterStatsProfile", menuName = "BaseOn/Character Stats Profile", order = 10)]
public class CharacterStatsProfile : ScriptableObject
{
    [Header("Base Stats (LV1)")]
    [Min(1f)]
    [SerializeField] private float baseMaxHp = 100f;
    [Min(0f)]
    [SerializeField] private float baseHpRegenPerSecond = 1f;
    [Tooltip("Phần trăm HP đã mất hồi thêm mỗi giây (vd: 2 = 2% HP đã mất)")]
    [Min(0f)]
    [SerializeField] private float missingHpRegenPercentPerSecond = 2f;

    [Min(0f)]
    [SerializeField] private float baseMaxMp = 100f;
    [Min(0f)]
    [SerializeField] private float baseMpRegenPerSecond = 1f;
    [Tooltip("Phần trăm MP đã mất hồi thêm mỗi giây (vd: 5 = 5% MP đã mất)")]
    [Min(0f)]
    [SerializeField] private float missingMpRegenPercentPerSecond = 2f;

    [Min(0f)]
    [SerializeField] private float baseArmor = 5f;
    [Min(0.1f)]
    [SerializeField] private float baseMoveSpeed = 4f;
    [Min(0f)]
    [SerializeField] private float baseAttackDamage = 10f;
    [Min(0f)]
    [SerializeField] private float baseAbilityPower = 20f;

    [Tooltip("Tỉ lệ chí mạng theo % (vd: 5 = 5%)")]
    [Range(0f, 100f)]
    [SerializeField] private float baseCritRatePercent = 5f;
    [Tooltip("Sát thương chí mạng theo % (vd: 175 = 175% = 1.75x)")]
    [Min(100f)]
    [SerializeField] private float baseCritDamagePercent = 175f;

    [Header("Per Level Growth (+ mỗi khi lên 1 cấp)")]
    [Min(0f)]
    [SerializeField] private float hpPerLevel = 20f;
    [Min(0f)]
    [SerializeField] private float hpRegenPerLevel = 1f;
    [Min(0f)]
    [SerializeField] private float mpPerLevel = 40f;
    [Min(0f)]
    [SerializeField] private float mpRegenPerLevel = 2f;
    [Min(0f)]
    [SerializeField] private float armorPerLevel = 3f;
    [Min(0f)]
    [SerializeField] private float attackDamagePerLevel = 1f;
    [Min(0f)]
    [SerializeField] private float abilityPowerPerLevel = 5f;

    public float GetMaxHp(int level) => baseMaxHp + Mathf.Max(0, level - 1) * hpPerLevel;
    public float GetBaseHpRegen(int level) => baseHpRegenPerSecond + Mathf.Max(0, level - 1) * hpRegenPerLevel;
    public float MissingHpRegenRatio => Mathf.Max(0f, missingHpRegenPercentPerSecond) * 0.01f;

    public float GetMaxMp(int level) => baseMaxMp + Mathf.Max(0, level - 1) * mpPerLevel;
    public float GetBaseMpRegen(int level) => baseMpRegenPerSecond + Mathf.Max(0, level - 1) * mpRegenPerLevel;
    public float MissingMpRegenRatio => Mathf.Max(0f, missingMpRegenPercentPerSecond) * 0.01f;

    public float GetArmor(int level) => baseArmor + Mathf.Max(0, level - 1) * armorPerLevel;
    public float GetMoveSpeed(int level) => baseMoveSpeed;
    public float GetAttackDamage(int level) => baseAttackDamage + Mathf.Max(0, level - 1) * attackDamagePerLevel;
    public float GetAbilityPower(int level) => baseAbilityPower + Mathf.Max(0, level - 1) * abilityPowerPerLevel;

    public float CritRateNormalized => Mathf.Clamp01(baseCritRatePercent * 0.01f);
    public float CritDamageMultiplier => Mathf.Max(1f, baseCritDamagePercent * 0.01f);

    /// <summary>
    /// Tính lượng sát thương thực nhận sau khi trừ Giáp theo công thức:
    /// % giảm = (1 - 100/(100 + armor)) * 100  =>  sát thương nhận = raw * 100 / (100 + armor).
    /// </summary>
    public static float ApplyArmorMitigation(float rawDamage, float armor)
    {
        if (rawDamage <= 0f) return 0f;
        float safeArmor = Mathf.Max(0f, armor);
        return rawDamage * (100f / (100f + safeArmor));
    }
}
