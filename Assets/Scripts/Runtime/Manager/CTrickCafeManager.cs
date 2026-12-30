using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 묘기카페 스테이지, 기믹 생성 및 제거,
/// 클리어, 해금 상태를 관리합니다.
/// </summary>
public sealed class CTrickCafeManager : MonoBehaviour, ITrickCafeIntegration
{
    [Header("스테이지 SO 목록")]

    [SerializeField]
    private List<CTrickCafeStageSO> _stages = new();

    [Header("씬 참조")]

    // WaterArea 중심에 설치할 TrickCafeRoot입니다.
    [SerializeField]
    private Transform _poolRoot;

    // 기존 ShootingManager입니다.
    [SerializeField]
    private CShootingManager _shootingManager;

    // 스테이지 ID로 SO를 찾기 위한 Dictionary입니다.
    private readonly Dictionary<string, CTrickCafeStageSO>
        _stageMap = new(StringComparer.Ordinal);

    // 이번 영업에서 생성한 기믹만 보관합니다.
    private readonly List<CTrickCafeGimmick>
        _activeGimmicks = new();

    // [24일 수정] 공통 충돌 기믹 목록
    private readonly List<CTrickCafeGimmick>
        _blocks = new();

    // [24일 추가] 기계별 장막 관리
    private readonly Dictionary<CMachineSlot, CTrickCafeObstacle>
        _curtains = new();

    // [24일 추가] 포탈 연속 진입 방지
    private readonly HashSet<CTrickCafeGimmick>
        _portalChain = new();

    // [24일 추가] 기믹과 출구의 배치 영역
    private readonly List<Rect>
        _reservedAreas = new();

    // [24일 수정] 조준 전용 임시 내구도
    private readonly Dictionary<CTrickCafeGimmick, int>
        _previewDurability = new();

    // [25일 추가] 시간 갱신이 필요한 항아리와 이동 구간을 따로 관리합니다.
    private readonly List<CTrickCafeField> _areas = new();
    private readonly List<CTrickCafeField> _jars = new();
    public bool HasAreas => _areas.Count > 0;
    // 한 스테이지의 폭탄 출현 원본과 재사용 인스턴스
    private TrickCafePlacement _bombPlacement;
    private readonly List<CTrickCafeField> _bombSpawns = new();
    public bool HasBomb => _bombSpawns.Count > 0;
    // [24일 추가] 장막 존재 여부
    public bool HasCurtains => _curtains.Count != 0;

    private CGameManager _registeredOwner;
    private CTrickCafeStageSO _currentStage;

    private bool _started;
    private bool _isRegistered;
    private bool _catalogReady;
    private bool _isDayActive;
    private bool _closeProcessed;

    // 배치 또는 내구도가 변경될 때 증가합니다.
    // 기존 조준선 캐시가 오래된 상태를 사용하지 않도록 합니다.
    public int GimmickRevision { get; private set; }

    public bool IsDayActive => _isDayActive;

    public CTrickCafeStageSO CurrentStage => _currentStage;

    // 1. 전체 묘기카페 해금 여부
    public bool IsUnlocked
    {
        get
        {
            if (!_isRegistered || !_catalogReady
                || _registeredOwner == null
                || !ReferenceEquals(_registeredOwner.TrickCafe, this)   // [추가]
                || !isActiveAndEnabled)
                return false;

            foreach (CTrickCafeStageSO stage in _stages)
            {
                if (stage.IsReady && ArePrerequisitesCleared(stage) && HasCurtainTargets(stage))
                    return true;
            }

            return false;
        }
    }

