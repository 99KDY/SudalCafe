using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CFinishedDrinkTray : MonoBehaviour
{
    internal const int MaxSlots = 6;
    // 기본 세 자리는 그대로 두고, 양 끝 쪽부터 한 칸씩 추가합니다.
    private static readonly int[] SlotOffsets = { 1, 0, -1, -2, 2, -3 };
    private const float MenuGap = 12f;
    private const float DragStartPixels = 8f;
    private const float SlotSpacing = 0.55f;
    private const float DragLift = 0.65f;
    private const float TransferPause = 0.10f;
    private const float TransferDuration = 0.42f;
    private const float TransferLift = 0.25f;
    private const double AutoServeDelay = 1.5d;
    private const float PerfectPopupDuration = 1f;
    private static readonly Vector2 SlotSize = new Vector2(166f, 86f);
    private static readonly Color DiscardColor = new Color32(109, 46, 36, 238);
    private static readonly Color DiscardHover = new Color32(166, 65, 43, 255);

    [SerializeField] private Camera _viewCamera;
    [SerializeField] private BoxCollider _counter;
    [SerializeField] private CCustomerOrderManager _customer;
    [SerializeField] private bool _showStoredDrinkIcons;

    private readonly CDrinkSO[] _drinks = new CDrinkSO[MaxSlots];
    private readonly double[] _autoServeAt = new double[MaxSlots];
    private readonly bool[] _pendingHandFinish = new bool[MaxSlots];
    private readonly int[] _bounceCounts = new int[MaxSlots];
    private readonly bool[] _achievementShotRecorded = new bool[MaxSlots];
    private readonly Image[] _slots = new Image[MaxSlots];
    private readonly Image[] _icons = new Image[MaxSlots];
    private readonly TextMeshProUGUI[] _names = new TextMeshProUGUI[MaxSlots];
    private readonly TextMeshProUGUI[] _perfectPopups = new TextMeshProUGUI[MaxSlots];
    private readonly float[] _perfectPopupEnds = new float[MaxSlots];
    private readonly Transform[] _cupModels = new Transform[MaxSlots];
    private readonly CDrink[] _modelPrefabs = new CDrink[MaxSlots];
    private readonly MeshRenderer[][] _cupMeshes = new MeshRenderer[MaxSlots][];
    private readonly float[] _cupBottomOffsets = new float[MaxSlots];
    private MaterialPropertyBlock _cupProperties;
    private MeshRenderer[] _sourceMeshes;
    private CCupLiquidFinish _sourceLiquid;
    private Transform _sourceCup;
    private RectTransform _canvas;
    private Image _discard;
    private Sprite _emptyIcon;
    private int _dragIndex = -1;
    private bool _dragStarted;
    private Vector2 _pressPosition;
    private int _transferSlot = -1;
    private Vector3 _transferStart;
    private float _transferTime;
    private bool _handCarry;

    // 컵 보관 칸마다 폭탄의 제한시간을 관리합니다.
    private readonly CTrickCafeField[] _bombs = new CTrickCafeField[MaxSlots];
    private readonly CBombFuseGauge[] _bombGauges = new CBombFuseGauge[MaxSlots];
    private readonly float[] _cupRingHeights = new float[MaxSlots];

    internal bool BindTrickBomb(CTrickCafeField bomb)
    {
        if (bomb == null || _transferSlot < 0 || _drinks[_transferSlot] == null) return false;
        int index = _transferSlot;
        ClearTrickBomb(index);
        _bombs[index] = bomb;
        CheckTrickBomb(index);
        return true;
    }

    private void ClearTrickBomb(int index)
    {
        CTrickCafeField bomb = _bombs[index];
        if (bomb != null) bomb.FinishFuse();
        _bombs[index] = null;
        _bombGauges[index]?.Hide();
    }

    // 영업 종료 시 모든 칸의 타이머를 해제합니다.
    internal void ClearTrickBomb()
    {
        for (int i = 0; i < MaxSlots; i++) ClearTrickBomb(i);
    }

    private void CheckTrickBombs()
    {
        for (int i = 0; i < MaxSlots; i++) CheckTrickBomb(i);
    }

    private void CheckTrickBomb(int i)
    {
        CTrickCafeField bomb = _bombs[i];
        if (bomb == null) return;
        if (_drinks[i] == null)
        {
            ClearTrickBomb(i);
            return;
        }

        if (Time.timeAsDouble < bomb.Deadline) return;

        // 운반 중이거나 드래그 중이어도 폭탄이 터지면 컵을 즉시 폐기합니다.
        if (_dragIndex == i) CancelDrag();
        ClearDrink(i);
        CSoundManager.Instance?.PlaySE(EEffectSound.ShotFailed);
    }

    private void UpdateBombGauges()
    {
        double now = Time.timeAsDouble;
        for (int i = 0; i < MaxSlots; i++)
        {
            CTrickCafeField bomb = _bombs[i];
            Transform model = _cupModels[i];
            if (bomb == null || model == null || !model.gameObject.activeInHierarchy)
            {
                _bombGauges[i]?.Hide();
                continue;
            }

            if (_bombGauges[i] == null) _bombGauges[i] = new CBombFuseGauge(_canvas);
            Vector3 center = model.position + Vector3.up * _cupRingHeights[i];
            _bombGauges[i].Show(bomb, _viewCamera, center, now);
        }
    }

    public bool IsDragging => _dragIndex >= 0;
    public bool IsTransferring => _transferSlot >= 0;
    public int Capacity => CGameManager.Instance?.TrayCapacity ?? 3;
    public bool HasFreeSlot => FindFreeSlot() >= 0;

    public bool TryGetTutorialDrinkPoint(int drinkId, out Vector2 point)
    {
        if (_viewCamera != null && !IsDragging)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_pendingHandFinish[i] || _drinks[i]?.Id != drinkId || i == _transferSlot || _cupModels[i] == null) continue;

                Vector3 projected = _viewCamera.WorldToScreenPoint(_cupModels[i].position);
                if (projected.z > 0f && _viewCamera.pixelRect.Contains(projected))
                {
                    point = projected;
                    return true;
                }
            }
        }

        point = default;
        return false;
    }

    private int FindFreeSlot() => System.Array.IndexOf(_drinks, null, 0, Capacity);

    private static bool CanUseTray => CGameManager.Instance == null
        || CGameManager.Instance.CanMakeDrinks;

    private void Awake()
    {
        _canvas = (RectTransform)transform;
        _cupProperties = new MaterialPropertyBlock();
        _emptyIcon = Resources.Load<Sprite>("Icon/Service/TableSlot");

        for (int i = 0; i < MaxSlots; i++)
        {
            _slots[i] = CreatePanel("Drink Slot " + (i + 1), _canvas, SlotSize);
            _slots[i].color = Color.clear;
            _slots[i].gameObject.SetActive(i < Capacity);
            _icons[i] = CreateIcon(_slots[i].rectTransform, _emptyIcon, 54f, 0f);
            _names[i] = CreateLabel(_slots[i].rectTransform, Vector2.down * 45f);
            _names[i].outlineColor = new Color32(54, 36, 23, 230);
            _names[i].outlineWidth = 0.15f;
            RefreshSlot(i);
        }

        _discard = CreatePanel("Discard Drink", _canvas, new Vector2(190f, 94f));
        RectTransform discardRect = _discard.rectTransform;

        Image discardIcon = CreateIcon(discardRect, Resources.Load<Sprite>("Icon/Service/Discard"), 36f, 19f);
        discardIcon.enabled = discardIcon.sprite != null;
        CreateLabel(discardRect, discardIcon.enabled ? Vector2.down * 18f : Vector2.zero).text = CLocale.Get("ui.tray.discard", "버리기 →");
        _discard.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        // [25일 추가] 손으로 조작하지 않아도 타이머는 계속 흐릅니다.
        CheckTrickBombs();

        PositionSlots();
        if (IsTransferring && !_handCarry) AdvanceTransfer(Time.deltaTime);
        // 수동 입력과 폭탄 만료를 먼저 처리한다.
        if (_customer != null && !IsDragging && Time.timeScale > 0f)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_autoServeAt[i] <= 0d || Time.timeAsDouble < _autoServeAt[i]) continue;
                if (_customer.TryAutoServe(_drinks[i], _bounceCounts[i])) ClearDrink(i);
            }
        }
        UpdateBombGauges();
        for (int i = 0; i < Capacity; i++)
        {
            TextMeshProUGUI popup = _perfectPopups[i];
            if (popup == null || !popup.enabled) continue;

            float remaining = _perfectPopupEnds[i] - Time.unscaledTime;
            popup.alpha = Mathf.Clamp01(remaining / PerfectPopupDuration);
            popup.enabled = remaining > 0f;
        }
    }

    private void FinishDrink(int index)
    {
        // [25일 추가] 운반이 끝난 프레임에도 제조 기록보다 만료를 먼저 확인합니다.
        CheckTrickBomb(index);

        RefreshSlot(index);

        // [25일 수정] 폭탄으로 빈 칸이 되었다면 제조 기록을 중지합니다.
        if (_drinks[index] == null || _pendingHandFinish[index])
            return;

        // 운반이나 마지막 토핑까지 끝난 시점부터 수동 서빙 시간을 보장한다.
        _autoServeAt[index] = Time.timeAsDouble + AutoServeDelay;
        CGameManager.Instance?.RecordManufacturedDrink(
            _drinks[index],
            _bounceCounts[index],
            !_achievementShotRecorded[index]);

        _achievementShotRecorded[index] = true;

        bool perfect = _drinks[index].IsMinimumBounce(_bounceCounts[index]);

        CSoundManager.Instance?.PlayDrinkCompletion(perfect);

        if (perfect) ShowPerfectPopup(index);
    }

    private void ShowPerfectPopup(int index)
    {

        TextMeshProUGUI popup = _perfectPopups[index];
        if (popup == null)
        {
            popup = CreateLabel(_slots[index].rectTransform, Vector2.up * 54f);
            popup.name = "Perfect Drink";
            popup.rectTransform.sizeDelta = new Vector2(176f, 38f);
            popup.fontSize = 26f;
            popup.color = new Color32(74, 43, 26, 255);
            popup.outlineColor = new Color32(255, 236, 183, 255);
            popup.outlineWidth = 0.2f;
            _perfectPopups[index] = popup;
        }

        popup.text = CLocale.Get("ui.tray.perfect", "완벽한 제조!");
        popup.alpha = 1f;
        popup.enabled = true;
        _perfectPopupEnds[index] = Time.unscaledTime + PerfectPopupDuration;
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
            FinishDrink(index);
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
        float spacing = Mathf.Min(SlotSpacing, _counter.size.x * Mathf.Abs(_counter.transform.lossyScale.x) / 7f);
        return tableTop + _counter.transform.right * (SlotOffsets[index] * spacing);
    }

    private void PositionSlots()
    {
        if (_counter == null || _viewCamera == null) return;

        for (int i = 0; i < MaxSlots; i++)
        {
            bool unlocked = i < Capacity;
            if (_slots[i].gameObject.activeSelf != unlocked) _slots[i].gameObject.SetActive(unlocked);
            if (!unlocked) continue;

            Vector3 position = GetSlotPosition(i);
            if (_cupModels[i] != null && _dragIndex != i && _transferSlot != i) PlaceCupModel(i, position);

            Vector2 screen = _viewCamera.WorldToScreenPoint(position + Vector3.up * 0.07f);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, screen, null, out Vector2 local))
                _slots[i].rectTransform.anchoredPosition = local - _canvas.rect.center;
        }
    }

    public bool TryStore(CDrinkSO drink, Transform sourceCup, int bounceCount = -1, bool pendingHandFinish = false)
    {
        if (!isActiveAndEnabled || !CanUseTray || IsTransferring || drink == null || sourceCup == null
            || _counter == null || _viewCamera == null) return false;

        int index = FindFreeSlot();
        if (index < 0) return false;

        _sourceCup = sourceCup;
        PrepareCupModel(index, drink.Model, sourceCup);
        _drinks[index] = drink;
        _pendingHandFinish[index] = pendingHandFinish;
        _bounceCounts[index] = bounceCount;
        _achievementShotRecorded[index] = false;
        _transferSlot = index;
        _transferTime = 0f;
        _transferStart = sourceCup.position;
        _cupModels[index].position = _transferStart;
        RefreshSlot(index);
        return true;
    }

    /// <summary>완성 음료를 빈 칸에 등록하고, 수달이 손으로 옮길 복사 컵을 넘긴다.</summary>
    /// <param name="cupModel">칸에 놓일 복사 컵. 지금은 레일 위 컵 자리에 있다.</param>
    /// <param name="slotPosition">컵 바닥이 닿을 칸 윗면 위치</param>
    /// <param name="bottomOffset">복사 컵 원점이 컵 바닥보다 높은 거리</param>
    public bool TryStoreByHand(CDrinkSO drink, Transform sourceCup, out Transform cupModel, out Vector3 slotPosition,
        out float bottomOffset, int bounceCount = -1, bool pendingHandFinish = false)
    {
        cupModel = null;
        slotPosition = default;
        bottomOffset = 0f;

        if (!TryStore(drink, sourceCup, bounceCount, pendingHandFinish)) return false;

        _handCarry = true;
        cupModel = _cupModels[_transferSlot];
        slotPosition = GetSlotPosition(_transferSlot);
        bottomOffset = _cupBottomOffsets[_transferSlot];

        return true;
    }

    /// <summary>수달이 손에서 놓은 컵을 칸에 앉히고 보관을 마친다.</summary>
    public void FinishHandStore()
    {
        if (!_handCarry || !IsTransferring) return;

        int index = _transferSlot;
        _handCarry = false;
        _transferSlot = -1;
        PlaceCupModel(index, GetSlotPosition(index));
        FinishDrink(index);
    }

    private void PrepareCupModel(int index, CDrink prefab, Transform sourceCup, CDrinkSO handFinished = null)
    {
        if (_cupModels[index] == null || _modelPrefabs[index] != prefab)
        {
            if (_cupModels[index] != null)
            {
                _cupModels[index].gameObject.SetActive(false);
                Destroy(_cupModels[index].gameObject);
            }

            Transform model = new GameObject("Finished Cup " + (index + 1)).transform;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model.gameObject, gameObject.scene);
            if (prefab != null)
            {
                CDrink visual = Instantiate(prefab, model, false);
                visual.transform.localPosition = Vector3.zero;
                foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic = true;
                    body.detectCollisions = false;
                }
            }
            else
            {
                model.rotation = sourceCup.rotation;
                model.localScale = sourceCup.lossyScale;
                CopyMeshHierarchy(sourceCup, model);
                _cupMeshes[index] = model.GetComponentsInChildren<MeshRenderer>();
            }

            _cupModels[index] = model;
            _modelPrefabs[index] = prefab;
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            _cupBottomOffsets[index] = hasBounds ? model.position.y - bounds.min.y : 0f;
            _cupRingHeights[index] = hasBounds ? bounds.center.y - model.position.y : .08f;
        }

        if (prefab != null) return;

        if (_sourceMeshes == null)
        {
            _sourceMeshes = sourceCup.GetComponentsInChildren<MeshRenderer>();
            _sourceLiquid = sourceCup.GetComponent<CCupLiquidFinish>();
        }

        // 발사용 컵을 비우기 전에 SO 색이 적용된 완성 상태를 슬롯에 복사합니다.
        for (int i = 0; i < _sourceMeshes.Length; i++)
        {
            MeshRenderer source = _sourceMeshes[i];
            MeshRenderer display = _cupMeshes[index][i];
            if (_sourceLiquid != null && source.transform == sourceCup)
            {
                if (handFinished == null) _sourceLiquid.CopySettledAppearance(display);
                else _sourceLiquid.CopyFinishedRecipeAppearance(display, handFinished);
            }
            else
            {
                source.GetPropertyBlock(_cupProperties);
                display.SetPropertyBlock(_cupProperties);
            }
        }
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

    public void HighlightHandToppingSlots(System.Func<CDrinkSO, CDrinkSO> resolveTopping, Vector2 point)
    {
        for (int i = 0; i < Capacity; i++)
        {
            _slots[i].color = CanTopSlot(i, resolveTopping)
                ? new Color32(255, 205, 118, Contains(_slots[i], point) ? (byte)128 : (byte)58)
                : Color.clear;
        }
    }

    public void ClearHandToppingHighlight()
    {
        foreach (Image slot in _slots)
            if (slot != null) slot.color = Color.clear;
    }

    public bool TryApplyHandTopping(Vector2 point, System.Func<CDrinkSO, CDrinkSO> resolveTopping)
    {
        // [25일 추가] 만료된 음료에 이전 레시피의 토핑이 붙지 않게 합니다.
        CheckTrickBombs();

        if (!isActiveAndEnabled || !CanUseTray || IsDragging || resolveTopping == null
            || !new Rect(0f, 0f, Screen.width, Screen.height).Contains(point) || !CSafeAreaMask.Contains(point)
            || (_customer != null && _customer.IsOverActiveOrder(point))) return false;

        int index = FindNearestSlot(point, resolveTopping);
        if (index < 0) return false;
        CDrinkSO finishedDrink = _pendingHandFinish[index] ? _drinks[index] : resolveTopping(_drinks[index]);

        PrepareCupModel(index, finishedDrink.Model, _sourceCup, finishedDrink);
        _drinks[index] = finishedDrink;
        _pendingHandFinish[index] = false;
        PlaceCupModel(index, GetSlotPosition(index));
        FinishDrink(index);
        return true;
    }

    private bool CanTopSlot(int index, System.Func<CDrinkSO, CDrinkSO> resolveTopping)
        => _sourceCup != null && _drinks[index] != null && index != _transferSlot && _cupModels[index] != null
            && (_pendingHandFinish[index] || resolveTopping(_drinks[index]) != null);

    public bool TryBeginDrag(Vector2 point)
    {
        // [25일 추가] 끌기를 시작하기 전에 현재 음료를 확정합니다.
        CheckTrickBombs();

        if (!isActiveAndEnabled || !CanUseTray || IsDragging) return false;

        int index = FindNearestSlot(point);

        if (index < 0) return false;

        _dragIndex = index;
        _pressPosition = point;
        _dragStarted = false;

        return true;
    }

    // 카메라 각도에 따라 두 슬롯의 터치 영역이 겹치면 가까운 잔을 선택합니다.
    private int FindNearestSlot(Vector2 point, System.Func<CDrinkSO, CDrinkSO> resolveTopping = null)
    {
        int nearest = -1;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < Capacity; i++)
        {
            if (_drinks[i] == null || i == _transferSlot
                || (resolveTopping != null && !CanTopSlot(i, resolveTopping)) || !Contains(_slots[i], point)) continue;

            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, _slots[i].rectTransform.position);
            float distance = (center - point).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            nearest = i;
        }
        return nearest;
    }

    public void UpdateDrag(Vector2 point, bool released)
    {
        // [25일 추가] 만료되면 대상 컵의 드래그도 해제됩니다.
        CheckTrickBombs();
        if (!IsDragging) return;
        if (!CanUseTray)
        {
            CancelDrag();
            return;
        }

        if (!_dragStarted)
        {
            if ((point - _pressPosition).sqrMagnitude < DragStartPixels * DragStartPixels)
            {
                if (released) CancelDrag();
                return;
            }

            _dragStarted = true;
            PositionDiscardMenu(_dragIndex);
            _discard.gameObject.SetActive(true);
            RefreshSlot(_dragIndex);
        }

        int index = _dragIndex;
        Plane dragPlane = new Plane(Vector3.up, GetSlotPosition(index) + Vector3.up * DragLift);
        Ray ray = _viewCamera.ScreenPointToRay(point);
        if (dragPlane.Raycast(ray, out float distance)) PlaceCupModel(index, ray.GetPoint(distance));

        bool overOrder = !_pendingHandFinish[index] && _customer != null && _customer.UpdateOrderHighlight(point);
        bool overDiscard = !overOrder && point.x > _pressPosition.x && Contains(_discard, point);
        _discard.color = overDiscard ? DiscardHover : DiscardColor;
        if (!released) return;

        if (overDiscard)
        {
            ClearDrink(index);
            CSoundManager.Instance?.PlaySE(EEffectSound.DrinkDiscard);
        }
        else if (overOrder && _customer.TryServeOrder(_drinks[index], _bounceCounts[index]))
        {
            ClearDrink(index);
        }

        CancelDrag();
    }

    private void ClearDrink(int index)
    {
        _drinks[index] = null;
        _pendingHandFinish[index] = false;
        _autoServeAt[index] = 0d;
        ClearTrickBomb(index);
        if (_perfectPopups[index] != null) _perfectPopups[index].enabled = false;
        if (_slots[index] != null) RefreshSlot(index);
    }

    private void PositionDiscardMenu(int index)
    {
        RectTransform menu = _discard.rectTransform;
        Vector2 cupPosition = _slots[index].rectTransform.anchoredPosition;
        Vector2 halfSize = menu.sizeDelta * 0.5f;
        Vector2 limits = Vector2.Max(Vector2.zero, _canvas.rect.size * 0.5f - halfSize);
        float right = cupPosition.x + SlotSize.x * 0.5f + MenuGap + halfSize.x;
        menu.anchoredPosition = new Vector2(
            Mathf.Clamp(right, -limits.x, limits.x),
            Mathf.Clamp(cupPosition.y, -limits.y, limits.y));
    }

    public void CancelDrag()
    {
        if (!IsDragging) return;

        int index = _dragIndex;
        _dragIndex = -1;
        _dragStarted = false;
        _customer?.ClearHighlight();
        _discard.gameObject.SetActive(false);
        if (_counter != null) PlaceCupModel(index, GetSlotPosition(index));
        RefreshSlot(index);
    }

    private void OnDisable()
    {
        CancelDrag();
        _transferSlot = -1;
        _handCarry = false;
        for (int i = 0; i < MaxSlots; i++) ClearDrink(i);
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

        Image icon = _icons[index];
        bool showDrink = occupied && _showStoredDrinkIcons;
        icon.sprite = showDrink ? drink.Icon : _emptyIcon;
        icon.rectTransform.sizeDelta = Vector2.one * (showDrink ? 36f : 54f);
        icon.rectTransform.anchoredPosition = showDrink ? Vector2.right * 60f : Vector2.zero;
        icon.gameObject.SetActive(icon.sprite != null && (showDrink || !occupied));
        _names[index].enabled = _transferSlot != index && (_dragIndex != index || !_dragStarted);
        _names[index].text = !occupied ? CLocale.Get("ui.tray.empty", "빈자리") : _pendingHandFinish[index] ? CLocale.Get("ui.tray.whip_required", "휘핑 필요") : drink.DisplayName;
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

    private TextMeshProUGUI CreateLabel(RectTransform parent, Vector2 offset)
    {
        TextMeshProUGUI label = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        RectTransform rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(parent.sizeDelta.x - 12f, 36f);
        rect.anchoredPosition = offset;
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 22;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(255, 237, 202, 255);
        label.raycastTarget = false;
        return label;
    }
}
