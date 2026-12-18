using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Flags]
public enum EMachineAvailable
{
    None = 0,
    Coffee = 1 << 0,
    Water = 1 << 1,
    Milk = 1 << 2,
    Chocolate = 1 << 3,
    WhippedCream = 1 << 4,
    Matcha = 1 << 5,
    Tea = 1 << 6,
    Syrup = 1 << 7,

    SparklingWater = 1 << 16,
    SteamedMilk = 1 << 17,
    SparklingWaterMachine = 1 << 18,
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
