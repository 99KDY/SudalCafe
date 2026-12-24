using UnityEngine;

public class CCustomerActor : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField, Min(0f)] private float _drinkTime = 1.2f;

    private static readonly int IsDrinking = Animator.StringToHash("IsDrinking");

    private static readonly int IsWalking = Animator.StringToHash("IsWalking");
    private bool? _hasWalkParameter;
    private bool? _hasDrinkParameter;
    internal float DrinkTime => _drinkTime;
    private GameObject _carriedCup;
    private Transform _cupGrip;
    private bool _showCupGrip;

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    private void Awake() => CMobileGuestShadow.Install(transform);
#endif

    public bool WalkTo(Vector3 target, float distance)
    {
        Vector3 delta = target - transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(delta, Vector3.up);
        if (forward.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(forward);
        SetWalking(delta.sqrMagnitude > 0.001f);
        transform.position = Vector3.MoveTowards(transform.position, target, distance);
        return transform.position == target;
    }

    public void SetWalking(bool walking)
    {
        if (_animator == null) return;
        if (!_hasWalkParameter.HasValue)
        {
            _hasWalkParameter = System.Array.Exists(_animator.parameters,
                p => p.nameHash == IsWalking && p.type == AnimatorControllerParameterType.Bool);
        }
        if (_hasWalkParameter.Value) _animator.SetBool(IsWalking, walking);
    }

    internal void SetDrinking(bool drinking)
    {
        if (_animator == null) return;
        if (!_hasDrinkParameter.HasValue)
        {
            _hasDrinkParameter = System.Array.Exists(_animator.parameters,
                p => p.nameHash == IsDrinking && p.type == AnimatorControllerParameterType.Bool);
        }
        if (_hasDrinkParameter.Value) _animator.SetBool(IsDrinking, drinking);
    }

    public void CarryCup(GameObject prefab)
    {
        ClearCarriedCup();
        if (_cupGrip == null)
        {
            _cupGrip = System.Array.Find(GetComponentsInChildren<Transform>(true), child => child.name == "CupGrip");
        }
        if (_cupGrip != null && _cupGrip.childCount > 0)
        {
            _showCupGrip = true;
            _cupGrip.gameObject.SetActive(true);
            return;
        }
        if (prefab == null) return;

        _carriedCup = Instantiate(prefab, transform, false);
        _carriedCup.transform.localPosition = new Vector3(0.25f, 0.62f, 0.4f);
        _carriedCup.transform.localRotation = Quaternion.identity;
        _carriedCup.transform.localScale = Vector3.one * 0.42f;
        foreach (Collider collider in _carriedCup.GetComponentsInChildren<Collider>())
            collider.enabled = false;
    }

    private void LateUpdate()
    {
        // 애니메이터가 Grip의 Active 값을 샘플링한 뒤에도 받은 잔을 유지한다.
        if (_showCupGrip && _cupGrip != null && !_cupGrip.gameObject.activeSelf)
            _cupGrip.gameObject.SetActive(true);
    }

    public void ClearCarriedCup()
    {
        _showCupGrip = false;
        if (_cupGrip != null) _cupGrip.gameObject.SetActive(false);
        if (_carriedCup == null) return;
        _carriedCup.SetActive(false);
        Destroy(_carriedCup);
        _carriedCup = null;
    }

    public void DrinkAndLeave()
    {
        SetDrinking(true);
        Destroy(gameObject, _drinkTime);
    }
}
