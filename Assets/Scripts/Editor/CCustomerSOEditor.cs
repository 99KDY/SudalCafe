using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CCustomerSO))]
[CanEditMultipleObjects]
public class CCustomerSOEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var data = serializedObject;
        data.Update();

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(data.FindProperty("m_Script"));
        }

        DrawPropertiesExcluding(data, "m_Script", "_requiredAffinity", "_firstAfterHoursDialogue", "_repeatAfterHoursDialogue",
            "_regularCustomerReward", "_unlockContent", "_preferredFurnitureId", "_lingeringDialogue", "_lingeringDialogueOptions",
            "_affinityReachedDialogue", "_regularFirstDialogue", "_firstPerformanceDialogue", "_regularRepeatDialogue");

        var isSpecialCustomer = data.FindProperty("_isSpecialCustomer");
        if (!isSpecialCustomer.hasMultipleDifferentValues && isSpecialCustomer.boolValue)
        {
            EditorGUILayout.PropertyField(data.FindProperty("_requiredAffinity"));
            EditorGUILayout.PropertyField(data.FindProperty("_preferredFurnitureId"), new GUIContent("선호 가구 ID", "예: bookshelf, piano"));
            var furniture = data.FindProperty("_preferredFurnitureId");
            if (furniture.hasMultipleDifferentValues || string.IsNullOrWhiteSpace(furniture.stringValue))
            {
                EditorGUILayout.PropertyField(data.FindProperty("_firstAfterHoursDialogue"));
                EditorGUILayout.PropertyField(data.FindProperty("_repeatAfterHoursDialogue"));
            }
            EditorGUILayout.PropertyField(data.FindProperty("_unlockContent"), new GUIContent("해금 콘텐츠", "최대 호감도 및 선호 가구 설치 후 단골 첫 대화 완료 시 해금"));
            EditorGUILayout.PropertyField(data.FindProperty("_regularCustomerReward"), new GUIContent("단골 추가 보상", "서빙 알바를 맡을 친구 한 명만 ServeRegularOrders로 지정합니다."));
            EditorGUILayout.PropertyField(data.FindProperty("_lingeringDialogue"), new GUIContent("낮은 호감도 (무작위)"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_lingeringDialogueOptions"), new GUIContent("낮은 호감도 후보 (음료 조건)"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_affinityReachedDialogue"), new GUIContent("가구 요청 (순서대로)"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_regularFirstDialogue"), new GUIContent("단골 첫 대화 (순서대로)"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_firstPerformanceDialogue"), new GUIContent("첫 연주 후 대사 (순서대로)"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_regularRepeatDialogue"), new GUIContent("단골 반복 대사 (무작위)"), true);
        }

        data.ApplyModifiedProperties();
    }
}
