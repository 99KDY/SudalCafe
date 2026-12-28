using UnityEngine;
using UnityEngine.SceneManagement;

public class CMachineManageUI : MonoBehaviour
{
    private enum HoldState { Waiting, Choosing, Canceled }
    private enum MachineAction { None, Recover, Upgrade }

    private const float MenuWidth = 420f;
    private const float MenuHeight = 82f;
    private const float MenuGap = 12f;

    [Min(0.1f)] [SerializeField] private float _holdTime = 0.35f;
    [Min(1f)] [SerializeField] private float _moveTolerance = 16f;
    [Min(1f)] [SerializeField] private float _dragDistance = 60f;

    private CMachineManageMenu _menu;
    private CMachineSlot _slot;
    private Vector2 _pressPosition;
    private Camera _viewCamera;
    private CShootingManager _shooting;
    private Bounds _machineBounds;
    private float _pressTime;
    private HoldState _state;
    private MachineAction _action;
    private string _feedback;
    private float _feedbackUntil;
    private bool CanAffordUpgrade => CGameManager.Instance != null
        && CGameManager.Instance.Balance >= CGameManager.MachineUpgradePrice;

    public bool IsHolding => _slot != null;

    private void Awake()
    {
        GameObject menuPrefab = Resources.Load<GameObject>("Prefabs/UI/MachineManageMenu");
        if (menuPrefab == null || !menuPrefab.TryGetComponent(out CMachineManageMenu view))
        {
            Debug.LogError("기계 관리 메뉴 프리팹을 찾을 수 없습니다.", this);
            return;
        }

        _menu = Instantiate(view);
        SceneManager.MoveGameObjectToScene(_menu.gameObject, gameObject.scene);
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        if (_menu != null) Destroy(_menu.gameObject);
    }

    public bool TryBeginHold(Ray ray, float maxDistance, CMachineSlot[] slots, Vector2 pointer, Camera viewCamera, CShootingManager shooting)
    {
        if (!isActiveAndEnabled || _menu == null || shooting == null || shooting.InFlight) return false;

        CMachineSlot target = null;
        Bounds targetBounds = default;
        float nearest = maxDistance;
        foreach (CMachineSlot slot in slots)
        {
            if (slot == null || !slot.isActiveAndEnabled || !slot.HasMachine)
            {
                continue;
            }

            Renderer model = slot.InstalledMachine.GetComponentInChildren<Renderer>();
            if (model == null) continue;

            Bounds bounds = model.bounds;
            if (bounds.IntersectRay(ray, out float distance) && distance < nearest)
            {
                target = slot;
                targetBounds = bounds;
                nearest = distance;
            }
        }

        if (target == null)
        {
            return false;
        }

        _slot = target;
        _pressPosition = pointer;
        _viewCamera = viewCamera;
        _shooting = shooting;
        // 회수 뒤에도 같은 위치에 결과를 표시합니다.
        _machineBounds = targetBounds;
        _pressTime = Time.unscaledTime;
        _state = HoldState.Waiting;
        _action = MachineAction.None;
        _feedbackUntil = 0f;
        return true;
    }

    public void UpdateHold(Vector2 pointer, bool released)
    {
        if (!IsHolding || !_slot.HasMachine)
        {
            CancelHold();
            return;
        }

        Vector2 drag = pointer - _pressPosition;
        if (_state == HoldState.Waiting)
        {
            if (HasHoldElapsed(_pressTime))
            {
                _state = HoldState.Choosing;
            }
            else if (MovedBeforeHold(drag))
            {
                _state = HoldState.Canceled;
            }
        }

        if (_state == HoldState.Choosing)
        {
            _action = GetAction(drag);
        }

        if (released)
        {
            ApplyAction();
            CancelHold();
        }
    }

    public void Close()
    {
        CancelHold();
        _feedbackUntil = 0f;
        if (_menu != null) _menu.Hide();
    }

    public void CancelHold()
    {
        _slot = null;
        _action = MachineAction.None;
    }

    internal bool HasHoldElapsed(float pressedAt) => Time.unscaledTime - pressedAt >= _holdTime;

    internal bool MovedBeforeHold(Vector2 drag) => drag.sqrMagnitude >= _moveTolerance * _moveTolerance;

    internal int GetHorizontalChoice(Vector2 drag)
    {
        float horizontal = Mathf.Abs(drag.x);
        if (horizontal < _dragDistance || horizontal < Mathf.Abs(drag.y)) return 0;
        return drag.x < 0f ? -1 : 1;
    }

