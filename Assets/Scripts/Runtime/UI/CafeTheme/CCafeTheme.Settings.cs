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

        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.name != "Percentage")
                label.maxVisibleCharacters = 0;
        }

        var accent = panel.Find("Heading Accent");

        if (accent != null)
            accent.gameObject.SetActive(false);

        var close = LayoutChild(panel, "Close Audio Settings", 369, -223, 54, 56);
        close.Find("Close Graphic").GetComponent<Image>().enabled = false;
        ApplySprite(close.GetComponent<Image>(), "MixerClose");
        var quit = LayoutChild(panel, "Quit Game", 265, 165, 214, 72);
        ApplySprite(quit.GetComponent<Image>(), "MixerQuit");
        LayoutVolumeRow(panel, "Music", "BGM Volume", -123);
        LayoutVolumeRow(panel, "Effects", "SE Volume", -54);
        string[] options =
        {
            "Bloom",
            "Shadow Lite",
            "3D Render Lite"
        };

        for (int i = 0; i < options.Length; i++)
        {
            string item = options[i];
            var row = LayoutChild(panel, item, 263.5f, -119.5f + 72 * i, 227, 55);

            if (row == null)
                continue;

            var toggle = LayoutChild(row, item + " Switch", 0, 0, 227, 55).GetComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            toggle.transform.Find("Thumb").GetComponent<Image>().enabled = false;
            _optionSwitches[toggle.image] = (toggle, "Switch" + i + "On", "Switch" + i + "Off");
            _dynamicImages.Add((toggle.image, toggle.image.name));
        }

        var group = LayoutChild(panel, "Band Instrument Test", -134, 117.5f, 452, 159);
        EBandInstrument[] instruments =
        {
            EBandInstrument.Piano,
            EBandInstrument.Bass,
            EBandInstrument.Violin,
            EBandInstrument.Saxophone
        };

        for (int i = 0; i < instruments.Length; i++)
        {
            var card = LayoutChild(group, "Band Test - " + instruments[i], -169.5f + 113 * i, 0, 109, 159);
            var image = card.GetComponent<Image>();
            var lockBadge = LayoutDecoration(card, "Band Locked Badge", "Card", 0, 47, 90, 41);
            lockBadge.color = new Color32(224, 207, 180, 255);
            var lockLabel = LayoutLabel(lockBadge.rectTransform, "Band Locked Label", 0, 0, 84, 30, 18, _HINT);
            lockLabel.text = "미해금";
            lockLabel.maxVisibleCharacters = int.MaxValue;
            lockBadge.gameObject.SetActive(CSoundManager.Instance?.IsBandInstrumentUnlocked(instruments[i]) != true);
            _bandSwitches[image] = (instruments[i], "Band" + i + "On", "Band" + i + "Off", lockBadge.gameObject);
            _dynamicImages.Add((image, image.name));
        }

        foreach (var control in panel.GetComponentsInChildren<Selectable>(true))
        {
            var colors = control.colors;
            colors.disabledColor = colors.normalColor;
            control.colors = colors;
        }
    }

    private static void LayoutVolumeRow(RectTransform panel, string name, string control, float y)
    {
        var row = LayoutChild(panel, name, -134, y, 492, 56);
        var icon = LayoutChild(row, name + " Graphic", -170.5f, 0, 123, 50).GetComponent<Image>();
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

            ApplySprite(icon, on ? active : muted);
            ApplySprite(handle, on ? "KnobOn" : "KnobOff");
        }

        icon.raycastTarget = true;
        var mute = icon.GetComponent<Button>() ?? icon.gameObject.AddComponent<Button>();
        mute.targetGraphic = icon;
        mute.onClick.AddListener(() => slider.value = slider.value > 0f ? 0f : previousVolume);
        slider.onValueChanged.AddListener(RefreshVolume);
        RefreshVolume(slider.value);
        fill.fillAmount = slider.normalizedValue;
    }
}
