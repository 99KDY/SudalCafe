using UnityEngine;

public class CMachineSlot : MonoBehaviour
{
    [SerializeField] private Transform _machineAnchor;

    private CMachine _installedMachine;

    public CMachine InstalledMachine => _installedMachine;
    public bool HasMachine => _installedMachine != null;

    public bool TryInstall(CMachine machinePrefab)
    {
        if (_machineAnchor == null || machinePrefab == null || HasMachine)
        {
            return false;
        }

        _installedMachine = Instantiate(machinePrefab, _machineAnchor, false);
        _installedMachine.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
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
        return true;
    }
}
