using UnityEngine;

public class CMachineSlot : MonoBehaviour
{
    [SerializeField] private Transform _machineAnchor;

    [SerializeField] private CMachine _installedMachine;
    [SerializeField] private CMachineSO _machineData;
    [SerializeField] private CPoolReflection.Wall _contactWall;
    [Tooltip("접촉 Gizmo에 사용할 컵 이동 경계")]
    [SerializeField] private CShootingManager _poolBoundsSource;

    private const float _contactHalfWidth = 0.40f;

    public CMachine InstalledMachine => _installedMachine;
    public bool HasMachine => _installedMachine != null;

    public CIngredientSO OutputIngredient => HasMachine && _machineData != null ? _machineData.BasicOutput : null;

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

    public bool TryInstall(CMachine machinePrefab, CMachineSO machineData = null)
    {
        if (_machineAnchor == null || machinePrefab == null || HasMachine)
        {
            return false;
        }

        _installedMachine = Instantiate(machinePrefab, _machineAnchor, false);
        _installedMachine.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        _machineData = machineData;
        return true;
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
        return true;
    }
}
