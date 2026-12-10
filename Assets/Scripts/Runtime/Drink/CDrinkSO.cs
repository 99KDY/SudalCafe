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

    [SerializeField] private Sprite _icon;

    [Tooltip("음료 재료")]
    [SerializeField] private CIngredientSO[] _ingredients;
    [Tooltip("기본 재료 이후에, 이 배열에 적힌 순서대로 넣는 재료")]
    [SerializeField] private CIngredientSO[] _finishingIngredients;

    [SerializeField, Min(0)] private int _sellPrice;

    public int Id => _id;
    public int SellPrice => Mathf.Max(0, _sellPrice);
    public string Name => _name;
    public string Description => _description;
    public CDrink Model => _model;
    public Sprite Icon => _icon;

    public CIngredientSO[] Ingredients => _ingredients;
    public CIngredientSO[] FinishingIngredients => _finishingIngredients;

    private static Dictionary<int, CDrinkSO> _drinkDictionary = new Dictionary<int, CDrinkSO>();
    private static bool _isBuilded = false;

    public static void Build(bool force = false)
    {
        if (force || !_isBuilded) BuildInternal();
    }

    public static bool CanAddIngredient(List<CIngredientSO> cupIngredients, CIngredientSO ingredient)
    {
        if (ingredient == null)
        {
            return false;
        }

        Build();
        foreach (CDrinkSO candidate in _drinkDictionary.Values)
        {
            if (candidate.CanMatchRecipe(cupIngredients, ingredient))
            {
                return true;
            }
        }

        return false;
    }

    public static CDrinkSO FindMatch(List<CIngredientSO> cupIngredients)
    {
        if (cupIngredients == null || cupIngredients.Count == 0)
        {
            return null;
        }

        Build();
        CDrinkSO match = null;
        int mostFinishingIngredients = -1;
        foreach (CDrinkSO candidate in _drinkDictionary.Values)
        {
            if (!candidate.AvailableMatch(cupIngredients))
            {
                continue;
            }

            int finishingCount = candidate._finishingIngredients?.Length ?? 0;
            if (match == null || finishingCount > mostFinishingIngredients
                || (finishingCount == mostFinishingIngredients && candidate.Id < match.Id))
            {
                match = candidate;
                mostFinishingIngredients = finishingCount;
            }
        }

        return match;
    }

    private bool AvailableMatch(List<CIngredientSO> cupIngredients)
    {
        int basicCount = _ingredients?.Length ?? 0;
        int finishingCount = _finishingIngredients?.Length ?? 0;
        return cupIngredients.Count == basicCount + finishingCount && CanMatchRecipe(cupIngredients);
    }

    private bool CanMatchRecipe(List<CIngredientSO> cupIngredients, CIngredientSO nextIngredient = null)
    {
        int basicCount = _ingredients?.Length ?? 0;
        int finishingCount = _finishingIngredients?.Length ?? 0;
        // 다음 재료는 리스트에 넣기 전에 맨 뒤에 있다고 가정합니다.
        int totalCount = cupIngredients.Count + (nextIngredient != null ? 1 : 0);
        if (totalCount > basicCount + finishingCount)
        {
            return false;
        }

        for (int i = 0; i < finishingCount; i++)
        {
            CIngredientSO ingredient = _finishingIngredients[i];
            int index = basicCount + i;
            if (ingredient == null || (index < totalCount
                && ingredient != (index < cupIngredients.Count ? cupIngredients[index] : nextIngredient)))
            {
                return false;
            }
        }

        int filledBasicCount = Mathf.Min(basicCount, totalCount);
        for (int i = 0; i < basicCount; i++)
        {
            if (_ingredients[i] == null)
            {
                return false;
            }
        }

        // 기본 재료는 순서가 자유롭지만 같은 재료가 정해진 개수보다 많으면 안 됩니다.
        for (int i = 0; i < filledBasicCount; i++)
        {
            CIngredientSO ingredient = i < cupIngredients.Count ? cupIngredients[i] : nextIngredient;
            int recipeAmount = 0;
            for (int j = 0; j < basicCount; j++)
            {
                if (_ingredients[j] == ingredient) recipeAmount++;
            }

            for (int j = 0; j < i; j++)
            {
                if (cupIngredients[j] == ingredient) recipeAmount--;
            }

            if (recipeAmount <= 0)
            {
                return false;
            }
        }

        return true;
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
