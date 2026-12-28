using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CCafeUpgradeUI
{
    private static readonly Color Ink = new Color32(66, 41, 28, 255);
    private static readonly Color Gold = new Color32(255, 205, 118, 255);
    private const string PanelSprite = "Images/Settings/Panel";
    private const string ButtonSprite = "Images/Settings/ButtonBackground";
    private const string CloseSprite = "Images/Settings/Close";
    internal static bool IsDrinkUpgrade(ECafeUpgrade upgrade)
        => upgrade == ECafeUpgrade.DrinkPrice || upgrade == ECafeUpgrade.Fever;

    internal static float CardColumn(ECafeUpgrade upgrade)
    {
        switch (upgrade)
        {
            case ECafeUpgrade.Tray: return -1.5f;
            case ECafeUpgrade.Customers: return -0.5f;
            case ECafeUpgrade.Advertising: return 0.5f;
            case ECafeUpgrade.PathGuide: return 1.5f;
            case ECafeUpgrade.DrinkPrice: return -0.5f;
            default: return 0.5f;
        }
    }

    private enum Tab { Shop, Snacks, Drinks, Machines }

    private static readonly string[] TabNames = { "가게", "간식", "음료", "기계" };
    private static readonly Vector2 PanelSize = new Vector2(560f, 352f);
    private static readonly Color Unavailable = new Color32(121, 93, 77, 255);

    private readonly RectTransform _overlay;
    private readonly RectTransform _panel;
    private readonly RectTransform _tooltip;
    private readonly TextMeshProUGUI _tooltipTitle;
    private readonly TextMeshProUGUI _tooltipEffect;
    private int _hovered = -1;
    private readonly Button[] _tabButtons = new Button[TabNames.Length];
    private readonly TextMeshProUGUI[] _levels = new TextMeshProUGUI[CCafeUpgradeCatalogSO.UpgradeCount];
    private readonly TextMeshProUGUI[] _prices = new TextMeshProUGUI[CCafeUpgradeCatalogSO.UpgradeCount];
    private readonly Button[] _buyButtons = new Button[CCafeUpgradeCatalogSO.UpgradeCount];

    private readonly TMP_FontAsset _font;
    private readonly RectTransform _machinesPanel;
    private readonly ScrollRect _machineScroll;
    private readonly List<Button> _machineButtons = new List<Button>();
    private readonly List<RawImage> _machineIcons = new List<RawImage>();
    private readonly List<TextMeshProUGUI> _machineCounts = new List<TextMeshProUGUI>();
    private readonly List<TextMeshProUGUI> _machineLabels = new List<TextMeshProUGUI>();
    private readonly List<CMachineSO> _machines = new List<CMachineSO>();
    private readonly TextMeshProUGUI _machineHint;

    public bool IsOpen => _overlay.gameObject.activeInHierarchy;

    public CCafeUpgradeUI(RectTransform parent, TMP_FontAsset font, Action close)
    {
        _font = font;
        _overlay = MakeRect("Upgrade Overlay", parent);
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = _overlay.offsetMax = Vector2.zero;
        _overlay.gameObject.AddComponent<Image>().color = new Color32(21, 16, 12, 148);

        _panel = MakeRect("Cafe Upgrades", _overlay);
        _panel.sizeDelta = PanelSize;
        ApplySprite(_panel.gameObject.AddComponent<Image>(), PanelSprite, new Color32(255, 239, 207, 255), 1.8f);
        Label("Title", _panel, font, CLocale.Get("ui.upgrade.caf_upgrades", "카페 업그레이드"), 29, new Vector2(0f, 138f),
            new Vector2(404f, 42f), TextAlignmentOptions.Center);

        for (int index = 0; index < TabNames.Length; index++)
        {
            Tab tab = (Tab)index;
            _tabButtons[index] = MakeButton("Tab " + tab, _panel, font, CLocale.Translate(TabNames[index]),
                new Vector2((index - 1.5f) * 122f, 91f), new Vector2(110f, 38f),
                () =>
                {
                    CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
                    SelectTab(tab);
                }, out _);
        }

        for (int index = 0; index < _buyButtons.Length; index++)
        {
            int tileIndex = index;
            ECafeUpgrade upgrade = (ECafeUpgrade)index;
            RectTransform tile = MakeRect("Upgrade " + upgrade, _panel);
            tile.anchoredPosition = new Vector2(CardColumn(upgrade) * 125f, 8f);
            tile.sizeDelta = new Vector2(116f, 122f);
            Image background = tile.gameObject.AddComponent<Image>();
            ApplySprite(background, PanelSprite, new Color32(249, 220, 172, 255), 3.2f);

            Button button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (CGameManager.Instance?.TryBuyUpgrade(upgrade) != true) return;
                CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
                Refresh();
            });
            _buyButtons[index] = button;

            RectTransform iconRect = MakeRect("Icon", tile);
            iconRect.anchoredPosition = new Vector2(0f, 22f);
            iconRect.sizeDelta = new Vector2(60f, 60f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = CGameManager.Instance?.GetUpgradeDefinition(upgrade)?.Icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = icon.sprite != null;

            _prices[index] = Label("Cost", tile, font, "", 23, new Vector2(0f, -21f),
                new Vector2(104f, 28f), TextAlignmentOptions.Center);
            _levels[index] = Label("Level", tile, font, "", 19, new Vector2(0f, -45f),
                new Vector2(104f, 22f), TextAlignmentOptions.Center);

            // 버튼이 비활성화되어도 툴팁은 표시해야 하므로 포인터 이벤트를 따로 처리합니다.
            EventTrigger hover = tile.gameObject.AddComponent<EventTrigger>();
            AddHover(hover, EventTriggerType.PointerEnter, () => ShowTooltip(tileIndex));
            AddHover(hover, EventTriggerType.PointerExit, () =>
            {
                if (_hovered == tileIndex) HideTooltip();
            });
        }

        _machinesPanel = MakeRect("Machine Shop", _panel);
        _machinesPanel.sizeDelta = new Vector2(520f, 220f);
        _machinesPanel.anchoredPosition = new Vector2(0f, -40f);
        RectTransform viewport = MakeRect("Machine Viewport", _machinesPanel);
        viewport.sizeDelta = new Vector2(520f, 174f);
        viewport.anchoredPosition = new Vector2(0f, 15f);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        _machineScroll = viewport.gameObject.AddComponent<ScrollRect>();
        _machineScroll.horizontal = false;
        _machineScroll.movementType = ScrollRect.MovementType.Clamped;
        _machineScroll.scrollSensitivity = 36f;
        _machineScroll.viewport = viewport;
        _machineScroll.content = MakeRect("Cards", viewport);
        _machineScroll.content.anchorMin = _machineScroll.content.anchorMax =
            _machineScroll.content.pivot = new Vector2(0.5f, 1f);
        _machineHint = Label("Machine Shop Hint", _machinesPanel, font, "", 17,
            new Vector2(0f, -100f), new Vector2(510f, 28f), TextAlignmentOptions.Center);
        _machinesPanel.gameObject.SetActive(false);

        _tooltip = MakeRect("Upgrade Tooltip", _panel);
        _tooltip.anchoredPosition = new Vector2(0f, -118f);
        _tooltip.sizeDelta = new Vector2(500f, 74f);
        Image tooltipBackground = _tooltip.gameObject.AddComponent<Image>();
        ApplySprite(tooltipBackground, PanelSprite, new Color32(255, 239, 207, 255), 3f);
        tooltipBackground.raycastTarget = false;
        _tooltipTitle = Label("Tooltip Title", _tooltip, font, "", 21, new Vector2(0f, 15f),
            new Vector2(476f, 24f), TextAlignmentOptions.Center);
        _tooltipTitle.color = new Color32(115, 65, 33, 255);
        _tooltipEffect = Label("Tooltip Effect", _tooltip, font, "", 18, new Vector2(0f, -13f),
            new Vector2(476f, 31f), TextAlignmentOptions.Center);
        _tooltipEffect.color = Ink;
        _tooltipEffect.enableWordWrapping = true;
        HideTooltip();

        Button closeButton = MakeButton("Close Upgrades", _panel, font, "", new Vector2(231f, 136f),
            new Vector2(39f, 39f), close, out TextMeshProUGUI closeLabel);
        Image closeGraphic = (Image)closeButton.targetGraphic;
        ApplySprite(closeGraphic, CloseSprite, Gold);
        closeGraphic.preserveAspect = closeGraphic.sprite != null;
        closeLabel.text = closeGraphic.sprite == null ? "X" : "";
        _overlay.gameObject.SetActive(false);
    }

    public void Open()
    {
        _overlay.SetAsLastSibling();
        EventSystem.current?.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(true);
        SelectTab(Tab.Shop);
        Refresh();
    }

    public void Close()
    {
        HideTooltip();
        EventSystem.current?.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(false);
    }

    public void RefreshLayout()
    {
        if (!IsOpen) return;
        Vector2 available = _overlay.rect.size - new Vector2(24f, 24f);
        if (available.x <= 0f || available.y <= 0f) return;
        float scale = Mathf.Min(1f, available.x / PanelSize.x, available.y / PanelSize.y);
        _panel.localScale = new Vector3(scale, scale, 1f);
    }

    private void SelectTab(Tab tab)
    {
        HideTooltip();
        for (int index = 0; index < _tabButtons.Length; index++)
        {
            bool selected = index == (int)tab;
            Button button = _tabButtons[index];
            button.interactable = !selected;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color32(255, 213, 137, 255);
            button.colors = colors;
        }

        for (int index = 0; index < _buyButtons.Length; index++)
        {
            bool drink = IsDrinkUpgrade((ECafeUpgrade)index);
            bool hasData = CGameManager.Instance?.GetUpgradeDefinition((ECafeUpgrade)index) != null;
            bool visible = hasData && (drink ? tab == Tab.Drinks : tab == Tab.Shop);
            _buyButtons[index].gameObject.SetActive(visible);
        }

        _machinesPanel.gameObject.SetActive(tab == Tab.Machines);
        if (tab == Tab.Machines)
        {
            BuildMachineCards();
            RefreshMachineCards();
        }
    }

    private void BuildMachineCards()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;

        _machines.Clear();
        foreach (CMachineSO machine in Resources.LoadAll<CMachineSO>("SODatas/MachineSO"))
            if (manager.IsInstallableMachine(machine)) _machines.Add(machine);
        _machines.Sort((a, b) => a.Id.CompareTo(b.Id));

        for (int i = _machineButtons.Count; i < _machines.Count; i++)
        {
            int index = i;
            Button button = MakeButton("Buy Machine " + i, _machineScroll.content, _font, "",
                Vector2.zero, new Vector2(164f, 76f),
                () =>
                {
                    if (index >= _machines.Count || CGameManager.Instance?.TryBuyMachine(_machines[index]) != true)
                        return;
                    CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
                    RefreshMachineCards();
                }, out TextMeshProUGUI label);
            label.fontSizeMax = 19;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.anchoredPosition = new Vector2(21f, 0f);
            label.rectTransform.sizeDelta = new Vector2(106f, 48f);

            RectTransform iconRect = MakeRect("Machine Icon", button.transform);
            iconRect.anchoredPosition = new Vector2(-54f, 0f);
            RawImage icon = iconRect.gameObject.AddComponent<RawImage>();
            icon.raycastTarget = false;
            _machineIcons.Add(icon);
            _machineCounts.Add(Label("Machine Count", button.transform, _font, "", 18,
                new Vector2(-54f, -25f), new Vector2(52f, 20f), TextAlignmentOptions.Center));
            _machineButtons.Add(button);
            _machineLabels.Add(label);
        }

        _machineScroll.StopMovement();
        _machineScroll.content.anchoredPosition = Vector2.zero;
        float height = ((_machines.Count + 2) / 3) * 86f;
        _machineScroll.content.sizeDelta = new Vector2(520f, height);
        for (int i = 0; i < _machineButtons.Count; i++)
        {
            bool visible = i < _machines.Count;
            _machineButtons[i].gameObject.SetActive(visible);
            if (!visible) continue;

            RectTransform card = (RectTransform)_machineButtons[i].transform;
            card.anchoredPosition = new Vector2((i % 3 - 1) * 174f, height * 0.5f - 43f - i / 3 * 86f);
            card.sizeDelta = new Vector2(164f, 76f);
            _machineCounts[i].fontSizeMax = 18f;
            _machineLabels[i].fontSizeMax = 19f;
            RawImage icon = _machineIcons[i];
            icon.rectTransform.anchoredPosition = new Vector2(-54f, 10f);
            _machineCounts[i].rectTransform.anchoredPosition = new Vector2(-54f, -25f);
            icon.texture = Resources.Load<Texture2D>(MachineIconPath(_machines[i].InstallationCondition));
            icon.enabled = icon.texture != null;
            if (icon.enabled)
            {
                Vector2 size = new Vector2(icon.texture.width, icon.texture.height);
                icon.rectTransform.sizeDelta = size * ((44f) / Mathf.Max(size.x, size.y));
            }
        }
    }

    private static string MachineIconPath(EMachineAvailable type)
    {
        switch (type)
        {
            case EMachineAvailable.Coffee: return "Icon/CoffeeMachine";
            case EMachineAvailable.Water: return "Icon/WaterDispenser";
            case EMachineAvailable.Milk: return "Icon/MilkMachine";
            case EMachineAvailable.Chocolate: return "Icon/ChocolateMachine";
            case EMachineAvailable.Matcha: return "Icon/MatchaMachine";
            case EMachineAvailable.IcedTea: return "Icon/IcedTeaMachine";
            case EMachineAvailable.FruitJuicer: return "Icon/FruitJuicer";
            default: return "Icon/MachineUpgrade";
        }
    }

    private void RefreshMachineCards()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;
        for (int i = 0; i < _machines.Count; i++)
        {
            CMachineSO machine = _machines[i];
            int owned = manager.GetOwnedMachineCount(machine);
            string action = owned >= CGameManager.MachinePurchaseLimit ? CLocale.Get("ui.upgrade.purchase_limit", "구매 한도") : $"{CGameManager.ExtraMachinePrice} G";
            _machineLabels[i].text = $"{machine.BasicName}\n{action}";
            _machineCounts[i].text = $"{owned}/{CGameManager.MachinePurchaseLimit}";
            bool canBuy = manager.CanBuyMachine(machine);
            _machineButtons[i].interactable = canBuy;
            _machineIcons[i].color = canBuy ? Color.white : new Color(1f, 1f, 1f, 0.65f);
        }
        _machineHint.text = manager.Balance < CGameManager.ExtraMachinePrice
            ? CLocale.Get("ui.upgrade.not_enough_gold", "보유금이 부족해요.") : CLocale.Get("ui.upgrade.purchased_machines_go_into_storage", "구매한 기계는 보관함에 들어가요.");
    }

    private void Refresh()
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;

        for (int index = 0; index < _buyButtons.Length; index++)
        {
            ECafeUpgrade upgrade = (ECafeUpgrade)index;
            int level = manager.GetUpgradeLevel(upgrade);
            int price = manager.GetUpgradePrice(upgrade);
            bool canBuy = price > 0 && manager.Balance >= price;
            int maxLevel = manager.GetUpgradeDefinition(upgrade)?.MaxLevel ?? 0;
            _levels[index].text = $"{level}/{maxLevel}";
            _prices[index].text = price > 0 ? $"{price:N0} G" : "—";
            _prices[index].color = canBuy ? Ink : Unavailable;
            _buyButtons[index].interactable = canBuy;
        }

        if (_hovered >= 0) ShowTooltip(_hovered);
        RefreshLayout();
    }

    private void ShowTooltip(int index)
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return;

        ECafeUpgrade upgrade = (ECafeUpgrade)index;
        CCafeUpgradeDefinition definition = manager.GetUpgradeDefinition(upgrade);
        if (definition == null) return;

        _hovered = index;
        int level = manager.GetUpgradeLevel(upgrade);
        int price = manager.GetUpgradePrice(upgrade);
        string current = Describe(manager, upgrade, level);
        string status = price <= 0 ? string.Format(CLocale.Get("ui.upgrade.0_max_level", "{0} · 최고 단계"), current) : $"{current} → {Describe(manager, upgrade, level + 1)}";
        if (price > manager.Balance) status += CLocale.Get("ui.upgrade.not_enough_gold_189", " · 보유금 부족");
        _tooltipTitle.text = $"{definition.DisplayName} · {status}";
        if (upgrade == ECafeUpgrade.Fever)
        {
            int preview = price > 0 ? level + 1 : level;
            var fever = manager.GetFeverSettings(preview);
            float interval = manager.VisitInterval(manager.GetUpgradeLevel(ECafeUpgrade.Advertising), preview);
            _tooltipEffect.text = string.Format(CLocale.Get("ui.upgrade.cup_speed_0_new_guests_every_1_0_s_charge_2", "컵 속도 +{0}% · 손님 {1:0.#}초마다 · 충전량 +{2}%"), fever.CupSpeedBonusPercent, interval, fever.ChargeBonusPercent);
        }
        else _tooltipEffect.text = definition.Description;
        _tooltip.gameObject.SetActive(true);
    }

    private void HideTooltip()
    {
        _hovered = -1;
        _tooltip.gameObject.SetActive(false);
    }

    private static void AddHover(EventTrigger target, EventTriggerType eventType, Action callback)
    {
        var entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(_ => callback());
        target.triggers.Add(entry);
    }

    private static string Describe(CGameManager manager, ECafeUpgrade upgrade, int level)
    {
        int value = manager.GetUpgradeValue(upgrade, level);
        switch (upgrade)
        {
            case ECafeUpgrade.Tray: return string.Format(CLocale.Get("ui.upgrade.0_cups", "{0}잔"), value);
            case ECafeUpgrade.Advertising: return string.Format(CLocale.Get("ui.upgrade.visit_interval", "{0:0.#}초마다"), manager.VisitInterval(level));
            case ECafeUpgrade.Customers: return string.Format(CLocale.Get("ui.upgrade.0_guests", "{0}명"), value);
            case ECafeUpgrade.Fever: return level == 0 ? CLocale.Get("ui.upgrade.locked", "잠김") : string.Format(CLocale.Get("ui.upgrade.0_0_s_1_g", "{0:0}초 / +{1}G"), manager.GetFeverSettings(level).Duration, value);
            case ECafeUpgrade.DrinkPrice: return string.Format(CLocale.Get("ui.upgrade.sale_price_0", "판매가 +{0}%"), value);
            default: return string.Format(CLocale.Get("ui.upgrade.0_times", "{0}회"), value);
        }
    }

    public static Button CreateEntry(RectTransform parent, TMP_FontAsset font, Action open)
    {
        Button button = MakeButton("Open Upgrades", parent, font, CLocale.Get("ui.upgrade.upgrades", "업그레이드"), Vector2.zero,
            CCafeSecondaryButton.Size, open, out TextMeshProUGUI label);
        CCafeSecondaryButton.ApplySurface(button.targetGraphic as Image);
        CCafeSecondaryButton.ApplyLabel(label);
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -48f);
        return button;
    }

    private static Button MakeButton(string name, Transform parent, TMP_FontAsset font, string value,
        Vector2 position, Vector2 size, Action click, out TextMeshProUGUI label)
    {
        RectTransform rect = MakeRect(name, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = rect.gameObject.AddComponent<Image>();
        ApplySprite(image, ButtonSprite, Gold);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());
        label = Label("Label", rect, font, value, 21, Vector2.zero, size - new Vector2(8f, 4f),
            TextAlignmentOptions.Center);
        return button;
    }

    private static void ApplySprite(Image image, string path, Color fallback, float borderScale = 1f)
    {
        Sprite sprite = Resources.Load<Sprite>(path);
        image.sprite = sprite;
        image.color = sprite != null ? Color.white : fallback;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = borderScale;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, TMP_FontAsset font, string text,
        int fontSize, Vector2 position, Vector2 size, TextAlignmentOptions alignment)
    {
        RectTransform rect = MakeRect(name, parent);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI result = rect.gameObject.AddComponent<TextMeshProUGUI>();
        result.font = font;
        result.text = text;
        result.fontSize = fontSize;
        result.fontSizeMin = 14f;
        result.fontSizeMax = fontSize;
        result.enableAutoSizing = true;
        result.enableWordWrapping = false;
        result.color = Ink;
        result.alignment = alignment;
        result.raycastTarget = false;
        return result;
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        return rect;
    }
}
