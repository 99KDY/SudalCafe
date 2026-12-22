using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CMachinePlacementCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private CMachinePlacementUI _placement;
    [SerializeField] private CMachineSO _machine;
    [SerializeField] private bool _upgraded;
    [SerializeField] private RawImage _icon;

    private static Material _lockedIconMaterial;
    private Material _normalIconMaterial;
    private Image _stockBadge;
    private TextMeshProUGUI _stock;
    private int _lastCount = -1;

    internal void Bind(CMachinePlacementUI placement) => _placement = placement;

    private void Awake()
    {
        if (_icon == null) return;

        _normalIconMaterial = _icon.material;
        var badge = new GameObject("Machine Stock Badge", typeof(RectTransform), typeof(Image));
        badge.layer = gameObject.layer;
        var rect = (RectTransform)badge.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(46f, 30f);
        rect.anchoredPosition = new Vector2(-4f, -4f);
        _stockBadge = badge.GetComponent<Image>();
        _stockBadge.color = new Color32(20, 35, 42, 255);
        _stockBadge.raycastTarget = false;

        var label = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.layer = gameObject.layer;
        var labelRect = (RectTransform)label.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        _stock = label.GetComponent<TextMeshProUGUI>();
        _stock.font = TMP_Settings.defaultFontAsset;
        _stock.fontSize = 25;
        _stock.fontStyle = FontStyles.Bold;
        _stock.alignment = TextAlignmentOptions.Center;
        _stock.enableWordWrapping = false;
        _stock.raycastTarget = false;
        badge.SetActive(false);
        if (_lockedIconMaterial == null)
        {
            _lockedIconMaterial = Resources.Load<Material>("Materials/Machines/M_LockedMachineIcon");
        }
    }

    private void Update()
    {
        if (_icon == null || _placement == null) return;

        // 잠긴 기계는 아이콘 색만 회색으로 바꾸고 투명도는 그대로 둠
        Material material = _placement.CanInstallMachine(_machine, _upgraded) || _lockedIconMaterial == null
            ? _normalIconMaterial
            : _lockedIconMaterial;
        if (_icon.material != material) _icon.material = material;

        int count = _placement.IsUnlocked(_machine, _upgraded) ? _placement.GetAvailableCount(_machine, _upgraded) : -1;
        if (count == _lastCount) return;
        _lastCount = count;
        _stockBadge.gameObject.SetActive(count >= 0);
        if (count < 0) return;

        _stock.text = $"\u00d7{count}";
        _stock.color = count == 0 ? new Color32(215, 220, 218, 255) : new Color32(255, 235, 176, 255);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            Texture icon = _icon != null ? _icon.texture : null;
            _placement.BeginPlacement(_machine, eventData.position, eventData.pointerId, icon, _upgraded);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        _placement.UpdatePlacement(eventData.position, eventData.pointerId);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _placement.EndPlacement(eventData.position, eventData.pointerId);
    }
}
