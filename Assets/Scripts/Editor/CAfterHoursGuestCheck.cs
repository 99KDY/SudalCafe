using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>개별 손님 판정과 마감 명단 수집을 임시 씬에서 확인합니다.</summary>
public static class CAfterHoursGuestCheck
{
    private const string MenuPath = "Tools/SudalCafe/Validate After-Hours Guests";
    private const int TestAffinity = 2;
    private const int CheckCount = 4;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;

    [MenuItem(MenuPath, true)]
    private static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(MenuPath)]
    public static void Run()
    {
        if (!CanRun()) return;
        string report = Inspect(out int passed);
        if (passed == CheckCount) Debug.Log(report);
        else Debug.LogWarning(report);
    }

    public static string Inspect(out int passed)
    {
        if (!CanRun()) throw new InvalidOperationException("Play Mode를 종료하고 실행해 주세요.");

        var sample = Resources.Load<CCustomerSO>("SODatas/CustomerSO/52_Bori");
        if (sample == null || sample.Orders.Count == 0 || sample.Orders[0].CustomerOrder == null)
            throw new InvalidOperationException("검사용 보리 SO의 첫 주문을 읽지 못했습니다.");

        var storeType = typeof(CCustomer).Assembly.GetType("CCustomerProgressStore", true);
        var progress = (Dictionary<int, CustomerSaveData>)storeType.GetField("ProgressByCustomerId", PrivateStatic).GetValue(null);
        Scene preview = EditorSceneManager.NewPreviewScene();
        var temporary = new List<ScriptableObject>();
        var testIds = new List<int>();
        var checks = new List<string>();
        passed = 0;
        try
        {
            var manager = CreateObject("임시 주문 매니저", preview).AddComponent<CCustomerOrderManager>();
            var customers = (List<CCustomer>)typeof(CCustomerOrderManager).GetField("_customers", PrivateInstance)
                .GetValue(manager);
            CCustomer eligible = MakeCustomer("보리: 오늘 방문·기준 도달", true, true, TestAffinity, 2);
            CCustomer low = MakeCustomer("특별 손님: 오늘 방문·기준 미달", true, true, TestAffinity, 3);
            CCustomer absent = MakeCustomer("특별 손님: 호감도 충족·오늘 미방문", true, false, TestAffinity, 2);
            CCustomer normal = MakeCustomer("일반 손님: 오늘 방문", false, true, 0, 0);
            customers.AddRange(new[] { low, absent, eligible, normal });

            Check(eligible.Affinity == low.Affinity && eligible.CanStayAfterClosing()
                && !low.CanStayAfterClosing() && !absent.CanStayAfterClosing() && !normal.CanStayAfterClosing(),
                "개별 판정 · 같은 호감도에서 필요치 2는 잔류, 3은 제외. 미방문과 일반 손님도 제외",
                ref passed, checks);

            var result = new List<CCustomer> { normal };
            manager.CollectAfterHoursGuests(result);
            Check(result.Count == 1 && result[0] == eligible, "기준을 충족한 방문 특별 손님만 남김",
                ref passed, checks, result);

            manager.CollectAfterHoursGuests(result);
            Check(result.Count == 1 && result[0] == eligible && eligible.Affinity == TestAffinity
                && eligible.VisitedToday && !eligible.HasSeenFirstAfterHoursDialogue,
                "같은 결과 목록에 중복하지 않고 손님 진행 상태를 바꾸지 않음", ref passed, checks, result);

            result.Clear();
            result.Add(eligible);
            foreach (CCustomer customer in customers) customer.BeginBusinessDay();
            manager.CollectAfterHoursGuests(result);
            Check(result.Count == 0 && eligible.Affinity == TestAffinity,
                "다음 영업일에 방문하지 않으면 호감도가 충분해도 남지 않음", ref passed, checks, result);

            CCustomer MakeCustomer(string name, bool special, bool visited, int affinity, int requiredAffinity)
            {
                // 실게임 손님과 겹치지 않는 ID와 메모리 안의 SO 복제본만 사용합니다.
                int id = int.MaxValue - testIds.Count;
                while (progress.ContainsKey(id) || testIds.Contains(id)) id--;
                testIds.Add(id);
                CCustomerSO data = Object.Instantiate(sample);
                temporary.Add(data);
                using (var values = new SerializedObject(data))
                {
                    values.FindProperty("_customerID").intValue = id;
                    values.FindProperty("_customerName").stringValue = name;
                    values.FindProperty("_isSpecialCustomer").boolValue = special;
                    values.FindProperty("_requiredAffinity").intValue = requiredAffinity;
                    values.FindProperty("_preferredFurnitureId").stringValue = "";
                    values.ApplyModifiedPropertiesWithoutUndo();
                }

                var customer = CreateObject(name, preview).AddComponent<CCustomer>();
                customer.Initialize(data);
                for (int i = 0; i < affinity; i++)
                {
                    if (!customer.TryStartOrder(0) || !customer.TryServe(data.Orders[0].CustomerOrder))
                        throw new InvalidOperationException("검사용 서빙에 실패했습니다: " + name);
                }
                if (!visited) customer.BeginBusinessDay();
                else if (!customer.VisitedToday && !customer.TryStartOrder(0))
                    throw new InvalidOperationException("검사용 방문에 실패했습니다: " + name);
                customer.CancelOrder();
                return customer;
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
            foreach (ScriptableObject asset in temporary) Object.DestroyImmediate(asset);
            foreach (int id in testIds) progress.Remove(id);
        }

        return $"마감 후 단골 검사: {passed}/{CheckCount} 통과\n" + string.Join("\n", checks);
    }

    private static GameObject CreateObject(string name, Scene scene)
    {
        var instance = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        SceneManager.MoveGameObjectToScene(instance, scene);
        return instance;
    }

    private static void Check(bool success, string scenario, ref int passed, List<string> checks, List<CCustomer> result = null)
    {
        if (success) passed++;
        string resultCount = result == null ? string.Empty : $" (결과 {result.Count}명)";
        checks.Add((success ? "통과: " : "미통과: ") + scenario + resultCount);
    }
}
