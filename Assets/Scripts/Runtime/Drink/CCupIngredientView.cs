using System.Collections.Generic;
using UnityEngine;

// 테스트용: 현재 실린더 컵에 들어간 재료를 색 띠로 표시합니다.
[RequireComponent(typeof(CDrinkMaker), typeof(MeshFilter), typeof(MeshRenderer))]
public class CCupIngredientView : MonoBehaviour
{
    private static readonly int LayerPaletteId = Shader.PropertyToID("_LayerPalette");
    private static readonly int PaletteWidthId = Shader.PropertyToID("_PaletteWidth");
    private static readonly int LayerCountId = Shader.PropertyToID("_LayerCount");
    private static readonly int CupBottomId = Shader.PropertyToID("_CupBottom");
    private static readonly int CupInverseHeightId = Shader.PropertyToID("_CupInverseHeight");

    private CDrinkMaker _drinkMaker;
    private MeshRenderer _cupRenderer;
    private MaterialPropertyBlock _properties;
    private Texture2D _palette;
    private float _cupBottom;
    private float _cupInverseHeight;

    private void Awake()
    {
        Mesh mesh = GetComponent<MeshFilter>().sharedMesh;
        if (mesh == null || mesh.bounds.size.y <= 0f)
        {
            enabled = false;
            return;
        }

        _drinkMaker = GetComponent<CDrinkMaker>();
        _cupRenderer = GetComponent<MeshRenderer>();
        _properties = new MaterialPropertyBlock();
        _cupBottom = mesh.bounds.min.y;
        _cupInverseHeight = 1f / mesh.bounds.size.y;
    }

    private void OnEnable()
    {
        _drinkMaker.IngredientsChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (_drinkMaker != null)
        {
            _drinkMaker.IngredientsChanged -= Refresh;
        }
    }

    private void OnDestroy()
    {
        if (_palette != null)
        {
            Destroy(_palette);
        }
    }

    private void Refresh()
    {
        IReadOnlyList<CIngredientSO> ingredients = _drinkMaker.Ingredients;
        _cupRenderer.GetPropertyBlock(_properties);
        _properties.SetFloat(CupBottomId, _cupBottom);
        _properties.SetFloat(CupInverseHeightId, _cupInverseHeight);
        _properties.SetFloat(LayerCountId, ingredients.Count);

        if (ingredients.Count > 0)
        {
            UpdatePalette(ingredients);
            _properties.SetTexture(LayerPaletteId, _palette);
            _properties.SetFloat(PaletteWidthId, _palette.width);
        }

        _cupRenderer.SetPropertyBlock(_properties);
    }

    private void UpdatePalette(IReadOnlyList<CIngredientSO> ingredients)
    {
        if (_palette == null || _palette.width < ingredients.Count)
        {
            if (_palette != null)
            {
                Destroy(_palette);
            }

            int width = Mathf.NextPowerOfTwo(Mathf.Max(16, ingredients.Count));
            _palette = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                name = "Cup Ingredient Palette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        for (int i = 0; i < ingredients.Count; i++)
        {
            _palette.SetPixel(i, 0, ingredients[i].Color);
        }

        _palette.Apply(false, false);
    }
}
