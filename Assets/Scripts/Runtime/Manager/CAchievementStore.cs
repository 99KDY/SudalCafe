using System;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum EManufactureAchievement
{
    None = 0, FirstMinimumBounce = 1 << 0, MinimumBounce20 = 1 << 1,
    ThreeBounces = 1 << 2, Whipped10 = 1 << 3, Drinks10 = 1 << 4, Drinks27 = 1 << 5,
    All = FirstMinimumBounce | MinimumBounce20 | ThreeBounces | Whipped10 | Drinks10 | Drinks27
}

[Flags]
public enum EBusinessAchievement
{
    None = 0, FirstServe = 1 << 0, Daily10 = 1 << 1, FirstFever = 1 << 2,
    Serve50 = 1 << 3, Revenue1000 = 1 << 4, Close10 = 1 << 5,
    All = FirstServe | Daily10 | FirstFever | Serve50 | Revenue1000 | Close10
}

[Flags]
public enum EMemoryAchievement
{
    None = 0, FirstTalk = 1 << 0, FirstFurniture = 1 << 1, FirstMaxAffinity = 1 << 2,
    AllFavoriteDrinks = 1 << 3, Ensemble = 1 << 4, AllMaxAffinity = 1 << 5,
    All = FirstTalk | FirstFurniture | FirstMaxAffinity | AllFavoriteDrinks | Ensemble | AllMaxAffinity
}

[Serializable]
public sealed class CAchievementSaveData
{
    public EManufactureAchievement manufacture;
    public EBusinessAchievement business;
    public EMemoryAchievement memories;
    public int minimumBounceCount, highestBounce, whippedCount, totalServed, bestDayServed;
    public long totalRevenue;
    public List<int> manufacturedDrinks = new List<int>();
}

internal sealed class CAchievementStore
{
    internal const int StampsPerCategory = 6;
    private CAchievementSaveData _data = new CAchievementSaveData();
    private readonly HashSet<int> _drinks = new HashSet<int>();
    private CCustomerSO[] _friends;
    private int _maxAffinityFriends, _favoriteDrinkFriends, _closedDays;
    public int Revision { get; private set; }

    public bool ManufactureComplete => (_data.manufacture & EManufactureAchievement.All) == EManufactureAchievement.All;
    public bool BusinessComplete => (_data.business & EBusinessAchievement.All) == EBusinessAchievement.All;
    public bool MemoriesComplete => (_data.memories & EMemoryAchievement.All) == EMemoryAchievement.All;
    public bool EnsembleComplete => (_data.memories & EMemoryAchievement.Ensemble) != 0;

    public void Restore(CAchievementSaveData saved, int days, bool installedFurniture)
    {
        _data = saved ?? new CAchievementSaveData();
        _drinks.Clear();
        if (_data.manufacturedDrinks != null)
            foreach (int id in _data.manufacturedDrinks)
                if (id >= 0) _drinks.Add(id);
        _data.minimumBounceCount = Mathf.Max(0, _data.minimumBounceCount);
        _data.highestBounce = Mathf.Max(0, _data.highestBounce);
        _data.whippedCount = Mathf.Max(0, _data.whippedCount);
        _data.totalServed = Mathf.Max(0, _data.totalServed);
        _data.bestDayServed = Mathf.Max(0, _data.bestDayServed);
        _data.totalRevenue = Math.Max(0L, _data.totalRevenue);
        // Keep completed flags; recover milestones that older saves actually record.
        _closedDays = Mathf.Max(0, days);
        if (installedFurniture) _data.memories |= EMemoryAchievement.FirstFurniture;
        RefreshFriends();
        Evaluate();
    }

    public CAchievementSaveData Capture()
    {
        return new CAchievementSaveData
        {
            manufacture = _data.manufacture, business = _data.business, memories = _data.memories,
            minimumBounceCount = _data.minimumBounceCount, highestBounce = _data.highestBounce,
            whippedCount = _data.whippedCount, totalServed = _data.totalServed,
            bestDayServed = _data.bestDayServed, totalRevenue = _data.totalRevenue,
            manufacturedDrinks = new List<int>(_drinks)
        };
    }

    private static int Inc(int value) => value == int.MaxValue ? value : value + 1;

    public void RecordManufacture(CDrinkSO drink, int bounceCount, bool firstFinishOfShot)
    {
        if (drink == null || drink.Id < 0) return;
        _drinks.Add(drink.Id);
        if (firstFinishOfShot)
        {
            if (drink.IsMinimumBounce(bounceCount)) _data.minimumBounceCount = Inc(_data.minimumBounceCount);
            _data.highestBounce = Mathf.Max(_data.highestBounce, bounceCount);
        }
        var toppings = drink.FinishingIngredients;
        if (toppings != null)
            foreach (CIngredientSO topping in toppings)
                if (topping != null && topping.Id == 6) { _data.whippedCount = Inc(_data.whippedCount); break; }
        Evaluate();
    }

    public void RecordServe(int gold, int dailyServed)
    {
        _data.totalServed = Inc(_data.totalServed);
        _data.bestDayServed = Mathf.Max(_data.bestDayServed, dailyServed);
        _data.totalRevenue = Math.Min(long.MaxValue - Math.Max(0, gold), _data.totalRevenue) + Math.Max(0, gold);
        Evaluate();
    }

