using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CCafeTutorialPointerUI
{
    private static readonly Color GuideColor = new Color32(255, 221, 117, 255);
    private readonly RectTransform _parent;
    private readonly CCustomerOrderManager _orders;
    private readonly RectTransform _root;
    private readonly Image _hand;
    private readonly Image _arrow;
    private readonly TextMeshProUGUI _handFallback;
    private readonly TextMeshProUGUI _arrowFallback;
    private readonly Image _upperPad;
    private readonly Image _lowerPad;
    private readonly Image[] _dots = new Image[100];
    private Vector3 _routeOrigin;
    private Vector3 _first;
    private Vector3 _second;
    private readonly Vector3[] _demonstration = new Vector3[CShootingManager.MaxWallContacts + 1];
    private int _demonstrationPointCount;
    private bool _wasThirdDay;
    private int _routeDrink = -1;
    private bool _routeValid;

    public CCafeTutorialPointerUI(RectTransform parent, TMP_FontAsset font, CCustomerOrderManager orders)
    {
        _parent = parent;
        _orders = orders;
        _root = new GameObject("Opening Pointer Guide", typeof(RectTransform)).GetComponent<RectTransform>();
        _root.SetParent(parent, false);
        _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
        _root.sizeDelta = Vector2.zero;
        _hand = CreateImage("Drag Hand", new Vector2(56f, 56f), Resources.Load<Sprite>("Icon/Tutorial/DragHand"));
        _hand.rectTransform.pivot = new Vector2(0.5f, 0.927f);
        _arrow = CreateImage("Pull Arrow", new Vector2(64f, 64f), Resources.Load<Sprite>("Icon/Tutorial/PullArrow"));
        _handFallback = CreateText("Hand Hint", font, 22f);
        _arrowFallback = CreateText("Arrow Hint", font, 38f);
        _arrowFallback.text = "←";
        _upperPad = CreateImage("Upper Water Slot", new Vector2(59f, 59f));
        _lowerPad = CreateImage("Lower Water Slot", new Vector2(59f, 59f));
        _upperPad.color = _lowerPad.color = new Color32(255, 212, 92, 115);
        for (int index = 0; index < _dots.Length; index++)
            _dots[index] = CreateImage("Guide Dot", new Vector2(10f, 4f));

        _hand.rectTransform.SetAsLastSibling();
        _handFallback.rectTransform.SetAsLastSibling();
        _root.gameObject.SetActive(false);
    }

    public void Refresh(CGameManager manager, CShootingManager shooting, bool visible, bool preparingWater,
        RectTransform buttonHint = null, bool preparingMilk = false)
    {
        _upperPad.enabled = _lowerPad.enabled = false;
        if (buttonHint != null)
        {
            Rect button = buttonHint.rect;
            Vector2 target = RectTransformUtility.WorldToScreenPoint(null,
                buttonHint.TransformPoint(new Vector2(button.center.x + button.width * 0.3f, button.center.y - 9f)));
            if (TryLocal(target, out Vector2 local))
            {
                if (_root.GetSiblingIndex() != _parent.childCount - 1) _root.SetAsLastSibling();
                _root.gameObject.SetActive(true);
                SetArrow(false, Vector2.zero, Vector2.left);
                HideDots(0);
                float tap = Mathf.Sin(Time.unscaledTime * 8f) * 4f;
                ShowHand(local + Vector2.up * tap, "누르기");
                return;
            }
        }
        if (preparingWater || preparingMilk)
        {
            _root.gameObject.SetActive(true);
            HideHand();
            HideDots(0);
            SetArrow(false, Vector2.zero, Vector2.left);
            if (preparingMilk)
            {
                if (shooting.TryGetOpeningMilkPoint(out Vector2 target))
                    PlacePad(_upperPad, target);
            }
            else if (shooting.TryGetOpeningWaterPoints(out Vector2 upper, out Vector2 lower))
            {
                PlacePad(_upperPad, upper);
                PlacePad(_lowerPad, lower);
            }
            return;
        }

        int drink = manager?.TutorialDrinkId ?? -1;
        if (!visible || drink < 0 || shooting == null)
        {
            _root.gameObject.SetActive(false);
            return;
        }

        bool americano = drink == CGameManager.OpeningAmericanoId;
        bool thirdDay = manager.IsThirdDay;
        bool conPanna = drink == CGameManager.OpeningConPannaId;
        if (_orders == null || !_orders.TryGetTutorialOrderPoint(drink, out Vector2 orderPoint)
            || !TryLocal(orderPoint, out Vector2 order))
        {
            _root.gameObject.SetActive(false);
            return;
        }

        if (shooting.TryGetTutorialDrinkPoint(drink, out Vector2 drinkPoint) && TryLocal(drinkPoint, out Vector2 tray))
        {
            _root.gameObject.SetActive(true);
            SetArrow(false, Vector2.zero, Vector2.left);
            HideDots(0);
            ShowHand(Vector2.Lerp(tray, order, AnimationProgress()), "서빙");
            return;
        }

        if (conPanna && shooting.TryGetTutorialDrinkPoint(CGameManager.OpeningEspressoId, out Vector2 espressoPoint)
            && TryLocal(espressoPoint, out Vector2 espresso)
            && shooting.TryGetTutorialWhipPoint(out Vector2 sourcePoint) && TryLocal(sourcePoint, out Vector2 source))
        {
            _root.gameObject.SetActive(true);
            SetArrow(false, source, Vector2.left);
            HideDots(DrawDots(source, espresso, 0));
            ShowHand(Vector2.Lerp(source, espresso, AnimationProgress()), "휘핑");
            return;
        }

        if (!shooting.TryGetTutorialCupPoint(out Vector3 world, out Vector2 cupPoint) || !TryLocal(cupPoint, out Vector2 cup))
        {
            _root.gameObject.SetActive(false);
            return;
        }

        bool newStage = _routeDrink != drink || _wasThirdDay != thirdDay;
        if (newStage || (world - _routeOrigin).sqrMagnitude > 0.0001f)
        {
            _routeDrink = drink;
            _routeOrigin = world;
            _wasThirdDay = thirdDay;
            if (thirdDay)
            {
                _routeValid = shooting.TryGetTutorialDemonstration(world, drink, newStage && !shooting.IsAiming,
                    _demonstration, out _demonstrationPointCount);
                if (_routeValid)
                {
                    _first = _demonstration[1];
                    _routeOrigin = _demonstration[0];
                    if (shooting.TryProjectTutorialPoint(_routeOrigin, out Vector2 launch)) TryLocal(launch, out cup);
                }
            }
            else _routeValid = shooting.TryGetTutorialRoute(world, americano, out _first, out _second);
        }

        Vector2 first = default;
        bool hasRoute = _routeValid && shooting.TryProjectTutorialPoint(_first, out Vector2 firstPoint)
            && TryLocal(firstPoint, out first);
        _root.gameObject.SetActive(true);
        if (shooting.IsAiming)
        {
            SetArrow(false, cup, Vector2.left);
            HideHand();
            int count = hasRoute ? DrawDots(cup, first, 0) : 0;
            if (hasRoute && thirdDay)
            {
                Vector2 previous = first;
                for (int i = 2; i < _demonstrationPointCount; i++)
                {
                    if (!shooting.TryProjectTutorialPoint(_demonstration[i], out Vector2 point)
                        || !TryLocal(point, out Vector2 next)) break;
                    count = DrawDots(previous, next, count);
                    previous = next;
                }
            }
            else if (hasRoute && americano && shooting.TryProjectTutorialPoint(_second, out Vector2 secondPoint)
                && TryLocal(secondPoint, out Vector2 second))
                count = DrawDots(first, second, count);
            HideDots(count);
            return;
        }

        HideDots(0);
        Vector2 pull = (americano || thirdDay || conPanna) && hasRoute ? (cup - first).normalized : Vector2.left;
        SetArrow(true, cup + pull * 64f, pull);
        ShowHand(cup + pull * (82f * AnimationProgress()), "당기기");
    }

    private void PlacePad(Image pad, Vector2 screen)
    {
        if (!TryLocal(screen, out Vector2 position)) return;

        pad.rectTransform.anchoredPosition = position;
        pad.enabled = true;
    }

    private static float AnimationProgress() => Mathf.SmoothStep(0f, 1f,
        Mathf.Clamp01(Mathf.Repeat(Time.unscaledTime, 1.5f) / 1.15f));

    private bool TryLocal(Vector2 point, out Vector2 local)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent, point, null, out local)) return false;
        bool inside = _parent.rect.Contains(local);
        local -= _parent.rect.center;
        return inside;
    }

    private void ShowHand(Vector2 position, string fallback)
    {
        _hand.enabled = _hand.sprite != null;
        _hand.rectTransform.anchoredPosition = position;
        _handFallback.enabled = !_hand.enabled;
        _handFallback.rectTransform.anchoredPosition = position + Vector2.down * 24f;
        if (_handFallback.text != fallback) _handFallback.text = fallback;
    }

    private void HideHand()
    {
        _hand.enabled = false;
        _handFallback.enabled = false;
    }

    private void SetArrow(bool visible, Vector2 position, Vector2 direction)
    {
        _arrow.enabled = visible && _arrow.sprite != null;
        _arrowFallback.enabled = visible && !_arrow.enabled;
        Quaternion rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.left, direction));
        _arrow.rectTransform.anchoredPosition = _arrowFallback.rectTransform.anchoredPosition = position;
        _arrow.rectTransform.localRotation = _arrowFallback.rectTransform.localRotation = rotation;
    }

    private int DrawDots(Vector2 start, Vector2 end, int count)
    {
        Vector2 delta = end - start;
        int length = Mathf.Min(_dots.Length - count, Mathf.FloorToInt(delta.magnitude / 25f));
        Quaternion rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, delta));
        for (int index = 0; index < length; index++)
        {
            Image dot = _dots[count++];
            dot.enabled = true;
            dot.rectTransform.anchoredPosition = Vector2.Lerp(start, end, (index + 1f) / (length + 1f));
            dot.rectTransform.localRotation = rotation;
        }
        return count;
    }

    private void HideDots(int first)
    {
        for (int index = first; index < _dots.Length; index++) _dots[index].enabled = false;
    }

    private Image CreateImage(string name, Vector2 size, Sprite sprite = null)
    {
        var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(_root, false);
        image.rectTransform.sizeDelta = size;
        image.sprite = sprite;
        image.color = sprite != null ? Color.white : GuideColor;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;
        return image;
    }

    private TextMeshProUGUI CreateText(string name, TMP_FontAsset font, float size)
    {
        var text = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(_root, false);
        text.rectTransform.sizeDelta = new Vector2(120f, 54f);
        text.font = font;
        text.fontSize = size;
        text.color = GuideColor;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }
}