    private MachineAction GetAction(Vector2 drag)
    {
        int direction = GetHorizontalChoice(drag);
        if (direction == 0) return MachineAction.None;

        if (direction < 0)
        {
            return MachineAction.Recover;
        }

        return _slot.CanUpgrade ? MachineAction.Upgrade : MachineAction.None;
    }

    private void ApplyAction()
    {
        if (_shooting == null || _shooting.InFlight) return;

        if (_state == HoldState.Waiting && _slot.TryToggleOutputMode())
        {
            CGameManager.Instance?.SaveCheckpoint();
            ShowFeedback();
        }
        else if (_state == HoldState.Choosing)
        {
            if (_action == MachineAction.Upgrade)
            {
                if (CGameManager.Instance?.TryUpgradeMachine(_slot, _shooting) == true) ShowFeedback();
                else if (_slot.CanUpgrade && !CanAffordUpgrade)
                {
                    _feedback = string.Format(CLocale.Get("ui.machine.not_enough", "보유금 부족 · {0} G"), CGameManager.MachineUpgradePrice);
                    _feedbackUntil = Time.unscaledTime + 1.25f;
                }
            }
            else if (_action == MachineAction.Recover && _shooting.WouldRecoveryBreakOrder(_slot))
            {
                _feedback = CLocale.Get("ui.machine.required_by_order", "Machine needed for an order");
                _feedbackUntil = Time.unscaledTime + 1.25f;
            }
            else if (_action == MachineAction.Recover && CGameManager.Instance?.TryRecoverMachine(_slot, _shooting) == true)
            {
                _feedback = CLocale.Get("ui.machine.stored", "기계 회수 완료");
                _feedbackUntil = Time.unscaledTime + 1.25f;
            }
        }
    }

    private void ShowFeedback()
    {
        CIngredientSO ingredient = _slot.OutputIngredient;
        _feedback = ingredient != null ? string.Format(CLocale.Get("ui.machine.output", "현재 출력: {0}"), ingredient.Name) : CLocale.Get("ui.machine.no_output", "출력 재료 없음");
        _feedbackUntil = Time.unscaledTime + 1.25f;
    }

    private void LateUpdate()
    {
        if (_menu == null) return;

        bool showActions = IsHolding && _slot.HasMachine && _state == HoldState.Choosing;
        bool showFeedback = !IsHolding && Time.unscaledTime < _feedbackUntil;
        if ((!showActions && !showFeedback) || !TryGetMachineScreenRect(out Rect machineRect))
        {
            _menu.Hide();
            return;
        }

        Rect menuRect = GetMenuScreenRect(machineRect, Screen.width, Screen.height);
        _menu.SetPosition(menuRect);
        if (showActions)
        {
            _menu.ShowActions(_action == MachineAction.Recover, _action == MachineAction.Upgrade,
                _slot.CanUpgrade, _slot.IsUpgraded, _slot.HasUpgrade, CanAffordUpgrade);
        }
        else
        {
            _menu.ShowFeedback(_feedback);
        }
    }

    private bool TryGetMachineScreenRect(out Rect rect)
    {
        rect = default;
        if (_viewCamera == null) return false;

        Vector3 center = _machineBounds.center;
        Vector3 extents = _machineBounds.extents;
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        // 모델의 경계 상자 꼭짓점을 화면으로 옮겨서 가장 위랑 아래를 구함
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = center + new Vector3(
                (i & 1) == 0 ? -extents.x : extents.x,
                (i & 2) == 0 ? -extents.y : extents.y,
                (i & 4) == 0 ? -extents.z : extents.z);
            Vector3 screen = _viewCamera.WorldToScreenPoint(corner);
            if (screen.z <= 0f) continue;

            Vector2 point = new Vector2(screen.x, Screen.height - screen.y);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        if (min.x > max.x) return false;

        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private static Rect GetMenuScreenRect(Rect machineRect, float screenWidth, float screenHeight)
    {
        float height = MenuHeight;
        float width = Mathf.Clamp(screenWidth - MenuGap * 2f, 0f, MenuWidth);
        float x = Mathf.Clamp(machineRect.center.x - width * 0.5f, MenuGap, screenWidth - width - MenuGap);
        float above = machineRect.yMin - MenuGap - height;
        float below = machineRect.yMax + MenuGap;
        float maxY = Mathf.Max(MenuGap, screenHeight - height - MenuGap);

        // 위에 공간이 없으면 아래쪽 확인하고, 양쪽 다 좁으면 더 넓은 쪽으로 보냄
        bool showAbove = above >= MenuGap || (below > maxY && machineRect.yMin >= screenHeight - machineRect.yMax);
        float y = Mathf.Clamp(showAbove ? above : below, MenuGap, maxY);
        return new Rect(x, y, width, height);
    }
}