    public void RecordFever() { _data.business |= EBusinessAchievement.FirstFever; Revision++; }
    public void RecordDay(int days) { _closedDays = Mathf.Max(_closedDays, days); Evaluate(); }
    public void RecordFurniture() { _data.memories |= EMemoryAchievement.FirstFurniture; Revision++; }
    public void RecordTalk() { _data.memories |= EMemoryAchievement.FirstTalk; Revision++; }
    public void RecordEnsemble() { _data.memories |= EMemoryAchievement.Ensemble; Revision++; }

    public void RefreshFriends()
    {
        if (_friends == null)
        {
            var active = new List<CCustomerSO>();
            foreach (CCustomerSO friend in Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO"))
                if (friend.IsSpecialCustomer && friend.CustomerID > 0) active.Add(friend);
            _friends = active.ToArray();
        }
        _maxAffinityFriends = _favoriteDrinkFriends = 0;
        foreach (CCustomerSO friend in _friends)
        {
            int id = friend.CustomerID;
            if (CCustomerProgressStore.GetAffinity(id) >= friend.RequiredAffinity) _maxAffinityFriends++;
            if (CCustomerProgressStore.HasSeenFirstAfterHoursDialogue(id)
                || CCustomerProgressStore.HasSeenRegularFirstDialogue(id)
                || CCustomerProgressStore.HasSeenFirstPerformanceDialogue(id))
                _data.memories |= EMemoryAchievement.FirstTalk;
            foreach (CustomerDialogueData order in friend.Orders)
                if (order?.CustomerOrder != null && CCustomerProgressStore.GetServedCount(id, order.CustomerOrder.Id) > 0)
                { _favoriteDrinkFriends++; break; }
        }
        Evaluate();
    }

    // 업적 판정과 도장판의 공통 목표
    private const int MinimumBounceTarget = 20;
    private const int BounceTarget = 3;
    private const int WhippedTarget = 10;
    private const int DrinkTarget = 10;
    private const int AllDrinksTarget = 27;
    private const int DailyServeTarget = 10;
    private const int TotalServeTarget = 50;
    private const int RevenueTarget = 1000;
    private const int CloseTarget = 10;
    private const int FriendsTarget = 8;
    private static readonly int[,] Targets =
    {
        { 1, MinimumBounceTarget, BounceTarget, WhippedTarget, DrinkTarget, AllDrinksTarget },
        { 1, DailyServeTarget, 1, TotalServeTarget, RevenueTarget, CloseTarget },
        { 1, 1, 1, FriendsTarget, 1, FriendsTarget }
    };

    internal static int GetTarget(int category, int index) => Targets[category, index];

    private void Evaluate()
    {
        if (_data.minimumBounceCount >= 1) _data.manufacture |= EManufactureAchievement.FirstMinimumBounce;
        if (_data.minimumBounceCount >= MinimumBounceTarget) _data.manufacture |= EManufactureAchievement.MinimumBounce20;
        if (_data.highestBounce >= BounceTarget) _data.manufacture |= EManufactureAchievement.ThreeBounces;
        if (_data.whippedCount >= WhippedTarget) _data.manufacture |= EManufactureAchievement.Whipped10;
        if (_drinks.Count >= DrinkTarget) _data.manufacture |= EManufactureAchievement.Drinks10;
        // The initial catalog has 27 recipes. Keep the achieved bit if the catalog expands.
        if (_drinks.Count >= AllDrinksTarget) _data.manufacture |= EManufactureAchievement.Drinks27;
        if (_data.totalServed >= 1) _data.business |= EBusinessAchievement.FirstServe;
        if (_data.bestDayServed >= DailyServeTarget) _data.business |= EBusinessAchievement.Daily10;
        if (_data.totalServed >= TotalServeTarget) _data.business |= EBusinessAchievement.Serve50;
        if (_data.totalRevenue >= RevenueTarget) _data.business |= EBusinessAchievement.Revenue1000;
        if (_closedDays >= CloseTarget) _data.business |= EBusinessAchievement.Close10;
        if (_maxAffinityFriends >= 1) _data.memories |= EMemoryAchievement.FirstMaxAffinity;
        if (_favoriteDrinkFriends >= FriendsTarget) _data.memories |= EMemoryAchievement.AllFavoriteDrinks;
        if (_maxAffinityFriends >= FriendsTarget) _data.memories |= EMemoryAchievement.AllMaxAffinity;
        Revision++;
    }

    private int Flags(int category) => category == 0 ? (int)_data.manufacture
        : category == 1 ? (int)_data.business : (int)_data.memories;
    public bool IsComplete(int category, int index) => (Flags(category) & (1 << index)) != 0;
    public int CompletedCount(int category)
    {
        int count = 0;
        for (int i = 0; i < StampsPerCategory; i++) if (IsComplete(category, i)) count++;
        return count;
    }

    public long Progress(int category, int index)
    {
        if (category == 0)
        {
            switch (index)
            {
                case 0: case 1: return _data.minimumBounceCount;
                case 2: return _data.highestBounce;
                case 3: return _data.whippedCount;
                default: return _drinks.Count;
            }
        }
        if (category == 1)
        {
            switch (index)
            {
                case 0: case 3: return _data.totalServed;
                case 1: return _data.bestDayServed;
                case 4: return _data.totalRevenue;
                case 5: return _closedDays;
                default: return IsComplete(category, index) ? 1 : 0;
            }
        }
        if (index == 2 || index == 5) return _maxAffinityFriends;
        if (index == 3) return _favoriteDrinkFriends;
        return IsComplete(category, index) ? 1 : 0;
    }
}
