using UnityEngine;
using UnityEngine.UI;

// One ring per order card. Sprites are loaded once and shared by all cards.
internal sealed class COrderPatienceGauge
{
    public const double TimeoutSeconds = 60d;
    public const double HappySeconds = 30d;
    public const double NeutralSeconds = 45d;

    private static readonly Color32[] Colors =
    {
        new Color32(70, 157, 102, 255),
        new Color32(199, 146, 53, 255),
        new Color32(201, 76, 62, 255)
    };

    private readonly RectTransform _root;
    private readonly Image _fill;
    private readonly Image _expression;
    private readonly Sprite[] _expressions;
    private int _stage = -1;
    private bool _mirrored;

    public COrderPatienceGauge(RectTransform parent, Sprite ring, Sprite[] expressions)
    {
        _expressions = expressions;
        _root = (RectTransform)new GameObject("Order Patience", typeof(RectTransform)).transform;
        _root.SetParent(parent, false);
        _root.sizeDelta = new Vector2(42f, 42f);
        _root.pivot = new Vector2(1f, .5f);
        Layout(false);
        Image track = CreateImage("Wait Ring Track", ring, 42f);
        track.color = new Color32(210, 184, 146, 255);
        _fill = CreateImage("Wait Ring Fill", ring, 42f);
        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Radial360;
        _fill.fillOrigin = (int)Image.Origin360.Top;
        _fill.fillClockwise = true;
        _expression = CreateImage("Wait Expression", expressions[0], 27f);
        Hide();
    }

    private Image CreateImage(string name, Sprite sprite, float size)
    {
        Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(_root, false);
        image.sprite = sprite;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(size, size);
        return image;
    }

    public void Layout(bool mirrored)
    {
        _mirrored = mirrored;
        _root.anchorMin = _root.anchorMax = new Vector2(mirrored ? 0f : 1f, 1f);
        _root.anchoredPosition = new Vector2(mirrored ? 36f : -36f, -29f);
        _root.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
    }

    public void SetMirrored(bool mirrored)
    {
        if (_mirrored != mirrored) Layout(mirrored);
    }

    public void Show()
    {
        _root.gameObject.SetActive(true);
        Update(0d);
    }

    public void Hide() => _root.gameObject.SetActive(false);

    private static int Stage(double elapsed) => elapsed <= HappySeconds ? 0
        : elapsed <= NeutralSeconds ? 1 : 2;

    public static int RewardPercent(double elapsed) => Stage(elapsed) == 0 ? 120
        : Stage(elapsed) == 1 ? 100 : 80;

    public void Update(double elapsed)
    {
        _fill.fillAmount = Mathf.Clamp01((float)((TimeoutSeconds - elapsed) / TimeoutSeconds));
        int stage = Stage(elapsed);
        if (stage == _stage) return;
        _stage = stage;
        _fill.color = Colors[stage];
        _expression.sprite = _expressions[stage];
    }
}
