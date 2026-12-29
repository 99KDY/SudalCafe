using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카페의 영업 흐름 및 UI와 묘기카페 시스템을 연결하는 인터페이스.
/// UI가 아닌 묘기카페 시스템에서 구현하여 등록한다.
/// </summary>
public interface ITrickCafeIntegration
{
    bool IsUnlocked { get; }
    IReadOnlyList<CTrickCafeStageView> Stages { get; }

    // 잠겨 있거나 존재하지 않거나 현재 도전할 수 없는 스테이지는 false를 반환한다.
    bool CanSelectStage(string stageId);
    IReadOnlyList<CDrinkSO> GetAllowedStageDrinks(string stageId);
    bool AllowsSpecialGuests(string stageId);

    // 묘기카페 영업이 확정될 때 하루에 한 번 호출한다. 일반 영업에서는 호출하지 않는다.
    void BeginDay(string stageId);

    // 해당 영업에만 적용된 효과를 모두 제거한다. 여러 번 호출해도 안전해야 한다.
    void EndDay();
}

/// <summary>스테이지 선택 UI에서 사용하는 읽기 전용 다국어 표시 데이터.</summary>
public sealed class CTrickCafeStageView
{
    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public string GimmickDescription { get; }
    public string MenuDescription { get; }
    public bool ExcludeSpecialGuests { get; }
    public bool IsUnlocked { get; }
    public Sprite Icon { get; }
    public Sprite Preview { get; }
    public bool IsCleared { get; }
    public string GoalDescription { get; }
    public string UnlockDescription { get; }

    public CTrickCafeStageView(string id, string name, string description, bool isUnlocked,
        Sprite icon = null, Sprite preview = null, bool isCleared = false,
        string goalDescription = null, string unlockDescription = null, string gimmickDescription = null,
        string menuDescription = null, bool excludeSpecialGuests = false)
    {
        Id = id;
        Name = name;
        Description = description;
        GimmickDescription = gimmickDescription;
        MenuDescription = menuDescription;
        ExcludeSpecialGuests = excludeSpecialGuests;
        IsUnlocked = isUnlocked;
        Icon = icon;
        Preview = preview;
        IsCleared = isCleared;
        GoalDescription = goalDescription;
        UnlockDescription = unlockDescription;
    }
}
