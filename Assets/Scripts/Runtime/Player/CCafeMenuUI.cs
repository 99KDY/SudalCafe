using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Only selects today's business mode. Stage rules and eligibility belong to the integration provider.</summary>
public sealed class CCafeMenuUI
{
    private const float ModeWidth = 680f, ModeHeight = 404f;
    private const float StageWidth = 870f, StageHeight = 565f;
    private const float RowHeight = 44f, RowGap = 4f;
    private const int VisibleRows = 7;
    private const float RowWidth = 296f;
    private const float ListHeight = VisibleRows * RowHeight + (VisibleRows - 1) * RowGap;
    private static readonly Color Ink = new Color32(77, 46, 30, 255);
    private static readonly Color Muted = new Color32(138, 98, 69, 255);
    private static readonly Color Green = new Color32(35, 117, 94, 255);
    private static readonly Color Locked = new Color32(132, 119, 103, 255);
    private static readonly Color LockedPaper = new Color32(213, 208, 194, 255);
    private static readonly Color SelectedPaper = new Color32(255, 218, 146, 255);

    private readonly TMP_FontAsset _font;
    private readonly Action _confirm, _cancel;
    private readonly RectTransform _overlay, _modePanel, _stagePanel, _rows;
    private readonly Sprite _paper, _gold, _button, _card, _cross, _lock, _normalPreview;
    private readonly Texture2D _stampAtlas;
    private readonly Button _normalButton, _trickButton, _startButton, _chooseButton;
    private readonly Image _normalSurface, _trickSurface, _trickPreview, _chooseSurface, _preview, _conditionSurface;
    private readonly TMP_Text _modeTitle, _normalTitle, _normalStatus, _trickTitle, _trickStatus, _modeMessage;
    private readonly TMP_Text _startLabel, _cancelLabel, _stageTitle, _listTitle, _previewHeading,
        _stageDescription, _stageRules, _stageGimmicks, _stageCondition, _backLabel, _chooseLabel, _emptyLabel;
    private readonly ScrollRect _scroll;
    private readonly List<CTrickCafeStageView> _stages = new();
    private readonly List<StageRow> _stageRows = new();
    private string _previewStageId;
    private string _language;
    private Vector2 _lastLayoutSize;

    private sealed class StageRow
    {
        public Image Surface, Icon, Lock;
        public RawImage ClearStamp;
        public TMP_Text Name;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private readonly CCafeDebugDrinkMenuUI _debugDrinkMenu;
    public bool IsDebugSelectionOpen => _debugDrinkMenu?.IsOpen == true;
    public void BeginDebugSelection(CCustomerOrderManager orders)
    {
        if (!_overlay.gameObject.activeInHierarchy || IsDebugSelectionOpen) return;
        _overlay.gameObject.SetActive(false);
        _debugDrinkMenu.BeginSelection(orders);
    }
    public HashSet<CDrinkSO> CopyDebugSelection() => IsDebugSelectionOpen ? _debugDrinkMenu.CopySelection() : null;
#else
    private bool IsDebugSelectionOpen => false;
    public HashSet<CDrinkSO> CopyDebugSelection() => null;
#endif
    public bool IsOpen => _overlay.gameObject.activeInHierarchy || IsDebugSelectionOpen;
    public string SelectedStageId { get; private set; }

