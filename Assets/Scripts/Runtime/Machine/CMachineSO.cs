using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewMachine", menuName = "Sudalcafe/MachineSO")]
public class CMachineSO : ScriptableObject
{
    [Tooltip("기계 ID")]
    [SerializeField] private int _id;
    [Tooltip("기본 기계 이름")]
    [SerializeField] private string _basicName;
    [Tooltip("기계 기본 모델링")]
    [SerializeField] private CMachine _basicModeling;
    [Tooltip("설치 조건")]
    [SerializeField] private EMachineAvailable _installationCondition;
    [Tooltip("기본 기계 설명")]
    [SerializeField][TextArea(1, 5)] private string _basicDescription;
    [Tooltip("나오는 재료")]
    [SerializeField] private CIngredientSO _basicOutput;
    [SerializeField] private CIngredientSO[] _alternateOutputs = System.Array.Empty<CIngredientSO>();

    [Tooltip("강화 가능 여부")]
    [SerializeField] private bool _upgradeAvailable;


    [Tooltip("강화 기계 이름")]
    [SerializeField] protected string _enhancedName;
    [Tooltip("기계 강화 모델링")]
    [SerializeField] private CMachine _enhancedModeling;
    [Tooltip("강화 조건")]
    [SerializeField] private EMachineAvailable _enhancedCondition;
    [Tooltip("강화 기계 설명")]
    [SerializeField][TextArea(1, 5)] protected string _enhancedDescription;
    [Tooltip("모드 이름")]
    [SerializeField] protected string _modeName;
    [Tooltip("변경시 나오는 재료")]
    [SerializeField] private CIngredientSO _enhancedOutput;

    public int Id => _id;
    public string BasicName => CLocale.Get($"machine.{_id}.basicName", _basicName);
    public CMachine BasicModeling => _basicModeling;
    public EMachineAvailable InstallationCondition => _installationCondition;
    public string BasicDescription => CLocale.Get($"machine.{_id}.basicDescription", _basicDescription);
    public CIngredientSO BasicOutput => _basicOutput;
    public IReadOnlyList<CIngredientSO> AlternateOutputs => _alternateOutputs;

    public bool IsValidOutputVariant(int index) => index == 0 || index > 0
        && index <= _alternateOutputs.Length && _alternateOutputs[index - 1] != null;
    public bool UpgradeAvailable => _upgradeAvailable;
    public string EnhancedName => CLocale.Get($"machine.{_id}.enhancedName", _enhancedName);
    public CMachine EnhancedModeling => _enhancedModeling;
    public EMachineAvailable EnhancedCondition => _enhancedCondition;
    public string EnhancedDescription => CLocale.Get($"machine.{_id}.enhancedDescription", _enhancedDescription);
    public string ModeName => CLocale.Get($"machine.{_id}.modeName", _modeName);
    public CIngredientSO EnhancedOutput => _enhancedOutput;

    private static Dictionary<int, CMachineSO> _machineDictionary = new Dictionary<int, CMachineSO>();
    private static bool _isBuilded = false;

    public static void Build(bool force = false)
    {
        if (force || !_isBuilded) BuildInternal();
    }

    public static CMachineSO FindById(int id)
    {
        Build();
        return _machineDictionary.TryGetValue(id, out CMachineSO data) ? data : null;
    }

    public static void CollectAvailableOutputs(EMachineAvailable available, HashSet<CIngredientSO> outputs)
    {
        outputs.Clear();
        if (available == EMachineAvailable.None) return;

        Build();
        foreach (CMachineSO machine in _machineDictionary.Values)
        {
            if (machine.BasicModeling == null || !available.HasFlag(machine.InstallationCondition))
            {
                continue;
            }

            if (machine.BasicOutput != null) outputs.Add(machine.BasicOutput);
            foreach (CIngredientSO alternate in machine.AlternateOutputs)
                if (alternate != null) outputs.Add(alternate);

            // 기본 기계를 설치할 수 있고 강화 조건도 열렸을 때 강화 재료를 포함
            if (machine.UpgradeAvailable && machine.EnhancedOutput != null
                && available.HasFlag(machine.EnhancedCondition))
            {
                outputs.Add(machine.EnhancedOutput);
            }
        }
    }

    private static void BuildInternal()
    {
        _machineDictionary.Clear();
        CMachineSO[] machineSOList = Resources.LoadAll<CMachineSO>("SODatas/MachineSO");
        for (int i = 0; i < machineSOList.Length; i++)
        {
            CMachineSO machineSO = machineSOList[i];
            if (_machineDictionary.ContainsKey(machineSO.Id))
            {
                Debug.LogError($"중복된 기계 ID: {machineSO.Id}");
                continue;
            }
            _machineDictionary.Add(machineSO.Id, machineSO);
        }
        _isBuilded = true;
    }
}
