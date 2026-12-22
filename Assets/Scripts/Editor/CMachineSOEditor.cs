using UnityEditor;

[CustomEditor(typeof(CMachineSO))]
public class CMachineSOEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var data = serializedObject;
        data.Update();

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(data.FindProperty("m_Script"));
        }

        EditorGUILayout.PropertyField(data.FindProperty("_id"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("기본 설정", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(data.FindProperty("_basicName"));
        EditorGUILayout.PropertyField(data.FindProperty("_basicModeling"));
        EditorGUILayout.PropertyField(data.FindProperty("_installationCondition"));
        EditorGUILayout.PropertyField(data.FindProperty("_basicDescription"));
        EditorGUILayout.PropertyField(data.FindProperty("_basicOutput"));
        EditorGUILayout.PropertyField(data.FindProperty("_alternateOutputs"));

        var upgradeAvailable = data.FindProperty("_upgradeAvailable");
        EditorGUILayout.PropertyField(upgradeAvailable);

        if (upgradeAvailable.boolValue)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("강화 설정", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(data.FindProperty("_enhancedName"));
            EditorGUILayout.PropertyField(data.FindProperty("_enhancedModeling"));
            EditorGUILayout.PropertyField(data.FindProperty("_enhancedCondition"));
            EditorGUILayout.PropertyField(data.FindProperty("_enhancedDescription"));
            EditorGUILayout.PropertyField(data.FindProperty("_modeName"));
            EditorGUILayout.PropertyField(data.FindProperty("_enhancedOutput"));
        }

        data.ApplyModifiedProperties();
    }
}
