using System.Collections.Generic;
using UnityEngine;

internal static class CCustomerProgressStore
{
    private static readonly Dictionary<int, CustomerSaveData> ProgressByCustomerId = new Dictionary<int, CustomerSaveData>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSession() => ProgressByCustomerId.Clear();

    public static List<CustomerSaveData> Capture()
    {
        var customers = new List<CustomerSaveData>(ProgressByCustomerId.Count);
        foreach (CustomerSaveData customer in ProgressByCustomerId.Values)
            customers.Add(customer.CopyFor(customer.customerId));
        return customers;
    }

    public static void Restore(List<CustomerSaveData> customers)
    {
        ClearSession();
        foreach (CustomerSaveData customer in customers)
        {
            if (customer.customerId == 59) continue;
            ProgressByCustomerId[customer.customerId] = customer.CopyFor(customer.customerId);
        }

        // 새 ID의 기록이 있으면 이전 ID의 기록보다 우선한다.
        foreach (CustomerSaveData customer in customers)
        {
            // IDs 56–58 now belong to active special friends; never remap their records.
            if (customer.customerId != 59) continue;
            int newId = customer.customerId - 45;
            if (!ProgressByCustomerId.ContainsKey(newId))
                ProgressByCustomerId.Add(newId, customer.CopyFor(newId));
        }
    }

    private static CustomerSaveData Find(int id) =>
        ProgressByCustomerId.TryGetValue(id, out CustomerSaveData progress) ? progress : null;

    private static CustomerSaveData GetOrCreate(int id)
    {
        if (!ProgressByCustomerId.TryGetValue(id, out CustomerSaveData progress))
        {
            progress = new CustomerSaveData { customerId = id };
            ProgressByCustomerId.Add(id, progress);
        }
        return progress;
    }

    public static double GetAffinity(int id)
    {
        CustomerSaveData progress = Find(id);
        return (progress?.affinity ?? 0) + (progress?.affinityHalf == true ? 0.5 : 0.0);
    }

    public static void IncreaseAffinity(int id, double amount, int maximum = int.MaxValue)
    {
        if (id <= 0) return;
        double affinity = GetAffinity(id);
        if (affinity >= maximum) return;

        // 0.5 단위만 필요하므로 기존 정수 필드를 보존하고 반 칸만 따로 저장한다.
        double next = System.Math.Min(maximum, affinity + amount);
        CustomerSaveData progress = GetOrCreate(id);
        progress.affinity = (int)next;
        progress.affinityHalf = next > progress.affinity;
    }

    public static int GetServedCount(int customerId, int drinkId)
    {
        var counts = Find(customerId)?.servedDrinkCounts;
        return counts != null && counts.TryGetValue(drinkId, out int count) ? count : 0;
    }

    public static void RecordServedDrink(int customerId, int drinkId)
    {
        if (customerId <= 0 || drinkId < 0) return;
        CustomerSaveData progress = GetOrCreate(customerId);
        if (progress.servedDrinkCounts == null) progress.servedDrinkCounts = new Dictionary<int, int>();
        int count = GetServedCount(customerId, drinkId);
        if (count < int.MaxValue) progress.servedDrinkCounts[drinkId] = count + 1;
    }

    public static bool IsRegular(int id) => Find(id)?.isRegular == true;
    public static void MarkRegular(int id) => GetOrCreate(id).isRegular = true;
    public static bool HasSeenFirstAfterHoursDialogue(int id) => Find(id)?.firstDialogueSeen == true;
    public static bool HasSeenRegularFirstDialogue(int id) => Find(id)?.regularFirstDialogueSeen == true;
    public static bool HasSeenFirstPerformanceDialogue(int id) => Find(id)?.firstPerformanceDialogueSeen == true;

    public static void CompleteDialogue(int id, EGuestDialogueCompletion completion)
    {
        if (id <= 0 || completion == EGuestDialogueCompletion.None) return;
        CustomerSaveData progress = GetOrCreate(id);
        switch (completion)
        {
            case EGuestDialogueCompletion.LegacyFirst: progress.firstDialogueSeen = true; break;
            case EGuestDialogueCompletion.RegularFirst:
                progress.regularFirstDialogueSeen = true;
                CGameManager.Instance?.RefreshFriendContentUnlocks();
                break;
            case EGuestDialogueCompletion.FirstPerformance: progress.firstPerformanceDialogueSeen = true; break;
        }
        CGameManager.Instance?.SaveCheckpoint();
    }
}
