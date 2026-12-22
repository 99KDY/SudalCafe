using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.OnScreen;

// Uses the existing prefab art, but keeps movement ownership on one touch instead of
// synthesizing gamepad events. A second touch remains available to the hall camera.
internal sealed class CFloatingMoveStick
{
    private readonly RectTransform _root;
    private readonly RectTransform _pad;
    private readonly RectTransform _stick;
    private readonly Canvas _canvas;
    private readonly CanvasGroup _visual;
    private readonly Vector2 _stickHome;
    private readonly float _radius;
    private readonly Dictionary<TouchControl, double> _seenStarts = new Dictionary<TouchControl, double>();
    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

    private EventSystem _eventSystem;
    private PointerEventData _pointer;
    private TouchControl _touch;
    private int _touchId;
    private double _touchStart;
    private Vector2 _origin;
    private Rect _safeArea;
    private Vector2Int _screenSize;
    private Vector2 _value;

    public CFloatingMoveStick(OnScreenStick legacyStick, RectTransform root)
    {
        _root = root;
        _stick = (RectTransform)legacyStick.transform;
        _pad = (RectTransform)_stick.parent;
        _canvas = root.GetComponentInParent<Canvas>().rootCanvas;
        _stickHome = _stick.anchoredPosition;
        _radius = Mathf.Max(1f, legacyStick.movementRange);
        legacyStick.enabled = false;
        _visual = _pad.GetComponent<CanvasGroup>();
        if (_visual == null) _visual = _pad.gameObject.AddComponent<CanvasGroup>();
        _visual.interactable = false;
        _visual.blocksRaycasts = false;
        _pad.anchorMin = _pad.anchorMax = new Vector2(0.5f, 0.5f);
        _pad.pivot = new Vector2(0.5f, 0.5f);
        Hide();
    }

    private Camera UiCamera => _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;

    public bool IsMoveArea(Vector2 position)
    {
        Rect area = CSafeAreaMask.GetScreenSafeArea();
        return area.Contains(position) && position.x < area.center.x;
    }

    public Vector2 Read(bool allowed)
    {
        Touchscreen screen = Touchscreen.current;
        if (screen == null)
        {
            Hide();
            _seenStarts.Clear();
            return Vector2.zero;
        }

        Vector2Int size = new Vector2Int(Screen.width, Screen.height);
        Rect safe = CSafeAreaMask.GetScreenSafeArea();
        bool resized = size != _screenSize || safe != _safeArea;
        _screenSize = size;
        _safeArea = safe;

        if (_touch != null && (!allowed || resized || _touch.device != screen || !_touch.press.isPressed
            || _touch.touchId.ReadValue() != _touchId || _touch.startTime.ReadValue() != _touchStart))
            Hide();

        foreach (TouchControl finger in screen.touches)
        {
            if (!finger.press.isPressed)
            {
                _seenStarts.Remove(finger);
                continue;
            }

            double began = finger.startTime.ReadValue();
            if (_seenStarts.TryGetValue(finger, out double seen) && seen == began) continue;
            _seenStarts[finger] = began;

            Vector2 start = finger.startPosition.ReadValue();
            if (!allowed || _touch != null || !IsMoveArea(start)
                || IsOverUI(finger.touchId.ReadValue(), start) || !TryLocal(start, out _origin)) continue;

            _touch = finger;
            _touchId = finger.touchId.ReadValue();
            _touchStart = began;
            // At the screen edge keep the art within the safe area, but still measure
            // movement from the actual touch-down point so it begins neutral.
            _pad.anchoredPosition = ClampPad(_origin) - _root.rect.center;
            _visual.alpha = 1f;
        }

        if (_touch == null) return Vector2.zero;
        Vector2 touchPosition = _touch.position.ReadValue();
        if (!safe.Contains(touchPosition) || !TryLocal(touchPosition, out Vector2 position))
        {
            Hide();
            return Vector2.zero;
        }

        Vector2 delta = Vector2.ClampMagnitude(position - _origin, _radius);
        _stick.anchoredPosition = _stickHome + delta;
        _value = delta / _radius;
        return _value;
    }

    public void Cancel()
    {
        Hide();
        // Fingers already down at a state transition must lift and touch again.
        Read(false);
    }

    private bool TryLocal(Vector2 screen, out Vector2 local)
        => RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, UiCamera, out local);

    private Vector2 ClampPad(Vector2 point)
    {
        Rect bounds = _root.rect;
        Vector2 half = _pad.rect.size * 0.5f;
        half.x = Mathf.Min(half.x, bounds.width * 0.5f);
        half.y = Mathf.Min(half.y, bounds.height * 0.5f);
        return new Vector2(Mathf.Clamp(point.x, bounds.xMin + half.x, bounds.xMax - half.x),
            Mathf.Clamp(point.y, bounds.yMin + half.y, bounds.yMax - half.y));
    }

    private bool IsOverUI(int touchId, Vector2 position)
    {
        EventSystem current = EventSystem.current;
        if (current == null) return false;
        if (_eventSystem != current)
        {
            _eventSystem = current;
            _pointer = new PointerEventData(current);
        }
        _pointer.pointerId = touchId;
        _pointer.position = position;
        _uiHits.Clear();
        current.RaycastAll(_pointer, _uiHits);
        foreach (RaycastResult hit in _uiHits)
            if (hit.module is UnityEngine.UI.GraphicRaycaster) return true;
        return false;
    }

    private void Hide()
    {
        _touch = null;
        _value = Vector2.zero;
        _visual.alpha = 0f;
        _stick.anchoredPosition = _stickHome;
    }
}
