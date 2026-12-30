using UnityEngine;
using UnityEngine.UI;

// 발사 중인 컵과 트레이의 컵에서 공통으로 사용하는 폭탄 제한시간 게이지입니다.
internal sealed class CBombFuseGauge
{
    private static Sprite _ring;
    private readonly RectTransform _parent;
    private readonly Canvas _canvas;
    private readonly RectTransform _root;
    private readonly Image _fill;

    public CBombFuseGauge(RectTransform parent)
    {
        _parent = parent;
        _canvas = parent.GetComponentInParent<Canvas>().rootCanvas;
        if (_ring == null) _ring = Resources.Load<Sprite>("Icon/Patience/Ring");
        _root = (RectTransform)new GameObject("Bomb Fuse Gauge", typeof(RectTransform)).transform;
        _root.SetParent(parent, false);
        _root.SetAsFirstSibling();
        _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(.5f, .5f);

        Image track = CreateImage("Fuse Track");
        track.color = new Color32(55, 37, 30, 225);
        _fill = CreateImage("Fuse Fill");
        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Radial360;
        _fill.fillOrigin = (int)Image.Origin360.Top;
        _fill.fillClockwise = true;
        Hide();
    }

    private Image CreateImage(string name)
    {
        Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(_root, false);
        image.sprite = _ring;
        image.raycastTarget = false;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        return image;
    }

    public void Show(CTrickCafeField bomb, Camera camera, Vector3 center, double now)
    {
        if (bomb == null || bomb.FuseSeconds <= 0f || now >= bomb.Deadline || camera == null || _ring == null)
        {
            Hide();
            return;
        }

        Vector3 screen = camera.WorldToScreenPoint(center);
        if (screen.z <= 0f || !camera.pixelRect.Contains(screen)
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent, screen, null, out Vector2 local))
        {
            Hide();
            return;
        }

        // 화면 비율에 따라 게이지 크기를 한 곳에서 결정합니다.
        float diameter = Screen.safeArea.height * .084f / _canvas.scaleFactor;
        _root.anchoredPosition = local - _parent.rect.center;
        _root.sizeDelta = Vector2.one * diameter;
        float ratio = Mathf.Clamp01((float)((bomb.Deadline - now) / bomb.FuseSeconds));
        _fill.fillAmount = ratio;
        _fill.color = Color.Lerp(new Color32(237, 65, 39, 255), new Color32(255, 196, 48, 255), ratio);
        if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
    }
}
