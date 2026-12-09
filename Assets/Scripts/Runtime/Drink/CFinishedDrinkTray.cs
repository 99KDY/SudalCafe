using UnityEngine;
using UnityEngine.UI;

public class CFinishedDrinkTray : MonoBehaviour
{
    private enum DragState { Waiting, Serving, Discarding }

    private const int SlotCount = 3;
    private const float MenuGap = 12f;
    private const float SlotSpacing = 0.55f;
    private const float DragLift = 0.65f;
    private const float TransferPause = 0.10f;
    private const float TransferDuration = 0.42f;
    private const float TransferLift = 0.25f;
    private static readonly Vector2 SlotSize = new Vector2(166f, 86f);
    private static readonly Color DiscardColor = new Color32(109, 46, 36, 238);
    private static readonly Color DiscardHover = new Color32(166, 65, 43, 255);

    [SerializeField] private Camera _viewCamera;
    [SerializeField] private BoxCollider _counter;
    [SerializeField] private CTestCustomer _customer;

    private readonly CDrinkSO[] _drinks = new CDrinkSO[SlotCount];
    private readonly Image[] _slots = new Image[SlotCount];
    private readonly Image[] _icons = new Image[SlotCount];
    private readonly Text[] _names = new Text[SlotCount];
    private readonly Transform[] _cupModels = new Transform[SlotCount];
    private readonly MeshRenderer[][] _cupMeshes = new MeshRenderer[SlotCount][];
    private readonly float[] _cupBottomOffsets = new float[SlotCount];
    private MaterialPropertyBlock _cupProperties;
    private MeshRenderer[] _sourceMeshes;
    private CCupLiquidFinish _sourceLiquid;
    private RectTransform _canvas;
    private Image _discard;
    private Font _font;
    private Sprite _emptyIcon;
    private int _dragIndex = -1;
    private CMachineManageUI _holdGesture;
    private DragState _dragState;
    private Vector2 _pressPosition;
    private float _pressTime;
    private int _transferSlot = -1;
    private Vector3 _transferStart;
    private float _transferTime;

    public bool IsDragging => _dragIndex >= 0;
    public bool IsTransferring => _transferSlot >= 0;
    public bool HasFreeSlot => System.Array.IndexOf(_drinks, null) >= 0;

    private static bool CanUseTray => CGameManager.Instance == null
        || CGameManager.Instance.BusinessState == EBusinessState.Open;

    private void Awake()
    {
        _canvas = (RectTransform)transform;
        _cupProperties = new MaterialPropertyBlock();
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _emptyIcon = Resources.Load<Sprite>("Icon/Service/TableSlot");

        for (int i = 0; i < SlotCount; i++)
        {
            _slots[i] = CreatePanel("Drink Slot " + (i + 1), _canvas, SlotSize);
            _slots[i].color = Color.clear;
            _icons[i] = CreateIcon(_slots[i].rectTransform, _emptyIcon, 54f, 0f);
            _names[i] = CreateLabel(_slots[i].rectTransform, Vector2.down * 45f);
            Outline outline = _names[i].gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(54, 36, 23, 230);
            RefreshSlot(i);
        }

        _discard = CreatePanel("Discard Drink", _canvas, new Vector2(190f, 94f));
        RectTransform discardRect = _discard.rectTransform;

        Image discardIcon = CreateIcon(discardRect, Resources.Load<Sprite>("Icon/Service/Discard"), 36f, 19f);
        discardIcon.enabled = discardIcon.sprite != null;
        CreateLabel(discardRect, discardIcon.enabled ? Vector2.down * 18f : Vector2.zero).text = "버리기 →";
        _discard.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        PositionSlots();
        if (IsTransferring) AdvanceTransfer(Time.deltaTime);
    }

    private void AdvanceTransfer(float deltaTime)
    {
        _transferTime += deltaTime;
        if (_transferTime < TransferPause) return;

        int index = _transferSlot;
        Vector3 destination = GetSlotPosition(index) + Vector3.up * _cupBottomOffsets[index];
        float progress = Mathf.Clamp01((_transferTime - TransferPause) / TransferDuration);
        if (progress >= 1f)
        {
            _cupModels[index].position = destination;
            _transferSlot = -1;
            RefreshSlot(index);
            return;
        }

        float eased = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 lift = Vector3.up * (Mathf.Sin(eased * Mathf.PI) * TransferLift);
        _cupModels[index].position = Vector3.Lerp(_transferStart, destination, eased) + lift;
    }

    private Vector3 GetSlotPosition(int index)
    {
        Bounds bounds = _counter.bounds;
        Vector3 tableTop = new Vector3(bounds.center.x, bounds.max.y + 0.01f, bounds.center.z);
        return tableTop + _counter.transform.right * ((1 - index) * SlotSpacing);
    }

