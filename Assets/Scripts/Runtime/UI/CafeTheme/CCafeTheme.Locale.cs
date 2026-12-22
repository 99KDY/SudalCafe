using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CCafeTheme
{
    // English uses the existing blank cream/gold paper art and a real localized label.
    // The original Korean illustrations are unchanged and restored on a language switch.
    private static readonly Dictionary<string, (string blank, string key, string korean)> _localizedArt = new()
    {
        ["Start"] = ("Gold", "ui.art.start", "게임 시작"),
        ["Logo"] = ("Paper", "ui.art.logo", "퐁당! 수달카페"),
        ["Settings"] = ("Button", "ui.art.settings", "설정"),
        ["GearLabel"] = ("Button", "ui.art.gearlabel", "설정"),
        ["AdvanceLine"] = ("Gold", "ui.art.advanceline", "다음 ›"),
        ["EndLine"] = ("Gold", "ui.art.endline", "마치기"),
        ["ApplyMenu"] = ("Gold", "ui.art.applymenu", "영업 시작"),
        ["Arrange"] = ("Button", "ui.art.arrange", "가구 배치"),
        ["BackItem"] = ("Button", "ui.art.backitem", "돌아가기"),
        ["Book"] = ("Button", "ui.art.book", "레시피 북"),
        ["RecipeBtn"] = ("Button", "ui.art.recipebtn", "레시피 북"),
        ["BoriName"] = ("PlainTab", "ui.art.boriname", "보리"),
        ["SodamName"] = ("PlainTab", "ui.art.sodamname", "소담"),
        ["BrowseCafe"] = ("Gold", "ui.art.browsecafe", "카페 둘러보기"),
        ["BrowseCafeTouch"] = ("Gold", "ui.art.browsecafetouch", "카페 둘러보기"),
        ["ChooseSpot"] = ("Gold", "ui.art.choosespot", "설치 위치 고르기"),
        ["ConfirmNo"] = ("Button", "ui.art.confirmno", "취소"),
        ["ConfirmYes"] = ("Gold", "ui.art.confirmyes", "영업 시작"),
        ["Detail0"] = ("PlainTab", "ui.art.detail0", "피아노"),
        ["Detail1"] = ("PlainTab", "ui.art.detail1", "바이올린"),
        ["Detail2"] = ("PlainTab", "ui.art.detail2", "베이스"),
        ["Detail3"] = ("PlainTab", "ui.art.detail3", "색소폰"),
        ["Detail4"] = ("PlainTab", "ui.art.detail4", "책장"),
        ["Detail5"] = ("PlainTab", "ui.art.detail5", "체스 테이블"),
        ["Detail6"] = ("PlainTab", "ui.art.detail6", "꽃병"),
        ["Detail7"] = ("PlainTab", "ui.art.detail7", "축음기"),
        ["Detail8"] = ("PlainTab", "ui.art.detail8", "여울이 금동상"),
        ["DrawerButton"] = ("Button", "ui.art.drawerbutton", "배치"),
        ["DrawerTop"] = ("HelpTop", "ui.art.drawertop", "기계 배치"),
        ["EmptySnack"] = ("HelpSide", "ui.art.emptysnack", "지금은 업그레이드 간식이 없어요."),
        ["Erase1"] = ("PlainTab", "ui.art.erase1", "1번 세이브를 삭제할까요?"),
        ["Erase2"] = ("PlainTab", "ui.art.erase2", "2번 세이브를 삭제할까요?"),
        ["Erase3"] = ("PlainTab", "ui.art.erase3", "3번 세이브를 삭제할까요?"),
        ["EraseNo"] = ("Button", "ui.art.eraseno", "취소"),
        ["EraseYes"] = ("Gold", "ui.art.eraseyes", "삭제하기"),
        ["GuideLeft"] = ("Button", "ui.art.guideleft", "WASD / 방향키"),
        ["GuideRight"] = ("Button", "ui.art.guideright", "우클릭 드래그"),
        ["Intro"] = ("HelpTop", "ui.art.intro", "내일부터 영업 시작이야!"),
        ["InventoryBack"] = ("Button", "ui.art.inventoryback", "가구 목록"),
        ["Machines"] = ("Button", "ui.art.machines", "기계 관리"),
        ["MoveItem"] = ("Gold", "ui.art.moveitem", "옮기기"),
        ["NoMenu"] = ("Button", "ui.art.nomenu", "취소"),
        ["OpenCafe"] = ("Gold", "ui.art.opencafe", "영업 시작"),
        ["OpenCafeTouch"] = ("Gold", "ui.art.opencafetouch", "영업 시작"),
        ["OpenConfirmation"] = ("Paper", "ui.art.openconfirmation", "영업을 시작할까요?"),
        ["OpenMusic"] = ("Button", "ui.art.openmusic", "축음기"),
        ["PlaceItem"] = ("Gold", "ui.art.placeitem", "설치"),
        ["Read"] = ("Gold", "ui.art.read", "확인"),
        ["ReturnToHall"] = ("Gold", "ui.art.returntohall", "홀로 돌아가기"),
        ["ReturnToHallTouch"] = ("Gold", "ui.art.returntohalltouch", "홀로 돌아가기"),
        ["SaveAccept"] = ("Gold", "ui.art.saveaccept", "선택"),
        ["SaveCancel"] = ("Button", "ui.art.savecancel", "취소"),
        ["SaveDelete"] = ("Button", "ui.art.savedelete", "삭제"),
        ["Shop"] = ("Button", "ui.art.shop", "가구 상점"),
        ["Slot1"] = ("Button", "ui.art.slot1", "세이브 전환 1번"),
        ["Slot2"] = ("Button", "ui.art.slot2", "세이브 전환 2번"),
        ["Slot3"] = ("Button", "ui.art.slot3", "세이브 전환 3번"),
        ["Speak"] = ("Gold", "ui.art.speak", "대화"),
        ["StampBook"] = ("Button", "ui.art.stampbook", "카페 도장판"),
        ["StampBookBtn"] = ("Button", "ui.art.stampbookbtn", "카페 도장판"),
        ["StartBrewing"] = ("Gold", "ui.art.startbrewing", "제조 시작"),
        ["StartBrewingTouch"] = ("Gold", "ui.art.startbrewingtouch", "제조 시작"),
        ["StoreItem"] = ("Button", "ui.art.storeitem", "보관함으로 회수"),
        ["TabDaily"] = ("PlainTab", "ui.art.tabdaily", "오늘의 메뉴"),
        ["TabInventory"] = ("PlainTab", "ui.art.tabinventory", "가구 배치"),
        ["TabRecipes"] = ("PlainTab", "ui.art.tabrecipes", "레시피 북"),
        ["TabRecord"] = ("PlainTab", "ui.art.tabrecord", "축음기"),
        ["TabSave"] = ("PlainTab", "ui.art.tabsave", "세이브 전환"),
        ["TabStore"] = ("PlainTab", "ui.art.tabstore", "가구 상점"),
        ["TabStory"] = ("PlainTab", "ui.art.tabstory", "스토리 안내"),
        ["TabUnlock"] = ("PlainTab", "ui.art.tabunlock", "새 기계 해금"),
        ["TabUp"] = ("PlainTab", "ui.art.tabup", "카페 업그레이드"),
        ["ToPlace"] = ("Gold", "ui.art.toplace", "가구 배치"),
        ["ToShop"] = ("Gold", "ui.art.toshop", "가구 상점"),
        ["TurnItem"] = ("Button", "ui.art.turnitem", "90도 회전"),
        ["Upgrades"] = ("Button", "ui.art.upgrades", "업그레이드"),
        ["FriendBook"] = ("Button", "ui.art.friendbook", "친구 노트"),
        ["FriendBookBtn"] = ("Button", "ui.art.friendbookbtn", "친구 노트"),
        ["TraySlot"] = ("Button", "ui.art.trayslot", "빈자리"),
        ["CupSpace"] = ("Button", "ui.art.cupspace", "빈자리"),
        ["Group0Base"] = ("Button", "ui.art.group0base", "악기"),
        ["Group0Lit"] = ("Gold", "ui.art.group0lit", "악기"),
        ["Group1Base"] = ("Button", "ui.art.group1base", "특수"),
        ["Group1Lit"] = ("Gold", "ui.art.group1lit", "특수"),
        ["Group2Base"] = ("Button", "ui.art.group2base", "장식"),
        ["Group2Lit"] = ("Gold", "ui.art.group2lit", "장식"),
        ["Group3Base"] = ("Button", "ui.art.group3base", "영업 중"),
        ["Group3Lit"] = ("Gold", "ui.art.group3lit", "영업 중"),
        ["Group4Base"] = ("Button", "ui.art.group4base", "영업 후"),
        ["Group4Lit"] = ("Gold", "ui.art.group4lit", "영업 후"),
        ["Group5Base"] = ("Button", "ui.art.group5base", "음반 구매"),
        ["Group5Lit"] = ("Gold", "ui.art.group5lit", "음반 구매"),
        ["Upgrade0Base"] = ("Button", "ui.art.upgrade0base", "가게"),
        ["Upgrade0Lit"] = ("Gold", "ui.art.upgrade0lit", "가게"),
        ["Upgrade1Base"] = ("Button", "ui.art.upgrade1base", "간식"),
        ["Upgrade1Lit"] = ("Gold", "ui.art.upgrade1lit", "간식"),
        ["Upgrade2Base"] = ("Button", "ui.art.upgrade2base", "음료"),
        ["Upgrade2Lit"] = ("Gold", "ui.art.upgrade2lit", "음료"),
        ["Upgrade3Base"] = ("Button", "ui.art.upgrade3base", "기계"),
        ["Upgrade3Lit"] = ("Gold", "ui.art.upgrade3lit", "기계"),
    };
    private static readonly Dictionary<Image, string> _localeArtImages = new();
    private static readonly Dictionary<Image, TMP_Text> _localeArtLabels = new();
    private static readonly List<Image> _removedLocaleArt = new();
    private string _artLanguage;
    private const string LocaleArtLabel = "Locale Art Label";

    private static bool IsLocaleText(string text, string korean)
        => text == korean || text == CLocale.Translate(korean);

    private void RefreshLocaleArtwork()
    {
        if (_artLanguage == CLocale.Language) return;
        _artLanguage = CLocale.Language;
        _guestColors.Clear();
        var images = new List<KeyValuePair<Image, string>>(_localeArtImages);
        foreach (var pair in images)
        {
            if (pair.Key == null)
            {
                _localeArtImages.Remove(pair.Key);
                _localeArtLabels.Remove(pair.Key);
            }
            else ApplySprite(pair.Key, pair.Value);
        }
    }

    private static void HideLocaleArtLabel(Image image)
    {
        if (_localeArtLabels.TryGetValue(image, out var label) && label != null && label.gameObject.activeSelf)
            label.gameObject.SetActive(false);
    }

    private static void ForgetLocaleArt(Image image)
    {
        if (_localeArtImages.Remove(image)) HideLocaleArtLabel(image);
        RestoreLocalePaper(image);
    }

    private static void PruneLocaleArtwork()
    {
        _removedLocaleArt.Clear();
        foreach (var pair in _localeArtImages)
            if (pair.Key == null) _removedLocaleArt.Add(pair.Key);
        foreach (Image image in _removedLocaleArt) { _localeArtImages.Remove(image); RestoreLocalePaper(image); }
        _removedLocaleArt.Clear();
        foreach (var pair in _localeArtLabels)
            if (pair.Key == null) _removedLocaleArt.Add(pair.Key);
        foreach (Image image in _removedLocaleArt) _localeArtLabels.Remove(image);
        _removedLocaleArt.Clear();
    }

    private static string ResolveLocaleArt(Image image, string art)
    {
        if (!_localizedArt.TryGetValue(art, out var row))
        {
            if (_localeArtImages.Remove(image)) HideLocaleArtLabel(image);
            RestoreLocalePaper(image);
            return art;
        }

        _localeArtImages[image] = art;
        if (CLocale.Language != "en")
        {
            RestoreLocalePaper(image);
            HideLocaleArtLabel(image);
            return art;
        }

        // The title has dedicated English artwork. Retain the normal localized-text
        // fallback if that sprite hasn't been imported yet.
        if (art == "Logo" && LoadSprite("Logo_en") != null)
        {
            RestoreLocalePaper(image);
            HideLocaleArtLabel(image);
            return "Logo_en";
        }

        bool originalArt = TrySetLocalePaper(image, art, out Rect labelArea);
        if (!originalArt) RestoreLocalePaper(image);
        string value = CLocale.Get(row.key, row.korean);
        if (originalArt)
        {
            // Shortcut and directional glyphs already remain on the original art.
            value = value.Replace("[F] ", "");
            if (art == "AdvanceLine" || art == "EndLine") value = value.Replace(" ›", "");
        }
        // Refresh static and dynamic artwork without hiding the translated text with the original baked label.
        if (!_localeArtLabels.TryGetValue(image, out TMP_Text label) || label == null)
        {
            label = new GameObject(LocaleArtLabel, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.gameObject.layer = image.gameObject.layer;
            label.transform.SetParent(image.transform, false);
            _localeArtLabels[image] = label;
            var font = Resources.Load<TMP_FontAsset>("Fonts/Jua/Jua SDF");
            if (font != null) label.font = font;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontStyle = FontStyles.Bold;
            label.color = _INK;
        }

        var rect = label.rectTransform;
        bool wrap = art == "Logo" || art == "EmptySnack" || art == "GuideLeft" || art == "GuideRight";
        if (label.enableWordWrapping != wrap) label.enableWordWrapping = wrap;
        bool furnitureCaption = art == "Shop" || art == "Arrange";
        float lineSpacing = furnitureCaption ? -16f : 0f;
        if (label.lineSpacing != lineSpacing) label.lineSpacing = lineSpacing;
        Vector2 anchorMin = art == "OpenConfirmation" ? new Vector2(.10f, .75f) : new Vector2(.10f, .17f);
        Vector2 anchorMax = art == "OpenConfirmation" ? new Vector2(.90f, .93f) : new Vector2(.90f, .83f);
        if (originalArt)
        {
            anchorMin = new Vector2(labelArea.xMin, 1f - labelArea.yMax);
            anchorMax = new Vector2(labelArea.xMax, 1f - labelArea.yMin);
        }
        if (rect.anchorMin != anchorMin) rect.anchorMin = anchorMin;
        if (rect.anchorMax != anchorMax) rect.anchorMax = anchorMax;
        bool reflow = originalArt && (TryLocaleIconShift(art, out _, out _) || art == "Upgrades" || art == "Machines");
        if (!reflow)
        {
            if (rect.offsetMin != Vector2.zero) rect.offsetMin = Vector2.zero;
            if (rect.offsetMax != Vector2.zero) rect.offsetMax = Vector2.zero;
        }
        float size = art == "Logo" ? 60f : art == "OpenConfirmation" ? 24f : Mathf.Clamp(image.rectTransform.rect.height * (wrap ? .40f : .34f), 12, 28);
        if (originalArt && (art.StartsWith("Tab") || art.StartsWith("Detail") || art.StartsWith("Erase"))) size = Mathf.Min(size, 22f);
        if (reflow)
        {
            // RectTransform fitting may stretch the source button. Keep the Latin
            // glyphs proportionate and preserve the visual bounds of the caption.
            Vector3 scale = image.rectTransform.lossyScale;
            float sx = Mathf.Min(1f, scale.y / Mathf.Max(.001f, scale.x));
            float sy = Mathf.Min(1f, scale.x / Mathf.Max(.001f, scale.y));
            Vector3 correctedScale = new Vector3(sx, sy, 1);
            if (rect.localScale != correctedScale) rect.localScale = correctedScale;
            Vector2 regionSize = Vector2.Scale(image.rectTransform.rect.size, anchorMax - anchorMin);
            Vector2 correctedSize = new Vector2(regionSize.x * (1f / sx - 1f), regionSize.y * (1f / sy - 1f));
            if (rect.sizeDelta != correctedSize) rect.sizeDelta = correctedSize;
            if (rect.anchoredPosition != Vector2.zero) rect.anchoredPosition = Vector2.zero;
            size = Mathf.Clamp(image.rectTransform.rect.height * .36f / sy, 14, 28);
        }
        else if (rect.localScale != Vector3.one) rect.localScale = Vector3.one;
        if (label.fontSizeMax != size) label.fontSizeMax = size;
        float minSize = Mathf.Min(size, Mathf.Max(7f, size * (wrap ? .55f : .35f)));
        if (label.fontSizeMin != minSize) label.fontSizeMin = minSize;
        if (label.text != value) label.text = value;
        if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
        if (label.maxVisibleCharacters != int.MaxValue) label.maxVisibleCharacters = int.MaxValue;
        if (!label.enabled) label.enabled = true;

        return originalArt ? art : row.blank;
    }
}
