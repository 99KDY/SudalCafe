using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal sealed class CCafeGuestDialogueUI : MonoBehaviour
{
    [SerializeField] private Button _prompt;
    [SerializeField] private GameObject _notice;
    [SerializeField] private GameObject _overlay;
    [SerializeField] private Button _cancel, _advance;
    [SerializeField] private TextMeshProUGUI _speaker, _line, _advanceLabel;
    [SerializeField] private Image _nameplate;
    [SerializeField] private Color _neutralNameplate, _sodamNameplate, _boriNameplate;

    private readonly CAfterHoursDialogueSession _session = new CAfterHoursDialogueSession();
    private float _noticeUntil;

    public bool IsOpen => _session.IsDialogueOpen;
    public bool IsPromptVisible => _prompt.gameObject.activeSelf;

    public void Bind(UnityAction talk)
    {
        _prompt.onClick.AddListener(talk);
        _cancel.onClick.AddListener(Cancel);
        _advance.onClick.AddListener(Advance);
        _overlay.SetActive(false);
        ShowPrompt(false);
    }

    public void ShowPrompt(bool visible)
    {
        if (_prompt == null) return;
        _prompt.gameObject.SetActive(visible && !IsOpen);
        _notice.SetActive(Time.unscaledTime < _noticeUntil);
    }

    public bool TryOpen(CCustomer guest, bool afterHours)
    {
        if (!_session.TryBeginDialogue(guest, afterHours)) return false;
        _nameplate.color = guest.CustomerData.CustomerID switch
        {
            51 => _sodamNameplate,
            52 => _boriNameplate,
            _ => _neutralNameplate
        };
        transform.SetAsLastSibling();
        _overlay.SetActive(true);
        ShowPrompt(false);
        RefreshLine();
        return true;
    }

    public void Cancel()
    {
        _session.CancelDialogue();
        if (_overlay != null) _overlay.SetActive(false);
        ShowPrompt(false);
    }

    private void Advance()
    {
        bool notebookWasUnlocked = CGameManager.Instance?.IsFriendNotebookUnlocked == true;
        _session.Advance();
        if (IsOpen)
        {
            RefreshLine();
            return;
        }
        if (!notebookWasUnlocked && CGameManager.Instance?.IsFriendNotebookUnlocked == true)
            _noticeUntil = Time.unscaledTime + 3f;
        Cancel();
    }

    private void RefreshLine()
    {
        _speaker.text = _session.Speaker;
        _line.text = _session.Line;
        _advanceLabel.text = _session.IsLastLine ? "마치기" : "다음 ›";
    }
}
