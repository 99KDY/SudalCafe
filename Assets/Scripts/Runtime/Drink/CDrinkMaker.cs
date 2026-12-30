using System;
using System.Collections.Generic;
using UnityEngine;

public class CDrinkMaker : MonoBehaviour
{
    private const string EmptyCupText = "Cup: empty";
    private readonly List<CIngredientSO> _ingredients = new List<CIngredientSO>();
    private string _ingredientDebugText = EmptyCupText;

    public event Action IngredientsChanged;

    public IReadOnlyList<CIngredientSO> Ingredients => _ingredients;
    public CDrinkSO CurrentDrink { get; private set; }
    public string DebugText { get; private set; } = EmptyCupText;

    public void AddIngredient(CIngredientSO ingredient)
    {
        if (!CDrinkSO.TryCollectIngredient(_ingredients, ingredient))
        {
            return;
        }

        _ingredientDebugText = _ingredients.Count == 1
            ? "Cup: " + ingredient.Name
            : _ingredientDebugText + " > " + ingredient.Name;

        CurrentDrink = CDrinkSO.FindMatch(_ingredients);
        DebugText = _ingredientDebugText;

        if (CurrentDrink != null)
        {
            DebugText += "\nDrink: " + CurrentDrink.DisplayName;
        }

        IngredientsChanged?.Invoke();
    }

    public void ClearIngredients()
    {
        _ingredients.Clear();
        CurrentDrink = null;
        _ingredientDebugText = EmptyCupText;
        DebugText = EmptyCupText;
        IngredientsChanged?.Invoke();
    }
}
