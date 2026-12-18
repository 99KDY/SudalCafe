using System.Collections.Generic;

/// <summary>한 번의 마감에서 남은 손님과 진행 중인 대화를 관리합니다.</summary>
/// <remarks>마감 때 만든 손님 목록을 전달하고, 실제 다음 영업 시작 때만 Clear를 호출합니다.</remarks>
public sealed class CAfterHoursDialogueSession
{
    private readonly List<CCustomer> _guests = new List<CCustomer>();
    private CCustomer _activeCustomer;

    public IReadOnlyList<CCustomer> Guests => _guests;
    public bool IsDialogueOpen => _activeCustomer != null;

    public void Begin(IEnumerable<CCustomer> guests)
    {
        Clear();
        if (guests == null) return;

        _guests.AddRange(guests);
    }

    /// <summary>마감 목록에 있는 손님의 첫 대사 또는 반복 대사를 엽니다.</summary>
    /// <remarks>대화가 진행 중이거나 대상과 유효한 대사가 없으면 false입니다. 조회만으로 첫 대화 완료를 기록하지 않습니다.</remarks>
    public bool TryBeginDialogue(int customerId, out string dialogue)
    {
        // TODO: 마감 목록에서 ID로 손님을 찾고 기존 TryGetAfterHoursDialogue를 사용해 주세요.
        // 대사를 성공적으로 열었을 때만 그 손님을 진행 중인 대상으로 보관해 주세요.
        dialogue = null;

        if (_activeCustomer != null) return false;      // 대화가 진행 중이면 새 대화를 열 수 없음

        if (customerId <= 0) return false;              // 0 이하 ID - 손님이 마감 목록에 없는 경우(무시)

        foreach (CCustomer customer in _guests)         // 손님 목록에서 번호가 같은 손님 찾기
        {
            if (customer == null || customer.CustomerData == null) continue;    // 손님 / 손님데이터 없으면 다시

            if (customer.CustomerData.CustomerID != customerId) continue;       // ID 다르면 다시

            string selectedDialogue;                                            // 선택된 대화(대사)사용

            if (!customer.TryGetAfterHoursDialogue(out selectedDialogue)) return false;     // 대사 있으면 아래로 이동 / 없으면 종료

            _activeCustomer = customer;     // 대화 중인 손님 저장
            dialogue = selectedDialogue;    // 대사
            return true;
        }

        return false;
    }

    /// <summary>화면에서 대화를 끝까지 읽었을 때 해당 손님의 첫 대화 완료를 기록합니다.</summary>
    /// <remarks>진행 중인 대상이 없거나 ID가 다르면 무시합니다. 같은 완료 요청을 두 번 처리하지 않습니다.</remarks>
    public bool TryCompleteDialogue(int customerId)
    {
        // TODO: 진행 중인 손님 ID를 확인하고 CompleteAfterHoursDialogue를 호출해 주세요.
        // 완료 후에는 진행 중인 대화를 비워 주세요. 닫기/취소는 CancelDialogue를 사용합니다.
        
        if (_activeCustomer == null || _activeCustomer.CustomerData == null) return false;      // 대화중 손님X / 데이터 X

        if (_activeCustomer.CustomerData.CustomerID != customerId) return false;                // 대사 잘못 저장되지 않도록 번호 확인

        _activeCustomer.CompleteAfterHoursDialogue();                                           // 대화 완료(저장)확인 된것을 손님 기록에 저장

        CancelDialogue();                                                                       // 대화 종료 → 대상(손님기록) 비움
        
        return true;
    }

    public void CancelDialogue()
    {
        _activeCustomer = null;
    }

    public void Clear()
    {
        CancelDialogue();
        _guests.Clear();
    }
}
