using UnityEngine;

public class CMachineManageUI : MonoBehaviour
{
    private enum HoldState { Waiting, Choosing, Canceled }
    private enum MachineAction { None, Sell, Upgrade }

    [Min(0.1f)] [SerializeField] private float _holdTime = 0.35f;
    [Min(1f)] [SerializeField] private float _moveTolerance = 16f;
    [Min(1f)] [SerializeField] private float _dragDistance = 60f;

    private CMachineSlot _slot;
    private Vector2 _pressPosition;
    private float _pressTime;
    private HoldState _state;
    private MachineAction _action;
    private string _feedback;
    private float _feedbackUntil;

    public bool IsHolding => _slot != null;

    public bool TryBeginHold(Ray ray, float maxDistance, CMachineSlot[] slots, Vector2 pointer)
    {
        CMachineSlot target = null;
        float nearest = maxDistance;
        foreach (CMachineSlot slot in slots)
        {
            if (slot == null || !slot.isActiveAndEnabled || !slot.HasMachine)
            {
                continue;
            }

            Renderer model = slot.InstalledMachine.GetComponentInChildren<Renderer>();
            if (model != null && model.bounds.IntersectRay(ray, out float distance) && distance < nearest)
            {
                target = slot;
                nearest = distance;
            }
        }

        if (target == null)
        {
            return false;
        }

        _slot = target;
        _pressPosition = pointer;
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
            if (Time.unscaledTime - _pressTime >= _holdTime)
            {
                _state = HoldState.Choosing;
            }
            else if (drag.sqrMagnitude >= _moveTolerance * _moveTolerance)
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

    public void CancelHold()
    {
        _slot = null;
        _action = MachineAction.None;
    }

    private MachineAction GetAction(Vector2 drag)
    {
        float horizontal = Mathf.Abs(drag.x);
        if (horizontal < _dragDistance || horizontal < Mathf.Abs(drag.y))
        {
            return MachineAction.None;
        }

        if (drag.x < 0f)
        {
            return MachineAction.Sell;
        }

        return _slot.CanUpgrade ? MachineAction.Upgrade : MachineAction.None;
    }

    private void ApplyAction()
    {
        if (_state == HoldState.Waiting && _slot.TryToggleOutputMode())
        {
            ShowFeedback();
        }
        else if (_state == HoldState.Choosing)
        {
            if (_action == MachineAction.Upgrade && _slot.TryUpgrade())
            {
                ShowFeedback();
            }
            else if (_action == MachineAction.Sell && _slot.TryRemove())
            {
                _feedback = "판매 완료";
                _feedbackUntil = Time.unscaledTime + 1.25f;
            }
        }
    }

    private void ShowFeedback()
    {
        CIngredientSO ingredient = _slot.OutputIngredient;
        _feedback = ingredient != null ? "현재 출력: " + ingredient.Name : "출력 재료 없음";
        _feedbackUntil = Time.unscaledTime + 1.25f;
    }

    private void OnGUI()
    {
        bool showActions = IsHolding && _state == HoldState.Choosing;
        bool showFeedback = !IsHolding && Time.unscaledTime < _feedbackUntil;
        if (!showActions && !showFeedback)
        {
            return;
        }

        const float uiScale = 2f;
        const float height = 34f;
        // 글자랑 박스를 같이 키우고 누른 위치에 맞춰서 보여줌
        float screenWidth = Screen.width / uiScale;
        float screenHeight = Screen.height / uiScale;
        float width = Mathf.Min(300f, screenWidth);
        float x = Mathf.Clamp(_pressPosition.x / uiScale - width * 0.5f, 0f, screenWidth - width);
        float y = Mathf.Clamp(screenHeight - _pressPosition.y / uiScale - 52f, 0f,
            Mathf.Max(0f, screenHeight - height));

        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        if (showFeedback)
        {
            GUI.Box(new Rect(x, y, width, height), _feedback);
        }
        else
        {
            float sideWidth = width * 0.36f;
            DrawAction(new Rect(x, y, sideWidth, height), "← 판매", _action == MachineAction.Sell, true);
            GUI.Box(new Rect(x + sideWidth, y, width - sideWidth * 2f, height), "취소");
            string upgradeLabel = "업그레이드 불가";
            if (_slot.CanUpgrade)
            {
                upgradeLabel = "업그레이드 →";
            }
            else if (_slot.IsUpgraded)
            {
                upgradeLabel = "강화 완료";
            }

            DrawAction(new Rect(x + width - sideWidth, y, sideWidth, height),
                upgradeLabel, _action == MachineAction.Upgrade, _slot.CanUpgrade);
        }
        GUI.matrix = previousMatrix;
    }

    private static void DrawAction(Rect area, string text, bool selected, bool available)
    {
        Color previous = GUI.color;
        if (selected) GUI.color = new Color(1f, 0.85f, 0.4f);
        if (!available) GUI.color = Color.gray;
        GUI.Box(area, text);
        GUI.color = previous;
    }
}
