using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EBusinessState
{
    Closed,
    Open,
}

public class CGameManager : MonoBehaviour
{
    public const int OrderGoal = 10;
    public const int StartingBalance = 100;

    [SerializeField] private EMachineAvailable _availableMachine = EMachineAvailable.None;
    private HashSet<CDrinkSO> _dailyMenu;

    public static CGameManager Instance { get; private set; }
    public EBusinessState BusinessState { get; private set; }
    public int ServedOrders { get; private set; }
    public int DailyRevenue { get; private set; }
    public int Balance { get; private set; } = StartingBalance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    private void Start()
    {
        // 테스트용이라 시작할 때 기본 기계랑 업그레이드 플래그를 전부 켜둠
        _availableMachine = EMachineAvailable.Coffee | EMachineAvailable.Water | EMachineAvailable.Milk
            | EMachineAvailable.Chocolate | EMachineAvailable.WhippedCream | EMachineAvailable.Matcha
            | EMachineAvailable.Tea | EMachineAvailable.Syrup
            | EMachineAvailable.SparklingWater | EMachineAvailable.SteamedMilk;
    }

    public bool IsMachineAvailable(EMachineAvailable machine)
    {
        return (_availableMachine & machine) == machine;
    }

    public bool IsDrinkOnDailyMenu(CDrinkSO drink) => _dailyMenu == null || _dailyMenu.Contains(drink);

    public bool TryOpenBusiness(IReadOnlyCollection<CDrinkSO> menu = null)
    {
        if (BusinessState == EBusinessState.Open || (menu != null && menu.Count == 0)) return false;

        _dailyMenu = menu != null ? new HashSet<CDrinkSO>(menu) : null;

        ServedOrders = 0;
        DailyRevenue = 0;
        BusinessState = EBusinessState.Open;
        return true;
    }

    public void RecordServedOrder(int sellPrice)
    {
        if (BusinessState != EBusinessState.Open) return;

        int reward = Mathf.Max(0, sellPrice);
        DailyRevenue += reward;
        Balance += reward;
        ServedOrders++;
        if (ServedOrders >= OrderGoal) CloseBusiness();
    }

    public void CloseBusiness()
    {
        BusinessState = EBusinessState.Closed;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
