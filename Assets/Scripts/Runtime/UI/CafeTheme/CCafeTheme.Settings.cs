using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CCafeTheme
{
    private readonly Dictionary<Image, (Toggle toggle, string on, string off)> _optionSwitches = new();
    private readonly Dictionary<Image, (EBandInstrument instrument, string on, string off, GameObject locked)> _bandSwitches = new();
    private Image _settingsButton;

    private void LayoutSettings(RectTransform panel)
    {
        panel.sizeDelta = new Vector2(860, 566);
        ApplySprite(panel.GetComponent<Image>(), "Paper");
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            if (label.name != "Percentage") label.maxVisibleCharacters = 0;
        var accent = panel.Find("Heading Accent");
        if (accent != null) accent.gameObject.SetActive(false);
        var controller = panel.GetComponentInParent<CAudioSettingsUI>(true);
        var header = LayoutDecoration(panel, "Localized Settings Header", "Gold", 0, -219, 260, 60);
        LocalizedText(controller, header.rectTransform, "Header Caption", "settings.title", "설정", 0, 0, 212, 42, 25);
        var close = LayoutChild(panel, "Close Audio Settings", 369, -223, 54, 56);
        close.Find("Close Graphic").GetComponent<Image>().enabled = false;
        ApplySprite(close.GetComponent<Image>(), "MixerClose");
        LocalizedText(controller, panel, "Sound Section Heading", "settings.sound", "소리", -134, -164, 400, 36, 21);
        LocalizedText(controller, panel, "Display Section Heading", "settings.display", "화면", 263, -164, 236, 36, 21);
        var divider = LayoutDecoration(panel, "Localized Settings Divider", null, 123, 22, 2, 378, keepVisible: true);
        divider.color = new Color32(199, 158, 113, 175);
        LayoutVolumeRow(panel, "Music", "BGM Volume", -112, controller);
        LayoutVolumeRow(panel, "Effects", "SE Volume", -42, controller);
        string[] options = { "Bloom", "Shadow Lite", "3D Render Lite", "Safe Area" };
        string[] optionKeys = { "settings.bloom", "settings.shadows", "settings.render", "settings.safearea" };
        string[] optionNames = { "빛 번짐", "그림자 경량화", "3D 화면 경량화", "세이프 에어리어" };
        int visibleRow = 0;
        for (int i = 0; i < options.Length; i++)
        {
            string item = options[i];
            var row = LayoutChild(panel, item, 263f, -115f + 56f * visibleRow, 252, 52);
            if (row == null) continue;
            if (row.gameObject.activeSelf) visibleRow++;
            LocalizedText(controller, row, "Localized Option Name", optionKeys[i], optionNames[i], -45, 0, 152, 46, 18);
            var toggle = LayoutChild(row, item + " Switch", 83, 0, 82, 45).GetComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            var thumb = toggle.transform.Find("Thumb");
            if (thumb != null) thumb.GetComponent<Image>().enabled = false;
            var state = LayoutLabel((RectTransform)toggle.transform, "Localized Switch State", 0, 0, 70, 35, 18, _COFFEE);
            state.maxVisibleCharacters = int.MaxValue;
            state.fontStyle = FontStyles.Bold;
            controller.RegisterLocalizedSwitch(toggle, state);
        }
        LocalizedText(controller, panel, "Friends Performance Heading", "settings.friends", "친구들의 연주", -134, 22, 420, 40, 21);
        var group = LayoutChild(panel, "Band Instrument Test", -134, 118, 452, 149);
        EBandInstrument[] instruments = { EBandInstrument.Piano, EBandInstrument.Bass, EBandInstrument.Violin, EBandInstrument.Saxophone };
        for (int i = 0; i < instruments.Length; i++)
        {
            var card = LayoutChild(group, "Band Test - " + instruments[i], -169.5f + 113 * i, 0, 109, 149);
            ApplySprite(card.GetComponent<Image>(), "Card", false);
            var portrait = MakeSettingsIcon(card, "Instrument Icon", 0, -34, 69, 69);
            SetSettingsIcon(portrait, "Band" + i + "On", new Rect(.20f, .50f, .61f, .42f));
            var instrumentLabel = card.GetComponentInChildren<TMP_Text>(true);
            if (instrumentLabel != null)
            {
                SetRect(instrumentLabel.rectTransform, 0, 42, 102, 48);
                instrumentLabel.maxVisibleCharacters = int.MaxValue;
                instrumentLabel.enableAutoSizing = true;
                instrumentLabel.fontSizeMin = 12;
                instrumentLabel.fontSizeMax = 17;
                instrumentLabel.enableWordWrapping = false;
                instrumentLabel.alignment = TextAlignmentOptions.Center;
                instrumentLabel.color = _COFFEE;
                instrumentLabel.fontStyle = FontStyles.Bold;
            }
        }
        LocalizedText(controller, panel, "Language Settings Heading", "settings.language", "언어 설정", 263, 116, 240, 35, 20);
        var languages = LayoutChild(panel, "Language Dropdown", 263, 157, 214, 51);
        foreach (var label in languages.GetComponentsInChildren<TMP_Text>(true))
            label.maxVisibleCharacters = int.MaxValue;
        var quit = LayoutChild(panel, "Quit Game", 263, 219, 214, 62);
        ApplySprite(quit.GetComponent<Image>(), "Button");
        LocalizedText(controller, quit, "Localized Quit", "settings.quit", "게임 종료", 0, 0, 192, 46, 22);
        foreach (var control in panel.GetComponentsInChildren<Selectable>(true))
        {
            var colors = control.colors;
            colors.disabledColor = colors.normalColor;
            control.colors = colors;
        }
    }

    private static TMP_Text LocalizedText(CAudioSettingsUI controller, RectTransform parent, string id, string key,
        string korean, float x, float y, float width, float height, float size)
    {
        var label = LayoutLabel(parent, id, x, y, width, height, size, _COFFEE);
        label.maxVisibleCharacters = int.MaxValue;
        label.fontStyle = FontStyles.Bold;
        controller.RegisterLocalizedLabel(label, key, korean);
        return label;
    }

    private static RawImage MakeSettingsIcon(RectTransform parent, string id, float x, float y, float width, float height)
    {
        var icon = new GameObject(id, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        icon.transform.SetParent(parent, false);
        SetRect(icon.rectTransform, x, y, width, height);
        icon.raycastTarget = false;
        return icon;
    }

    // Reuse only the original icon portion; the baked Korean caption is never drawn.
    private static void SetSettingsIcon(RawImage icon, string art, Rect crop)
    {
        Sprite sprite = LoadSprite(art);
        if (sprite == null) return;
        Rect r = sprite.rect;
        icon.texture = sprite.texture;
        icon.uvRect = new Rect((r.x + crop.x * r.width) / sprite.texture.width,
            (r.y + crop.y * r.height) / sprite.texture.height,
            crop.width * r.width / sprite.texture.width, crop.height * r.height / sprite.texture.height);
    }

    // Fit both axes. On a narrow or tall device the entire panel still remains inside the safe area.
    private static void FitSettingsPanel(RectTransform panel, float width, float height)
    {
        Rect safe = UnityEngine.Device.Screen.safeArea;
        if (safe.width <= 0f || safe.height <= 0f) return;
        float unit = Mathf.Min(safe.width / _DESIGN_WIDTH, safe.height / _DESIGN_HEIGHT) * _mobileScale;
        unit = Mathf.Min(unit, (safe.width - 24f) / width, (safe.height - 24f) / height);
        if (unit <= 0f) return;
        Vector3 parent = panel.parent.lossyScale;
        var scale = new Vector3(unit / parent.x, unit / parent.y, 1f);
        if (panel.localScale != scale) panel.localScale = scale;
        var center = new Vector3(safe.center.x, safe.center.y, panel.position.z);
        if ((panel.position - center).sqrMagnitude > .001f) panel.position = center;
    }

    private static void LayoutQuitPanel(RectTransform panel)
    {
        ApplySprite(panel.GetComponent<Image>(), "Paper");
        panel.sizeDelta = new Vector2(520, 286);
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true)) label.maxVisibleCharacters = 0;
        var controller = panel.GetComponentInParent<CAudioSettingsUI>(true);
        var header = LayoutDecoration(panel, "Localized Quit Header", "Gold", 0, -94, 372, 62);
        LocalizedText(controller, header.rectTransform, "Quit Caption", "settings.quit.question", "게임을 종료할까요?", 0, 0, 342, 44, 23);
        var notice = LocalizedText(controller, panel, "Quit Save Notice", "settings.quit.notice", "다시 시작하면 마지막 저장 지점으로 돌아가요.",
            0, -12, 450, 55, 19);
        notice.enableWordWrapping = true;
        var stay = LayoutChild(panel, "Cancel Quit", -105, 57, 206, 68);
        var exit = LayoutChild(panel, "Confirm Quit", 105, 57, 206, 68);
        ApplySprite(stay.GetComponent<Image>(), "Button");
        ApplySprite(exit.GetComponent<Image>(), "Gold");
        LocalizedText(controller, stay, "Stay Caption", "settings.quit.stay", "계속하기", 0, 0, 188, 52, 21);
        LocalizedText(controller, exit, "Exit Caption", "settings.quit.confirm", "종료", 0, 0, 188, 52, 21);
    }

    private static void LayoutVolumeRow(RectTransform panel, string name, string control, float y, CAudioSettingsUI controller)
    {
        var row = LayoutChild(panel, name, -134, y, 492, 56);
        var icon = LayoutChild(row, name + " Graphic", -170.5f, 0, 123, 50).GetComponent<Image>();
        icon.color = Color.clear;
        var iconVisual = MakeSettingsIcon(icon.rectTransform, "Volume Icon", -42, 0, 44, 44);
        bool music = name == "Music";
        LocalizedText(controller, icon.rectTransform, "Volume Caption", music ? "settings.music" : "settings.effects",
            music ? "배경음악" : "효과음", 24, 0, 76, 46, 16);
        var box = LayoutChild(row, "Volume Value", 201, 0, 64, 34);
        var percent = LayoutChild(box, "Percentage", 0, 0, 64, 34).GetComponent<TMP_Text>();
        percent.alignment = TextAlignmentOptions.Center;
        percent.enableAutoSizing = false;
        percent.fontSize = 17.8f;
        percent.color = _RUST;
        percent.fontStyle = FontStyles.Bold;
        var rect = LayoutChild(row, control, 26, 0, 266, 56);
        var slider = rect.GetComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        rect.GetComponent<Image>().color = Color.clear;
        var track = LayoutChild(rect, "Track", 0, 4, 244, 36);
        ApplySprite(track.GetComponent<Image>(), "RailOff");
        LayoutChild(track, "Fill Area", 0, 0, 244, 36);
        var fill = slider.fillRect.GetComponent<Image>();
        ApplySprite(fill, "RailOn");
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        slider.fillRect.anchorMin = Vector2.zero;
        slider.fillRect.anchorMax = Vector2.one;
        slider.fillRect.offsetMin = slider.fillRect.offsetMax = Vector2.zero;
        LayoutChild(rect, "Handle Slide Area", 0, 0, 232, 56);
        var knob = slider.handleRect;
        var handle = knob.GetComponent<Image>();
        knob.pivot = Vector2.one * 0.5f;
        knob.anchorMin = new Vector2(slider.normalizedValue, 0);
        knob.anchorMax = new Vector2(slider.normalizedValue, 1);
        knob.anchoredPosition = Vector2.zero;
        knob.sizeDelta = new Vector2(56, 0);
        string active = name + "On";
        string muted = name + "Off";
        float previousVolume = 1f;

        void RefreshVolume(float volume)
        {
            bool on = volume > 0f;

            if (on)
                previousVolume = volume;

            SetSettingsIcon(iconVisual, on ? active : muted, new Rect(0, 0, .40f, 1));
            ApplySprite(handle, on ? "KnobOn" : "KnobOff");
        }

        icon.raycastTarget = true;
        var mute = icon.GetComponent<Button>();
        if (mute == null) mute = icon.gameObject.AddComponent<Button>();
        mute.transition = Selectable.Transition.None;
        mute.targetGraphic = icon;
        mute.onClick.AddListener(() => slider.value = slider.value > 0f ? 0f : previousVolume);
        slider.onValueChanged.AddListener(RefreshVolume);
        RefreshVolume(slider.value);
        fill.fillAmount = slider.normalizedValue;
    }
}
