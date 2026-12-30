using System;
using System.Collections.Generic;
using UnityEngine;

public enum ECafeUnlock
{
    None = 0, Water = 1, Milk = 2, Furniture = 3, WhippedCream = 4, Shop = 5,
    Chocolate = 6, MatchaAndSteam = 7, SparklingAndTea = 8, IcedTea = 9, FruitJuicer = 10
}

[CreateAssetMenu(fileName = "CafeProgression", menuName = "Sudalcafe/Cafe Progression")]
public sealed class CCafeProgressionSO : ScriptableObject
{
    public const string ResourcePath = "SODatas/CafeProgression";

    [Serializable]
    private struct Day
    {
        [Tooltip("낮에 순서대로 서빙할 필수 주문")] public CDrinkSO[] Orders;
        [Tooltip("필수 주문을 일반 손님 순번과 별도로 진행")] public bool SeparateOrders;
        [Tooltip("마감 후 해금 안내")] public ECafeUnlock Night;
        [Tooltip("마감 후 추가되는 기계와 강화 모드")] public EMachineAvailable Machines;
        [NonSerialized] public EMachineAvailable Available;
    }

    [Tooltip("인덱스가 일차입니다. 0은 첫 영업 전 밤입니다.")]
    [SerializeField] private Day[] _days = Array.Empty<Day>();

    private readonly Dictionary<ECafeUnlock, int> _nights = new Dictionary<ECafeUnlock, int>();
    public int LastTutorialDay { get; private set; }
    public int LastUnlockNight { get; private set; }
    public bool IsReady { get; private set; }

    private void OnEnable() => Refresh();
    private void OnValidate() => Refresh();

    // 매 프레임 해금 내역을 다시 합산하지 않는다.
    private void Refresh()
    {
        IsReady = false;
        LastTutorialDay = LastUnlockNight = 0;
        _nights.Clear();
        EMachineAvailable available = EMachineAvailable.None;
        for (int i = 0; i < _days.Length; i++)
        {
            available |= _days[i].Machines;
            _days[i].Available = available;
            if (_days[i].Night != ECafeUnlock.None)
            {
                if (!_nights.TryAdd(_days[i].Night, i)) return;
                LastUnlockNight = i;
            }
            if (_days[i].Orders == null) continue;
            foreach (CDrinkSO drink in _days[i].Orders)
            {
                if (drink == null) return;
                LastTutorialDay = i;
            }
        }
        IsReady = LastTutorialDay > 0 && _days[0].Available != EMachineAvailable.None
            && _nights.Count == Enum.GetValues(typeof(ECafeUnlock)).Length - 1;
    }

    public EMachineAvailable MachinesAfter(int completedDays)
        => IsReady ? _days[Mathf.Clamp(completedDays, 0, _days.Length - 1)].Available : EMachineAvailable.None;

    public bool HasSeparateOrders(int day)
        => day > 0 && day < _days.Length && _days[day].SeparateOrders;

    public IReadOnlyList<CDrinkSO> OrdersFor(int day)
        => day > 0 && day < _days.Length && _days[day].Orders != null ? _days[day].Orders : Array.Empty<CDrinkSO>();

    public ECafeUnlock UnlockFor(int night)
        => night > 0 && night < _days.Length ? _days[night].Night : ECafeUnlock.None;

    public int NightOf(ECafeUnlock unlock)
        => _nights.TryGetValue(unlock, out int night) ? night : int.MaxValue;
}