    public CCafeMenuUI(RectTransform parent, TMP_FontAsset font, Action confirm, Action cancel)
    {
        _font = font;
        _confirm = confirm;
        _cancel = cancel;
        _paper = Load("Paper");
        _gold = Load("Gold");
        _button = Load("Button");
        _card = Load("Card");
        _cross = Load("Cross");
        _lock = Resources.Load<Sprite>("Images/TrickCafe/Lock");
        _stampAtlas = Resources.Load<Texture2D>("Images/AchievementBoard/StampAtlas");
        _normalPreview = Resources.Load<Sprite>("Images/TrickCafe/NormalPreview");

        _overlay = Rect("Business Mode Overlay", parent, 0, 0, 0, 0);
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = _overlay.offsetMax = Vector2.zero;
        Surface(_overlay, null, new Color32(56, 35, 23, 150), true);

        _modePanel = Panel("Business Mode Panel", ModeWidth, ModeHeight);
        _modeTitle = Header(_modePanel, ModeWidth, "Business Mode Heading", cancel);
        _normalButton = MakeButton(_modePanel, "Regular Business Card", 36, 74, 294, 222, _card,
            SelectNormal, out _normalSurface);
        _trickButton = MakeButton(_modePanel, "Trick Cafe Card", 350, 74, 294, 222, _card,
            OpenStagePicker, out _trickSurface);

        RectTransform normal = _normalButton.transform as RectTransform;
        RectTransform trick = _trickButton.transform as RectTransform;
        _normalTitle = Label(normal, "Regular Mode Title", 11, 11, 272, 33, 25, Ink);
        _trickTitle = Label(trick, "Trick Mode Title", 11, 11, 272, 33, 25, Ink);
        Image normalFrame = Surface(Rect("Normal Preview Frame", normal, 85, 52, 124, 124), _button, Color.white);
        Image normalPreview = Surface(Rect("Normal Preview", normalFrame.rectTransform, 6, 6, 112, 112),
            _normalPreview, _normalPreview == null ? new Color32(147, 201, 188, 255) : Color.white);
        normalPreview.preserveAspect = true;
        _trickPreview = Surface(Rect("Trick Mode Preview", trick, 85, 52, 124, 124), _lock, Locked);
        _trickPreview.preserveAspect = true;
        _normalStatus = Label(normal, "Normal Mode Status", 8, 181, 278, 27, 19, Green);
        _trickStatus = Label(trick, "Trick Mode Status", 8, 181, 278, 27, 19, Muted);
        _modeMessage = Label(_modePanel, "Opening Feedback", 35, 299, 610, 31, 17, new Color32(165, 65, 33, 255));
        Button cancelButton = MakeButton(_modePanel, "Cancel Business Mode", 114, 337, 176, 48, _button, cancel, out _);
        _cancelLabel = Label((RectTransform)cancelButton.transform, "Cancel Caption", 7, 1, 162, 44, 22, Ink);
        _startButton = MakeButton(_modePanel, "Open Business Confirm", 310, 337, 256, 48, _gold, confirm, out _);
        _startLabel = Label((RectTransform)_startButton.transform, "Open Caption", 8, 1, 240, 44, 24, Ink);

        _stagePanel = Panel("Trick Stage Panel", StageWidth, StageHeight);
        _stageTitle = Header(_stagePanel, StageWidth, "Trick Stage Heading", () => BackToBusinessMode());
        _listTitle = Label(_stagePanel, "Stage List Title", 48, 79, 170, 34, 23, Ink, TextAlignmentOptions.MidlineLeft);
        _previewHeading = Label(_stagePanel, "Challenge Heading", 392, 79, 429, 34, 23, Ink, TextAlignmentOptions.MidlineLeft);

        RectTransform viewport = Rect("Trick Stage Viewport", _stagePanel, 48, 120, RowWidth, ListHeight);
        viewport.gameObject.AddComponent<RectMask2D>();
        Surface(viewport, null, Color.clear, true);
        _scroll = viewport.gameObject.AddComponent<ScrollRect>();
        _scroll.viewport = viewport;
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 45f;
        _rows = Rect("Trick Stage Rows", viewport, 0, 0, RowWidth, 0);
        _scroll.content = _rows;

        RectTransform rail = Rect("Stage Scrollbar", _stagePanel, 350, 120, 7, ListHeight);
        Surface(rail, null, new Color32(226, 205, 169, 255), true);
        RectTransform sliding = Rect("Sliding Area", rail, 0, 0, 7, ListHeight);
        RectTransform handle = Rect("Handle", sliding, 0, 0, 7, ListHeight);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.offsetMin = handle.offsetMax = Vector2.zero;
        Image handleImage = Surface(handle, null, new Color32(173, 131, 79, 255), true);
        Scrollbar scrollbar = rail.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        _scroll.verticalScrollbar = scrollbar;
        _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        _emptyLabel = Label(viewport, "No Trick Stages", 9, 60, 290, 112, 23, Muted);
        _emptyLabel.enableWordWrapping = true;

        Image frame = Surface(Rect("Stage Preview Frame", _stagePanel, 389, 120, 216, 216), _button, Color.white);
        RectTransform previewArea = Rect("Stage Preview Area", frame.rectTransform, 6, 6, 204, 204);
        Surface(previewArea, null, new Color32(220, 204, 174, 255));
        previewArea.gameObject.AddComponent<RectMask2D>();
        _preview = Surface(Rect("Stage Preview Artwork", previewArea, 0, 0, 204, 204), null, Color.white);
        _preview.preserveAspect = false;
        _preview.rectTransform.anchorMin = _preview.rectTransform.anchorMax = Vector2.one * .5f;
        _preview.rectTransform.pivot = Vector2.one * .5f;
        _preview.rectTransform.anchoredPosition = Vector2.zero;
        _stageDescription = Label(_stagePanel, "Selected Stage Description", 620, 126, 200, 75, 19, Ink, TextAlignmentOptions.TopLeft);
        _stageDescription.enableWordWrapping = true;
        _stageRules = Label(_stagePanel, "Stage Menu Rules", 620, 204, 200, 138, 17, Muted, TextAlignmentOptions.TopLeft);
        _stageRules.enableWordWrapping = true;
        _stageGimmicks = Label(_stagePanel, "Stage Gimmicks", 390, 344, 432, 77, 20, Muted, TextAlignmentOptions.TopLeft);
        _stageGimmicks.enableWordWrapping = true;
        _conditionSurface = Surface(Rect("Stage Condition Frame", _stagePanel, 390, 429, 432, 32),
            _card, new Color32(255, 237, 192, 255));
        _stageCondition = Label(_conditionSurface.rectTransform, "Stage Condition", 26, 0, 380, 32, 18, Ink, TextAlignmentOptions.MidlineLeft);
        Button backButton = MakeButton(_stagePanel, "Back to Business Mode", 48, 468, 167, 53, _button, () => BackToBusinessMode(), out _);
        _backLabel = Label((RectTransform)backButton.transform, "Return Caption", 5, 0, 157, 53, 23, Ink);
        _chooseButton = MakeButton(_stagePanel, "Finish Stage Selection", 612, 468, 209, 53, _gold, ChooseStage, out _chooseSurface);
        _chooseLabel = Label((RectTransform)_chooseButton.transform, "Choose Caption", 6, 0, 197, 53, 23, Ink);

        _stagePanel.gameObject.SetActive(false);
        _overlay.gameObject.SetActive(false);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _debugDrinkMenu = new CCafeDebugDrinkMenuUI(parent, font, confirm, () => BackToBusinessMode());
#endif
    }

