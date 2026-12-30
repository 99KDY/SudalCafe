using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;
using Obj = UnityEngine.Object;

// Android QA 전용. 운영 슬롯에 쓰지 않고 기존 시나리오가 만든 QA 데이터만 사용한다.
public partial class MobileAutoTest
{
    static readonly int[] orderSeconds={30,40,50,60,75,90,105,120,150,180};
    void CheckOrderClock(int day)
    {
        int i=Math.Min(day,10)-1;
        double end=(double)Get(gm,"_orderDeadline");
        double left=end-Time.timeAsDouble;
        Verify(177+i,!Yes(gm,"IsWaitingForTutorialServe") && Math.Abs(left-orderSeconds[i])<.01,
            $"{day}일차 신규 주문 구간 {left:F2}초 / 기대 {orderSeconds[i]}초");
        Verify(187,Math.Abs((double)Get(gm,"_closeDeadline")-end-15)<.01,$"{day}일차 주문 마감 후 정리 15초");
    }
    void CheckClosingBoundary()
    {
        Put(gm,"_orderDeadline",Time.timeAsDouble);
        Put(gm,"_closeDeadline",Time.timeAsDouble+15);
        int count=Int(gm,"ServedOrders");
        Call(gm,"RecordServedOrder",9,1,false);
        Verify(189,!Yes(gm,"IsTakingOrders") && Yes(gm,"IsClosing") && Yes(gm,"CanServeOrders")
            && Int(gm,"ServedOrders")==count+1,"마감 경계에서 신규 주문 중지, 잔여 주문 정산 가능");
        Put(gm,"_closeDeadline",Time.timeAsDouble);
        Call(gm,"Update");
        int balance=Int(gm,"Balance");
        Call(gm,"RecordServedOrder",9,1,false);
        Verify(190,Get(gm,"BusinessState").ToString()=="Closed" && !Yes(gm,"CanServeOrders")
            && balance==Int(gm,"Balance") && Int(gm,"ServedOrders")==count+1,"정리 종료 후 판매 차단");
    }

