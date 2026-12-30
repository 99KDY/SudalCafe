using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class CCafeFurniturePlacement
{
    // View the hall as a cutaway: the roof stays in the normal scene, but this camera
    // begins drawing below it while keeping the furniture, NPCs and floor visible.
    private const float OverviewCameraHeight = 22f;
    private const float OverviewCutHeight = 2.15f;

    private readonly CCafeOtter _otter;
    private readonly Camera _hallCamera;
    private readonly TMP_FontAsset _font;
    private readonly CCafeFurnitureUI _menu;
    private readonly Button _shop, _arrange, _confirm, _gramophoneButton, _cancel;
    private readonly TMP_Text _viewLabel;
    private const float GramophoneReach = 1.6f;
    private const float GramophonePromptHeight = 1.48f;
    private Transform _placedGramophone;
    private readonly HashSet<string> _hiddenInstruments = new HashSet<string>();
    private readonly Dictionary<Renderer, (bool ForcedOff, ShadowCastingMode ShadowMode)> _hiddenInstrumentRenderers =
        new Dictionary<Renderer, (bool, ShadowCastingMode)>();
    private bool _musicMenuOpen;
    private EBackgroundSound? _gramophoneShopPhase;
    private readonly GameObject _tools;
    private readonly GameObject _placed;
    private readonly TMP_Text _hint;
    private readonly Transform _guides;
    private readonly RectTransform _dock, _toolbar;
    private readonly HashSet<Vector2Int> _fixedCells = new HashSet<Vector2Int>();
    private readonly Canvas _canvas;
    private Mesh _floorMesh;
    private Transform _selectionGuide;
    private float _zoom = 1f;
    private Vector2 _viewCenter;
    private bool _pressed, _dragged, _pinching, _touchSequence;
    private Vector2 _pressAt, _lastPointer;
    private float _pinchDistance;
    private static readonly Vector2 DefaultCenter = new Vector2(-6.25f, -.45f);
    private Material _marker;
    private Camera _overview;
    private GameObject _ghost, _hiddenOriginal;
    private Collider[] _fixtures = System.Array.Empty<Collider>();
    private bool _perspectivePreview, _previewPoseDirty;
    private bool _directPlacementSession;
    private readonly GameObject _rotateKey, _placeKey;
    private Material _ghostMaterial;
    private Texture2D _shortcutTexture;
    private Sprite _shortcutSprite;
    private Renderer[] _ghostRenderers = System.Array.Empty<Renderer>();
    private MaterialPropertyBlock _ghostProperties;
    private bool? _lastDirectValid;
    private Vector2Int _lastDirectCell;
    private int _lastDirectRotation = -1;
    // 직접 설치 세션과 현재 카메라 시점을 구분한다.
    internal bool IsDirectPlacement => _directPlacementSession && _overview == null && _editing != null;
    private float _previewYaw, _previewZoom = 1f, _previewAspect;
    private float _pressTime, _lastPreviewTapTime = float.NegativeInfinity;
    private Vector2 _lastPreviewTap;
    private CCafeFurnitureItem _editing;
    private EFurnitureCategory _inventoryCategory;
    private static readonly string[] InventoryTabs = { "악기", "특수", "장식" };
    private CFurnitureSaveData _position;
    private int _shownRevision = -1;
    private bool _hallWasEnabled;
    private readonly List<RaycastResult> _rayHits = new List<RaycastResult>();

    private CGameManager Manager => CGameManager.Instance;
    private Camera UiCamera => _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
        ? _canvas.worldCamera : null;
    public bool IsOpen => _menu.IsOpen || _editing != null;
    internal RectTransform ShopHintTarget => _shop.isActiveAndEnabled ? (RectTransform)_shop.transform : null;

    public CCafeFurniturePlacement(CCafeOtter otter, Camera hallCamera, RectTransform parent, TMP_FontAsset font)
    {
        _otter = otter; _hallCamera = hallCamera; _font = font;
        _canvas = parent.GetComponentInParent<Canvas>()?.rootCanvas;
        _placed = new GameObject("Placed Cafe Furniture");
        _menu = new CCafeFurnitureUI(parent, font, Close);
        _shop = MakeButton(parent, "가구 상점", new Vector2(0, 1), new Vector2(335, -58), OpenShop);
        _arrange = MakeButton(parent, "가구 배치", new Vector2(0, 1), new Vector2(496, -58), OpenInventory);
        bool mobile = UnityEngine.Device.Application.isMobilePlatform;
        _gramophoneButton = MakeButton(parent, mobile ? "축음기" : "축음기  [F]",
            new Vector2(.5f, .5f), Vector2.zero, () => TryInteractNearby());
        _gramophoneButton.gameObject.SetActive(false);
        _tools = new GameObject("Furniture Placement Controls", typeof(RectTransform));
        var panel = (RectTransform)_tools.transform;
        panel.SetParent(parent, false);
        panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var dockImage = new GameObject("Furniture Toolbar", typeof(Image)).GetComponent<Image>();
        _dock = dockImage.rectTransform;
        _dock.SetParent(panel, false);
        _dock.anchorMin = Vector2.zero;
        _dock.anchorMax = Vector2.right;
        _dock.pivot = new Vector2(.5f, 0);
        _dock.sizeDelta = new Vector2(0, 92);
        _dock.anchoredPosition = Vector2.zero;
        dockImage.color = new Color32(37, 51, 44, 255);
        _toolbar = new GameObject("Furniture Actions", typeof(RectTransform)).GetComponent<RectTransform>();
        _toolbar.SetParent(_dock, false);
        _toolbar.sizeDelta = new Vector2(742, 92);
        Button rotate = AddTool("90도 회전", -294, new Vector2(140, 49), 21, Rotate);
        Button view = AddTool("3인칭 보기", -142, new Vector2(140, 49), 21, ToggleView);
        _viewLabel = view.GetComponentInChildren<TMP_Text>(true);
        _confirm = AddTool("설치", 62, new Vector2(244, 72), 34, Commit);
        _rotateKey = MakeShortcut(rotate, "R");
        _placeKey = MakeShortcut(_confirm, "F");
        _cancel = AddTool("돌아가기", 266, new Vector2(140, 49), 21, OpenInventory);
        var installColors = _confirm.colors;
        installColors.normalColor = new Color32(43, 117, 87, 255);
        installColors.highlightedColor = new Color32(55, 145, 104, 255);
        installColors.selectedColor = installColors.highlightedColor;
        installColors.pressedColor = new Color32(30, 89, 64, 255);
        installColors.disabledColor = new Color32(129, 140, 131, 255);
        _confirm.colors = installColors;
        var installLabel = _confirm.GetComponentInChildren<TextMeshProUGUI>();
        installLabel.color = Color.white;
        installLabel.fontStyle = FontStyles.Bold;
        var hintBackground = new GameObject("Placement Hint Background", typeof(Image)).GetComponent<Image>();
        var hintRect = hintBackground.rectTransform;
        hintRect.SetParent(panel, false);
        hintRect.anchorMin = new Vector2(.20f, 1);
        hintRect.anchorMax = new Vector2(.80f, 1);
        hintRect.anchoredPosition = new Vector2(0, -104);
        hintRect.sizeDelta = new Vector2(0, 52);
        hintBackground.color = new Color32(37, 60, 50, 240);
        hintBackground.raycastTarget = false;
        _hint = MakeLabel(hintRect, "Furniture placement hint", new Vector2(.5f, .5f), Vector2.zero,
            new Vector2(0, 52), 24);
        _hint.rectTransform.anchorMin = new Vector2(0, .5f);
        _hint.rectTransform.anchorMax = new Vector2(1, .5f);
        _hint.rectTransform.sizeDelta = new Vector2(-16, 52);
        _hint.enableAutoSizing = true;
        _hint.fontSizeMin = 15f;
        _hint.fontSizeMax = 24f;
        _hint.color = Color.white;
        _hint.fontStyle = FontStyles.Bold;
        var cue = _hint.gameObject.AddComponent<Outline>();
        cue.effectColor = new Color(0, 0, 0, .9f);
        cue.effectDistance = new Vector2(2, -2);
        _tools.SetActive(false);
        _shop.gameObject.SetActive(false);
        _arrange.gameObject.SetActive(false);
        _guides = new GameObject("Furniture Grid Guides").transform;
        _guides.SetParent(_placed.transform, false);
        _guides.gameObject.SetActive(false);
    }

    public void Refresh(bool canEnter)
    {
        CGameManager manager = Manager;
        if (manager == null) return;
        if (manager.FurnitureRevision != _shownRevision)
        {
            _shownRevision = manager.FurnitureRevision;
            RefreshPlaced();
        }
        bool show = canEnter && !IsOpen;
        _shop.gameObject.SetActive(show);
        _arrange.gameObject.SetActive(show);
        if (_musicMenuOpen)
        {
            if (!CanReachGramophone()) Close();
        }
        else if (IsOpen && !manager.CanManageFurniture) Close();
        if (_editing != null)
        {
            float scale = Mathf.Clamp(_dock.rect.width / _toolbar.rect.width, .35f, 1f);
            _toolbar.localScale = Vector3.one * scale;
            if (_overview != null) UpdateCamera();
        }
    }

    public void UpdateInput()
    {
        if (!IsOpen) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true && TryGoBack()) return;
        if (_editing == null) return;
        if (Keyboard.current?.rKey.wasPressedThisFrame == true) Rotate();
        if (IsDirectPlacement)
        {
            if (Keyboard.current?.fKey.wasPressedThisFrame == true) Commit();
            return;
        }
        if (HandleTouch()) return;
        var mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 pointer = mouse.position.ReadValue();
        if (_perspectivePreview && mouse.middleButton.wasPressedThisFrame && CanPointAtFloor(pointer))
        {
            _pressed = false;
            ResetPreviewZoom();
            return;
        }
        float scroll = mouse.scroll.y.ReadValue();
        if (Mathf.Abs(scroll) > .01f && CanPointAtFloor(pointer))
            ZoomAt(Mathf.Pow(1.15f, Mathf.Sign(scroll)), pointer);
        if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
            || mouse.middleButton.wasPressedThisFrame)
            StartPointer(pointer, !mouse.leftButton.wasPressedThisFrame);
        else if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)
            MovePointer(pointer);
        else
            EndPointer(pointer);
    }

    private bool HandleTouch()
    {
        var screen = Touchscreen.current;
        int count = 0;
        Vector2 first = default, second = default;
        if (screen != null)
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed) continue;
                if (count++ == 0) first = touch.position.ReadValue();
                else { second = touch.position.ReadValue(); break; }
            }

        if (count >= 2)
        {
            _lastPreviewTapTime = float.NegativeInfinity;
            Vector2 center = (first + second) * .5f;
            float distance = Mathf.Max(1f, Vector2.Distance(first, second));
            if (_pinching)
            {
                Pan(_lastPointer, center);
                ZoomAt(distance / _pinchDistance, center);
            }
            else if (CanPointAtFloor(first) && CanPointAtFloor(second)) _pinching = true;
            _touchSequence = true;
            _pressed = false;
            _dragged = true;
            _lastPointer = center;
            _pinchDistance = distance;
            return true;
        }
        if (count == 1)
        {
            if (!_touchSequence) StartPointer(first, false);
            else if (!_pinching) MovePointer(first);
            _touchSequence = true;
            return true;
        }
        if (!_touchSequence) return false;
        EndPointer(_lastPointer);
        _touchSequence = _pinching = false;
        return true;
    }

    private bool CanPointAtFloor(Vector2 point)
    {
        if (!_overview.pixelRect.Contains(point)) return false;
        if (EventSystem.current == null) return true;
        _rayHits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, _rayHits);
        foreach (RaycastResult hit in _rayHits)
            if (hit.module is GraphicRaycaster) return false;
        return true;
    }

    private void StartPointer(Vector2 point, bool panOnly)
    {
        _pressed = CanPointAtFloor(point);
        _dragged = panOnly;
        _pressAt = _lastPointer = point;
        _pressTime = Time.unscaledTime;
    }

    private void MovePointer(Vector2 point)
    {
        if (!_pressed) return;
        if (!_dragged && (point - _pressAt).sqrMagnitude < 64f) return;
        Pan(_lastPointer, point);
        _lastPreviewTapTime = float.NegativeInfinity;
        _dragged = true;
        _lastPointer = point;
    }

    private void EndPointer(Vector2 point)
    {
        if (_pressed && !_dragged && (point - _pressAt).sqrMagnitude < 64f && CanPointAtFloor(point))
        {
            if (!_perspectivePreview) SelectPoint(FloorPoint(point));
            else if (_touchSequence && point.x >= Screen.width * .5f && Time.unscaledTime - _pressTime <= .23f)
            {
                float radius = Mathf.Max(24f, Screen.height * .045f);
                if (Time.unscaledTime - _lastPreviewTapTime <= .35f
                    && (point - _lastPreviewTap).sqrMagnitude <= radius * radius)
                {
                    ResetPreviewZoom();
                    _lastPreviewTapTime = float.NegativeInfinity;
                }
                else
                {
                    _lastPreviewTap = point;
                    _lastPreviewTapTime = Time.unscaledTime;
                }
            }
            else _lastPreviewTapTime = float.NegativeInfinity;
        }
        _pressed = false;
    }

    private Vector3 FloorPoint(Vector2 pointer)
    {
        Ray ray = _overview.ScreenPointToRay(pointer);
        return new Vector3(ray.origin.x, 0, ray.origin.z);
    }

    private void Pan(Vector2 from, Vector2 to)
    {
        if (_perspectivePreview)
        {
            _previewYaw += (from.x - to.x) * 180f / Mathf.Max(1, Screen.width);
            _previewPoseDirty = true;
            UpdateCamera();
            return;
        }
        Vector3 delta = FloorPoint(from) - FloorPoint(to);
        _viewCenter += new Vector2(delta.x, delta.z);
        UpdateCamera();
    }

    private void ZoomAt(float factor, Vector2 pointer)
    {
        if (_perspectivePreview)
        {
            _previewZoom = Mathf.Clamp(_previewZoom * factor, .8f, 1.65f);
            _previewPoseDirty = true;
            UpdateCamera();
            return;
        }
        float next = Mathf.Clamp(_zoom * factor, 1f, 3.25f);
        if (Mathf.Approximately(next, _zoom)) return;
        Vector3 before = FloorPoint(pointer);
        _zoom = next;
        UpdateCamera();
        Vector3 delta = before - FloorPoint(pointer);
        _viewCenter += new Vector2(delta.x, delta.z);
        UpdateCamera();
    }

    private void ResetView()
    {
        _viewCenter = DefaultCenter;
        _zoom = 1f;
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        // The themed toolbar is transparent, so render under it too rather than retaining an old hall frame.
        _overview.rect = new Rect(0f, 0f, 1f, 1f);
        float aspect = Mathf.Max(.3f, _overview.pixelWidth / (float)Mathf.Max(1, _overview.pixelHeight));
        _overview.aspect = aspect;
        if (_perspectivePreview)
        {
            if (_previewPoseDirty || !Mathf.Approximately(_previewAspect, aspect))
            {
                _previewPoseDirty = false;
                _previewAspect = aspect;
                UpdatePerspectivePose();
            }
            return;
        }
        _overview.orthographicSize = Mathf.Max(7.05f, 10.1f / aspect) / _zoom;
        _viewCenter.x = Mathf.Clamp(_viewCenter.x, -15.5f, 3f);
        _viewCenter.y = Mathf.Clamp(_viewCenter.y, -7f, 6f);
        _overview.transform.SetPositionAndRotation(new Vector3(_viewCenter.x, OverviewCameraHeight, _viewCenter.y),
            Quaternion.Euler(90, 0, 0));
    }

    private void ToggleView()
    {
        if (_directPlacementSession)
        {
            // 가구, 배치 데이터, 가이드는 유지하고 카메라만 전환한다.
            if (IsDirectPlacement)
            {
                _otter.SetFurnitureHud(false);
                EnterOverview();
                Vector3 center = CCafeFurnitureRules.Position(_editing, _position);
                _viewCenter = new Vector2(center.x, center.z);
                UpdateCamera();
                _viewLabel.text = CLocale.Translate("직접 설치");
                SetShortcutVisible(false);
                Preview();
            }
            else
            {
                ExitOverview();
                _viewLabel.text = CLocale.Translate("탑뷰 배치");
                SetShortcutVisible(true);
                _lastDirectValid = null;
                UpdateDirectPlacement();
            }
            _pressed = _dragged = _pinching = _touchSequence = false;
            return;
        }
        if (_overview == null || _editing == null || _position == null) return;
        _perspectivePreview = !_perspectivePreview;
        _lastPreviewTapTime = float.NegativeInfinity;
        _pressed = _dragged = _pinching = _touchSequence = false;
        _overview.orthographic = !_perspectivePreview;
        _overview.nearClipPlane = _perspectivePreview
            ? Mathf.Max(.02f, _hallCamera.nearClipPlane) : OverviewCameraHeight - OverviewCutHeight;
        _overview.fieldOfView = _hallCamera.fieldOfView;
        _overview.ResetProjectionMatrix();
        _guides.gameObject.SetActive(!_perspectivePreview);
        _viewLabel.text = CLocale.Translate(_perspectivePreview ? "위에서 보기" : "3인칭 보기");
        if (_perspectivePreview)
        {
            // Start on the open side of the hall rather than outside a nearby wall.
            Vector3 inward = new Vector3(-11f, 0f, -.5f) - CCafeFurnitureRules.Position(_editing, _position);
            _previewYaw = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;
            _previewZoom = 1f;
            _previewPoseDirty = true;
        }
        UpdateCamera();
        Preview();
    }

    private void ResetPreviewZoom()
    {
        _previewZoom = 1f;
        _previewPoseDirty = true;
        UpdateCamera();
    }

    private void UpdatePerspectivePose()
    {
        Vector3 focus = CCafeFurnitureRules.Position(_editing, _position) + Vector3.up * .65f;
        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, _hallCamera.transform.eulerAngles.x), 22f, 32f);
        float distance = Mathf.Clamp(3.25f / _previewZoom, 1.55f, 4.05f);
        // Narrow displays need a little extra room to frame the same piece of furniture.
        distance *= Mathf.Max(1f, 1.25f / _previewAspect);
        // Keep the camera inside the roof even when zoomed out; ease the angle before shortening the view.
        pitch = Mathf.Min(pitch, Mathf.Asin(Mathf.Clamp01((OverviewCutHeight - focus.y) / distance)) * Mathf.Rad2Deg);
        Vector3 desired = Quaternion.Euler(-pitch, _previewYaw, 0) * Vector3.forward;
        Vector3 direction = desired;
        float clearance = PreviewClearance(focus, direction, distance);
        // Avoid a close-up of a wall: use a nearby open direction when the desired angle is blocked.
        for (int step = 1; step <= 12 && clearance < Mathf.Min(1.55f, distance); step++)
        {
            float angle = ((step + 1) / 2) * 30f * (step % 2 == 0 ? -1f : 1f);
            Vector3 alternate = Quaternion.AngleAxis(angle, Vector3.up) * desired;
            float available = PreviewClearance(focus, alternate, distance);
            if (available <= clearance) continue;
            direction = alternate;
            clearance = available;
        }
        _overview.transform.SetPositionAndRotation(focus + direction * clearance,
            Quaternion.LookRotation(-direction, Vector3.up));
    }

    private float PreviewClearance(Vector3 focus, Vector3 direction, float distance)
    {
        var ray = new Ray(focus, direction);
        foreach (Collider fixture in _fixtures)
            if (fixture != null && fixture.enabled && !fixture.isTrigger
                && fixture.Raycast(ray, out RaycastHit hit, distance))
                distance = Mathf.Max(.15f, hit.distance - .16f);
        return distance;
    }

    public void RefreshGramophonePrompt()
    {
        var rect = (RectTransform)_gramophoneButton.transform;
        Vector2 position = default;
        bool show = !IsOpen && TryGetGramophonePromptPosition(out position);
        if (_gramophoneButton.gameObject.activeSelf != show) _gramophoneButton.gameObject.SetActive(show);
        if (show) rect.anchoredPosition = position;
    }

    private bool TryGetGramophonePromptPosition(out Vector2 position)
    {
        position = default;
        if (_placedGramophone == null || !CanReachGramophone() || _hallCamera == null || !_hallCamera.isActiveAndEnabled) return false;

        Vector3 anchor = _placedGramophone.position + Vector3.up * GramophonePromptHeight;
        Vector3 screen = _hallCamera.WorldToScreenPoint(anchor);
        if (screen.z <= 0f || !_hallCamera.pixelRect.Contains(screen)) return false;

        var button = (RectTransform)_gramophoneButton.transform;
        var safe = (RectTransform)button.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, screen, UiCamera, out Vector2 local)
            || !safe.rect.Contains(local)) return false;

        Vector2 margin = button.rect.size * .5f + Vector2.one * 6f;
        Vector2 allowance = Vector2.Max(Vector2.zero, safe.rect.size * .5f - margin);
        Vector2 anchored = local - safe.rect.center + Vector2.up * (button.rect.height * .5f);
        position = new Vector2(Mathf.Clamp(anchored.x, -allowance.x, allowance.x),
            Mathf.Clamp(anchored.y, -allowance.y, allowance.y));
        return true;
    }

    private bool CanReachGramophone()
    {
        CFurnitureSaveData placed = Manager?.FindFurniture(CCafeFurnitureRules.GramophoneId);
        if (placed?.placed != true || !_otter.CanUseGramophone
            || CSoundManager.Instance == null || CSoundManager.Instance.BusinessTracks.Count == 0) return false;
        CCafeFurnitureItem item = CCafeFurnitureRules.Find(CCafeFurnitureRules.GramophoneId);
        Vector3 distance = _otter.transform.position - CCafeFurnitureRules.Position(item, placed);
        distance.y = 0;
        return distance.sqrMagnitude <= GramophoneReach * GramophoneReach;
    }

    public bool TryInteractNearby()
    {
        if (IsOpen || !CanReachGramophone()) return false;
        _musicMenuOpen = true;
        _gramophoneButton.gameObject.SetActive(false);
        _otter.SetFurnitureHud(false);
        ShowGramophone(Manager.BusinessState == EBusinessState.Closed
            ? EBackgroundSound.CafeClosed : EBackgroundSound.CafeOpen);
        return true;
    }

    private void ShowGramophone(EBackgroundSound phase, bool buying = false)
    {
        CSoundManager audio = CSoundManager.Instance;
        if (!_musicMenuOpen || audio == null || !CanReachGramophone()) { Close(); return; }

        if (Manager?.IsBgmChangeUnlocked != true)
        {
            _gramophoneShopPhase = null;
            _menu.Show(CLocale.Get("ui.furnitureplacement.change_bgm", "BGM 변경"), CLocale.Get("ui.furnitureplacement.not_available_yet_nunlock_by_becoming_regulars_with_hodu", "아직 사용할 수 없어요.\n호두가 단골이 되면 해금돼요."),
                new List<FurnitureUiAction>(), preview: "Gramophone");
            return;
        }

        _gramophoneShopPhase = buying ? phase : (EBackgroundSound?)null;
        string selectedId = audio.GetCafeTrack(phase)?.Id;
        var rows = new List<FurnitureUiAction>();
        foreach (CBusinessTrack track in audio.BusinessTracks)
        {
            if (track == null || !track.IsValid) continue;
            bool owned = Manager.OwnsCafeTrack(track);
            if (buying)
            {
                if (track.Price == 0) continue;
                string price = owned ? CLocale.Get("ui.furnitureplacement.purchased", "구매 완료") : string.Format(CLocale.Get("ui.furnitureplacement.buy_for_0_n0_g", "{0:N0} G에 구매"), track.Price);
                rows.Add(new FurnitureUiAction($"{track.Title}  ·  {price}", () =>
                {
                    if (CanReachGramophone() && Manager.TryBuyCafeTrack(track.Id))
                        ShowGramophone(phase, true);
                }, !owned && Manager.Balance >= track.Price));
                continue;
            }

            bool selected = owned && track.Id == selectedId;
            var style = selected ? EFurnitureUiRowStyle.SelectedTrack
                : (owned ? EFurnitureUiRowStyle.Track : EFurnitureUiRowStyle.LockedTrack);
            rows.Add(new FurnitureUiAction(track.Title, () =>
            {
                if (CanReachGramophone() && Manager.TrySelectGramophoneTrack(phase, track.Id))
                    ShowGramophone(phase);
            }, owned && !selected, style: style));
        }

        string heading = buying ? CLocale.Get("ui.furnitureplacement.gramophone_record_shop", "축음기 · 음반 구매")
            : (phase == EBackgroundSound.CafeOpen ? CLocale.Get("ui.furnitureplacement.gramophone_open", "축음기 · 영업 중") : CLocale.Get("ui.furnitureplacement.gramophone_closed", "축음기 · 영업 후"));
        _menu.Show(heading, buying ? CLocale.Get("ui.furnitureplacement.purchased_records_can_be_used_in_both_periods", "한 번 산 음반은 두 시간대에서 모두 쓸 수 있어요.")
            : CLocale.Get("ui.furnitureplacement.choose_a_track_from_your_purchased_or_default_music", "구매한 음반과 기본곡 중에서 재생할 곡을 고르세요."), rows,
            new[]
            {
                new FurnitureUiAction(CLocale.Get("ui.furnitureplacement.open", "영업 중"), () => ShowGramophone(EBackgroundSound.CafeOpen), buying || phase != EBackgroundSound.CafeOpen),
                new FurnitureUiAction(CLocale.Get("ui.furnitureplacement.after_hours", "영업 후"), () => ShowGramophone(EBackgroundSound.CafeClosed), buying || phase != EBackgroundSound.CafeClosed),
                new FurnitureUiAction(CLocale.Get("ui.furnitureplacement.buy_records", "음반 구매"), () => ShowGramophone(phase, true), !buying),
            }, balance: buying ? (int?)Manager.Balance : null);
    }

    public void OpenShop()
    {
        if (!IsOpen && !_otter.CanOpenFurniture || Manager?.CanManageFurniture != true) return;
        EndWorld();
        _otter.SetFurnitureHud(false);
        var rows = new List<FurnitureUiAction>();
        foreach (CCafeFurnitureItem item in CCafeFurnitureRules.Items)
        {
            if (item.RewardOnly) continue;
            bool owned = Manager.FindFurniture(item.Id) != null;
            rows.Add(new FurnitureUiAction(item.DisplayName,
                () => { Manager.TryBuyFurniture(item); OpenShop(); },
                !owned && Manager.Balance >= item.Price && Resources.Load<GameObject>("Furniture/" + item.Asset) != null,
                item.Asset, owned ? CLocale.Get("ui.furnitureplacement.purchased", "구매 완료") : $"{item.Price} G"));
        }
        _menu.Show("가구 상점", CLocale.Get("ui.furnitureplacement.purchased_furniture_can_be_placed_from_the_furniture_menu", "구매한 가구는 가구 배치에서 꺼낼 수 있어요."), rows,
            new[] { new FurnitureUiAction("가구 배치", OpenInventory) }, balance: Manager.Balance);
    }

    public void OpenInventory()
    {
        if (!IsOpen && !_otter.CanOpenFurniture || Manager?.CanManageFurniture != true) return;
        EndWorld();
        _otter.SetFurnitureHud(false);
        var tabs = new FurnitureUiAction[InventoryTabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            var category = (EFurnitureCategory)i;
            tabs[i] = new FurnitureUiAction(CLocale.Translate(InventoryTabs[i]), () =>
            {
                _inventoryCategory = category;
                OpenInventory();
            });
        }

        var rows = new List<FurnitureUiAction>();
        foreach (CCafeFurnitureItem item in CCafeFurnitureRules.Items)
        {
            if (item.Category != _inventoryCategory) continue;
            CFurnitureSaveData owned = Manager.FindFurniture(item.Id);
            if (item.RewardOnly && owned == null) continue;
            rows.Add(new FurnitureUiAction(item.DisplayName, () => BeginPlacement(item),
                enabled: owned != null, thumbnail: item.Asset,
                detail: owned == null ? CLocale.Get("ui.furnitureplacement.not_owned", "미구매") : owned.placed ? CLocale.Get("ui.furnitureplacement.placed", "설치 중") : CLocale.Get("ui.furnitureplacement.in_storage", "보관 중")));
        }
        _menu.Show("가구 배치", CLocale.Get("ui.furnitureplacement.choose_furniture_to_place_in_the_hall_or_return_to_storage", "가구를 골라 홀에 놓거나 회수할 수 있어요."), rows,
            new[] { new FurnitureUiAction("가구 상점", OpenShop) },
            tabs: tabs, activeTab: (int)_inventoryCategory);
    }

    private void BeginPlacement(CCafeFurnitureItem item)
    {
        CFurnitureSaveData owned = Manager.FindFurniture(item.Id);
        if (owned == null) return;
        var rows = new List<FurnitureUiAction>
        {
            new FurnitureUiAction(owned.placed ? "직접 이동" : "직접 설치", () => BeginWorld(item, true)),
            new FurnitureUiAction("탑뷰 배치", () => BeginWorld(item, false))
        };
        if (owned.placed)
            rows.Add(new FurnitureUiAction(CLocale.Get("ui.furnitureplacement.return_to_storage", "보관함으로 회수"), () => { Manager.TryStoreFurniture(item.Id); OpenInventory(); }));
        _menu.Show(item.DisplayName, CLocale.Get("ui.furnitureplacement.place_furniture_in_green_areas", "초록색 구역에 놓을 수 있어요."), rows,
            new[] { new FurnitureUiAction(CLocale.Get("ui.furnitureplacement.furniture_list", "가구 목록"), OpenInventory) }, preview: item.Asset);
    }

    private void BeginWorld(CCafeFurnitureItem item, bool direct)
    {
        if (Manager?.CanManageFurniture != true || _hallCamera == null) return;
        var source = Resources.Load<GameObject>("Furniture/" + item.Asset);
        if (source == null) return;
        CFurnitureSaveData owned = Manager.FindFurniture(item.Id);
        _editing = item;
        _directPlacementSession = direct;
        SetShortcutVisible(direct);
        _hiddenOriginal = owned?.placed == true ? _placed.transform.Find(item.Name)?.gameObject : null;
        if (_hiddenOriginal != null)
        {
            if (direct) SetModelVisualHidden(_hiddenOriginal, true);
            else _hiddenOriginal.SetActive(false);
        }
        FindFixedCells();
        _position = new CFurnitureSaveData { id = item.Id, placed = true, rotation = owned?.rotation ?? 0 };
        if (owned?.placed == true) { _position.x = owned.x; _position.z = owned.z; }
        else if (!direct)
        {
            bool found = false;
            foreach (RectInt zone in CCafeFurnitureRules.FloorZones)
            {
                for (int z = zone.yMin; z < zone.yMax && !found; z++)
                    for (int x = zone.xMin; x < zone.xMax && !found; x++)
                    {
                        _position.x = x; _position.z = z; found = IsValid();
                    }
                if (found) break;
            }
        }
        _menu.Close();
        _tools.SetActive(true);
        _tools.transform.SetAsLastSibling();

        _ghost = Spawn(item, source, "Placement preview", _placed.transform);
        DrawGuides();
        if (direct)
        {
            _cancel.GetComponentInChildren<TMP_Text>(true).text = CLocale.Translate("취소");
            PrepareDirectGhost();
            _viewLabel.text = CLocale.Translate("탑뷰 배치");
            UpdateDirectPlacement();
        }
        else
        {
            EnterOverview();
            Preview();
        }
    }

    private void SetShortcutVisible(bool visible)
    {
        bool show = visible && !UnityEngine.Device.Application.isMobilePlatform;
        _rotateKey.SetActive(show);
        _placeKey.SetActive(show);
    }

    private void EnterOverview()
    {
        _hallWasEnabled = _hallCamera.enabled;
        _overview = new GameObject("Furniture Top View").AddComponent<Camera>();
        _overview.CopyFrom(_hallCamera);
        _overview.targetTexture = null;
        _overview.depth = _hallCamera.depth + 1;
        _overview.orthographic = true;
        _overview.orthographicSize = 7f;
        _overview.ResetProjectionMatrix();
        _overview.ResetWorldToCameraMatrix();
        _overview.nearClipPlane = OverviewCameraHeight - OverviewCutHeight;
        _overview.farClipPlane = 60f;
        Canvas.ForceUpdateCanvases();
        ResetView();
        _hallCamera.enabled = false;
    }

    private void ExitOverview()
    {
        if (_overview == null) return;
        _overview.enabled = false;
        Object.Destroy(_overview.gameObject);
        _overview = null;
        if (_hallCamera != null) _hallCamera.enabled = _hallWasEnabled;
    }

    private void SelectPoint(Vector3 point)
    {
        RectInt footprint = CCafeFurnitureRules.Footprint(_editing, _position);
        _position.x = Mathf.FloorToInt(point.x / CCafeFurnitureRules.Cell) - (footprint.width - 1) / 2;
        _position.z = Mathf.FloorToInt(point.z / CCafeFurnitureRules.Cell) - (footprint.height - 1) / 2;
        Preview();
    }

    private void PrepareDirectGhost()
    {
        _ghostRenderers = _ghost.GetComponentsInChildren<Renderer>(true);
        foreach (Collider collider in _ghost.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        if (_ghostMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) _ghostMaterial = new Material(shader);
        }
        if (_ghostMaterial == null) return;
        _ghostProperties = new MaterialPropertyBlock();
        foreach (Renderer renderer in _ghostRenderers)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Texture texture = materials[i] != null ? materials[i].mainTexture : null;
                _ghostProperties.Clear();
                if (texture != null) _ghostProperties.SetTexture("_MainTex", texture);
                _ghostProperties.SetColor("_Color", Color.white);
                renderer.SetPropertyBlock(_ghostProperties, i);
                materials[i] = _ghostMaterial;
            }
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    internal void UpdateDirectPlacement()
    {
        if (!IsDirectPlacement || _position == null || _ghost == null) return;
        // 이동 방향과 관계없이 화면의 정면을 기준으로 배치한다.
        Vector3 forward = Vector3.ProjectOnPlane(_hallCamera.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
        RectInt footprint = CCafeFurnitureRules.Footprint(_editing, _position);
        float reach = .8f + Mathf.Max(footprint.width, footprint.height) * CCafeFurnitureRules.Cell * .5f;
        Vector3 point = _otter.transform.position + forward * reach;
        int x = Mathf.FloorToInt(point.x / CCafeFurnitureRules.Cell) - (footprint.width - 1) / 2;
        int z = Mathf.FloorToInt(point.z / CCafeFurnitureRules.Cell) - (footprint.height - 1) / 2;
        _position.x = x;
        _position.z = z;
        bool valid = IsValid();
        var cell = new Vector2Int(x, z);
        if (_lastDirectValid == valid && _lastDirectCell == cell && _lastDirectRotation == _position.rotation) return;
        _lastDirectValid = valid;
        _lastDirectCell = cell;
        _lastDirectRotation = _position.rotation;
        ShowPreview(valid);
    }

    private void Rotate()
    {
        if (_position == null) return;
        _position.rotation = (_position.rotation + 1) % 4;
        if (IsDirectPlacement) UpdateDirectPlacement();
        else Preview();
    }

    private void Commit()
    {
        if (IsDirectPlacement) UpdateDirectPlacement();
        if (!IsValid() || !Manager.TryPlaceFurniture(_editing, _position)) return;
        OpenInventory();
    }

    private bool IsValid()
    {
        if (_editing == null || _position == null || Manager?.CanManageFurniture != true
            || !CCafeFurnitureRules.Fits(_editing, _position, Manager.Furniture))
            return false;

        Vector3 otter = _otter.transform.position;
        RectInt rect = CCafeFurnitureRules.Footprint(_editing, _position);
        float size = CCafeFurnitureRules.Cell;
        if (otter.x >= rect.xMin * size - .25f && otter.x <= rect.xMax * size + .25f
            && otter.z >= rect.yMin * size - .25f && otter.z <= rect.yMax * size + .25f) return false;
        foreach (Vector2Int cell in rect.allPositionsWithin)
            if (_fixedCells.Contains(cell)) return false;
        Pose standing = CCafeFurnitureRules.FriendPose(_editing, _position);
        Vector3 side = standing.rotation * Vector3.right * .12f;
        return !IsFixedCell(standing.position - side) && !IsFixedCell(standing.position + side);
    }

    private bool IsFixedCell(Vector3 point) => _fixedCells.Contains(new Vector2Int(
        Mathf.FloorToInt(point.x / CCafeFurnitureRules.Cell), Mathf.FloorToInt(point.z / CCafeFurnitureRules.Cell)));

    private void Preview()
    {
        if (_ghost != null) ShowPreview(IsValid());
    }

    private void ShowPreview(bool valid)
    {
        if (_directPlacementSession && _ghostMaterial != null)
        {
            Color tint = valid ? new Color(.45f, 1f, .58f, .55f) : new Color(1f, .34f, .28f, .55f);
            foreach (Renderer renderer in _ghostRenderers)
            {
                if (renderer == null) continue;
                int count = renderer.sharedMaterials.Length;
                for (int i = 0; i < count; i++)
                {
                    renderer.GetPropertyBlock(_ghostProperties, i);
                    _ghostProperties.SetColor("_Color", tint);
                    renderer.SetPropertyBlock(_ghostProperties, i);
                }
            }
        }
        _ghost.transform.SetPositionAndRotation(CCafeFurnitureRules.Position(_editing, _position), CCafeFurnitureRules.Facing(_position));
        _confirm.interactable = valid;
        if (IsDirectPlacement) _placeKey.GetComponent<CanvasGroup>().alpha = valid ? 1f : .55f;
        _hint.text = (valid ? _editing.DisplayName + CLocale.Get("ui.furnitureplacement.place_on_green_tiles_drag_to_move", "  /  초록 칸에 설치 · 드래그로 이동")
            : CLocale.Get("ui.furnitureplacement.cannot_place_here_choose_an_available_green_tile", "이곳에는 설치할 수 없어요 · 설치 가능한 초록색 칸을 골라주세요"))
            + CLocale.Get("ui.furnitureplacement.nred_entrance_orange_friend_s_space", "\n빨강 × 출입구   /   주황 × 친구 이용 자리");
        if (IsDirectPlacement)
            _hint.text = (valid ? _editing.DisplayName + "  /  설치 가능 · 이동해서 위치 조정"
                : "설치할 수 없어요 · 다른 위치로 이동해 주세요")
                + CLocale.Get("ui.furnitureplacement.nred_entrance_orange_friend_s_space", "\n빨강 × 출입구   /   주황 × 친구 이용 자리");
        if (_perspectivePreview)
            _hint.text = (valid ? _editing.DisplayName + CLocale.Get("ui.furnitureplacement.preview_placement", "  /  설치할 모습을 확인해요")
                : CLocale.Get("ui.furnitureplacement.cannot_place_here_switch_to_top_view_to_move_it", "이곳에는 설치할 수 없어요. 위에서 보기로 위치를 바꿔 주세요."))
                + (UnityEngine.Device.Application.isMobilePlatform
                    ? CLocale.Get("ui.furnitureplacement.ndrag_to_rotate_pinch_to_zoom_double_tap_right_to_reset", "\n드래그로 회전 · 핀치로 확대 / 오른쪽 두 번 터치로 초기화")
                    : CLocale.Get("ui.furnitureplacement.ndrag_to_rotate_scroll_to_zoom_middle_click_to_reset", "\n드래그로 회전 · 휠로 확대 / 휠 클릭으로 초기화"));
        DrawSelection(valid);
    }

    private const string SelectionRoot = "Selected furniture cells";
    private void DrawSelection(bool valid)
    {
        if (_selectionGuide != null)
        {
            _selectionGuide.gameObject.SetActive(false);
            Object.Destroy(_selectionGuide.gameObject);
        }
        _selectionGuide = new GameObject(SelectionRoot).transform;
        _selectionGuide.SetParent(_guides, false);
        Transform parent = _selectionGuide;
        Color c = valid ? new Color(.09f, .72f, .33f, .65f) : new Color(.94f, .19f, .12f, .66f);
        RectInt r = CCafeFurnitureRules.Footprint(_editing, _position);
        for (int z = r.yMin; z < r.yMax; z++)
            for (int x = r.xMin; x < r.xMax; x++)
                DrawMarker(parent, CCafeFurnitureRules.Floor(new Vector2(x + .5f, z + .5f)) + Vector3.up * .029f, .47f, c);
        Pose standing = CCafeFurnitureRules.FriendPose(_editing, _position);
        DrawMarker(parent, standing.position + Vector3.up * .035f,
            .29f, new Color(1f, .62f, .14f, .85f));
    }

    private void FindFixedCells()
    {
        _fixedCells.Clear();
        GameObject collisionRoot = GameObject.Find("Hall Collision");
        _fixtures = collisionRoot != null ? collisionRoot.GetComponentsInChildren<Collider>() : System.Array.Empty<Collider>();
        if (collisionRoot == null) return;
        // One cell is slightly inset to allow placing against, but not inside, walls.
        for (int z = -14; z < 12; z++)
            for (int x = -31; x < -13; x++)
            {
                var cell = new Vector2Int(x, z);
                Vector3 center = CCafeFurnitureRules.Floor(new Vector2(x + .5f, z + .5f));
                var clearVolume = new Bounds(center + Vector3.up * .63f, new Vector3(.46f, 1.2f, .46f));
                foreach (Collider fixture in _fixtures)
                    if (fixture.enabled && !fixture.isTrigger && fixture.bounds.Intersects(clearVolume))
                    {
                        _fixedCells.Add(cell);
                        break;
                    }
            }
    }

    private void DrawGuides()
    {
        _guides.gameObject.SetActive(true);
        if (!EnsureMarker()) return;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var colors = new List<Color>();
        var visited = new HashSet<Vector2Int>();
        var reserved = new HashSet<Vector2Int>();
        var occupied = new HashSet<Vector2Int>();
        foreach (CFurnitureSaveData placed in Manager.Furniture)
        {
            if (!placed.placed || placed.id == _editing.Id) continue;
            CCafeFurnitureItem item = CCafeFurnitureRules.Find(placed.id);
            if (item == null) continue;
            reserved.Add(CCafeFurnitureRules.FriendCell(item, placed));
            foreach (Vector2Int cell in CCafeFurnitureRules.Footprint(item, placed).allPositionsWithin)
                occupied.Add(cell);
        }

        var available = new Color(.18f, .82f, .57f, .46f);
        var entrance = new Color(.94f, .22f, .20f, .70f);
        var friend = new Color(1f, .62f, .14f, .72f);
        Vector3 dx = Vector3.right * .23f, dz = Vector3.forward * .23f;

        foreach (RectInt zone in CCafeFurnitureRules.FloorZones)
            foreach (Vector2Int cell in zone.allPositionsWithin)
                if (!CCafeFurnitureRules.EntranceClearance.Contains(cell) && !reserved.Contains(cell)
                    && !_fixedCells.Contains(cell) && !occupied.Contains(cell) && visited.Add(cell))
                    AddTile(cell, available, false);

        foreach (Vector2Int cell in CCafeFurnitureRules.EntranceClearance.allPositionsWithin)
            if (visited.Add(cell)) AddTile(cell, entrance, true);

        foreach (Vector2Int cell in reserved)
            if (visited.Add(cell)) AddTile(cell, friend, true);

        var grid = new GameObject("Furniture availability and reserved cells", typeof(MeshFilter), typeof(MeshRenderer));
        grid.transform.SetParent(_guides, false);
        _floorMesh = new Mesh { name = "Furniture floor grid" };
        _floorMesh.SetVertices(vertices);
        _floorMesh.SetTriangles(triangles, 0);
        _floorMesh.SetColors(colors);
        grid.GetComponent<MeshFilter>().sharedMesh = _floorMesh;
        PaintMarker(grid.GetComponent<MeshRenderer>(), Color.white);

        void AddTile(Vector2Int cell, Color color, bool blocked)
        {
            Vector3 center = CCafeFurnitureRules.Floor((Vector2)cell + Vector2.one * .5f) + Vector3.up * .022f;
            AddQuad(center, dx, dz, color);
            if (!blocked) return;
            // A cross makes the reserved cells distinguishable even without color.
            Vector3 mark = center + Vector3.up * .002f;
            var cross = new Color(.24f, .12f, .10f, .88f);
            AddQuad(mark, (Vector3.right + Vector3.forward) * .115f, (-Vector3.right + Vector3.forward) * .018f, cross);
            AddQuad(mark, (Vector3.right - Vector3.forward) * .115f, (Vector3.right + Vector3.forward) * .018f, cross);
        }

        void AddQuad(Vector3 center, Vector3 right, Vector3 forward, Color color)
        {
            int i = vertices.Count;
            vertices.Add(center - right - forward); vertices.Add(center - right + forward);
            vertices.Add(center + right + forward); vertices.Add(center + right - forward);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
            for (int v = 0; v < 4; v++) colors.Add(color);
        }
    }

    private bool EnsureMarker()
    {
        if (_marker != null) return true;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) return false;
        _marker = new Material(shader);
        return true;
    }

    private void DrawMarker(Transform parent, Vector3 position, float size, Color color)
    {
        if (!EnsureMarker()) return;
        GameObject tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
        tile.name = "Placement marker";
        tile.transform.SetParent(parent, false);
        tile.transform.SetPositionAndRotation(position, Quaternion.Euler(90, 0, 0));
        tile.transform.localScale = new Vector3(size, size, 1);
        Collider collider = tile.GetComponent<Collider>();
        if (collider != null) { collider.enabled = false; Object.Destroy(collider); }
        PaintMarker(tile.GetComponent<MeshRenderer>(), color);
    }

    private void PaintMarker(MeshRenderer renderer, Color color)
    {
        renderer.sharedMaterial = _marker;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_Color", color);
        renderer.SetPropertyBlock(properties);
    }

    internal void SetInstrumentVisualHidden(string id, bool hidden)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (hidden) _hiddenInstruments.Add(id);
        else _hiddenInstruments.Remove(id);
        CCafeFurnitureItem item = CCafeFurnitureRules.Find(id);
        if (item == null || _placed == null) return;
        // RefreshPlaced destroys the previous mount at the end of the frame; update both
        // if the replacement has already been spawned.
        foreach (Transform mount in _placed.transform)
            if (mount.name == item.Name)
                SetModelVisualHidden(mount.gameObject, hidden || (_directPlacementSession && mount.gameObject == _hiddenOriginal));
    }

    private void SetModelVisualHidden(GameObject mount, bool hidden)
    {
        // Keep the placement root, collision, and friend anchor intact.
        if (mount.transform.childCount == 0) return;
        foreach (Renderer renderer in mount.transform.GetChild(0).GetComponentsInChildren<Renderer>(true))
        {
            if (hidden)
            {
                if (!_hiddenInstrumentRenderers.ContainsKey(renderer))
                    _hiddenInstrumentRenderers.Add(renderer, (renderer.forceRenderingOff, renderer.shadowCastingMode));
                renderer.forceRenderingOff = true;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (_hiddenInstrumentRenderers.TryGetValue(renderer, out var original))
            {
                renderer.forceRenderingOff = original.ForcedOff;
                renderer.shadowCastingMode = original.ShadowMode;
                _hiddenInstrumentRenderers.Remove(renderer);
            }
        }
    }

    private void RefreshPlaced()
    {
        _placedGramophone = null;
        for (int i = _placed.transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = _placed.transform.GetChild(i).gameObject;
            if (child == _guides.gameObject || child == _ghost) continue;
            // Discard saved renderer states before replacing the old mount.
            SetModelVisualHidden(child, false);
            child.SetActive(false);
            Object.Destroy(child);
        }
        foreach (CFurnitureSaveData saved in Manager.Furniture)
        {
            if (!saved.placed) continue;
            CCafeFurnitureItem item = CCafeFurnitureRules.Find(saved.id);
            if (item == null) continue;
            GameObject source = Resources.Load<GameObject>("Furniture/" + item.Asset);
            if (source == null) continue;
            GameObject model = Spawn(item, source, item.Name, _placed.transform);
            model.transform.SetPositionAndRotation(CCafeFurnitureRules.Position(item, saved), CCafeFurnitureRules.Facing(saved));
            if (_hiddenInstruments.Contains(item.Id)) SetModelVisualHidden(model, true);
            if (item.Id == CCafeFurnitureRules.GramophoneId) _placedGramophone = model.transform;
            var box = model.AddComponent<BoxCollider>();
            box.size = new Vector3(item.Width * CCafeFurnitureRules.Cell * .92f, .9f,
                item.Depth * CCafeFurnitureRules.Cell * .92f);
            box.center = Vector3.up * .45f;
            var anchor = new GameObject("Friend Stand 1").transform;
            anchor.SetParent(model.transform, true);
            Pose standing = CCafeFurnitureRules.FriendPose(item, saved);
            anchor.SetPositionAndRotation(standing.position, standing.rotation);
            if (_editing?.Id == saved.id)
            {
                _hiddenOriginal = model;
                if (_directPlacementSession) SetModelVisualHidden(model, true);
                else model.SetActive(false);
            }
        }
    }

    private static GameObject Spawn(CCafeFurnitureItem item, GameObject source, string label, Transform parent)
    {
        var mount = new GameObject(label);
        mount.transform.SetParent(parent, false);
        GameObject visual = Object.Instantiate(source, mount.transform, false);
        if (item.Id == "yeoul-statue") visual.transform.localScale *= .84f;
        return mount;
    }

    private void EndWorld()
    {
        ExitOverview();
        if (_ghost != null) { _ghost.SetActive(false); Object.Destroy(_ghost); _ghost = null; }
        if (_guides != null)
        {
            _guides.gameObject.SetActive(false);
            for (int i = _guides.childCount - 1; i >= 0; i--)
            {
                GameObject guide = _guides.GetChild(i).gameObject;
                guide.SetActive(false);
                Object.Destroy(guide);
            }
            _selectionGuide = null;
        }
        if (_tools != null) _tools.SetActive(false);
        _cancel.GetComponentInChildren<TMP_Text>(true).text = CLocale.Translate("돌아가기");
        if (_floorMesh != null) { Object.Destroy(_floorMesh); _floorMesh = null; }
        if (_hiddenOriginal != null)
        {
            if (_directPlacementSession && !_hiddenInstruments.Contains(_editing.Id))
                SetModelVisualHidden(_hiddenOriginal, false);
            _hiddenOriginal.SetActive(true);
        }
        _hiddenOriginal = null;
        _perspectivePreview = _previewPoseDirty = false;
        _directPlacementSession = false;
        _lastDirectValid = null;
        _lastDirectRotation = -1;
        _ghostRenderers = System.Array.Empty<Renderer>();
        _viewLabel.text = CLocale.Translate("3인칭 보기");
        _pressed = _dragged = _pinching = _touchSequence = false;
        _editing = null; _position = null;
    }

    internal bool TryGoBack()
    {
        if (!IsOpen) return false;
        if (_perspectivePreview || (_directPlacementSession && _overview != null)) ToggleView();
        else if (_editing != null) OpenInventory();
        else if (_gramophoneShopPhase.HasValue) ShowGramophone(_gramophoneShopPhase.Value);
        else Close();
        return true;
    }

    public void Close()
    {
        _musicMenuOpen = false;
        _gramophoneShopPhase = null;
        EndWorld();
        _menu.Close();
        _otter.RestoreFurnitureHud();
    }

    public void Dispose()
    {
        EndWorld();
        _menu.Close();
        Object.Destroy(_placed);
        if (_marker != null) Object.Destroy(_marker);
        if (_ghostMaterial != null) Object.Destroy(_ghostMaterial);
        if (_shortcutSprite != null) Object.Destroy(_shortcutSprite);
        if (_shortcutTexture != null) Object.Destroy(_shortcutTexture);
    }

    private Button AddTool(string label, float x, Vector2 size, int fontSize, UnityEngine.Events.UnityAction action)
    {
        Button button = MakeButton(_toolbar, label, new Vector2(.5f, .5f), new Vector2(x, 0), action);
        ((RectTransform)button.transform).sizeDelta = size;
        var text = button.GetComponentInChildren<TextMeshProUGUI>();
        text.rectTransform.sizeDelta = size - new Vector2(12f, 6f);
        text.fontSize = fontSize;
        return button;
    }

    private Sprite GetShortcutSprite()
    {
        if (_shortcutSprite != null) return _shortcutSprite;
        const int size = 32;
        const float radius = 7f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius));
            float dy = Mathf.Max(0f, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius));
            byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy)));
            pixels[y * size + x] = new Color32(255, 255, 255, alpha);
        }
        _shortcutTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        _shortcutTexture.SetPixels32(pixels);
        _shortcutTexture.Apply(false, true);
        _shortcutSprite = Sprite.Create(_shortcutTexture, new Rect(0, 0, size, size), Vector2.one * .5f);
        return _shortcutSprite;
    }

    private GameObject MakeShortcut(Button button, string key)
    {
        Sprite round = GetShortcutSprite();
        float size = key == "F" ? 30f : 26f;
        var frame = new GameObject("Placement Key " + key, typeof(Image), typeof(CanvasGroup)).GetComponent<Image>();
        RectTransform rect = frame.rectTransform;
        rect.SetParent(button.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, .5f);
        rect.anchoredPosition = new Vector2(32f, 0f);
        rect.sizeDelta = Vector2.one * size;
        frame.sprite = round;
        frame.type = Image.Type.Simple;
        frame.color = new Color32(69, 35, 21, 255);
        frame.raycastTarget = false;
        frame.GetComponent<CanvasGroup>().blocksRaycasts = false;

        var face = new GameObject("Key Face", typeof(Image)).GetComponent<Image>();
        face.rectTransform.SetParent(rect, false);
        face.rectTransform.anchorMin = Vector2.zero;
        face.rectTransform.anchorMax = Vector2.one;
        face.rectTransform.offsetMin = new Vector2(2.5f, 3f);
        face.rectTransform.offsetMax = new Vector2(-2.5f, -2f);
        face.sprite = round;
        face.type = Image.Type.Simple;
        face.color = new Color32(255, 249, 220, 255);
        face.raycastTarget = false;

        var label = MakeLabel(face.rectTransform, key, Vector2.one * .5f, Vector2.zero,
            new Vector2(size - 5f, size - 5f), key == "F" ? 20 : 17);
        label.color = new Color32(69, 35, 21, 255);
        label.fontStyle = FontStyles.Bold;
        frame.gameObject.SetActive(false);
        return frame.gameObject;
    }

    private Button MakeButton(RectTransform parent, string label, Vector2 anchor, Vector2 offset, UnityEngine.Events.UnityAction action)
    {
        var image = new GameObject(label, typeof(Image)).GetComponent<Image>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = offset;
        rect.sizeDelta = new Vector2(154, 54);
        CCafeSecondaryButton.ApplySurface(image);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        TMP_Text t = MakeLabel(rect, label, new Vector2(.5f, .5f), Vector2.zero, rect.sizeDelta, 24);
        CCafeSecondaryButton.ApplyLabel((TextMeshProUGUI)t);
        return button;
    }

    private TMP_Text MakeLabel(RectTransform parent, string displayName, Vector2 anchor, Vector2 point,
        Vector2 size, int fontSize)
    {
        var label = new GameObject(displayName, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(parent, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = anchor;
        label.rectTransform.anchoredPosition = point;
        label.rectTransform.sizeDelta = size;
        label.font = _font;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = CLocale.Translate(displayName);
        return label;
    }
}
