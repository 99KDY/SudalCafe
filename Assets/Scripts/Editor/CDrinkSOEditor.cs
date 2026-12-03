using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

[CustomEditor(typeof(CDrinkSO))]
public class CDrinkSOEditor : Editor
{
    private ReorderableList _ingredients;
    private ReorderableList _finishingIngredients;

    private void OnEnable()
    {
        _ingredients = CreateIngredientList("_ingredients");
        _finishingIngredients = CreateIngredientList("_finishingIngredients");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        }

        DrawPropertiesExcluding(serializedObject, "m_Script", "_ingredients", "_finishingIngredients");
        _ingredients.DoLayoutList();
        _finishingIngredients.DoLayoutList();

        serializedObject.ApplyModifiedProperties();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("배합 예시", EditorStyles.boldLabel);

        var drink = (CDrinkSO)target;
        int ingredientCount = CountAssigned(drink.Ingredients);
        int finishingCount = CountAssigned(drink.FinishingIngredients);
        const float toppingGap = 4f;
        float toppingHeight = Mathf.Min(finishingCount * 10f, 30f);
        float toppingSpace = finishingCount > 0 ? toppingHeight + toppingGap : 0f;
        Rect preview = EditorGUILayout.GetControlRect(false, 112f + toppingSpace);
        preview.yMin += toppingSpace;
        float cupWidth = Mathf.Min(104f, preview.width - 24f);
        if (cupWidth <= 4f)
        {
            return;
        }

        Color outline = EditorGUIUtility.isProSkin
            ? new Color32(166, 166, 166, 255)
            : new Color32(82, 82, 82, 255);
        Color inside = EditorGUIUtility.isProSkin
            ? new Color32(44, 44, 44, 255)
            : new Color32(226, 226, 226, 255);

        Rect cup = new Rect(preview.center.x - (cupWidth + 14f) * 0.5f,
            preview.y + 4f, cupWidth, preview.height - 8f);
        Rect handle = new Rect(cup.xMax - 2f, cup.y + 24f, 16f, 39f);
        EditorGUI.DrawRect(handle, outline);
        EditorGUI.DrawRect(new Rect(handle.x + 2f, handle.y + 2f,
            handle.width - 4f, handle.height - 4f), inside);

        Rect cupInside = new Rect(cup.x + 2f, cup.y + 2f, cup.width - 4f, cup.height - 4f);
        EditorGUI.DrawRect(cup, outline);
        EditorGUI.DrawRect(cupInside, inside);

        if (ingredientCount == 0 && finishingCount == 0)
        {
            EditorGUI.LabelField(cupInside, "빈 컵", EditorStyles.centeredGreyMiniLabel);
            return;
        }

        if (ingredientCount > 0)
        {
            const float headspace = 10f;
            Rect fill = new Rect(cupInside.x, cupInside.y + headspace,
                cupInside.width, cupInside.height - headspace);
            DrawLayers(fill, fill.height / ingredientCount, drink.Ingredients);
        }

        if (finishingCount > 0)
        {
            Rect topping = new Rect(cup.x + cup.width * 0.15f,
                cup.y - toppingGap - toppingHeight, cup.width * 0.7f, toppingHeight);
            DrawLayers(topping, toppingHeight / finishingCount, drink.FinishingIngredients);
        }
    }

    private ReorderableList CreateIngredientList(string propertyName)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        var list = new ReorderableList(serializedObject, property, true, true, true, true);
        list.drawHeaderCallback = rect =>
        {
            HandleIngredientDrop(rect, list.serializedProperty);
            EditorGUI.LabelField(rect, new GUIContent(property.displayName, property.tooltip));
        };
        list.drawElementCallback = (rect, index, isActive, isFocused) =>
        {
            SerializedProperty element = list.serializedProperty.GetArrayElementAtIndex(index);
            var ingredient = element.objectReferenceValue as CIngredientSO;
            string label = ingredient == null ? $"재료 {index + 1}" : GetIngredientName(ingredient);

            rect.y += 1f;
            rect.height = EditorGUIUtility.singleLineHeight;
            EditorGUI.PropertyField(rect, element, new GUIContent(label));
        };

        return list;
    }

    private static void HandleIngredientDrop(Rect rect, SerializedProperty ingredients)
    {
        Event current = Event.current;
        if ((current.type != EventType.DragUpdated && current.type != EventType.DragPerform)
            || !rect.Contains(current.mousePosition))
        {
            return;
        }

        Object[] draggedObjects = DragAndDrop.objectReferences;
        if (!System.Array.Exists(draggedObjects, item => item is CIngredientSO))
        {
            return;
        }

        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

        if (current.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();

            foreach (Object item in draggedObjects)
            {
                if (item is CIngredientSO ingredient)
                {
                    int index = ingredients.arraySize;
                    ingredients.arraySize++;
                    ingredients.GetArrayElementAtIndex(index).objectReferenceValue = ingredient;
                }
            }
        }

        current.Use();
    }

    private static string GetIngredientName(CIngredientSO ingredient)
    {
        return string.IsNullOrWhiteSpace(ingredient.Name) ? ingredient.name : ingredient.Name;
    }

    private static int CountAssigned(CIngredientSO[] ingredients)
    {
        int count = 0;
        if (ingredients == null)
        {
            return count;
        }

        foreach (CIngredientSO ingredient in ingredients)
        {
            if (ingredient != null)
            {
                count++;
            }
        }

        return count;
    }

    private static void DrawLayers(Rect fill, float height, CIngredientSO[] ingredients)
    {
        int layerIndex = 0;
        foreach (CIngredientSO ingredient in ingredients)
        {
            if (ingredient == null)
            {
                continue;
            }

            float top = fill.yMax - (layerIndex + 1) * height;
            Rect layer = new Rect(fill.x, top, fill.width, height);
            EditorGUI.DrawRect(layer, ingredient.Color);
            GUI.Label(layer, new GUIContent(string.Empty, GetIngredientName(ingredient)), GUIStyle.none);
            layerIndex++;
        }
    }
}