    // 2. 기존 UI에 전달할 읽기 전용 데이터
    public IReadOnlyList<CTrickCafeStageView> Stages
    {
        get
        {
            // UI가 목록을 요청할 때 현재 언어와 기록을 사용합니다.
            var result = new List<CTrickCafeStageView>();

            if (!_catalogReady) return result.AsReadOnly();

            foreach (CTrickCafeStageSO stage in _stages)
            {
                string name = CLocale.Get(stage.NameKey, stage.FallbackName);

                string description = CLocale.Get(stage.DescriptionKey, stage.FallbackDescription);
                string gimmickDescription = CLocale.Get(stage.GimmickDescriptionKey, string.Empty);
                var drinkNames = new List<string>();
                foreach (CDrinkSO drink in stage.AllowedDrinks)
                    if (drink != null) drinkNames.Add(drink.DisplayName);
                string menuDescription = drinkNames.Count == 0 ? null : string.Join("\n", drinkNames);

                string goal = string.Format(CLocale.Get("trickcafe.goal.servings", "음료 {0}잔 서빙"), stage.RequiredServings);

                string unlockDescription = null;

                if (!stage.IsReady)
                {
                    unlockDescription = CLocale.Get("trickcafe.stage.not_ready", "준비 중인 스테이지");
                }
                else if (!ArePrerequisitesCleared(stage))
                {
                    unlockDescription = CLocale.Get("trickcafe.unlock.previous", "선행 스테이지 클리어 시 해금");
                }
                else if (!PassesUnlockGate())
                {
                    unlockDescription = _registeredOwner != null && _registeredOwner.CompletedStoryDays < CGameManager.OpeningTutorialLastDay
                        ? CLocale.Get("trickcafe.unlock.tutorial", "튜토리얼 완료 후 해금")
                        : CLocale.Get("trickcafe.unlock.friend", "밤톨이와 단골 첫 대화 후 해금");
                }
                else if (!HasCurtainTargets(stage))
                {
                    unlockDescription = CLocale.Get("trickcafe.unlock.machine", "장막 대상 슬롯에 재료 기계를 설치하세요.");
                }

                // 기존 프로젝트에 정의된 생성자를 사용합니다.
                result.Add(new CTrickCafeStageView
                    (
                        id: stage.StageId,
                        name: name,
                        description: description,
                        isUnlocked: CanSelectStage(stage.StageId),
                        icon: stage.Icon,
                        preview: stage.Preview,
                        isCleared:
                        _registeredOwner != null
                        && _registeredOwner.IsTrickStageCleared(stage.StageId),
                        goalDescription: goal,
                        unlockDescription: unlockDescription,
                        gimmickDescription: gimmickDescription,
                        menuDescription: menuDescription,
                        excludeSpecialGuests: stage.ExcludeSpecialGuests
                    ));
            }

            return result.AsReadOnly();
        }
    }

    // 3. Unity 생명 주기와 기존 매니저 등록
    private void Start()
    {
        // 씬의 Awake 초기화가 끝난 뒤 기존 GameManager에 등록합니다.
        _started = true;

        _catalogReady = ValidateCatalog();

        if (_catalogReady)
        {
            RegisterIntegration();
        }
    }

    private void OnEnable()
    {
        // 최초 활성화에서는 Start에서 등록합니다.
        // 이후 다시 활성화될 경우 재등록합니다.
        if (_started && _catalogReady)
        {
            RegisterIntegration();
        }
    }

    private void RegisterIntegration()
    {
        if (_isRegistered || !_catalogReady)
            return;

        CGameManager owner = CGameManager.Instance;

        if (owner == null)
        {
            Debug.LogError(
                "[TrickCafe] GameManager가 없습니다.", this);
            return;
        }

        if (!owner.RegisterTrickCafe(this))
        {
            Debug.LogError(
                "[TrickCafe] 등록에 실패했습니다.", this);
            return;
        }

        _registeredOwner = owner;
        _isRegistered = true;

        Debug.Log("[TrickCafe] 등록 성공", this);
    }

    private void OnDisable()
    {
        UnregisterIntegration();
    }

    private void OnDestroy()
    {
        UnregisterIntegration();
    }

    private void UnregisterIntegration()
    {
        CGameManager owner = _registeredOwner;

        _registeredOwner = null;
        _isRegistered = false;

        if (owner != null)
        {
            owner.UnregisterTrickCafe(this);
        }

        // 등록 해제에서 이미 호출된 경우에도 안전합니다.
        EndDay();
    }