    static Type Locale=>Game("CLocale");
    static string Language=>(string)Get(Locale,"Language");
    static void LanguageTo(string code)=>Call(Locale,"SetLanguage",code);
    static void InEnglish(Action body)
    {
        string prior=Language;
        bool had=PlayerPrefs.HasKey("SudalCafe.Locale");
        try { LanguageTo("en"); Canvas.ForceUpdateCanvases(); body(); }
        finally
        {
            LanguageTo(prior);
            if(!had) { PlayerPrefs.DeleteKey("SudalCafe.Locale"); PlayerPrefs.Save(); }
        }
    }
    static long Bytes=>Profiler.GetTotalAllocatedMemoryLong();
    static string MemoryDelta(long before,long after)=>$"Unity 할당 {before/1048576d:F2} → {after/1048576d:F2} MiB";
    IEnumerator OptionsChecks()
    {
        var settings=Get(hero,"_audioSettings");
        if(RangeSelected(191,193) || AnyOf(200,263))
        {
            InEnglish(()=>{
                string Name()=>(string)Get(drinks[1],"Name");
                LanguageTo("ko");
                string ko=Name();
                LanguageTo("en");
                string en=Name();
                Verify(191,Language=="en" && !string.IsNullOrWhiteSpace(en) && en!=ko,"에스프레소 이름 "+ko+" → "+en);
                LanguageTo("ko");
                Verify(192,Language=="ko" && Name()==ko && ko!=en,"한국어 음료명 복귀");
                if(AnyOf(193,263))
                {
                    bool ok=true;
                    long start=Bytes;
                    for(int i=0;i<20;i++)
                    {
                        bool english=i%2==0;
                        LanguageTo(english?"en":"ko");
                        ok &= Name()==(english?en:ko);
                    }
                    Verify(193,ok && Language=="ko","언어 전환 20회와 음료명 확인");
                    Verify(263,ok,"언어 전환 20회 "+MemoryDelta(start,Bytes));
                }
                if(selected.Contains(200))
                {
                    var source=(IDictionary)Get(Locale,"_ko");
                    var translations=(IDictionary)Get(Locale,"_en");
                    var absent=source.Keys.Cast<string>().Where(k=>!string.IsNullOrWhiteSpace(source[k] as string)
                        && string.IsNullOrWhiteSpace(translations[k] as string)).ToList();
                    Verify(200,source.Count>0 && translations.Count>0 && absent.Count==0,
                        $"한국어 키 {source.Count}, 영어 누락 {absent.Count} "+string.Join(", ",absent.Take(6)));
                }
            });
        }
        if(RangeSelected(201,205))
        {
            bool supported=Yes(Game("CMobileDisplay"),"SupportsLightweight3D");
            if(!supported && selected.Contains(204)) Skip(204,"경량 3D 미지원 기기");
            bool Switch(string type,string flag,int times)
            {
                var target=Game(type);
                bool old=Yes(target,flag);
                try
                {
                    for(int k=0;k<times;k++)
                    {
                        bool next=k%2==0?!old:old;
                        Call(target,"Set"+flag,next);
                        if(Yes(target,flag)!=next) return false;
                    }
                    return true;
                }
                finally { if(Yes(target,flag)!=old) Call(target,"Set"+flag,old); }
            }
            bool Cycle(int times,int test)
            {
                bool ok=true;
                if(test==201 || test==205) ok &= Switch("CScreenFinish","BloomEnabled",times);
                if(test==202 || test==205) ok &= Switch("CRoomLighting","LightweightShadowsEnabled",times);
                if(test==203 || test==205) ok &= Switch("CSafeAreaMask","Enabled",times);
                if(supported && (test==204 || test==205)) ok &= Switch("CMobileDisplay","Lightweight3DEnabled",times);
                return ok;
            }
            for(int id=201;id<=205;id++)
            {
                if(!selected.Contains(id) || id==204 && !supported) continue;
                Probe(id,()=>Cycle(id==205?20:2,id),id==205?"지원 옵션별 20회 전환 후 복구":"옵션 상태 전환과 복구");
                yield return null;
            }
        }
        if(!RangeSelected(206,211)) yield break;
        Call(settings,"Open");
        try
        {
            var group=(CanvasGroup)Get(settings,"_settingsGroup");
            bool Quit()=>Yes(settings,"IsQuitConfirmationOpen");
            bool Modal()=>((GameObject)Get(settings,"_modal")).activeSelf;
            var button=(Button)Get(settings,"_quitButton");
            if(RangeSelected(206,210))
            {
                Click(button);
                Verify(206,Quit() && Modal(),"종료 확인창 표시");
                Verify(209,Quit() && !group.interactable && !group.blocksRaycasts && !button.IsInteractable(),"설정 입력 차단");
                var panel=Get(settings,"_quitConfirmation");
                for(int n=0;n<4;n++) Call(settings,"OpenQuitConfirmation");
                Verify(208,Quit() && panel==Get(settings,"_quitConfirmation"),"5회 요청 후 동일한 종료창");
                Click((Button)Get(settings,"_quitCancelButton"));
                Verify(207,!Quit() && Modal() && group.interactable && group.blocksRaycasts,"취소 후 설정 입력 복원");
                if(selected.Contains(210))
                {
                    Click(button);
                    bool visible=Quit();
                    Call(settings,"HandleBack",true);
                    Verify(210,visible && !Quit() && Modal(),"뒤로가기로 종료 확인만 취소");
                }
            }
            if(selected.Contains(211))
            {
                Begin(211,"언어 목록 뒤로가기");
                // 첫 활성화 직후 TMP_Dropdown.Start에서 페이드 처리를 초기화한다.
                yield return null;
                var dropdown=(TMP_Dropdown)Get(settings,"_languageDropdown");
                int value=dropdown.value;
                dropdown.Show();
                bool shown=dropdown.IsExpanded;
                Call(settings,"HandleBack",true);
                yield return new WaitForSecondsRealtime(.5f);
                Verify(211,shown && !dropdown.IsExpanded && dropdown.value==value && Modal(),"언어 목록만 닫기");
            }
        }
        finally { Call(settings,"CancelQuit"); Call(settings,"Close"); }
        yield return null;
    }
    void CheckModeMenu()
    {
        var menu=Get(ui,"Menu");
        bool Normal()=>Yes(menu,"IsOpen") && Get(menu,"SelectedStageId")==null && ((Button)Get(menu,"_startButton")).IsInteractable();
        Verify(212,Normal(),"기본 선택과 시작 버튼");
        var trick=(Button)Get(menu,"_trickButton");
        Verify(213,!Yes(gm,"IsTrickCafeUnlocked") && !trick.interactable &&
            ((Image)Get(menu,"_trickPreview")).sprite && FitsLabel((TMP_Text)Get(menu,"_trickStatus")),"잠금 아이콘과 안내");
        Verify(214,!Try(gm,"CanSelectTrickCafeStage","qa-locked") && !trick.IsInteractable() && Normal(),"잠금 스테이지 차단");
        int day=Int(gm,"CurrentDay"),cash=Int(gm,"Balance");
        int loops=selected.Contains(216)?10:selected.Contains(215)?1:0;
        for(int i=0;i<loops;i++)
        {
            Call(hero,"CancelBusinessMenu");
            bool closed=!Yes(menu,"IsOpen") && Int(gm,"CurrentDay")==day && Int(gm,"Balance")==cash;
            Verify(215,closed,"취소 후 일차와 잔액 불변");
            Call(hero,"TryStartBusiness");
            Verify(216,closed && Normal(),$"영업 창 취소 및 재진입 {i+1}회");
        }
    }
    void EnglishOrders()
    {
        InEnglish(()=>{
            var speech=Items(orders,"_orderLabels").Cast<TMP_Text>().First();
            var name=Items(orders,"_customerNames").Cast<TMP_Text>().First();
            string text=speech.text, who=name.text;
            int n=0; var bad=new List<string>();
            try
            {
                foreach(var g in Guests)
                {
                    var data=Get(g,"CustomerData");
                    name.text=(string)Get(data,"CustomerName");
                    foreach(var order in Items(data,"Orders"))
                    {
                        speech.text=(string)Call(data,"GetOrderSpeech",order);
                        if(!FitsLabel(name) || !FitsLabel(speech)) bad.Add(name.text);
                        n++;
                    }
                }
                Verify(195,Language=="en" && Guests.Length==19 && n==ExpectedOrderCount && bad.Count==0,$"영어 주문 {n}건, 잘림 {bad.Count} "+string.Join("/",bad.Take(5)));
            }
            finally { speech.text=text; name.text=who; }
        });
    }
    void EnglishRecipes()
    {
        InEnglish(()=>{
            var book=Get(ui,"RecipeBook");
            Call(hero,"TryOpenRecipeBook");
            try
            {
                Canvas.ForceUpdateCanvases();
                var cards=Items(book,"_cards").Where(c=>((GameObject)Get(c,"Root")).activeInHierarchy).ToArray();
                Verify(199,Yes(book,"IsOpen") && cards.Length>0 && cards.All(c=>FitsLabel((TMP_Text)Get(c,"Name"))
                    && FitsLabel((TMP_Text)Get(c,"Ingredients"))),$"표시 중인 영어 레시피 {cards.Length}장");
            }
            finally { Call(hero,"CloseRecipeBook"); }
        });
    }
    void LanguageProgress()
    {
        int cash=Int(gm,"Balance"),day=Int(gm,"CurrentDay");
        var before=FriendStates();
        string prior=Language;
        bool SameProgress()=>cash==Int(gm,"Balance") && day==Int(gm,"CurrentDay") && before.SequenceEqual(FriendStates());
        bool kept=false;
        InEnglish(()=>{ kept=Language=="en" && SameProgress(); });
        Verify(194,kept && Language==prior && SameProgress(),"영어 전환 및 원래 언어 복원 후 잔액·일차·단골 기록");
    }

