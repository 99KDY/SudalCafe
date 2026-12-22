using System.Collections.Generic;

public sealed class CAfterHoursDialogueSession
{
    private readonly List<string> _lines = new List<string>();
    private CCustomer _activeCustomer;
    private EGuestDialogueCompletion _completion;
    private int _lineIndex;

    public bool IsDialogueOpen => _activeCustomer != null;
    public string Speaker => _activeCustomer != null ? _activeCustomer.CustomerData.CustomerName : "";
    internal EFriendUnlockContent UnlockContent => _activeCustomer?.CustomerData?.UnlockContent ?? EFriendUnlockContent.None;
    public string Line => IsDialogueOpen ? _lines[_lineIndex] : "";
    public bool IsLastLine => IsDialogueOpen && _lineIndex == _lines.Count - 1;

    public bool TryBeginDialogue(CCustomer customer, bool afterHours)
    {
        if (IsDialogueOpen || customer == null || !customer.TryGetDialogue(afterHours, _lines, out _completion)) return false;
        _activeCustomer = customer;
        _activeCustomer.IsTalking = true;
        _lineIndex = 0;
        return true;
    }

    public void Advance()
    {
        if (!IsDialogueOpen) return;
        if (!IsLastLine)
        {
            _lineIndex++;
            return;
        }

        CCustomer customer = _activeCustomer;
        EGuestDialogueCompletion completion = _completion;
        CancelDialogue();
        customer.CompleteDialogue(completion);
    }

    public void CancelDialogue()
    {
        if (_activeCustomer != null) _activeCustomer.IsTalking = false;
        _activeCustomer = null;
        _lines.Clear();
    }
}