    // [25일 추가] 일반 영업에서는 기믹 검색을 하지 않습니다.
    private void Update()
    {
        if (!_isDayActive || _registeredOwner == null
            || _registeredOwner.BusinessState != EBusinessState.Open) return;
        foreach (CTrickCafeField jar in _jars)
            if (jar != null && jar.IsActive) jar.Grow(Time.deltaTime);

        // 발사 경로가 이미 확정된 동안에는 새 기믹을 넣지 않습니다.
        if (HasBomb && !_shootingManager.InFlight && !_shootingManager.IsAiming)
            UpdateBombSpawns(Time.timeAsDouble);
    }
    // 4. 스테이지 원본 데이터 검사
    private bool ValidateCatalog()
    {
        _stageMap.Clear();

        if (_poolRoot == null || _shootingManager == null || _stages == null || _stages.Count == 0)
        {
            return CatalogError(
                "PoolRoot, ShootingManager, StageSO를 확인하세요.");
        }

        foreach (CTrickCafeStageSO stage in _stages)
        {
            if (stage == null)
                return CatalogError("비어 있는 StageSO가 있습니다.");

            string id = stage.StageId;

            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                return CatalogError("잘못된 스테이지 ID입니다.");

            if (_stageMap.ContainsKey(id))
                return CatalogError($"중복 스테이지 ID: {id}");

            if (stage.RequiredServings < 1 || stage.RequiredStageIds == null || stage.Placements == null)
                return CatalogError($"잘못된 스테이지 설정: {id}");

            if (stage.AllowedDrinks == null) return CatalogError($"Missing allowed-drink list: {id}");
            var allowed = new HashSet<CDrinkSO>();
            foreach (CDrinkSO drink in stage.AllowedDrinks)
                if (drink == null || drink.SellPrice <= 0 || !allowed.Add(drink))
                    return CatalogError($"Invalid or duplicate allowed drink: {id}");
            _stageMap.Add(id, stage);

            // 미완성 스테이지는 목록에 남기되 선택할 수 없습니다.
            if (!stage.IsReady)
                continue;

            if (stage.Placements.Count == 0 && stage.AllowedDrinks.Count == 0 && !stage.ExcludeSpecialGuests)
                return CatalogError($"기믹 배치 없음: {id}");

            var placementIds = new HashSet<string>(StringComparer.Ordinal);

            // 폭탄 배치는 출현 영역 하나를 뜻합니다. 실제 개수는 배치 설정에서 관리합니다.
            bool foundBomb = false;
            foreach (TrickCafePlacement placement in stage.Placements)
            {
                if (placement == null || !placement.IsValid())
                    return CatalogError($"배치 설정 오류: {id}");

                if (!placementIds.Add(placement.PlacementId))
                    return CatalogError($"중복 배치 ID: {id}");

                // [25일 추가]
                if (placement.Prefab is CTrickCafeField f && f.Kind == CTrickCafeField.Mode.Bomb)
                {
                    if (foundBomb) return CatalogError($"스테이지당 폭탄 출현 영역은 1개입니다. {id}");
                    foundBomb = true;
                }
                // 장막일 경우 연결할 기계 슬롯이 존재하는지 검사
                if (placement.Prefab is CTrickCafeObstacle o
                    && o.IsCurtain
                    && !_shootingManager.HasTrickSlot(
                        placement.CurtainSlotId))
                {
                    return CatalogError(
                        $"장막 슬롯 ID 확인: {id} / {placement.CurtainSlotId}");
                }
            }
        }

        // 선행 스테이지 참조 및 순환 관계를 검사합니다.
        var visiting = new HashSet<string>();
        var visited = new HashSet<string>();

        foreach (CTrickCafeStageSO stage in _stages)
        {
            if (!ValidatePrerequisiteGraph(stage, visiting, visited))
            {
                return CatalogError($"선행 스테이지 오류: {stage.StageId}");
            }
        }

        return true;
    }

    private bool ValidatePrerequisiteGraph(CTrickCafeStageSO stage, HashSet<string> visiting, HashSet<string> visited)
    {
        string id = stage.StageId;

        if (visited.Contains(id)) return true;

        // 이미 검사 중인 스테이지를 다시 만나면 순환 관계입니다.
        if (!visiting.Add(id)) return false;

        foreach (string requiredId in stage.RequiredStageIds)
        {
            if (string.IsNullOrWhiteSpace(requiredId) || !_stageMap.TryGetValue(requiredId, out CTrickCafeStageSO required))
                return false;

            if (!ValidatePrerequisiteGraph(required, visiting, visited))
                return false;
        }

        visiting.Remove(id);
        visited.Add(id);

        return true;
    }

