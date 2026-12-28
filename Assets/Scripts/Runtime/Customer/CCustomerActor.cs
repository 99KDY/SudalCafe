using UnityEngine;
using UnityEngine.Rendering;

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
    private static readonly int IsPerforming = Animator.StringToHash("IsPerforming");
    private CCustomerActor _performanceVisual;
    private Animator _performanceAnimator;
    private Renderer[] _originalRenderers;
    private readonly System.Collections.Generic.List<(Renderer Renderer, ShadowCastingMode ShadowMode)> _hiddenForPerformance =
        new System.Collections.Generic.List<(Renderer, ShadowCastingMode)>();
    private CCafeFurniturePlacement _performanceFurniture;
    private string _performingFurnitureId;
    private bool _performing;

    internal bool IsPerformanceLoop => _performing && _performanceAnimator != null
        && _performanceAnimator.GetCurrentAnimatorStateInfo(0).IsName("Loop");

    // Keep the original actor and visit state. Only replace the visible model while performing.
    internal bool TryStartPerformance(CCustomerActor prefab, string furnitureId)
    {
        if (_performing) return true;
        if (!gameObject.activeInHierarchy || prefab == null || prefab._animator == null) return false;
        if (_performanceVisual == null)
        {
            _originalRenderers = GetComponentsInChildren<Renderer>(true);
            _performanceVisual = Instantiate(prefab, transform, false);
            _performanceVisual.transform.localPosition = Vector3.zero;
            _performanceVisual.transform.localRotation = Quaternion.identity;
            _performanceVisual.transform.localScale = Vector3.one;
            _performanceAnimator = _performanceVisual._animator;
            _performanceVisual.enabled = false;
        }

        _performanceFurniture = FindObjectOfType<CCafeBusinessUI>(true)?.Furniture;
        if (_performanceFurniture == null || _performanceFurniture.IsOpen)
        {
            _performanceVisual.gameObject.SetActive(false);
            return false;
        }

        foreach (Renderer renderer in _originalRenderers)
        {
            if (renderer == null || renderer.forceRenderingOff) continue;
            _hiddenForPerformance.Add((renderer, renderer.shadowCastingMode));
            renderer.forceRenderingOff = true;
            // Manual room-shadow draws do not honor forceRenderingOff.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        _performing = true;
        _performingFurnitureId = furnitureId;
        _performanceFurniture.SetInstrumentVisualHidden(furnitureId, true);
        _performanceVisual.gameObject.SetActive(true);
        _performanceAnimator.Rebind();
        _performanceAnimator.SetBool(IsPerforming, true);
        return true;
    }

    internal void StopPerformance()
    {
        if (!_performing) return;
        _performing = false;
        if (_performanceAnimator != null) _performanceAnimator.SetBool(IsPerforming, false);
        if (_performanceVisual != null) _performanceVisual.gameObject.SetActive(false);
        foreach (var (renderer, shadowMode) in _hiddenForPerformance)
        {
            if (renderer == null) continue;
            renderer.forceRenderingOff = false;
            renderer.shadowCastingMode = shadowMode;
        }
        _hiddenForPerformance.Clear();
        _performanceFurniture?.SetInstrumentVisualHidden(_performingFurnitureId, false);
        _performanceFurniture = null;
        _performingFurnitureId = null;
    }

    private void OnDisable() => StopPerformance();

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    private void Awake() => CMobileGuestShadow.Install(transform);
#endif

    internal void SetDrinkChairPose(Pose pose, float floorY, bool seated)
    {
        // The position and pose must change together, without an airborne seated blend.
        SetDrinking(seated);
        if (_animator != null)
        {
            int state = Animator.StringToHash(_animator.GetLayerName(0) + (seated ? ".DrinkIdle" : ".Idle"));
            if (_animator.HasState(0, state))
            {
                _animator.Play(state, 0, 0f);
                _animator.Update(0f);
            }
        }
        transform.SetPositionAndRotation(pose.position, pose.rotation);
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        // The blob shadow represents the floor, not the elevated seated actor.
        Transform shadow = transform.Find("Mobile Foot Shadow");
        if (shadow != null)
        {
            Vector3 position = shadow.position;
            position.y = floorY + 0.016f * transform.lossyScale.y;
            shadow.position = position;
        }
#endif
    }

    public bool WalkTo(Vector3 target, float distance)
    {
        StopPerformance();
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
