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
    private readonly HallControlHint _moveHint;
    private readonly HallControlHint _cameraHint;
    private readonly HallControlHint _furnitureShopHint;
    private readonly Image _cameraArrow;
    private readonly TextMeshProUGUI _cameraArrowFallback;

    private sealed class HallControlHint
    {
        public Image Panel;
        public Image Icon;
        public TextMeshProUGUI Label;
    }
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
        _moveHint = CreateHallHint("Hall Movement Guide", "Icon/Tutorial/WASDGuide", font);
        _cameraHint = CreateHallHint("Hall Camera Guide", "Icon/Tutorial/MouseGuide", font);
        _furnitureShopHint = CreateHallHint("Furniture Shop Unlock Guide", null, font);
        _furnitureShopHint.Icon.enabled = false;
        _cameraArrow = CreateImage("Camera Stick Arrow", new Vector2(64f, 64f), _arrow.sprite);
        _cameraArrowFallback = CreateText("Camera Stick Arrow Fallback", font, 38f);
        _cameraArrowFallback.text = "←";
        SetCameraArrow(false, Vector2.zero);
        for (int index = 0; index < _dots.Length; index++)
            _dots[index] = CreateImage("Guide Dot", new Vector2(10f, 4f));

        _hand.rectTransform.SetAsLastSibling();
        _handFallback.rectTransform.SetAsLastSibling();
        _root.gameObject.SetActive(false);
    }

    public void ShowHallControls(bool mobile, RectTransform moveStick, RectTransform cameraStick, Vector2 characterScreen)
    {
        _root.gameObject.SetActive(true);
        if (_root.GetSiblingIndex() != _parent.childCount - 1) _root.SetAsLastSibling();
        _upperPad.enabled = _lowerPad.enabled = false;
        HideHand();
        HideDots(0);
        if (mobile)
        {
            float bounce = 4f * Mathf.Sin(Time.unscaledTime * 7f);
            bool moveVisible = PlaceStickHint(_moveHint, moveStick, "이동", out Vector2 moveTarget);
            bool cameraVisible = PlaceStickHint(_cameraHint, cameraStick, "카메라", out Vector2 cameraTarget);
            SetArrow(moveVisible, moveTarget + Vector2.up * (36f + bounce), Vector2.down);
            SetCameraArrow(cameraVisible, cameraTarget + Vector2.up * (36f + bounce));
            return;
        }

        SetArrow(false, Vector2.zero, Vector2.down);
        SetCameraArrow(false, Vector2.zero);
        if (!TryLocal(characterScreen, out Vector2 character))
        {
            _moveHint.Panel.gameObject.SetActive(false);
            _cameraHint.Panel.gameObject.SetActive(false);
            return;
        }

        float width = Mathf.Max(1f, Mathf.Min(170f, _parent.rect.width * 0.25f));
        float height = Mathf.Min(112f, _parent.rect.height * 0.25f);
        float limitX = Mathf.Max(0f, (_parent.rect.width - width) * 0.5f - 10f);
        float limitY = Mathf.Max(0f, (_parent.rect.height - height) * 0.5f - 10f);
        float spread = width * 0.5f + 112f;
        float y = Mathf.Clamp(character.y + 40f, -limitY, limitY);
        PlacePcHint(_moveHint, new Vector2(Mathf.Clamp(character.x - spread, -limitX, limitX), y),
            new Vector2(width, height), "WASD / 방향키");
        PlacePcHint(_cameraHint, new Vector2(Mathf.Clamp(character.x + spread, -limitX, limitX), y),
            new Vector2(width, height), "우클릭 드래그");
    }

    private HallControlHint CreateHallHint(string name, string iconPath, TMP_FontAsset font)
    {
        var hint = new HallControlHint
        {
            Panel = CreateImage(name, Vector2.zero),
            Icon = CreateImage("Control Diagram", new Vector2(104f, 70f),
                iconPath != null ? Resources.Load<Sprite>(iconPath) : null),
            Label = CreateText("Control Caption", font, 24f)
        };
        CCafeSecondaryButton.ApplySurface(hint.Panel);
        hint.Icon.rectTransform.SetParent(hint.Panel.rectTransform, false);
        hint.Label.rectTransform.SetParent(hint.Panel.rectTransform, false);
        hint.Label.color = CCafeSecondaryButton.Ink;
        hint.Label.enableAutoSizing = true;
        hint.Label.fontSizeMin = 15f;
        hint.Label.fontSizeMax = 24f;
        hint.Panel.gameObject.SetActive(false);
        return hint;
    }

    private bool PlaceStickHint(HallControlHint hint, RectTransform stick, string message, out Vector2 target)
    {
        target = default;
        bool valid = stick != null && stick.gameObject.activeInHierarchy
            && TryLocal(RectTransformUtility.WorldToScreenPoint(null,
                stick.TransformPoint(new Vector2(stick.rect.center.x, stick.rect.yMax))), out target);
        if (!valid)
        {
            hint.Panel.gameObject.SetActive(false);
            return false;
        }
        float width = Mathf.Max(1f, Mathf.Min(132f, _parent.rect.width * 0.28f));
        float maxX = Mathf.Max(0f, (_parent.rect.width - width) * 0.5f - 8f);
        var position = new Vector2(Mathf.Clamp(target.x, -maxX, maxX), target.y + 91f);
        Vector2 size = new Vector2(width, 46f);
        hint.Panel.enabled = true;
        hint.Icon.enabled = false;
        hint.Label.color = CCafeSecondaryButton.Ink;
        hint.Label.outlineWidth = 0f;
        hint.Label.rectTransform.sizeDelta = size - new Vector2(12f, 6f);
        hint.Label.rectTransform.anchoredPosition = Vector2.zero;
        PlaceHallHint(hint, position, size, message);
        return true;
    }

    private static void PlacePcHint(HallControlHint hint, Vector2 position, Vector2 size, string message)
    {
        hint.Panel.enabled = false;
        hint.Icon.enabled = hint.Icon.sprite != null;
        float labelHeight = Mathf.Min(35f, size.y * 0.35f);
        hint.Icon.rectTransform.sizeDelta = new Vector2(Mathf.Min(115f, size.x), size.y - labelHeight);
        hint.Icon.rectTransform.anchoredPosition = new Vector2(0f, labelHeight * 0.5f);
        hint.Label.color = new Color32(255, 242, 215, 255);
        hint.Label.outlineColor = new Color32(64, 42, 37, 255);
        hint.Label.outlineWidth = 0.22f;
        hint.Label.rectTransform.sizeDelta = new Vector2(size.x, labelHeight);
        hint.Label.rectTransform.anchoredPosition = new Vector2(0f, (labelHeight - size.y) * 0.5f);
        PlaceHallHint(hint, position, size, message);
    }

    private static void PlaceHallHint(HallControlHint hint, Vector2 position, Vector2 size, string message)
    {
        hint.Panel.rectTransform.sizeDelta = size;
        hint.Panel.rectTransform.anchoredPosition = position;
        if (hint.Label.text != message) hint.Label.text = message;
        hint.Panel.gameObject.SetActive(true);
    }

    private void SetCameraArrow(bool visible, Vector2 position)
        => SetArrowVisual(_cameraArrow, _cameraArrowFallback, visible, position, Vector2.down);

    internal bool TryShowFurnitureShopHint(RectTransform shop)
    {
        if (shop == null || !TryLocal(RectTransformUtility.WorldToScreenPoint(null,
            shop.TransformPoint(new Vector2(shop.rect.center.x, shop.rect.yMin))), out Vector2 target))
        {
            _furnitureShopHint.Panel.gameObject.SetActive(false);
            return false;
        }

        _root.gameObject.SetActive(true);
        if (_root.GetSiblingIndex() != _parent.childCount - 1) _root.SetAsLastSibling();
        _moveHint.Panel.gameObject.SetActive(false);
        _cameraHint.Panel.gameObject.SetActive(false);
        _upperPad.enabled = _lowerPad.enabled = false;
        HideHand();
        HideDots(0);
        SetCameraArrow(false, Vector2.zero);
        float bounce = 4f * Mathf.Sin(Time.unscaledTime * 7f);
        SetArrow(true, target + Vector2.down * (26f + bounce), Vector2.up);

        var size = new Vector2(Mathf.Min(320f, Mathf.Max(1f, _parent.rect.width - 16f)), 56f);
        float limit = Mathf.Max(0f, (_parent.rect.width - size.x) * .5f - 8f);
        var labelPosition = new Vector2(Mathf.Clamp(target.x, -limit, limit), target.y - 86f);
        _furnitureShopHint.Label.rectTransform.sizeDelta = size - new Vector2(48f, 14f);
        PlaceHallHint(_furnitureShopHint, labelPosition, size, "이제 가구를 살 수 있어요!");
        return true;
    }

    public void ShowWorkEntry(Vector2 screenTarget)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent, screenTarget, null, out Vector2 point)) return;
        point -= _parent.rect.center;
        Vector2 direction = point.sqrMagnitude > 1f ? point.normalized : Vector2.down;
        float limitX = Mathf.Max(0f, _parent.rect.width * 0.5f - 45f);
        float limitY = Mathf.Max(0f, _parent.rect.height * 0.5f - 55f);
        Vector2 anchor = new Vector2(Mathf.Clamp(point.x, -limitX, limitX), Mathf.Clamp(point.y, -limitY, limitY));
        _root.SetAsLastSibling();
        _root.gameObject.SetActive(true);
        _moveHint.Panel.gameObject.SetActive(false);
        _cameraHint.Panel.gameObject.SetActive(false);
        _upperPad.enabled = _lowerPad.enabled = false;
        SetCameraArrow(false, Vector2.zero);
        HideHand();
        HideDots(0);
        SetArrow(true, anchor - direction * (29f + 5f * Mathf.Sin(Time.unscaledTime * 7f)), direction);
    }

    public void Refresh(CGameManager manager, CShootingManager shooting, bool visible, bool preparingWater,
        RectTransform buttonHint = null, bool preparingMilk = false)
    {
        _moveHint.Panel.gameObject.SetActive(false);
        _cameraHint.Panel.gameObject.SetActive(false);
        SetCameraArrow(false, Vector2.zero);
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
        Vector2 order = default;
        bool hasOrder = _orders != null && _orders.TryGetTutorialOrderPoint(drink, out Vector2 orderPoint)
            && TryLocal(orderPoint, out order);
        if (!hasOrder && manager.BusinessState != EBusinessState.Preparing)
        {
            _root.gameObject.SetActive(false);
            return;
        }

        if (shooting.TryGetTutorialDrinkPoint(drink, out Vector2 drinkPoint) && TryLocal(drinkPoint, out Vector2 tray))
        {
            _root.gameObject.SetActive(true);
            SetArrow(false, Vector2.zero, Vector2.left);
            HideDots(0);
            if (hasOrder) ShowHand(Vector2.Lerp(tray, order, AnimationProgress()), "서빙");
            else _root.gameObject.SetActive(false);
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
        Vector2 pull = hasRoute ? (cup - first).normalized : Vector2.left;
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
        => SetArrowVisual(_arrow, _arrowFallback, visible, position, direction);

    private static void SetArrowVisual(Image arrow, TextMeshProUGUI fallback, bool visible, Vector2 position, Vector2 direction)
    {
        arrow.enabled = visible && arrow.sprite != null;
        fallback.enabled = visible && !arrow.enabled;
        Quaternion rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.left, direction));
        arrow.rectTransform.anchoredPosition = fallback.rectTransform.anchoredPosition = position;
        arrow.rectTransform.localRotation = fallback.rectTransform.localRotation = rotation;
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
