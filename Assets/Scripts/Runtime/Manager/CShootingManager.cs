using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class CShootingManager : MonoBehaviour
{
    // 드래그 상태: 조준 또는 레일 위 출발 위치 조절
    private enum DragMode
    {
        None,
        Aim,
        PlaceOnRail,
    }

    // 경로 접촉 결과: 계속 이동, 레일 복귀, 반사 한도, 흡수
    private enum ContactResult
    {
        Continue,
        BlueRail,
        BounceLimit,
        Absorbed, // 흡수 벽에서 바로 침수
    }

    // 컵 반사 한도, 속도 감소율 및 침수 시간
    internal const int MaxWallContacts = 20;
    private const float ReflectionSpeedMultiplier = 0.99f;
    private const float SinkDuration = 0.32f;
    private const float SinkClearance = 0.03f;
    // 조준 원형 표시 및 최대 발사 속도 배율
    private const int CupRingSegments = 40;
    private const float CupRingPadding = 0.075f;
    private const float CupRingHeight = 0.08f;
    private const float MaxLaunchSpeedMultiplier = 2f;

    // 카메라, 컵 및 레일의 클릭 판정
    [SerializeField] private Camera _viewCamera;
    [SerializeField] private MeshCollider _cupCollider;
    [SerializeField] private BoxCollider _railCollider;
    [Tooltip("모바일에서 조준을 시작할 수 있도록 컵 둘레를 넓히는 픽셀값 (화면 짧은 변 1080 기준).")]
    [Min(0f)][SerializeField] private float _mobileAimPadding = 24f;
    [Header("물 경계")]
    [SerializeField] private BoxCollider _waterArea;

    // 컵 크기, 기본 발사 속도 및 드래그 거리
    [Min(0.01f)][SerializeField] private float _launchSpeed = 3f;
    [Min(0.01f)][SerializeField] private float _cupRadius = 0.12f;
    [Min(0.001f)][SerializeField] private float _minimumDragDistance = 0.12f;
    // 이 거리까지 당기면 최대 속도로 발사
    [Min(0.001f)][SerializeField] private float _fullPowerDragDistance = 1f;

    [Header("재료 수집")]
    [SerializeField] private CDrinkMaker _drinkMaker;
    [SerializeField] private CMachineSlot[] _machineSlots = System.Array.Empty<CMachineSlot>();
    [SerializeField] private bool _showCupContents;
    [SerializeField] private CMachinePlacementUI _machinePlacementUI;
    [Header("오프닝 설치 및 조준 안내")]
    [SerializeField] private CMachineSlot _openingCoffeeSlot;
    [SerializeField] private CMachineSlot _openingWaterUpperSlot;
    [SerializeField] private CMachineSlot _openingWaterLowerSlot;
    [SerializeField] private CMachineManageUI _machineManageUI;
    [SerializeField] private CFinishedDrinkTray _finishedDrinks;
    [Tooltip("레일로 돌아온 완성 컵을 수달이 받아 보관대 칸에 놓게 함. 비우면 컵이 칸으로 바로 날아감")]
    [SerializeField] private CCupCatchCarrier _catchCarrier;
    [SerializeField] private CWhippedCreamExperiment _whippedCreamExperiment;

    [Header("조준 미리보기")]
    [SerializeField] private bool _showPredictedDrink = true;
    [SerializeField, Range(0, MaxWallContacts)] private int _maxPreviewBounces = 10;

    // 컵 위에 표시하는 재료 및 예상 음료 UI
    private RectTransform _cupHud;
    private CBombFuseGauge _flightBombGauge;
    private TextMeshProUGUI _cupContentsLabel;
    private TextMeshProUGUI _predictedDrinkLabel;
    private Image _predictionIcon;
    private string _predictedDrinkText;
    private Sprite _predictedDrinkIcon;
    // 튜토리얼 및 조준 경로에서 사용할 재료 목록
    private readonly List<CIngredientSO> _tutorialIngredients = new List<CIngredientSO>(MaxWallContacts);
    private bool _managingMachines;
    private readonly List<CIngredientSO> _predictedIngredients = new List<CIngredientSO>(MaxWallContacts);
    private readonly StringBuilder _predictionText = new StringBuilder();
    // 모바일 터치 및 UI 클릭 판정에 재사용하는 데이터
    private readonly List<RaycastResult> _touchUiHits = new List<RaycastResult>();
    private PointerEventData _touchUiPointer;
    private EventSystem _touchEventSystem;
    private int? _activeTouchId;
    private bool _touchInputEnabled;
    // 컵의 위치와 수면·레일 판정 범위
    private Vector2 _previewDirection;
    private Transform _cup;
    private Rect _centerBounds;
    private Plane _waterPlane;
    private Plane _railPlacementPlane;
    private Vector3 _startPosition;
    // 조준 시작점, 발사 세기 및 실제 이동 속도
    private Vector2 _dragStart;
    private float _shotCharge;
    private float _activeLaunchSpeed;
    private float _launchDelay;
    // 침수 애니메이션 진행 상태
    private Vector3 _sinkStart;
    private float _sinkDepth;
    private float _sinkTimeRemaining = -1f;
    // 현재 드래그 상태와 경로·조준 표시용 라인
    private DragMode _dragMode;
    private LineRenderer _preview;
    private LineRenderer _dragFeedback;
    private LineRenderer _pullDistanceRing;
    private Material _previewMaterial;
    // _pathPoints의 같은 인덱스에 해당하는 기믹 처리 정보.
    private struct TrickStep
    {
        public CTrickCafeGimmick Target; // 이 지점에서 실제로 닿을 기믹
        public Vector3 Exit; // 포탈에 들어갔을 때 도착할 월드 좌표
        public bool IsJump => Target is CTrickCafeObstacle o && o.IsPortal;
        // 경계를 지나도 반사음, 재료 획득, 튕김 횟수는 생기지 않습니다.
        public bool Boundary;
        public float Ratio; // 영역 진입·이탈 시 적용할 속도 배율
        public bool Blocked => Target is CTrickCafeObstacle o && o.IsCurtain;
    }

    // 계산된 경로의 좌표, 접촉한 벽 및 기믹 정보
    private Vector3[] _pathPoints = new Vector3[MaxWallContacts + 1];
    private CPoolReflection.Wall[] _pathWalls = new CPoolReflection.Wall[MaxWallContacts + 1];
    private TrickStep[] _steps = new TrickStep[MaxWallContacts + 1];
    // 포탈 출구의 조준선과 기계 배치 검사에서 재사용하는 목록
    private readonly List<LineRenderer> _exitLines = new();
    private readonly List<Renderer> _machineRenderers = new();
    private int _shownBounces = -1;
    // 묘기카페 고무벽 가속 상한 및 폭탄·경로 캐시 상태
    private float _rubberSpeedLimit;
    private CTrickCafeField _flightBomb; // 발사 중인 컵에 부착된 폭탄
    private float _predictedLaunchSpeed; // 폭탄 만료 시각을 예상할 때 쓰는 발사 속도
    private CTrickCafeManager _previewTrickCafe;    // 현재 조준에서 사용 중인 묘기카페 매니저
    private int _previewGimmickRevision;            // 거울 내구도 또는 배치 변경을 감지하는 번호
    // 현재 경로의 길이, 종료 결과 및 실제 이동 진행 상태
    private int _pathPointCount;
    private ContactResult _pathResult;
    private int _nextPathPoint;
    private int _shotBounceCount;
    private double _distanceAlongSegment;

    // 초기화: 컵의 반지름과 수면 위치를 맞추고 조준선을 준비한다.
    private void Awake()
    {
        if (_viewCamera == null || _cupCollider == null || _cupCollider.sharedMesh == null || _waterArea == null)
        {
            Debug.LogError("카메라, 컵, 물 경계 연결이 안되어있음!", this);
            enabled = false;
            return;
        }

        // 물 경계에서 컵 반지름만큼 안쪽으로 줄인 범위
        if (!TryGetCupCenterBounds(out _centerBounds, out Vector3 waterCenter))
        {
            Debug.LogError("컵 반지름이 이상함 -> 물이 더 커야됨!", this);
            enabled = false;
            return;
        }



        _waterPlane = new Plane(Vector3.up, waterCenter);

        // 컵 형태 저장
        _cup = _cupCollider.transform;
        Bounds meshBounds = _cupCollider.sharedMesh.bounds;
        Vector3 parentScale = _cup.parent != null ? _cup.parent.lossyScale : Vector3.one;
        Vector3 scale = _cup.localScale;
        scale.x = 2f * _cupRadius / (meshBounds.size.x * Mathf.Abs(parentScale.x));
        scale.z = 2f * _cupRadius / (meshBounds.size.z * Mathf.Abs(parentScale.z));
        _cup.localScale = scale;

        // 컵을 수면 위치에 올리기
        Vector3 position = _cup.position;
        Vector2 startXZ = CPoolReflection.ClampPosition(_centerBounds, new Vector2(position.x, position.z));
        float bottom = _cup.TransformPoint(new Vector3(0f, meshBounds.min.y, 0f)).y;
        _startPosition = new Vector3(startXZ.x, position.y + (waterCenter.y - bottom), startXZ.y);
        SetupPreview();
        ResetCup(_startPosition);
    }

    // 컵이 물 밖으로 벗어나지 않도록 컵 중심의 이동 범위를 계산한다.
    public bool TryGetCupCenterBounds(out Rect bounds, out Vector3 waterCenter)
    {
        bounds = default;
        waterCenter = default;
        if (_waterArea == null || _cupRadius <= 0f)
        {
            return false;
        }

        waterCenter = _waterArea.transform.TransformPoint(_waterArea.center);
        Vector3 waterSize = Vector3.Scale(_waterArea.size, _waterArea.transform.lossyScale);
        float halfWidth = Mathf.Abs(waterSize.x) * 0.5f - _cupRadius;
        float halfLength = Mathf.Abs(waterSize.z) * 0.5f - _cupRadius;
        if (halfWidth <= 0f || halfLength <= 0f)
        {
            return false;
        }

        bounds = Rect.MinMaxRect(waterCenter.x - halfWidth, waterCenter.z - halfLength,
            waterCenter.x + halfWidth, waterCenter.z + halfLength);
        return true;
    }

    // 내구도와 무관한 배치 검사는 영업 준비 중에만 수행합니다.
    internal bool TryGetTrickArea(Rect bounds, out Rect area)
    {
        float margin = _cupRadius + 0.02f;
        area = Rect.MinMaxRect(bounds.xMin - margin, bounds.yMin - margin,
            bounds.xMax + margin, bounds.yMax + margin);
        if (_cup == null || _railCollider == null
            || !TryGetCupCenterBounds(out Rect pool, out _)) return false;
        if (!(area.xMin > pool.xMin && area.xMax < pool.xMax
            && area.yMin > pool.yMin && area.yMax < pool.yMax)) return false;

        // 레일 어느 위치에서 발사하더라도 처음부터 겹치지 않게 합니다.
        if (_startPosition.x >= area.xMin && _startPosition.x <= area.xMax) return false;
        if (area.Contains(new Vector2(_cup.position.x, _cup.position.z))) return false;
        if (OverlapsXZ(area, _railCollider.bounds)) return false;

        foreach (CMachineSlot slot in _machineSlots)
        {
            if (slot == null || !slot.HasMachine) continue;
            slot.InstalledMachine.GetComponentsInChildren(false, _machineRenderers);
            foreach (Renderer r in _machineRenderers)
                if (r != null && r.enabled && OverlapsXZ(area, r.bounds)) return false;
        }
        return true;
    }

    private static bool OverlapsXZ(Rect area, Bounds b) =>
        area.Overlaps(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));

    // 슬롯 ID 자체와 현재 재료를 주는 기계인지 여부를 구분합니다.
    private CMachineSlot FindTrickSlot(string id)
    {
        foreach (CMachineSlot slot in _machineSlots)
            if (slot != null && slot.SlotId == id) return slot;
        return null;
    }

    // 기믹 설치 시 슬롯 존재 여부 및 장막 설치 대상 확인
    internal bool HasTrickSlot(string id) => FindTrickSlot(id) != null;

    internal CMachineSlot GetCurtainTarget(string id)
    {
        CMachineSlot slot = FindTrickSlot(id);
        return slot != null && slot.HasMachine && slot.OutputIngredient != null
            && slot.OutputCondition != EMachineAvailable.WhippedCream ? slot : null;
    }

    // 기계 슬롯의 위치와 너비에 맞춰 장막을 배치한다.
    internal bool TryPlaceCurtain(CMachineSlot slot, CTrickCafeObstacle curtain)
    {
        if (!TryGetCupCenterBounds(out Rect pool, out Vector3 water)
            || !slot.TryGetCurtainPose(pool, water.y, out Vector3 center,
                out float yaw, out float width)) return false;
        Transform t = curtain.transform;
        t.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
        float currentWidth = t.TransformVector(Vector3.forward).magnitude * curtain.SizeXZ.y;
        if (currentWidth <= 0.00001f) return false;
        Vector3 scale = t.localScale;
        scale.z *= width / currentWidth;
        t.localScale = scale;
        return true;
    }

    // 컵을 준비하거나 기계를 배치할 수 있는 상태인지 확인한다.
    private bool IsSinking => _sinkTimeRemaining >= 0f;
    private bool CanPrepareCup => !IsSinking && (_finishedDrinks == null
        || (_finishedDrinks.HasFreeSlot && !_finishedDrinks.IsTransferring))
        && (_catchCarrier == null || !_catchCarrier.IsBusy);

    public bool CanPlaceMachine => _nextPathPoint == 0 && _dragMode == DragMode.None
        && (_finishedDrinks == null || !_finishedDrinks.IsDragging)
        && (_machineManageUI == null || !_machineManageUI.IsHolding)
        && (_whippedCreamExperiment == null || !_whippedCreamExperiment.IsDragging);

    public IReadOnlyList<CMachineSlot> MachineSlots => _machineSlots;
    public bool HasMachinePlacement => _machinePlacementUI != null;

    // 현재 주문에 필요한 기계의 회수 가능 여부 확인
    private CCustomerOrderManager _customerOrders;

    internal void BindOrderManager(CCustomerOrderManager manager) => _customerOrders = manager;

    internal bool WouldRecoveryBreakOrder(CMachineSlot slot)
        => _customerOrders != null && _customerOrders.WouldRecoveryBreakOrder(slot);

    // 설치된 기계에서 생산 가능한 재료 목록 수집
    public void CollectInstalledIngredientOptions(HashSet<CIngredientSO> ingredients)
        => CollectInstalledIngredientOptions(ingredients, null);

    internal void CollectInstalledIngredientOptions(HashSet<CIngredientSO> ingredients, CMachineSlot excludedSlot)
    {
        ingredients.Clear();
        foreach (CMachineSlot slot in _machineSlots)
        {
            if (slot == null || slot == excludedSlot || !slot.HasMachine || slot.MachineData == null
                || slot.MachineData.InstallationCondition == EMachineAvailable.WhippedCream) continue;

            CIngredientSO basic = slot.BasicOutputIngredient;
            if (basic != null)
            {
                ingredients.Add(basic);
                foreach (CIngredientSO alternate in slot.MachineData.AlternateOutputs)
                    if (alternate != null) ingredients.Add(alternate);
            }
            if (slot.CanUseEnhancedOutput) ingredients.Add(slot.MachineData.EnhancedOutput);
        }

        if (_whippedCreamExperiment != null && _whippedCreamExperiment.CanUseHandWhip)
            ingredients.Add(_whippedCreamExperiment.HandWhipIngredient);
    }
    // 오프닝 튜토리얼의 물·우유 기계 설치 위치
    public bool CanSetUpOpeningWater => _openingWaterUpperSlot != null && _openingWaterLowerSlot != null
        && _machinePlacementUI != null;
    public bool IsOpeningWaterSlot(CMachineSlot slot) => slot != null
        && (slot == _openingWaterUpperSlot || slot == _openingWaterLowerSlot);

    public CMachineSlot GetOpeningMilkSlot()
    {
        if (!CanSetUpOpeningWater) return null;
        if (IsInstalledWater(_openingWaterUpperSlot)) return _openingWaterLowerSlot;
        if (IsInstalledWater(_openingWaterLowerSlot)) return _openingWaterUpperSlot;

        // 물을 중앙에서 옮겼다면 가운데 선을 기준으로 반대쪽의 가장 가까운 발판을 사용합니다.
        float centerZ = (_openingWaterUpperSlot.transform.position.z + _openingWaterLowerSlot.transform.position.z) * 0.5f;
        CMachineSlot water = System.Array.Find(_machineSlots, IsInstalledWater);
        if (water == null) return null;
        Vector3 waterPosition = water.transform.position;
        float offset = waterPosition.z - centerZ;
        if (Mathf.Abs(offset) < 0.1f) return null;

        Vector3 mirror = waterPosition;
        mirror.z = centerZ - offset;
        CMachineSlot best = null;
        float minDistance = float.PositiveInfinity;
        foreach (CMachineSlot slot in _machineSlots)
        {
            if (slot == null || !slot.isActiveAndEnabled || (slot.transform.position.z - centerZ) * offset >= 0f) continue;
            float distance = (slot.transform.position - mirror).sqrMagnitude;
            if (distance >= minDistance) continue;
            best = slot;
            minDistance = distance;
        }
        return best;
    }

    private static bool IsInstalledWater(CMachineSlot slot)
        => slot != null && slot.HasMachine && slot.MachineData?.InstallationCondition == EMachineAvailable.Water;

    // 기계 설치 안내에 사용할 발판의 화면 좌표
    public bool TryGetOpeningMilkPoint(out Vector2 point)
    {
        point = default;
        CMachineSlot slot = GetOpeningMilkSlot();
        if (slot == null || _viewCamera == null || !_viewCamera.isActiveAndEnabled) return false;
        Renderer pad = slot.GetComponent<Renderer>();
        return pad != null && TryProjectTutorialPoint(pad.bounds.center, out point);
    }

    public bool TryGetOpeningWaterPoints(out Vector2 upper, out Vector2 lower)
    {
        upper = lower = default;
        if (!CanSetUpOpeningWater || _viewCamera == null || !_viewCamera.isActiveAndEnabled) return false;

        Renderer upperPad = _openingWaterUpperSlot.GetComponent<Renderer>();
        Renderer lowerPad = _openingWaterLowerSlot.GetComponent<Renderer>();
        return upperPad != null && lowerPad != null
            && TryProjectTutorialPoint(upperPad.bounds.center, out upper)
            && TryProjectTutorialPoint(lowerPad.bounds.center, out lower);
    }

    // 기계 설치 모드 진입 및 종료
    public void BeginMachineInstallation()
    {
        _managingMachines = true;
        _machinePlacementUI.BeginInstallation();
        _cup.gameObject.SetActive(false);
        enabled = true;
    }

    public void EndMachineInstallation()
    {
        _machinePlacementUI.EndInstallation();
        _machineManageUI?.Close();
        _managingMachines = false;
    }

    // 튜토리얼 안내에 사용할 컵·보관대의 화면 좌표
    public bool TryGetTutorialCupPoint(out Vector3 world, out Vector2 screen)
    {
        world = default;
        screen = default;
        if (!isActiveAndEnabled || _viewCamera == null || !_viewCamera.isActiveAndEnabled || _cup == null
            || !_cup.gameObject.activeInHierarchy || !CanPrepareCup || InFlight
            || (_finishedDrinks != null && _finishedDrinks.IsDragging)
            || _dragMode == DragMode.PlaceOnRail || (_machinePlacementUI != null && _machinePlacementUI.IsOpen)) return false;

        world = _cup.position;
        return TryProjectTutorialPoint(world, out screen);
    }

    public bool TryProjectTutorialPoint(Vector3 world, out Vector2 screen)
    {
        Vector3 point = _viewCamera.WorldToScreenPoint(world);
        screen = point;
        return point.z > 0f && _viewCamera.pixelRect.Contains(point);
    }

    public bool TryGetTutorialDrinkPoint(int id, out Vector2 point)
    {
        if (_finishedDrinks != null && isActiveAndEnabled)
            return _finishedDrinks.TryGetTutorialDrinkPoint(id, out point);

        point = default;
        return false;
    }

    // 설치된 기계 종류를 플래그로 모아 필수 기계가 모두 있는지 검사한다.
    public bool HasInstalledMachines(EMachineAvailable required)
    {
        EMachineAvailable installed = EMachineAvailable.None;
        foreach (CMachineSlot slot in _machineSlots)
        {
            if (slot != null && slot.HasMachine && slot.MachineData != null)
                installed |= slot.MachineData.InstallationCondition;
        }
        return (installed & required) == required;
    }

    // 수동 휘핑 및 오프닝 음료 발사 위치 안내
    public bool TryGetTutorialWhipPoint(out Vector2 point)
    {
        point = default;
        return _whippedCreamExperiment != null && _whippedCreamExperiment.TryGetSourcePoint(out point);
    }

    public bool TryGetAmericanoLaunchPosition(out Vector3 position)
        => TryGetTutorialLaunchPosition(CGameManager.OpeningAmericanoId, out position);

    public bool TryGetEspressoLaunchPosition(out Vector3 position)
        => TryGetTutorialLaunchPosition(CGameManager.OpeningEspressoId, out position);

    // 초반 1~3일차에는 지정된 컵 출발 위치를 고정한다.
    private Vector3? _openingLaunchPosition;
    private bool IsOpeningLaunchLocked
    {
        get
        {
            CGameManager manager = CGameManager.Instance;
            return manager != null && (manager.IsOpeningDay || manager.IsSecondDay || manager.IsThirdDay);
        }
    }

    public void ResetOpeningLaunchPosition()
    {
        _openingLaunchPosition = null;
        if (IsOpeningLaunchLocked) SetTutorialLaunchPosition(_startPosition);
    }

    // Pooltest4의 기본 컵 위치를 기준으로 튜토리얼 권장 발사 각도를 정한다.
    private int? GetOpeningTutorialAngle(int drinkId)
    {
        CGameManager manager = CGameManager.Instance;
        if (manager == null) return null;
        if (manager.IsOpeningDay && drinkId == CGameManager.OpeningEspressoId) return 3;

        bool upper = IsInstalledWater(_openingWaterUpperSlot);
        bool lower = IsInstalledWater(_openingWaterLowerSlot);
        if (upper == lower) return null;

        if (manager.IsThirdDay || manager.IsPreparingThirdDay)
        {
            if (drinkId == CGameManager.OpeningLatteId) return upper ? -45 : 47;
            if (drinkId == CGameManager.OpeningAmericanoId) return upper ? 47 : -45;
        }
        if ((manager.IsSecondDay || manager.IsPreparingSecondDay) && drinkId == CGameManager.OpeningAmericanoId)
            return upper ? 48 : -45;

        return null;
    }

    public bool CanMakeThirdDayTutorialDrinks() =>
        TryGetTutorialLaunchPosition(CGameManager.OpeningLatteId, out _)
        && TryGetAmericanoLaunchPosition(out _);

    // 기본 위치부터 레일을 따라 음료를 완성할 수 있는 발사 위치를 찾는다.
    private bool TryGetTutorialLaunchPosition(int drinkId, out Vector3 position)
    {
        position = _startPosition;
        int? preferred = GetOpeningTutorialAngle(drinkId);
        if (preferred.HasValue
            && FindTutorialRoute(position, drinkId, EMachineAvailable.None, null, out _, out _, preferred) > 0)
            return true;

        if (FindTutorialRoute(position, drinkId, EMachineAvailable.None, null, out _, out _) > 0) return true;

        // 기본 위치에서 경로가 없으면 레일의 다른 출발 위치도 확인.
        const int railSteps = 32;
        for (int i = 0; i <= railSteps; i++)
        {
            position.z = Mathf.Lerp(_centerBounds.yMin, _centerBounds.yMax, i / (float)railSteps);
            if (FindTutorialRoute(position, drinkId, EMachineAvailable.None, null, out _, out _) > 0) return true;
        }

        return false;
    }

    public void SetTutorialLaunchPosition(Vector3 position)
    {
        if (IsOpeningLaunchLocked) _openingLaunchPosition = position;
        ResetCup(position);
    }

    // 튜토리얼 시연 경로 탐색 및 필요 시 출발 위치 이동
    public bool TryGetTutorialDemonstration(Vector3 origin, int drinkId, bool allowRailMove,
        Vector3[] points, out int count)
    {
        EMachineAvailable ignoredMachine = drinkId == CGameManager.OpeningLatteId
            ? EMachineAvailable.Water : EMachineAvailable.Milk;
        int? preferred = GetOpeningTutorialAngle(drinkId);
        count = preferred.HasValue
            ? FindTutorialRoute(origin, drinkId, ignoredMachine, points, out _, out _, preferred) : 0;
        if (count > 0) return true;

        count = FindTutorialRoute(origin, drinkId, ignoredMachine, points, out _, out _);
        if (count > 0) return true;

        if (allowRailMove)
        {
            Vector3 candidate = origin;
            const int railSteps = 32;
            for (int i = 1; i < railSteps; i++)
            {
                candidate.z = Mathf.Lerp(_centerBounds.yMin, _centerBounds.yMax, i / (float)railSteps);
                count = FindTutorialRoute(candidate, drinkId, ignoredMachine, points, out _, out _);
                if (count == 0) continue;

                SetTutorialLaunchPosition(candidate);
                return true;
            }
        }

        count = FindTutorialRoute(origin, drinkId, EMachineAvailable.None, points, out _, out _);
        if (count > 0 || !allowRailMove || !TryGetTutorialLaunchPosition(drinkId, out Vector3 launch)) return count > 0;

        count = FindTutorialRoute(launch, drinkId, EMachineAvailable.None, points, out _, out _);
        if (count == 0) return false;
        SetTutorialLaunchPosition(launch);
        return true;
    }

    private readonly Vector3[] _tutorialPathScratch = new Vector3[MaxWallContacts + 1];

    // 안내는 실제 컵과 같은 반사, 재료 판정, 레일 복귀 조건을 확인.
    public bool TryGetTutorialRoute(Vector3 origin, bool americano, out Vector3 first, out Vector3 second)
    {
        int drinkId = americano ? CGameManager.OpeningAmericanoId : CGameManager.OpeningEspressoId;
        int? preferred = GetOpeningTutorialAngle(drinkId);
        if (preferred.HasValue
            && FindTutorialRoute(origin, drinkId, EMachineAvailable.None, null, out first, out second, preferred) > 0)
            return true;

        return FindTutorialRoute(origin, drinkId, EMachineAvailable.None, null, out first, out second) > 0;
    }

    // 튜토리얼에서 지정된 음료를 만들고 레일로 돌아오는 경로를 탐색한다.
    private int FindTutorialRoute(Vector3 origin, int drinkId, EMachineAvailable ignoredMachine,
        Vector3[] points, out Vector3 first, out Vector3 second, int? preferredAngle = null)
    {
        first = second = default;

        bool isAmericano = drinkId == CGameManager.OpeningAmericanoId;
        float bestScore = float.PositiveInfinity;
        int pointCount = 0;
        _tutorialPathScratch[0] = origin;
        int candidateCount = preferredAngle.HasValue ? 3 : 177;
        for (int i = 0; i < candidateCount; i++)
        {
            int angle = i - 88;
            if (preferredAngle.HasValue)
            {
                // 지정된 각도부터 검사하고, 1도씩 양옆의 후보를 확인한다.
                angle = preferredAngle.Value;
                if (i == 1) angle++;
                else if (i == 2) angle--;
            }
            var position = new Vector2(origin.x, origin.z);
            float radians = angle * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            _tutorialIngredients.Clear();
            Vector3 firstHit = default;
            Vector3 secondHit = default;
            int wallContacts = 0;
            float contactOffset = 0f;
            bool startsAtOpeningWater = false;
            bool bouncedAfterCompletion = ignoredMachine == EMachineAvailable.None;
            while (true)
            {
                double remaining = double.PositiveInfinity;
                CPoolReflection.Wall wall = CPoolReflection.AdvanceToContact(_centerBounds, ref position, direction, ref remaining);
                if (wall == CPoolReflection.Wall.None) break;

                ContactResult result = ResolveContact(wall, ref direction, ref wallContacts);
                if (result == ContactResult.BlueRail)
                {
                    if (!bouncedAfterCompletion || CDrinkSO.FindMatch(_tutorialIngredients)?.Id != drinkId) break;
                    // 반사 횟수가 적은 경로를 우선하고, 같으면 기계 접촉 위치의 오차가 작은 경로를 선택한다.
                    float score = wallContacts * 1000f + contactOffset;
                    if (points == null && isAmericano && !startsAtOpeningWater) score += 10000f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        first = firstHit;
                        second = wallContacts > 1 ? secondHit : firstHit;
                        pointCount = wallContacts + 2;
                        _tutorialPathScratch[pointCount - 1] = new Vector3(position.x, origin.y, position.y);
                        if (points != null) System.Array.Copy(_tutorialPathScratch, points, pointCount);
                        if (preferredAngle.HasValue) return pointCount;
                    }
                    break;
                }
                if (result != ContactResult.Continue) break;

                var hit = new Vector3(position.x, origin.y, position.y);
                if (wallContacts == 1)
                {
                    firstHit = hit;
                    startsAtOpeningWater = isAmericano && (HitsOpeningWater(_openingWaterUpperSlot, wall, hit)
                        || HitsOpeningWater(_openingWaterLowerSlot, wall, hit));
                }
                if (wallContacts == 2) secondHit = hit;
                _tutorialPathScratch[wallContacts] = hit;
                CIngredientSO ingredient = FindContactIngredient(wall, hit, out _, out float distance, out CMachineSlot slot);
                bool hitIgnoredMachineAfterCompletion = !bouncedAfterCompletion && ingredient != null
                    && slot.MachineData.InstallationCondition == ignoredMachine
                    && CDrinkSO.FindMatch(_tutorialIngredients)?.Id == drinkId;
                if (CDrinkSO.TryCollectIngredient(_tutorialIngredients, ingredient)) contactOffset += distance;
                else if (hitIgnoredMachineAfterCompletion)
                {
                    bouncedAfterCompletion = true;
                    contactOffset += distance;
                }
            }
        }

        return pointCount;
    }

    private static bool HitsOpeningWater(CMachineSlot slot, CPoolReflection.Wall wall, Vector3 point)
        => slot != null && slot.HasMachine && slot.MachineData.InstallationCondition == EMachineAvailable.Water
            && slot.TryGetContactDistance(wall, point, out _);

    // 컵 발사 이벤트 및 외부에서 확인하는 조작 상태
    public event System.Action Launched;
    public bool InFlight => _nextPathPoint > 0;
    public bool IsAiming => _dragMode == DragMode.Aim;
    public bool CanLeaveWorkStation => !IsBusy && !IsSinking
        && (_finishedDrinks == null || !_finishedDrinks.IsTransferring)
        && (_catchCarrier == null || !_catchCarrier.IsBusy);
    public bool IsBusy => !CanPlaceMachine || (_machinePlacementUI != null && _machinePlacementUI.IsOpen);
    public float Charge => _shotCharge;
    public Vector3 AimDirection => new Vector3(_previewDirection.x, 0f, _previewDirection.y);

    /// <summary>던지기 모션에서 손이 컵을 놓는 시점까지 이동을 늦춘다.</summary>
    public void DelayLaunch(float seconds)
    {
        _launchDelay = Mathf.Max(0f, seconds);
    }

    /// <summary>날아가는 컵이 레일로 돌아오는 길이면 레일 도착 지점과 남은 시간을 알려준다.</summary>
    public bool TryGetCatchPoint(out Vector3 point, out float secondsLeft)
    {
        point = default;
        secondsLeft = 0f;

        if (!InFlight || _pathResult != ContactResult.BlueRail) return false;

        float speed = _activeLaunchSpeed;
        if (speed <= 0f) return false;
        double remainingTime = _launchDelay - _distanceAlongSegment / speed;

        // 입구와 출구 사이 거리는 더하지 않습니다.
        for (int i = _nextPathPoint; i < _pathPointCount; i++)
        {
            remainingTime += (double)Vector3.Distance(SegmentStart(i), _pathPoints[i]) / speed;
            speed = SpeedAfterContact(i, speed);
        }

        point = _pathPoints[_pathPointCount - 1];
        secondsLeft = (float)remainingTime;

        return true;
    }

    // 프레임 갱신: 컵 이동·침수, 보관대, 조준 입력을 순서대로 처리한다.
    private void Update()
    {
        if ((CCafeRecipeBookUI.BlocksGameplayInput || CCafeFriendNotebookUI.BlocksGameplayInput || CCafeAchievementBoardUI.BlocksGameplayInput))
        {
            if (_finishedDrinks != null && _finishedDrinks.IsDragging) CancelPointerInput();
            return;
        }

        bool sinking = IsSinking;
        bool flight = InFlight;
        // 발사·침수·보관대 이동 중에는 새 조준 대신 보관대만 조작할 수 있다.
        bool trayInputOnly = sinking || flight || (_finishedDrinks != null && _finishedDrinks.IsTransferring);

        bool mobile = UnityEngine.Device.Application.isMobilePlatform;
        if (_touchInputEnabled != mobile)
        {
            CancelPointerInput();
            SetTouchInput(mobile);
        }

        bool settingsBlockInput = CAudioSettingsUI.BlocksGameplayInput;
        Keyboard keys = mobile || settingsBlockInput ? null : Keyboard.current;
        if (!sinking && !_managingMachines && keys != null && keys.rKey.wasPressedThisFrame)
        {
            ResetFromUI();
            return;
        }

        if (_managingMachines)
        {
            if (!settingsBlockInput) UpdateMachineManagement(mobile);
            return;
        }

        // 발사한 컵의 움직임을 먼저 처리하고, 선반에 안착한 잔은 계속 조작할 수 있다.
        if (sinking)
        {
            AdvanceSink(Time.deltaTime);
        }
        else
        {
            RefreshCupAvailability();
        }

        if (!sinking && flight)
        {
            float wait = Mathf.Min(_launchDelay, Time.deltaTime);
            _launchDelay -= wait;
            float moveTime = Time.deltaTime - wait;
            if (moveTime > 0f) MoveCup(moveTime);
        }

        if (settingsBlockInput)
        {
            if (_finishedDrinks != null && _finishedDrinks.IsDragging) CancelPointerInput();
            return;
        }

        // 휘핑, 기계 배치, 보관대 드래그가 진행 중이면 해당 조작을 우선한다.
        if (_whippedCreamExperiment != null && _whippedCreamExperiment.IsDragging)
        {
            if (keys != null && keys.escapeKey.wasPressedThisFrame) _whippedCreamExperiment.CancelDrag();
            return;
        }

        if (_machinePlacementUI != null)
        {
            if (keys != null && keys.escapeKey.wasPressedThisFrame) _machinePlacementUI.Close();
            if (_machinePlacementUI.IsDragging) return;
        }

        if (!TryReadPointer(mobile, out Vector2 pointer, out bool pressed, out bool held, out bool released))
        {
            if (_dragMode != DragMode.None || (_finishedDrinks != null && _finishedDrinks.IsDragging)
                || (_machineManageUI != null && _machineManageUI.IsHolding))
            {
                CancelPointerInput();
            }
            return;
        }

        if (pressed && (CAudioSettingsUI.IsOverEntry(pointer)
            || (_whippedCreamExperiment != null && _whippedCreamExperiment.IsOverSource(pointer)))) return;

        // 이미 시작한 기계 조작이나 보관대 드래그를 먼저 이어서 처리한다.
        if (!trayInputOnly && _machineManageUI != null && _machineManageUI.IsHolding)
        {
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                _machineManageUI.CancelHold();
            }
            else if (released || held)
            {
                _machineManageUI.UpdateHold(pointer, released);
            }
            else
            {
                _machineManageUI.CancelHold();
            }

            return;
        }

        if (_finishedDrinks != null && _finishedDrinks.IsDragging)
        {
            if ((!held && !released) || (keys != null && keys.escapeKey.wasPressedThisFrame))
                CancelPointerInput();
            else
                _finishedDrinks.UpdateDrag(pointer, released);

            if (!trayInputOnly) RefreshCupAvailability();
            return;
        }

        if (pressed && held && _finishedDrinks != null && _finishedDrinks.TryBeginDrag(pointer)) return;

        // 컵이 이번 프레임에 돌아와도 제조 중에 들어온 클릭으로 새 조준을 시작하지 않는다.
        if (trayInputOnly) return;

        // 드래그 상태가 없는데, 클릭한거도 아니면 빠져나가기
        if (!pressed && _dragMode == DragMode.None)
        {
            return;
        }

        Ray ray = _viewCamera.ScreenPointToRay(pointer);
        if (_dragMode != DragMode.None && released)
        {
            if (_dragMode == DragMode.Aim)
            {
                // 손 떼는 순간의 마우스 위치로 방향이랑 세기 한번 더 계산
                UpdateAim(ray);
                LaunchCup();
            }

            CancelDrag();
            return;
        }

        if (pressed)
        {
            if (_machinePlacementUI == null || !_machinePlacementUI.IsOverMenu(pointer))
            {
                BeginDrag(ray, pointer, held, mobile);
            }
            return;
        }

        // 컵이랑 레일 처리 끝났으니, 이미 드래그중인 경우를 처리
        // 안눌러져있으면 초기화
        if (!held)
        {
            CancelDrag();
        }
        // 레일 드래그상태면 컵 출발위치 이동
        else if (_dragMode == DragMode.PlaceOnRail)
        {
            if (_railPlacementPlane.Raycast(ray, out float distance))
            {
                MoveCupAlongRail(ray.GetPoint(distance).z);
            }
        }
        else if (_dragMode == DragMode.Aim)
        {
            UpdateAim(ray);
        }
    }

    // 기계 설치 모드에서 기계 선택 및 길게 누르기 처리
    private void UpdateMachineManagement(bool mobile)
    {
        if (_machineManageUI == null || InFlight || _machinePlacementUI.IsDragging) return;

        if (!TryReadPointer(mobile, out Vector2 pointer, out bool pressed, out bool held, out bool released))
        {
            _machineManageUI.CancelHold();
            return;
        }

        if (_machineManageUI.IsHolding)
        {
            if (held || released) _machineManageUI.UpdateHold(pointer, released);
            else _machineManageUI.CancelHold();
        }
        else if (pressed && !_machinePlacementUI.IsOverMenu(pointer)
            && (mobile || !IsOverPointerUI(pointer)))
        {
            Ray ray = _viewCamera.ScreenPointToRay(pointer);
            _machineManageUI.TryBeginHold(ray, _viewCamera.farClipPlane, _machineSlots, pointer, _viewCamera, this);
        }
    }

    // 리셋 버튼과 입력 취소 처리
    public void ResetFromUI()
    {
        if (!isActiveAndEnabled || _managingMachines || _cup == null || IsSinking
            || CAudioSettingsUI.BlocksGameplayInput || (CCafeRecipeBookUI.BlocksGameplayInput || CCafeFriendNotebookUI.BlocksGameplayInput || CCafeAchievementBoardUI.BlocksGameplayInput)) return;

        if (_machinePlacementUI != null) _machinePlacementUI.Close();
        CancelPointerInput();
        if (_drinkMaker != null) _drinkMaker.ClearIngredients();
        ResetCup(IsOpeningLaunchLocked ? _openingLaunchPosition ?? _startPosition : _startPosition);
        RefreshCupAvailability();
    }

    internal bool TryCancelActiveInputOrCloseMachines()
    {
        if (!isActiveAndEnabled) return false;
        if (_machineManageUI?.IsHolding == true)
        {
            _machineManageUI.CancelHold();
            return true;
        }
        if (_machinePlacementUI?.IsDragging == true)
        {
            _machinePlacementUI.CancelPlacement();
            return true;
        }
        if (_dragMode != DragMode.None || _finishedDrinks?.IsDragging == true || _whippedCreamExperiment?.IsDragging == true)
        {
            CancelPointerInput();
            return true;
        }
        if (_machinePlacementUI?.IsOpen != true) return false;

        _machinePlacementUI.Close();
        return true;
    }

    public void CancelGameplayInput()
    {
        CancelPointerInput();
        if (_machinePlacementUI != null) _machinePlacementUI.CancelPlacement();
    }

    // PC 마우스와 모바일 터치를 공통 포인터 입력으로 변환한다.
    private bool TryReadPointer(bool mobile, out Vector2 position, out bool pressed, out bool held, out bool released)
    {
        position = default;
        pressed = held = released = false;
        if (!mobile)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;

            position = mouse.position.ReadValue();
            pressed = mouse.leftButton.wasPressedThisFrame;
            held = mouse.leftButton.isPressed;
            released = mouse.leftButton.wasReleasedThisFrame;
            return true;
        }

        // 터치를 하나 잡아두고 같은 손가락이 움직이거나 떨어질 때만 처리
        foreach (Touch touch in Touch.activeTouches)
        {
            if (_activeTouchId.HasValue)
            {
                if (touch.touchId != _activeTouchId.Value) continue;
            }
            else
            {
                if (touch.phase != UnityEngine.InputSystem.TouchPhase.Began || !CSafeAreaMask.Contains(touch.screenPosition) || IsOverPointerUI(touch.screenPosition))
                    continue;

                _activeTouchId = touch.touchId;
                pressed = true;
            }

            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled || !CSafeAreaMask.Contains(touch.screenPosition))
            {
                _activeTouchId = null;
                return false;
            }

            position = touch.screenPosition;
            released = touch.phase == UnityEngine.InputSystem.TouchPhase.Ended;
            held = !released;
            if (released) _activeTouchId = null;
            return true;
        }

        _activeTouchId = null;
        return false;
    }

    // 게임 UI 위 입력인지 레이캐스트로 확인한다.
    private bool IsOverPointerUI(Vector2 position)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;

        if (_touchEventSystem != events)
        {
            _touchEventSystem = events;
            _touchUiPointer = new PointerEventData(events);
        }

        _touchUiPointer.position = position;
        events.RaycastAll(_touchUiPointer, _touchUiHits);
        for (int i = 0; i < _touchUiHits.Count; i++)
        {
            if (_touchUiHits[i].module is GraphicRaycaster) return true;
        }

        return false;
    }

    private void SetTouchInput(bool enabled)
    {
        if (_touchInputEnabled == enabled) return;

        _touchInputEnabled = enabled;
        if (enabled) EnhancedTouchSupport.Enable();
        else EnhancedTouchSupport.Disable();
    }

    // 조준 경로를 확정하고 발사 속도와 반사 횟수를 초기화한다.
    private void LaunchCup()
    {
        if (_dragMode != DragMode.Aim || _pathPointCount <= 1 || !CanPrepareCup)
        {
            return;
        }

        if (_drinkMaker != null) _drinkMaker.ClearIngredients();
        // 조준이 끝나도 날아가는 동안 쓸 속도는 따로 저장해둠
        _activeLaunchSpeed = _launchSpeed * GetSpeedMultiplier()
            * (CGameManager.Instance?.CupLaunchSpeedMultiplier ?? 1f);
        _rubberSpeedLimit = _activeLaunchSpeed * 2f; // 연속 가속 상한
        _nextPathPoint = 1;
        _shotBounceCount = 0;
        _launchDelay = 0f;
        CSoundManager.Instance?.PlaySE(EEffectSound.CupLaunch);
        Launched?.Invoke();
    }

    // 드래그를 시작한 대상에 따라 조준, 레일 이동, 기계 조작을 구분한다.
    private void BeginDrag(Ray ray, Vector2 pointer, bool held, bool mobile)
    {
        CancelDrag();
        Physics.SyncTransforms();
        float rayDistance = _viewCamera.farClipPlane;
        // 컵 자체는 그대로 두고, 모바일에서는 컵 근처 터치도 조준으로 받는다.
        if (CanPrepareCup && (_cupCollider.Raycast(ray, out _, rayDistance)
            || (mobile && IsInsideMobileAimArea(pointer))))
        {
            if (held && TryProjectOnWater(ray, out _dragStart))
            {
                SetDragMode(DragMode.Aim);
            }
        }
        // 처음 드래그한게 레일
        else if (!IsOpeningLaunchLocked && CanPrepareCup && _railCollider != null
            && _railCollider.Raycast(ray, out RaycastHit railHit, rayDistance))
        {
            MoveCupAlongRail(railHit.point.z);
            if (held)
            {
                _railPlacementPlane = new Plane(Vector3.up, railHit.point);
                SetDragMode(DragMode.PlaceOnRail);
            }
        }
        else if (_machineManageUI != null
            && !InFlight
            && _machineManageUI.TryBeginHold(ray, rayDistance, _machineSlots, pointer, _viewCamera, this))
        {
            return;
        }
    }

    // 컵의 화면상 경계에 기기 해상도에 맞는 터치 여유를 더한다.
    private bool IsInsideMobileAimArea(Vector2 pointer)
    {
        if (_mobileAimPadding <= 0f || !_cupCollider.enabled || !_cupCollider.gameObject.activeInHierarchy
            || !_viewCamera.pixelRect.Contains(pointer)) return false;

        Bounds bounds = _cupCollider.bounds;
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            Vector3 projected = _viewCamera.WorldToScreenPoint(corner);
            if (projected.z <= 0f) return false;
            min = Vector2.Min(min, projected);
            max = Vector2.Max(max, projected);
        }

        // 화면 짧은 변을 기준으로 터치 여유를 조정한다.
        Rect viewport = _viewCamera.pixelRect;
        float padding = _mobileAimPadding * Mathf.Min(viewport.width, viewport.height) / 1080f;
        Vector2 closest = new Vector2(Mathf.Clamp(pointer.x, min.x, max.x), Mathf.Clamp(pointer.y, min.y, max.y));
        return (pointer - closest).sqrMagnitude <= padding * padding;
    }

    // 화면 클릭 위치에서 가장 가까운 설치 가능한 빈 기계 슬롯 찾기
    public CMachineSlot FindPlacementSlot(Vector2 screenPosition, bool openingWaterOnly = false, CMachineSlot onlySlot = null)
    {
        if (!CanPlaceMachine || _viewCamera == null)
        {
            return null;
        }

        Ray ray = _viewCamera.ScreenPointToRay(screenPosition);
        return FindEmptyMachineSlot(ray, _viewCamera.farClipPlane, openingWaterOnly, onlySlot);
    }

    private CMachineSlot FindEmptyMachineSlot(Ray ray, float maxDistance, bool openingWaterOnly = false,
        CMachineSlot onlySlot = null)
    {
        CMachineSlot selectedSlot = null;
        float closestDistance = maxDistance;
        foreach (CMachineSlot slot in _machineSlots)
        {
            if (slot == null || slot.HasMachine || !slot.isActiveAndEnabled
                || (openingWaterOnly && !IsOpeningWaterSlot(slot)) || (onlySlot != null && slot != onlySlot))
            {
                continue;
            }

            // 발판 모델의 실제 위치를 기준으로 클릭했는지 검사합니다.
            Renderer pad = slot.GetComponent<Renderer>();
            if (pad != null && pad.bounds.IntersectRay(ray, out float distance) && distance < closestDistance)
            {
                selectedSlot = slot;
                closestDistance = distance;
            }
        }

        return selectedSlot;
    }

    // 컵의 출발 위치를 레일의 Z축 범위 안에서 조절한다.
    private void MoveCupAlongRail(float z)
    {
        if (IsOpeningLaunchLocked) return;
        float launchZ = Mathf.Clamp(z, _centerBounds.yMin, _centerBounds.yMax);
        _cup.position = new Vector3(_startPosition.x, _startPosition.y, launchZ);
    }

    // 앱 전환·일시정지·비활성화 시 진행 중인 입력과 컵 상태 정리
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            CancelPointerInput();
            if (_machinePlacementUI != null) _machinePlacementUI.CancelPlacement();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) OnApplicationFocus(false);
    }

    private void OnDisable()
    {
        if (_cupHud != null) _cupHud.gameObject.SetActive(false);
        SetTouchInput(false);
        CancelPointerInput();
        if (_cup != null && (_finishedDrinks != null || IsSinking))
        {
            if (_drinkMaker != null) _drinkMaker.ClearIngredients();
            ResetCup(IsOpeningLaunchLocked ? _openingLaunchPosition ?? _startPosition : _startPosition);
            _cup.gameObject.SetActive(true);
        }
    }

    private void CancelPointerInput()
    {
        _activeTouchId = null;
        CancelDrag();
        if (_finishedDrinks != null) _finishedDrinks.CancelDrag();
        if (_whippedCreamExperiment != null) _whippedCreamExperiment.CancelDrag();
        if (_machineManageUI != null) _machineManageUI.CancelHold();
    }

    // 생성한 조준 표시 오브젝트와 머티리얼 해제
    private void OnDestroy()
    {
        if (_dragFeedback != null)
        {
            Destroy(_dragFeedback.gameObject);
        }
        if (_previewMaterial != null)
        {
            Destroy(_previewMaterial);
        }
    }

    // 드래그 방향과 거리를 발사 방향·세기로 변환하고 예상 경로를 계산한다.
    private void UpdateAim(Ray ray)
    {
        bool projected = TryProjectOnWater(ray, out Vector2 dragEnd);
        // 시작 위치에서 지금 위치를 빼면 당긴 방향의 반대로 나감
        Vector2 shot = projected ? _dragStart - dragEnd : Vector2.zero;
        float dragDistance = shot.magnitude;
        float fullPowerDistance = Mathf.Max(_fullPowerDragDistance, _minimumDragDistance + 0.001f);
        // 발사 가능한 최소 거리부터 최대 세기까지를 0~1로 바꿈
        _shotCharge = Mathf.InverseLerp(_minimumDragDistance, fullPowerDistance, dragDistance);
        // 최대 세기 찍고 더 당겨도 바깥 원은 여기서 멈춤
        UpdatePullDistanceRing(Mathf.Min(dragDistance, fullPowerDistance));

        if (projected && dragDistance >= _minimumDragDistance)
        {
            BuildPreviewPath(shot.normalized);
            return;
        }

        _pathPointCount = 0;
        HidePreview();
    }

    private float GetSpeedMultiplier()
    {
        // 0이면 원래 속도, 1이면 원래 속도의 2배
        return Mathf.Lerp(1f, MaxLaunchSpeedMultiplier, _shotCharge);
    }

    private bool TryProjectOnWater(Ray ray, out Vector2 point)
    {
        point = default;
        if (!_waterPlane.Raycast(ray, out float distance))
        {
            return false;
        }

        Vector3 projected = ray.GetPoint(distance);
        point = new Vector2(projected.x, projected.z);
        return true;
    }

    // 일반 접촉은 그 자리에서, 포탈은 출구에서 다음 구간을 시작합니다.
    private Vector3 SegmentStart(int index) => _steps[index - 1].IsJump
        ? _steps[index - 1].Exit : _pathPoints[index - 1];

    // 계산 중인 발사와 실제 발사의 가속 상한을 구분합니다.
    private float SpeedAfterContact(int index, float speed)
        => SpeedAfterContact(index, speed, _rubberSpeedLimit);

    private float SpeedAfterContact(int index, float speed, float cap)
    {
        if (_steps[index].Boundary) return speed * _steps[index].Ratio;
        if (_steps[index].IsJump) return speed;
        if (_steps[index].Target is CTrickCafeObstacle o && o.Kind == CTrickCafeObstacle.Mode.Rubber)
            return Mathf.Min(speed * o.RubberSpeedMultiplier, cap);
        return speed * ReflectionSpeedMultiplier;
    }

    // 레시피 폭탄: 트레이로 넘긴 폭탄에는 영향을 주지 않습니다.
    private void StopFlightBomb()
    {
        if (_flightBomb != null) _flightBomb.FinishFuse();
        _flightBomb = null;
        _flightBombGauge?.Hide();
    }

    // 폭탄이 터지면 현재 발사를 종료하고 빈 컵으로 교체합니다.
    private bool TryExpireFlightBomb(double now)
    {
        if (_flightBomb == null || now < _flightBomb.Deadline) return false;
        _drinkMaker?.ClearIngredients();
        ResetCup(_pathPoints[0]);
        RefreshCupAvailability();
        CSoundManager.Instance?.PlaySE(EEffectSound.ShotFailed);
        return true;
    }

    // 미리 계산한 경로를 따라, 이번 프레임에 주어진 시간만큼 실제 컵을 이동시킨다.
    private void MoveCup(float frameMoveTime)
    {
        double remainingTime = frameMoveTime;
        while (_nextPathPoint < _pathPointCount)
        {
            Vector3 start = SegmentStart(_nextPathPoint);
            Vector3 end = _pathPoints[_nextPathPoint];
            double segmentLength = Vector3.Distance(start, end);
            double timeToContact = (segmentLength - _distanceAlongSegment) / _activeLaunchSpeed;
            // 이번 프레임에 다음 접촉점까지 도달하지 못하면 현재 구간에서만 이동한다.
            if (remainingTime < timeToContact)
            {
                _distanceAlongSegment += remainingTime * _activeLaunchSpeed;
                _cup.position = Vector3.Lerp(start, end, (float)(_distanceAlongSegment / segmentLength));
                // 프레임 끝 시각을 기준으로 폭탄 만료 여부를 검사한다.
                TryExpireFlightBomb(Time.timeAsDouble);
                return;
            }

            // 만료가 접촉보다 먼저라면 다음 기믹이나 재료에 영향을 주지 않습니다.
            remainingTime -= timeToContact;
            if (TryExpireFlightBomb(Time.timeAsDouble - remainingTime)) return;

            // 접촉점까지 도달했으면 남은 프레임 시간으로 다음 구간도 처리한다.
            _cup.position = end;
            int contactIndex = _nextPathPoint;
            bool isLastContact = contactIndex == _pathPointCount - 1;

            // 실제 컵이 도착한 경우만 내구도 감소
            TrickStep step = _steps[contactIndex];

            if (step.Target != null && _previewTrickCafe != null)
            {
                _previewTrickCafe.ApplyGimmickHit(step.Target);
            }

            if (step.Boundary)
            {
                if (step.Target is CTrickCafeField bomb && bomb.Kind == CTrickCafeField.Mode.Bomb)
                {
                    _flightBomb = bomb;
                    bomb.Arm(Time.timeAsDouble - remainingTime);
                }
                _activeLaunchSpeed = SpeedAfterContact(contactIndex, _activeLaunchSpeed);
                _distanceAlongSegment = 0d;
                _nextPathPoint++;
                continue;
            }

            // 포탈 순간이동 처리
            if (step.IsJump)
            {
                // 출구 위치로 즉시 이동
                _cup.position = step.Exit;

                // 다음 이동 구간 초기화
                _distanceAlongSegment = 0d;

                // 다음 경로 지점으로 진행
                _nextPathPoint++;

                // 기존 속도와 재료, 반사 횟수를 유지
                continue;
            }

            // 반사 제한 도달 또는 흡수 벽 접촉
            if (isLastContact
                && (_pathResult == ContactResult.BounceLimit
                    || _pathResult == ContactResult.Absorbed))
            {
                StartSink();
                return;
            }
            bool hitMachine = false;
            bool addedIngredient = false;

            // 조준에서 이미 판정한 차단 결과를 그대로 사용합니다.
            if (!isLastContact && !step.Blocked && _pathWalls[contactIndex] != CPoolReflection.Wall.None)
            {
                CIngredientSO ingredient = FindContactIngredient(_pathWalls[contactIndex], end, out hitMachine);

                if (_drinkMaker != null)
                {
                    int previousCount = _drinkMaker.Ingredients.Count;
                    _drinkMaker.AddIngredient(ingredient);
                    addedIngredient = _drinkMaker.Ingredients.Count > previousCount;
                }
            }

            // 반사 시 속도를 갱신하고 재료 획득·벽 반사 효과음을 재생한다.
            if (!isLastContact)
            {
                // 남은 시간에는 접촉 후의 속도를 씁니다.
                _activeLaunchSpeed = SpeedAfterContact(contactIndex, _activeLaunchSpeed);
                var sound = CSoundManager.Instance;
                int bounceIndex = _shotBounceCount++;
                if (sound != null)
                {
                    bool playedPiano = sound.TryPlayCupWallPiano(bounceIndex);
                    if (addedIngredient) sound.PlaySE(EEffectSound.IngredientAdded);
                    else if (hitMachine || !playedPiano) sound.PlaySE(EEffectSound.CupWallBounce);
                }
            }

            _distanceAlongSegment = 0d;
            _nextPathPoint++;
        }

        // 레일 도착 후 수달을 기다리는 동안에도 제한시간은 계속 흐릅니다.
        if (TryExpireFlightBomb(Time.timeAsDouble)) return;

        if (_finishedDrinks != null)
        {
            bool returnedToRail = _pathResult == ContactResult.BlueRail && _drinkMaker != null;

            // 수달이 아직 받을 자리에 못 왔으면 컵은 레일 앞에서 기다린다.
            if (returnedToRail && _catchCarrier != null && !_catchCarrier.CanCatchAt(_cup.position)) return;

            // 레일에 돌아온 완성 음료만 보관하고, 다음 빈 잔은 발사 자리에서 준비한다.
            CDrinkSO completedDrink = returnedToRail ? _drinkMaker.CurrentDrink : null;
            CDrinkSO pendingDrink = null;
            if (returnedToRail && completedDrink == null)
                pendingDrink = _whippedCreamExperiment?.FindPendingDrink(_drinkMaker.Ingredients);

            bool stored = false;
            if (returnedToRail)
            {
                CDrinkSO drinkToStore = completedDrink ?? pendingDrink;
                bool needsWhippedCream = pendingDrink != null;
                if (_catchCarrier != null)
                    stored = _catchCarrier.TryCatch(drinkToStore, _cup, _shotBounceCount, needsWhippedCream);
                else
                    stored = _finishedDrinks.TryStore(drinkToStore, _cup, _shotBounceCount, needsWhippedCream);
            }
            // 귀환은 서빙 전입니다. 트레이가 기존 만료 시각을 이어받습니다.
            // 수달이 받는 경우에도 TryStoreByHand가 같은 트레이의 칸을 먼저 지정합니다.
            if (stored && _flightBomb != null
                && _finishedDrinks.BindTrickBomb(_flightBomb))
            {
                _flightBomb = null; // 참조만 넘깁니다. 여기서 FinishFuse를 호출하면 안 됩니다.
            }
            if (!stored) CSoundManager.Instance?.PlaySE(EEffectSound.ShotFailed);

            if (_drinkMaker != null) _drinkMaker.ClearIngredients();
            ResetCup(_pathPoints[0]);
            RefreshCupAvailability();
        }
        else
        {
            ClearPath();
        }
    }

    // 반사 한도 또는 흡수로 실패한 컵을 물에 가라앉힌다.
    private void StartSink()
    {
        // 침수로 음료가 폐기되면 해당 컵의 타이머도 정리합니다.
        StopFlightBomb();
        _sinkStart = _cup.position;
        _sinkDepth = _cupCollider.bounds.size.y + SinkClearance;
        _sinkTimeRemaining = SinkDuration;

        if (_drinkMaker != null) _drinkMaker.ClearIngredients();
        CSoundManager.Instance?.PlaySE(EEffectSound.ShotFailed);
    }

    private void AdvanceSink(float deltaTime)
    {
        // 교체하기 전에 컵이 완전히 잠긴 위치를 한 프레임 보여준다.
        if (_sinkTimeRemaining == 0f)
        {
            ResetCup(_pathPoints[0]);
            RefreshCupAvailability();
            return;
        }

        _sinkTimeRemaining = Mathf.Max(0f, _sinkTimeRemaining - deltaTime);
        float progress = Mathf.SmoothStep(0f, 1f, 1f - _sinkTimeRemaining / SinkDuration);
        _cup.position = _sinkStart + Vector3.down * (progress * _sinkDepth);
    }

    // 보관대에 여유가 있고 다른 컵을 옮기는 중이 아닐 때 빈 컵 표시
    private void RefreshCupAvailability()
    {
        if (_finishedDrinks == null) return;

        bool showCup = CanPrepareCup;
        if (_cup.gameObject.activeSelf != showCup) _cup.gameObject.SetActive(showCup);
    }

    // 벽 접촉 위치와 가장 가까운 기계 슬롯을 기준으로 재료 획득 판정
    private CIngredientSO FindContactIngredient(CPoolReflection.Wall wall, Vector3 point, out bool hitMachine)
        => FindContactIngredient(wall, point, out hitMachine, out _, out _);

    private CIngredientSO FindContactIngredient(CPoolReflection.Wall wall, Vector3 point, out bool hitMachine,
        out float nearestDistance, out CMachineSlot nearestSlot)
    {
        nearestSlot = null;
        hitMachine = false;
        nearestDistance = float.PositiveInfinity;
        if ((wall & CPoolReflection.Wall.MinX) != 0)
        {
            return null;
        }

        foreach (CMachineSlot slot in _machineSlots)
        {
            if (slot != null && slot.TryGetContactDistance(wall, point, out float distance)
                && distance < nearestDistance)
            {
                nearestSlot = slot;
                nearestDistance = distance;
            }
        }

        hitMachine = nearestSlot != null && nearestSlot.HasMachine;
        if (!hitMachine || nearestSlot.OutputCondition == EMachineAvailable.WhippedCream) return null;

        return nearestSlot.OutputIngredient;
    }

    // 저장된 예상 경로를 따라 재료를 수집하고 완성 음료를 예측한다.
    private void UpdatePredictedDrink()
    {
        _predictedIngredients.Clear();

        // 폭탄이 없는 경우 침수는 재료 계산 없이 확정합니다.
        bool timed = _previewTrickCafe != null && _previewTrickCafe.HasBomb;
        bool sinks = _pathResult == ContactResult.BounceLimit || _pathResult == ContactResult.Absorbed;
        if (sinks && !timed)
        {
            SetFailedPrediction("trickcafe.path.sink", "예상: 침수");
            return;
        }

        // 레일 도착까지 예측합니다. 수달의 대기와 서빙 시간은 제외합니다.
        double elapsed = 0, expiry = double.PositiveInfinity;
        float speed = _predictedLaunchSpeed;

        for (int i = 1; i < _pathPointCount - 1; i++)
        {
            // 발사 속도·고무 상한·구간 배율을 실제와 공유합니다.
            if (timed && speed > 0)
            {
                elapsed += (double)Vector3.Distance(SegmentStart(i), _pathPoints[i]) / speed;
                if (_steps[i].Target is CTrickCafeField b && b.Kind == CTrickCafeField.Mode.Bomb)
                    expiry = elapsed + b.FuseSeconds;
                if (elapsed >= expiry)
                {
                    SetFailedPrediction("trickcafe.path.bomb", "예상: 폭발");
                    return;
                }
                speed = SpeedAfterContact(i, speed, _predictedLaunchSpeed * 2f);
            }
            // 장막, 거울, 벽 기믹, 포탈은 재료를 주지 않습니다.
            if (_steps[i].Blocked || _pathWalls[i] == CPoolReflection.Wall.None)
            {
                continue;
            }

            CIngredientSO ingredient = FindContactIngredient(_pathWalls[i], _pathPoints[i], out _);

            // 기존 음료 제조 규칙을 이용하여 예상 재료 목록에 재료를 추가합니다.
            CDrinkSO.TryCollectIngredient(_predictedIngredients, ingredient);
        }
        // 마지막 남은 직선에서 만료되는 경우입니다.
        if (timed && speed > 0 && !double.IsPositiveInfinity(expiry))
        {
            int last = _pathPointCount - 1;
            elapsed += (double)Vector3.Distance(SegmentStart(last), _pathPoints[last]) / speed;
            if (elapsed >= expiry)
            {
                SetFailedPrediction("trickcafe.path.bomb", "예상: 폭발");
                return;
            }
        }
        if (sinks)
        {
            SetFailedPrediction("trickcafe.path.sink", "예상: 침수");
            return;
        }
        CDrinkSO drink = CDrinkSO.FindMatch(_predictedIngredients);

        // 완성 음료가 존재하면 아이콘을 표시합니다.
        _predictedDrinkIcon = drink != null ? drink.Icon : null;

        if (drink != null)
        {
            string drinkName = drink.DisplayName;
            _predictedDrinkText = string.Format(CLocale.Get("ui.brew.prediction", "예상: {0}"), drinkName);
            return;
        }

        // 획득할 재료가 없다면 예상 문구를 숨긴다.
        if (_predictedIngredients.Count == 0)
        {
            _predictedDrinkText = null;
            return;
        }

        // 아직 완성되지 않은 예상 재료 표시
        _predictionText.Clear();

        _predictionText.Append(CLocale.Get("ui.brew.prediction_prefix", "예상: "));

        for (int i = 0; i < _predictedIngredients.Count; i++)
        {
            if (i > 0)
            {
                _predictionText.Append(" → ");
            }

            CIngredientSO ingredient = _predictedIngredients[i];

            _predictionText.Append(string.IsNullOrWhiteSpace(ingredient.Name) ? ingredient.name : ingredient.Name);
        }

        _predictedDrinkText = _predictionText.ToString();
    }

    private void SetFailedPrediction(string localeKey, string fallback)
    {
        _predictedIngredients.Clear();
        _predictedDrinkIcon = null;
        _predictedDrinkText = CLocale.Get(localeKey, fallback);
    }

    // 현재 재료와 예상 음료를 컵 위에 표시하고 화면 안전 영역 안에 배치한다.
    private void LateUpdate()
    {
        bool showContents = _showCupContents && !InFlight && !IsSinking && _dragMode != DragMode.Aim
            && _drinkMaker != null && _drinkMaker.Ingredients.Count > 0;
        bool showPrediction = _showPredictedDrink && _dragMode == DragMode.Aim && _pathPointCount > 1
            && !string.IsNullOrEmpty(_predictedDrinkText);
        bool showBomb = _flightBomb != null && Time.timeAsDouble < _flightBomb.Deadline;
        if ((!showContents && !showPrediction && !showBomb) || _viewCamera == null || _cup == null
            || !_cup.gameObject.activeInHierarchy || _drinkMaker == null)
        {
            if (_cupHud != null) _cupHud.gameObject.SetActive(false);
            return;
        }

        Vector3 point = _viewCamera.WorldToScreenPoint(_cup.position + Vector3.up * 0.35f);
        if (point.z <= 0f)
        {
            if (_cupHud != null) _cupHud.gameObject.SetActive(false);
            return;
        }

        if (_cupHud == null) CreateCupHud();
        _cupHud.gameObject.SetActive(true);
        _cupContentsLabel.transform.parent.gameObject.SetActive(showContents);
        _predictedDrinkLabel.transform.parent.gameObject.SetActive(showPrediction);
        if (showBomb)
        {
            if (_flightBombGauge == null) _flightBombGauge = new CBombFuseGauge(_cupHud);
            _flightBombGauge.Show(_flightBomb, _viewCamera, _cup.TransformPoint(_cupCollider.sharedMesh.bounds.center), Time.timeAsDouble);
        }
        else _flightBombGauge?.Hide();

        if (!showContents && !showPrediction) return;

        // 화면 비율과 안전 영역에 맞춰 글자 크기와 위치를 계산한다.
        Rect safe = Screen.safeArea;
        float scale = Mathf.Clamp(Mathf.Min(safe.width / 1280f, safe.height / 720f), 0.65f, 1.25f);
        float margin = 8f * scale;
        float gap = 4f * scale;
        float iconSize = 24f * scale;
        float padding = 7f * scale;
        float maxWidth = Mathf.Max(1f, Mathf.Min(300f * scale, safe.width - margin * 2f));
        Vector2 contentsSize = Vector2.zero;
        Vector2 predictionSize = Vector2.zero;
        if (showContents)
        {
            _cupContentsLabel.text = _drinkMaker.DebugText;
            _cupContentsLabel.fontSize = 16f * scale;
            contentsSize = FitCupLabel(_cupContentsLabel, maxWidth, padding, 0f);
        }
        if (showPrediction)
        {
            _predictedDrinkLabel.text = _predictedDrinkText;
            _predictedDrinkLabel.fontSize = 18f * scale;
            _predictionIcon.sprite = _predictedDrinkIcon;
            _predictionIcon.enabled = _predictedDrinkIcon != null;
            _predictionIcon.rectTransform.anchoredPosition = new Vector2(padding, 0f);
            _predictionIcon.rectTransform.sizeDelta = Vector2.one * iconSize;
            float iconInset = _predictionIcon.enabled ? iconSize + padding : 0f;
            predictionSize = FitCupLabel(_predictedDrinkLabel, maxWidth, padding, iconInset);
        }

        float labelGap = showContents && showPrediction ? gap : 0f;
        float totalHeight = contentsSize.y + labelGap + predictionSize.y;
        float minY = safe.yMin + margin;
        float y = Mathf.Clamp(point.y, minY, Mathf.Max(minY, safe.yMax - margin - totalHeight));
        if (showContents)
            PositionCupLabel(_cupContentsLabel, contentsSize.x, point.x, y + predictionSize.y + labelGap, safe, margin);
        if (showPrediction)
            PositionCupLabel(_predictedDrinkLabel, predictionSize.x, point.x, y, safe, margin);
    }

    private static void PositionCupLabel(TextMeshProUGUI label, float width, float centerX, float y, Rect safe, float margin)
    {
        float minX = safe.xMin + margin;
        float x = Mathf.Clamp(centerX - width * 0.5f, minX, Mathf.Max(minX, safe.xMax - margin - width));
        ((RectTransform)label.transform.parent).anchoredPosition = new Vector2(x, y);
    }

    private static Vector2 FitCupLabel(TextMeshProUGUI label, float maxWidth, float padding, float iconInset)
    {
        float naturalWidth = label.GetPreferredValues(label.text, 0f, 0f).x + iconInset + padding * 2f;
        float width = Mathf.Min(maxWidth, Mathf.Ceil(naturalWidth));
        float textWidth = Mathf.Max(1f, width - iconInset - padding * 2f);
        float height = Mathf.Ceil(Mathf.Max(label.GetPreferredValues(label.text, textWidth, 0f).y, iconInset) + padding * 2f);
        var size = new Vector2(width, height);
        ((RectTransform)label.transform.parent).sizeDelta = size;
        label.rectTransform.offsetMin = new Vector2(padding + iconInset, padding);
        label.rectTransform.offsetMax = new Vector2(-padding, -padding);
        return size;
    }

    // 컵 위 안내 HUD와 음료 아이콘을 최초 사용 시 생성한다.
    private void CreateCupHud()
    {
        var hudObject = new GameObject("Cup Feedback HUD", typeof(RectTransform), typeof(Canvas));
        _cupHud = (RectTransform)hudObject.transform;
        _cupHud.SetParent(transform, false);
        var canvas = hudObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        Sprite panelSprite = Resources.Load<Sprite>("Images/Settings/Panel");
        _cupContentsLabel = CreateCupLabel("Cup Contents", panelSprite);
        _predictedDrinkLabel = CreateCupLabel("Predicted Drink", panelSprite);

        _predictionIcon = new GameObject("Drink Icon", typeof(Image)).GetComponent<Image>();
        RectTransform icon = _predictionIcon.rectTransform;
        icon.SetParent(_predictedDrinkLabel.transform.parent, false);
        icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = Vector2.zero;
        _predictionIcon.preserveAspect = true;
        _predictionIcon.raycastTarget = false;
    }

    private TextMeshProUGUI CreateCupLabel(string name, Sprite panelSprite)
    {
        var background = new GameObject(name, typeof(Image)).GetComponent<Image>();
        RectTransform panel = background.rectTransform;
        panel.SetParent(_cupHud, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
        background.sprite = panelSprite;
        background.type = panelSprite != null && panelSprite.border != Vector4.zero
            ? Image.Type.Sliced : Image.Type.Simple;
        background.pixelsPerUnitMultiplier = 4.5f;
        background.color = panelSprite != null ? Color.white : new Color32(32, 24, 18, 214);
        background.raycastTarget = false;

        var label = new GameObject("Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(panel, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 24f;
        label.color = panelSprite != null ? new Color32(77, 46, 30, 255) : Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    // 풀 벽 충돌: 레일 복귀, 반사 한도 확인, 방향 반사
    private static ContactResult ResolveContact(CPoolReflection.Wall contact, ref Vector2 direction, ref int wallContacts)
    {
        // X가 가장 작은 벽(MinX)은 컵이 돌아오는 출발 레일이다.
        if ((contact & CPoolReflection.Wall.MinX) != 0) return ContactResult.BlueRail;
        wallContacts++;
        if (wallContacts >= MaxWallContacts) return ContactResult.BounceLimit;

        direction = CPoolReflection.Reflect(direction, contact);
        return ContactResult.Continue;
    }

    // 조준 경로와 드래그 피드백에 사용할 LineRenderer 생성
    private void SetupPreview()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("조준 경로를 그릴 대상이 없음 (셰이더 필요)", this);
            return;
        }

        _previewMaterial = new Material(shader) { renderQueue = 3100 };
        _preview = CreateLine(gameObject);
        _preview.widthMultiplier = 0.035f;
        _preview.startColor = _preview.endColor = new Color(1f, 0.89f, 0.46f);

        var feedbackObject = new GameObject("Drag Feedback");
        feedbackObject.transform.SetParent(transform, false);
        feedbackObject.layer = gameObject.layer;
        _dragFeedback = CreateLine(feedbackObject);

        var ringObject = new GameObject("Pull Distance Ring");
        ringObject.transform.SetParent(feedbackObject.transform, false);
        ringObject.layer = gameObject.layer;
        _pullDistanceRing = CreateLine(ringObject);
        _pullDistanceRing.loop = true;
    }

    private LineRenderer CreateLine(GameObject owner)
    {
        LineRenderer line = owner.AddComponent<LineRenderer>();
        line.sharedMaterial = _previewMaterial;
        line.useWorldSpace = true;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 0;
        return line;
    }

    // 드래그 상태에 맞춰 컵 주변 원 또는 레일 강조 표시
    private void SetDragMode(DragMode mode)
    {
        _dragMode = mode;
        if (_pullDistanceRing != null) _pullDistanceRing.positionCount = 0;
        if (_dragFeedback == null) return;

        switch (mode)
        {
            case DragMode.Aim:
                ShowCupRing();
                break;
            case DragMode.PlaceOnRail:
                ShowRailHighlight();
                break;
            default:
                _dragFeedback.positionCount = 0;
                break;
        }
    }

    // 라인렌더러를 재사용하여 조준 중인 컵의 둘레를 표시한다.
    private void ShowCupRing()
    {
        Vector3 center = _cup.position;
        center.y = _cupCollider.bounds.min.y + CupRingHeight;
        float radius = _cupRadius + CupRingPadding;
        _dragFeedback.loop = true;
        _dragFeedback.widthMultiplier = 0.045f;
        _dragFeedback.startColor = _dragFeedback.endColor = new Color(1f, 0.82f, 0.24f);
        WriteRing(_dragFeedback, center, radius);
    }

    private void UpdatePullDistanceRing(float dragDistance)
    {
        if (_pullDistanceRing == null)
        {
            return;
        }

        if (dragDistance < 0.025f)
        {
            _pullDistanceRing.positionCount = 0;
            return;
        }

        Vector3 center = _cup.position;
        center.y = _cupCollider.bounds.min.y + CupRingHeight;
        // 안쪽 원에 당긴 거리만큼 더하면 바깥 원이 됨
        float radius = _cupRadius + CupRingPadding + dragDistance;
        _pullDistanceRing.widthMultiplier = _shotCharge >= 1f ? 0.05f : 0.03f;
        _pullDistanceRing.startColor = _pullDistanceRing.endColor = Color.Lerp(
            new Color(0.3f, 0.9f, 1f), new Color(1f, 0.82f, 0.24f), _shotCharge);
        WriteRing(_pullDistanceRing, center, radius);
    }

    private static void WriteRing(LineRenderer line, Vector3 center, float radius)
    {
        line.positionCount = CupRingSegments;
        for (int i = 0; i < CupRingSegments; i++)
        {
            float angle = 2f * Mathf.PI * i / CupRingSegments;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            line.SetPosition(i, center + offset);
        }
    }

    private void ShowRailHighlight()
    {
        Bounds rail = _railCollider.bounds;
        float y = rail.max.y + 0.015f;
        _dragFeedback.loop = false;
        _dragFeedback.widthMultiplier = 0.075f;
        _dragFeedback.startColor = _dragFeedback.endColor = new Color(0.25f, 0.94f, 1f);
        _dragFeedback.positionCount = 2;
        _dragFeedback.SetPosition(0, new Vector3(rail.center.x, y, rail.min.z));
        _dragFeedback.SetPosition(1, new Vector3(rail.center.x, y, rail.max.z));
    }

    // 조준 중 경로 좌표, 벽, 기믹 정보를 같은 인덱스로 기록한다.
    // 발사 후 MoveCup은 그 경로를 그대로 사용한다.
    private void BuildPreviewPath(Vector2 direction)
    {
        CGameManager game = CGameManager.Instance;
        CTrickCafeManager trickCafe = game != null && game.ActiveTrickCafeStageId != null
            ? game.TrickCafe as CTrickCafeManager : null;
        if (trickCafe != null && !trickCafe.IsDayActive) trickCafe = null;
        int gimmickRevision = trickCafe != null ? trickCafe.GimmickRevision : 0;
        Vector3 cupPosition = _cup.position;
        // 폭탄 스테이지에만 속도를 캐시 조건으로 사용합니다.
        float predictedLaunchSpeed = trickCafe != null && trickCafe.HasBomb
            ? _launchSpeed * GetSpeedMultiplier() * (game?.CupLaunchSpeedMultiplier ?? 1f) : 0f;
        // 조준 방향·출발 위치·기믹 상태가 같으면 이전 경로를 재사용한다.
        if (_pathPointCount > 1 && _previewDirection.Equals(direction)
            && _pathPoints[0].Equals(cupPosition) && ReferenceEquals(_previewTrickCafe, trickCafe)
            && _previewGimmickRevision == gimmickRevision && _predictedLaunchSpeed == predictedLaunchSpeed)
        {
            DrawPreviewPath(false);
            return;
        }

        _previewDirection = direction;
        _previewTrickCafe = trickCafe;
        _previewGimmickRevision = gimmickRevision;

        // 반사 20회와 별개로 통과 지점 공간을 확보합니다.
        _predictedLaunchSpeed = predictedLaunchSpeed;
        CTrickCafeField currentField = null;
        CTrickCafeField lastExitedField = null;
        bool bombAlreadyHit = false;
        float fieldSpeedMultiplier = 1f;
        int normalReflectionCount = 0;
        int extraPathPoints = trickCafe != null ? trickCafe.BeginPreview(MaxWallContacts) : 0;
        int maxPathPoints = 1 + MaxWallContacts + extraPathPoints;

        if (_pathPoints.Length < maxPathPoints)
        {
            System.Array.Resize(ref _pathPoints, maxPathPoints);
            System.Array.Resize(ref _pathWalls, maxPathPoints);
            System.Array.Resize(ref _steps, maxPathPoints);
        }

        Vector2 position = new Vector2(cupPosition.x, cupPosition.z);
        int bounceCount = 0;
        CTrickCafeGimmick lastPortal = null;
        _pathPointCount = 1;
        _pathResult = ContactResult.Continue;
        _pathPoints[0] = cupPosition;
        _steps[0] = default;

        while (_pathPointCount < maxPathPoints)
        {
            CPoolReflection.Wall wall;
            TrickCafeContact contact = default;
            if (trickCafe == null)
            {
                // 일반 영업은 기존 풀 경계만 검사합니다.
                double distance = double.PositiveInfinity;
                wall = CPoolReflection.AdvanceToContact(_centerBounds, ref position, direction, ref distance);
                if (wall == CPoolReflection.Wall.None) break;
            }
            else
            {
                contact = trickCafe.FindFirstContact(_centerBounds, position, direction, _cupRadius, lastPortal);
                if (!contact.HasContact) break;
                // 진행 방향은 그대로 두고 이동 속도만 바꿉니다.
                if (trickCafe.HasAreas && trickCafe.TryBoundary(position, direction, _cupRadius, contact.Distance,
                    currentField, lastExitedField, bombAlreadyHit, out CTrickCafeField field, out float distance))
                {
                    bool isEntering = currentField == null;
                    position += direction * distance;
                    int boundaryIndex = _pathPointCount++;
                    _pathPoints[boundaryIndex] = new Vector3(position.x, cupPosition.y, position.y);
                    _pathWalls[boundaryIndex] = CPoolReflection.Wall.None;
                    float speedRatio;
                    if (isEntering)
                    {
                        // 빙판에서는 이전 일반 반사의 속도 손실을 0.5% 기준으로 보정한다.
                        // 첫 직선에서도 효과를 느끼도록 10% 활주 보너스를 둡니다.
                        if (field.Kind == CTrickCafeField.Mode.Statue)
                            fieldSpeedMultiplier = field.Slow;
                        else if (field.Kind == CTrickCafeField.Mode.Ice)
                            fieldSpeedMultiplier = field.Glide
                                * Mathf.Pow(field.IceReflectionRetention / ReflectionSpeedMultiplier, normalReflectionCount);
                        else
                            fieldSpeedMultiplier = 1f;
                        speedRatio = fieldSpeedMultiplier;
                        trickCafe.ConsumePreviewHit(field);
                        if (field.Kind == CTrickCafeField.Mode.Bomb) bombAlreadyHit = true;
                        currentField = field;
                        lastExitedField = null;
                    }
                    else
                    {
                        speedRatio = 1f / fieldSpeedMultiplier;
                        currentField = null;
                        lastExitedField = field;
                    }
                    _steps[boundaryIndex] = new TrickStep { Target = isEntering ? field : null, Boundary = true, Ratio = speedRatio };
                    continue;
                }
                position = contact.Position;
                wall = contact.Wall;
            }

            // 접촉 좌표와 벽, 기믹을 동일한 경로 인덱스에 저장한다.
            int pathIndex = _pathPointCount++;
            Vector3 point = new Vector3(position.x, cupPosition.y, position.y);
            _pathPoints[pathIndex] = point;
            _pathWalls[pathIndex] = wall;
            CTrickCafeGimmick gimmick = contact.Gimmick;

            if (wall != CPoolReflection.Wall.None && trickCafe != null && trickCafe.HasCurtains
                && (wall & CPoolReflection.Wall.MinX) == 0)
            {
                // 가장 가까운 실제 기계 슬롯에 연결된 장막만 검사합니다.
                FindContactIngredient(wall, point, out _, out _, out CMachineSlot slot);
                gimmick = trickCafe.PreviewCurtain(slot);
            }
            // 앞·옆면은 반사만 합니다. 감속 발동은 앞의 경계에서 처리했습니다.
            lastExitedField = null;
            if (gimmick is CTrickCafeField statue && statue.Kind == CTrickCafeField.Mode.Statue
                && (!statue.IsRear(contact.Normal) || currentField == statue)) gimmick = null;
            _steps[pathIndex] = new TrickStep { Target = gimmick };
            if (gimmick != null) trickCafe.ConsumePreviewHit(gimmick);

            CTrickCafeObstacle obstacle = gimmick as CTrickCafeObstacle;
            if (obstacle != null && obstacle.IsPortal)
            {
                // 포탈에는 영역 진입·이탈 노드가 포함되지 않습니다.
                if (_pathPointCount >= maxPathPoints) break;
                // 입구 중심에 대한 컵의 상대 위치를 출구에서도 유지합니다.
                position += contact.PortalOffset;
                _steps[pathIndex].Exit = new Vector3(position.x, cupPosition.y, position.y);
                lastPortal = obstacle;
                continue;
            }

            // 빙판에서 보정할 일반 감속 횟수만 셉니다.
            if (trickCafe != null && trickCafe.HasAreas
                && (obstacle == null || obstacle.Kind != CTrickCafeObstacle.Mode.Rubber))
                normalReflectionCount++;

            lastPortal = null; // 실제로 방향이 바뀌면 다시 진입할 수 있습니다.
            
            if (wall != CPoolReflection.Wall.None)
            {
                // 장막은 재료만 차단하며 풀 벽의 반사는 한 번만 계산합니다.
                _pathResult = ResolveContact(wall, ref direction, ref bounceCount);
            }
            else if (obstacle != null && obstacle.Kind == CTrickCafeObstacle.Mode.Absorb)
            {
                _pathResult = ContactResult.Absorbed;
            }
            else if (++bounceCount >= MaxWallContacts)
            {
                _pathResult = ContactResult.BounceLimit;
            }
            else
            {
                // 기존 거울은 되돌아가고, 단단한 벽과 고무 벽은 법선에 맞춰 튕깁니다.
                direction = gimmick is CTrickCafeMirror
                    ? TrickCafePathSolver.ReflectMirror(direction)
                    : Vector2.Reflect(direction, contact.Normal).normalized;
            }
            if (_pathResult != ContactResult.Continue) break;
        }

        // 끝점을 못 찾은 불완전한 경로는 발사하지 않습니다.
        if (_pathResult == ContactResult.Continue) _pathPointCount = 0;
        if (_pathPointCount > 1) UpdatePredictedDrink();
        DrawPreviewPath(true);
    }

    // 출구에서 다시 시작하는 선은 한 번 만들고 재사용합니다.
    private LineRenderer GetExitLine(int index)
    {
        if (index == _exitLines.Count)
        {
            var owner = new GameObject("Portal Preview");
            owner.transform.SetParent(transform, false);
            owner.layer = gameObject.layer;
            LineRenderer line = CreateLine(owner);
            line.widthMultiplier = _preview.widthMultiplier;
            line.startColor = _preview.startColor;
            line.endColor = _preview.endColor;
            _exitLines.Add(line);
        }
        return _exitLines[index];
    }

    // 업그레이드된 안내선 수만큼 경로를 표시하고 포탈에서는 선을 끊는다.
    private void DrawPreviewPath(bool pathChanged)
    {
        if (_preview == null) return;
        int limit = Mathf.Clamp(CGameManager.Instance?.PreviewBounces ?? _maxPreviewBounces,
            0, MaxWallContacts);
        if (!pathChanged && _shownBounces == limit) return;
        _shownBounces = limit;
        int used = 0;
        int bounces = 0;
        int first = 1;
        _preview.positionCount = 0;
        while (first < _pathPointCount && bounces < limit)
        {
            // 물리적으로 연속인 구간만 같은 LineRenderer에 넣습니다.
            int last = first;
            while (last < _pathPointCount)
            {
                // 포탈은 선을 끊고 영역은 선을 이어 그립니다.
                if (_steps[last].IsJump || (!_steps[last].Boundary && ++bounces >= limit) || last == _pathPointCount - 1) break;
                last++;
            }
            LineRenderer line = first == 1 ? _preview : GetExitLine(used++);
            line.positionCount = last - first + 2;
            line.SetPosition(0, SegmentStart(first));
            for (int i = first; i <= last; i++) line.SetPosition(i - first + 1, _pathPoints[i]);
            first = last + 1;
        }
        for (int i = used; i < _exitLines.Count; i++) _exitLines[i].positionCount = 0;
    }

    // 조준 표시 숨기기 및 입력·경로 초기화
    private void HidePreview()
    {
        _shownBounces = -1;
        if (_preview != null) _preview.positionCount = 0;
        foreach (LineRenderer line in _exitLines)
            if (line != null) line.positionCount = 0;
    }

    private void CancelDrag()
    {
        SetDragMode(DragMode.None);
        // 조준할 때 쓰던 세기만 초기화. 발사 속도는 이미 따로 저장해둠
        _shotCharge = 0f;
        if (_nextPathPoint == 0) _pathPointCount = 0;
        HidePreview();
    }

    private void ClearPath()
    {
        StopFlightBomb();
        _pathPointCount = 0;
        _nextPathPoint = 0;
        _distanceAlongSegment = 0d;
    }

    /// <summary>
    /// 묘기카페 영업 종료 또는 등록 해제 시
    /// 컵 경로와 기믹 관련 임시 상태를 초기화합니다.
    /// </summary>
    internal void ResetTrickCafePath()
    {
        // 영업이 끝나면 발사 중인 컵과 트레이 양쪽을 정리합니다.
        StopFlightBomb();
        if (_finishedDrinks != null) _finishedDrinks.ClearTrickBomb();
        _predictedLaunchSpeed = 0f;

        // 다음 영업에 기믹 참조나 속도 상한이 남지 않게 합니다.
        System.Array.Clear(_steps, 0, _steps.Length);
        _machineRenderers.Clear();
        _rubberSpeedLimit = 0f;
        HidePreview();

        // 기존 조준에서 사용했던 묘기카페 정보 초기화
        _previewTrickCafe = null;

        // 이전 영업의 예상 음료 정보 초기화
        _predictedIngredients.Clear();
        _predictedDrinkIcon = null;
        _predictedDrinkText = null;
        _pathResult = ContactResult.Continue;

        _previewGimmickRevision = 0;

        _activeLaunchSpeed = 0f;

        _shotBounceCount = 0;

        _launchDelay = 0f;

        // 현재 컵에 담긴 재료를 제거합니다.
        if (_drinkMaker != null)
            _drinkMaker.ClearIngredients();

        // 컵이 존재하지 않을 때 안전하게 경로만 정리
        if (_cup == null)
        {
            ClearPath();
            return;
        }

        ResetCup(_startPosition);

        // ShootingManager가 활성 상태일 때
        // 다음 컵을 사용할 수 있는 상태로 갱신
        if (isActiveAndEnabled)
            RefreshCupAvailability();
    }

    // 다음 발사를 위해 컵의 위치, 속도, 반사 및 침수 상태 초기화
    private void ResetCup(Vector3 position)
    {
        // 새 컵은 매번 새 발사 속도와 반사 횟수로 시작합니다.
        _activeLaunchSpeed = 0f;
        _rubberSpeedLimit = 0f;
        _shotBounceCount = 0;
        _sinkTimeRemaining = -1f;
        ClearPath();
        CancelDrag();
        _cup.position = position;
    }
}
