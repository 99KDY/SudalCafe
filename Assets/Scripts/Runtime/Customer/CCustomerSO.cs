using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class CustomerDialogueData
{
    [TextArea]
    [SerializeField] private string _customerDialogue;

    [Header("손님 메뉴 주문 정답")]
    [SerializeField] private CDrinkSO _customerOrder;

    public string CustomerDialogue => _customerDialogue;
    public CDrinkSO CustomerOrder => _customerOrder;
}

[CreateAssetMenu(fileName = "CustomerSO", menuName = "Sudalcafe/CustomerSO")]
public class CCustomerSO : ScriptableObject
{
    [Header("손님 정보")]
    [Tooltip("손님 ID, 이름, 프리팹을 설정합니다.")]
    [SerializeField] private string _customerID;
    [SerializeField] private string _customerName;
    [SerializeField] private CCustomer _customerPrefab;

    [Header("손님 대사와 메뉴 주문")]
    [SerializeField] private List<CustomerDialogueData> _customerLists = new List<CustomerDialogueData>();

    public string CustomerID => _customerID;
    public string CustomerName => _customerName;
    public CCustomer CustomerPrefab => _customerPrefab;
    public IReadOnlyList<CustomerDialogueData> Orders => _customerLists;
}