    private bool CatalogError(string message)
    {
        _stageMap.Clear();

        Debug.LogError($"[TrickCafe] {message}", this);

        return false;
    }

    // 5. 해금 조건 및 선택 가능 여부
    private bool PassesUnlockGate()
        => _registeredOwner != null && _registeredOwner.MeetsTrickCafeUnlockCondition;

    private bool ArePrerequisitesCleared(
        CTrickCafeStageSO stage)
    {
        if (_registeredOwner == null)
            return false;

        foreach (string requiredId in stage.RequiredStageIds)
        {
            if (!_registeredOwner.IsTrickStageCleared(requiredId))
                return false;
        }

        return true;
    }

    public IReadOnlyList<CDrinkSO> GetAllowedStageDrinks(string stageId)
        => !string.IsNullOrEmpty(stageId) && _stageMap.TryGetValue(stageId, out CTrickCafeStageSO stage)
            ? stage.AllowedDrinks : null;

    public bool AllowsSpecialGuests(string stageId)
        => string.IsNullOrEmpty(stageId) || !_stageMap.TryGetValue(stageId, out CTrickCafeStageSO stage)
            || !stage.ExcludeSpecialGuests;

    public bool CanSelectStage(string stageId)
    {
        if (!IsUnlocked || !PassesUnlockGate())
            return false;

        if (string.IsNullOrWhiteSpace(stageId))
            return false;

        if (!_stageMap.TryGetValue(stageId, out CTrickCafeStageSO stage))
            return false;

        return stage.IsReady && ArePrerequisitesCleared(stage) && HasCurtainTargets(stage);
    }

    // [24일 추가] 설치 상태가 바뀔 수 있어 선택 시점에도 확인합니다.
    private bool HasCurtainTargets(CTrickCafeStageSO stage)
    {
        for (int i = 0; i < stage.Placements.Count; i++)
        {
            TrickCafePlacement p = stage.Placements[i];
            if (p.Prefab is CTrickCafeObstacle o && o.IsCurtain
                && _shootingManager.GetCurtainTarget(p.CurtainSlotId) == null) return false;
        }
        return true;
    }

    // 6. 영업 시작
    public void BeginDay(string stageId)
    {
        if (_isDayActive)
        {
            if (_currentStage != null && _currentStage.StageId == stageId)
                return;

            throw new InvalidOperationException("이미 다른 묘기카페 스테이지가 실행 중입니다.");
        }

        // 기존 StartBusinessPreparation에서는
        // BeginDay의 예외를 처리하여 영업 시작을 되돌립니다.
        if (!CanSelectStage(stageId))
        {
            throw new InvalidOperationException($"선택할 수 없는 스테이지: {stageId}");
        }

        _currentStage = _stageMap[stageId];
        _closeProcessed = false;

        try
        {
            // 고정 기믹의 안전 범위를 먼저 확보한 후 폭탄을 무작위 배치합니다.
            foreach (TrickCafePlacement placement in _currentStage.Placements)
            {
                if (placement.Prefab is CTrickCafeField field && field.IsBomb)
                    _bombPlacement = placement;
                else
                    SpawnGimmick(placement);
            }
            if (_bombPlacement != null)
            {
                CreateBombSpawns(_bombPlacement);
                UpdateBombSpawns(Time.timeAsDouble);
            }

            _isDayActive = true;

            GimmickRevision++;

            Debug.Log($"[TrickCafe] 영업 시작: {stageId}", this);
        }
        catch
        {
            // 일부 생성 후 오류가 발생해도 모두 제거합니다.
            EndDay();

            // 기존 코어가 영업 시작 실패를 처리하도록 전달합니다.
            throw;
        }
    }

