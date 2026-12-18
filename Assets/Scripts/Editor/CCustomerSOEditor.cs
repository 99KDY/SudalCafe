using UnityEditor;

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
            "_regularCustomerReward", "_lingeringDialogue", "_affinityReachedDialogue", "_regularFirstDialogue", "_regularRepeatDialogue");

        var isSpecialCustomer = data.FindProperty("_isSpecialCustomer");
        if (!isSpecialCustomer.hasMultipleDifferentValues && isSpecialCustomer.boolValue)
        {
            EditorGUILayout.PropertyField(data.FindProperty("_requiredAffinity"));
            EditorGUILayout.PropertyField(data.FindProperty("_firstAfterHoursDialogue"));
            EditorGUILayout.PropertyField(data.FindProperty("_repeatAfterHoursDialogue"));
            EditorGUILayout.PropertyField(data.FindProperty("_regularCustomerReward"));
            EditorGUILayout.PropertyField(data.FindProperty("_lingeringDialogue"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_affinityReachedDialogue"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_regularFirstDialogue"), true);
            EditorGUILayout.PropertyField(data.FindProperty("_regularRepeatDialogue"), true);
        }

        data.ApplyModifiedProperties();
    }
}
