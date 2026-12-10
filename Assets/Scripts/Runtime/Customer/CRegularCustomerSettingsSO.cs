using UnityEngine;

[CreateAssetMenu(fileName = "RegularCustomerSettings", menuName = "Sudalcafe/RegularCustomerSettings")]
public class CRegularCustomerSettingsSO : ScriptableObject
{
    [Tooltip("특별 손님이 단골이 되는 공통 호감도 기준입니다. 프로젝트에서 기준값을 설정하세요.")]
    [Min(0)] [SerializeField] private int _requiredAffinity;

    public int RequiredAffinity => _requiredAffinity;
}