    void EnglishPanel(int id)
    {
        InEnglish(()=>{
            if(id==196)
            {
                var dialogue=Get(ui,"GuestDialogue");
                var label=(TMP_Text)Get(dialogue,"_line");
                string original=label.text;
                int n=0,bad=0;
                try
                {
                    foreach(var g in Guests.Where(x=>Yes(Get(x,"CustomerData"),"IsSpecialCustomer")))
                    {
                        var data=Get(g,"CustomerData");
                        var lines=Items(data,"RegularFirstDialogue").Concat(Items(data,"RegularRepeatDialogue").SelectMany(seq=>Items(seq,"Lines")));
                        foreach(string line in lines)
                        {
                            if(string.IsNullOrWhiteSpace(line)) continue;
                            label.text=(string)Call(Locale,"Translate",line);
                            if(!FitsLabel(label)) bad++;
                            n++;
                        }
                    }
                    Verify(196,n>0 && bad==0,$"단골 첫 대화·반복 대사 {n}줄 중 잘림 {bad}");
                }
                finally { label.text=original; }
            }
            if(id==197)
            {
                Call(hero,"TryOpenFriendNotebook");
                try
                {
                    var note=Get(ui,"FriendNotebook");
                    Check(note!=null && Yes(note,"IsOpen"),"영문 친구 노트 열기 실패");
                    bool ok=true;
                    for(int i=0;i<8;i++)
                    {
                        Call(note,"ShowFriend",i);
                        Canvas.ForceUpdateCanvases();
                        ok &= FitsLabel((TMP_Text)Get(note,"_name")) && Items(note,"_drinks").All(d=>FitsLabel((TMP_Text)Get(d,"Name")));
                    }
                    Verify(197,ok,"영어 친구 노트 8명 이름과 음료명");
                }
                finally { Call(hero,"CloseFriendNotebook"); }
            }
            if(id==198)
            {
                Call(hero,"TryOpenAchievementBoard");
                try
                {
                    var board=Get(ui,"AchievementBoard");
                    Check(board!=null && Yes(board,"IsOpen"),"영문 도장판 열기 실패");
                    bool ok=true;
                    for(int tab=0;tab<3;tab++)
                    {
                        Call(board,"SelectTab",tab);
                        Canvas.ForceUpdateCanvases();
                        ok &= Items(board,"_stamps").All(s=>FitsLabel((TMP_Text)Get(s,"Title")) && FitsLabel((TMP_Text)Get(s,"Condition")));
                    }
                    Verify(198,ok,"영어 도장 3개 탭 제목과 조건");
                }
                finally { Call(hero,"CloseAchievementBoard"); }
            }
        });
    }

