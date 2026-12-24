using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class CFriendAffinityDebugWindow : EditorWindow
{
    private CCustomerSO[] _friends;
    private Vector2 _scroll;

    [MenuItem("Tools/SudalCafe/Friend Affinity Debug")]
    private static void Open()
    {
        GetWindow<CFriendAffinityDebugWindow>("\uce5c\uad6c \ud638\uac10\ub3c4").Show();
    }

    private void OnEnable()
    {
        minSize = new Vector2(360f, 380f);
        LoadFriends();
    }

    private void OnProjectChange() => LoadFriends();

    private void OnInspectorUpdate() => Repaint();

    private void LoadFriends()
    {
        _friends = Resources.LoadAll<CCustomerSO>("SODatas/CustomerSO")
            .Where(friend => friend != null && friend.IsSpecialCustomer && friend.CustomerID > 0)
            .OrderBy(friend => friend.CustomerID)
            .ToArray();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("\uce5c\uad6c\ubcc4 \ud638\uac10\ub3c4", EditorStyles.boldLabel);
        CGameManager manager = CGameManager.Instance;
        bool ready = EditorApplication.isPlaying && manager != null && manager.CanAdjustFriendAffinityForDebug;
        EditorGUILayout.HelpBox(ready
            ? "\uc120\ud0dd\ud55c \uce5c\uad6c\uc758 \ud638\uac10\ub3c4\ub9cc \ucd5c\ub300\uce58\ub85c \uc124\uc815\ud569\ub2c8\ub2e4. \ubc84\ud2bc\uc744 \ub204\ub974\uba74 \uc774\ubc88 \ud14c\uc2a4\ud2b8 \uc138\uc158\uc758 \uc800\uc7a5\uc774 \ube44\ud65c\uc131\ud654\ub429\ub2c8\ub2e4."
            : "Play Mode\uc5d0\uc11c \uac8c\uc784\uc744 \uc2dc\uc791\ud558\uba74 \ubc84\ud2bc\uc744 \uc0ac\uc6a9\ud560 \uc218 \uc788\uc2b5\ub2c8\ub2e4.", MessageType.Info);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        if (_friends == null) LoadFriends();
        foreach (CCustomerSO friend in _friends)
        {
            if (friend == null) continue;
            double affinity = ready ? manager.GetFriendAffinityForDebug(friend.CustomerID) : 0;
            bool maxed = ready && affinity >= friend.RequiredAffinity;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(friend.KoreanName, GUILayout.Width(76f));
                Rect bar = GUILayoutUtility.GetRect(70f, 20f, GUILayout.ExpandWidth(true));
                float ratio = friend.RequiredAffinity <= 0 ? 1f : Mathf.Clamp01((float)(affinity / friend.RequiredAffinity));
                EditorGUI.ProgressBar(bar, ready ? ratio : 0f,
                    ready ? $"{affinity:0.#} / {friend.RequiredAffinity}" : $"- / {friend.RequiredAffinity}");
                using (new EditorGUI.DisabledScope(!ready))
                    if (GUILayout.Button(maxed ? "\ubc29\ubb38 \uc608\uc57d" : "\ucd5c\ub300\ub85c", GUILayout.Width(74f), GUILayout.Height(20f)))
                        manager.TryMaxFriendAffinityForDebug(friend);
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.LabelField("\ubc84\ud2bc\uc744 \ub204\ub974\uba74 \ub2e4\uc74c \uc601\uc5c5\uc5d0 \ubc14\ub85c \ubc29\ubb38\ud569\ub2c8\ub2e4. \ub2e8\uace8\u00b7\ud574\uae08\uc740 \uae30\uc874 \uac00\uad6c\uc640 \ub300\ud654 \uc870\uac74\uc744 \ub530\ub985\ub2c8\ub2e4.", EditorStyles.wordWrappedMiniLabel);
    }
}
