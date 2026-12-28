using UnityEngine;

public class CMachineSlot : MonoBehaviour
{
    [SerializeField] private string _slotId;
    [SerializeField] private Transform _machineAnchor;

    [SerializeField] private CMachine _installedMachine;
    [SerializeField] private CMachineSO _machineData;
    [SerializeField] private CPoolReflection.Wall _contactWall;
    [Tooltip("접촉 Gizmo에 사용할 컵 이동 경계")]
    [SerializeField] private CShootingManager _poolBoundsSource;

    private const float _contactHalfWidth = 0.40f;
    private bool _isUpgraded;
    private bool _useEnhancedOutput;
    private bool _shownEnhancedOutput;
    private int _outputVariant;

    public string SlotId => _slotId;
    public CMachine InstalledMachine => _installedMachine;
    public bool HasMachine => _installedMachine != null;
    public bool IsUpgraded => _isUpgraded;

    public CMachineSO MachineData => _machineData;
    public bool HasUpgrade => _machineData != null && _machineData.UpgradeAvailable;
    public bool CanUpgrade => HasMachine && !_isUpgraded && _machineAnchor != null
        && HasUpgrade && _machineData.EnhancedOutput != null
        && CGameManager.Instance?.AreUpgradesUnlocked == true
        && CGameManager.Instance.IsMachineAvailable(_machineData.EnhancedCondition);

    public bool CanUseEnhancedOutput => HasMachine && _isUpgraded && _machineData?.EnhancedOutput != null
        && (CGameManager.Instance == null || CGameManager.Instance.IsMachineAvailable(_machineData.EnhancedCondition));

    private bool UsesEnhancedOutput => _useEnhancedOutput && CanUseEnhancedOutput;

    public EMachineAvailable OutputCondition => _machineData == null ? EMachineAvailable.None
        : UsesEnhancedOutput ? _machineData.EnhancedCondition : _machineData.InstallationCondition;

    public CIngredientSO OutputIngredient
    {
        get
        {
            if (UsesEnhancedOutput) return _machineData.EnhancedOutput;

            CIngredientSO basic = BasicOutputIngredient;
            return basic != null && _outputVariant > 0
                ? _machineData.AlternateOutputs[_outputVariant - 1] : basic;
        }
    }

    internal CIngredientSO BasicOutputIngredient
    {
        get
        {
            if (!HasMachine || _machineData == null) return null;
            CGameManager manager = CGameManager.Instance;
            return manager == null || manager.IsMachineAvailable(_machineData.InstallationCondition)
                ? _machineData.BasicOutput : null;
        }
    }

    public bool TryGetContactDistance(CPoolReflection.Wall wall, Vector3 point, out float distance)
    {
        distance = 0f;
        if (_machineAnchor == null || (_contactWall & wall) == 0)
        {
            return false;
        }

        Vector3 center = _machineAnchor.position;
        switch (_contactWall)
        {
            case CPoolReflection.Wall.MaxX:
                distance = Mathf.Abs(point.z - center.z);
                break;
            case CPoolReflection.Wall.MinZ:
            case CPoolReflection.Wall.MaxZ:
                distance = Mathf.Abs(point.x - center.x);
                break;
            default:
                return false;
        }

        return distance <= _contactHalfWidth;
    }
    // [추가]장막을 실제 기계의 재료 획득 위치에 맞춥니다.
    internal bool TryGetCurtainPose
        (
            Rect bounds,
            float waterY,
            out Vector3 center,
            out float yaw,
            out float width
        )
    {
        // 기본값 설정
        center = default;
        yaw = 0f;

        // 실제 기계 접촉 범위와 동일한 너비 사용
        width = 2f * _contactHalfWidth;

        // 기계 설치 및 재료 출력 검사
        if (_machineAnchor == null
            || !HasMachine
            || OutputIngredient == null
            || OutputCondition == EMachineAvailable.WhippedCream)
        {
            return false;
        }

        // 기계의 실제 위치 가져오기
        Vector3 anchor = _machineAnchor.position;

        // 오른쪽 벽에 설치된 기계
        if (_contactWall == CPoolReflection.Wall.MaxX)
        {
            center = new Vector3(bounds.xMax, waterY, anchor.z);
            return true;
        }

        // 위쪽, 아래쪽 벽인지 검사
        if (_contactWall != CPoolReflection.Wall.MinZ && _contactWall != CPoolReflection.Wall.MaxZ)
        {
            return false;
        }

        // 설치된 방향에 따라 Z 위치 결정
        float z = _contactWall == CPoolReflection.Wall.MinZ ? bounds.yMin : bounds.yMax;

        center = new Vector3(anchor.x, waterY, z);

        // 장막 방향 회전
        yaw = 90f;

        return true;
    }
    private void OnDrawGizmos()
    {
        if (_machineAnchor == null || _poolBoundsSource == null
            || !_poolBoundsSource.TryGetCupCenterBounds(out Rect bounds, out Vector3 waterCenter))
        {
            return;
        }

        const float displayHeight = 0.12f;
        const float stripWidth = 0.05f;
        const float stripHeight = 0.015f;
        float y = waterCenter.y + displayHeight;
        Vector3 anchor = _machineAnchor.position;
        Vector3 start;
        Vector3 end;

        switch (_contactWall)
        {
            case CPoolReflection.Wall.MaxX:
                start = new Vector3(bounds.xMax, y, Mathf.Max(bounds.yMin, anchor.z - _contactHalfWidth));
                end = new Vector3(bounds.xMax, y, Mathf.Min(bounds.yMax, anchor.z + _contactHalfWidth));
                break;
            case CPoolReflection.Wall.MinZ:
            case CPoolReflection.Wall.MaxZ:
                float wallZ = _contactWall == CPoolReflection.Wall.MinZ ? bounds.yMin : bounds.yMax;
                start = new Vector3(Mathf.Max(bounds.xMin, anchor.x - _contactHalfWidth), y, wallZ);
                end = new Vector3(Mathf.Min(bounds.xMax, anchor.x + _contactHalfWidth), y, wallZ);
                break;
            default:
                return;
        }

        Vector3 span = end - start;
        if (span.x < 0f || span.z < 0f)
        {
            return;
        }

        Vector3 size = _contactWall == CPoolReflection.Wall.MaxX
            ? new Vector3(stripWidth, stripHeight, span.z)
            : new Vector3(span.x, stripHeight, stripWidth);
        Color previousColor = Gizmos.color;
        Gizmos.color = OutputIngredient != null ? Color.green : Color.gray;
        Gizmos.DrawCube((start + end) * 0.5f, size);
        Gizmos.color = previousColor;
    }