    public void BeginConfirmation()
    {
        if (IsOpen) return;
        SelectedStageId = null;
        _previewStageId = null;
        _stagePanel.gameObject.SetActive(false);
        _modePanel.gameObject.SetActive(true);
        _modeMessage.text = string.Empty;
        _overlay.SetAsLastSibling();
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        _overlay.gameObject.SetActive(true);
        _language = CLocale.Language;
        _lastLayoutSize = Vector2.zero;
        UpdateLocale();
        RenderMode();
        RefreshLayout();
    }

    public void FinishSelection(bool accepted)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 전환 중 부모 UI가 꺼져 있어도 선택 상태를 정리한다.
        _debugDrinkMenu?.FinishSelection(accepted);
#endif
        SelectedStageId = null;
        _previewStageId = null;
        _overlay.gameObject.SetActive(false);
        _stagePanel.gameObject.SetActive(false);
        _modePanel.gameObject.SetActive(true);
    }

    public void ShowMessage(string message)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (IsDebugSelectionOpen) { _debugDrinkMenu.ShowMessage(message); return; }
#endif
        _modeMessage.text = message ?? string.Empty;
    }

    public bool BackToBusinessMode()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (IsDebugSelectionOpen)
        {
            _debugDrinkMenu.FinishSelection(false);
            _overlay.gameObject.SetActive(true);
            _stagePanel.gameObject.SetActive(false);
            _modePanel.gameObject.SetActive(true);
            _modeMessage.text = string.Empty;
            RenderMode();
            RefreshLayout();
            return true;
        }
#endif
        if (!IsOpen || IsDebugSelectionOpen || !_stagePanel.gameObject.activeSelf) return false;
        PlayClick();
        _previewStageId = null;
        _stagePanel.gameObject.SetActive(false);
        _modePanel.gameObject.SetActive(true);
        RenderMode();
        return true;
    }

    public void RefreshLayout()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (IsDebugSelectionOpen) { _debugDrinkMenu.RefreshLayout(); return; }
