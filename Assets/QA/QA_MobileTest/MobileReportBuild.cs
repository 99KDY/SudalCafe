#if UNITY_EDITOR && UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// Android 테스트 빌드 전용. 증분 빌드에서도 일반 앱에 QA 구성요소가 남지 않게 한다.
public sealed class MobileReportBuild : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
{
    const string EnabledKey="SudalCafe.QA.Report.Include";
    const string Source="Assets/QA/QA_MobileTest/ReportActivity.java.txt";
    const string Activity="cafe.qa.ReportActivity";
    public int callbackOrder => 20;

    public void OnPreprocessBuild(BuildReport report)
    {
        SessionState.SetBool(EnabledKey,(report.summary.options & BuildOptions.IncludeTestAssemblies)!=0);
    }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        bool enabled=SessionState.GetBool(EnabledKey,false);
        string main=Path.Combine(path,"src","main");
        string java=Path.Combine(main,"java","cafe","qa","ReportActivity.java");
        string manifest=Path.Combine(main,"AndroidManifest.xml");
        var xml=XDocument.Load(manifest);
        var app=xml.Root.Element("application");
        XNamespace a="http://schemas.android.com/apk/res/android";
        var previous=app.Elements().Where(e=>(string)e.Attribute(a+"name")==Activity ||
            (string)e.Attribute(a+"name")==Activity+"$Export").ToArray();
        foreach(var e in previous) e.Remove();
        if(!enabled)
        {
            if(File.Exists(java)) File.Delete(java);
            if(previous.Length>0) xml.Save(manifest);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(java));
        File.Copy(Source,java,true);
        XElement Component(string kind,string name) => new XElement(kind,new XAttribute(a+"name",name),
            new XAttribute(a+"exported","false"),new XAttribute(a+"process",":qa_report"));
        var activity=Component("activity",Activity);
        activity.SetAttributeValue(a+"theme","@android:style/Theme.Material.Light.NoActionBar");
        activity.SetAttributeValue(a+"screenOrientation","sensorLandscape");
        var provider=Component("provider",Activity+"$Export");
        provider.SetAttributeValue(a+"authorities","${applicationId}.qa.export");
        provider.SetAttributeValue(a+"grantUriPermissions","true");
        app.Add(activity,provider);
        xml.Save(manifest);
    }
}
#endif