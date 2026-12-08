using UnityEngine;
using UnityEngine.UI;

public class CCafeBusinessUI : MonoBehaviour
{
    [SerializeField] private GameObject _openPanel;
    [SerializeField] private GameObject _closedPanel;
    [SerializeField] private Button _startButton;
    [SerializeField] private Text _progressText;
    [SerializeField] private Image[] _cupIcons;

    private static readonly Color FilledCup = new Color32(255, 205, 118, 255);
    private static readonly Color EmptyCup = new Color32(221, 213, 189, 104);

    private int _displayedCount = -1;
    private EBusinessState _displayedState;

    public void Bind(CCafeOtter otter)
    {
        _startButton.onClick.AddListener(otter.TryStartBusiness);
        Refresh();
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;

        if (_displayedCount == manager.ServedOrders && _displayedState == manager.BusinessState) return;

        _displayedState = manager.BusinessState;
        _displayedCount = manager.ServedOrders;
        bool open = _displayedState == EBusinessState.Open;
        _openPanel.SetActive(open);
        _closedPanel.SetActive(!open);
        _progressText.text = _displayedCount + " / " + CGameManager.OrderGoal;
        for (int i = 0; i < _cupIcons.Length; i++)
        {
            _cupIcons[i].color = i < _displayedCount ? FilledCup : EmptyCup;
        }
    }
}