#endif
        if (!IsOpen) return;
        if (_language != CLocale.Language)
        {
            _language = CLocale.Language;
            UpdateLocale();
            RenderMode();
            if (_stagePanel.gameObject.activeSelf) RebuildStages();
        }
        Vector2 available = _overlay.rect.size;
        if (available == _lastLayoutSize || available.x <= 28f || available.y <= 28f) return;
        _lastLayoutSize = available;
        Fit(_modePanel, available, ModeWidth, ModeHeight);
        Fit(_stagePanel, available, StageWidth, StageHeight);
    }

    private static void Fit(RectTransform panel, Vector2 available, float width, float height)
    {
        float scale = Mathf.Min(available.y / 720f,
            (available.x - 24f) / width, (available.y - 24f) / height);
        panel.localScale = Vector3.one * Mathf.Max(.01f, scale);
    }

    private void SelectNormal()
    {
        PlayClick();
        SelectedStageId = null;
        ShowMessage(string.Empty);
        RenderMode();
    }

    private bool IsTrickUnlocked => CGameManager.Instance?.IsTrickCafeUnlocked == true;

    private static bool IsSelectable(CTrickCafeStageView stage) =>
        stage != null && stage.IsUnlocked && CGameManager.Instance?.CanSelectTrickCafeStage(stage.Id) == true;

    private CTrickCafeStageView FindStage(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        IReadOnlyList<CTrickCafeStageView> stages = CGameManager.Instance?.TrickCafe?.Stages;
        if (stages == null) return null;
        foreach (CTrickCafeStageView stage in stages)
            if (stage != null && stage.Id == id) return stage;
        return null;
    }

    private void RenderMode()
    {
        bool unlocked = IsTrickUnlocked;
        CTrickCafeStageView selected = FindStage(SelectedStageId);
        if (!unlocked || !IsSelectable(selected))
        {
            SelectedStageId = null;
            selected = null;
        }

        _normalSurface.color = selected == null ? SelectedPaper : Color.white;
        _trickSurface.color = !unlocked ? LockedPaper : selected != null ? SelectedPaper : Color.white;
        _trickButton.interactable = unlocked;
        _trickTitle.color = !unlocked ? Locked : Ink;
        _normalStatus.color = selected == null ? Green : Muted;
        _normalStatus.text = selected == null ? L("selected", "선택됨") : L("regular_hint", "평소처럼 영업");
        _trickStatus.color = !unlocked ? Locked : selected != null ? Green : Muted;
        _trickStatus.text = !unlocked ? L("feature_locked", "아직 해금되지 않았어요") :
            selected != null ? selected.Name : L("select_stage", "스테이지 선택");
        _trickPreview.sprite = !unlocked ? _lock : selected?.Icon ?? selected?.Preview ?? GetUnselectedChallengeArt();
        _trickPreview.color = !unlocked ? Locked : Color.white;
        _trickPreview.enabled = _trickPreview.sprite != null;
        _startButton.interactable = true;
    }

    private Sprite GetUnselectedChallengeArt()
    {
        IReadOnlyList<CTrickCafeStageView> stages = CGameManager.Instance?.TrickCafe?.Stages;
        if (stages != null)
        {
            foreach (CTrickCafeStageView stage in stages)
                if (IsSelectable(stage) && (stage.Icon != null || stage.Preview != null))
                    return stage.Icon ?? stage.Preview;
        }
        return Resources.Load<Sprite>("Images/TrickCafe/ReflectionIcon");
    }

    private void OpenStagePicker()
    {
        if (!IsTrickUnlocked) return;
        PlayClick();
        _previewStageId = SelectedStageId;
        _modePanel.gameObject.SetActive(false);
        _stagePanel.gameObject.SetActive(true);
        RebuildStages();
    }

    private void RebuildStages()
    {
        foreach (StageRow row in _stageRows)
        {
            row.Surface.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(row.Surface.gameObject);
        }
        _stages.Clear();
        _stageRows.Clear();

        IReadOnlyList<CTrickCafeStageView> configured = CGameManager.Instance?.TrickCafe?.Stages;
        if (configured != null)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (CTrickCafeStageView stage in configured)
                if (stage != null && !string.IsNullOrEmpty(stage.Id) && ids.Add(stage.Id))
                    _stages.Add(stage);
        }

        _emptyLabel.gameObject.SetActive(_stages.Count == 0);
        if (_stages.Find(x => x.Id == _previewStageId) == null)
        {
            CTrickCafeStageView initial = _stages.Find(IsSelectable) ?? (_stages.Count > 0 ? _stages[0] : null);
            _previewStageId = initial?.Id;
        }

        for (int i = 0; i < _stages.Count; i++)
        {
            CTrickCafeStageView stage = _stages[i];
            string id = stage.Id;
            Button button = MakeButton(_rows, "Trick Stage " + id, 0, i * (RowHeight + RowGap), RowWidth,
                RowHeight, _card, () => PreviewStage(id), out Image background);
            RectTransform rect = (RectTransform)button.transform;
            Image icon = Surface(Rect("Stage Artwork", rect, 8, 5, 34, 34), null, Color.white);
            icon.preserveAspect = true;
            TMP_Text name = Label(rect, "Stage Display Name", 47, 2, 198, 40, 19, Ink, TextAlignmentOptions.MidlineLeft);
            Image lockImage = Surface(Rect("Stage Lock", rect, 259, 10, 24, 24), _lock, Locked);
            lockImage.preserveAspect = true;
            var stamp = Rect("Stage Clear Stamp", rect, 253, 4, 36, 36).gameObject.AddComponent<RawImage>();
            stamp.texture = _stampAtlas;
            stamp.uvRect = new Rect(5f / 6f, 2f / 3f, 1f / 6f, 1f / 3f);
            stamp.color = new Color32(173, 88, 59, 255);
            stamp.raycastTarget = false;
            stamp.rectTransform.anchorMin = stamp.rectTransform.anchorMax = new Vector2(0f, .5f);
            stamp.rectTransform.pivot = Vector2.one * .5f;
            stamp.rectTransform.anchoredPosition = new Vector2(271f, 0f);
            stamp.rectTransform.localEulerAngles = new Vector3(0, 0, -9f);
            name.text = (i + 1).ToString("00") + "  " + stage.Name;
            _stageRows.Add(new StageRow { Surface = background, Icon = icon, Name = name, Lock = lockImage, ClearStamp = stamp });
        }

        _rows.sizeDelta = new Vector2(RowWidth, Mathf.Max(0f, _stages.Count * RowHeight + Mathf.Max(0, _stages.Count - 1) * RowGap));
        _scroll.vertical = _rows.sizeDelta.y > _scroll.viewport.rect.height;
        _scroll.StopMovement();
        _rows.anchoredPosition = Vector2.zero;
        _scroll.verticalNormalizedPosition = 1f;
        if (_scroll.vertical)
        {
            int index = _stages.FindIndex(x => x.Id == _previewStageId);
            float overflow = _rows.sizeDelta.y - ListHeight;
            float offset = Mathf.Clamp((index - VisibleRows + 1) * (RowHeight + RowGap), 0f, overflow);
            _rows.anchoredPosition = new Vector2(0f, offset);
        }
        RenderStagePreview();
    }

    private void PreviewStage(string id)
    {
        PlayClick();
        _previewStageId = id;
        RenderStagePreview();
    }

    private void ChooseStage()
    {
        CTrickCafeStageView selected = FindStage(_previewStageId);
        if (!IsTrickUnlocked || !IsSelectable(selected))
        {
            RenderStagePreview();
            return;
        }
        SelectedStageId = selected.Id;
        ShowMessage(string.Empty);
        BackToBusinessMode();
    }

    private void RenderStagePreview()
    {
        CTrickCafeStageView selected = null;
        for (int i = 0; i < _stages.Count; i++)
        {
            CTrickCafeStageView stage = _stages[i];
            StageRow row = _stageRows[i];
            bool ready = IsSelectable(stage);
            bool active = stage.Id == _previewStageId;
            if (active) selected = stage;
            row.Surface.color = !ready ? active ? new Color32(236, 217, 183, 255) : LockedPaper : active ? SelectedPaper : Color.white;
            row.Name.color = ready ? Ink : Locked;
            row.Lock.enabled = !ready && _lock != null;
            row.ClearStamp.enabled = stage.IsCleared && _stampAtlas != null;
            row.Icon.sprite = stage.Icon ?? stage.Preview ?? (!ready ? _lock : null);
            row.Icon.enabled = row.Icon.sprite != null;
            row.Icon.color = !ready ? new Color32(173, 163, 149, 255) : Color.white;
        }

        bool canChoose = IsTrickUnlocked && IsSelectable(selected);
        _preview.sprite = selected?.Preview ?? selected?.Icon;
        _preview.enabled = _preview.sprite != null;
        if (_preview.sprite != null)
        {
            Vector2 available = ((RectTransform)_preview.transform.parent).rect.size;
            Vector2 artwork = _preview.sprite.rect.size;
            float scale = Mathf.Max(available.x / artwork.x, available.y / artwork.y);
            _preview.rectTransform.sizeDelta = artwork * scale;
        }
        string condition = canChoose ? selected?.GoalDescription : selected?.UnlockDescription;
        _conditionSurface.gameObject.SetActive(!string.IsNullOrWhiteSpace(condition));
        _stageCondition.text = string.IsNullOrWhiteSpace(condition) ? string.Empty :
            (canChoose ? L("goal", "Goal") : L("unlock_condition", "Unlock condition")) + "  " + condition;
        _previewHeading.text = selected?.Name ?? L("stage_preview", "Stage Preview");
        _stageDescription.text = selected?.Description ?? string.Empty;
        _stageRules.text = selected == null ? string.Empty :
            "<b>" + L("allowed_menu", "Menu") + "</b>\n" +
            (string.IsNullOrWhiteSpace(selected.MenuDescription) ? L("unrestricted_menu", "No restriction") : selected.MenuDescription) +
            (selected.ExcludeSpecialGuests ? "\n" + L("no_special_guests", "No special guests") : string.Empty);
        _stageGimmicks.text = string.IsNullOrWhiteSpace(selected?.GimmickDescription) ? string.Empty :
            "<b>" + L("gimmicks", "Gimmicks") + "</b>\n" + selected.GimmickDescription;
        _chooseButton.interactable = canChoose;
        _chooseSurface.sprite = canChoose ? _gold : _button;
        _chooseSurface.color = canChoose ? Color.white : LockedPaper;
        _chooseLabel.text = L("finish_selection", "선택 완료");
        _chooseLabel.color = canChoose ? Ink : Locked;
    }

    private void UpdateLocale()
    {
        _modeTitle.text = L("today_business", "오늘의 영업");
        _normalTitle.text = L("regular_business", "일반 영업");
        _trickTitle.text = L("trick_cafe", "묘기카페");
        _startLabel.text = L("start_business", "영업 시작");
        _cancelLabel.text = L("cancel", "취소");
        _stageTitle.text = L("trick_cafe", "묘기카페");
        _listTitle.text = L("select_stage", "스테이지 선택");
        _previewHeading.text = L("stage_preview", "Stage Preview");
        _backLabel.text = L("back", "뒤로");
        _emptyLabel.text = L("no_stages", "준비된 스테이지가 없어요.");
    }

    private static string L(string key, string fallback) => CLocale.Get("ui.trickcafe." + key, fallback);
    private static Sprite Load(string key) => Resources.Load<Sprite>("Images/CafeUI/" + key);
    private static void PlayClick() => CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);

    private RectTransform Panel(string name, float w, float h)
    {
        RectTransform panel = Rect(name, _overlay, 0, 0, w, h);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
        panel.anchoredPosition = Vector2.zero;
        Surface(panel, _paper, Color.white, true);
        return panel;
    }

    private TMP_Text Header(RectTransform panel, float width, string name, Action close)
    {
        Image title = Surface(Rect("Business Header Paper", panel, width * .5f - 148, 14, 296, 52), _gold, Color.white);
        TMP_Text heading = Label(title.rectTransform, name, 12, 0, 272, 51, 30, Ink);
        MakeButton(panel, "Dismiss Business Page", width - 61, 23, 39, 39, _cross, close, out _);
        return heading;
    }

    private TMP_Text Label(RectTransform parent, string name, float x, float y, float w, float h,
        float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = _font;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .68f;
        label.fontSizeMax = size;
        label.enableWordWrapping = false;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static Button MakeButton(RectTransform parent, string name, float x, float y, float w, float h,
        Sprite sprite, Action action, out Image surface)
    {
        RectTransform rect = Rect(name, parent, x, y, w, h);
        surface = Surface(rect, sprite, Color.white, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;
        button.onClick.AddListener(() => action?.Invoke());
        return button;
    }

    private static Image Surface(RectTransform rect, Sprite sprite, Color color, bool raycast = false)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycast;
        image.type = Image.Type.Simple;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }
}
