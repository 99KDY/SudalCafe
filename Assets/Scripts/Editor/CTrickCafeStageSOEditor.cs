using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CTrickCafeStageSO))]
public sealed class CTrickCafeStageSOEditor : Editor
{
    private const string WallPath = "Assets/Resources/Prefabs/TrickCafe/ReflectionWall.prefab";
    private const string SquareWallPath = "Assets/Resources/Prefabs/TrickCafe/ReflectionSquare.prefab";
    private struct MachineMarker
    {
        public Vector2 Position;
        public string Id;
        public string InstalledName;
    }
    private readonly List<MachineMarker> _machineMarkers = new();
    private SerializedProperty _placements;
    private CTrickCafeGimmick _newPrefab;
    private CTrickCafeGimmick[] _catalog;
    private string[] _catalogNames;
    private bool _draggingPortalExit;
    private int _selected = -1;
    private bool _showDetails;
    private Vector2 _grabOffset;

    private void OnEnable()
    {
        _placements = serializedObject.FindProperty("_placements");
        _selected = _placements.arraySize > 0 ? 0 : -1;
        _newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPath)?.GetComponent<CTrickCafeGimmick>();
        RefreshCatalog();
    }

    private static string Category(CTrickCafeGimmick prefab)
    {
        if (prefab is CTrickCafeObstacle o && o.IsCurtain) return "Machine slot";
        if (prefab is CTrickCafeField f && (f.Kind == CTrickCafeField.Mode.Bomb || f.Kind == CTrickCafeField.Mode.FogJar))
            return "During play (pool seed)";
        return "Pool";
    }

    private void RefreshCatalog()
    {
        var list = new List<CTrickCafeGimmick>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/Prefabs/TrickCafe" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid))?.GetComponent<CTrickCafeGimmick>();
            if (prefab != null) list.Add(prefab);
        }
        list.Sort((a, b) => string.CompareOrdinal(Category(a) + a.name, Category(b) + b.name));
        _catalog = list.ToArray();
        _catalogNames = new string[_catalog.Length];
        for (int i = 0; i < _catalog.Length; i++) _catalogNames[i] = Category(_catalog[i]) + " / " + _catalog[i].name;
    }

    private static bool IsCurtain(CTrickCafeGimmick prefab) => prefab is CTrickCafeObstacle o && o.IsCurtain;
    private static bool IsPortal(CTrickCafeGimmick prefab) => prefab is CTrickCafeObstacle o && o.IsPortal;
    private static bool IsBomb(CTrickCafeGimmick prefab) => prefab is CTrickCafeField f && f.Kind == CTrickCafeField.Mode.Bomb;

    private int BombCount()
    {
        int count = 0;
        for (int i = 0; i < _placements.arraySize; i++)
            if (IsBomb(_placements.GetArrayElementAtIndex(i).FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick)) count++;
        return count;
    }

    private HashSet<string> UsedCurtainSlots(int except = -1)
    {
        var result = new HashSet<string>();
        for (int i = 0; i < _placements.arraySize; i++)
        {
            if (i == except) continue;
            var p = _placements.GetArrayElementAtIndex(i);
            if (IsCurtain(p.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick))
                result.Add(p.FindPropertyRelative("_curtainSlotId").stringValue);
        }
        return result;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        _showDetails = EditorGUILayout.Foldout(_showDetails, "Stage details (ID, goal, preview, unlock)", true);
        if (_showDetails) DrawPropertiesExcluding(serializedObject, "m_Script", "_placements");
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Stage Layout (XZ)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Add a prefab, then drag its footprint on the pool. Edit rotation, durability and coordinates below. Grid: 0.25 m.", MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Long wall"))
            _newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPath)?.GetComponent<CTrickCafeGimmick>();
        if (GUILayout.Button("Square wall"))
            _newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SquareWallPath)?.GetComponent<CTrickCafeGimmick>();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        int catalogIndex = System.Array.IndexOf(_catalog, _newPrefab);
        int next = EditorGUILayout.Popup("Gimmick catalog", catalogIndex, _catalogNames);
        if (next >= 0 && next < _catalog.Length) _newPrefab = _catalog[next];
        if (GUILayout.Button("Refresh", GUILayout.Width(65))) RefreshCatalog();
        EditorGUILayout.EndHorizontal();
        _newPrefab = (CTrickCafeGimmick)EditorGUILayout.ObjectField("Gimmick prefab", _newPrefab, typeof(CTrickCafeGimmick), false);
        bool linked = GetPool(out Rect pool, out float launchX, out float margin);
        if (_newPrefab != null)
        {
            string message = IsCurtain(_newPrefab) ? "Machine slot: choose a machine anchor. The curtain follows that slot, not a free pool position."
                : IsPortal(_newPrefab) ? "Pool: place both the entry and exit, with clearance between them."
                : Category(_newPrefab) == "During play (pool seed)" ? "Pool seed: placed at opening; its timed effect starts or grows during play."
                : "Pool: place inside the water, with clearance from walls, launch line and other gimmicks.";
            EditorGUILayout.HelpBox(message, MessageType.None);
        }
        bool bombLimit = IsBomb(_newPrefab) && BombCount() > 0;
        var usedSlots = UsedCurtainSlots();
        bool curtainLimit = IsCurtain(_newPrefab) && !_machineMarkers.Exists(m => !usedSlots.Contains(m.Id));
        if (bombLimit) EditorGUILayout.HelpBox("One bomb spawn area per stage. Set the simultaneous count inside it.", MessageType.Warning);
        if (curtainLimit) EditorGUILayout.HelpBox("No unused machine slot for another curtain.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(_newPrefab == null || bombLimit || curtainLimit))
        {
            if (GUILayout.Button(IsCurtain(_newPrefab) ? "Add gimmick to machine slot" : "Add gimmick at center")) AddPlacement(_newPrefab);
        }

        if (!linked)
            EditorGUILayout.HelpBox("Open MainBuildScene to preview the exact pool and launch position. Fallback dimensions are preview-only.", MessageType.Warning);
        DrawPool(pool, launchX, margin);
        DrawSelected();
        if (serializedObject.ApplyModifiedProperties()) Repaint();
    }

    private bool GetPool(out Rect pool, out float launchX, out float margin)
    {
        _machineMarkers.Clear();
        pool = new Rect(-1.45f, -1.45f, 2.9f, 2.9f);
        launchX = -1.31f;
        margin = .14f;
        CTrickCafeManager manager = FindObjectOfType<CTrickCafeManager>(true);
        if (manager == null) return false;
        var managerSO = new SerializedObject(manager);
        var root = managerSO.FindProperty("_poolRoot").objectReferenceValue as Transform;
        var shooting = managerSO.FindProperty("_shootingManager").objectReferenceValue as CShootingManager;
        if (root == null || shooting == null || !shooting.TryGetCupCenterBounds(out Rect world, out Vector3 water))
            return false;
        Vector3 min = root.InverseTransformPoint(new Vector3(world.xMin, water.y, world.yMin));
        Vector3 max = root.InverseTransformPoint(new Vector3(world.xMax, water.y, world.yMax));
        pool = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.z, max.z),
            Mathf.Max(min.x, max.x), Mathf.Max(min.z, max.z));
        var shootingSO = new SerializedObject(shooting);
        margin = shootingSO.FindProperty("_cupRadius").floatValue + .02f;
        var cup = shootingSO.FindProperty("_cupCollider").objectReferenceValue as Collider;
        if (cup != null) launchX = root.InverseTransformPoint(cup.transform.position).x;
        foreach (CMachineSlot slot in shooting.MachineSlots)
        {
            if (slot == null) continue;
            var slotSO = new SerializedObject(slot);
            var anchor = slotSO.FindProperty("_machineAnchor").objectReferenceValue as Transform;
            if (anchor == null) continue;
            Vector3 local = root.InverseTransformPoint(anchor.position);
            _machineMarkers.Add(new MachineMarker
            {
                Position = new Vector2(local.x, local.z),
                Id = slot.SlotId,
                InstalledName = slot.HasMachine && slot.MachineData != null ? slot.MachineData.BasicName : null
            });
        }
        return true;
    }

    private void AddPlacement(CTrickCafeGimmick prefab)
    {
        int index = _placements.arraySize++;
        SerializedProperty p = _placements.GetArrayElementAtIndex(index);
        var ids = new HashSet<string>();
        for (int i = 0; i < index; i++)
            ids.Add(_placements.GetArrayElementAtIndex(i).FindPropertyRelative("_placementId").stringValue);
        int suffix = 1;
        string id;
        do { id = "gimmick_" + suffix++; } while (ids.Contains(id));
        p.FindPropertyRelative("_placementId").stringValue = id;
        p.FindPropertyRelative("_prefab").objectReferenceValue = prefab;
        p.FindPropertyRelative("_localXZ").vector2Value = Vector2.zero;
        p.FindPropertyRelative("_rotationY").floatValue = 0;
        p.FindPropertyRelative("_exitLocalXZ").vector2Value = new Vector2(.9f, 0);
        p.FindPropertyRelative("_bidirectionalPortal").boolValue = false;
        string curtainSlot = "";
        if (IsCurtain(prefab) && _machineMarkers.Count > 0)
        {
            // Prefer an installed machine if one is visible in the editing scene.
            var used = UsedCurtainSlots(index);
            int installed = _machineMarkers.FindIndex(m => !used.Contains(m.Id) && !string.IsNullOrEmpty(m.InstalledName));
            int unused = installed >= 0 ? installed : _machineMarkers.FindIndex(m => !used.Contains(m.Id));
            if (unused >= 0) curtainSlot = _machineMarkers[unused].Id;
        }
        p.FindPropertyRelative("_curtainSlotId").stringValue = curtainSlot;
        int durability = 3;
        if (prefab is CTrickCafeField f && (f.Kind == CTrickCafeField.Mode.Bomb || f.Kind == CTrickCafeField.Mode.FogJar || f.Kind == CTrickCafeField.Mode.Ice))
            durability = 1;
        p.FindPropertyRelative("_durability").intValue = durability;
        var defaults = new TrickCafePlacement();
        p.FindPropertyRelative("_bombSpawnSizeXZ").vector2Value = defaults.BombSpawnArea.size;
        p.FindPropertyRelative("_bombRespawnSeconds").floatValue = defaults.BombRespawnSeconds;
        p.FindPropertyRelative("_bombFuseSeconds").floatValue = defaults.BombFuseSeconds;
        p.FindPropertyRelative("_bombCount").intValue = defaults.BombCount;
        p.FindPropertyRelative("_infiniteDurability").boolValue = prefab is CTrickCafeObstacle wall
            && wall.Kind == CTrickCafeObstacle.Mode.Solid;
        _selected = index;
    }

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        // Unity +Y yaw rotates local +Z toward +X.
        float r = angle * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(c * v.x + s * v.y, -s * v.x + c * v.y);
    }

    private Vector2 ToGUI(Vector2 p, Rect pool, Rect map) =>
        new Vector2(map.x + (p.x - pool.xMin) / pool.width * map.width,
            map.yMax - (p.y - pool.yMin) / pool.height * map.height);

    private Vector2 FromGUI(Vector2 p, Rect pool, Rect map) =>
        new Vector2(pool.xMin + (p.x - map.x) / map.width * pool.width,
            pool.yMin + (map.yMax - p.y) / map.height * pool.height);

    private static Vector2[] Corners(Vector2 center, Vector2 size, float yaw)
    {
        Vector2 h = size * .5f;
        return new[]
        {
            center + Rotate(new Vector2(-h.x, -h.y), yaw), center + Rotate(new Vector2(-h.x, h.y), yaw),
            center + Rotate(new Vector2(h.x, h.y), yaw), center + Rotate(new Vector2(h.x, -h.y), yaw)
        };
    }

    private static Rect ExpandedBounds(Vector2 center, Vector2 size, float yaw, float margin)
    {
        float r = yaw * Mathf.Deg2Rad;
        float c = Mathf.Abs(Mathf.Cos(r)), s = Mathf.Abs(Mathf.Sin(r));
        Vector2 h = new Vector2(c * size.x + s * size.y, s * size.x + c * size.y) * .5f + Vector2.one * margin;
        return Rect.MinMaxRect(center.x - h.x, center.y - h.y, center.x + h.x, center.y + h.y);
    }

    private static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
        Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

    private List<Rect> PlacementBounds(int i, float margin)
    {
        var p = _placements.GetArrayElementAtIndex(i);
        var prefab = p.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick;
        var result = new List<Rect>(2);
        if (IsCurtain(prefab) || IsBomb(prefab)) return result; // 폭탄 출현 영역은 고정 예약 영역이 아닙니다.
        Vector2 center = p.FindPropertyRelative("_localXZ").vector2Value;
        float yaw = p.FindPropertyRelative("_rotationY").floatValue;
        Vector2 size = prefab != null ? prefab.SizeXZ : new Vector2(.15f, .15f);
        Rect body = ExpandedBounds(center, size, yaw, margin);
        if (prefab is CTrickCafeField f)
        {
            if (f.Kind == CTrickCafeField.Mode.FogJar)
                body = Union(body, ExpandedBounds(center, Vector2.one * (2f * f.FogLimit), 0, margin));
            else if (f.Kind == CTrickCafeField.Mode.Statue)
            {
                Vector2 right = Rotate(Vector2.right, yaw), front = Rotate(Vector2.up, yaw);
                Vector2 c = center + front * (size.y * .5f + f.Reach * .5f);
                Vector2 h = new Vector2(Mathf.Abs(right.x), Mathf.Abs(right.y)) * f.Reach * .707107f
                    + new Vector2(Mathf.Abs(front.x), Mathf.Abs(front.y)) * f.Reach * .5f
                    + Vector2.one * margin;
                body = Union(body, Rect.MinMaxRect(c.x - h.x, c.y - h.y, c.x + h.x, c.y + h.y));
            }
        }
        result.Add(body);
        if (IsPortal(prefab))
            result.Add(ExpandedBounds(p.FindPropertyRelative("_exitLocalXZ").vector2Value, size, yaw, margin));
        return result;
    }

    private bool InBounds(int i, Rect pool, float launchX, float margin)
    {
        var p = _placements.GetArrayElementAtIndex(i);
        var prefab = p.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick;
        if (prefab == null || IsBomb(prefab) && BombCount() > 1) return false;
        if (IsBomb(prefab))
        {
            Vector2 size = p.FindPropertyRelative("_bombSpawnSizeXZ").vector2Value;
            Vector2 center = p.FindPropertyRelative("_localXZ").vector2Value;
            Rect region = new Rect(center - size * .5f, size);
            return size.x >= prefab.SizeXZ.x && size.y >= prefab.SizeXZ.y && pool.Overlaps(region);
        }
        if (IsCurtain(prefab))
        {
            string slot = p.FindPropertyRelative("_curtainSlotId").stringValue;
            if (!_machineMarkers.Exists(m => m.Id == slot)) return false;
            for (int j = 0; j < _placements.arraySize; j++)
            {
                if (j == i) continue;
                var other = _placements.GetArrayElementAtIndex(j);
                if (IsCurtain(other.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick)
                    && other.FindPropertyRelative("_curtainSlotId").stringValue == slot) return false;
            }
            return true;
        }
        List<Rect> areas = PlacementBounds(i, margin);
        for (int k = 0; k < areas.Count; k++)
        {
            Rect a = areas[k];
            if (a.xMin <= pool.xMin || a.xMax >= pool.xMax || a.yMin <= pool.yMin || a.yMax >= pool.yMax
                || (launchX >= a.xMin && launchX <= a.xMax)) return false;
            for (int l = k + 1; l < areas.Count; l++) if (a.Overlaps(areas[l])) return false;
            for (int j = 0; j < _placements.arraySize; j++)
                if (j != i) foreach (Rect other in PlacementBounds(j, margin))
                    if (a.Overlaps(other)) return false;
        }
        return true;
    }

    private bool TryCurtainPosition(SerializedProperty placement, Rect pool, out Vector2 pos, out float yaw)
    {
        string id = placement.FindPropertyRelative("_curtainSlotId").stringValue;
        int index = _machineMarkers.FindIndex(m => m.Id == id);
        pos = default; yaw = 0;
        if (index < 0) return false;
        Vector2 anchor = _machineMarkers[index].Position;
        if (id.StartsWith("E", StringComparison.Ordinal)) pos = new Vector2(pool.xMax, anchor.y);
        else if (id.StartsWith("N", StringComparison.Ordinal)) { pos = new Vector2(anchor.x, pool.yMax); yaw = 90f; }
        else if (id.StartsWith("S", StringComparison.Ordinal)) { pos = new Vector2(anchor.x, pool.yMin); yaw = 90f; }
        else return false;
        return true;
    }

    private void DrawFootprint(Vector2 pos, Vector2 footprint, float yaw, Color fill, Color edge, string text, Rect view, Rect map)
    {
        Vector2[] corners = Corners(pos, footprint, yaw);
        var points = new Vector3[4];
        for (int k = 0; k < 4; k++) points[k] = ToGUI(corners[k], view, map);
        Handles.DrawSolidRectangleWithOutline(points, fill, edge);
        Handles.Label(ToGUI(pos, view, map) + new Vector2(8, -18), text, EditorStyles.miniLabel);
    }

    private static bool ContainsFootprint(Vector2 click, Vector2 pos, Vector2 size, float yaw)
    {
        Vector2 local = Rotate(click - pos, -yaw);
        Vector2 h = size * .5f + Vector2.one * .025f;
        return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y;
    }

    private void DrawPool(Rect pool, float launchX, float margin)
    {
        Rect area = GUILayoutUtility.GetRect(100, 410, GUILayout.ExpandWidth(true));
        // Include the actual machine anchors around the playable pool.
        Rect view = Rect.MinMaxRect(pool.xMin - .9f, pool.yMin - .9f, pool.xMax + .9f, pool.yMax + .9f);
        float size = Mathf.Min(area.width - 12, area.height - 12);
        Rect map = new Rect(area.center.x - size * .5f, area.center.y - size * .5f, size, size);
        EditorGUI.DrawRect(map, new Color(.22f, .16f, .10f));
        Vector2 poolMin = ToGUI(new Vector2(pool.xMin, pool.yMax), view, map);
        Vector2 poolMax = ToGUI(new Vector2(pool.xMax, pool.yMin), view, map);
        Rect poolGUI = Rect.MinMaxRect(poolMin.x, poolMin.y, poolMax.x, poolMax.y);
        EditorGUI.DrawRect(poolGUI, new Color(.12f, .28f, .33f));
        int control = GUIUtility.GetControlID(FocusType.Passive, map);
        var ev = Event.current;
        if (ev.type == EventType.Repaint)
        {
            Handles.BeginGUI();
            Handles.color = new Color(.8f, .95f, 1f, .14f);
            for (float x = Mathf.Ceil(pool.xMin / .25f) * .25f; x <= pool.xMax; x += .25f)
                Handles.DrawLine(ToGUI(new Vector2(x, pool.yMin), view, map), ToGUI(new Vector2(x, pool.yMax), view, map));
            for (float z = Mathf.Ceil(pool.yMin / .25f) * .25f; z <= pool.yMax; z += .25f)
                Handles.DrawLine(ToGUI(new Vector2(pool.xMin, z), view, map), ToGUI(new Vector2(pool.xMax, z), view, map));
            Handles.color = new Color(.9f, .7f, .25f);
            Handles.DrawDottedLine(ToGUI(new Vector2(launchX, pool.yMin), view, map), ToGUI(new Vector2(launchX, pool.yMax), view, map), 4f);
            foreach (MachineMarker marker in _machineMarkers)
            {
                Vector2 at = ToGUI(marker.Position, view, map);
                float half = .35f * map.width / view.width;
                Rect plate = new Rect(at.x - half, at.y - half, half * 2, half * 2);
                bool installed = !string.IsNullOrEmpty(marker.InstalledName);
                EditorGUI.DrawRect(plate, installed ? new Color(.76f, .46f, .19f) : new Color(.47f, .35f, .22f));
                var label = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                GUI.Label(plate, new GUIContent(marker.Id + (installed ? " *" : ""), installed ? marker.InstalledName : "Empty machine slot"), label);
            }
            for (int i = 0; i < _placements.arraySize; i++)
            {
                var p = _placements.GetArrayElementAtIndex(i);
                var prefab = p.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick;
                Vector2 pos = p.FindPropertyRelative("_localXZ").vector2Value;
                float yaw = p.FindPropertyRelative("_rotationY").floatValue;
                Vector2 footprint = prefab != null ? prefab.SizeXZ : new Vector2(.15f, .15f);
                bool clear = InBounds(i, pool, launchX, margin);
                Color fill = !clear ? new Color(.84f, .27f, .24f, .85f)
                    : IsCurtain(prefab) ? new Color(.83f, .48f, .32f, .9f)
                    : prefab is CTrickCafeField ? new Color(.28f, .73f, .73f, .85f)
                    : new Color(.84f, .68f, .38f, .9f);
                Color edge = i == _selected ? Color.yellow : Color.white;
                string name = p.FindPropertyRelative("_placementId").stringValue;
                if (IsCurtain(prefab))
                {
                    if (TryCurtainPosition(p, pool, out Vector2 machinePos, out float machineYaw))
                        DrawFootprint(machinePos, footprint, machineYaw, fill, edge, name, view, map);
                    continue;
                }
                // Show future coverage / reserved clearance when selected.
                if (i == _selected)
                    foreach (Rect bounds in PlacementBounds(i, margin))
                    {
                        Vector2 min = ToGUI(new Vector2(bounds.xMin, bounds.yMax), view, map);
                        Vector2 max = ToGUI(new Vector2(bounds.xMax, bounds.yMin), view, map);
                        EditorGUI.DrawRect(Rect.MinMaxRect(min.x, min.y, max.x, max.y), new Color(1f, .85f, .3f, .12f));
                    }
                if (IsBomb(prefab))
                {
                    Vector2 regionSize = p.FindPropertyRelative("_bombSpawnSizeXZ").vector2Value;
                    int count = p.FindPropertyRelative("_bombCount").intValue;
                    DrawFootprint(pos, regionSize, 0f, new Color(fill.r, fill.g, fill.b, .18f), edge,
                        name + " x" + count, view, map);
                }
                if (IsPortal(prefab))
                {
                    bool both = p.FindPropertyRelative("_bidirectionalPortal").boolValue;
                    Color entranceColor = both ? new Color(.68f, .85f, .22f, .9f) : new Color(.16f, .74f, .83f, .9f);
                    Color exitColor = both ? entranceColor : new Color(.67f, .44f, .92f, .9f);
                    Vector2 exit = p.FindPropertyRelative("_exitLocalXZ").vector2Value;
                    Handles.color = both ? entranceColor : Color.cyan;
                    Handles.DrawDottedLine(ToGUI(pos, view, map), ToGUI(exit, view, map), 4f);
                    DrawFootprint(pos, footprint, yaw, clear ? entranceColor : fill, edge, name + (both ? " A" : " in"), view, map);
                    DrawFootprint(exit, footprint, yaw, clear ? exitColor : fill, edge, name + (both ? " B" : " out"), view, map);
                }
                else DrawFootprint(pos, footprint, yaw, fill, edge, name, view, map);
            }
            Handles.EndGUI();
        }
        if (ev.type == EventType.MouseDown && ev.button == 0 && poolGUI.Contains(ev.mousePosition))
        {
            Vector2 click = FromGUI(ev.mousePosition, view, map);
            _selected = -1;
            for (int i = _placements.arraySize - 1; i >= 0; i--)
            {
                var p = _placements.GetArrayElementAtIndex(i);
                var prefab = p.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick;
                Vector2 pos = p.FindPropertyRelative("_localXZ").vector2Value;
                float yaw = p.FindPropertyRelative("_rotationY").floatValue;
                Vector2 sizeXZ = prefab != null ? prefab.SizeXZ : new Vector2(.15f, .15f);
                if (IsCurtain(prefab))
                {
                    if (TryCurtainPosition(p, pool, out Vector2 machinePos, out float machineYaw)
                        && ContainsFootprint(click, machinePos, sizeXZ, machineYaw)) { _selected = i; break; }
                    continue;
                }
                _draggingPortalExit = false;
                if (IsPortal(prefab))
                {
                    Vector2 exit = p.FindPropertyRelative("_exitLocalXZ").vector2Value;
                    if (ContainsFootprint(click, exit, sizeXZ, yaw)) { pos = exit; _draggingPortalExit = true; }
                }
                if (!ContainsFootprint(click, pos, sizeXZ, yaw)) continue;
                _selected = i;
                _grabOffset = pos - click;
                GUIUtility.hotControl = control;
                break;
            }
            ev.Use();
            Repaint();
        }
        if (ev.type == EventType.MouseDrag && GUIUtility.hotControl == control && _selected >= 0 && _selected < _placements.arraySize)
        {
            var p = _placements.GetArrayElementAtIndex(_selected);
            Vector2 pos = FromGUI(ev.mousePosition, view, map) + _grabOffset;
            if (!ev.alt) pos = new Vector2(Mathf.Round(pos.x * 20f) / 20f, Mathf.Round(pos.y * 20f) / 20f);
            pos.x = Mathf.Clamp(pos.x, pool.xMin, pool.xMax);
            pos.y = Mathf.Clamp(pos.y, pool.yMin, pool.yMax);
            p.FindPropertyRelative(_draggingPortalExit ? "_exitLocalXZ" : "_localXZ").vector2Value = pos;
            ev.Use();
            Repaint();
        }
        if (ev.type == EventType.MouseUp && GUIUtility.hotControl == control)
        {
            GUIUtility.hotControl = 0;
            ev.Use();
        }
        EditorGUILayout.LabelField("Slots: N / E / S. * = currently installed machine (hover for name).", EditorStyles.miniLabel);
        EditorGUILayout.LabelField("Yellow line: cup launch X. Red footprint: clearance/overlap warning.", EditorStyles.miniLabel);
    }

    private void DrawSelected()
    {
        EditorGUILayout.Space(4);
        if (_placements.arraySize == 0)
        {
            EditorGUILayout.LabelField("No placements.");
            return;
        }
        string[] names = new string[_placements.arraySize];
        for (int i = 0; i < names.Length; i++)
            names[i] = _placements.GetArrayElementAtIndex(i).FindPropertyRelative("_placementId").stringValue;
        _selected = EditorGUILayout.Popup("Selected placement", _selected, names);
        if (_selected < 0 || _selected >= _placements.arraySize) return;
        var p = _placements.GetArrayElementAtIndex(_selected);
        EditorGUILayout.PropertyField(p.FindPropertyRelative("_placementId"));
        EditorGUILayout.PropertyField(p.FindPropertyRelative("_prefab"));
        var prefab = p.FindPropertyRelative("_prefab").objectReferenceValue as CTrickCafeGimmick;
        if (!IsCurtain(prefab))
        {
            EditorGUILayout.PropertyField(p.FindPropertyRelative("_localXZ"), new GUIContent(IsBomb(prefab) ? "Spawn area center (X, Z)" : "Position (X, Z)"));
            EditorGUILayout.Slider(p.FindPropertyRelative("_rotationY"), -180f, 180f, new GUIContent("Rotation Y"));
        }
        SerializedProperty infinite = p.FindPropertyRelative("_infiniteDurability");
        if (prefab is CTrickCafeObstacle solid && solid.Kind == CTrickCafeObstacle.Mode.Solid)
            EditorGUILayout.PropertyField(infinite, new GUIContent("Infinite durability"));
        else if (infinite.boolValue)
            infinite.boolValue = false;
        var life = p.FindPropertyRelative("_durability");
        if (!IsPortal(prefab)) life.intValue = Mathf.Max(1, life.intValue);
        if (IsPortal(prefab))
        {
            life.intValue = Mathf.Max(0, EditorGUILayout.DelayedIntField("Durability (0 = infinite)", life.intValue));
        }
        else if (!infinite.boolValue)
        {
            if (prefab is CTrickCafeObstacle obstacle)
            {
                if (obstacle.IsCurtain) { life.intValue = 3; EditorGUILayout.LabelField("Durability", "3 (fixed)"); }
                else EditorGUILayout.IntSlider(life, 2, 3, new GUIContent("Durability"));
            }
            else if (prefab is CTrickCafeField field)
            {
                if (field.Kind == CTrickCafeField.Mode.Ice) EditorGUILayout.IntSlider(life, 1, 3, new GUIContent("Durability"));
                else { life.intValue = field.Kind == CTrickCafeField.Mode.Statue ? 3 : 1; EditorGUILayout.LabelField("Durability", life.intValue + " (fixed)"); }
            }
            else
            {
                EditorGUILayout.PropertyField(life);
                life.intValue = Mathf.Max(1, life.intValue);
            }
        }
        if (IsBomb(prefab))
        {
            EditorGUILayout.LabelField("Bomb spawn settings", EditorStyles.boldLabel);
            var size = p.FindPropertyRelative("_bombSpawnSizeXZ");
            size.vector2Value = Vector2.Max(prefab.SizeXZ, EditorGUILayout.Vector2Field("Area size (X, Z)", size.vector2Value));
            var count = p.FindPropertyRelative("_bombCount");
            count.intValue = EditorGUILayout.IntSlider("Simultaneous count", count.intValue, 1, TrickCafePlacement.MaxBombCount);
            var respawn = p.FindPropertyRelative("_bombRespawnSeconds");
            respawn.floatValue = Mathf.Max(0f, EditorGUILayout.DelayedFloatField("Respawn (seconds)", respawn.floatValue));
            var fuse = p.FindPropertyRelative("_bombFuseSeconds");
            fuse.floatValue = Mathf.Max(TrickCafePlacement.MinBombFuseSeconds, EditorGUILayout.DelayedFloatField("Fuse (seconds)", fuse.floatValue));
            EditorGUILayout.HelpBox("Drag the center in the pool preview. Bombs randomly spawn inside this area, avoiding fixed gimmicks and other bombs.", MessageType.Info);
        }
        if (IsPortal(prefab))
        {
            EditorGUILayout.PropertyField(p.FindPropertyRelative("_exitLocalXZ"), new GUIContent("Portal exit (X, Z)"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("_bidirectionalPortal"), new GUIContent("Bidirectional"));
            EditorGUILayout.HelpBox("One-way: cyan entry, purple exit. Bidirectional: both lime green, shared durability.", MessageType.Info);
        }
        if (IsCurtain(prefab))
        {
            var slot = p.FindPropertyRelative("_curtainSlotId");
            if (_machineMarkers.Count == 0) EditorGUILayout.PropertyField(slot);
            else
            {
                string[] ids = _machineMarkers.ConvertAll(m => m.Id).ToArray();
                int index = System.Array.IndexOf(ids, slot.stringValue);
                int chosen = EditorGUILayout.Popup("Machine slot", index, ids);
                if (chosen >= 0 && chosen < ids.Length) slot.stringValue = ids[chosen];
            }
            EditorGUILayout.HelpBox("The stage is selectable only when this machine slot has a valid installed machine.", MessageType.Info);
        }
        if (GUILayout.Button("Remove selected placement"))
        {
            _placements.DeleteArrayElementAtIndex(_selected);
            _selected = -1;
        }
    }
}
