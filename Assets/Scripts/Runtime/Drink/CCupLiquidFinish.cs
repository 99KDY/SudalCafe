using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CDrinkMaker), typeof(MeshRenderer))]
public class CCupLiquidFinish : MonoBehaviour
{
    private const float _MIN_TRAVEL_SQR = 0.00000001f;

    [SerializeField] private Transform _cupVisual;
    [SerializeField] private CIngredientSO _espresso;

    private static readonly int LayerCountId = Shader.PropertyToID("_LayerCount");
    private static readonly int DrinkStateId = Shader.PropertyToID("_DrinkState");
    private static readonly int DrinkDeepId = Shader.PropertyToID("_DrinkDeep");
    private static readonly int DrinkShallowId = Shader.PropertyToID("_DrinkShallow");
    private static readonly int ImpactDirId = Shader.PropertyToID("_ImpactDir");
    private static readonly int WaveClockId = Shader.PropertyToID("_WaveClock");

    private CDrinkMaker _maker;
    private MeshRenderer _surface;
    private MaterialPropertyBlock _properties;
    private float _fill;
    private float _targetFill;
    private float _impactAge;
    private Vector3 _lastPosition;
    private Vector3 _lastTravel;
    private Vector2 _impactDir;
    private Color _deep;
    private Color _shallow;
    private float _clarity;
    private float _agitation;

    private void Awake()
    {
        _maker = GetComponent<CDrinkMaker>();
        _surface = GetComponent<MeshRenderer>();
        _properties = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        _lastPosition = transform.position;
        _lastTravel = Vector3.zero;
        _impactDir = Vector2.right;

        _maker.IngredientsChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        _maker.IngredientsChanged -= Refresh;
    }

    private void Refresh()
    {
        IReadOnlyList<CIngredientSO> ingredients = _maker.Ingredients;
        int count = ingredients.Count;

        if (count == 0)
        {
            _targetFill = _fill = 0f;
            _impactAge = 10f;
            _lastTravel = Vector3.zero;
            _lastPosition = transform.position;

            _surface.GetPropertyBlock(_properties);
            _properties.SetVector(DrinkStateId, new Vector4(0f, _impactAge, 0f, 0f));
            _surface.SetPropertyBlock(_properties);

            return;
        }

        CIngredientSO last = ingredients[count - 1];

        CDrinkSO drink = _maker.CurrentDrink;
        if (drink == null)
        {
            GetBaseLiquidColors(last.Color.linear, out _deep, out _shallow, out _clarity, out _agitation);
        }
        else
        {
            GetFinishedRecipeColors(drink, out _deep, out _shallow, out _clarity, out _agitation);
        }

        _targetFill = GetIngredientFill(count, last);

        Impact(transform.position - _lastPosition);
    }

    private static void GetFinishedRecipeColors(CDrinkSO drink, out Color deep, out Color shallow,
        out float clarity, out float agitation)
    {
        SFinishedDrinkColor color = drink.FinishedColor;
        if (color.Enabled)
        {
            deep = color.Deep.linear;
            shallow = color.Shallow.linear;
            clarity = color.Clarity;
            agitation = color.Agitation;
            return;
        }

        Color total = Color.clear;
        int count = 0;
        AddRecipeColors(drink.Ingredients, ref total, ref count);
        AddRecipeColors(drink.FinishingIngredients, ref total, ref count);
        GetBaseLiquidColors(count > 0 ? total / count : Color.white, out deep, out shallow, out clarity, out agitation);
    }

    private static void AddRecipeColors(CIngredientSO[] ingredients, ref Color total, ref int count)
    {
        if (ingredients == null) return;
        foreach (CIngredientSO ingredient in ingredients)
        {
            if (ingredient == null) continue;
            total += ingredient.Color.linear;
            count++;
        }
    }

    private static void GetBaseLiquidColors(Color color, out Color deep, out Color shallow,
        out float clarity, out float agitation)
    {
        deep = color;
        shallow = Color.Lerp(deep, Color.white, 0.25f);
        clarity = 0.3f;
        agitation = 0.6f;
    }

    private static float GetRecipeFill(int count) => Mathf.Min(0.95f, 0.89f + (count - 2) * 0.04f);

    private float GetIngredientFill(int count, CIngredientSO last)
        => count == 1 ? (last == _espresso ? 0.27f : 0.53f) : GetRecipeFill(count);

    private void Impact(Vector3 travel)
    {
        if (travel.sqrMagnitude > _MIN_TRAVEL_SQR && _cupVisual != null)
        {
            float right = Vector3.Dot(travel, _cupVisual.right);
            float forward = Vector3.Dot(travel, _cupVisual.forward);
            _impactDir = new Vector2(right, forward).normalized;
        }

        _impactAge = 0f;
    }

    private void LateUpdate()
    {
        Vector3 travel = transform.position - _lastPosition;
        _lastPosition = transform.position;

        if (travel.sqrMagnitude > _MIN_TRAVEL_SQR)
        {
            Vector3 direction = travel.normalized;

            if (_targetFill > 0f && _lastTravel.sqrMagnitude > 0f && Vector3.Dot(direction, _lastTravel) < 0.98f)
            {
                Impact(_lastTravel);
            }

            _lastTravel = direction;
        }

        if (_targetFill <= 0f) return;

        float dt = Time.deltaTime;
        _fill = Mathf.Lerp(_targetFill, _fill, Mathf.Exp(-8f * dt));
        _impactAge = Mathf.Min(10f, _impactAge + dt);

        _surface.GetPropertyBlock(_properties);
        SetAppearance(_fill, _impactAge);
        _surface.SetPropertyBlock(_properties);
    }

    public void CopySettledAppearance(MeshRenderer display)
    {
        _surface.GetPropertyBlock(_properties);
        _properties.SetFloat(LayerCountId, _maker.Ingredients.Count);
        SetAppearance(_targetFill, 10f);
        display.SetPropertyBlock(_properties);
    }

    public void CopyFinishedRecipeAppearance(MeshRenderer display, CDrinkSO drink)
    {
        display.GetPropertyBlock(_properties);
        int count = (drink.Ingredients?.Length ?? 0) + (drink.FinishingIngredients?.Length ?? 0);
        GetFinishedRecipeColors(drink, out Color deep, out Color shallow, out float clarity, out float agitation);
        float fill = GetRecipeFill(count);
        _properties.SetFloat(LayerCountId, count);
        _properties.SetVector(DrinkDeepId, deep);
        _properties.SetVector(DrinkShallowId, shallow);
        _properties.SetVector(DrinkStateId, new Vector4(fill, 10f, clarity, agitation));
        _properties.SetFloat(WaveClockId, CWorkstationFinish.CurrentWaveClock);
        display.SetPropertyBlock(_properties);
    }

    private void SetAppearance(float fill, float impactAge)
    {
        _properties.SetVector(DrinkDeepId, _deep);
        _properties.SetVector(DrinkShallowId, _shallow);
        _properties.SetVector(DrinkStateId, new Vector4(fill, impactAge, _clarity, _agitation));
        _properties.SetVector(ImpactDirId, _impactDir);
        _properties.SetFloat(WaveClockId, CWorkstationFinish.CurrentWaveClock);
    }
}
