using UnityEditor;
using UnityEngine;

public class LinearPigmentDrawer : MaterialPropertyDrawer
{
    public override void OnGUI(Rect position, MaterialProperty property, GUIContent label, MaterialEditor editor)
    {
        Vector4 pigment = property.vectorValue;
        // 저장된 값은 선형 RGB라 색상 선택기에서 보여줄 때만 감마로 바꿈
        Color displayColor = new Color(pigment.x, pigment.y, pigment.z).gamma;

        bool previousMixedValue = EditorGUI.showMixedValue;
        EditorGUI.showMixedValue = property.hasMixedValue;
        EditorGUI.BeginChangeCheck();
        Color selectedColor = EditorGUI.ColorField(position, label, displayColor, true, false, false);
        bool changed = EditorGUI.EndChangeCheck();
        EditorGUI.showMixedValue = previousMixedValue;

        if (changed)
        {
            // 색을 바꿨을 때만 선형 RGB로 돌려서 저장
            Color linearColor = selectedColor.linear;
            property.vectorValue = new Vector4(linearColor.r, linearColor.g, linearColor.b, pigment.w);
        }
    }
}