    // 7. 기믹 생성 및 배치 검사
    private void SpawnGimmick(TrickCafePlacement placement)
    {
        CTrickCafeGimmick gimmick = Instantiate(placement.Prefab, _poolRoot, false);

        // 배치나 초기화 중 예외가 발생해도 제거할 수 있도록
        // 생성 직후 목록에 추가합니다.
        _activeGimmicks.Add(gimmick);

        gimmick.name = placement.PlacementId;

        gimmick.transform.localPosition = new Vector3(placement.LocalXZ.x, 0f, placement.LocalXZ.y);

        gimmick.transform.localRotation = Quaternion.Euler(0f, placement.RotationY, 0f);

        // [24일 수정] 포탈이 출구까지의 이동량을 먼저 계산합니다.
        gimmick.Initialize(placement);
        CTrickCafeObstacle obstacle = gimmick as CTrickCafeObstacle;
        if (obstacle != null && obstacle.IsCurtain)
        {
            // 장막은 실제 기계 접촉 지점에서만 동작합니다.
            CMachineSlot slot = _shootingManager.GetCurtainTarget(placement.CurtainSlotId);
            if (slot == null || _curtains.ContainsKey(slot)
                || !_shootingManager.TryPlaceCurtain(slot, obstacle))
                throw new InvalidOperationException($"장막 슬롯 확인: {placement.CurtainSlotId}");
            _curtains.Add(slot, obstacle);
            return;
        }

        if (!TrickCafePathSolver.TryGetWorldBounds(gimmick, out Rect bounds))
            throw new InvalidOperationException($"크기 또는 기울기 확인: {placement.PlacementId}");

        // [25일 추가] 동상은 감속 부채꼴과 본체가 서로 다른 역할을 합니다.
        if (gimmick is CTrickCafeField field)
        {
            ReserveArea(field.Reserve(bounds), placement.PlacementId);
            if (field.HasBoundary) _areas.Add(field);
            if (field.Solid) _blocks.Add(field);
            if (field.Kind == CTrickCafeField.Mode.FogJar) _jars.Add(field);
            return;
        }
        ReserveArea(bounds, placement.PlacementId);
        if (obstacle != null && obstacle.IsPortal)
        {
            bounds.position += obstacle.ExitOffset;
            ReserveArea(bounds, placement.PlacementId + " / Exit");
        }
        _blocks.Add(gimmick);
    }

    // 폭탄은 같은 인스턴스를 재사용하며, 타이머가 끝난 뒤 출현 영역에서 새 위치를 찾습니다.
    private void CreateBombSpawns(TrickCafePlacement placement)
    {
        for (int i = 0; i < placement.BombCount; i++)
        {
            var field = (CTrickCafeField)Instantiate(placement.Prefab, _poolRoot, false);
            field.name = placement.PlacementId + "_" + (i + 1);
            field.transform.localRotation = Quaternion.Euler(0f, placement.RotationY, 0f);
            field.Cleanup();
            _activeGimmicks.Add(field);
            _areas.Add(field);
            _bombSpawns.Add(field);
        }
    }

    private void UpdateBombSpawns(double now)
    {
        foreach (CTrickCafeField field in _bombSpawns)
        {
            if (field == null || !field.CanRespawn(now)) continue;
            if (TryPlaceBomb(field))
            {
                field.Initialize(_bombPlacement);
                GimmickRevision++;
            }
            else
            {
                // 안전한 위치가 없으면 다음 프레임마다 무한 검색하지 않습니다.
                field.DeferRespawn(now + 1.0);
            }
        }
    }

    private bool TryPlaceBomb(CTrickCafeField field)
    {
        Rect region = _bombPlacement.BombSpawnArea;
        Vector2 half = Vector2.one * (Mathf.Min(field.SizeXZ.x, field.SizeXZ.y) * 0.5f);
        Vector2 min = region.min + half, max = region.max - half;
        if (min.x > max.x || min.y > max.y) return false;

        // 제한된 횟수만 시도합니다. 기믹, 기계, 컵, 발사 레일의 안전 범위를 공유합니다.
        for (int i = 0; i < 32; i++)
        {
            Vector2 pos = new Vector2(UnityEngine.Random.Range(min.x, max.x), UnityEngine.Random.Range(min.y, max.y));
            field.transform.localPosition = new Vector3(pos.x, 0f, pos.y);
            if (!TrickCafePathSolver.TryGetWorldBounds(field, out Rect bounds)
                || !_shootingManager.TryGetTrickArea(bounds, out Rect area)) continue;
            if (OverlapsReservedArea(area)) continue;
            float margin = bounds.xMin - area.xMin;
            if (!OverlapsActiveBomb(field, area, margin)) return true;
        }
        return false;
    }

