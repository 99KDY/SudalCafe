using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CMachinePlacementCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private CMachinePlacementUI _placement;
    [SerializeField] private CMachineSO _machine;
    [SerializeField] private RawImage _icon;

    private static Material _lockedIconMaterial;
    private Material _normalIconMaterial;

    private void Awake()
    {
        if (_icon == null) return;

        _normalIconMaterial = _icon.material;
        if (_lockedIconMaterial == null)
        {
            _lockedIconMaterial = Resources.Load<Material>("Materials/Machines/M_LockedMachineIcon");
        }
    }

    private void Update()
    {
        if (_icon == null || _placement == null) return;

        // 잠긴 기계는 아이콘 색만 회색으로 바꾸고 투명도는 그대로 둠
        Material material = _placement.CanInstallMachine(_machine) || _lockedIconMaterial == null
            ? _normalIconMaterial
            : _lockedIconMaterial;
        if (_icon.material != material) _icon.material = material;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            Texture icon = _icon != null ? _icon.texture : null;
            _placement.BeginPlacement(_machine, eventData.position, eventData.pointerId, icon);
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
