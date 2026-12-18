using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CMachineManageMenu : MonoBehaviour
{
    [SerializeField] private RectTransform _panel;
    [SerializeField] private GameObject _actions;
    [SerializeField] private GameObject _feedbackPanel;
    [SerializeField] private TextMeshProUGUI _feedback;
    [SerializeField] private Image _sellBackground;
    [SerializeField] private Image _upgradeBackground;
    [SerializeField] private Image _upgradeIcon;
    [SerializeField] private TextMeshProUGUI _upgradeLabel;

    private static readonly Color NormalColor = new Color32(32, 57, 61, 248);
    private static readonly Color SelectedColor = new Color32(127, 84, 43, 255);
    private static readonly Color DisabledColor = new Color32(39, 47, 51, 245);
    private static readonly Color LabelColor = new Color32(255, 240, 214, 255);
    private static readonly Color DisabledLabelColor = new Color32(189, 191, 188, 255);

    public void SetPosition(Rect screenRect)
    {
        // 화면 위치는 좌측 상단 기준이고 Canvas의 Y축은 위쪽이 양수다.
        _panel.anchoredPosition = new Vector2(screenRect.x, -screenRect.y);
        _panel.sizeDelta = screenRect.size;
    }

    public void ShowActions(bool sellSelected, bool upgradeSelected, bool canUpgrade, bool isUpgraded,
        bool hasUpgrade, bool canAfford)
    {
        bool available = canUpgrade && canAfford;
        _sellBackground.color = sellSelected ? SelectedColor : NormalColor;
        _upgradeBackground.color = available
            ? (upgradeSelected ? SelectedColor : NormalColor)
            : DisabledColor;
        _upgradeIcon.color = available ? Color.white : new Color(1f, 1f, 1f, 0.75f);
        _upgradeLabel.color = available ? LabelColor : DisabledLabelColor;
        if (canUpgrade) _upgradeLabel.text = canAfford
            ? $"강화 {CGameManager.MachineUpgradePrice} G →"
            : $"부족 · {CGameManager.MachineUpgradePrice} G";
        else if (isUpgraded) _upgradeLabel.text = "강화 완료";
        else _upgradeLabel.text = hasUpgrade ? "업그레이드 불가" : "업그레이드 없음";

        _feedbackPanel.SetActive(false);
        _actions.SetActive(true);
    }

    public void ShowFeedback(string message)
    {
        _feedback.text = message;
        _actions.SetActive(false);
        _feedbackPanel.SetActive(true);
    }

    public void Hide()
    {
        _actions.SetActive(false);
        _feedbackPanel.SetActive(false);
    }
}