    // 순수 계산 및 리소스 검사는 화면 방향과 영업 진행에 의존하지 않는다.
    void NewFeatureChecks()
    {
        int Reward(double seconds)=>(int)Call(Game("COrderPatienceGauge"),"RewardPercent",seconds);
        Probe(266,()=>Reward(0)==120 && Reward(30)==120,"대기 0초·30초 120%");
        Probe(267,()=>Reward(30.01)==100 && Reward(45)==100 && Reward(45.01)==80 && Reward(59.99)==80,
            "30초 초과 100%, 45초 초과 80%");
        Probe(268,()=>Convert.ToDouble(Get(Game("COrderPatienceGauge"),"TimeoutSeconds"))==60,"주문 만료 기준 60초");
        object Def(string key)=>Call(gm,"GetUpgradeDefinition",Kind("ECafeUpgrade",key));
        double Interval(int ad,int fever)=>Convert.ToDouble(Call(gm,"VisitInterval",ad,fever));
        Probe(270,()=>{
            var ad=Def("Advertising");
            return Int(ad,"MaxLevel")==3 && Enumerable.Range(0,4).Select(i=>(int)Call(ad,"PriceForNextLevel",i))
                .SequenceEqual(new[]{80,150,250,0});
        },"광고 80·150·250 G, 최대 단계 구매가 0");
        Probe(271,()=>Enumerable.Range(0,4).All(i=>Interval(i,0)==6-.5*i),"광고 0~3단계 주문 간격 6·5.5·5·4.5초");
        Probe(272,()=>Enumerable.Range(0,4).All(i=>Enumerable.Range(1,3).All(j=>Interval(i,j)==6-.5*(i+j))),
            "광고와 피버 12개 조합의 주문 간격");
        Probe(273,()=>Enumerable.Range(0,4).All(i=>(int)Call(gm,"GetUpgradeValue",Kind("ECafeUpgrade","PathGuide"),i)==i+1),
            "안내선 기본 1회부터 최대 4회");
        Probe(274,()=>Int(Game("CGameManager"),"MachinePurchaseLimit")==2,"설치·보관 합산 상한 설정 2대");
        Probe(276,()=>Math.Abs(Convert.ToDouble(Get(floor,"_minimumSeatedDrinkSeconds"))-30)<.01,"특별 손님 최소 착석 시간 설정 30초");

        Obj[] stages=null;
        Obj[] Stages()=>stages??(stages=Resources.LoadAll("SODatas/TrickCafeStageSO",Game("CTrickCafeStageSO")));
        string[] keys={"cafe_core_01","cream_day_02","reflection_block_01","portal_04","recipe_bomb_05","portal_06"};
        Obj Stage(int i)=>Stages().Single(x=>(string)Get(x,"StageId")==keys[i]);
        Probe(277,()=>Enumerable.Range(0,3).All(i=>Yes(Stage(i),"IsReady") && Int(Stage(i),"RequiredServings")==10
            && (Sprite)Get(Stage(i),"Icon") && (Sprite)Get(Stage(i),"Preview")),"묘기카페 3종 ID·준비·목표 10잔·이미지");
        Probe(278,()=>!Items(Stage(0),"RequiredStageIds").Any() && new[]{1,2}.All(i=>
            Items(Stage(i),"RequiredStageIds").Cast<string>().SequenceEqual(new[]{keys[0]})),"첫 단계 완료 후 후속 두 단계 해금 조건");
        Probe(279,()=>Enumerable.Range(0,3).All(i=>{
            var menu=Items(Stage(i),"AllowedDrinks").ToArray();
            return menu.Length==new[]{3,5,0}[i] && menu.All(d=>d!=null && drinks.ContainsKey(Int(d,"Id")))
                && menu.Distinct().Count()==menu.Length && Yes(Stage(i),"ExcludeSpecialGuests")== (i==0);
        }),"스테이지별 메뉴 3종·5종·제한 없음과 특별 손님 제외 설정");
        Probe(280,()=>{
            var wall=Items(Stage(2),"Placements").Single(x=>(string)Get(x,"PlacementId")=="center_wall");
            return (Component)Get(wall,"Prefab") && (Vector2)Get(wall,"LocalXZ")==Vector2.zero && Yes(wall,"InfiniteDurability");
        },"중앙 장애물 프리팹·위치·무한 내구도");
        Probe(281,()=>{
            var progress=Activator.CreateInstance(Game("TrickCafeProgressData"));
            return !Try(progress,"TryMarkCleared"," ") && !Try(progress,"TryMarkCleared"," "+keys[0])
                && Try(progress,"TryMarkCleared",keys[0]) && !Try(progress,"TryMarkCleared",keys[0])
                && Try(progress,"IsCleared",keys[0]) && !Try(progress,"IsCleared",keys[1])
                && Items(progress,"clearedStageIds").Count()==1;
        },"독립 진행 데이터에서 공백·중복 클리어 거부");
        // 스테이지 데이터와 메인 씬 등록을 구분해서 검사한다.
        bool StageData(int i,params string[] required)=>Yes(Stage(i),"IsReady") && Int(Stage(i),"RequiredServings")==10
            && !string.IsNullOrWhiteSpace((string)Get(Stage(i),"FallbackName"))
            && !string.IsNullOrWhiteSpace((string)Get(Stage(i),"GimmickDescriptionKey"))
            && Items(Stage(i),"RequiredStageIds").Cast<string>().SequenceEqual(required);
        Probe(291,()=>StageData(3,keys[2]) && (Sprite)Get(Stage(3),"Icon") && (Sprite)Get(Stage(3),"Preview"),
            "포털 데이터 10잔·반사 블록 선행·이미지 연결");
        Probe(292,()=>{
            var p=Items(Stage(3),"Placements").Single();
            var portal=(Component)Get(p,"Prefab");
            return portal && Yes(portal,"IsPortal") && Yes(portal,"HasExitMarker")
                && (Vector2)Get(p,"LocalXZ")!=(Vector2)Get(p,"ExitLocalXZ")
                && Try(p,"IsValid") && Yes(p,"BidirectionalPortal") && Int(p,"Durability")==0 && Yes(p,"InfiniteDurability");
        },"4단계 양방향 포털·출구 연결·무제한");
        Probe(293,()=>StageData(4,keys[2]) && (Sprite)Get(Stage(4),"Icon") && (Sprite)Get(Stage(4),"Preview"),"폭탄 10잔·반사 블록 선행·이미지");
        Probe(294,()=>{
            var p=Items(Stage(4),"Placements").Single();
            var bomb=(Component)Get(p,"Prefab");
            return bomb && Get(bomb,"Kind").ToString()=="Bomb" && Try(bomb,"Valid",Int(p,"Durability"))
                && Int(p,"Durability")==1 && !Yes(p,"InfiniteDurability");
        },"레시피 폭탄 본체 연결·1회 제한");
        Probe(297,()=>Items(Find("CTrickCafeManager"),"_stages").SequenceEqual(keys.Select((_,i)=>(object)Stage(i))),
            "메인 씬 등록 6개와 리소스 참조·순서 일치");
        Probe(298,()=>{
            Call(Locale,"Get","ui.trickcafe.stage.bomb.name","");
            var ko=(IDictionary)Get(Locale,"_ko");
            var en=(IDictionary)Get(Locale,"_en");
            for(int i=0;i<keys.Length;i++)
            foreach(string field in new[]{"NameKey","DescriptionKey","GimmickDescriptionKey"})
            {
                string key=(string)Get(Stage(i),field);
                Check(!string.IsNullOrWhiteSpace(key),keys[i]+" / "+field+" 키 미지정");
                Check(ko.Contains(key) && en.Contains(key),key+" / "+(!ko.Contains(key)?"ko":"en")+" 키 누락");
                bool noKo=string.IsNullOrWhiteSpace((string)ko[key]);
                bool noEn=string.IsNullOrWhiteSpace((string)en[key]);
                // 크림 단계는 별도 기믹이 없어 양쪽 설명란을 함께 숨긴다.
                if(keys[i]=="cream_day_02" && field=="GimmickDescriptionKey" && noKo && noEn
                    && !Items(Stage(i),"Placements").Any()) continue;
                Check(!noKo && !noEn,key+" / "+(noKo?"ko ":"")+(noEn?"en ":"")+"문구 비어 있음");
            }
            return true;
        },"6개 스테이지의 이름·설명·기믹 문구 한영 등록");
        Probe(299,()=>StageData(5,keys[3]) && (Sprite)Get(Stage(5),"Icon") && (Sprite)Get(Stage(5),"Preview"),
            "6단계 10잔·4단계 선행·아이콘과 미리보기");
        Probe(300,()=>{
            var pair=Items(Stage(5),"Placements").OrderBy(p=>(string)Get(p,"PlacementId")).ToArray();
            var points=new HashSet<Vector2>();
            return pair.Length==2 && pair.Select((p,i)=>Try(p,"IsValid") && Yes(Get(p,"Prefab"),"IsPortal")
                && (string)Get(p,"PlacementId")=="gimmick_"+(i+1) && !Yes(p,"BidirectionalPortal")
                && Int(p,"Durability")== (i==0?0:3) && Yes(p,"InfiniteDurability")== (i==0)
                && points.Add((Vector2)Get(p,"LocalXZ")) && points.Add((Vector2)Get(p,"ExitLocalXZ"))).All(x=>x);
        },"단방향 포털 두 쌍·입출구 분리·무제한과 3회 제한");
        object BombPlacement()=>Items(Stage(4),"Placements").Single();
        Probe(301,()=>{
            var p=BombPlacement();
            var area=(Rect)Get(p,"BombSpawnArea");
            return Try(p,"IsValid") && Int(p,"BombCount")==2 && area.size==new Vector2(2,2)
                && area.center==(Vector2)Get(p,"LocalXZ") && (float)Get(p,"BombFuseSeconds")==5f
                && (float)Get(p,"BombRespawnSeconds")==5f;
        },"폭탄 2개·2×2 영역·폭발과 재생성 각 5초");
        bool BombCycle(bool respawn)
        {
            var p=BombPlacement();
            var bomb=Obj.Instantiate((Component)Get(p,"Prefab"));
            try
            {
                Call(bomb,"Initialize",p);
                if(!Try(bomb,"ApplyActualHit") || Yes(bomb,"IsActive")) return false;
                Call(bomb,"Arm",10d);
                Call(bomb,"Arm",12d);
                if((double)Get(bomb,"Deadline")!=15d || Try(bomb,"CanRespawn",16d)) return false;
                if(!respawn) return true;
                double now=Time.timeAsDouble;
                Call(bomb,"FinishFuse");
                return (double)Get(bomb,"Deadline")==0 && !Try(bomb,"CanRespawn",now+4.99d)
                    && Try(bomb,"CanRespawn",now+5d);
            }
            finally { Obj.Destroy(bomb.gameObject); }
        }
        Probe(302,()=>BombCycle(false),"복제 폭탄 첫 충돌 5초 뒤 만료·재점화로 연장 불가");
        Probe(303,()=>BombCycle(true),"복제 폭탄 해제 후 5초 전 재생성 차단·5초에 허용");
        Probe(304,()=>{
            object[] args={new Vector2(-2,0),Vector2.right,1f,0f,0f};
            if(!Try(Game("TrickCafeAreaMath"),"CutDisk",args) || (float)args[3]!=1f || (float)args[4]!=3f) return false;
            args[1]=Vector2.left;
            return !Try(Game("TrickCafeAreaMath"),"CutDisk",args);
        },"원형 충돌 진입 1·이탈 3·반대 방향 무시");
        Probe(305,()=>new[]{.89f,.93f,.95f,.95f}.Select((fill,i)=>
            Mathf.Approximately((float)Call(Game("CCupLiquidFinish"),"GetRecipeFill",i+2),fill)).All(x=>x),
            "재료 2~5개 수위 89·93·95·95%");
        Probe(295,()=>{
            string path=System.IO.Path.Combine(Application.temporaryCachePath,"qa-v5-"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                System.IO.File.WriteAllText(path,@"{""version"":5,""completedDays"":3,""balance"":80,""upgrades"":{},
                    ""waterPlaced"":true,""milkPlaced"":true,""acknowledgedUnlockDay"":3,""machines"":[],""storedMachines"":[],
                    ""customers"":[{""customerId"":58,""firstDialogueSeen"":false,""affinity"":3,""affinityHalf"":true},
                    {""customerId"":51,""firstDialogueSeen"":false,""affinity"":2,""affinityHalf"":false}]}");
                var data=ReadSave(path);
                var customers=Items(data,"customers").ToArray();
                return Int(data,"version")==6 && customers.Length==2
                    && (float)Get(customers.Single(x=>Int(x,"customerId")==58),"affinity")==3.5f
                    && (float)Get(customers.Single(x=>Int(x,"customerId")==51),"affinity")==2f;
            }
            finally { System.IO.File.Delete(path); }
        },"임시 v5 저장을 v6으로 변환할 때 반 칸·정수 호감도 보존");
        Probe(286,()=>new[]{Vector2.right,Vector2.up,new Vector2(-3,4)}.All(v=>
            (Vector2)Call(Game("TrickCafePathSolver"),"ReflectMirror",v)==-v.normalized),"거울 수평·수직·대각선 역반사");
        Probe(287,()=>{
            var card=Resources.Load<GameObject>("Prefabs/UI/NewDayTransition").GetComponentInChildren(Game("CNewDayCard"),true);
            return card && (CanvasGroup)Get(card,"_group") && (TMP_Text)Get(card,"_day") && (TMP_Text)Get(card,"_heading");
        },"새날 전환 카드의 캔버스와 일차·제목 연결");
        Probe(288,()=> (Transform)Get(floor,"_entranceDoor") && Math.Abs((float)Get(floor,"_doorOpenAngle"))>0,
            "출입문 회전 대상과 열림 각도");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Probe(290,()=>!Yes(gm,"IsDebugDayTwelveMode") && !Yes(Get(ui,"Menu"),"IsDebugSelectionOpen"),
            "기본 진입 시 12일차 디버그와 음료 선택창 비활성");
#else
        if(selected.Contains(290)) Skip(290,"개발 빌드 전용 디버그 메뉴");
#endif
    }

