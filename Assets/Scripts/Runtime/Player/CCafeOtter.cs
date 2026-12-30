using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class CCafeOtter : MonoBehaviour
{
    private enum EMode
    {
        Hall,
        Approach,
        Turn,
        Work,
        Title,
        EnteringHall,
        EnteringBusiness,
        InstallingMachines,
        BusinessHall,
        EnteringWork
    }

    private enum EMotion
    {
        Idle = 0,
        MoveWalk = 1,
        MoveRun = 2,
        WorkIdle = 3,
        WorkStepL = 4,
        WorkStepR = 5,
        CupAim = 6,
        CupThrow = 7
    }

    private const float BusinessTransitionTime = 0.5f;

    private static readonly int _MOTION_HASH = Animator.StringToHash("Motion");
    private static readonly int _CHARGE_HASH = Animator.StringToHash("Charge");
    private static readonly int _THROW_STATE_HASH = Animator.StringToHash("Base Layer.CupThrow");

    [SerializeField] private CharacterController _controller;
    [SerializeField] private Animator _animator;
    [SerializeField] private Camera _hallCamera;
    [SerializeField] private Camera _workCamera;
    [SerializeField] private GameObject _workUI;
    [SerializeField] private Transform _afterHoursGuestSpot;
    [SerializeField] private Transform _secondAfterHoursGuestSpot;
    [SerializeField] private bool _useBusinessCycle;
    [SerializeField] private bool _enableFurnitureAndDialogue;
    [SerializeField] private Transform _standAnchor;
    [SerializeField] private BoxCollider _entryArea;
    [SerializeField] private Transform _morningEntrance;
    private Pose _initialHallPose;
    private CanvasGroup _nightFade;
    private CNewDayCard _newDayCard;
    private Canvas _workCanvas;
    [SerializeField] private Transform _cup;
    [SerializeField] private CShootingManager _shooting;
    [SerializeField] private float _walkSpeed = 0.78f;
    [SerializeField] private float _runSpeed = 2.11f;
    [SerializeField] private float _turnSpeed = 540f;
    [SerializeField] private float _alignSpeed = 2.1f;
    [SerializeField] private float _railSpeed = 10f;
    [SerializeField, Min(0f)] private float _throwBlendTime = 0.12f;
    [SerializeField] private float _handContactTime = 0.1f;
    [SerializeField] private float _maxAimTurn = 7f;
    [SerializeField, Range(0f, 1f)] private float _aimTurnScale = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _throwSkipRatio = 0.6f;

    [Header("컵 받으러 가기")]
    [SerializeField] private CCupCatchCarrier _catchCarrier;
    [Tooltip("던지고 이 시간이 지나면 던지기 마무리 동작을 끊고 컵이 돌아올 자리로 걸어감")]
    [SerializeField, Min(0f)] private float _catchStartTime = 0.35f;
    [Tooltip("컵이 레일에 닿기 이만큼 전에 받을 자리에 도착하게 걸음 속도를 맞춤")]
    [SerializeField, Min(0f)] private float _catchLeadTime = 0.12f;
    [Tooltip("받으러 갈 때 걸음 속도의 최소·최대(m/s)")]
    [SerializeField] private Vector2 _catchSpeedRange = new Vector2(0.96f, 2.56f);

    [Header("타이틀")]
    [SerializeField] private Canvas _titleUiPrefab;
    [SerializeField] private Renderer[] _titleForeground = System.Array.Empty<Renderer>();
    [SerializeField] private Vector3 _titleCameraOffset = new Vector3(4.5f, 2.4f, -2.1f);
    [SerializeField, Min(0.1f)] private float _titleCameraSize = 2.1f;
    [SerializeField] private Vector2 _titleNearClip; // X: upward slope; Y: distance (zero disables).
    [SerializeField, Min(0f)] private float _titleStandBack = 0.22f;
    [SerializeField, Min(0.1f)] private float _titleTransitionTime = 1.35f;

    private readonly List<Renderer> _hiddenTitleForeground = new List<Renderer>();
    private readonly List<CCustomer> _afterHoursGuests = new List<CCustomer>();
    private CCustomerOrderManager _customerOrders;
    private readonly List<(CCustomer Guest, CCustomerActor Actor, Pose Fallback)> _afterHoursActors =
        new List<(CCustomer, CCustomerActor, Pose)>(2);
    private int _afterHoursFurnitureRevision = -1;
    private const float GuestTalkRange = 2.1f;
    private float _titleProjectionAspect;
    private EMode _mode;
    private float _floorY;
    private Vector3 _station;
    private float _cupOrigin;
    private CCafeBusinessUI _businessUI;
    private CTitleSaveSlots _titleSaveSlots;
    private Canvas _titleUI;
    private CAudioSettingsUI _audioSettings;
    private Pose _workCameraPose;
    private float _workCameraSize;
    private float _workReferenceAspect;

    /// <summary>작업대에서 컵을 다루는 중인지.</summary>
    public bool IsWorking => _mode == EMode.Work;

    public bool TryGetHallCharacterScreenPoint(out Vector2 point)
    {
        point = default;
        if (_mode != EMode.Hall || _hallCamera == null || !_hallCamera.isActiveAndEnabled) return false;

        Vector3 center = _controller != null && _controller.enabled
            ? _controller.bounds.center : transform.position + Vector3.up * 0.5f;
        Vector3 projected = _hallCamera.WorldToScreenPoint(center);
        if (projected.z <= 0f || !_hallCamera.pixelRect.Contains(projected)) return false;

        point = projected;
        return true;
    }
    private Vector3 _americanoLaunchPosition;
    public bool CanStartSecondDay { get; private set; }
    public bool CanStartThirdDay { get; private set; }
    public bool CanStartFifthDay { get; private set; }
    private Vector3 _conPannaLaunchPosition;

    public bool IsBusinessMenuOpen => _businessUI?.Menu?.IsOpen == true;
    public bool IsInstallingMachines => _mode == EMode.InstallingMachines;
    public bool IsPreparingWater => IsInstallingMachines && CGameManager.Instance?.NeedsOpeningWaterSetup == true;
    public bool IsPreparingMilk => IsInstallingMachines && CGameManager.Instance?.NeedsOpeningMilkSetup == true;
    public bool CanInstallMachines => _mode == EMode.Hall && _shooting.HasMachinePlacement
        && CGameManager.Instance != null && !CGameManager.Instance.TutorialCheck(0, isDay: false);
    public bool IsHallModalOpen => IsInstallingMachines || IsBusinessMenuOpen
        || _businessUI?.Upgrades?.IsOpen == true || _businessUI?.IsStoryUnlockPending == true
        || _businessUI?.RecipeBook?.IsOpen == true || _businessUI?.Furniture?.IsOpen == true
        || _businessUI?.GuestDialogue?.IsOpen == true || _businessUI?.FriendNotebook?.IsOpen == true
        || _businessUI?.AchievementBoard?.IsOpen == true;

    internal Camera FurnitureHallCamera => _hallCamera;
    internal bool CanUseGramophone => !CAudioSettingsUI.BlocksGameplayInput && !IsBusinessMenuOpen
        && _businessUI?.Upgrades?.IsOpen != true && _businessUI?.RecipeBook?.IsOpen != true
        && _businessUI?.FriendNotebook?.IsOpen != true && _businessUI?.AchievementBoard?.IsOpen != true
        && _businessUI?.IsStoryUnlockPending != true && CGameManager.Instance is CGameManager manager
        && (_mode == EMode.Hall && manager.BusinessState == EBusinessState.Closed
            || _mode == EMode.BusinessHall && manager.CanMakeDrinks);

    internal bool SupportsFurnitureAndDialogue => _enableFurnitureAndDialogue
        || string.Equals(gameObject.scene.name, "Pooltest4", System.StringComparison.OrdinalIgnoreCase);

    internal bool CanOpenFurniture => SupportsFurnitureAndDialogue
        && CanStartBusiness(CGameManager.Instance) && !IsHallModalOpen
        && CGameManager.Instance.CanManageFurniture;

    internal void SetFurnitureHud(bool visible)
    {
        if (!visible) SetMotion(EMotion.Idle);
        _audioSettings?.SetEntryVisible(visible);
    }

    internal void RestoreFurnitureHud() => SetFurnitureHud(true);

    public bool CanControlHallCamera => (_mode == EMode.Hall || _mode == EMode.BusinessHall)
        && (!IsHallModalOpen || _mode == EMode.Hall && _businessUI?.Furniture?.IsDirectPlacement == true)
        && !CAudioSettingsUI.BlocksGameplayInput;

    internal bool IsOverHallMoveStick(Vector2 position) => _businessUI?.IsOverMoveStick(position) == true;

    public bool IsWalkingDuringBusiness => _mode == EMode.BusinessHall;
    public bool CanStartManufacturing => IsWalkingDuringBusiness && !IsHallModalOpen
        && !CAudioSettingsUI.BlocksGameplayInput && CGameManager.Instance?.CanMakeDrinks == true
        && _entryArea != null && _entryArea.bounds.Contains(transform.position + Vector3.up * 0.1f);

    public bool ShowWalkDuringBusiness => IsWorking
        && CGameManager.Instance is CGameManager manager && manager.CanMakeDrinks && !manager.IsWaitingForTutorialServe;

    public bool CanWalkDuringBusiness => ShowWalkDuringBusiness && !IsHallModalOpen
        && !CAudioSettingsUI.BlocksGameplayInput && _shooting.CanLeaveWorkStation;

    public bool TryGetWorkEntryScreenPoint(out Vector2 point)
    {
        point = default;
        if (!IsWalkingDuringBusiness || _entryArea == null || !_hallCamera.isActiveAndEnabled) return false;
        Bounds area = _entryArea.bounds;
        Vector3 goal = new Vector3(area.center.x, _floorY + 0.25f, area.center.z);
        Vector3 viewport = _hallCamera.WorldToViewportPoint(goal);
        if (viewport.z < 0f)
        {
            viewport.x = 1f - viewport.x;
            viewport.y = 1f - viewport.y;
        }
        point = _hallCamera.ViewportToScreenPoint(viewport);
        return true;
    }

    public bool CanShowRecipeBook => !IsHallModalOpen && (CanStartBusiness(CGameManager.Instance)
        || (IsWorking && CGameManager.Instance?.CanServeOrders == true && !CAudioSettingsUI.BlocksGameplayInput));
    public bool CanOpenRecipeBook => CanShowRecipeBook
        && (!IsWorking || (_shooting != null && (_shooting.CanPlaceMachine || _shooting.InFlight)));

    internal bool CanShowFriendNotebook => SupportsFurnitureAndDialogue && CanShowRecipeBook
        && CGameManager.Instance?.IsFriendNotebookUnlocked == true;

    internal bool CanOpenFriendNotebook => CanShowFriendNotebook && CanOpenRecipeBook;

    internal bool CanShowAchievementBoard => SupportsFurnitureAndDialogue && CanShowRecipeBook
        && CGameManager.Instance?.IsAchievementBoardUnlocked == true;
    internal bool CanOpenAchievementBoard => CanShowAchievementBoard && CanOpenRecipeBook;

    private void Start()
    {
        _floorY = transform.position.y;
        _initialHallPose = new Pose(transform.position, transform.rotation);
        _workCanvas = _workUI.GetComponent<Canvas>();

        if (_workUI.TryGetComponent(out CanvasScaler scaler) &&
            scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
            _workReferenceAspect = scaler.referenceResolution.x / scaler.referenceResolution.y;

        _cupOrigin = Vector3.Dot(_cup.position, _standAnchor.right);
        _shooting.Launched += OnLaunch;
        SetWorkView(false);
        SetMotion(EMotion.Idle);

        if (_useBusinessCycle)
        {
            _customerOrders = _workUI.GetComponentInChildren<CCustomerOrderManager>(true);
            if (CGameManager.Instance != null && !CGameManager.Instance.SupportsSaveSlots)
                CGameManager.Instance.CloseBusiness();
            CCafeBusinessUI uiPrefab = Resources.Load<CCafeBusinessUI>("Prefabs/UI/CafeBusinessUI");
            if (uiPrefab != null)
            {
                _businessUI = Instantiate(uiPrefab);
                _businessUI.Bind(this, _shooting, _customerOrders);
            }

            CAudioSettingsUI settingsPrefab = Resources.Load<CAudioSettingsUI>("Prefabs/UI/AudioSettingsUI");
            if (settingsPrefab != null)
            {
                _audioSettings = Instantiate(settingsPrefab);
                _audioSettings.Bind(_shooting, TryGoBackInCafe);
            }

            if (_titleUiPrefab != null) ShowTitle();
            else CSoundManager.Instance?.PlayBGM(EBackgroundSound.CafeClosed);
        }
    }

    private void ShowAfterHoursGuests(IReadOnlyList<CCustomer> guests, CCustomerOrderManager orders)
    {
        ClearAfterHoursGuests();
        foreach (CCustomer guest in guests)
        {
            if (guest == null) continue;
            CCustomerActor actor = orders?.TakeAfterHoursActor(guest);
            if (actor == null)
            {
                CCustomerActor prefab = guest.CustomerData?.ActorPrefab;
                if (prefab == null || _afterHoursActors.Count >= 2) continue;

                Transform spot = _afterHoursActors.Count == 0
                    ? _afterHoursGuestSpot : _secondAfterHoursGuestSpot;
                if (spot == null) continue;
                actor = Instantiate(prefab, spot, false);
            }

            Transform fallbackSpot = _afterHoursActors.Count == 0 ? _afterHoursGuestSpot : _secondAfterHoursGuestSpot;
            Pose fallback = guest.TryGetPreferredFurniturePose(out _) && fallbackSpot != null
                ? new Pose(fallbackSpot.position, fallbackSpot.rotation)
                : new Pose(actor.transform.position, actor.transform.rotation);
            _afterHoursActors.Add((guest, actor, fallback));
        }
        RefreshAfterHoursGuestSpots();
    }

    private void RefreshAfterHoursGuestSpots()
    {
        if (_afterHoursActors.Count == 0 || CGameManager.Instance is not CGameManager manager) return;

        bool furnitureChanged = _afterHoursFurnitureRevision != manager.FurnitureRevision;
        _afterHoursFurnitureRevision = manager.FurnitureRevision;
        foreach (var (guest, actor, fallback) in _afterHoursActors)
        {
            if (actor == null) continue;
            if (!guest.TryGetPreferredFurniturePose(out Pose standing, requireRegular: false)
                && _customerOrders?.TryGetHallWaitingPose(guest, out standing) != true)
                standing = fallback;
            if (furnitureChanged) actor.transform.SetPositionAndRotation(standing.position, standing.rotation);
            bool allowed = _businessUI?.Furniture?.IsOpen != true;
            guest.RefreshPerformance(actor, allowed);
            if (!allowed || !guest.CanPerform) actor.transform.rotation = standing.rotation;
        }
    }

    private void SetAfterHoursGuestsVisible(bool visible)
    {
        foreach (var (_, actor, _) in _afterHoursActors)
        {
            if (actor != null) actor.gameObject.SetActive(visible);
        }
    }

    private void ClearAfterHoursGuests()
    {
        _businessUI?.GuestDialogue?.Cancel();
        SetAfterHoursGuestsVisible(false);
        foreach (var (_, actor, _) in _afterHoursActors)
        {
            if (actor != null) Destroy(actor.gameObject);
        }
        _afterHoursActors.Clear();
        _afterHoursFurnitureRevision = -1;
    }

    private CCustomer FindNearbyGuest()
    {
        if (CAudioSettingsUI.BlocksGameplayInput || IsHallModalOpen) return null;
        if (_mode == EMode.BusinessHall)
        {
            if (CGameManager.Instance?.CanMakeDrinks != true) return null;
            return _customerOrders?.FindNearbyDialogueGuest(transform.position, GuestTalkRange);
        }
        if (_mode != EMode.Hall) return null;

        CCustomer closest = null;
        float nearest = GuestTalkRange * GuestTalkRange;
        foreach (var (guest, actor, _) in _afterHoursActors)
        {
            if (actor == null || !actor.gameObject.activeInHierarchy) continue;
            // 구형 마감 대사는 없는 손님도 있으므로 대화 버튼을 띄우기 전에 확인한다.
            if (!guest.CanTalkAfterClosing) continue;
            Vector3 offset = actor.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude >= nearest) continue;
            nearest = offset.sqrMagnitude;
            closest = guest;
        }
        return closest;
    }

    internal void TryTalkToGuest()
    {
        CCustomer guest = FindNearbyGuest();
        if (guest != null && _businessUI?.GuestDialogue?.TryOpen(guest, _mode == EMode.Hall) == true)
            SetMotion(EMotion.Idle);
    }

    private void OnEnable() => CLocale.Changed += RefreshTitleLocale;
    private void OnDisable() => CLocale.Changed -= RefreshTitleLocale;
    private void RefreshTitleLocale() => _titleSaveSlots?.RefreshLocale();

    private void OnDestroy()
    {
        if (_titleProjectionAspect > 0f && _workCamera != null) _workCamera.ResetProjectionMatrix();
        RestoreTitleForeground();
        if (_nightFade != null) Destroy(_nightFade.gameObject);
        ClearAfterHoursGuests();
        _businessUI?.RecipeBook?.Close();
        _businessUI?.FriendNotebook?.Close();
        _businessUI?.AchievementBoard?.Close();
        if (_shooting != null) _shooting.Launched -= OnLaunch;
        if (_audioSettings != null) Destroy(_audioSettings.gameObject);
    }

    private bool TryGoBackInCafe()
    {
        if (_mode == EMode.Title)
        {
            if (_titleSaveSlots?.IsOpen != true) return false;
            _titleSaveSlots.Cancel();
            return true;
        }

        if (_businessUI?.GuestDialogue?.IsOpen == true)
        {
            _businessUI.GuestDialogue.Cancel();
            return true;
        }
        if (_businessUI?.RecipeBook?.IsOpen == true)
        {
            CloseRecipeBook();
            return true;
        }
        if (_businessUI?.FriendNotebook?.IsOpen == true)
        {
            _businessUI.FriendNotebook.GoBack();
            return true;
        }
        if (_businessUI?.AchievementBoard?.IsOpen == true)
        {
            CloseAchievementBoard();
            return true;
        }
        if (IsBusinessMenuOpen)
        {
            CancelBusinessMenu();
            return true;
        }
        if (_businessUI?.Upgrades?.IsOpen == true)
        {
            CloseUpgradeMenu();
            return true;
        }
        if (_businessUI?.Furniture?.TryGoBack() == true) return true;
        if (_shooting?.TryCancelActiveInputOrCloseMachines() == true) return true;
        if (!IsInstallingMachines) return false;

        CloseMachineInstallation();
        return true;
    }

    private void Update()
    {
        if (_mode == EMode.Title)
        {
            if (_titleNearClip.y > 0f && !Mathf.Approximately(_titleProjectionAspect, _workCamera.aspect))
                ApplyTitleProjection();
            if (!CAudioSettingsUI.BlocksGameplayInput && _titleSaveSlots?.IsOpen == true
                && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                _titleSaveSlots.Cancel();
            return;
        }

        if (_mode == EMode.Work || _mode == EMode.InstallingMachines)
            FitWorkCamera();

        if (_mode == EMode.Hall) RefreshAfterHoursGuestSpots();
        CCafeGuestDialogueUI dialogue = _businessUI?.GuestDialogue;
        dialogue?.ShowPrompt(FindNearbyGuest() != null);
        if (_mode == EMode.EnteringHall || _mode == EMode.EnteringBusiness || _mode == EMode.EnteringWork) return;

        if (_useBusinessCycle && (_mode == EMode.Work || _mode == EMode.BusinessHall) && CGameManager.Instance != null
            && CGameManager.Instance.BusinessState == EBusinessState.Closed)
        {
            _afterHoursGuests.Clear();
            _customerOrders?.CollectAfterHoursGuests(_afterHoursGuests);
            ShowAfterHoursGuests(_afterHoursGuests, _customerOrders);
            _customerOrders?.CloseCustomerFloor();
            ReturnToHall();
            return;
        }

        if (CAudioSettingsUI.BlocksGameplayInput) return;

        if (_businessUI?.Furniture?.IsOpen == true)
        {
            _businessUI.Furniture.UpdateInput();
            if (_mode == EMode.Hall && _businessUI.Furniture.IsDirectPlacement)
            {
                if (UnityEngine.Device.Application.isMobilePlatform)
                {
                    MoveWithStick();
                }
                else if (Keyboard.current != null) MoveInHall(Keyboard.current);
                _businessUI.Furniture.UpdateDirectPlacement();
            }
            return;
        }

        if (_businessUI?.RecipeBook?.IsOpen == true)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseRecipeBook();
            return;
        }

        if (_businessUI?.FriendNotebook?.IsOpen == true)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) _businessUI.FriendNotebook.GoBack();
            return;
        }

        if (_businessUI?.AchievementBoard?.IsOpen == true)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseAchievementBoard();
            return;
        }

        bool mobile = UnityEngine.Device.Application.isMobilePlatform;
        Keyboard keys = mobile ? null : Keyboard.current;
        bool pressedF = keys != null && keys.fKey.wasPressedThisFrame;
        if (dialogue?.IsOpen == true)
        {
            if (keys?.escapeKey.wasPressedThisFrame == true) dialogue.Cancel();
            return;
        }
        if (pressedF && dialogue?.IsPromptVisible == true)
        {
            TryTalkToGuest();
            return;
        }
        if (pressedF && _businessUI?.Furniture?.TryInteractNearby() == true) return;

        if (IsInstallingMachines)
        {
            if (keys != null && keys.escapeKey.wasPressedThisFrame) CloseMachineInstallation();
            return;
        }

        if (_mode == EMode.BusinessHall)
        {
            if (pressedF && CanStartManufacturing) TryStartManufacturing();
            else if (mobile && _businessUI != null)
            {
                MoveWithStick();
            }
            else if (keys != null) MoveInHall(keys);
            return;
        }

        if (_mode == EMode.Hall)
        {
            if (_businessUI?.Upgrades?.IsOpen == true)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame)
                    CloseUpgradeMenu();
                return;
            }

            if (IsBusinessMenuOpen)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame)
                    CancelBusinessMenu();
                return;
            }

            if (_businessUI?.IsStoryUnlockPending == true) return;

            if (_useBusinessCycle && pressedF)
            {
                TryStartBusiness();
                return;
            }

            if (pressedF && _entryArea.bounds.Contains(transform.position + Vector3.up * 0.1f))
            {
                _controller.enabled = false;
                _station = GetStandPosition(_cup.position);
                transform.position = new Vector3(transform.position.x, _station.y, transform.position.z);
                _mode = EMode.Approach;

                return;
            }

            if (mobile && _businessUI != null)
            {
                MoveWithStick();
            }
            else if (keys != null)
            {
                MoveInHall(keys);
            }

            return;
        }

        if (!_useBusinessCycle && _mode == EMode.Work && pressedF && !_shooting.IsBusy)
        {
            ReturnToHall();
            return;
        }

        if (_useBusinessCycle && pressedF && CanWalkDuringBusiness)
        {
            TryWalkDuringBusiness();
            return;
        }

        MoveAtStation();
    }

    private void ShowTitle()
    {
        _mode = EMode.Title;
        HideTitleForeground();
        CSoundManager.Instance?.PlayBGM(EBackgroundSound.Title);
        if (_businessUI != null) _businessUI.gameObject.SetActive(false);

        // 작업대 앞 홀 바닥에 세우면 타이틀에서 홀로 갈 때 여울이가 내려가지 않음.
        _controller.enabled = false;
        Vector3 titlePosition = GetStandPosition(_cup.position);
        titlePosition.y = _floorY;
        Vector3 focus = titlePosition + new Vector3(0.45f, 0.28f, 0.25f);
        // 타이틀 구도는 두고, 수조 테두리에 입이 가리지 않게 여울이만 뒤로 뺍니다.
        Vector3 back = Vector3.ProjectOnPlane(-_standAnchor.forward, Vector3.up).normalized;
        transform.SetPositionAndRotation(titlePosition + back * _titleStandBack, _standAnchor.rotation);
        Transform cameraTransform = _workCamera.transform;
        _workCameraPose = new Pose(cameraTransform.position, cameraTransform.rotation);
        _workCameraSize = _workCamera.orthographicSize;
        cameraTransform.SetPositionAndRotation(focus + _titleCameraOffset,
            Quaternion.LookRotation(-_titleCameraOffset));
        _workCamera.orthographicSize = _titleCameraSize;
        if (_titleNearClip.y > 0f) ApplyTitleProjection();
        _hallCamera.gameObject.SetActive(false);
        _workCamera.gameObject.SetActive(true);

        _titleUI = Instantiate(_titleUiPrefab);
        var start = _titleUI.GetComponentInChildren<Button>();
        start.onClick.AddListener(StartFromTitle);
        if (CGameManager.Instance?.SupportsSaveSlots == true)
            _titleSaveSlots = new CTitleSaveSlots(start, DescribeSaveSlot, visible =>
                _audioSettings?.SetEntryVisible(!visible));
    }

    private void ApplyTitleProjection()
    {
        _workCamera.ResetProjectionMatrix();
        _titleProjectionAspect = _workCamera.aspect;
        // Keep the pool edge in shot while clipping the cabinet below it.
        Vector4 nearPlane = new Vector4(0f, _titleNearClip.x, -1f, -_titleNearClip.y);
        _workCamera.projectionMatrix = _workCamera.CalculateObliqueMatrix(nearPlane);
    }

    private void HideTitleForeground()
    {
        foreach (Renderer renderer in _titleForeground)
        {
            if (renderer == null || renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            _hiddenTitleForeground.Add(renderer);
        }
    }

    private void RestoreTitleForeground()
    {
        foreach (Renderer renderer in _hiddenTitleForeground)
        {
            if (renderer != null) renderer.forceRenderingOff = false;
        }
        _hiddenTitleForeground.Clear();
    }

    private string DescribeSaveSlot(int slot)
    {
        if (!CGameManager.Instance.TryReadSlot(slot, _shooting.MachineSlots, out CSaveData data))
            return CLocale.Get("ui.otter.unreadable", "읽기 불가");
        return data == null ? CLocale.Get("ui.otter.empty_slot", "빈 슬롯") : string.Format(CLocale.Get("ui.otter.continue_0_days_complete", "이어하기 · {0}일 완료"), data.completedDays);
    }

    private void StartFromTitle()
    {
        if (_mode != EMode.Title || CAudioSettingsUI.BlocksGameplayInput || _titleSaveSlots?.IsOpen == true) return;

        if (_titleSaveSlots != null)
        {
            CGameManager.SlotStartResult result = CGameManager.Instance.TryStartSlot(
                _titleSaveSlots.SelectedSlot, _shooting.MachineSlots, gameObject.scene.handle);
            if (result != CGameManager.SlotStartResult.Started)
            {
                _titleSaveSlots.Open(result switch
                {
                    CGameManager.SlotStartResult.ReadFailed =>
                        CLocale.Get("ui.otter.unable_to_read_save_data_check_the_file_and_game_version_or_choo", "저장 데이터를 읽을 수 없어요. 파일 상태와 게임 버전을 확인하거나 다른 슬롯을 선택해 주세요."),
                    CGameManager.SlotStartResult.InitialWriteFailed =>
                        CLocale.Get("ui.otter.unable_to_save_a_new_game_check_storage_and_write_permissions_th", "새 게임을 저장하지 못했어요. 저장 공간과 쓰기 권한을 확인한 뒤 다시 시작해 주세요."),
                    _ => CLocale.Get("ui.otter.unable_to_start_check_the_save_slot", "시작할 수 없어요. 슬롯 상태를 확인해 주세요."),
                });
                return;
            }
        }
        _titleSaveSlots = null;
        _mode = EMode.EnteringHall;
        CSoundManager.Instance?.PlayBGM(EBackgroundSound.CafeClosed);
        if (_audioSettings != null) _audioSettings.SetEntryVisible(false);
        _titleUI.gameObject.SetActive(false);
        Destroy(_titleUI.gameObject);
        StartCoroutine(EnterHallFromTitle());
    }

    private IEnumerator EnterHallFromTitle()
    {
        if (_titleProjectionAspect > 0f)
        {
            _workCamera.ResetProjectionMatrix();
            _titleProjectionAspect = 0f;
        }
        // 홀 카메라의 추적 컴포넌트만 먼저 켜서 도착할 구도를 받아옴
        _hallCamera.enabled = false;
        _hallCamera.gameObject.SetActive(true);
        yield return null;
        Pose hallPose = new Pose(_hallCamera.transform.position, _hallCamera.transform.rotation);
        Matrix4x4 hallProjection = _hallCamera.projectionMatrix;

        yield return BlendWorkCamera(hallPose, hallProjection, Mathf.Max(0.1f, _titleTransitionTime));
        ReturnToHall();
        RestoreTitleForeground();
        _hallCamera.enabled = true;
        _workCamera.transform.SetPositionAndRotation(_workCameraPose.position, _workCameraPose.rotation);
        _workCamera.orthographicSize = _workCameraSize;
        _workCamera.ResetProjectionMatrix();
        SetTransitionUI(true);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal bool CanStartDayTwelveForDebug =>
        !IsHallModalOpen && CanStartBusiness(CGameManager.Instance)
        && CGameManager.Instance.CanSkipTutorialForDebug;

    internal void StartDayTwelveForDebug()
    {
        if (!CanStartDayTwelveForDebug || !CGameManager.Instance.TrySkipTutorialForDebug()) return;

        // Remain in the hall so all unlocked machines and furniture can be prepared.
        ReturnToHall(false);
    }
#endif

    // 튜토리얼 영업 준비
    internal bool IsTutorialReady(CGameManager manager)
    {
        if (manager.IsUnlockNight(ECafeUnlock.Water)) return CanStartSecondDay;
        if (manager.IsUnlockNight(ECafeUnlock.Milk)) return CanStartThirdDay;
        if (manager.IsUnlockNight(ECafeUnlock.WhippedCream)) return CanStartFifthDay;
        return true;
    }

    public void TryStartBusiness()
    {
        CGameManager manager = CGameManager.Instance;
        if (IsHallModalOpen || !CanStartBusiness(manager)
            || !IsTutorialReady(manager)) return;

        SetMotion(EMotion.Idle);
        _businessUI?.OpenMenu();
        if (IsBusinessMenuOpen) _audioSettings?.SetEntryVisible(false);
    }

    public void ToggleMachineInstallation()
    {
        if (IsInstallingMachines)
        {
            CloseMachineInstallation();
            return;
        }

        CGameManager manager = CGameManager.Instance;
        if (!CanInstallMachines || IsHallModalOpen || !CanStartBusiness(manager)
            || (manager.NeedsOpeningWaterSetup && !_shooting.CanSetUpOpeningWater)) return;

        SetMotion(EMotion.Idle);
        SetAfterHoursGuestsVisible(false);
        FitWorkCamera();
        _mode = EMode.InstallingMachines;
        _controller.enabled = false;
        _hallCamera.gameObject.SetActive(false);
        _workCamera.gameObject.SetActive(true);
        _workUI.SetActive(true);
        if (_workCanvas != null) _workCanvas.enabled = true;
        _audioSettings?.SetEntryVisible(false);
        _shooting.BeginMachineInstallation();
    }

    private void CloseMachineInstallation()
    {
        _shooting.EndMachineInstallation();
        ReturnToHall(false);
        SetTransitionUI(true);
    }

    public void TryOpenRecipeBook()
    {
        if (!CanOpenRecipeBook || _businessUI == null) return;
        if (!IsWorking) SetMotion(EMotion.Idle);
        _businessUI.OpenRecipeBook(IsWorking);
        _audioSettings?.SetEntryVisible(false);
    }

    public void CloseRecipeBook()
    {
        if (_businessUI?.RecipeBook?.IsOpen != true) return;
        CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
        _businessUI.RecipeBook.Close();
        _audioSettings?.SetEntryVisible(true);
    }

    public void TryOpenFriendNotebook()
    {
        if (!CanOpenFriendNotebook || _businessUI == null) return;
        if (!IsWorking) SetMotion(EMotion.Idle);
        _businessUI.OpenFriendNotebook(IsWorking);
        _audioSettings?.SetEntryVisible(false);
    }

    public void CloseFriendNotebook()
    {
        if (_businessUI?.FriendNotebook?.IsOpen != true) return;
        CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
        _businessUI.FriendNotebook.Close();
        _audioSettings?.SetEntryVisible(true);
    }

    public void TryOpenAchievementBoard()
    {
        if (!CanOpenAchievementBoard || _businessUI == null) return;
        if (!IsWorking) SetMotion(EMotion.Idle);
        _businessUI.OpenAchievementBoard(IsWorking);
        _audioSettings?.SetEntryVisible(false);
    }

    public void CloseAchievementBoard()
    {
        if (_businessUI?.AchievementBoard?.IsOpen != true) return;
        CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
        _businessUI.AchievementBoard.Close();
        _audioSettings?.SetEntryVisible(true);
    }

    public void TryOpenUpgradeMenu()
    {
        CGameManager manager = CGameManager.Instance;
        if (IsHallModalOpen || !CanStartBusiness(manager) || !manager.AreUpgradesUnlocked || _businessUI == null) return;
        SetMotion(EMotion.Idle);
        _businessUI.OpenUpgrades();
        _audioSettings?.SetEntryVisible(false);
    }

    public void CloseUpgradeMenu()
    {
        if (_businessUI?.Upgrades?.IsOpen != true) return;
        CSoundManager.Instance?.PlaySE(EEffectSound.UIClick);
        _businessUI.Upgrades.Close();
        _audioSettings?.SetEntryVisible(true);
    }

    public void CancelBusinessMenu()
    {
        if (!IsBusinessMenuOpen || _businessUI.Menu.BackToBusinessMode()) return;
        _businessUI.Menu.FinishSelection(false);
        _audioSettings?.SetEntryVisible(true);
    }

    private bool CanStartBusiness(CGameManager manager) =>
        _useBusinessCycle && _mode == EMode.Hall && !CAudioSettingsUI.BlocksGameplayInput
        && manager != null && manager.BusinessState == EBusinessState.Closed;

    public void ConfirmStartBusiness()
    {
        CGameManager manager = CGameManager.Instance;
        if (!CanStartBusiness(manager) || _businessUI?.Menu?.IsOpen != true) return;

        if (!IsTutorialReady(manager)) return;

        string stageId = _businessUI.Menu.SelectedStageId;
        if (!manager.CanSelectTrickCafeStage(stageId))
        {
            _businessUI.Menu.ShowMessage(CLocale.Get("ui.business.trick_stage_unavailable",
                "선택한 묘기카페에 아직 도전할 수 없어요."));
            return;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (manager.NeedsDebugMenuSelection && !_businessUI.Menu.IsDebugSelectionOpen
            && !manager.TryGetStageMenuLimit(stageId, out _))
        {
            _businessUI.Menu.BeginDebugSelection(_workUI.GetComponentInChildren<CCustomerOrderManager>(true));
            return;
        }
#endif

        // Tutorials keep their required recipes. Normal business uses the unlocked menu;
        // only the debug run lets the player narrow that menu.
        HashSet<CDrinkSO> menu = _businessUI.Menu.CopyDebugSelection();
        if (menu != null && menu.Count == 0)
        {
            _businessUI.Menu.ShowMessage(CLocale.Get("ui.menu.choose_drinks_to_sell", "Choose drinks to sell."));
            return;
        }
        if (!manager.UsesStoryProgression || manager.CurrentDay >= CGameManager.OpeningTutorialLastDay)
        {
            var orders = _workUI.GetComponentInChildren<CCustomerOrderManager>(true);
            if (orders != null)
            {
                var unlockedMenu = orders.GetCraftableMenu(Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO"));
                if (menu == null) menu = unlockedMenu;
                else menu.IntersectWith(unlockedMenu);
                menu.RemoveWhere(drink => drink == null || drink.SellPrice <= 0);
            }

            menu = manager.RestrictTrickCafeMenu(stageId, menu);
            if (menu == null || menu.Count == 0)
            {
                _businessUI.Menu.ShowMessage(CLocale.Get("ui.business.no_craftable_drinks",
                    "현재 기계로 만들 수 있는 음료가 없어요."));
                return;
            }

            if (!orders.HasCraftableRegularOrder(menu))
            {
                _businessUI.Menu.ShowMessage(CLocale.Get("ui.business.no_craftable_regular_order",
                    "일반 손님이 주문할 수 있는 음료를 만들 수 있도록 기계를 설치해 주세요."));
                return;
            }
        }

        StartBusinessTransition(manager, menu, stageId);
    }

    private void StartBusinessTransition(CGameManager manager, HashSet<CDrinkSO> menu, string stageId = null)
    {
        if (manager == null || !manager.CanSelectTrickCafeStage(stageId)
            || !manager.TryPrepareBusiness(menu, CanStartSecondDay, CanStartThirdDay, out HashSet<CDrinkSO> nextMenu))
        {
            _businessUI?.Menu?.FinishSelection(false);
            SetTransitionUI(true);
            return;
        }

        _mode = EMode.EnteringBusiness;
        SetTransitionUI(false);
        StartCoroutine(StartNewDay(manager, nextMenu, stageId));
    }

    private IEnumerator StartNewDay(CGameManager manager, HashSet<CDrinkSO> menu, string stageId)
    {
        yield return FadeNight(0f, 1f, manager.CurrentDay + 1);
        if (_newDayCard != null) yield return _newDayCard.FadeTo(1f, 0.2f);
        yield return null;
        double revealAt = Time.realtimeSinceStartupAsDouble + 0.65d;
        Vector3 previousPosition = transform.position;
        Quaternion previousRotation = transform.rotation;
        SetAfterHoursGuestsVisible(false);
        _controller.enabled = false;
        Vector3 position = _morningEntrance != null ? _morningEntrance.position : _initialHallPose.position;
        position.y = _floorY;
        transform.SetPositionAndRotation(position,
            _morningEntrance != null ? _morningEntrance.rotation : _initialHallPose.rotation);
        _controller.enabled = true;
        _hallCamera.gameObject.SetActive(false);
        SetWorkView(false);
        SetMotion(EMotion.Idle);

        if (_nightFade != null) yield return WarmUpFever();
        while (Time.realtimeSinceStartupAsDouble < revealAt) yield return null;
        if (_newDayCard != null) yield return _newDayCard.FadeTo(0f, 0.25f);
        yield return FadeNight(1f, 0f);
        if (_nightFade != null) _nightFade.gameObject.SetActive(false);
        if (manager != null && manager.StartBusinessPreparation(menu, stageId))
        {
            ClearAfterHoursGuests();
            _afterHoursGuests.Clear();
            _workUI.GetComponentInChildren<CCustomerOrderManager>(true)?.BeginBusinessDay();
            _mode = EMode.BusinessHall;
            _customerOrders?.SpawnResidentGuests();
            _workUI.SetActive(true);
            _shooting.ResetOpeningLaunchPosition();
            var previousUnlock = CGameManager.UnlockFor(manager.CompletedStoryDays);
            if (previousUnlock == ECafeUnlock.Water) _shooting.SetTutorialLaunchPosition(_americanoLaunchPosition);
            else if (previousUnlock == ECafeUnlock.WhippedCream) _shooting.SetTutorialLaunchPosition(_conPannaLaunchPosition);
            CSoundManager.Instance?.PlayBGM(EBackgroundSound.CafeOpen);
            _businessUI?.Menu?.FinishSelection(true);
        }
        else
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(previousPosition, previousRotation);
            _controller.enabled = true;
            _businessUI?.Menu?.FinishSelection(false);
            ReturnToHall();
        }
        SetTransitionUI(true);
    }

    private IEnumerator WarmUpFever()
    {
        CFeverIntro intro = CGameManager.Instance.IsFeverUnlocked ? FindObjectOfType<CFeverIntro>() : null;
        intro?.PrepareForFever();
        double deadline = Time.realtimeSinceStartupAsDouble + 2d;

        CCremaWave wave = FindObjectOfType<CCremaWave>();
        if (wave != null && wave.NeedsWarmUp)
        {
            bool hallActive = _hallCamera.gameObject.activeSelf;
            bool workActive = _workCamera.gameObject.activeSelf;
            // Submit the real effect behind the opaque transition using the work camera.
            try
            {
                _hallCamera.gameObject.SetActive(false);
                _workCamera.gameObject.SetActive(true);
                yield return null;
                yield return wave.WarmUp();
            }
            finally
            {
                _workCamera.gameObject.SetActive(workActive);
                _hallCamera.gameObject.SetActive(hallActive);
            }
        }

        while (intro != null && intro.IsPreparing && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        if (intro != null && intro.IsPreparing) intro.CancelPreparation();
    }

    private IEnumerator FadeNight(float from, float to, int day = 0)
    {
        if (_nightFade == null)
        {
            GameObject prefab = Resources.Load<GameObject>("Prefabs/UI/NewDayTransition");
            if (prefab == null)
            {
                Debug.LogError("New day transition prefab is missing.", this);
                yield break;
            }
            GameObject overlay = Instantiate(prefab);
            overlay.name = "Night Fade";
            _nightFade = overlay.GetComponent<CanvasGroup>();
            _newDayCard = overlay.GetComponentInChildren<CNewDayCard>(true);
        }

        _nightFade.gameObject.SetActive(true);
        if (day > 0) _newDayCard?.Show(day);
        _nightFade.alpha = from;
        const float duration = 0.35f;
        for (float elapsed = 0f; elapsed < duration;)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            _nightFade.alpha = Mathf.Lerp(from, to, elapsed / duration);
        }
        _nightFade.alpha = to;
    }

    public void TryWalkDuringBusiness()
    {
        if (!CanWalkDuringBusiness) return;
        _mode = EMode.BusinessHall;
        Vector3 position = transform.position;
        position.y = _floorY;
        transform.position = position;
        _controller.enabled = true;
        // 주문 매니저를 비활성화하면 기존 주문이 취소된다. 제조 입력과 화면만 전환한다.
        _shooting.enabled = false;
        if (_workCanvas != null) _workCanvas.enabled = false;
        _workCamera.gameObject.SetActive(false);
        _hallCamera.gameObject.SetActive(true);
        SetMotion(EMotion.Idle);
    }

    public void TryStartManufacturing()
    {
        if (!CanStartManufacturing) return;
        _mode = EMode.EnteringWork;
        _controller.enabled = false;
        StartCoroutine(EnterWorkFromBusinessHall());
    }

    private void FitWorkCamera()
    {
        if (_workCameraSize <= 0f || _workReferenceAspect <= 0f)
            return;

        Rect safe = UnityEngine.Device.Screen.safeArea;
        float screenWidth = UnityEngine.Device.Screen.width;
        float inset = Mathf.Max(safe.xMin, screenWidth - safe.xMax);
        float width = screenWidth - 2f * inset;

        if (width <= 0f)
            return;

        float size = _workCameraSize * Mathf.Max(1f, _workReferenceAspect * UnityEngine.Device.Screen.height / width);

        if (!Mathf.Approximately(_workCamera.orthographicSize, size))
            _workCamera.orthographicSize = size;
    }

    private IEnumerator EnterWorkFromBusinessHall()
    {
        FitWorkCamera();
        Transform cameraTransform = _workCamera.transform;
        Pose workPose = new Pose(cameraTransform.position, cameraTransform.rotation);
        Matrix4x4 workProjection = _workCamera.projectionMatrix;
        cameraTransform.SetPositionAndRotation(_hallCamera.transform.position, _hallCamera.transform.rotation);
        _workCamera.projectionMatrix = _hallCamera.projectionMatrix;
        _hallCamera.gameObject.SetActive(false);
        _workCamera.gameObject.SetActive(true);

        yield return BlendWorkCamera(workPose, workProjection, BusinessTransitionTime);
        _workCamera.ResetProjectionMatrix();
        _station = GetStandPosition(_cup.position);
        transform.SetPositionAndRotation(_station, _standAnchor.rotation);
        _mode = EMode.Work;
        SetWorkView(true);
        SetMotion(EMotion.WorkIdle);
    }

    private IEnumerator BlendWorkCamera(Pose target, Matrix4x4 targetProjection, float duration)
    {
        Transform cameraTransform = _workCamera.transform;
        Vector3 startPosition = cameraTransform.position;
        Quaternion startRotation = cameraTransform.rotation;
        Matrix4x4 startProjection = _workCamera.projectionMatrix;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            float amount = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, target.position, amount),
                Quaternion.Slerp(startRotation, target.rotation, amount));

            // 원근 홀 카메라와 직교 작업 카메라도 시야를 같이 보간함
            Matrix4x4 projection = new Matrix4x4();
            for (int i = 0; i < 16; i++)
                projection[i] = Mathf.Lerp(startProjection[i], targetProjection[i], amount);
            _workCamera.projectionMatrix = projection;
        }
    }

    private void SetTransitionUI(bool visible)
    {
        if (_businessUI != null) _businessUI.gameObject.SetActive(visible);
        if (_audioSettings != null) _audioSettings.SetEntryVisible(visible);
    }

    private void ReturnToHall(bool changeMusic = true)
    {
        Vector3 position = transform.position;
        position.y = _floorY;
        transform.position = position;
        _controller.enabled = true;
        _mode = EMode.Hall;
        SetAfterHoursGuestsVisible(true);
        if (_useBusinessCycle && changeMusic) CSoundManager.Instance?.PlayBGM(EBackgroundSound.CafeClosed);
        SetWorkView(false);
        CGameManager manager = CGameManager.Instance;
        CanStartSecondDay = manager?.IsUnlockNight(ECafeUnlock.Water) == true && !manager.NeedsOpeningWaterSetup
            && _shooting.TryGetAmericanoLaunchPosition(out _americanoLaunchPosition);
        CanStartThirdDay = manager?.IsUnlockNight(ECafeUnlock.Milk) == true && !manager.NeedsOpeningMilkSetup
            && _shooting.CanMakeThirdDayTutorialDrinks();
        CanStartFifthDay = manager?.IsUnlockNight(ECafeUnlock.WhippedCream) == true
            && _shooting.TryGetEspressoLaunchPosition(out _conPannaLaunchPosition);
        SetMotion(EMotion.Idle);
    }

    private void MoveWithStick()
    {
        const float runThreshold = .85f;
        Vector2 move = _businessUI.MoveStick;
        MoveInHall(move, move.sqrMagnitude >= runThreshold * runThreshold);
    }

    private void MoveInHall(Keyboard keys)
    {
        float x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0)
            - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
        float z = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0)
            - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
        bool run = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
        MoveInHall(new Vector2(x, z), run);
    }

    private void MoveInHall(Vector2 move, bool run)
    {
        // 카메라가 비스듬해도 화면의 위와 오른쪽을 기준으로 이동
        Vector3 forward = Vector3.ProjectOnPlane(_hallCamera.transform.forward, Vector3.up).normalized;
        Vector3 right = _hallCamera.transform.right;
        Vector3 direction = Vector3.ClampMagnitude(right * move.x + forward * move.y, 1f);
        Vector3 before = transform.position;
        _controller.Move(direction * ((run ? _runSpeed : _walkSpeed) * Time.deltaTime));

        if (direction.sqrMagnitude > 0f) TurnTowards(Quaternion.LookRotation(direction));

        bool moving = Vector3.Distance(transform.position, before) > 0.01f * Time.deltaTime;
        EMotion movement = run ? EMotion.MoveRun : EMotion.MoveWalk;
        SetMotion(moving ? movement : EMotion.Idle);
    }

    private Vector3 GetStandPosition(Vector3 cupPosition)
    {
        Vector3 axis = _standAnchor.right;

        return _standAnchor.position + axis * (Vector3.Dot(cupPosition, axis) - _cupOrigin);
    }

    /// <summary>지금 컵 앞 작업 자리와 작업대를 보는 방향을 돌려준다.</summary>
    public Pose GetWorkPose()
    {
        return new Pose(GetStandPosition(_cup.position), _standAnchor.rotation);
    }

    /// <summary>그 자리에 온 컵을 받을 수 있게 작업 자리에 서 있는지 확인한다.</summary>
    public bool IsStandingFor(Vector3 cupPosition)
    {
        Vector3 offset = GetStandPosition(cupPosition) - transform.position;
        offset.y = 0f;

        return _mode == EMode.Work && offset.sqrMagnitude < 0.0001f;
    }

    private void MoveAtStation()
    {
        if (_mode == EMode.Approach)
        {
            Vector3 delta = Vector3.ProjectOnPlane(_station - transform.position, Vector3.up);

            if (delta.sqrMagnitude > 0.0025f) TurnTowards(Quaternion.LookRotation(delta));

            transform.position = Vector3.MoveTowards(transform.position, _station, _alignSpeed * Time.deltaTime);
            SetMotion(EMotion.MoveWalk);

            if (transform.position == _station) _mode = EMode.Turn;

            return;
        }

        if (_mode == EMode.Turn)
        {
            TurnTowards(_standAnchor.rotation);
            SetMotion(EMotion.WorkIdle);

            if (Quaternion.Angle(transform.rotation, _standAnchor.rotation) < 1f)
            {
                _mode = EMode.Work;
                SetWorkView(true);
            }

            return;
        }

        if (_catchCarrier != null && _catchCarrier.ControlsMovement) return;

        Vector3 catchPoint = default;
        float secondsLeft = 0f;
        bool catching = _catchCarrier != null && _shooting.TryGetCatchPoint(out catchPoint, out secondsLeft);

        if (_animator.GetInteger(_MOTION_HASH) == (int)EMotion.CupThrow)
        {
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            float endTime = catching ? _catchStartTime / Mathf.Max(state.length, 0.01f) : 1f;

            if (state.fullPathHash != _THROW_STATE_HASH || state.normalizedTime < endTime) return;
        }

        float speed = _railSpeed;

        if (catching)
        {
            // 컵이 레일에 닿기 조금 전에 도착할 만큼만 걸어 마중 나간다.
            _station = GetStandPosition(catchPoint);
            float distance = Vector3.Distance(transform.position, _station);
            float timeLeft = Mathf.Max(secondsLeft - _catchLeadTime, 0.05f);
            speed = Mathf.Clamp(distance / timeLeft, _catchSpeedRange.x, _catchSpeedRange.y);
        }
        else if (!_shooting.InFlight)
        {
            _station = GetStandPosition(_cup.position);
        }

        float side = Vector3.Dot(_station - transform.position, _standAnchor.right);
        transform.position = Vector3.MoveTowards(transform.position, _station, speed * Time.deltaTime);

        if (_shooting.IsAiming)
        {
            Vector3 aim = _shooting.AimDirection;
            float yaw = Vector3.SignedAngle(_standAnchor.forward, aim, Vector3.up);
            float aimTurn = Mathf.Clamp(yaw * _aimTurnScale, -_maxAimTurn, _maxAimTurn);
            TurnTowards(_standAnchor.rotation * Quaternion.Euler(0f, aimTurn, 0f));
            SetMotion(EMotion.CupAim);
            _animator.SetFloat(_CHARGE_HASH, Mathf.Clamp(_shooting.Charge, 0f, 0.999f));
        }

        else
        {
            TurnTowards(_standAnchor.rotation);
            EMotion step = side > 0f ? EMotion.WorkStepR : EMotion.WorkStepL;
            SetMotion(Mathf.Abs(side) < 0.008f ? EMotion.WorkIdle : step);
        }
    }

    private void TurnTowards(Quaternion rotation)
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, _turnSpeed * Time.deltaTime);
    }

    private void OnLaunch()
    {
        if (_catchCarrier != null && _catchCarrier.TryLaunch()) return;

        SetMotion(EMotion.CupThrow);
        float skip = _handContactTime * _throwSkipRatio * (1f - _shooting.Charge);
        _animator.CrossFadeInFixedTime(_THROW_STATE_HASH, _throwBlendTime, 0, skip);
        _shooting.DelayLaunch(_handContactTime - skip);
    }

    private void SetWorkView(bool working)
    {
        _shooting.enabled = working;
        if (_workCanvas != null) _workCanvas.enabled = working;
        _workUI.SetActive(working);
        _workCamera.gameObject.SetActive(working);
        _hallCamera.gameObject.SetActive(!working);
    }

    private void SetMotion(EMotion motion)
    {
        _animator.SetInteger(_MOTION_HASH, (int)motion);
    }
}
