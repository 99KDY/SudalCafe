using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EMachineType
{
    None,
    CoffeeMachine,
    MilkMachine,
    WaterMachine
}

public class CMachine : MonoBehaviour
{
    private static readonly int ModeHash = Animator.StringToHash("bMode");

    [SerializeField] private Animator _modeAnimator;

    public void SetEnhancedMode(bool enabled)
    {
        if (_modeAnimator != null)
        {
            _modeAnimator.SetBool(ModeHash, enabled);
        }
    }
}
