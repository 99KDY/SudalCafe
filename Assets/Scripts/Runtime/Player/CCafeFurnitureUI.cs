using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal enum EFurnitureUiRowStyle { Default, Track, SelectedTrack, LockedTrack }

internal readonly struct FurnitureUiAction
{
    public readonly string Text;
    public readonly Action Pressed;
    public readonly bool Enabled;
    public readonly string Thumbnail;
    public readonly string Detail;
    public readonly EFurnitureUiRowStyle Style;

    public FurnitureUiAction(string text, Action pressed, bool enabled = true, string thumbnail = null,
        string detail = null, EFurnitureUiRowStyle style = EFurnitureUiRowStyle.Default)
    {
        Text = text;
        Pressed = pressed;
        Enabled = enabled;
        Thumbnail = thumbnail;
        Detail = detail;
        Style = style;
    }
}

internal sealed class CCafeFurnitureUI
{
    private const float Width = 780f;
    private const float Height = 592f;
    private static readonly Color Ink = new Color32(66, 41, 28, 255);
    private readonly RectTransform _overlay;
    private readonly RectTransform _panel;
    private readonly RectTransform _actions;
    private readonly TextMeshProUGUI _title;
    private readonly TextMeshProUGUI _subtitle;
    private readonly TextMeshProUGUI _balance;
    private readonly RectTransform _balanceBadge;
    private readonly TMP_FontAsset _font;
    private readonly Sprite _buttonSprite;
    private readonly Sprite _panelSprite;

    public bool IsOpen => _overlay.gameObject.activeInHierarchy;

    public CCafeFurnitureUI(RectTransform safeRoot, TMP_FontAsset font, Action onClose)
    {
        _font = font;
        _buttonSprite = Resources.Load<Sprite>("Images/Settings/ButtonBackground");
        _panelSprite = Resources.Load<Sprite>("Images/Settings/Panel");
        _overlay = Rect("Furniture Overlay", safeRoot);
        Fill(_overlay);
        _overlay.gameObject.AddComponent<Image>().color = new Color32(21, 16, 12, 148);
        _panel = Rect("Furniture Modal", _overlay);
        _panel.sizeDelta = new Vector2(Width, Height);
        Background(_panel, _panelSprite, new Color32(255, 239, 207, 255));
        _title = Label("Title", _panel, 35, 23, new Vector2(0f, 250f), new Vector2(410f, 43f));
        _subtitle = Label("Subtitle", _panel, 21, 16, new Vector2(0f, 207f), new Vector2(680f, 36f));
        _balanceBadge = Rect("Shop balance badge", _panel);
        _balanceBadge.anchoredPosition = new Vector2(235f, 248f);
        _balanceBadge.sizeDelta = new Vector2(166f, 38f);
        Background(_balanceBadge, _buttonSprite, new Color32(255, 226, 154, 255)).raycastTarget = false;
        _balance = Label("Balance", _balanceBadge, 24, 17, Vector2.zero, new Vector2(152f, 32f));
        _balance.fontStyle = FontStyles.Bold;
        _subtitle.enableWordWrapping = true;
        _actions = Rect("Actions", _panel);
        Fill(_actions);
        MakeButton(_panel, "Close", new FurnitureUiAction("×", () => { Close(); onClose?.Invoke(); }),
            new Vector2(347f, 249f), new Vector2(52f, 44f), 27);
        _overlay.gameObject.SetActive(false);
    }

    public void Close()
    {
        if (!_overlay.gameObject.activeSelf) return;
        _overlay.gameObject.SetActive(false);
    }

