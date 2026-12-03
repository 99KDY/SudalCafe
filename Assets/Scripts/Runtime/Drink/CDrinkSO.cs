using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewDrink", menuName = "Sudalcafe/DrinkSO")]
public class CDrinkSO : ScriptableObject
{

    [Tooltip("음료 ID")]
    [SerializeField] private int _id;
    [Tooltip("음료 이름")]
    [SerializeField] private string _name;
    [Tooltip("음료 설명")]
    [SerializeField][TextArea(1, 5)] private string _description;
    [Tooltip("음료 모델링")]
    [SerializeField] private CDrink _model;

    [Tooltip("음료 재료")]
    [SerializeField] private CIngredientSO[] _ingredients;
    [Tooltip("기본 재료 이후에, 이 배열에 적힌 순서대로 넣는 재료")]
    [SerializeField] private CIngredientSO[] _finishingIngredients;

    public int Id => _id;
    public string Name => _name;
    public string Description => _description;
    public CDrink Model => _model;

    public CIngredientSO[] Ingredients => _ingredients;
    public CIngredientSO[] FinishingIngredients => _finishingIngredients;

    private static Dictionary<int, CDrinkSO> _drinkDictionary = new Dictionary<int, CDrinkSO>();
    private static bool _isBuilded = false;

    public static void Build(bool force = false)
    {
        if (force || !_isBuilded) BuildInternal();
    }

    private static void BuildInternal()
    {
        _drinkDictionary.Clear();
        CDrinkSO[] drinkSOList = Resources.LoadAll<CDrinkSO>("SODatas/DrinkSO");
        for (int i = 0; i < drinkSOList.Length; i++)
        {
            CDrinkSO drinkSO = drinkSOList[i];
            if (_drinkDictionary.ContainsKey(drinkSO.Id))
            {
                Debug.LogError($"중복된 음료 ID: {drinkSO.Id}");
                continue;
            }
            _drinkDictionary.Add(drinkSO.Id, drinkSO);
        }
        _isBuilded = true;
    }
}
