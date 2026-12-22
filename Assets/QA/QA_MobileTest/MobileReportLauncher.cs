#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.Networking.PlayerConnection;
using UnityEngine.Scripting;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(MobileReportLauncher))]

// 테스트 케이스가 모두 끝나기 전에는 Unity 플레이어를 종료하지 않는다.
[Preserve]
public sealed class MobileReportLauncher : ITestRunCallback
{
    internal static string Pending;

    public void RunStarted(ITest testsToRun) => Pending=null;
    public void TestStarted(ITest test) {}
    public void TestFinished(ITestResult result) {}

    public void RunFinished(ITestResult testResults)
    {
        if(string.IsNullOrEmpty(Pending)) return;
        string run=Pending;
        Pending=null;
        try
        {
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var game=player.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var report=new AndroidJavaClass("cafe.qa.ReportActivity"))
                report.CallStatic("open",game,run,PlayerConnection.instance.isConnected);
        }
        catch(Exception ex)
        {
            Debug.LogWarning("[MobileQA] 기본 Unity 결과 화면 유지 / "+ex.Message);
        }
    }
}
#endif