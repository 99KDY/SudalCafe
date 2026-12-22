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
    IcedTea = 1 << 19,
    FruitJuicer = 1 << 20,
}

public class CMachine : MonoBehaviour
{
    private static readonly int ModeHash = Animator.StringToHash("bMode");
    private static readonly int OutputVariantHash = Animator.StringToHash("outputVariant");

    [SerializeField] private Animator _modeAnimator;
    [SerializeField] private Animator _variantAnimator;
    [SerializeField] private GameObject[] _outputModeVisuals = Array.Empty<GameObject>();

    public void SetOutputVisual(int mode)
    {
        if (_variantAnimator != null)
        {
            _variantAnimator.SetInteger(OutputVariantHash, mode);
            return;
        }

        for (int i = 0; i < _outputModeVisuals.Length; i++)
            if (_outputModeVisuals[i] != null) _outputModeVisuals[i].SetActive(i == mode);
    }

    public void SetEnhancedMode(bool enabled)
    {
        if (_modeAnimator != null)
        {
            _modeAnimator.SetBool(ModeHash, enabled);
        }
    }
}