    void OrderSetupChecks()
    {
        Probe(275,()=>{
            var limits=Guests.Select(g=>Get(g,"CustomerData")).Where(d=>!Yes(d,"IsSpecialCustomer"))
                .Select(d=>Int(d,"RequiredRegularCount")).ToArray();
            return limits.Length==11 && Enumerable.Range(0,5).All(i=>limits.Count(n=>n<=i)==3+2*i);
        },"단골 0~4명일 때 일반 손님 자격 3·5·7·9·11명");
        Probe(289,()=>Items(orders,"_patienceGauges").Count(x=>x!=null)==6
            && new[]{"Ring","Happy","Neutral","Upset"}.All(name=>Resources.Load<Sprite>("Icon/Patience/"+name)),
            "주문 6칸 인내심 게이지와 감정 이미지 연결");
    }

    void CheckFeverTiers()
    {
        Begin(218,"피버 단계별 수치");
        var levels=(int[])Get(gm,"_upgradeLevels");
        int index=Convert.ToInt32(Kind("ECafeUpgrade","Fever"));
        int old=levels[index], cash=Int(gm,"Balance"),day=Int(gm,"CurrentDay");
        bool Near(string field,double expected)=>Math.Abs(Convert.ToDouble(Get(gm,field))-expected)<.001;
        try
        {
            for(int i=0;i<3;i++)
            {
                string label=$"피버 {i+1}단계 ";
                levels[index]=i+1;
                OpenFast();
                Verify(230,!Yes(gm,"IsFeverActive") && Int(gm,"_feverCharge")==0 && Near("FeverTimeLeft",0),label+"개점 초기화");
                Call(gm,"RecordServedOrder",9,1,false);
                int normal=Int(gm,"_feverCharge");
                Verify(218,normal==1000+250*i,label+"일반 충전 "+normal);
                Verify(221,!Try(gm,"TryActivateFever") && Int(gm,"_feverCharge")==normal,label+"충전 부족");
                Call(gm,"RecordServedOrder",9,1,true);
                int bonus=Int(gm,"_feverCharge")-normal;
                Verify(219,bonus==1500+375*i,label+"최소 반사 충전 "+bonus);
                for(int j=0;j<12;j++) Call(gm,"RecordServedOrder",9,1,false);
                Verify(220,Int(gm,"_feverCharge")==10000 && Near("FeverProgress",1),label+"게이지 상한");
                bool on=Try(gm,"TryActivateFever");
                var end=(double)Get(gm,"_feverDeadline");
                Verify(222,on && !Try(gm,"TryActivateFever") && (double)Get(gm,"_feverDeadline")==end,label+"중복 실행 차단");
                int seconds=new[]{15,20,30}[i];
                Verify(223,on && Math.Abs(end-Time.timeAsDouble-seconds)<.01,label+seconds+"초");
                int balance=Int(gm,"Balance"),tip=new[]{2,3,5}[i];
                Call(gm,"RecordServedOrder",9,1,false);
                Verify(224,on && Int(gm,"Balance")-balance==(int)Call(gm,"GetEffectiveSellPrice",9)+tip,label+"팁 "+tip+"G");
                Verify(225,on && Near("CupLaunchSpeedMultiplier",new[]{1.15,1.25,1.5}[i]),label+"발사 배율");
                Verify(226,on && Near("CustomerOrderInterval",5.5-.5*i),label+"주문 간격");
                Probe(269,()=>{
                    double start=(double)Get(gm,"FeverStartedAt");
                    double Delta(double a,double b)=>(double)Call(gm,"GetOrderPatienceDelta",a,b);
                    // 절대 시각의 덧셈·뺄셈으로 생기는 1µs 이하의 반올림 오차만 허용한다.
                    double before=Delta(start-4,start),during=Delta(start,start+4);
                    double boundary=Delta(end-2,end+2),whole=Delta(start-2,end+2);
                    double expected=4+seconds*.5;
                    bool Close(double actual,double target)=>Math.Abs(actual-target)<=1e-6;
                    string detail=$"{label}활성 {on} / 시작 {start:G17} 종료 {end:G17} / 인내심 실제·기대(초) "+
                        $"시작 전 {before:G17}/4, 진행 {during:G17}/2, 종료 경계 {boundary:G17}/3, 전체 {whole:G17}/{expected}";
                    logs.Add("M-269 "+detail);
                    if(!on || !Close(before,4) || !Close(during,2) || !Close(boundary,3) || !Close(whole,expected))
                        throw new InvalidOperationException(detail);
                    return true;
                },label+"피버와 겹친 구간만 인내심 소모 절반");
                Probe(285,()=>{
                    int unit=(int)Call(gm,"GetEffectiveSellPrice",9);
                    foreach(int rate in new[]{120,100,80})
                    {
                        int cashBefore=Int(gm,"Balance"),salesBefore=Int(gm,"DailyRevenue");
                        Call(gm,"RecordServedOrder",9,1,false,rate);
                        int reward=(unit*rate+99)/100+tip;
                        if(Int(gm,"Balance")-cashBefore!=reward || Int(gm,"DailyRevenue")-salesBefore!=reward) return false;
                    }
                    return on;
                },label+"인내심 배율 올림 후 팁 별도 가산");
                Put(gm,"_feverDeadline",Time.timeAsDouble);
                Verify(227,on && Near("CupLaunchSpeedMultiplier",1),label+"만료 후 속도");
                Verify(228,on && Near("CustomerOrderInterval",6),label+"만료 후 6초");
                Put(gm,"_feverDeadline",end);
                bool during=Yes(gm,"IsFeverActive");
                Call(gm,"CloseBusiness");
                Verify(229,during && !Yes(gm,"IsFeverActive") && !Yes(gm,"CanServeOrders"),label+"마감 시 종료");
            }
            OpenFast();
            Verify(230,!Yes(gm,"IsFeverActive") && Int(gm,"_feverCharge")==0 && Near("FeverTimeLeft",0),"다음 영업 피버 초기화");
        }
        finally
        {
            Call(gm,"CloseBusiness");
            levels[index]=old;
            Put(gm,"Balance",cash);
            Put(gm,"CurrentDay",day);
        }
    }

