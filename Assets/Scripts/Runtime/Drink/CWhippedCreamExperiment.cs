using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CWhippedCreamExperiment : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, ICancelHandler
{
    [SerializeField] private CFinishedDrinkTray _tray;
    [SerializeField] private CShootingManager _shooting;
    [SerializeField] private CMachineSO _whipMachine;
    [System.Serializable]
    private struct WhippedRecipe
    {
        public CDrinkSO BaseDrink;
        public CDrinkSO FinishedDrink;
    }

    [SerializeField] private WhippedRecipe[] _recipes = System.Array.Empty<WhippedRecipe>();
    private System.Func<CDrinkSO, CDrinkSO> _resolveTopping;

    private RawImage _source;
    private TextMeshProUGUI _sourceLabel;
    private RawImage _ghost;
    private int? _pointerId;

    public bool IsDragging => _pointerId.HasValue;
    public bool CanUseHandWhip => CanUseWhip;
    public CIngredientSO HandWhipIngredient => Whip;
    private CIngredientSO Whip => _whipMachine != null ? _whipMachine.BasicOutput : null;

    private bool CanUseWhip
    {
        get
        {
            CGameManager manager = CGameManager.Instance;
            return enabled && Whip != null && _recipes.Length > 0
                && manager != null && manager.IsWhippedCreamUnlocked;
        }
    }

    public bool CanFinishRecipe(CDrinkSO drink)
    {
        var toppings = drink.FinishingIngredients;
        if (Whip == null || toppings == null || System.Array.IndexOf(toppings, Whip) < 0) return true;
        if (!CanUseWhip) return false;
        foreach (WhippedRecipe recipe in _recipes)
            if (recipe.FinishedDrink == drink && MatchesHandFinish(recipe)) return true;
        return false;
    }

    private CDrinkSO FindWhippedDrink(CDrinkSO baseDrink)
    {
        if (baseDrink == null) return null;
        foreach (WhippedRecipe recipe in _recipes)
            if (recipe.BaseDrink == baseDrink && MatchesHandFinish(recipe)) return recipe.FinishedDrink;
        return null;
    }

    private bool MatchesHandFinish(WhippedRecipe pair)
    {
        if (pair.BaseDrink == null || pair.FinishedDrink == null
            || (pair.BaseDrink.FinishingIngredients?.Length ?? 0) != 0) return false;

        var toppings = pair.FinishedDrink.FinishingIngredients;
        var from = pair.BaseDrink.Ingredients;
        var to = pair.FinishedDrink.Ingredients;
        if (toppings == null || toppings.Length != 1 || toppings[0] != Whip
            || from == null || to == null || from.Length == 0 || from.Length != to.Length) return false;
        for (int i = 0; i < from.Length; i++)
            if (from[i] == null || from[i] != to[i]) return false;
        return true;
    }

    private void Awake()
    {
        _resolveTopping = FindWhippedDrink;
        var texture = Resources.Load<Texture2D>("Icon/WhippedCreamMachine");
        _source = AddImage("Whipped Cream", (RectTransform)transform, texture, true);
        _source.rectTransform.anchoredPosition = Vector2.up * 13f;
        _source.rectTransform.sizeDelta = new Vector2(88f, 88f);
        var label = new GameObject("Whipped Cream Label", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(transform, false);
        label.rectTransform.sizeDelta = new Vector2(120f, 30f);
        label.rectTransform.anchoredPosition = Vector2.down * 45f;
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 23;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(255, 237, 202, 255);
        label.raycastTarget = false;
        label.text = "휘핑";
        label.outlineColor = new Color32(54, 36, 23, 230);
        label.outlineWidth = 0.15f;
        _sourceLabel = label;
        _ghost = AddImage("Whipped Cream Drag", (RectTransform)transform.parent, texture, false);
        _ghost.rectTransform.sizeDelta = new Vector2(68f, 68f);
        _ghost.gameObject.SetActive(false);
        RefreshSourceVisibility();
    }

    private void OnEnable() => RefreshSourceVisibility();

    private void Update() => RefreshSourceVisibility();

    private void RefreshSourceVisibility()
    {
        if (_source == null || _sourceLabel == null) return;

        bool show = CanUseWhip && CGameManager.Instance.BusinessState == EBusinessState.Open;
        if (!show && IsDragging) CancelDrag();
        if (_source.gameObject.activeSelf != show) _source.gameObject.SetActive(show);
        if (_sourceLabel.gameObject.activeSelf != show) _sourceLabel.gameObject.SetActive(show);
    }

    public bool TryGetSourcePoint(out Vector2 point)
    {
        point = default;
        if (!isActiveAndEnabled || !CanUseWhip || _source == null || !_source.gameObject.activeInHierarchy)
            return false;

        RectTransform rect = _source.rectTransform;
        point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        return true;
    }

    public bool IsOverSource(Vector2 point) => isActiveAndEnabled && CanUseWhip
        && _source != null && _source.gameObject.activeInHierarchy
        && RectTransformUtility.RectangleContainsScreenPoint(_source.rectTransform, point);

    public void OnBeginDrag(PointerEventData e)
    {
        if (IsDragging || e.button != PointerEventData.InputButton.Left || !CanUseWhip
            || !IsOverSource(e.pressPosition) || _tray == null || _shooting == null || !_shooting.CanPlaceMachine
            || CAudioSettingsUI.BlocksGameplayInput || CCafeRecipeBookUI.BlocksGameplayInput
            || CGameManager.Instance.BusinessState != EBusinessState.Open) return;

        _pointerId = e.pointerId;
        _ghost.gameObject.SetActive(true);
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (_pointerId != e.pointerId) return;
        var parent = (RectTransform)_ghost.transform.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, null, out Vector2 point))
            _ghost.rectTransform.anchoredPosition = point - parent.rect.center;
        _tray.HighlightHandToppingSlots(_resolveTopping, e.position);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (_pointerId != e.pointerId) return;
        if (CanUseWhip && !CAudioSettingsUI.BlocksGameplayInput)
            _tray.TryApplyHandTopping(e.position, _resolveTopping);
        CancelDrag();
    }

    public void OnCancel(BaseEventData e) => CancelDrag();

    public void CancelDrag()
    {
        if (!IsDragging) return;
        _pointerId = null;
        _ghost.gameObject.SetActive(false);
        _tray.ClearHandToppingHighlight();
    }

    private void OnDisable() => CancelDrag();
    private void OnDestroy() { if (_ghost != null) Destroy(_ghost.gameObject); }

    private static RawImage AddImage(string objectName, RectTransform parent, Texture texture, bool raycast)
    {
        var image = new GameObject(objectName, typeof(RawImage)).GetComponent<RawImage>();
        image.rectTransform.SetParent(parent, false);
        image.texture = texture;
        image.raycastTarget = raycast;
        return image;
    }
}
