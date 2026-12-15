using System.Collections.Generic;
using UnityEngine;

internal static class CCustomerProgressStore
{
    // 손님을 다시 만들어도 같은 ID면 진행 기록을 가져옴.
    private static readonly Dictionary<int, int> AffinityByCustomerId = new Dictionary<int, int>();
    private static readonly HashSet<int> FirstAfterHoursDialogueSeenByCustomerId = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSession()
    {
        AffinityByCustomerId.Clear();
        FirstAfterHoursDialogueSeenByCustomerId.Clear();
    }

    public static List<CustomerSaveData> Capture()
    {
        var ids = new HashSet<int>(AffinityByCustomerId.Keys);
        ids.UnionWith(FirstAfterHoursDialogueSeenByCustomerId);
        var customers = new List<CustomerSaveData>();
        foreach (int id in ids)
        {
            customers.Add(new CustomerSaveData
            {
                customerId = id,
                affinity = GetAffinity(id),
                firstDialogueSeen = HasSeenFirstAfterHoursDialogue(id)
            });
        }
        return customers;
    }

    public static void Restore(List<CustomerSaveData> customers)
    {
        ClearSession();
        foreach (CustomerSaveData customer in customers)
        {
            AffinityByCustomerId[customer.customerId] = customer.affinity;
            if (customer.firstDialogueSeen) FirstAfterHoursDialogueSeenByCustomerId.Add(customer.customerId);
        }
    }

    public static int GetAffinity(int customerId)
    {
        if (customerId <= 0) return 0;

        return AffinityByCustomerId.TryGetValue(customerId, out int affinity) ? affinity : 0;
    }

    public static bool HasSeenFirstAfterHoursDialogue(int customerId)
    {
        return FirstAfterHoursDialogueSeenByCustomerId.Contains(customerId);
    }

    public static void MarkFirstAfterHoursDialogueSeen(int customerId)
    {
        if (customerId <= 0) return;
        if (FirstAfterHoursDialogueSeenByCustomerId.Add(customerId))
            CGameManager.Instance?.SaveCheckpoint();
    }

    public static void IncreaseAffinity(int customerId)
    {
        if (customerId <= 0) return;

        int affinity = GetAffinity(customerId);
        if (affinity == int.MaxValue) return;

        AffinityByCustomerId[customerId] = affinity + 1;
    }
}