    // 이미 설치된 기믹 및 현재 물 위에 보이는 폭탄의 안전 범위를 검사합니다.
    private bool OverlapsReservedArea(Rect area)
    {
        foreach (Rect reserved in _reservedAreas)
            if (area.Overlaps(reserved)) return true;
        return false;
    }

    private bool OverlapsActiveBomb(CTrickCafeField field, Rect area, float margin)
    {
        foreach (CTrickCafeField other in _bombSpawns)
        {
            if (other == field || other == null || !other.IsActive
                || !TrickCafePathSolver.TryGetWorldBounds(other, out Rect bounds)) continue;
            Rect expanded = Rect.MinMaxRect(bounds.xMin - margin, bounds.yMin - margin,
                bounds.xMax + margin, bounds.yMax + margin);
            if (area.Overlaps(expanded)) return true;
        }
        return false;
    }

    // 등장 순서에 관계없이 고정 기믹의 안전 범위를 검사합니다.
    private void ReserveArea(Rect bounds, string id)
    {
        if (!_shootingManager.TryGetTrickArea(bounds, out Rect area))
            throw new InvalidOperationException($"풀 경계, 기계, 레일 또는 컵과 겹침: {id}");
        if (OverlapsReservedArea(area))
            throw new InvalidOperationException($"기믹 또는 출구와 겹침: {id}");
        _reservedAreas.Add(area);
    }

    // [24일 수정] 조준마다 실제 잔여량으로 다시 시작합니다.
    // [25일 수정] 포탈과 구간의 진입·이탈을 위해 추가로 필요한 칸 수입니다.
    public int BeginPreview(int maxStraightSegments)
    {
        _previewDurability.Clear();
        _portalChain.Clear();
        if (!_isDayActive) return 0;
        int extraPoints = 0;
        foreach (CTrickCafeGimmick g in _activeGimmicks)
        {
            if (g == null || !g.IsActive) continue;
            _previewDurability[g] = g.RemainingDurability;
            // 같은 직선에서는 포탈마다 한 번만 통과하므로 무한 내구도도 경로 길이는 유한합니다.
            if (g is CTrickCafeObstacle o && o.IsPortal)
                extraPoints += Mathf.Min(g.RemainingDurability, maxStraightSegments);
            // 영역 한 번 통과할 때 진입점과 이탈점 두 칸을 사용합니다.
            else if (g is CTrickCafeField field && field.HasBoundary)
                extraPoints += 2 * field.RemainingDurability;
        }
        return extraPoints;
    }

    public TrickCafeContact FindFirstContact(Rect centerBounds, Vector2 origin,
        Vector2 direction, float cupRadius, CTrickCafeGimmick lastPortal)
    {
        TrickCafeContact nearest = TrickCafePathSolver.GetWallContact(centerBounds, origin, direction);
        if (!_isDayActive || !nearest.HasContact) return nearest;

        // 같은 직선에서 A → B → A가 반복되는 것도 차단합니다.
        if (lastPortal != null) _portalChain.Add(lastPortal);
        else if (_portalChain.Count > 0) _portalChain.Clear();

        foreach (CTrickCafeGimmick block in _blocks)
        {
            // 방금 지나온 입구에 같은 직선 구간에서 다시 빨려 들어가지 않습니다.
            if (block == null || !block.IsActive || (_portalChain.Count > 0 && _portalChain.Contains(block))
                || !_previewDurability.TryGetValue(block, out int left) || left <= 0) continue;

            if (TrickCafePathSolver.TryGetBlockContact(origin, direction, nearest.Distance,
                cupRadius, block, out TrickCafeContact candidate))
                nearest = TrickCafePathSolver.SelectNearest(nearest, candidate);
        }
        return nearest;
    }

