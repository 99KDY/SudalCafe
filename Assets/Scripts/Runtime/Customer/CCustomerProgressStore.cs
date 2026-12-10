using System.Collections.Generic;
using UnityEngine;

internal static class CCustomerProgressStore
{
    // 손님을 다시 만들어도 같은 ID면 진행 기록을 가져옴. JSON 저장은 나중에 연결.
    private static readonly Dictionary<int, int> AffinityByCustomerId = new Dictionary<int, int>();
    private static readonly HashSet<int> FirstAfterHoursDialogueSeenByCustomerId = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSession()
    {
        AffinityByCustomerId.Clear();
        FirstAfterHoursDialogueSeenByCustomerId.Clear();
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
        FirstAfterHoursDialogueSeenByCustomerId.Add(customerId);
    }

    public static void IncreaseAffinity(int customerId)
    {
        if (customerId <= 0) return;

        int affinity = GetAffinity(customerId);
        if (affinity == int.MaxValue) return;

        AffinityByCustomerId[customerId] = affinity + 1;
    }
}
