using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct SFinishedDrinkColor
{
    [SerializeField] private bool _enabled;
    [SerializeField] private Color _deep;
    [SerializeField] private Color _shallow;
    [SerializeField, Range(0f, 1f)] private float _clarity;
    [SerializeField, Range(0f, 1f)] private float _agitation;

    public bool Enabled => _enabled;
    public Color Deep => _deep;
    public Color Shallow => _shallow;
    public float Clarity => _clarity;
    public float Agitation => _agitation;
}

[CreateAssetMenu(fileName = "NewDrink", menuName = "Sudalcafe/DrinkSO")]
public class CDrinkSO : ScriptableObject
{

    [Tooltip("음료 ID")]
    [SerializeField] private int _id;
    [Tooltip("음료 이름")]
    [SerializeField] private string _name;
    [Tooltip("화면에 표시할 이름. 비워 두면 음료 이름을 사용합니다.")]
    [SerializeField] private string _displayName;
    [Tooltip("음료 설명")]
    [SerializeField][TextArea(1, 5)] private string _description;
    [Tooltip("음료 모델링")]
    [SerializeField] private CDrink _model;
    [InspectorName("완성 색")]
    [Tooltip("전용 모델이 없을 때 완성 컵에 적용합니다. 꺼두면 레시피에 등록된 재료색으로 계산합니다.")]
    [SerializeField] private SFinishedDrinkColor _finishedColor;

    [SerializeField] private Sprite _icon;

    [Tooltip("음료 재료")]
    [SerializeField] private CIngredientSO[] _ingredients;
    [Tooltip("기본 재료 이후에, 이 배열에 적힌 순서대로 넣는 재료")]
    [SerializeField] private CIngredientSO[] _finishingIngredients;

    [SerializeField, Min(0)] private int _sellPrice;

    public int Id => _id;
    public int SellPrice => Mathf.Max(0, _sellPrice);
    public string Name => CLocale.Get($"drink.{_id}.name", _name);
    public string DisplayName => CLocale.Get($"drink.{_id}.displayName",
        !string.IsNullOrWhiteSpace(_displayName) ? _displayName
        : (string.IsNullOrWhiteSpace(_name) ? name : _name));
    public string Description => CLocale.Get($"drink.{_id}.description", _description);
    public CDrink Model => _model;
    public SFinishedDrinkColor FinishedColor => _finishedColor;
    public Sprite Icon => _icon;

    public CIngredientSO[] Ingredients => _ingredients;
    public CIngredientSO[] FinishingIngredients => _finishingIngredients;

    public bool IsMinimumBounce(int bounceCount)
    {
        // Toppings and the final rail catch do not count as reflections.
        int ingredientCount = _ingredients?.Length ?? 0;
        return ingredientCount > 0 && bounceCount >= ingredientCount && bounceCount <= 2 * ingredientCount - 1;
    }

    private static Dictionary<int, CDrinkSO> _drinkDictionary = new Dictionary<int, CDrinkSO>();
    private static readonly HashSet<CIngredientSO> _finishingIngredientSet = new HashSet<CIngredientSO>();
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

    public static bool TryCollectIngredient(List<CIngredientSO> cupIngredients, CIngredientSO ingredient)
    {
        if (ingredient == null) return false;

        if (!CanAddIngredient(cupIngredients, ingredient))
        {
            if (!_finishingIngredientSet.Contains(ingredient)) return false;

            // 완성된 음료의 마지막 토핑을 다시 만나면 추가하지 않습니다.
            // 미완성인 경우에는 잘못 들어간 토핑을 컵에 남깁니다.
            if (cupIngredients.Count > 0 && cupIngredients[cupIngredients.Count - 1] == ingredient)
            {
                CIngredientSO[] finishingIngredients = FindMatch(cupIngredients)?.FinishingIngredients;
                if (finishingIngredients != null && finishingIngredients.Length > 0
                    && finishingIngredients[finishingIngredients.Length - 1] == ingredient)
                    return false;
            }
        }

        cupIngredients.Add(ingredient);
        return true;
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

    internal bool UsesHandTopping(CIngredientSO topping)
        => topping != null && _finishingIngredients?.Length == 1 && _finishingIngredients[0] == topping;

    internal static CDrinkSO FindHandToppingRecipe(IReadOnlyList<CIngredientSO> ingredients, CIngredientSO topping)
    {
        if (ingredients == null || ingredients.Count == 0 || topping == null) return null;
        Build();
        CDrinkSO match = null;
        foreach (CDrinkSO candidate in _drinkDictionary.Values)
        {
            if (!candidate.UsesHandTopping(topping) || candidate._ingredients?.Length != ingredients.Count
                || !candidate.CanMatchRecipe(ingredients)) continue;
            if (match == null || candidate.Id < match.Id) match = candidate;
        }
        return match;
    }

    private bool AvailableMatch(List<CIngredientSO> cupIngredients)
    {
        int basicCount = _ingredients?.Length ?? 0;
        int finishingCount = _finishingIngredients?.Length ?? 0;
        return cupIngredients.Count == basicCount + finishingCount && CanMatchRecipe(cupIngredients);
    }

    private bool CanMatchRecipe(IReadOnlyList<CIngredientSO> cupIngredients, CIngredientSO nextIngredient = null)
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
        _finishingIngredientSet.Clear();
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
            if (drinkSO.FinishingIngredients == null) continue;

            foreach (CIngredientSO ingredient in drinkSO.FinishingIngredients)
            {
                if (ingredient != null) _finishingIngredientSet.Add(ingredient);
            }
        }
        _isBuilded = true;
    }
}
