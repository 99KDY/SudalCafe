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
        _nameplate.color = guest.CustomerData.MainColor;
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
        EFriendUnlockContent content = _session.UnlockContent;
        bool wasUnlocked = CGameManager.Instance?.IsFriendContentUnlocked(content) == true;
        _session.Advance();
        if (IsOpen)
        {
            RefreshLine();
            return;
        }
        if (!wasUnlocked && CGameManager.Instance?.IsFriendContentUnlocked(content) == true)
        {
            var label = _notice?.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = UnlockName(content) + " 해금!";
                label.enableAutoSizing = true;
            }
            _noticeUntil = Time.unscaledTime + 3f;
        }
        Cancel();
    }

    private static string UnlockName(EFriendUnlockContent content)
    {
        switch (content)
        {
            case EFriendUnlockContent.FriendNotebook: return "친구 노트";
            case EFriendUnlockContent.AchievementBoard: return "카페 도장판";
            case EFriendUnlockContent.ChangeBgm: return "BGM 변경";
            case EFriendUnlockContent.Piano: return "피아노 연주";
            case EFriendUnlockContent.Violin: return "바이올린 연주";
            case EFriendUnlockContent.Bass: return "베이스 연주";
            case EFriendUnlockContent.Saxophone: return "색소폰 연주";
            default: return "";
        }
    }

    private void RefreshLine()
    {
        _speaker.text = _session.Speaker;
        _line.text = _session.Line;
        _advanceLabel.text = _session.IsLastLine ? "마치기" : "다음 ›";
    }
}
