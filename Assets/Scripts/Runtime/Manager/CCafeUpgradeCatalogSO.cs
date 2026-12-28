using System;
using UnityEngine;

[CreateAssetMenu(fileName = "CafeUpgradeCatalog", menuName = "Sudalcafe/Cafe Upgrade Catalog")]
public sealed class CCafeUpgradeCatalogSO : ScriptableObject
{
    public const string ResourcePath = "SODatas/CafeUpgradeCatalog";
    public const int UpgradeCount = (int)ECafeUpgrade.Advertising + 1;
    public const int MaxTiers = 3;

    [SerializeField] private CCafeUpgradeDefinition[] _upgrades = Array.Empty<CCafeUpgradeDefinition>();

    public CCafeUpgradeDefinition Find(ECafeUpgrade kind)
    {
        if (_upgrades == null) return null;
        foreach (CCafeUpgradeDefinition upgrade in _upgrades)
            if (upgrade != null && upgrade.Kind == kind) return upgrade;

        return null;
    }
}

[Serializable]
public sealed class CCafeUpgradeDefinition
{
    [SerializeField] private ECafeUpgrade _kind;
    [SerializeField] private string _displayName;
    [SerializeField, TextArea(2, 4)] private string _description;
    [SerializeField] private Sprite _icon;
    [SerializeField, Min(0), Tooltip("구매하지 않았을 때의 기본값입니다.")] private int _baseValue;
    [SerializeField, Tooltip("1~3단계를 순서대로 입력합니다. 효과값은 누적 증가량이 아닌 해당 단계의 최종값입니다.")]
    private CCafeUpgradeTier[] _tiers = Array.Empty<CCafeUpgradeTier>();

    public ECafeUpgrade Kind => _kind;
    public string DisplayName => CLocale.Get($"upgrade.{(int)_kind}.displayName",
        string.IsNullOrWhiteSpace(_displayName) ? _kind.ToString() : _displayName);
    public string Description => CLocale.Get($"upgrade.{(int)_kind}.description", _description);
    public Sprite Icon => _icon;
    public int MaxLevel => Mathf.Min(_tiers?.Length ?? 0, CCafeUpgradeCatalogSO.MaxTiers);

    public int PriceForNextLevel(int currentLevel)
        => currentLevel >= 0 && currentLevel < MaxLevel ? _tiers[currentLevel].Price : 0;

    public CCafeFeverSettings FeverAtLevel(int level)
        => _kind == ECafeUpgrade.Fever && level > 0 && level <= MaxLevel ? _tiers[level - 1].Fever : default;

    public int ValueAtLevel(int level)
    {
        level = Mathf.Clamp(level, 0, MaxLevel);
        return level == 0 ? Mathf.Max(0, _baseValue) : _tiers[level - 1].EffectValue;
    }
}

[Serializable]
public struct CCafeUpgradeTier
{
    [SerializeField, Min(1)] private int _price;
    [SerializeField, Min(0), Tooltip("가게 광고는 0.5초 단위의 총 단축량입니다.")] private int _effectValue;
    [SerializeField, Tooltip("피버 강화에서만 사용합니다.")] private CCafeFeverSettings _fever;

    public CCafeFeverSettings Fever => _fever;
    public int Price => Mathf.Max(1, _price);
    public int EffectValue => Mathf.Max(0, _effectValue);
}

[Serializable]
public struct CCafeFeverSettings
{
    [SerializeField, Min(0f)] private float _duration;
    [SerializeField, Min(0)] private int _chargeBonusPercent;
    [SerializeField, Min(0)] private int _cupSpeedBonusPercent;
    [SerializeField, Min(0f)] private float _intervalReduction;

    public float Duration => _duration;
    public int ChargeBonusPercent => _chargeBonusPercent;
    public int CupSpeedBonusPercent => _cupSpeedBonusPercent;
    public float IntervalReduction => _intervalReduction;
}