    object Special(string furniture)=>Guests.First(g=>(string)Get(Get(g,"CustomerData"),"PreferredFurnitureId")==furniture);
    static bool Delta(object g,double amount)
    {
        double prior=(double)Get(g,"Affinity");
        return ServeFriend(g) && (double)Get(g,"Affinity")==prior+amount;
    }
    object[] Instruments=>Enum.GetValues(Game("EBandInstrument")).Cast<object>().ToArray();
    bool Enabled(object id)=>Try(Sound,"IsBandInstrumentEnabled",id);
    void Enable(object id,bool on)=>Call(Sound,"SetBandInstrumentEnabled",id,on);
    void AffinityBefore()
    {
        // 이 시점에는 피아노만 배치되어 있다.
        Probe(231,()=>Delta(Special("bookshelf"),1),"책장 미설치 보리 +1");
        Probe(233,()=>Yes(Call(gm,"FindFurniture","piano"),"placed") && Delta(Special("violin"),1),"피아노만 있을 때 바이올린 선호 손님 +1");
        Probe(234,()=>{
            var bori=Special("bookshelf");
            for(int i=0;i<10 && !Yes(bori,"HasMaxAffinity");i++) if(!ServeFriend(bori)) return false;
            return Yes(bori,"NeedsPreferredFurniture") && !Yes(bori,"IsRegular");
        },"배치 전 호감도 최대");
        Probe(239,()=>Instruments.All(id=>{
            Enable(id,true);
            return !Try(Sound,"IsBandInstrumentUnlocked",id) && !Enabled(id);
        }),"잠긴 악기 4종 활성화 거부");
    }
    void AffinityAfter(object[] special)
    {
        Probe(232,()=>special.Length==8 && Delta(Special("piano"),2.5),"피아노 설치 후 소담 +2.5");
        Probe(234,()=>{
            var g=Special("bookshelf");
            bool started=Try(g,"TryStartOrder",0);
            return started && Yes(g,"IsRegular") && Try(g,"TryServe",Get(Get(g,"CurrentOrder"),"CustomerOrder"));
        },"책장 설치 후 다음 주문에서 단골 등록");
    }
    void DialogueChecks(object[] special)
    {
        var lines=new List<string>();
        string Next(object guest)
        {
            object[] args={false,lines,null};
            return Try(guest,"TryGetDialogue",args)?args[2].ToString():"Empty";
        }
        Probe(235,()=>special.Length==8 && special.All(g=>Try(Progress,"HasSeenRegularFirstDialogue",GuestId(g))
            && Next(g)=="None" && lines.Count>0),"단골 8명 첫 대화 완료 후 반복 대화");
        if(!RangeSelected(236,238)) return;
        var guest=Special("piano");
        var source=(Obj)Get(guest,"CustomerData");
        var clone=Obj.Instantiate(source);
        var snapshot=Call(Progress,"Capture");
        bool heard=Yes(guest,"_heardPerformance");
        try
        {
            const string marker="QA 연주 대사";
            Put(clone,"_firstPerformanceDialogue",new List<string>{marker});
            Put(guest,"_customerData",clone);
            Put(guest,"_heardPerformance",false);
            Verify(238,Next(guest)!="FirstPerformance" && !lines.Contains(marker),"QA 임시 대사 / 연주 미감상");
            Call(guest,"ReportHeardPerformance");
            bool first=Next(guest)=="FirstPerformance" && lines.SequenceEqual(new[]{marker});
            Verify(236,first,"QA 임시 대사 / 최초 감상 분기");
            if(first) Call(guest,"CompleteDialogue",Kind("EGuestDialogueCompletion","FirstPerformance"));
            Verify(237,first && Try(Progress,"HasSeenFirstPerformanceDialogue",GuestId(guest))
                && Next(guest)!="FirstPerformance" && !lines.Contains(marker),"QA 임시 대사 / 재출력 차단");
        }
        finally
        {
            Put(guest,"_customerData",source);
            Put(guest,"_heardPerformance",heard);
            Call(Progress,"Restore",snapshot);
            Obj.Destroy(clone);
        }
    }
    void CheckInstrumentUnlock(ref object muted)
    {
        if(muted!=null) return;
        muted=Instruments.FirstOrDefault(Enabled);
        if(muted!=null) Enable(muted,false);
    }
    void BandChecks(object muted)
    {
        var ids=Instruments;
        Verify(245,muted!=null && !Enabled(muted) && ids.Count(Enabled)==3,"이후 3종 해금에도 먼저 끈 악기 유지");
        if(muted!=null) Enable(muted,true);
        var original=ids.Select(Enabled).ToArray();
        try
        {
            for(int mask=0;mask<16;mask++)
            {
                int n=0;
                for(int j=0;j<ids.Length;j++)
                {
                    bool on=(mask&(1<<j))!=0;
                    if(on) n++;
                    Enable(ids[j],on);
                }
                bool ok=ids.Length==4 && ids.Select((id,j)=>Enabled(id)==((mask&(1<<j))!=0)).All(x=>x);
                if(n>=2) Verify(238+n,ok,$"악기 {n}종 조합 {mask}");
                if(n==0) Verify(244,ok,"전체 끄기");
            }
            foreach(var id in ids)
            {
                Enable(id,false);
                Verify(243,!Enabled(id) && ids.Count(Enabled)==3,id+"만 끄기");
                Enable(id,true);
            }
        }
        finally { for(int j=0;j<ids.Length;j++) Enable(ids[j],original[j]); }
    }
    void SlotPreferenceChecks()
    {
        Type io=Game("CSaveManager");
        string key=(string)Get(io,"LastSlotKey");
        bool had=PlayerPrefs.HasKey(key);
        int prior=PlayerPrefs.GetInt(key);
        try
        {
            Probe(246,()=>new[]{2,3,1}.All(i=>{ Call(io,"RememberStartedSlot",i); return Int(io,"LastStartedSlot")==i; }),"마지막 시작 슬롯 설정값 2→3→1");
            Probe(247,()=>{
                int valid=Int(io,"LastStartedSlot");
                foreach(int bad in new[]{-1,0,4,int.MaxValue})
                {
                    if(Try(io,"IsValidSlot",bad)) return false;
                    Call(io,"RememberStartedSlot",bad);
                    if(Int(io,"LastStartedSlot")!=valid) return false;
                }
                return true;
            },"범위 밖 번호 거부");
        }
        finally
        {
            if(had) PlayerPrefs.SetInt(key,prior); else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
    void InvalidSaves()
    {
        bool Valid(object d)=>Try(gm,"ValidateCheckpoint",d,Slots,null);
        void Reject(int id,Action<object> alter,string message)
        {
            Probe(id,()=>{
                var copy=ReadSave(save);
                if(!Valid(copy)) return false;
                alter(copy);
                return !Valid(copy);
            },"메모리 사본 거부 / "+message);
        }
        Reject(248,x=>Put(x,"balance",-1),"잔액 -1");
        Reject(249,x=>Put(x,"completedDays",int.MaxValue),"일차 정수 상한");
        Reject(250,x=>((IDictionary)Get(x,"upgrades"))[Kind("ECafeUpgrade","DrinkPrice")]=4,"판매가 강화 4단계");
        Reject(251,x=>{ var users=(IList)Get(x,"customers"); users.Add(users[0]); },"손님 중복");
        Reject(252,x=>Put(Items(x,"machines").First(m=>Int(m,"machineId")>0),"machineId",999999),"없는 기계");
        Reject(253,x=>Put(Items(x,"furniture").First(f=>Yes(f,"placed")),"x",9999),"가구 영역 이탈");
        Reject(254,x=>Put(x,"machines",null),"기계 목록 누락");
    }

    bool frameDistribution,sampleMemory;
    long peakBytes;
    readonly Dictionary<string,int> errorCounts=new Dictionary<string,int>();
    void ExtraPerformanceReport()
    {
        if(frameDistribution && samples.Count>0)
        {
            Verify(256,true,$"일반속도 {samples.Count}프레임 평균 {samples.Average()*1000:F2}ms");
            foreach(int fps in new[]{30,20})
            {
                int low=samples.Count(t=>t>1d/fps+1e-7);
                Verify(fps==30?257:258,true,$"{fps} FPS 미만 {low}/{samples.Count} ({100d*low/samples.Count:F2}%)");
            }
            int stalls=samples.Count(x=>x>=1d);
            Verify(259,stalls==0,$"일반속도 1초 이상 지연 {stalls}회");
        }
        Verify(260,peakBytes>0,$"프레임 표본 최대 Unity 할당 {peakBytes/1048576d:F2} MiB");
        Verify(265,errorCounts.Count==0,errorCounts.Count==0?"오류·예외 0건":string.Join(", ",errorCounts.Select(kv=>kv.Key+" "+kv.Value+"건")));
    }
    void ManufactureMemory()
    {
        var recipes=drinks.Values.ToArray();
        long start=Bytes;
        int made=0;
        for(int i=0;i<100;i++) if(Make(recipes[i%recipes.Length])) made++;
        Call(Get(shoot,"_drinkMaker"),"ClearIngredients");
        Verify(261,made==100,$"제조 판정 {made}/100 "+MemoryDelta(start,Bytes));
    }
    static int SceneObjects()=>Resources.FindObjectsOfTypeAll<GameObject>().Count(x=>x.scene.IsValid());
    IEnumerator PopupObjects()
    {
        var settings=Get(hero,"_audioSettings");
        var modal=(GameObject)Get(settings,"_modal");
        bool ok=true;
        int before=SceneObjects();
        for(int i=0;i<100;i++)
        {
            Call(settings,"Open"); ok &= modal.activeSelf;
            Call(settings,"Close"); ok &= !modal.activeSelf;
            yield return null;
        }
        yield return null;
        int after=SceneObjects();
        Verify(262,ok,$"설정창 100회 씬 객체 {before} → {after} (변화 {after-before})");
    }
    IEnumerator FurnitureObjects()
    {
        yield return null;
        int before=SceneObjects();
        bool ok=true;
        for(int i=0;i<20;i++)
        {
            ok &= Try(gm,"TryStoreFurniture","piano");
            yield return null;
            ok &= Place("piano",-30,-14,1);
            yield return null;
        }
        yield return null;
        int after=SceneObjects();
        Verify(264,ok,$"피아노 회수·재배치 20회 씬 객체 {before} → {after} (변화 {after-before})");
    }
}
