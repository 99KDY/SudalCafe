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
            "_regularCustomerReward");

        var isSpecialCustomer = data.FindProperty("_isSpecialCustomer");
        if (!isSpecialCustomer.hasMultipleDifferentValues && isSpecialCustomer.boolValue)
        {
            EditorGUILayout.PropertyField(data.FindProperty("_requiredAffinity"));
            EditorGUILayout.PropertyField(data.FindProperty("_firstAfterHoursDialogue"));
            EditorGUILayout.PropertyField(data.FindProperty("_repeatAfterHoursDialogue"));
            EditorGUILayout.PropertyField(data.FindProperty("_regularCustomerReward"));
        }

        data.ApplyModifiedProperties();
    }
}
