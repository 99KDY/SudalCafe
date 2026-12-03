using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CMachinePlacementCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private CMachinePlacementUI _placement;
    [SerializeField] private EMachineType _machineType;
    [SerializeField] private RawImage _icon;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            Texture icon = _icon != null ? _icon.texture : null;
            _placement.BeginPlacement(_machineType, eventData.position, eventData.pointerId, icon);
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
