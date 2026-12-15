using UnityEngine;

public class CCustomerActor : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField, Min(0f)] private float _drinkTime = 1.2f;

    private static readonly int IsDrinking = Animator.StringToHash("IsDrinking");

    public void DrinkAndLeave()
    {
        if (_animator != null) _animator.SetBool(IsDrinking, true);
        Destroy(gameObject, _drinkTime);
    }
}
