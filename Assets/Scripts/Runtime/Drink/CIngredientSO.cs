using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewIngredient", menuName = "Sudalcafe/IngredientSO")]
public class CIngredientSO : ScriptableObject
{
    [Tooltip("재료 ID")]
    [SerializeField] private int _id;
    [Tooltip("재료 이름")]
    [SerializeField] private string _name;
    [Tooltip("재료 설명")]
    [SerializeField][TextArea(1, 5)] private string _description;
    [Tooltip("재료 색상")]
    [SerializeField] private Color _color;

    [SerializeField, Min(0)] private int _unitCost;

    public int Id => _id;
    public int UnitCost => Mathf.Max(0, _unitCost);
    public string Name => CLocale.Get($"ingredient.{_id}.name", _name);
    public string Description => CLocale.Get($"ingredient.{_id}.description", _description);
    public Color Color => _color;

    private static Dictionary<int, CIngredientSO> _ingredientDictionary = new Dictionary<int, CIngredientSO>();
    private static bool _isBuilded = false;

    public static void Build(bool force = false)
    {
        if (force || !_isBuilded) BuildInternal();
    }

    private static void BuildInternal()
    {
        _ingredientDictionary.Clear();
        CIngredientSO[] ingredientSOList = Resources.LoadAll<CIngredientSO>("SODatas/IngredientSO");
        for (int i = 0; i < ingredientSOList.Length; i++)
        {
            CIngredientSO ingredientSO = ingredientSOList[i];
            if (_ingredientDictionary.ContainsKey(ingredientSO.Id))
            {
                Debug.LogError($"중복된 재료 ID: {ingredientSO.Id}");
                continue;
            }
            _ingredientDictionary.Add(ingredientSO.Id, ingredientSO);
        }
        _isBuilded = true;
    }
}