    public void Show(string title, string subtitle, IReadOnlyList<FurnitureUiAction> rows,
        IReadOnlyList<FurnitureUiAction> controls = null, string preview = null, int? balance = null,
        IReadOnlyList<FurnitureUiAction> tabs = null, int activeTab = -1)
    {
        _title.text = CLocale.Translate(title ?? string.Empty);
        _subtitle.text = subtitle ?? string.Empty;
        _balanceBadge.gameObject.SetActive(balance.HasValue);
        if (balance.HasValue) _balance.text = $"{balance.Value:N0} G";
        for (int i = _actions.childCount - 1; i >= 0; i--)
        {
            GameObject previous = _actions.GetChild(i).gameObject;
            previous.SetActive(false);
            UnityEngine.Object.Destroy(previous);
        }

        int actionCount = controls?.Count ?? 0;
        int rowCount = rows?.Count ?? 0;
        const float gap = 12f;
        const float usable = 694f;
        int tabCount = tabs?.Count ?? 0;
        for (int i = 0; i < tabCount; i++)
        {
            bool selected = i == activeTab;
            var position = new Vector2((i - (tabCount - 1) * .5f) * 164f, 151f);
            var tab = CreateButton(_actions, "Category tab " + (i + 1), tabs[i], position,
                new Vector2(152f, 46f), _buttonSprite,
                selected ? new Color32(211, 240, 221, 255) : new Color32(250, 218, 164, 255));
            var label = Label("Label", tab, 25, 17, Vector2.zero, new Vector2(140f, 42f));
            label.text = CLocale.Translate(tabs[i].Text);
            if (selected)
            {
                label.fontStyle = FontStyles.Bold;
                var button = tab.GetComponent<Button>();
                ColorBlock colors = button.colors;
                colors.disabledColor = Color.white;
                button.colors = colors;
                button.interactable = false;
            }
        }

        if (rowCount > 0 && rows[0].Thumbnail != null)
        {
            int columns = tabCount > 0 ? 4 : Mathf.Max(3, Mathf.CeilToInt(rowCount / 2f));
            float tileWidth = (usable - (columns - 1) * gap) / columns;
            bool singleRow = rowCount <= columns;
            for (int i = 0; i < rowCount; i++)
            {
                int row = i / columns;
                int countInRow = Mathf.Min(columns, rowCount - row * columns);
                float column = i % columns - (countInRow - 1) * .5f;
                float y = singleRow ? 14f : (tabCount > 0 ? 36f : 89f) - row * 186f;
                var position = new Vector2(column * (tileWidth + gap), y);
                var rowRect = CreateButton(_actions, "Row " + (i + 1), rows[i], position,
                    new Vector2(tileWidth, 174f), _panelSprite, new Color32(255, 246, 225, 255));
                AddThumbnail(rowRect, rows[i].Thumbnail, new Vector2(0, 31), Mathf.Min(94f, tileWidth - 20f));
                Label("Name", rowRect, 26, 17, new Vector2(0, -27), new Vector2(tileWidth - 20f, 28)).text = CLocale.Translate(rows[i].Text);
                var badge = Rect("Price or status badge", rowRect);
                badge.anchoredPosition = new Vector2(0, -60);
                badge.sizeDelta = new Vector2(Mathf.Min(145f, tileWidth - 28f), 32f);
                Background(badge, _buttonSprite, new Color32(255, 226, 154, 255)).raycastTarget = false;
                var status = Label("Price or status", badge, 23, 16, Vector2.zero,
                    new Vector2(badge.sizeDelta.x - 12f, 29f));
                status.text = rows[i].Detail;
                status.fontStyle = FontStyles.Bold;
            }
        }
        else if (preview == null && rowCount > 3)
        {
            for (int i = 0; i < rowCount; i++)
                MakeListRow(rows[i], i);
        }
        else
        {
            if (preview != null)
            {
                var plate = Rect("Furniture preview", _actions);
                plate.anchoredPosition = new Vector2(-142, -10);
                plate.sizeDelta = new Vector2(245, 236);
                Background(plate, _panelSprite, new Color32(255, 246, 225, 255)).raycastTarget = false;
                AddThumbnail(plate, preview, Vector2.zero, 208);
            }
            for (int i = 0; i < rowCount; i++)
                MakeButton(_actions, "Row " + (i + 1), rows[i],
                    new Vector2(preview != null ? 144 : 0, 33 - i * 62), new Vector2(preview != null ? 260 : 500, 51), 20);
        }

        if (actionCount > 0)
        {
            float cell = (usable - (actionCount - 1) * gap) / actionCount;
            float width = Mathf.Min(cell, 230f);
            for (int i = 0; i < actionCount; i++)
                MakeButton(_actions, "Control " + (i + 1), controls[i],
                    new Vector2((i - (actionCount - 1) * 0.5f) * (width + gap), -257f),
                    new Vector2(width, 47f), 22);
        }

        Rect bounds = ((RectTransform)_overlay.parent).rect;
        float scale = bounds.width > 0 && bounds.height > 0
            ? Mathf.Min(1f, (bounds.width - 16f) / Width, (bounds.height - 16f) / Height) : 1f;
        _panel.localScale = Vector3.one * Mathf.Max(.1f, scale);
        _overlay.SetAsLastSibling();
        _overlay.gameObject.SetActive(true);
    }