    private void PositionSlots()
    {
        if (_counter == null || _viewCamera == null) return;

        for (int i = 0; i < SlotCount; i++)
        {
            Vector3 position = GetSlotPosition(i);
            if (_cupModels[i] != null && _dragIndex != i && _transferSlot != i) PlaceCupModel(i, position);

            Vector2 screen = _viewCamera.WorldToScreenPoint(position + Vector3.up * 0.07f);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, screen, null, out Vector2 local))
                _slots[i].rectTransform.anchoredPosition = local - _canvas.rect.center;
        }
    }

    public bool TryStore(CDrinkSO drink, Transform sourceCup)
    {
        if (!isActiveAndEnabled || !CanUseTray || IsTransferring || drink == null || sourceCup == null
            || _counter == null || _viewCamera == null) return false;

        int index = System.Array.IndexOf(_drinks, null);
        if (index < 0) return false;

        if (_sourceMeshes == null)
        {
            _sourceMeshes = sourceCup.GetComponentsInChildren<MeshRenderer>();
            _sourceLiquid = sourceCup.GetComponent<CCupLiquidFinish>();
        }

        if (_cupModels[index] == null)
        {
            Transform model = new GameObject("Finished Cup " + (index + 1)).transform;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model.gameObject, gameObject.scene);
            model.rotation = sourceCup.rotation;
            model.localScale = sourceCup.lossyScale;
            CopyMeshHierarchy(sourceCup, model);
            _cupModels[index] = model;
            _cupMeshes[index] = model.GetComponentsInChildren<MeshRenderer>();

            float bottom = model.position.y;
            foreach (MeshRenderer mesh in _cupMeshes[index])
                bottom = Mathf.Min(bottom, mesh.bounds.min.y);
            _cupBottomOffsets[index] = model.position.y - bottom;
        }

        // 발사용 컵을 비우기 전에 이번 잔의 렌더링 상태를 슬롯에 복사한다.
        for (int i = 0; i < _sourceMeshes.Length; i++)
        {
            MeshRenderer source = _sourceMeshes[i];
            MeshRenderer display = _cupMeshes[index][i];
            if (_sourceLiquid != null && source.transform == sourceCup)
            {
                _sourceLiquid.CopySettledAppearance(display);
            }
            else
            {
                source.GetPropertyBlock(_cupProperties);
                display.SetPropertyBlock(_cupProperties);
            }
        }

        // 먼저 자리를 예약하고, 발사용 컵이 멈춘 위치에서 보관 모델을 보여준다.
        _drinks[index] = drink;
        _transferSlot = index;
        _transferTime = 0f;
        _transferStart = sourceCup.position;
        _cupModels[index].position = _transferStart;
        RefreshSlot(index);
        return true;
    }

    private static void CopyMeshHierarchy(Transform source, Transform display)
    {
        display.gameObject.layer = source.gameObject.layer;
        if (source.TryGetComponent(out MeshFilter filter) && source.TryGetComponent(out MeshRenderer renderer))
        {
            display.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer mesh = display.gameObject.AddComponent<MeshRenderer>();
            mesh.sharedMaterials = renderer.sharedMaterials;
            mesh.enabled = renderer.enabled;
            mesh.shadowCastingMode = renderer.shadowCastingMode;
            mesh.receiveShadows = renderer.receiveShadows;
        }

        foreach (Transform child in source)
        {
            if (!child.gameObject.activeSelf) continue;

            Transform copy = new GameObject(child.name).transform;
            copy.SetParent(display, false);
            copy.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
            copy.localScale = child.localScale;
            CopyMeshHierarchy(child, copy);
        }
    }

    private void PlaceCupModel(int index, Vector3 position)
    {
        _cupModels[index].position = position + Vector3.up * _cupBottomOffsets[index];
    }

    public bool TryBeginDrag(Vector2 point, CMachineManageUI holdGesture)
    {
        if (!isActiveAndEnabled || !CanUseTray || IsDragging) return false;

        for (int i = 0; i < SlotCount; i++)
        {
            if (_drinks[i] == null || i == _transferSlot || !Contains(_slots[i], point)) continue;

            _dragIndex = i;
            _holdGesture = holdGesture;
            _dragState = DragState.Waiting;
            _pressPosition = point;
            _pressTime = Time.unscaledTime;
            return true;
        }

        return false;
    }

    public void UpdateDrag(Vector2 point, bool released)
    {
        if (!IsDragging) return;
        if (!CanUseTray)
        {
            CancelDrag();
            return;
        }

        Vector2 drag = point - _pressPosition;
        if (_dragState == DragState.Waiting)
        {
            // 길게 누르기 전에 움직이면 서빙, 가만히 누르고 있으면 폐기 메뉴
            if (_holdGesture != null && _holdGesture.HasHoldElapsed(_pressTime))
            {
                _dragState = DragState.Discarding;
                PositionDiscardMenu(_dragIndex);
                _discard.gameObject.SetActive(true);
            }
            else if (_holdGesture == null || _holdGesture.MovedBeforeHold(drag))
            {
                _dragState = DragState.Serving;
                RefreshSlot(_dragIndex);
            }
        }

        if (_dragState == DragState.Discarding)
        {
            bool discardSelected = _holdGesture.GetHorizontalChoice(drag) > 0;
            _discard.color = discardSelected ? DiscardHover : DiscardColor;
            if (released)
            {
                if (discardSelected) _drinks[_dragIndex] = null;
                CancelDrag();
            }
            return;
        }

        if (_dragState == DragState.Waiting)
        {
            if (released) CancelDrag();
            return;
        }

        Plane dragPlane = new Plane(Vector3.up, GetSlotPosition(_dragIndex) + Vector3.up * DragLift);
        Ray ray = _viewCamera.ScreenPointToRay(point);
        if (dragPlane.Raycast(ray, out float distance)) PlaceCupModel(_dragIndex, ray.GetPoint(distance));

        bool overOrder = _customer != null && _customer.UpdateOrderHighlight(point);
        if (!released) return;

        if (overOrder && _customer.TryServeOrder(_drinks[_dragIndex])) _drinks[_dragIndex] = null;
        CancelDrag();
    }

    private void PositionDiscardMenu(int index)
    {
        RectTransform menu = _discard.rectTransform;
        Vector2 cupPosition = _slots[index].rectTransform.anchoredPosition;
        Vector2 halfSize = menu.sizeDelta * 0.5f;
        Vector2 limits = _canvas.rect.size * 0.5f - halfSize;
        float gap = SlotSize.y * 0.5f + MenuGap + halfSize.y;
        float above = cupPosition.y + gap;
        float y = above <= limits.y ? above : cupPosition.y - gap;
        menu.anchoredPosition = new Vector2(
            Mathf.Clamp(cupPosition.x, -limits.x, limits.x),
            Mathf.Clamp(y, -limits.y, limits.y));
    }

    public void CancelDrag()
    {
        if (!IsDragging) return;

        int index = _dragIndex;
        _dragIndex = -1;
        _holdGesture = null;
        _customer?.ClearHighlight();
        _discard.gameObject.SetActive(false);
        if (_counter != null) PlaceCupModel(index, GetSlotPosition(index));
        RefreshSlot(index);
    }

    private void OnDisable()
    {
        CancelDrag();
        _transferSlot = -1;
        System.Array.Clear(_drinks, 0, _drinks.Length);
        for (int i = 0; i < SlotCount; i++)
        {
            if (_slots[i] != null) RefreshSlot(i);
        }
    }

    private void OnDestroy()
    {
        foreach (Transform model in _cupModels)
        {
            if (model != null) Destroy(model.gameObject);
        }
    }

    private void RefreshSlot(int index)
    {
        CDrinkSO drink = _drinks[index];
        bool occupied = drink != null;
        if (_cupModels[index] != null) _cupModels[index].gameObject.SetActive(occupied);

        _icons[index].gameObject.SetActive(!occupied && _emptyIcon != null);
        _names[index].enabled = _transferSlot != index && (_dragIndex != index || _dragState != DragState.Serving);
        _names[index].text = occupied ? drink.Name : "빈자리";
    }

    private static bool Contains(Image image, Vector2 point)
        => RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, point);

    private static Image CreatePanel(string name, RectTransform parent, Vector2 size)
    {
        Image panel = new GameObject(name, typeof(Image)).GetComponent<Image>();
        panel.rectTransform.SetParent(parent, false);
        panel.rectTransform.sizeDelta = size;
        panel.raycastTarget = false;
        return panel;
    }

    private static Image CreateIcon(RectTransform parent, Sprite sprite, float size, float y)
    {
        Image icon = new GameObject("Cup", typeof(Image)).GetComponent<Image>();
        icon.rectTransform.SetParent(parent, false);
        icon.rectTransform.sizeDelta = new Vector2(size, size);
        icon.rectTransform.anchoredPosition = Vector2.up * y;
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return icon;
    }

    private Text CreateLabel(RectTransform parent, Vector2 offset)
    {
        Text label = new GameObject("Label", typeof(Text)).GetComponent<Text>();
        RectTransform rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(parent.sizeDelta.x - 12f, 36f);
        rect.anchoredPosition = offset;
        label.font = _font;
        label.fontSize = 22;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(255, 237, 202, 255);
        label.raycastTarget = false;
        return label;
    }
}
