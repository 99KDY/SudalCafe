using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public sealed class CTutorialDialogueWindow : EditorWindow
{
    private const string AssetPath = "Assets/Resources/Dialogue/YeoulOpening.json";
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

    private JObject _dialogue;
    private string _loadedText;
    private string _newKey = "";
    private string _error;
    private Vector2 _scroll;

    private static string FilePath => Path.Combine(Path.GetDirectoryName(Application.dataPath), AssetPath);

    [MenuItem("Tools/SudalCafe/TutorialDialogue")]
    private static void Open()
    {
        GetWindow<CTutorialDialogueWindow>("TutorialDialogue").Show();
    }

    private void OnEnable()
    {
        minSize = new Vector2(420, 300);
        saveChangesMessage = "저장하지 않은 튜토리얼 대사가 있습니다.";
        Reload();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("여울 튜토리얼 대사", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("YeoulOpening.json", EditorStyles.miniLabel);
        if (!string.IsNullOrEmpty(_error))
            EditorGUILayout.HelpBox(_error, MessageType.Error);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(_dialogue == null || !hasUnsavedChanges))
                if (GUILayout.Button("저장")) SaveChanges();

            if (GUILayout.Button("다시 불러오기") &&
                (!hasUnsavedChanges || EditorUtility.DisplayDialog(
                    "다시 불러오기", "저장하지 않은 변경을 버릴까요?", "다시 불러오기", "취소")))
                Reload();
        }

        if (_dialogue == null) return;

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (JProperty entry in _dialogue.Properties())
        {
            EditorGUILayout.LabelField(entry.Name, EditorStyles.boldLabel);
            if (entry.Value.Type != JTokenType.String)
            {
                EditorGUILayout.LabelField("텍스트가 아닌 값은 그대로 유지됩니다.", EditorStyles.miniLabel);
                continue;
            }

            string oldValue = entry.Value.Value<string>();
            string newValue = EditorGUILayout.TextArea(oldValue, GUILayout.MinHeight(46f));
            if (newValue != oldValue)
            {
                entry.Value = newValue;
                hasUnsavedChanges = true;
            }
            EditorGUILayout.Space(6f);
        }
        EditorGUILayout.EndScrollView();

        using (new EditorGUILayout.HorizontalScope())
        {
            _newKey = EditorGUILayout.TextField("새 대사 키", _newKey);
            string key = _newKey.Trim();
            using (new EditorGUI.DisabledScope(key.Length == 0 || _dialogue.Property(key) != null))
                if (GUILayout.Button("추가", GUILayout.Width(70)))
                {
                    _dialogue.Add(key, "");
                    _newKey = "";
                    hasUnsavedChanges = true;
                    GUI.FocusControl(null);
                }
        }
        EditorGUILayout.HelpBox("새 키를 추가해도 게임에 자동으로 표시되지는 않습니다. 대사를 사용할 튜토리얼 단계에 연결해야 합니다.", MessageType.Info);
    }

    private void Reload()
    {
        try
        {
            string text = File.ReadAllText(FilePath, Utf8);
            using (var input = new StringReader(text))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
            {
                var dialogue = JObject.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (reader.Read()) throw new JsonReaderException("JSON 객체 뒤에 예상하지 못한 내용이 있습니다.");
                _dialogue = dialogue;
            }
            _loadedText = text;
            _error = null;
            hasUnsavedChanges = false;
        }
        catch (Exception e)
        {
            _dialogue = null;
            _error = "불러오지 못했습니다: " + e.Message;
            hasUnsavedChanges = false;
        }
    }

    public override void SaveChanges()
    {
        if (_dialogue == null || !hasUnsavedChanges) return;

        try
        {
            string path = FilePath;
            if (File.ReadAllText(path, Utf8) != _loadedText)
            {
                _error = "파일이 외부에서 변경됐습니다. 덮어쓰지 않았습니다.";
                return;
            }

            // Keep JSON order, line endings and UTF-8 text. Replace only after writing succeeds.
            string newline = _loadedText.Contains("\r\n") ? "\r\n" : "\n";
            string text;
            using (var output = new StringWriter { NewLine = newline })
            using (var writer = new JsonTextWriter(output) { Formatting = Formatting.Indented })
            {
                _dialogue.WriteTo(writer);
                writer.Flush();
                text = output.ToString();
            }
            if (_loadedText.EndsWith("\n", StringComparison.Ordinal)) text += newline;

            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, Utf8);
                File.Replace(temp, path, null);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }

            _loadedText = text;
            _error = null;
            base.SaveChanges();
            AssetDatabase.ImportAsset(AssetPath);
        }
        catch (Exception e)
        {
            _error = "저장하지 못했습니다: " + e.Message;
        }
    }
}
