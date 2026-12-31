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
        bool show = visible && !IsOpen;
        if (_prompt.gameObject.activeSelf != show)
        {
            if (show) transform.SetAsLastSibling();
            _prompt.gameObject.SetActive(show);
        }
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
                string reward = UnlockName(content);
                if (CGameManager.Instance.ServingFriend?.UnlockContent == content)
                    reward += " + " + CLocale.Get("ui.guestdialogue.auto_serve", "서빙 알바");
                label.text = string.Format(CLocale.Get("ui.guestdialogue.unlocked_0", "{0} 해금!"), reward);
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
            case EFriendUnlockContent.FriendNotebook: return CLocale.Get("ui.guestdialogue.friend_notebook", "친구 노트");
            case EFriendUnlockContent.AchievementBoard: return CLocale.Get("ui.guestdialogue.caf_stamp_board", "카페 도장판");
            case EFriendUnlockContent.ChangeBgm: return CLocale.Get("ui.guestdialogue.change_bgm", "BGM 변경");
            case EFriendUnlockContent.Piano: return CLocale.Get("ui.guestdialogue.piano_performance", "피아노 연주");
            case EFriendUnlockContent.Violin: return CLocale.Get("ui.guestdialogue.violin_performance", "바이올린 연주");
            case EFriendUnlockContent.Bass: return CLocale.Get("ui.guestdialogue.bass_performance", "베이스 연주");
            case EFriendUnlockContent.Saxophone: return CLocale.Get("ui.guestdialogue.saxophone_performance", "색소폰 연주");
            case EFriendUnlockContent.TrickCafe: return CLocale.Get("ui.trickcafe.trick_cafe", "묘기카페");
            default: return "";
        }
    }

    private void RefreshLine()
    {
        _speaker.text = _session.Speaker;
        _line.text = _session.Line;
        _advanceLabel.text = _session.IsLastLine ? CLocale.Get("ui.guestdialogue.finish", "마치기") : CLocale.Get("ui.guestdialogue.next", "다음 ›");
    }
}