    private void MakeListRow(FurnitureUiAction action, int index)
    {
        var position = new Vector2(0, 145f - index * 57f);
        var size = new Vector2(500, 49);
        string name = "Row " + (index + 1);
        if (action.Style == EFurnitureUiRowStyle.Default)
        {
            MakeButton(_actions, name, action, position, size, 23);
            return;
        }

        bool selected = action.Style == EFurnitureUiRowStyle.SelectedTrack;
        bool locked = action.Style == EFurnitureUiRowStyle.LockedTrack;
        Color surface = selected ? new Color32(211, 240, 221, 255)
            : (locked ? new Color32(226, 224, 218, 255) : new Color32(250, 218, 164, 255));
        var rect = CreateButton(_actions, name, action, position, size, _buttonSprite, surface);
        if (selected || locked)
        {
            // A selected song is not clickable, but shouldn't inherit the locked tint.
            var button = rect.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
        }

        var title = Label("Track name", rect, 23, 15, Vector2.zero,
            new Vector2(460, 43));
        title.text = CLocale.Translate(action.Text);
        if (selected) title.fontStyle = FontStyles.Bold;
        if (locked) title.color = new Color32(84, 81, 75, 255);
    }

    private void MakeButton(RectTransform parent, string name, FurnitureUiAction action,
        Vector2 position, Vector2 size, float fontSize)
    {
        RectTransform rect = CreateButton(parent, name, action, position, size, _buttonSprite,
            new Color32(250, 218, 164, 255));
        Label("Label", rect, fontSize, 11, Vector2.zero,
            new Vector2(Mathf.Max(1f, size.x - 20f), size.y - 4f)).text = CLocale.Translate(action.Text ?? string.Empty);
    }

    private RectTransform CreateButton(RectTransform parent, string name, FurnitureUiAction action,
        Vector2 position, Vector2 size, Sprite sprite, Color color)
    {
        RectTransform rect = Rect(name, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = Background(rect, sprite, color);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(255, 250, 231, 255);
        colors.pressedColor = new Color32(218, 189, 151, 255);
        colors.disabledColor = new Color32(194, 180, 158, 255);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.interactable = action.Enabled && action.Pressed != null;
        if (action.Pressed != null)
            button.onClick.AddListener(() =>
            {
                CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
                action.Pressed();
            });
        return rect;
    }

    private static void AddThumbnail(RectTransform parent, string asset, Vector2 position, float size)
    {
        Texture2D texture = Resources.Load<Texture2D>("Furniture/Thumbnails/" + asset);
        if (texture == null) return;
        var rect = Rect("Model thumbnail", parent);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = position;
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
    }

    private TextMeshProUGUI Label(string name, RectTransform parent, float fontSize,
        float minimum, Vector2 position, Vector2 size)
    {
        RectTransform rect = Rect(name, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) tmp.font = _font;
        tmp.fontSize = fontSize;
        tmp.fontSizeMin = minimum;
        tmp.fontSizeMax = fontSize;
        tmp.enableAutoSizing = true;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.richText = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Ink;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Image Background(RectTransform rect, Sprite sprite, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