    // [25일 추가] 배치 검사에서 서로 겹치는 영역은 거부하므로 동시에 한 곳만 통과합니다.
    public bool TryBoundary(Vector2 start, Vector2 dir, float radius, float limit,
        CTrickCafeField inside, CTrickCafeField justLeft, bool bombAlreadyHit,
        out CTrickCafeField field, out float distance)
    {
        field = null;
        distance = limit;
        if (inside != null)
        {
            // 마지막 횟수로 비활성화되어도 이미 들어온 컵의 출구는 계산합니다.
            if (!inside.Cut(start, dir, radius, out _, out float leave)) leave = 0f;
            if (leave >= limit - 0.00001f) return false;
            distance = leave;
            field = inside;
            return true;
        }
        foreach (CTrickCafeField f in _areas)
        {
            if (f == null || !f.IsActive || f == justLeft
                || (bombAlreadyHit && f.Kind == CTrickCafeField.Mode.Bomb)
                || !_previewDurability.TryGetValue(f, out int left) || left <= 0) continue;
            if (!f.Cut(start, dir, radius, out float enter, out _) || enter >= distance - 0.00001f)
                continue;
            field = f;
            distance = enter;
        }
        return field != null;
    }
    // [24일 추가] 기계 선택은 기존 FindContactIngredient의 결과를 사용합니다.
    public CTrickCafeObstacle PreviewCurtain(CMachineSlot slot)
    {
        if (slot != null && _curtains.TryGetValue(slot, out CTrickCafeObstacle curtain)
            && curtain != null && curtain.IsActive
            && _previewDurability.TryGetValue(curtain, out int left) && left > 0)
            return curtain;
        return null;
    }

    public void ConsumePreviewHit(CTrickCafeGimmick g)
    {
        if (g != null && !g.InfiniteDurability && _previewDurability.TryGetValue(g, out int left) && left > 0)
            _previewDurability[g] = left - 1;
    }

    // [24일 수정] 실제 컵이 닿은 시점에만 호출합니다.
    public void ApplyGimmickHit(CTrickCafeGimmick g)
    {
        if (_isDayActive && g != null && _previewDurability.ContainsKey(g) && g.ApplyActualHit())
            GimmickRevision++;
    }

    // 10. 정상 영업 마감 시 클리어 처리
    public void OnBusinessClosing(int servedOrders)
    {
        if (!_isDayActive || _currentStage == null
            || _registeredOwner == null
            || !ReferenceEquals(_registeredOwner.TrickCafe, this)
            || _registeredOwner.BusinessState != EBusinessState.Closed
            || _registeredOwner.ActiveTrickCafeStageId != _currentStage.StageId
            || _closeProcessed)
            return;

        _closeProcessed = true;

        int goal = _currentStage.RequiredServings;

        if (servedOrders < goal)
        {
            Debug.Log($"[TrickCafe] 목표 미달: {servedOrders}/{goal}", this);
            return;
        }

        // 저장 슬롯의 영구 기록은 기존 GameManager가 관리합니다.
        bool firstClear = _registeredOwner.TryRecordTrickStageClear(_currentStage.StageId);

        string message = firstClear ? "최초 클리어" : "재도전 성공";

        Debug.Log($"[TrickCafe] {message}: {_currentStage.StageId}", this);
    }

    // 11. 영업 종료 및 정리
    public void EndDay()
    {
        bool hadDayState = _isDayActive || _activeGimmicks.Count > 0;

        _isDayActive = false;

        // 기존 경로 배열에 파괴된 거울 참조가 남지 않도록 합니다.
        if (hadDayState && _shootingManager != null)
        {
            _shootingManager.ResetTrickCafePath();
        }

        foreach (CTrickCafeGimmick gimmick in _activeGimmicks)
        {
            if (gimmick == null) continue;

            try
            {
                gimmick.Cleanup();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            gimmick.gameObject.SetActive(false);

            Destroy(gimmick.gameObject);
        }

        _activeGimmicks.Clear();
        // [24일 수정] 영업 종료 시 초기화
        _blocks.Clear();
        _curtains.Clear();
        _reservedAreas.Clear();
        _portalChain.Clear();
        // [25일 추가] 반복 마감 호출에도 안전합니다.
        _areas.Clear();
        _jars.Clear();
        _bombSpawns.Clear();
        _bombPlacement = null;
        _previewDurability.Clear();

        _currentStage = null;
        _closeProcessed = false;

        if (hadDayState)
        {
            GimmickRevision++;
        }

        // 저장된 클리어 기록은 여기서 삭제하지 않습니다.
        // EndDay는 하루 동안 생성된 임시 상태만 정리합니다.
    }
}