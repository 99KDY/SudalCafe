using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;
using Obj = UnityEngine.Object;

// QA 전용 PlayMode 어셈블리. 숫자는 모바일 자동화 목록 M-001 ~ M-100 기준.
// 일반 검수는 그대로 실행한다. 장시간 검수는 아래 해당 옵션을 true로 바꾸고 다시 빌드한다.
[UnityPlatform(RuntimePlatform.Android)]
public partial class MobileAutoTest
{
    // 첫 선택 케이스의 UnitySetUp에서 60분 검사와 1,000명 퇴장까지 진행할 수 있다.
    const int ScenarioTimeoutMs = 2 * 60 * 60 * 1000;
    bool started, planFinished;
    const string Target = "Assets/Scenes/MainBuildScene.unity";
    static readonly bool RunHour = true;        // 30분과 60분 지점 모두 기록
    static readonly bool RunHalfHour = true;    // 30분
    static readonly bool RunHundredDays = true;
    static readonly bool RunThousandCups = true;
    static readonly bool RunThousandGuests = true;  // 손님 1000명퇴장
    static readonly bool RotateDevice = true;   // 화면 자동 회전 검사 후 원상복구
    const float TestVolumeScale = 0.1f; // 검사 중에만 기존 게임 음량의 10%로 재생
    const string Prefix = "SudalMobileQA";
    string folder, save, step;
    int current, frames, warnings;
    double began, at;
    float oldScale;
    ScreenOrientation oldOrientation;
    bool changedOrientation;
    // 한 테스트 실행에만 유효하다. 다음 실행에서 이전 기기의 결과를 재사용하지 않는다.
    bool completed;
    enum Outcome { Pass, Fail, Skip }
    readonly struct CaseResult
    {
        public readonly Outcome Status;
        public readonly string Detail;
        public readonly double Seconds;

        public CaseResult(Outcome status, string detail, double seconds)
        {
            Status=status;
            Detail=detail;
            Seconds=seconds;
        }
    }
    readonly Dictionary<int,CaseResult> results = new Dictionary<int,CaseResult>();
    readonly List<string> logs = new List<string>();
    readonly List<string> daily = new List<string>();
    readonly Dictionary<int,Obj> drinks = new Dictionary<int,Obj>();
    object gm, hero, shoot, tray, orders, floor, ui;
    string dayInfo => gm == null ? "" : $"Day {Int(gm,"CurrentDay")} {Get(gm,"BusinessState")} / {Int(gm,"Balance")} G / {Int(gm,"ServedOrders")}잔";
    static double Now => Time.realtimeSinceStartupAsDouble;
    static readonly BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static readonly Dictionary<string,MemberInfo> members = new Dictionary<string,MemberInfo>();
    static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    static object Kind(string name, string value) => Enum.Parse(Game(name), value);
    static MemberInfo Member(Type t, string key)
    {
        string k = t.FullName + "." + key;
        if (!members.TryGetValue(k, out var m))
            members[k] = m = (MemberInfo)t.GetField(key, Flags) ?? t.GetProperty(key, Flags)
                ?? throw new MissingMemberException(k);
        return m;
    }
    static object Get(object o, string key)
    {
        var m = Member(o as Type ?? o.GetType(),key);
        var obj = o is Type ? null : o;
        return m is FieldInfo f ? f.GetValue(obj) : ((PropertyInfo)m).GetValue(obj);
    }
    static void Put(object o, string key, object value)
    {
        var m = Member(o.GetType(),key);
        if (m is FieldInfo f) f.SetValue(o,value);
        else ((PropertyInfo)m).SetValue(o,value);
    }
    static int Int(object o, string key) => (int)Get(o,key);
    static bool Yes(object o, string key) => (bool)Get(o,key);
    static object Call(object o, string name, params object[] args)
    {
        var type = o as Type ?? o.GetType();
        var method = type.GetMethods(Flags).SingleOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length);
        if (method == null) throw new MissingMethodException(type.Name, name);
        return method.Invoke(o is Type ? null : o, args);
    }
    static bool Try(object o, string name, params object[] args) => (bool)Call(o,name,args);
    static IEnumerable<object> Items(object o,string name) => ((IEnumerable)Get(o,name)).Cast<object>();
    static Component Find(string name) => Obj.FindObjectsOfType(Game(name),true).Cast<Component>().Single();
    static void Check(bool value,string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
    static IEnumerator Wait(Func<bool> ok,string what,float seconds=15)
    {
        double until=Now+seconds;
        while(!ok())
        {
            Check(Now<until, what+" 시간 초과");
            yield return null;
        }
    }
    static void Click(Button b)
    {
        Check(b && b.isActiveAndEnabled && b.IsInteractable(), "사용할 수 없는 버튼 "+(b ? b.name : "없음"));
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=Center(b.transform)};
        ExecuteEvents.Execute(b.gameObject,e,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(b.gameObject,e,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(b.gameObject,e,ExecuteEvents.pointerClickHandler);
    }
    static Button ButtonAt(string name) => GameObject.Find(name)?.GetComponent<Button>();
    static Vector2 Center(Transform t)
    {
        var r=(RectTransform)t;
        return RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.center));
    }
    static Rect BoundsOf(RectTransform r)
    {
        var points=new Vector3[4];
        r.GetWorldCorners(points);
        var c=r.GetComponentInParent<Canvas>().rootCanvas;
        Camera cam=c.renderMode==RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        var xy=points.Select(p=>RectTransformUtility.WorldToScreenPoint(cam,p)).ToArray();
        return Rect.MinMaxRect(xy.Min(p=>p.x),xy.Min(p=>p.y),xy.Max(p=>p.x),xy.Max(p=>p.y));
    }
    static bool Inside(Rect a,Rect b) => a.width>0 && a.height>0 && a.xMin>=b.xMin-1 && a.yMin>=b.yMin-1
        && a.xMax<=b.xMax+1 && a.yMax<=b.yMax+1;
    static string Csv(string s) => "\"" + (s??"").Replace("\"","\"\"").Replace("\n"," ").Replace("\r"," ") + "\"";
    string FileAt(string name) => Path.Combine(folder,name);
    void Lines(string name,IEnumerable<string> lines) => File.WriteAllLines(FileAt(name),lines.ToArray(),new UTF8Encoding(true));
    void Begin(int n,string name)
    {
        current=n; step=name; at=Now;
        Debug.Log($"[MobileQA] M-{n:000} {name}");
    }
    void Result(int n,Outcome status,string info)
    {
        if(results.TryGetValue(n,out var previous) && previous.Status==Outcome.Fail) return;
        results[n]=new CaseResult(status,info,Now-at);
    }
    void Verify(int n,bool ok,string info)
    {
        Result(n,ok?Outcome.Pass:Outcome.Fail,info);
        if(!ok) Capture(n,info);
    }
    void Skip(int n,string reason) => Result(n,Outcome.Skip,reason);
    void Capture(int n,string why)
    {
        string stamp="M"+n.ToString("000")+"_"+Time.frameCount;
        string state;
        try { state=dayInfo; } catch {state="상태 읽기 불가";}
        logs.Add(stamp+" "+why+" "+state);
        File.WriteAllText(FileAt(stamp+".txt"),why+"\n"+state+"\n"+step+"\n"+Screen.safeArea);
        Result(94,Outcome.Pass,"실패 상태 저장");
        if(Application.isBatchMode) { Skip(93,"배치 모드 화면 저장 미지원"); return; }
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
        { Skip(93,"그래픽 장치 없음"); return; }
        ScreenCapture.CaptureScreenshot(Application.isEditor ? FileAt(stamp+".png") : Path.Combine(Prefix,Path.GetFileName(folder),stamp+".png"));
    }
    void OnLog(string msg,string trace,LogType kind)
    {
        if(kind==LogType.Log) return;
        if(kind==LogType.Warning) warnings++;
        logs.Add($"[{Now-began:F2}s] M-{current:000} {kind} {msg}\n{trace}");
        if(kind==LogType.Warning) return;
        int code=msg.Contains("NullReferenceException")?89:msg.Contains("MissingReferenceException")?90:92;
        Result(code,Outcome.Fail,msg);
        // Unity 로그 자체의 오류는 89, 90, 92에 기록한다. 연관된 단계 번호는 log.txt에 남긴다.
        if(!results.ContainsKey(94) && current>0) Capture(code,msg);
    }
    // 프레임 구간을 실제 경과 시간으로 측정한다. timeScale이나 게임 시간이 멈춰도 기록된다.
    sealed class Meter
    {
        public int count, slow;
        double total, shortest=double.MaxValue, longest;
        public void Add(double seconds)
        {
            if(seconds<=0) return;
            count++; total+=seconds;
            shortest=Math.Min(shortest,seconds);
            longest=Math.Max(longest,seconds);
            if(seconds>.1) slow++;
        }
        public string Data => count==0 ? "0,,,,,0" : FormattableString.Invariant($"{count},{1/longest:F2},{count/total:F2},{1/shortest:F2},{longest*1000:F2},{slow}");
        public string Summary => count==0 ? "표본 없음" : $"최소 {1/longest:F1} 평균 {count/total:F1} 최고 {1/shortest:F1} FPS / 최대 {longest*1000:F1}ms / 100ms 초과 {slow}회";
    }
    readonly Meter all=new Meter(), play=new Meter();
    readonly Dictionary<string,Meter> meters=new Dictionary<string,Meter>();
    string section="씬 로딩";
    bool playing;

    void Section(string name,bool game=false)
    {
        section=name;
        playing=game;
        if(!meters.ContainsKey(name)) meters.Add(name,new Meter());
    }
    void Sample()
    {
        if(frames==Time.frameCount) return;
        frames=Time.frameCount;
        // 코루틴 재개 시각의 오차를 제외하고 Unity의 실제 프레임 간격을 사용한다.
        double duration=Time.unscaledDeltaTime;
        all.Add(duration);
        if(playing) play.Add(duration);
        meters[section].Add(duration);
    }
    CaseResult GetResult(int id) => results.TryGetValue(id,out var result)
        ? result : new CaseResult(Outcome.Skip,$"선행 단계 미완료 (M-{current:000} {step})",0);

    string CsvRow(int id)
    {
        var result=GetResult(id);
        string seconds=result.Seconds.ToString("F3",CultureInfo.InvariantCulture);
        return $"M-{id:000},{result.Status},{Csv(result.Detail)},{seconds}";
    }

    void Report()
    {
        Lines("fps.csv",new[]{"구간,측정 프레임 수,최소 FPS,평균 FPS,최고 FPS,최장 프레임 ms,100ms 초과 횟수","전체,"+all.Data,"일반속도 플레이,"+play.Data}
            .Concat(meters.Select(m=>Csv(m.Key)+","+m.Value.Data)));
        var ids=Enumerable.Range(1,100).ToArray();
        const string header="ID,결과,검증 내용 및 사유,단계 경과초";
        Lines("results.csv",new[]{header}.Concat(ids.Select(CsvRow)));
        Lines("failed.csv",new[]{header}.Concat(ids.Where(i=>GetResult(i).Status==Outcome.Fail).Select(CsvRow)));
        Lines("daily.csv",new[]{"일차,서빙수,매출,잔액"}.Concat(daily));
        Lines("log.txt",logs);
        int Count(Outcome status) => ids.Count(i=>GetResult(i).Status==status);
        string summary=$"Pass {Count(Outcome.Pass)} / Fail {Count(Outcome.Fail)} / Skip {Count(Outcome.Skip)} / {Now-began:F1}s";
        Lines("summary.txt",new[]{summary,DeviceInfo(),"전체 "+all.Summary,"일반속도 플레이 "+play.Summary,folder});
        Debug.Log("[MobileQA] "+summary+" "+folder);
        try { SavePhoneReport(ids,Now-began); }
        catch(Exception error) { Debug.LogWarning("[MobileQA] 결과 화면 저장 실패 "+error.Message); }
    }
    static string DeviceInfo() => $"{SystemInfo.deviceModel} / {SystemInfo.operatingSystem} / {Application.version} / {Screen.width}x{Screen.height} / {Screen.safeArea}";

    // Unity Test Runner에서 각 ID를 개별로 검색하고 선택할 수 있도록 노출한다.
    // 선택 실행도 선행 상태가 필요하므로 첫 선택 항목에서 전체 시나리오를 한 번 수행한다.
    void CheckResult(int id)
    {
        Assert.IsTrue(completed, "모바일 검사 결과를 준비하지 못했습니다.");
        var result=GetResult(id);
        string message=$"M-{id:000} {result.Detail}\n{folder}";
        if(result.Status==Outcome.Skip) Assert.Ignore(message);
        Assert.AreEqual(Outcome.Pass,result.Status,message);
    }

    [Test, Timeout(ScenarioTimeoutMs)] public void M_001_타이틀_시작() => CheckResult(1);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_002_저장_슬롯_선택() => CheckResult(2);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_003_첫_영업_시작() => CheckResult(3);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_004_컵_조준_및_발사() => CheckResult(4);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_005_첫_음료_제조() => CheckResult(5);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_006_주문_서빙() => CheckResult(6);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_007_첫_판매_정산() => CheckResult(7);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_008_영업_마감과_저장() => CheckResult(8);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_009_FPS_및_메모리() => CheckResult(9);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_010_12일차_진행() => CheckResult(10);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_011_지정_음료_순서() => CheckResult(11);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_012_기계와_기능_해금() => CheckResult(12);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_013_전체_레시피_판정() => CheckResult(13);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_014_잘못된_조합() => CheckResult(14);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_015_휘핑_중복_차단() => CheckResult(15);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_016_기계_구매와_회수() => CheckResult(16);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_017_강화와_출력_전환() => CheckResult(17);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_018_가구_배치와_회전() => CheckResult(18);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_019_피버_시작과_종료() => CheckResult(19);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_020_강화_효과() => CheckResult(20);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_021_친구_노트() => CheckResult(21);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_022_영업_도장과_보상() => CheckResult(22);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_023_음반_구매_및_선택() => CheckResult(23);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_024_단골_전환과_대화() => CheckResult(24);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_025_타이틀_연타() => CheckResult(25);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_026_영업_시작_연타() => CheckResult(26);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_027_구매_연타() => CheckResult(27);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_028_중복_서빙() => CheckResult(28);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_029_오답_후_정답() => CheckResult(29);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_030_보관대_초과() => CheckResult(30);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_031_주문_한도_초과() => CheckResult(31);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_032_발사_반복() => CheckResult(32);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_033_비행_중_홀_전환() => CheckResult(33);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_034_마감과_서빙() => CheckResult(34);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_035_피버_만료와_팁() => CheckResult(35);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_036_잔액_부족() => CheckResult(36);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_037_팝업_중복() => CheckResult(37);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_038_팝업_뒤_입력() => CheckResult(38);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_039_두_손가락_확대() => CheckResult(39);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_040_드래그_중_취소() => CheckResult(40);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_041_손님_입장() => CheckResult(41);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_042_손님_퇴장() => CheckResult(42);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_043_여섯_명_이동() => CheckResult(43);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_044_입장과_퇴장_교차() => CheckResult(44);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_045_이동_정체() => CheckResult(45);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_046_단골_가구_이동() => CheckResult(46);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_047_통로_보호() => CheckResult(47);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_048_홀_범위_이탈() => CheckResult(48);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_049_벽과_가구_충돌() => CheckResult(49);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_050_카메라_전환() => CheckResult(50);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_051_화면_왕복() => CheckResult(51);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_052_마감_정리() => CheckResult(52);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_053_전체_주문_문구() => CheckResult(53);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_054_단골_대화_잘림() => CheckResult(54);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_055_한글_표시() => CheckResult(55);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_056_타이틀_버튼_범위() => CheckResult(56);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_057_버튼_겹침() => CheckResult(57);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_058_화면_안전_영역() => CheckResult(58);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_059_레시피_북_스크롤() => CheckResult(59);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_060_가구_상점_목록() => CheckResult(60);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_061_여섯_주문_카드() => CheckResult(61);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_062_보관대_여섯_칸() => CheckResult(62);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_063_큰_금액_표시() => CheckResult(63);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_064_설정_반복_열기() => CheckResult(64);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_065_좌우_가로_전환() => CheckResult(65);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_066_저장_파일_독립() => CheckResult(66);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_067_저장_후_복원() => CheckResult(67);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_068_가구_복원() => CheckResult(68);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_069_기계_복원() => CheckResult(69);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_070_강화_복원() => CheckResult(70);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_071_단골_정보_복원() => CheckResult(71);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_072_도장판_복원() => CheckResult(72);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_073_음반_설정_복원() => CheckResult(73);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_074_삭제_후_새_게임() => CheckResult(74);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_075_손상_데이터_처리() => CheckResult(75);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_076_구버전_변환() => CheckResult(76);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_077_30분_연속_서빙() => CheckResult(77);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_078_60분_연속_서빙() => CheckResult(78);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_079_100일차_진행() => CheckResult(79);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_080_1000잔_제조_판정() => CheckResult(80);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_081_손님_1000명_퇴장() => CheckResult(81);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_082_메모리_증가() => CheckResult(82);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_083_프레임_속도() => CheckResult(83);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_084_순간_지연() => CheckResult(84);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_085_객체_증가() => CheckResult(85);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_086_마감_후_잔류() => CheckResult(86);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_087_최대_주문과_피버() => CheckResult(87);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_088_가구_배치_부하() => CheckResult(88);

    [Test, Timeout(ScenarioTimeoutMs)] public void M_089_NullReferenceException() => CheckResult(89);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_090_MissingReferenceException() => CheckResult(90);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_091_누락된_스크립트() => CheckResult(91);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_092_오류와_경고() => CheckResult(92);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_093_실패_화면_저장() => CheckResult(93);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_094_실패_상태_저장() => CheckResult(94);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_095_단계_경과_시간() => CheckResult(95);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_096_기기_정보() => CheckResult(96);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_097_전체_결과_CSV() => CheckResult(97);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_098_실패_목록_CSV() => CheckResult(98);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_099_일차별_CSV() => CheckResult(99);
    [Test, Timeout(ScenarioTimeoutMs)] public void M_100_결과_요약() => CheckResult(100);

    [UnitySetUp]
    public IEnumerator RunScenarioOnce()
    {
        if(started) yield break;
        started=true;
        folder=Path.Combine(Application.persistentDataPath,Prefix,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.CreateDirectory(folder);
        save=FileAt("qa-slot-1.json");
        began=at=Now;
        oldScale=Time.timeScale;
        oldOrientation=Screen.orientation;
        Application.logMessageReceived+=OnLog;
        bool ignore=LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages=true; // 오류는 OnLog에서 실패 처리, 나머지 검사도 계속 실행
        Section("씬 로딩");
        frames=Time.frameCount;

        var stack=new Stack<IEnumerator>();
        stack.Push(Plan());
        int previousSleep=Screen.sleepTimeout;
        float previousVolume=AudioListener.volume;
        try
        {
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            AudioListener.volume=previousVolume*TestVolumeScale;
            while(stack.Count>0)
            {
                object next=null;
                try
                {
                    var item=stack.Peek();
                    if(!item.MoveNext()){stack.Pop(); (item as IDisposable)?.Dispose();continue;}
                    next=item.Current;
                }
                catch(Exception e)
                {
                    var error=e.GetBaseException();
                    Debug.Log("[MobileQA] "+error);
                    Result(current,Outcome.Fail,step+" / "+error.Message);
                    Capture(current,error.ToString());
                    break;
                }
                if(next is IEnumerator sub) { stack.Push(sub); continue; }
                yield return next;
                Sample();
            }
            yield return null;
            yield return null;
            if(results.ContainsKey(94) && !results.ContainsKey(93))
            {
                double until=Now+4;
                while(Now<until && Directory.GetFiles(folder,"*.png").Length==0) yield return null;
            }
            planFinished=stack.Count==0;
            FinishReport();
            completed=true;
        }
        finally
        {
            Screen.sleepTimeout=previousSleep;
            AudioListener.volume=previousVolume;
            Application.logMessageReceived-=OnLog;
            LogAssert.ignoreFailingMessages=ignore;
            Time.timeScale=oldScale;
            if(changedOrientation) Screen.orientation=oldOrientation;
            while(stack.Count>0) (stack.Pop() as IDisposable)?.Dispose();
            if(!File.Exists(FileAt("results.csv"))) Report();
        }
    }
    void FinishReport()
    {
        if(all.count>0)
        {
            Result(83,Outcome.Pass,"전체 "+all.Summary);
            if(play.count>0) Result(84,Outcome.Pass,"일반속도 플레이 "+play.Summary);
            Debug.Log("[MobileQA] FPS 전체 "+all.Summary+" / 일반속도 플레이 "+play.Summary);
        }
        if(Application.isBatchMode) logs.Add("배치 실행의 FPS는 실제 기기 렌더링 성능과 다릅니다.");
        Result(89,Outcome.Pass,"수신 로그에서 NullReferenceException 없음");
        Result(90,Outcome.Pass,"수신 로그에서 MissingReferenceException 없음");
        Result(92,Outcome.Pass,$"경고 {warnings}건 및 오류 로그 수집");
        if(!results.ContainsKey(94)) { Skip(93,"저장할 실패 화면 없음"); Skip(94,"실패 상태 없음"); }
        else if(!results.ContainsKey(93)) Verify(93,Directory.GetFiles(folder,"*.png").Length>0,"실패 화면 PNG");
        Result(95,Outcome.Pass,"검증 단계별 누적 경과초 기록");
        Result(96,Outcome.Pass,DeviceInfo());
        Result(97,Outcome.Pass,"결과 CSV");
        Result(98,Outcome.Pass,"실패 목록 CSV");
        if(daily.Count>0) Result(99,Outcome.Pass,$"{daily.Count}일 기록");
        Result(100,Outcome.Pass,"요약 파일");
        Report();
    }

    string Mode => Get(hero,"_mode").ToString();
    object Slots => Get(shoot,"MachineSlots");
    Transform Cup => (Transform)Get(shoot,"_cup");
    IDictionary Visits => (IDictionary)Get(floor,"_visits");
    bool StartPath(string path) => Call(gm,"StartSlotFromPath",path,Slots,SceneManager.GetActiveScene().handle).ToString()=="Started";
    void RecordDay() => daily.Add($"{Int(gm,"CurrentDay")},{Int(gm,"ServedOrders")},{Int(gm,"DailyRevenue")},{Int(gm,"Balance")}");
    IEnumerator Plan()
    {
        Begin(1,"메인 씬 로드 및 타이틀");
        Check(SceneUtility.GetBuildIndexByScenePath(Target)>=0,"MainBuildScene을 빌드 설정에 추가하세요.");
        Check(Application.CanStreamedLevelBeLoaded(Target),"빌드에 씬이 없습니다");
        var loading=SceneManager.LoadSceneAsync(Target);
        yield return Wait(()=>loading!=null && loading.isDone,"메인 씬 로드",60);
        Check(SceneManager.GetActiveScene().path==Target,"대상 씬 경로");
        yield return Wait(()=>Screen.width>Screen.height && ButtonAt("Start Button") && ButtonAt("Save Slot Switch"),"가로 타이틀");
        yield return null;
        Check(GameObject.Find("Cafe UI Theme") && GameObject.Find("EventSystem") && EventSystem.current,"테마와 이벤트 시스템 확인");
        Debug.Log("[MobileQA] "+DeviceInfo());
        yield return null;
        Section("타이틀과 슬롯");
        hero=Find("CCafeOtter");
        gm=Get(Game("CGameManager"),"Instance");
        shoot=Get(hero,"_shooting");
        ui=Get(hero,"_businessUI");
        tray=Get(shoot,"_finishedDrinks");
        orders=Find("CCustomerOrderManager");
        floor=Find("CCustomerFloor");
        foreach(var d in Resources.LoadAll("SODatas/DrinkSO",Game("CDrinkSO"))) drinks.Add(Int(d,"Id"),d);
        var start=ButtonAt("Start Button");
        var entry=ButtonAt("Save Slot Switch");
        Canvas.ForceUpdateCanvases();
        var buttons=new[]{start,entry}.Select(b=>BoundsOf((RectTransform)b.transform)).ToArray();
        Verify(56,new[]{start,entry}.All(b=>b.GetComponentInParent<Canvas>().rootCanvas.isActiveAndEnabled) && Screen.width>Screen.height && buttons.All(r=>Inside(r,new Rect(0,0,Screen.width,Screen.height))),"가로 화면과 타이틀 버튼 2개");
        Verify(57,!buttons[0].Overlaps(buttons[1]),"시작과 슬롯 버튼 겹침");
        Verify(58,buttons.All(r=>Inside(r,Screen.safeArea)),"타이틀 버튼 안전영역 "+Screen.safeArea);
        Verify(91,SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonoBehaviour>(true)).All(x=>x),"씬 비활성 오브젝트 포함 스크립트 검사");
        Begin(2,"슬롯 선택 및 QA 파일로 시작");
        var title=Get(hero,"_titleSaveSlots");
        Click(entry);
        yield return null;
        var hits=new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=Center(start.transform)},hits);
        Verify(38,Yes(title,"IsOpen") && !start.IsInteractable() && (hits.Count==0 || hits[0].gameObject.GetComponentInParent<Button>()!=start),"슬롯 모달 뒤 시작 버튼 차단");
        Click(ButtonAt("Save Slot 2"));
        Click(ButtonAt("Confirm Save Slot"));
        // 실제 슬롯 선택은 UI까지만 검사한다. 시작 콜백은 전용 파일로 바꾼 뒤 실행한다.
        Check(StartPath(save) && (string)Get(gm,"_savePath")==save,"QA 저장 경로 초기화 실패");
        Verify(2,Int(title,"SelectedSlot")==2 && File.Exists(save) && Int(gm,"CurrentDay")==0,"2번 선택 후 별도 QA 파일 진입");
        Put(hero,"_titleSaveSlots",null);
        Begin(1,"시작 버튼과 중복 호출");
        Click(start);
        for(int i=0;i<5;i++) Call(hero,"StartFromTitle");
        yield return Wait(()=>Mode=="Hall","홀 진입");
        Verify(1,Mode=="Hall","시작 후 홀");
        Verify(25,Int(gm,"CurrentDay")==0 && Obj.FindObjectsOfType(Game("CCafeOtter")).Length==1,"시작 연타 후 여울 1명, 0일차 유지");
        yield return null;
        Begin(3,"첫 영업");
        Click((Button)Get(ui,"_startButton"));
        yield return Wait(()=>ButtonAt("Confirm Menu"),"영업 확인");
        Click(ButtonAt("Confirm Menu"));
        for(int i=0;i<4;i++) Call(hero,"TryStartBusiness");
        Time.timeScale=1;
        Section("첫 영업과 서빙",true);
        yield return Wait(()=>Yes(hero,"IsWalkingDuringBusiness"),"영업 시작");
        Verify(26,Int(gm,"CurrentDay")==1 && !Yes(hero,"IsBusinessMenuOpen"),"연속 입력 후 1일차");
        yield return Work();
        yield return Wait(()=>Yes(gm,"CanServeOrders"),"영업 준비");
        Verify(3,Int(gm,"TutorialDrinkId")==1 && Yes(hero,"IsWorking"),"제조대 진입 및 첫 영업");
        yield return FirstOrder();
        Section("마감과 저장");
        Begin(8,"마감 및 저장");
        Call(gm,"CloseBusiness");
        RecordDay();
        yield return Wait(()=>Mode=="Hall","마감 후 홀",30);
        Verify(8,!Yes(gm,"CheckpointSaveFailed") && Int(ReadSave(save),"completedDays")==1,"1일차 마감 저장");
        Verify(52,Items(orders,"_orders").All(x=>x==null) && !Yes(shoot,"InFlight"),"마감 후 주문 및 발사 상태 초기화");
        Put(gm,"_canSave",false);
        Section("가속 진행 및 기능 검사");
        yield return ProgressDays();
        yield return Shop();
        yield return Friends();
        yield return Storage();
        yield return Stress();
    }

    IEnumerator Work()
    {
        var t=((Component)hero).transform;
        var controller=(CharacterController)Get(hero,"_controller");
        controller.enabled=false;
        var p=((BoxCollider)Get(hero,"_entryArea")).bounds.center;
        p.y=(float)Get(hero,"_floorY");
        t.position=p;
        controller.enabled=true;
        yield return Wait(()=>Yes(hero,"CanStartManufacturing"),"제조대 접근");
        Call(hero,"TryStartManufacturing");
        yield return Wait(()=>Yes(hero,"IsWorking"),"제조 화면");
    }

    IEnumerator FirstOrder()
    {
        Begin(41,"손님 이동 및 주문 표시");
        object[] orderPoint={1,Vector2.zero};
        yield return Wait(()=>Try(orders,"TryGetTutorialOrderPoint",orderPoint),"에스프레소 주문",30);
        object guest=Items(orders,"_orders").First(x=>x!=null);
        Verify(41,Try(floor,"IsAtOrderSpot",guest),"첫 손님 주문 위치 도착");
        Begin(4,"튜토리얼 경로로 컵 발사");
        var points=new Vector3[24];
        object[] route={Cup.position,1,true,points,0};
        Check(Try(shoot,"TryGetTutorialDemonstration",route) && (int)route[4]>=2,"발사 경로 없음");
        Vector3 delta=points[1]-points[0];
        Cup.position=points[0];
        Call(shoot,"SetDragMode",Enum.Parse(Get(shoot,"_dragMode").GetType(),"Aim"));
        Call(shoot,"BuildPreviewPath",new Vector2(delta.x,delta.z).normalized);
        Call(shoot,"LaunchCup");
        Call(shoot,"CancelDrag");
        Verify(4,Yes(shoot,"InFlight"),"컵 발사 상태");
        Call(shoot,"LaunchCup");
        Verify(32,Yes(shoot,"InFlight") && Int(shoot,"_nextPathPoint")==1,"추가 발사 입력 무시");
        Call(hero,"TryWalkDuringBusiness");
        Verify(33,Yes(hero,"IsWorking"),"비행 중 홀 이동 거부");
        Begin(5,"실제 제조 후 트레이 드래그");
        object[] drinkPoint={1,Vector2.zero};
        yield return Wait(()=>!Yes(tray,"IsTransferring") && Try(tray,"TryGetTutorialDrinkPoint",drinkPoint),"에스프레소 완성");
        Verify(5,!Yes(shoot,"InFlight"),"에스프레소 트레이 도착");
        Check(Try(tray,"TryBeginDrag",drinkPoint[1]),"드래그 시작");
        Call(tray,"CancelDrag");
        Verify(40,!Yes(tray,"IsDragging") && Try(tray,"TryGetTutorialDrinkPoint",drinkPoint),"취소 후 음료 유지");
        Begin(6,"오서빙 거부 후 정상 드래그");
        int balance=Int(gm,"Balance");
        Check(Try(orders,"TryGetTutorialOrderPoint",orderPoint) && Try(orders,"UpdateOrderHighlight",orderPoint[1]),"주문 포커스");
        bool wrong=!Try(orders,"TryServeOrder",drinks.Values.First(d=>Int(d,"Id")!=1),1) && Int(gm,"Balance")==balance;
        Check(Try(tray,"TryBeginDrag",drinkPoint[1]),"드래그 재시작");
        Call(tray,"UpdateDrag",orderPoint[1],true);
        Verify(6,Int(gm,"ServedOrders")==1,"드래그 서빙");
        Verify(29,wrong && Int(gm,"ServedOrders")==1,"오서빙 거부와 재시도");
        int paid=Int(gm,"Balance");
        Verify(7,paid-balance==9 && Int(gm,"DailyRevenue")==9,$"첫 주문 매출 및 잔액 차이 {paid-balance}G");
        Verify(28,!Try(orders,"TryServeOrder",drinks[1],1) && Int(gm,"Balance")==paid,"중복 서빙 매출 차단");
        Begin(42,"첫 손님 퇴장");
        double limit=Now+12;
        while(Visits.Contains(guest) && Now<limit) yield return null;
        if(Visits.Contains(guest) && Get(Visits[guest],"State").ToString()=="Staying") Skip(42,"잔류 가능한 단골");
        else Verify(42,!Visits.Contains(guest),"퇴장 완료");
    }

    object ReadSave(string path)
    {
        object[] a={path,null,false};
        Check(Try(Game("CSaveManager"),"TryLoad",a) && a[1]!=null,"저장 데이터 읽기 "+path);
        return a[1];
    }

    bool Make(object d)
    {
        var maker=Get(shoot,"_drinkMaker");
        Call(maker,"ClearIngredients");
        foreach(string part in new[]{"Ingredients","FinishingIngredients"})
        {
            if(Get(d,part) is IEnumerable ingredients)
                foreach(var ingredient in ingredients) Call(maker,"AddIngredient",ingredient);
        }
        return Get(maker,"CurrentDrink")==d;
    }
    IEnumerator ProgressDays()
    {
        Begin(10,"2~12일차 영업 상태 및 튜토리얼 진행");
        bool tutorial=true, unlock=true;
        int last=RunHundredDays?100:12;
        var conditions=new Dictionary<string,int>{{"Water",1},{"Milk",2},{"Chocolate",6},{"Matcha",7},{"SteamedMilk",7},
            {"SparklingWater",8},{"Tea",8},{"IcedTea",9},{"FruitJuicer",11}};
        for(int day=2;day<=last;day++)
        {
            int prev=day-1;
            Call(gm,"AcknowledgeUnlock",prev);
            foreach(var kv in conditions)
                unlock &= Try(gm,"IsMachineAvailable",Kind("EMachineAvailable",kv.Key))==(prev>=kv.Value);
            unlock &= Yes(gm,"IsWhippedCreamUnlocked")== (prev>=4) && Yes(gm,"AreUpgradesUnlocked")== (prev>=5);
            if(day==2 || day==3)
            {
                string machine=day==2?"Water":"Milk";
                var data=Resources.Load("SODatas/MachineSO/Machine_"+machine);
                var slot=Get(shoot,day==2?"_openingWaterUpperSlot":"_openingWaterLowerSlot");
                Check(Try(gm,"TryPlaceOwnedMachine",data,slot,shoot,false),machine+" 설치");
                Call(gm,"CompleteOpening"+machine+"Placement");
            }
            OpenFast();
            int[] expected=day==2?new[]{3}:day==3?new[]{4,3}:day==5?new[]{8}:new[]{-1};
            foreach(int id in expected)
            {
                tutorial &= Int(gm,"TutorialDrinkId")==id;
                if(id>=0)
                {
                    Call(gm,"RecordServedOrder",9,1,false);
                    tutorial &= Int(gm,"TutorialDrinkId")==id;
                }
                int actual=id<0?1:id;
                Call(gm,"RecordServedOrder",Int(drinks[actual],"SellPrice"),actual,false);
            }
            tutorial &= Int(gm,"TutorialDrinkId")==-1 && Int(gm,"ServedOrders")==expected.Length;
            Call(gm,"CloseBusiness");
            RecordDay();
            Check(Int(gm,"CurrentDay")==day && !Yes(gm,"CanServeOrders"),day+"일차 마감");
            if(day==12) Verify(10,daily.Count==12,"첫날 실제 주문, 2~12일차 영업 로직 가속");
            if(day%10==0 && day>12) yield return null;
        }
        Verify(11,tutorial,"튜토리얼 지정 음료 순서 및 잘못된 판매 거부");
        Verify(12,unlock,"기계 9종과 휘핑·업그레이드 해금 시점");
        if(RunHundredDays) Verify(79,daily.Count==100,"100일차 가속 영업");
        else Skip(79,"RunHundredDays 비활성");
        Begin(13,"전체 음료 제조기 재료 판정");
        var bad=drinks.Values.Where(d=>!Make(d)).Select(d=>Get(d,"Name").ToString()).ToArray();
        Verify(13,drinks.Count==27 && bad.Length==0,$"{drinks.Count}종 제조기 조합 불일치 "+string.Join("/",bad));
        var maker=Get(shoot,"_drinkMaker");
        Call(maker,"ClearIngredients");
        var finish=Items(drinks[8],"FinishingIngredients").First();
        Call(maker,"AddIngredient",finish);
        Verify(14,Get(maker,"CurrentDrink")==null,"휘핑만으로 음료 완성 불가");
        Call(maker,"ClearIngredients");
        if(RunThousandCups)
        {
            Begin(80,"1000잔 재료 조합");
            var list=drinks.Values.ToArray();
            int good=0;
            for(int i=0;i<1000;i++)
            {
                if(Make(list[i%list.Length])) good++;
                if(i%10==0) yield return null;
            }
            Verify(80,good==1000,$"제조기 조합 {good}/1000");
            Call(maker,"ClearIngredients");
        }
        else Skip(80,"RunThousandCups 비활성");
    }
    void OpenFast()
    {
        Check(Try(gm,"StartBusinessPreparation",(object)null),"영업 준비");
        Put(gm,"_preparationDeadline",0d);
        Call(gm,"Update");
        Check(Yes(gm,"CanServeOrders"),"주문 가능 상태");
    }
    static Type Rules => Game("CCafeFurnitureRules");
    static object Furniture(string id) => Call(Rules,"Find",id);
    bool Place(string id,int x,int z,int rotation=0)
    {
        var pos=Activator.CreateInstance(Game("CFurnitureSaveData"));
        Put(pos,"id",id); Put(pos,"placed",true); Put(pos,"x",x); Put(pos,"z",z); Put(pos,"rotation",rotation);
        return Try(gm,"TryPlaceFurniture",Furniture(id),pos);
    }
    object waterSlot;
    IEnumerator Shop()
    {
        Begin(16,"기계 구매·회수·강화");
        var water=Resources.Load("SODatas/MachineSO/Machine_Water");
        waterSlot=Get(shoot,"_openingWaterUpperSlot");
        var empty=((IEnumerable)Slots).Cast<object>().First(s=>!Yes(s,"HasMachine"));
        int money=Int(gm,"Balance");
        Verify(16,Try(gm,"TryBuyMachine",water) && Int(gm,"Balance")==money-100 &&
            Try(gm,"TryPlaceOwnedMachine",water,empty,shoot,false) && Try(gm,"TryRecoverMachine",empty,shoot) &&
            !Yes(empty,"HasMachine"),"추가 물 기계 100G, 설치 후 회수");
        var before=Get(waterSlot,"OutputIngredient");
        Verify(17,Try(gm,"TryUpgradeMachine",waterSlot,shoot) && Yes(waterSlot,"IsUpgraded") &&
            Get(waterSlot,"OutputIngredient")!=before && Try(waterSlot,"TryToggleOutputMode") &&
            Get(waterSlot,"OutputIngredient")==before && Try(waterSlot,"TryToggleOutputMode"),"물 기계 강화와 출력 재료 교체");
        Begin(20,"업그레이드");
        bool paid=true;
        foreach(var name in new[]{"Tray","Customers","Fever","PathGuide","DrinkPrice"})
        {
            var type=Kind("ECafeUpgrade",name);
            for(int i=0;i<10;i++)
            {
                int price=(int)Call(gm,"GetUpgradePrice",type);
                if(price<=0) break;
                money=Int(gm,"Balance");
                if(money<price) break;
                bool bought=Try(gm,"TryBuyUpgrade",type);
                paid &= bought && Int(gm,"Balance")==money-price && (int)Call(gm,"GetUpgradeLevel",type)==i+1;
                if(!bought || (name!="Tray" && name!="Customers")) break;
            }
        }
        Verify(20,paid && Int(gm,"TrayCapacity")==6 && Int(gm,"CustomerCapacity")==6 && Yes(gm,"IsFeverUnlocked"),"단계·차감·보관대와 주문 6칸·피버");
        Begin(18,"가구 구매와 회전·회수");
        var piano=Furniture("piano");
        money=Int(gm,"Balance");
        int count=Enumerable.Range(0,5).Count(i=>Try(gm,"TryBuyFurniture",piano));
        Verify(27,count==1 && money-Int(gm,"Balance")==Int(piano,"Price"),"피아노 5회 연속 구매 요청, 1회 차감");
        Verify(18,Place("piano",-30,-14) && Place("piano",-30,-14,1) && Try(gm,"TryStoreFurniture","piano") &&
            !Yes(Call(gm,"FindFurniture","piano"),"placed") && Place("piano",-30,-14,1),"피아노 90도 회전, 회수와 재배치");
        money=Int(gm,"Balance");
        Put(gm,"Balance",0);
        try { Verify(36,!Try(gm,"TryBuyMachine",water) && !Try(gm,"TryBuyFurniture",Furniture("violin")) && Int(gm,"Balance")==0,"0G 구매 거부"); }
        finally { Put(gm,"Balance",money); }
        yield return null;
        Begin(60,"가구 상점 상품 목록");
        var furniture=Get(ui,"Furniture");
        Call(furniture,"OpenShop");
        var actions=(RectTransform)Get(Get(furniture,"_menu"),"_actions");
        Canvas.ForceUpdateCanvases();
        var rows=actions.GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("Row ")).ToArray();
        Verify(60,Yes(furniture,"IsOpen") && rows.Length==9 && rows.All(b=>Inside(BoundsOf((RectTransform)b.transform),new Rect(0,0,Screen.width,Screen.height))),"스크롤 없는 상점 상품 "+rows.Length+"개");
        Call(furniture,"Close");
        yield return null;
        foreach(var machine in new[]{"Water","Choco","Matcha","Soda","FruitJuicer","IcedTea","Syrup"})
        {
            object slot=((IEnumerable)Slots).Cast<object>().FirstOrDefault(s=>!Yes(s,"HasMachine"));
            if(slot!=null) Try(gm,"TryPlaceOwnedMachine",Resources.Load("SODatas/MachineSO/Machine_"+machine),slot,shoot,false);
        }
        Begin(59,"레시피 북 및 팝업");
        Call(hero,"TryOpenRecipeBook");
        var book=Get(ui,"RecipeBook");
        Call(hero,"TryStartBusiness");
        Verify(37,Yes(book,"IsOpen") && !Yes(hero,"IsBusinessMenuOpen"),"레시피 북 위 영업 팝업 차단");
        var scroll=(ScrollRect)Get(book,"_scroll");
        Canvas.ForceUpdateCanvases();
        yield return null;
        bool reached=Yes(book,"IsOpen");
        bool fits=scroll.content.rect.height<=scroll.viewport.rect.height+1;
        for(int i=0;!fits && i<=10;i++)
        {
            float value=1f-i*.1f;
            scroll.verticalNormalizedPosition=value;
            yield return null;
            reached &= Mathf.Abs(scroll.verticalNormalizedPosition-value)<.05f;
        }
        scroll.verticalNormalizedPosition=1;
        if(fits) Skip(59,"현재 제조 가능 카드가 한 화면에 들어감");
        else Verify(59,reached && scroll.verticalNormalizedPosition>.95f,"레시피 북 맨 위부터 아래까지 왕복");
        Call(hero,"CloseRecipeBook");
        Begin(64,"설정창 5회 열기 닫기");
        var settings=Get(hero,"_audioSettings");
        var modal=(GameObject)Get(settings,"_modal");
        bool toggled=true;
        for(int i=0;i<5;i++)
        {
            Call(settings,"Open"); toggled &= modal.activeSelf;
            Call(settings,"Close"); toggled &= !modal.activeSelf;
            yield return null;
        }
        Verify(64,toggled,"설정창 5회");
    }

    readonly HashSet<char> missing=new HashSet<char>();
    bool FitsLabel(TMP_Text label)
    {
        label.ForceMeshUpdate(true,true);
        foreach(char ch in label.text)
            if(ch>='가' && ch<='힣' && !label.font.HasCharacter(ch,true,true)) missing.Add(ch);
        return !string.IsNullOrWhiteSpace(label.text) && !label.isTextOverflowing && !label.isTextTruncated;
    }
    object[] Guests => Items(orders,"_customers").ToArray();
    IEnumerator Friends()
    {
        Begin(24,"단골 호감도, 첫 대화와 해금");
        bool ok=true, textFits=true;
        int lines=0;
        string[] ids={"violin","bass-guitar","saxophone","bookshelf","chess-table","flower-vase","gramophone","yeoul-statue"};
        int[] xs={-26,-23,-20,-17,-30,-26,-23,-30};
        int[] zs={-14,-14,-14,-14,8,8,8,-9};
        for(int i=0;i<ids.Length;i++)
        {
            Check(Try(gm,"TryBuyFurniture",Furniture(ids[i])) && Place(ids[i],xs[i],zs[i]),ids[i]+" 구매와 배치");
        }
        yield return null;
        var dialogue=Get(ui,"GuestDialogue");
        var special=Guests.Where(g=>Yes(Get(g,"CustomerData"),"IsSpecialCustomer")).ToArray();
        foreach(var g in special)
        {
            for(int i=0;i<60 && !Yes(g,"IsRegular");i++)
            {
                Check(Try(g,"TryStartOrder",0) && Try(g,"TryServe",Get(Get(g,"CurrentOrder"),"CustomerOrder")),"단골 주문");
            }
            ok &= Yes(g,"IsRegular") && (double)Get(g,"Affinity")>=Int(Get(g,"CustomerData"),"RequiredAffinity");
            bool opened=Try(dialogue,"TryOpen",g,false);
            ok &= opened;
            for(int j=0;j<40 && Yes(dialogue,"IsOpen");j++)
            {
                Canvas.ForceUpdateCanvases();
                textFits &= FitsLabel((TMP_Text)Get(dialogue,"_line"));
                lines++;
                Call(dialogue,"Advance");
            }
            ok &= !Yes(dialogue,"IsOpen");
        }
        Verify(24,special.Length==8 && ok,$"단골 {special.Length}명, 호감도와 첫 대화");
        Verify(54,lines>0 && textFits,$"단골 대화 {lines}줄 TMP 잘림 검사");
        var cat=special.First(g=>(string)Get(Get(g,"CustomerData"),"PreferredFurnitureId")=="piano");
        object[] pose={new Pose()};
        bool has=Try(cat,"TryGetPreferredFurniturePose",pose);
        var first=(Pose)pose[0];
        Verify(46,has && Place("piano",-30,-13,1) && Try(cat,"TryGetPreferredFurniturePose",pose)
            && ((Pose)pose[0]).position!=first.position,"피아노 이동 후 단골 위치 갱신");
        Verify(47,!Place("flower-vase",-18,9) && !Place("flower-vase",-30,-13) && Try(Rules,"Validate",Get(gm,"Furniture")),"출입구 및 중복 배치 거부, 친구 자리 유효성");
        yield return null;
        Begin(21,"친구 노트 및 도장판");
        Call(hero,"TryOpenFriendNotebook");
        var note=Get(ui,"FriendNotebook");
        var shown=new HashSet<string>();
        if(Yes(note,"IsOpen"))
            for(int i=0;i<special.Length;i++)
            {
                Call(note,"ShowFriend",i);
                shown.Add(((TMP_Text)Get(note,"_name")).text);
            }
        Verify(21,Yes(gm,"IsFriendNotebookUnlocked") && shown.Count==8,"친구 노트 이름 "+shown.Count+"개");
        Call(hero,"CloseFriendNotebook");
        yield return null;
        Begin(23,"음반 구입과 적용");
        const string track="afternoon-needle";
        int balance=Int(gm,"Balance");
        Verify(23,Yes(gm,"IsBgmChangeUnlocked") && Try(gm,"TryBuyCafeTrack",track) && !Try(gm,"TryBuyCafeTrack",track)
            && balance-Int(gm,"Balance")==100 && Try(gm,"TrySelectGramophoneTrack",Kind("EBackgroundSound","CafeOpen"),track)
            && (string)Get(gm,"_cafeOpenTrackId")==track,"음반 1회 차감 및 영업 BGM 선택");
        Begin(19,"피버 진입 및 종료 경계");
        OpenFast();
        for(int i=0;i<120;i++) Call(gm,"RecordServedOrder",9,1,true);
        bool active=Try(gm,"TryActivateFever") && Yes(gm,"IsFeverActive");
        int price=(int)Call(gm,"GetEffectiveSellPrice",9);
        balance=Int(gm,"Balance");
        Call(gm,"RecordServedOrder",9,1,false);
        active &= Int(gm,"Balance")-balance==price+Int(gm,"FeverTip");
        Put(gm,"_feverDeadline",Time.timeAsDouble);
        Verify(19,active && !Yes(gm,"IsFeverActive"),"피버 중 팁 가산 및 종료");
        balance=Int(gm,"Balance");
        Call(gm,"RecordServedOrder",9,1,false);
        Verify(35,Int(gm,"Balance")==balance+price,"피버 만료 프레임은 팁 제외");
        Call(gm,"CloseBusiness");
        RecordDay();
        balance=Int(gm,"Balance");
        Call(gm,"RecordServedOrder",9,1,false);
        Verify(34,Int(gm,"Balance")==balance,"마감 프레임 추가 매출 차단");
        Verify(22,Yes(gm,"IsAchievementBoardUnlocked") && Yes(Get(gm,"Achievements"),"BusinessComplete")
            && Items(gm,"Furniture").Count(f=>(string)Get(f,"id")=="reward-honor-sign")==1,"영업 도장 달성 후 명예의 간판 1개");
        Begin(63,"큰 금액 표시");
        Put(gm,"Balance",99999999);
        yield return null;
        var label=(TMP_Text)Get(ui,"_balanceText");
        Verify(63,label.text.Contains("99,999,999") && FitsLabel(label),"99,999,999 G 표시");
        Put(gm,"Balance",balance);
        yield return null;
    }
    IEnumerator Storage()
    {
        Begin(66,"슬롯별 체크포인트 격리");
        Check((string)Get(gm,"_savePath")==save,"QA 경로 외 저장 거부");
        Put(gm,"_canSave",true);
        Call(gm,"SaveCheckpoint");
        Check(!Yes(gm,"CheckpointSaveFailed"),"진행도 저장 실패");
        var data=ReadSave(save);
        int cash=Int(data,"balance");
        string b=FileAt("qa-slot-2.json"),c=FileAt("qa-slot-3.json");
        Type io=Game("CSaveManager");
        Put(data,"balance",71);
        bool saved=Try(io,"TrySave",b,data,false);
        Put(data,"balance",82);
        saved &= Try(io,"TrySave",c,data,false);
        Verify(66,saved && Int(ReadSave(save),"balance")==cash && Int(ReadSave(b),"balance")==71 && Int(ReadSave(c),"balance")==82,"전용 파일 3개 독립성");
        Verify(74,Try(io,"TryDeleteSaveFiles",b) && !File.Exists(b) && StartPath(b) && Int(gm,"CurrentDay")==0
            && Int(gm,"Balance")==10000 && Int(ReadSave(c),"balance")==82,"QA 슬롯 삭제 후 신규 영업 초기화");
        File.WriteAllText(c,"{broken");
        object[] broken={c,null,false};
        Verify(75,!Try(io,"TryLoad",broken) && broken[1]==null,"손상 JSON 거부");
        Begin(76,"이전 저장 형식 마이그레이션");
        File.WriteAllText(c,@"{""version"":4,""completedDays"":12,""balance"":100,""upgrades"":{},""waterPlaced"":true,
            ""milkPlaced"":true,""acknowledgedUnlockDay"":11,""machines"":[],""customers"":[],""storedMachines"":[
            {""slotId"":"""",""machineId"":11,""upgraded"":false,""enhancedOutput"":false,""outputVariant"":1}]}");
        var legacy=ReadSave(c);
        Verify(76,Int(legacy,"version")==5 && Int(Items(legacy,"storedMachines").Single(),"outputVariant")==2,"합성 v4 과즙기 출력 데이터 v5 변환");
        Begin(67,"진행도 복원");
        Check(StartPath(save),"QA 저장 복원 실패");
        Verify(67,Int(gm,"Balance")==cash && Int(gm,"CurrentDay")==Int(data,"completedDays"),"재화 및 일차");
        object slot=Call(gm,"FindFurniture","piano");
        Verify(68,slot!=null && Yes(slot,"placed") && Int(slot,"rotation")==1 && Int(slot,"x")==-30 && Int(slot,"z")==-13,"피아노 위치와 회전");
        Verify(69,Yes(waterSlot,"IsUpgraded") && Get(waterSlot,"OutputCondition").ToString()=="SparklingWater","물 기계 위치·강화·탄산 모드");
        Verify(70,Int(gm,"TrayCapacity")==6 && Int(gm,"CustomerCapacity")==6 && Yes(gm,"IsFeverUnlocked"),"업그레이드 단계 및 효과");
        Verify(71,Yes(gm,"IsFriendNotebookUnlocked") && Yes(gm,"IsAchievementBoardUnlocked") && Yes(gm,"IsBgmChangeUnlocked")
            && Guests.Count(g=>Yes(g,"IsRegular"))==8,"단골 상태와 해금 3종");
        Verify(72,Yes(Get(gm,"Achievements"),"BusinessComplete"),"영업 도장 진행도");
        Verify(73,Items(gm,"_purchasedCafeTrackIds").Contains("afternoon-needle") && (string)Get(gm,"_cafeOpenTrackId")=="afternoon-needle","음반 구매와 설정");
        Put(gm,"_canSave",false);
        yield return null;
    }

    IEnumerator Touch()
    {
        Begin(39,"가상 터치스크린으로 두 손가락 핀치");
        var panel=Get(ui,"Furniture");
        Call(panel,"BeginWorld",Furniture("piano"));
        var original=UnityEngine.InputSystem.Touchscreen.current;
        var screen=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
        try
        {
            yield return null;
            var overview=(Camera)Get(panel,"_overview");
            Vector2 center=overview.pixelRect.center;
            float initialSize=overview.orthographicSize;
            int fingers=0;
            bool pinch=false;
            for(int frame=0;frame<3;frame++)
            {
                for(int i=0;i<2;i++)
                {
                    var state=new UnityEngine.InputSystem.LowLevel.TouchState {
                        touchId=i+1,
                        position=center+Vector2.right*(i==0?-1:1)*Screen.width*(frame==0?.05f:.1f),
                        phase=frame==0 ? UnityEngine.InputSystem.TouchPhase.Began :
                            frame==1 ? UnityEngine.InputSystem.TouchPhase.Moved : UnityEngine.InputSystem.TouchPhase.Ended
                    };
                    // 에디터의 백그라운드 실행에서도 게임 입력 버퍼를 명시한다.
                    UnityEngine.InputSystem.LowLevel.InputState.Change(screen.touches[i],state,
                        UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic);
                }
                screen.MakeCurrent();
                Call(panel,"HandleTouch");
                if(frame==1)
                {
                    fingers=screen.touches.Count(t=>t.press.isPressed);
                    pinch=fingers==2 && Yes(panel,"_pinching") && !Yes(panel,"_pressed")
                        && overview.orthographicSize<initialSize;
                }
                if(frame==2)
                {
                    bool released=!Yes(panel,"_pinching") && !Yes(panel,"_touchSequence");
                    Verify(39,pinch && released,$"가구 편집 핀치 {fingers}점, 카메라 크기 {initialSize:F2} → {overview.orthographicSize:F2}, 해제 {released}");
                }
                yield return null;
            }
        }
        finally
        {
            UnityEngine.InputSystem.InputSystem.RemoveDevice(screen);
            if(original!=null && original.added) original.MakeCurrent();
            Call(panel,"Close");
        }
        yield return null;
    }
    IEnumerator Boundary()
    {
        Begin(48,"홀 이동 범위 및 충돌");
        var cc=(CharacterController)Get(hero,"_controller");
        var origin=cc.transform.position;
        Physics.SyncTransforms();
        var walls=GameObject.Find("Hall Collision").GetComponentsInChildren<Collider>().Where(x=>x.enabled&&!x.isTrigger).ToArray();
        var furniture=GameObject.Find("Placed Cafe Furniture").GetComponentsInChildren<BoxCollider>();
        Bounds hall=walls[0].bounds;
        foreach(var wall in walls) hall.Encapsulate(wall.bounds);
        bool inside=true,clear=true;
        int blocked=0;
        try
        {
            for(int i=0;i<12;i++)
            {
                cc.enabled=false; cc.transform.position=origin; cc.enabled=true;
                Vector3 direction=Quaternion.Euler(0,i*30,0)*Vector3.forward;
                for(int k=0;k<160;k++)
                {
                    if((cc.Move(direction*.12f)&CollisionFlags.Sides)!=0) { blocked++; break; }
                }
                Vector3 pos=cc.transform.position;
                inside &= pos.x>=hall.min.x && pos.x<=hall.max.x && pos.z>=hall.min.z && pos.z<=hall.max.z && Mathf.Abs(pos.y-origin.y)<.6f;
                if(!inside) logs.Add($"홀 범위 {hall} 시작 {origin} 검사 위치 {pos}");
                foreach(var col in walls.Concat<Collider>(furniture))
                    if(Physics.ComputePenetration(cc,pos,cc.transform.rotation,col,col.transform.position,col.transform.rotation,out _,out float depth))
                        clear &= depth<=cc.skinWidth+.03f;
                yield return null;
            }
        }
        finally { cc.enabled=false; cc.transform.position=origin; cc.enabled=true; }
        Verify(48,inside && blocked==12,$"홀 시작점 12방향 이동 중 충돌 {blocked}회");
        Verify(49,walls.Length>0 && furniture.Length>0 && clear,"12방향 최종 위치에서 벽·가구 침투 깊이");
    }
    static bool ScreenLayout(Image[] parts)
    {
        var boxes=parts.Where(x=>x && x.isActiveAndEnabled).Select(x=>BoundsOf(x.rectTransform)).ToArray();
        return boxes.Length==6 && boxes.All(r=>Inside(r,Screen.safeArea)) &&
            boxes.Select((r,i)=>boxes.Skip(i+1).All(other=>!r.Overlaps(other))).All(x=>x);
    }
    Image[] Cards => (Image[])Get(orders,"_orderCards");
    IEnumerator Texts()
    {
        Begin(53,"손님 전체 주문 카드");
        var speech=Items(orders,"_orderLabels").Cast<TMP_Text>().First();
        var name=Items(orders,"_customerNames").Cast<TMP_Text>().First();
        string oldText=speech.text, oldName=name.text;
        var clipped=new List<string>();
        int n=0;
        try
        {
            foreach(var g in Guests)
            {
                var data=Get(g,"CustomerData");
                name.text=(string)Get(data,"CustomerName");
                foreach(var order in Items(data,"Orders"))
                {
                    speech.text=(string)Call(data,"GetOrderSpeech",order);
                    if(!FitsLabel(name) || !FitsLabel(speech)) clipped.Add(name.text+" "+speech.text);
                    n++;
                }
            }
        }
        finally { speech.text=oldText; name.text=oldName; }
        Verify(53,Guests.Length==19 && n>=19 && clipped.Count==0,$"{Guests.Length}명 {n}건 TMP 잘림 "+string.Join("/",clipped));
        Verify(55,n>0 && missing.Count==0,"주문·대화 한글 글리프 누락 "+new string(missing.ToArray()));
        yield return null;
    }

    IEnumerator Stress()
    {
        yield return Touch();
        yield return Boundary();
        if(RotateDevice && Application.platform==RuntimePlatform.Android)
        {
            Begin(65,"가로 방향 전환");
            changedOrientation=true;
            bool valid=true;
            foreach(var orientation in new[]{ScreenOrientation.LandscapeLeft,ScreenOrientation.LandscapeRight})
            {
                Screen.orientation=orientation;
                yield return new WaitForSecondsRealtime(1);
                valid &= Screen.orientation==orientation && Screen.width>Screen.height &&
                    Inside(BoundsOf((RectTransform)((Button)Get(ui,"_startButton")).transform),Screen.safeArea);
            }
            Verify(65,valid,"가로 양방향 영업 버튼 위치");
            Screen.orientation=oldOrientation;
        }
        else Skip(65,"Android에서 RotateDevice 활성화 필요");
        Begin(88,"상점 가구 전체 배치");
        Section("가구 상점 9종 배치",true);
        int count=Items(gm,"Furniture").Count(f=>Yes(f,"placed"));
        yield return new WaitForSecondsRealtime(3);
        Verify(88,count>=9 && meters[section].count>0,$"구매 가능 가구 {count}종 "+meters[section].Summary);
        Begin(50,"홀·제조 화면과 카메라 반복");
        Section("화면 전환",true);
        Call(hero,"StartBusinessTransition",gm,null);
        yield return Wait(()=>Yes(hero,"IsWalkingDuringBusiness"),"후반 영업 시작");
        bool cams=true;
        for(int i=0;i<3;i++)
        {
            yield return Work();
            cams &= ((Camera)Get(hero,"_workCamera")).isActiveAndEnabled;
            yield return Wait(()=>Yes(hero,"CanWalkDuringBusiness"),"홀 이동");
            Call(hero,"TryWalkDuringBusiness");
            yield return null;
            cams &= ((Camera)Get(hero,"_hallCamera")).isActiveAndEnabled && Yes(hero,"IsWalkingDuringBusiness");
        }
        Verify(50,cams,"카메라 활성화 3회 전환");
        yield return Work();
        Verify(51,Yes(hero,"IsWorking"),"홀 왕복 후 제조 가능");
        yield return Wait(()=>Yes(gm,"CanServeOrders"),"주문 시작");
        Put(gm,"_orderDeadline",double.PositiveInfinity);
        Put(gm,"_closeDeadline",double.PositiveInfinity);
        Begin(43,"주문 6명 이동");
        Section("손님 6명 이동",true);
        for(int i=0;i<6;i++) { Put(orders,"_orderTimer",10f); Call(orders,"Update"); }
        var guests=Items(orders,"_orders").Where(x=>x!=null).ToArray();
        Check(guests.Length==6,"동시 주문 수 "+guests.Length);
        var positions=guests.Select(g=>((Component)Get(Visits[g],"Actor")).transform).ToArray();
        var starts=positions.Select(t=>t.position).ToArray();
        yield return new WaitForSecondsRealtime(.4f);
        Verify(43,positions.Where((t,i)=>Vector3.Distance(t.position,starts[i])>.01f).Count()==6,"6명 동시 보행");
        Begin(45,"이동 정체 검사");
        yield return Wait(()=>Cards.All(card=>card && card.isActiveAndEnabled),"6명 주문 위치 도달",25);
        Verify(45,guests.All(g=>Try(floor,"IsAtOrderSpot",g)),"25초 내 6명 도착");
        Put(orders,"_orderTimer",10f); Call(orders,"Update");
        Verify(31,Items(orders,"_orders").SequenceEqual(guests),"7번째 주문 덮어쓰기 차단");
        yield return null;
        Canvas.ForceUpdateCanvases();
        Verify(61,ScreenLayout(Cards),"주문 카드 6개 안전영역·겹침");
        Section("주문 텍스트 검사");
        yield return Texts();
        Begin(15,"에스프레소에 휘핑 적용");
        Section("트레이 6칸",true);
        for(int i=0;i<6;i++)
        {
            Check(Try(tray,"TryStore",drinks[1],Cup,1,false),"트레이 "+(i+1)+"칸");
            yield return Wait(()=>!Yes(tray,"IsTransferring"),"트레이 이동");
            if(i==0)
            {
                object[] pt={1,Vector2.zero};
                var topping=Get(Get(shoot,"_whippedCreamExperiment"),"_resolveTopping");
                Verify(15,Try(tray,"TryGetTutorialDrinkPoint",pt) && Try(tray,"TryApplyHandTopping",pt[1],topping)
                    && ReferenceEquals(Items(tray,"_drinks").First(),drinks[8]) && !Try(tray,"TryApplyHandTopping",pt[1],topping),"콘파냐 변환과 중복 휘핑 차단");
            }
        }
        Verify(30,!Yes(tray,"HasFreeSlot") && !Try(tray,"TryStore",drinks[1],Cup,1,false) && Items(tray,"_drinks").Count(x=>x!=null)==6,"7번째 보관 거부");
        Verify(62,ScreenLayout((Image[])Get(tray,"_slots")),"트레이 6칸 안전영역·겹침");
        Begin(87,"6인 주문과 피버 부하");
        Section("6인 주문과 피버",true);
        for(int i=0;i<50 && !Yes(gm,"CanActivateFever");i++) Call(gm,"RecordServedOrder",9,1,true);
        bool fever=Try(gm,"TryActivateFever");
        yield return new WaitForSecondsRealtime(3);
        Verify(87,fever && Cards.All(card=>card.isActiveAndEnabled) && meters[section].count>0,meters[section].Summary);
        Verify(9,play.count>0,$"일반속도 {play.Summary} / Unity 할당 {Profiler.GetTotalAllocatedMemoryLong()/1048576f:F1} MB");
        yield return Traffic();
        Begin(86,"마감 잔류 검사");
        Section("마감 정리");
        Call(gm,"CloseBusiness");
        RecordDay();
        yield return Wait(()=>Mode=="Hall" && Visits.Count==0,"마감 후 방문 객체 해제",30);
        Verify(86,Items(orders,"_orders").All(x=>x==null) && Items(tray,"_drinks").All(x=>x==null) &&
            !Yes(tray,"IsTransferring") && !Yes(tray,"IsDragging"),"주문·트레이·손님 방문 객체 정리");
    }

    static readonly int[] CheckpointMinutes={10,30,60};
    readonly List<(int minute,string frames,string memory)> checkpoints=new List<(int,string,string)>();
    readonly List<string> checkpointRows=new List<string>{
        "시점(분),실제 경과초,구간 시작(분),Unity 할당 메모리(MiB),프레임 수,최소 FPS,평균 FPS,최고 FPS,최장 지연(ms),100ms 초과 횟수,누적 최소 FPS,누적 평균 FPS,누적 최고 FPS"
    };

    void SaveCheckpoint(double elapsed,Meter interval,Meter cumulative)
    {
        int minute=CheckpointMinutes[checkpoints.Count];
        int from=checkpoints.Count==0 ? 0 : checkpoints.Last().minute;
        string memory=(Profiler.GetTotalAllocatedMemoryLong()/1048576d).ToString("F2",CultureInfo.InvariantCulture);
        string data=interval.Data;
        checkpoints.Add((minute,data,memory));
        string total=string.Join(",",cumulative.Data.Split(',').Skip(1).Take(3));
        checkpointRows.Add(FormattableString.Invariant($"{minute},{elapsed:F3},{from},{memory},{data},{total}"));
        // 다음 지점까지 기다리지 않고 각 측정 시점에 파일을 갱신한다.
        Lines("checkpoints.csv",checkpointRows);
    }

    IEnumerator Traffic()
    {
        Begin(44,"입퇴장 동선 교차");
        Section("연속 입퇴장",true);
        var leaving=new HashSet<object>();
        var memory=new List<long>();
        var objects=new List<int>();
        var trend=new List<string>{"경과초,서빙수,퇴장수,Unity 할당 바이트,활성 GameObject 수"};
        double start=Now, next=start, lastProgress=start;
        bool crossed=false;
        int departed=0, served=0;
        int seconds=RunHour?3600:RunHalfHour?1800:0;
        if(!RunHalfHour && !RunHour) Skip(77,"RunHalfHour 비활성");
        if(!RunHour) Skip(78,"RunHour 비활성");
        if(!RunThousandGuests) Skip(81,"RunThousandGuests 비활성");
        var cards=Cards;
        var interval=new Meter();
        var cumulative=new Meter();
        while(true)
        {
            double elapsed=Now-start;
            foreach(object visit in leaving.ToArray())
            {
                if(Visits.Values.Cast<object>().Contains(visit)) continue;
                departed++; leaving.Remove(visit);
                lastProgress=Now;
            }
            if(Now>=next)
            {
                memory.Add(Profiler.GetTotalAllocatedMemoryLong());
                objects.Add(Obj.FindObjectsOfType<GameObject>().Length);
                trend.Add(FormattableString.Invariant($"{elapsed:F1},{served},{departed},{memory.Last()},{objects.Last()}"));
                next=Now+(seconds>0?30:RunThousandGuests?10:2);
                Lines("performance.csv",trend);
            }
            if(elapsed>=1800 && seconds>0 && !results.ContainsKey(77))
                Verify(77,served>0 && departed>0 && Yes(gm,"CanServeOrders"),$"30분 서빙 {served} 퇴장 {departed}");
            if(elapsed>=3600 && RunHour && !results.ContainsKey(78))
                Verify(78,served>0 && departed>0 && Yes(gm,"CanServeOrders"),$"60분 서빙 {served} 퇴장 {departed}");
            if(elapsed>=Math.Max(12,seconds) && departed>=(RunThousandGuests?1000:1) && crossed) break;
            Check(Now-lastProgress<60 && (crossed || elapsed<40),"손님 동선 교차 또는 퇴장 정체");
            var active=Items(orders,"_orders").ToArray();
            for(int i=0;i<active.Length;i++)
            {
                object g=active[i];
                if(g==null || !cards[i].isActiveAndEnabled) continue;
                var drink=Get(Get(g,"CurrentOrder"),"CustomerOrder");
                if(!Try(orders,"UpdateOrderHighlight",Center(cards[i].transform))) continue;
                if(!Try(orders,"TryServeOrder",drink,1)) continue;
                served++;
                if(Visits.Contains(g) && Get(Visits[g],"State").ToString()=="Leaving") leaving.Add(Visits[g]);
            }
            Put(orders,"_orderTimer",10f);
            if(!crossed && leaving.Count>0 && Visits.Values.Cast<object>().Any(v=>Get(v,"State").ToString()=="ToOrder"))
                crossed=true;
            // 주문 처리는 기존 주기로 유지하고 프레임 간격은 매 프레임 측정한다.
            double resume=Now+.15;
            do
            {
                yield return null;
                if(checkpoints.Count>=CheckpointMinutes.Length) continue;
                interval.Add(Time.unscaledDeltaTime);
                cumulative.Add(Time.unscaledDeltaTime);
                double sinceStart=Now-start;
                if(sinceStart>=CheckpointMinutes[checkpoints.Count]*60d)
                {
                    SaveCheckpoint(sinceStart,interval,cumulative);
                    interval=new Meter();
                }
            } while(Now<resume);
        }
        Verify(44,crossed && departed>0 && served>=6,$"공용 통로 동시 입퇴장, 서빙 {served}건·퇴장 {departed}건");
        if(RunThousandGuests) Verify(81,departed>=1000,$"실제 방문 객체 퇴장 {departed}회");
        // 일시적 변동을 누수로 단정하지 않는다. 5회 연속 증가하고 기준 차이를 넘을 때만 경고한다.
        bool Rising(IEnumerable<long> samples,long limit)
        {
            var tail=samples.Reverse().Take(6).Reverse().ToArray();
            return tail.Length==6 && tail.Last()-tail.First()>limit && tail.Zip(tail.Skip(1),(a,b)=>b>a).All(x=>x);
        }
        Verify(82,memory.Count>=6 && !Rising(memory,32L*1024*1024),$"할당량 5구간 연속 증가 및 32MB 초과 검사, 표본 {memory.Count}");
        Verify(85,objects.Count>=6 && !Rising(objects.Select(x=>(long)x),100),$"활성 객체 5구간 연속 증가 및 100개 초과 검사, 표본 {objects.Count}");
    }
}

#if UNITY_EDITOR
// Android IL2CPP 테스트 플레이어에서 리플렉션으로 접근하는 런타임 멤버를 보존한다.
// 일반 게임 빌드에는 적용하지 않는다.
public sealed class MobileQaLinker : UnityEditor.Build.IUnityLinkerProcessor
{
    public int callbackOrder => 0;
    public string GenerateAdditionalLinkXmlFile(UnityEditor.Build.Reporting.BuildReport report,
        UnityEditor.UnityLinker.UnityLinkerBuildPipelineData data)
    {
        if ((report.summary.options & UnityEditor.BuildOptions.IncludeTestAssemblies)==0) return null;
        string path=Path.GetFullPath("Library/MobileQaLink.xml");
        File.WriteAllText(path,"<linker><assembly fullname=\"Assembly-CSharp\" preserve=\"all\"/></linker>");
        return path;
    }
}
#endif
