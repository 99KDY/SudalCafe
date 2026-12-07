using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CMachinePlacementCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private CMachinePlacementUI _placement;
    [SerializeField] private EMachineType _machineType;
    [SerializeField] private CMachineSO _machine;
    [SerializeField] private RawImage _icon;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            Texture icon = _icon != null ? _icon.texture : null;
            // 새로 추가하는 카드는 기계 SO를 바로 연결해서 씀
            if (_machine != null)
            {
                _placement.BeginPlacement(_machine, eventData.position, eventData.pointerId, icon);
            }
            else
            {
                _placement.BeginPlacement(_machineType, eventData.position, eventData.pointerId, icon);
            }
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