    public MachineSaveData Capture()
    {
        return new MachineSaveData
        {
            slotId = _slotId,
            machineId = HasMachine ? _machineData.Id : 0,
            upgraded = _isUpgraded,
            enhancedOutput = _useEnhancedOutput,
            outputVariant = _outputVariant
        };
    }

    public bool CanRestore(MachineSaveData saved, EMachineAvailable available)
    {
        if (_machineAnchor == null || saved.slotId != _slotId) return false;
        if (saved.machineId == 0) return !saved.upgraded && !saved.enhancedOutput && saved.outputVariant == 0;

        CMachineSO data = CMachineSO.FindById(saved.machineId);
        if (data == null || data.BasicModeling == null || data.BasicOutput == null
            || !data.IsValidOutputVariant(saved.outputVariant)) return false;
        if (!available.HasFlag(data.InstallationCondition)) return false;
        if (!saved.upgraded) return !saved.enhancedOutput;
        return data.UpgradeAvailable && data.EnhancedOutput != null;
    }

    // 설치, 강화, 출력 모드는 각각 별개다. 강화 후 일반 우유로 돌려놓은 경우도 그대로 복원.
    public void Restore(MachineSaveData saved, CMachineSO machine = null)
    {
        TryRemove();
        if (saved.machineId == 0) return;

        _machineData = machine != null && machine.Id == saved.machineId ? machine : CMachineSO.FindById(saved.machineId);
        CMachine prefab = saved.upgraded && _machineData.EnhancedModeling != null
            ? _machineData.EnhancedModeling : _machineData.BasicModeling;
        _installedMachine = SpawnMachine(prefab);
        _isUpgraded = saved.upgraded;
        _outputVariant = saved.outputVariant;
        _installedMachine.SetOutputVisual(_outputVariant);
        SetOutputMode(saved.enhancedOutput);
    }

    public bool TryInstall(CMachine machinePrefab, CMachineSO machineData = null)
    {
        if (_machineAnchor == null || machinePrefab == null || HasMachine)
        {
            return false;
        }

        _installedMachine = SpawnMachine(machinePrefab);
        _machineData = machineData;
        _isUpgraded = false;
        _outputVariant = 0;
        _installedMachine.SetOutputVisual(_outputVariant);
        SetOutputMode(false);
        return true;
    }

    public bool TryUpgrade()
    {
        if (!CanUpgrade)
        {
            return false;
        }

        if (_machineData.EnhancedModeling != null)
        {
            CMachine previousMachine = _installedMachine;
            _installedMachine = SpawnMachine(_machineData.EnhancedModeling);
            previousMachine.gameObject.SetActive(false);
            Destroy(previousMachine.gameObject);
        }

        _isUpgraded = true;
        SetOutputMode(true);
        return true;
    }

    public bool TryToggleOutputMode()
    {
        if (BasicOutputIngredient != null && _machineData.AlternateOutputs.Count > 0)
        {
            _outputVariant = (_outputVariant + 1) % (_machineData.AlternateOutputs.Count + 1);
            if (!_machineData.IsValidOutputVariant(_outputVariant)) _outputVariant = 0;
            _installedMachine.SetOutputVisual(_outputVariant);
            return true;
        }

        if (!CanUseEnhancedOutput)
        {
            return false;
        }

        SetOutputMode(!_useEnhancedOutput);
        return true;
    }

    private void SetOutputMode(bool enhanced)
    {
        _useEnhancedOutput = enhanced;
        _shownEnhancedOutput = UsesEnhancedOutput;
        _installedMachine.SetEnhancedMode(_shownEnhancedOutput);
    }

    private void LateUpdate()
    {
        if (!HasMachine || _shownEnhancedOutput == UsesEnhancedOutput) return;
        _shownEnhancedOutput = UsesEnhancedOutput;
        _installedMachine.SetEnhancedMode(_shownEnhancedOutput);
    }

    private CMachine SpawnMachine(CMachine prefab)
    {
        CMachine machine = Instantiate(prefab, _machineAnchor, false);
        machine.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        return machine;
    }

    public bool TryRemove()
    {
        if (!HasMachine)
        {
            return false;
        }

        _installedMachine.gameObject.SetActive(false);
        Destroy(_installedMachine.gameObject);
        _installedMachine = null;
        _machineData = null;
        _isUpgraded = false;
        _useEnhancedOutput = false;
        _outputVariant = 0;
        return true;
    }
}
