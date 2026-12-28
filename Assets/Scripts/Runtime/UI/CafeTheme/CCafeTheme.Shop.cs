using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CCafeTheme
{
    private static readonly string[] _TABS =
    {
        "Shop",
        "Snacks",
        "Drinks",
        "Machines"
    };

    private static int FindFurnitureIndex(string title)
    {
        var items = CCafeFurnitureRules.Items;

        for (int i = 0; i < items.Length; i++)
        {
            if (!items[i].RewardOnly && (items[i].Name == title || items[i].DisplayName == title))
                return i;
        }

        return -1;
    }

    private static void LayoutFurniture(Image image)
    {
        var panel = image.rectTransform;
        var heading = panel.Find("Title").GetComponent<TMP_Text>();
        var actions = (RectTransform)panel.Find("Actions");
        var balanceBadge = panel.Find("Shop balance badge");

        if (balanceBadge.gameObject.activeSelf)
            balanceBadge.gameObject.SetActive(false);

        if (IsLocaleText(heading.text, "BGM 변경"))
        {
            LayoutPanel(image, "SheetDetail", "PlainTab", 520, 340, "Close");
            LayoutChild(panel, "Sheet Title", 0, -145, 206, 67);
            var title = LayoutLabel(panel, "Title", 0, -145, 185, 31, 23, _COFFEE);
            title.maxVisibleCharacters = int.MaxValue;
            title.transform.SetAsLastSibling();
            SetRect(actions, 0, 0, 520, 340);
            var plate = LayoutChild(actions, "Furniture preview", 0, -35, 152, 132);
            if (plate != null)
            {
                plate.GetComponent<Image>().color = Color.clear;
                var thumbnail = LayoutChild(plate, "Model thumbnail", 0, 0, 152, 132);
                if (thumbnail != null) FitThumbnail(thumbnail, 152, 132);
            }
            var message = LayoutLabel(panel, "Subtitle", 0, 98, 454, 72, 23, _HINT);
            message.enableWordWrapping = true;
            message.maxVisibleCharacters = int.MaxValue;
            return;
        }

        bool shop = IsLocaleText(heading.text, "가구 상점");
        bool inventory = IsLocaleText(heading.text, "가구 배치");
        bool music = heading.text.StartsWith("축음기 ·") || heading.text.StartsWith("Gramophone ·");

        if (!shop && !inventory && !music)
        {
            int index = FindFurnitureIndex(heading.text);
            LayoutPanel(image, "SheetDetail", index < 0 ? "PlainTab" : "Detail" + index, 520, 387, "Close");
            heading.maxVisibleCharacters = index < 0 ? int.MaxValue : 0;

            if (index < 0)
            {
                LayoutChild(panel, "Sheet Title", 0, -169, 206, 67);
                LayoutLabel(panel, "Title", 0, -169, 164, 31, 21, _COFFEE).transform.SetAsLastSibling();
            }

            LayoutLabel(panel, "Subtitle", 0, -113.5f, 454, 33, 16, _HINT);
            SetRect(actions, 0, 0, 520, 387);
            var plate = LayoutChild(actions, "Furniture preview", 0, -37.5f, 141, 120);

            if (plate != null)
            {
                plate.GetComponent<Image>().color = Color.clear;
                var preview = LayoutChild(plate, "Model thumbnail", 0, 0, 141, 120);

                if (preview != null)
                    FitThumbnail(preview, 141, 120);
            }

            bool placed = VisibleRows(actions) > 1;
            LayoutButton(actions, "Row 1", placed ? "MoveItem" : "ChooseSpot", placed ? -115 : 0, 57.5f,
                placed ? 202 : 254, 46);

            if (placed)
                LayoutButton(actions, "Row 2", "StoreItem", 109, 57.5f, 214, 46);

            LayoutButton(actions, "Control 1", "InventoryBack", 0, 126.5f, 190, 42);

            return;
        }

        heading.maxVisibleCharacters = 0;
        float height = shop ? 604 : music ? 545 : 418;
        float width = music ? 640 : 812;
        string sheet = shop ? "SheetStore" : music ? "SheetTrack" : "SheetInventory";
        string tab = shop ? "TabStore" : music ? "TabRecord" : "TabInventory";
        LayoutPanel(image, sheet, tab, width, height, "Close");
        SetRect(actions, 0, 0, width, height);
        LayoutLabel(panel, "Subtitle", 0, (music ? 151 : 82) - height / 2, width - 70, 30, 15, _HINT);
        int rows = VisibleRows(actions);

        if (music)
        {
            for (int i = 0; i < 3; i++)
            {
                string key = "Control " + (i + 1);
                bool active = !actions.Find(key).GetComponent<Button>().interactable;
                LayoutButton(actions, key, "Group" + (i + 3) + (active ? "Lit" : "Base"), -177.5f + 177 * i, -173, 165,
                    43);
            }

            for (int i = 0; i < rows; i++)
            {
                var row = LayoutChild(actions, "Row " + (i + 1), 0, -70 + 53 * i, 532, 51);

                if (row.Find("Track") != null)
                    continue;

                var track = row.Find("Track name");
                bool purchase = track == null;
                var text = (purchase ? row.Find("Label") : track).GetComponent<TMP_Text>();
                bool selected = !purchase && (text.fontStyle & FontStyles.Bold) != 0;
                bool unlocked = selected || row.GetComponent<Button>().interactable;
                string title = text.text;
                string state = string.Empty;
                int separator = purchase ? title.LastIndexOf('·') : -1;

                if (!purchase)
                    state = selected ? CLocale.Get("ui.theme.track_selected", "선택됨") : unlocked ? CLocale.Get("ui.theme.track_select", "선택") : CLocale.Get("ui.theme.track_not_owned", "미구매");

                else if (separator > 0 && separator < title.Length - 1)
                {
                    state = title.Substring(separator + 1).TrimStart();
                    title = title.Substring(0, separator).TrimEnd();
                }

                text.maxVisibleCharacters = 0;
                SetBackground(row, selected ? "AlbumLit" : "AlbumBase");
                LayoutDecoration(row, "Disc", unlocked ? "DiscLit" : "DiscBase", -233, 0, 32, 32);

                bool fullWidth = string.IsNullOrEmpty(state);
                LayoutLabel(row, "Track", fullWidth ? 20 : -58, 0, fullWidth ? 446 : 290, 30, 18,
                    unlocked ? _COFFEE : _HINT, TextAlignmentOptions.Left).text = title;
                LayoutLabel(row, "State", 194, 0, 122, 31, 16, _RUST).text = state;
            }

            return;
        }

        if (inventory)
        {
            for (int i = 0; i < 3; i++)
            {
                string key = "Category tab " + (i + 1);
                bool current = !actions.Find(key).GetComponent<Button>().interactable;
                LayoutButton(actions, key, "Group" + i + (current ? "Lit" : "Base"), -162.5f + i * 162, -83, 149, 42);
            }
        }

        LayoutButton(actions, "Control 1", shop ? "ToPlace" : "ToShop", 0, height / 2 - 54.5f, 226, 49);

        for (int i = 0; i < rows; i++)
        {
            float step = rows > 4 && inventory ? 145f : 184f;
            float x = shop ? (i % 3 - 1) * 246 : (i - (rows - 1) * 0.5f) * step;
            var row = LayoutChild(actions, "Row " + (i + 1), x, shop ? -129.5f + i / 3 * 139 : 31, shop ? 240 : step - 6,
                shop ? 135 : 152);
            SetBackground(row, shop ? "CabinetBase" : "InventoryBase");
            float iconWidth = shop ? 102 : 112;
            float iconHeight = shop ? 98 : 88;
            var icon = LayoutChild(row, "Model thumbnail", shop ? -55 : 0, shop ? -1.5f : -23, iconWidth, iconHeight);

            if (icon != null)
                FitThumbnail(icon, iconWidth, iconHeight);

            LayoutLabel(row, "Name", shop ? 50 : 0, shop ? -21.5f : 31, shop ? 110 : Mathf.Min(148, step - 14), 27, shop ? 19 : rows > 4 ? 16 : 18, _INK);
            var status = LayoutChild(row, "Price or status badge", shop ? 50 : 0, shop ? 19.5f : 54, shop ? 96 : Mathf.Min(144, step - 16),
                shop ? 34 : 23);
            var detail = LayoutLabel(status, "Price or status", 0, 0, shop ? 91 : 135, 22, shop ? 16 : 15,
                shop ? _MILK : _RUST);

            if (shop)
                SetBackground(status, IsLocaleText(detail.text, "구매 완료") ? "PriceBase" : "PriceLit");

            else
            {
                status.GetComponent<Image>().color = Color.clear;

                if (IsLocaleText(detail.text, "미구매"))
                    detail.color = _HINT;
            }

            var button = row.GetComponent<Button>();

            if (!button.interactable)
            {
                button.transition = Selectable.Transition.None;
                row.GetComponent<Image>().canvasRenderer.SetColor(Color.white);
            }
        }
    }

    private static void LayoutUpgrades(Image image)
    {
        var panel = image.rectTransform;
        LayoutPanel(image, "SheetUp", "TabUp", 707, 425, "Close Upgrades");
        HideText(panel, "Title");
        int tab = 0;

        for (int i = 0; i < _TABS.Length; i++)
        {
            string key = "Tab " + _TABS[i];
            bool active = !panel.Find(key).GetComponent<Button>().interactable;

            if (active)
                tab = i;

            LayoutButton(panel, key, "Upgrade" + i + (active ? "Lit" : "Base"), -238.5f + 159 * i, -116.5f, 148, 42);
        }

        var tip = LayoutChild(panel, "Upgrade Tooltip", 0, 139, 663, 92);
        tip.GetComponent<Image>().color = Color.clear;
        LayoutLabel(tip, "Tooltip Title", 0, -14, 643, 25, 18, _RUST);
        LayoutLabel(tip, "Tooltip Effect", 0, 13, 643, 33, 15, _HINT);
        var help = LayoutLabel(panel, "Upgrade Help", 0, 148.5f, 650, 32, 16, _HINT);
        bool showHelp = tab == 0 && !tip.gameObject.activeSelf && !UnityEngine.Device.Application.isMobilePlatform;
        help.text = showHelp ? CLocale.Get("ui.theme.upgrade_help", "항목에 마우스를 올리면 다음 단계의 효과를 볼 수 있어요.") : "";
        LayoutDecoration(panel, "Empty", tab == 1 ? "EmptySnack" : null, 0, 38, 356, 164);

        if (tab == 3)
        {
            var stock = LayoutChild(panel, "Machine Shop", 0, 0, 707, 425);
            LayoutLabel(stock, "Machine Shop Hint", 0, 163.5f, 590, 32, 16, _HINT);

            int index = 0;

            var viewport = LayoutChild(stock, "Machine Viewport", 0, 29, 638, 214);
            var content = viewport.GetComponent<ScrollRect>().content;
            float height = ((content.childCount + 2) / 3) * 107f;
            content.sizeDelta = new Vector2(638, height);
            foreach (RectTransform rect in content)
            {
                if (!rect.gameObject.activeSelf || !rect.TryGetComponent<Button>(out _))
                    continue;

                SetRect(rect, -211.5f + 211 * (index % 3), 53.5f - height * 0.5f + 107 * (index / 3), 206, 100);
                index++;
                SetBackground(rect, "BuyBase");
                var label = rect.Find("Label").GetComponent<TMP_Text>();
                label.maxVisibleCharacters = 0;
                int split = label.text.IndexOf('\n');

                if (split < 0)
                    continue;

                var icon = LayoutChild(rect, "Machine Icon", -58, -10, 65, 65).GetComponent<RawImage>();
                FitThumbnail(icon.rectTransform, 65, 65);
                LayoutLabel(rect, "Machine Count", -58, 31, 83, 22, 15.5f, _RUST);
                LayoutLabel(rect, "Machine Name", 34, -19, 113, 28, 18, _COFFEE).text = label.text.Substring(0, split);
                LayoutDecoration(rect, "Seal", "PriceLit", 34, 16, 93, 30);
                LayoutLabel(rect, "Amount", 34, 16, 88, 24, 16, _MILK).text = label.text.Substring(split + 1);
            }

            return;
        }

        var manager = CGameManager.Instance;

        if (manager == null)
            return;

        for (int i = 0; i < CCafeUpgradeCatalogSO.UpgradeCount; i++)
        {
            var upgrade = (ECafeUpgrade)i;
            var item = (RectTransform)panel.Find("Upgrade " + upgrade);

            if (item == null || !item.gameObject.activeSelf)
                continue;

            bool price = upgrade == ECafeUpgrade.DrinkPrice;
            SetRect(item, CCafeUpgradeUI.CardColumn(upgrade) * (CCafeUpgradeUI.IsDrinkUpgrade(upgrade) ? 242 : 159), 12.5f, price ? 228 : 152, 170);
            SetBackground(item, price ? "CostBase" : "LevelBase");
            var icon = LayoutChild(item, "Icon", 0, -43, 70, 61);

            if (price)
            {
                icon.GetComponent<Graphic>().enabled = false;
                LayoutDecoration(item, "Medal", "Medal", 0, -43, 68, 68);
            }

            var title = LayoutLabel(item, "Name", 0, 1, price ? 204 : 134, 27, 17.6f, _INK);
            title.text = manager.GetUpgradeDefinition(upgrade)?.DisplayName;
            LayoutLabel(item, "Level", 39, 24, 33, 19, 13.5f, _COFFEE);
            int tier = manager.GetUpgradeLevel(upgrade);
            LayoutDecoration(item, "Progress", "Bars" + tier, -13, 24, 68, 9);
            LayoutDecoration(item, "Seal", "PriceLit", 0, 54, 99, 30, true);
            var cost = LayoutLabel(item, "Cost", 0, 54, 89, 25, 16.7f, _MILK);

            if (cost.text == "—")
                cost.text = CLocale.Get("ui.theme.max_level", "최고 단계");
        }
    }
}
