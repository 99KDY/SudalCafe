using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;
using Obj=UnityEngine.Object;

public partial class MobileAutoTest
{
    const string CoreStage="cafe_core_01", WoodStage="reflection_block_01";
    object Trick=>Get(gm,"TrickCafe");
    bool Cleared(string id)=>Try(gm,"IsTrickStageCleared",id);
    bool CanPick(string id)=>Try(gm,"CanSelectTrickCafeStage",id);

    // 진행도와 영업 상태는 QA 슬롯에서만 변경한다. 프레임을 넘기지 않아 자동 주문은 발생하지 않는다.
    void TrickCases()
    {
        Check((string)Get(gm,"_savePath")==save && Get(gm,"BusinessState").ToString()=="Closed","QA 슬롯의 마감 상태 필요");
        bool wasSaving=Yes(gm,"_canSave");
        string snapshot=FileAt("qa-trick-base.json"), cleared=FileAt("qa-trick-clear.json");
        void SaveAs(string path)
        {
            Put(gm,"_savePath",path);
            Put(gm,"_canSave",true);
            try { Call(gm,"SaveCheckpoint"); Check(!Yes(gm,"CheckpointSaveFailed") && System.IO.File.Exists(path),"QA 임시 저장 실패"); }
            finally { Put(gm,"_canSave",false); Put(gm,"_savePath",save); }
        }
        void Start(string id)
        {
            Check(Try(gm,"StartBusinessPreparation",null,id),"영업 준비 실패 "+id);
        }
        void Close(int served)
        {
            Put(gm,"BusinessState",Kind("EBusinessState","Open"));
            Put(gm,"ServedOrders",served);
            Call(gm,"CloseBusiness",true);
        }
        SaveAs(snapshot);
        try
        {
            Put(gm,"_trickCafeProgress",Activator.CreateInstance(Game("TrickCafeProgressData")));
            Probe(310,()=>!CanPick(WoodStage) && !CanPick("portal_04") && !CanPick("recipe_bomb_05") && !CanPick("portal_06"),"선행 미완료 상태의 실제 단계 잠금");
            Start(CoreStage);
            Verify(309,Yes(gm,"IsTrickCafeUnlocked") && Yes(Trick,"_isDayActive") && (string)Get(gm,"ActiveTrickCafeStageId")==CoreStage,"첫 단계 영업 준비 진입");
            Close(9);
            Verify(312,!Cleared(CoreStage) && !CanPick(WoodStage),"서빙 수 9로 마감 시 미달성");
            Start(CoreStage);
            Close(10);
            Verify(311,Cleared(CoreStage),"서빙 수 10으로 마감 시 클리어");
            Verify(313,CanPick(WoodStage) && CanPick("cream_day_02") && !CanPick("portal_04"),"직접 연결된 후속 단계만 열림");
            Probe(314,()=>{
                SaveAs(cleared);
                Put(gm,"_trickCafeProgress",Activator.CreateInstance(Game("TrickCafeProgressData")));
                try { return StartPath(cleared) && Cleared(CoreStage) && CanPick(WoodStage) && !Cleared(WoodStage); }
                finally { Put(gm,"_canSave",false); Put(gm,"_savePath",save); }
            },"QA 파일 재로드 후 클리어와 해금 복원");
            // 후속 기믹은 선행 기록을 별도 준비해 앞 검사 판정과 분리한다.
            foreach(string key in new[]{CoreStage,WoodStage,"portal_04"}) Call(gm,"TryRecordTrickStageClear",key);
            void Stage(string id,int first,int last,Action test)
            {
                if(!RangeSelected(first,last)) return;
                int n=selected.Where(x=>x>=first && x<=last).Min();
                try { Start(id); test(); }
                catch(Exception e){ Verify(n,false,id+" / "+e.GetBaseException().Message); }
                finally { Call(gm,"CloseBusiness",false); }
            }
            Stage("portal_04",316,324,()=>PortalCases(false));
            Stage("portal_06",318,320,()=>PortalCases(true));
            if(RangeSelected(325,326) || RangeSelected(334,336))
            {
                Start("recipe_bomb_05");
                try { StageBombCases(); }
                finally { Call(gm,"CloseBusiness",false); }
                Verify(335,NoBomb() && !Items(Trick,"_bombSpawns").Any(),"마감 시 비행·보관대·스폰 목록 정리");
            }
            Start(null);
            Verify(315,Get(gm,"ActiveTrickCafeStageId")==null && !Yes(Trick,"_isDayActive")
                && Get(gm,"BusinessState").ToString()=="Preparing","일반 영업 준비 복귀");
            Verify(336,NoBomb() && !Items(Trick,"_activeGimmicks").Any(),"다음 영업 준비 중 폭탄 없음");
        }
        finally
        {
            Call(gm,"CloseBusiness",false);
            try { Check(StartPath(snapshot),"QA 검사 전 상태 복원 실패"); }
            finally { Put(gm,"_savePath",save); Put(gm,"_canSave",wasSaving); }
        }
    }
    bool NoBomb()=>Get(shoot,"_flightBomb")==null && Items(tray,"_bombs").All(b=>b==null);
    static Vector2 XZ(Component c)=>new Vector2(c.transform.position.x,c.transform.position.z);
    // 합성한 짧은 경로 한 구간을 실제 MoveCup에 통과시킨다.
    Vector3 MoveThrough(Component target,Vector2 point,Vector2 offset,bool boundary)
    {
        var points=(Vector3[])Get(shoot,"_pathPoints");
        var steps=(Array)Get(shoot,"_steps");
        Vector3 entry=new Vector3(point.x,Cup.position.y,point.y);
        var exit=entry+new Vector3(offset.x,0,offset.y);
        var stepData=Activator.CreateInstance(steps.GetType().GetElementType());
        Put(stepData,"Target",target);
        Put(stepData,"Boundary",boundary);
        Put(stepData,"Exit",exit);
        Put(stepData,"Ratio",1f);
        steps.SetValue(Activator.CreateInstance(stepData.GetType()),0);
        steps.SetValue(stepData,1);
        points[0]=entry-Vector3.right;
        points[1]=entry;
        points[2]=exit+Vector3.right*2;
        Put(shoot,"_previewTrickCafe",Trick);
        Put(shoot,"_activeLaunchSpeed",1f);
        Put(shoot,"_distanceAlongSegment",0d);
        Put(shoot,"_pathPointCount",3);
        Put(shoot,"_nextPathPoint",1);
        Call(shoot,"MoveCup",1f);
        return Cup.position;
    }
    void PortalCases(bool single)
    {
        Call(Trick,"BeginPreview",8);
        var portal=Items(Trick,"_activeGimmicks").Cast<Component>().Single(p=>!single || !Yes(p,"InfiniteDurability"));
        Vector2 center=XZ(portal),offset=(Vector2)Get(portal,"ExitOffset");
        bool Contact(bool reverse,out Vector2 jump)
        {
            Vector2 at=center+(reverse?offset:Vector2.zero);
            object[] args={at-Vector2.right*.45f,Vector2.right,.65f,.04f,portal,null};
            bool hit=Try(Game("TrickCafePathSolver"),"TryGetBlockContact",args);
            jump=hit?(Vector2)Get(args[5],"PortalOffset"):Vector2.zero;
            return hit;
        }
        if(single)
        {
            Probe(318,()=>Contact(false,out _) && !Contact(true,out _),"단방향 포털 출구 진입 차단");
            Call(Trick,"ApplyGimmickHit",portal);
            Verify(319,Int(portal,"RemainingDurability")==2,"3회 중 첫 사용 차감");
            Call(Trick,"ApplyGimmickHit",portal);
            bool before=Yes(portal,"IsActive") && Int(portal,"RemainingDurability")==1;
            Call(Trick,"ApplyGimmickHit",portal);
            Verify(320,before && !Yes(portal,"IsActive") && Int(portal,"RemainingDurability")==0,"세 번째 사용 시 비활성");
            return;
        }
        Probe(317,()=>Contact(true,out var jump) && jump==-offset,"양방향 출구 역진입 오프셋");
        Probe(321,()=>{
            for(int i=0;i<20;i++) Call(Trick,"ApplyGimmickHit",portal);
            return Yes(portal,"IsActive") && Int(portal,"RemainingDurability")==int.MaxValue;
        },"무제한 포털 20회 접촉");
        Probe(323,()=>{
            var area=new Rect(center-Vector2.one*3,Vector2.one*6);
            Component Hit(object prev)=>(Component)Get(Call(Trick,"FindFirstContact",area,center-Vector2.right*.45f,Vector2.right,.04f,prev),"Gimmick");
            return Hit(null)==portal && Hit(portal)!=portal && Hit(null)==portal;
        },"연속 이동 중 동일 포털 제외 후 새 경로에서 재허용");
        var maker=Get(shoot,"_drinkMaker");
        Vector3 old=Cup.position;
        try
        {
            Check(Contact(false,out var jump),"포털 경로 접촉 없음");
            Make(drinks[1]);
            var before=Items(maker,"Ingredients").ToArray();
            var entry=center-Vector2.right*.45f;
            object contact=Call(Trick,"FindFirstContact",new Rect(center-Vector2.one*3,Vector2.one*6),entry,Vector2.right,.04f,null);
            Check(ReferenceEquals(Get(contact,"Gimmick"),portal),"포털 접촉 대상 확인");
            var at=(Vector2)Get(contact,"Position");
            Vector3 actual=MoveThrough(portal,at,(Vector2)Get(contact,"PortalOffset"),false);
            var landed=new Vector2(actual.x,actual.z);
            Verify(316,offset.sqrMagnitude>0 && landed==at+offset,"실제 이동 함수의 출구 좌표");
            Verify(322,before.Length>0 && before.SequenceEqual(Items(maker,"Ingredients")),"이동 전후 재료 일치");
            Verify(324,jump==offset && landed==at+jump && Int(shoot,"_nextPathPoint")==2,"충돌 예측 오프셋과 한 구간 이동 일치");
        }
        finally { Call(maker,"ClearIngredients"); Call(shoot,"ResetCup",old); }
    }

    void StageBombCases()
    {
        var bombs=Items(Trick,"_bombSpawns").Cast<Component>().ToArray();
        var old=Cup.position;
        var maker=Get(shoot,"_drinkMaker");
        try
        {
            Call(Trick,"BeginPreview",8);
            var b=bombs.First(x=>Yes(x,"IsActive"));
            Make(drinks[1]);
            MoveThrough(b,XZ(b),Vector2.zero,true);
            Verify(325,ReferenceEquals(Get(shoot,"_flightBomb"),b) && !Yes(b,"IsActive") && (double)Get(b,"Deadline")>Time.timeAsDouble,"충돌 처리 후 비행 컵에 타이머 연결");
            double deadline=(double)Get(b,"Deadline");
            bool expired=!Try(shoot,"TryExpireFlightBomb",deadline-.01) && Try(shoot,"TryExpireFlightBomb",deadline);
            Verify(326,expired && !Yes(shoot,"InFlight") && Get(shoot,"_flightBomb")==null && !Items(maker,"Ingredients").Any(),"만료 직전 보존·기한 도달 시 컵과 재료 초기화");
            Probe(334,()=>{
                if(bombs.Length!=2) return false;
                for(int i=0;i<8;i++)
                {
                    Call(Trick,"UpdateBombSpawns",Time.timeAsDouble+6+i);
                    if(!bombs.All(x=>Yes(x,"IsActive"))) return false;
                    Rect Area(Component x) {
                        object[] args={x,new Rect()};
                        Check(Try(Game("TrickCafePathSolver"),"TryGetWorldBounds",args),"폭탄 월드 영역");
                        return (Rect)args[1];
                    }
                    if(Area(bombs[0]).Overlaps(Area(bombs[1]))) return false;
                    if(i<7) { Call(b,"ApplyActualHit"); Call(b,"Arm",Time.timeAsDouble); Call(b,"FinishFuse"); }
                }
                return true;
            },"폭탄 2개 재생성 8회 영역 겹침");
            if(AnyOf(335,336))
            {
                Call(Trick,"BeginPreview",8);
                MoveThrough(b,XZ(b),Vector2.zero,true);
                Verify(335,Get(shoot,"_flightBomb")!=null,"마감 직전 폭탄 부착 확인");
            }
        }
        finally { Call(maker,"ClearIngredients"); Cup.position=old; }
    }

    Component ArmedBomb()
    {
        var stage=Resources.Load("SODatas/TrickCafeStageSO/Stage05_RecipeBomb",Game("CTrickCafeStageSO"));
        var p=Items(stage,"Placements").Single();
        var b=Obj.Instantiate((Component)Get(p,"Prefab"));
        try
        {
            Call(b,"Initialize",p);
            Check(Try(b,"ApplyActualHit"),"폭탄 접촉");
            Call(b,"Arm",Time.timeAsDouble);
            return b;
        }
        catch { Obj.Destroy(b.gameObject); throw; }
    }
    Component AttachServingBomb()
    {
        var b=ArmedBomb();
        try
        {
            int slot=Int(tray,"_dragIndex");
            ((Array)Get(tray,"_bombs")).SetValue(b,slot);
            return b;
        }
        catch { Obj.Destroy(b.gameObject); throw; }
    }
    void CheckDefused(Component b)
    {
        bool served=Int(gm,"ServedOrders")==1 && (double)Get(b,"Deadline")==0 && !Items(tray,"_bombs").Contains(b);
        Verify(329,served,"첫 서빙과 함께 해당 칸 폭탄 해제");
        Probe(330,()=>{
            int cash=Int(gm,"Balance");
            if(!served || !Try(b,"CanRespawn",Time.timeAsDouble+6)) return false;
            var cups=(Array)Get(tray,"_drinks");
            if(cups.GetValue(0)!=null) return false;
            try
            {
                // 만료 이벤트가 늦게 도착해도 같은 칸의 다음 음료는 살아 있어야 한다.
                cups.SetValue(drinks[1],0);
                Put(b,"Deadline",Time.timeAsDouble-.01);
                Call(tray,"CheckTrickBombs");
                return ReferenceEquals(cups.GetValue(0),drinks[1]) && Int(gm,"Balance")==cash && !Items(tray,"_bombs").Contains(b);
            }
            finally { cups.SetValue(null,0); Put(b,"Deadline",0d); }
        },"서빙 후 폭탄 연결이 남지 않고 재생성 가능");
    }
    IEnumerator TrayBombCases()
    {
        var bombs=new Component[2];
        var slots=new[]{-1,-1};
        Array At(string key)=>(Array)Get(tray,key);
        Check(Items(tray,"_drinks").All(x=>x==null),"폭탄 검사 전 빈 보관대 필요");
        try
        {
            for(int i=0;i<2;i++)
            {
                var b=bombs[i]=ArmedBomb();
                double deadline=(double)Get(b,"Deadline");
                Check(Try(tray,"TryStore",drinks[1],Cup,1,false),"폭탄 컵 보관");
                int k=slots[i]=Int(tray,"_transferSlot");
                Check(Try(tray,"BindTrickBomb",b),"폭탄 인계");
                yield return Wait(()=>!Yes(tray,"IsTransferring"),"폭탄 컵 이동");
                Verify(327,ReferenceEquals(At("_bombs").GetValue(k),b) && (double)Get(b,"Deadline")==deadline,"트레이 인계 전후 만료 시각 일치");
            }
            Call(tray,"UpdateBombGauges");
            object[] pt={1,Vector2.zero};
            bool drag=Try(tray,"TryGetTutorialDrinkPoint",pt) && Try(tray,"TryBeginDrag",pt[1]) && Int(tray,"_dragIndex")==slots[0];
            if(drag) Call(tray,"UpdateDrag",(Vector2)pt[1]+Vector2.right*50,false);
            int first=slots[0],second=slots[1];
            var gauge=At("_bombGauges").GetValue(first);
            bool shown=gauge!=null && ((RectTransform)Get(gauge,"_root")).gameObject.activeSelf;
            double kept=(double)Get(bombs[1],"Deadline");
            Put(bombs[0],"Deadline",Time.timeAsDouble-.01);
            Call(tray,"CheckTrickBombs");
            Verify(328,At("_drinks").GetValue(first)==null && At("_drinks").GetValue(second)!=null,"폭발 칸만 제거");
            Verify(331,(double)Get(bombs[0],"Deadline")==0 && (double)Get(bombs[1],"Deadline")==kept && ReferenceEquals(At("_bombs").GetValue(second),bombs[1]),"서로 다른 두 폭탄 시간 독립");
            Verify(332,drag && !Yes(tray,"IsDragging") && Int(tray,"_dragIndex")==-1,"폭발 즉시 드래그 취소");
            Verify(333,shown && !((RectTransform)Get(gauge,"_root")).gameObject.activeSelf,"폭발 전 게이지 표시·이후 숨김");
        }
        finally
        {
            Call(tray,"CancelDrag");
            for(int i=0;i<2;i++)
            {
                if(slots[i]>=0)
                {
                    Call(tray,"ClearTrickBomb",slots[i]);
                    At("_drinks").SetValue(null,slots[i]);
                    Call(tray,"RefreshSlot",slots[i]);
                }
                if(bombs[i]) Obj.Destroy(bombs[i].gameObject);
            }
        }
    }

    IEnumerator DirectCases(object f)
    {
        var cam=(Camera)Get(f,"_hallCamera");
        bool enabled=cam.enabled;
        var cameras=Obj.FindObjectsOfType<Camera>(true);
        var original=Call(gm,"FindFurniture","piano");
        string PoseOf(object x)=>Int(x,"x")+"/"+Int(x,"z")+"/"+Int(x,"rotation")+"/"+Yes(x,"placed");
        string saved=PoseOf(original);
        GameObject ghost=null;
        try
        {
            Call(f,"BeginWorld",Furniture("piano"),true);
            Check(Yes(f,"IsDirectPlacement"),"피아노 직접 배치 진입");
            var pos=Get(f,"_position");
            ghost=(GameObject)Get(f,"_ghost");
            Probe(343,()=>!((GameObject)Get(f,"_rotateKey")).activeSelf && !((GameObject)Get(f,"_placeKey")).activeSelf,"모바일 키보드 단축키 숨김");
            int rotation=Int(pos,"rotation");
            Call(f,"Rotate");
            Verify(337,Int(pos,"rotation")== (rotation+1)%4,"직접 배치 90도 회전");
            int turns=AnyOf(339,349)?20:1;
            bool stable=true;
            for(int i=0;i<turns;i++)
            {
                int before=Int(pos,"rotation");
                Call(f,"ToggleView");
                Verify(338,Int(pos,"rotation")==before && (Camera)Get(f,"_overview"),"탑뷰 전환 후 회전 유지");
                if(i==0 && selected.Contains(344))
                {
                    int x=Int(pos,"x");
                    Put(pos,"x",-9999);
                    bool invalid=!Try(f,"IsValid");
                    Call(f,"Commit");
                    Verify(344,invalid && ReferenceEquals(Get(f,"_position"),pos) && saved==PoseOf(Call(gm,"FindFurniture","piano")),"범위 밖 탑뷰 확정 거절");
                    Put(pos,"x",x);
                }
                Call(f,"ToggleView");
                stable &= Yes(f,"IsDirectPlacement") && Get(f,"_overview")==null && ReferenceEquals(Get(f,"_position"),pos);
                yield return null;
            }
            Verify(339,stable,"직접 배치와 탑뷰 20회 왕복");
            Verify(340,Try(f,"TryGoBack") && Get(f,"_editing")==null && saved==PoseOf(Call(gm,"FindFurniture","piano")),"직접 배치 취소 시 저장 좌표 유지");
        }
        finally { Call(f,"Close"); }
        yield return null;
        Verify(341,!ghost && Get(f,"_ghost")==null,"미리보기 삭제");
        Verify(342,cam && cam.enabled==enabled && Get(f,"_overview")==null,"홀 카메라 복구");
        Verify(349,!Obj.FindObjectsOfType<Camera>(true).Except(cameras).Any(),"전환 뒤 추가 카메라 잔존 없음");
    }

    bool GuestShaders()
    {
        // 타이틀에서는 제조 UI의 Start가 아직 실행되지 않을 수 있다.
        var catalog=Get(orders,"_customerCatalog") as Obj[];
        if(catalog==null || catalog.Length==0)
            catalog=Resources.LoadAll("SODatas/CustomerSO",Game("CCustomerSO"));
        Check(catalog.Length==19,"손님 등록 수 "+catalog.Length+" / 예상 19");
        var ids=new System.Collections.Generic.HashSet<int>();
        foreach(var data in catalog)
        {
            Check(data!=null,"손님 데이터 참조 누락");
            Check(ids.Add(Int(data,"CustomerID")),data.name+" / 중복 ID");
            var actor=(Component)Get(data,"ActorPrefab");
            Check(actor!=null,data.name+" / 손님 프리팹 누락");
            int count=0;
            foreach(var renderer in actor.GetComponentsInChildren<Renderer>(true))
            foreach(var material in renderer.sharedMaterials)
            {
                string where=data.name+" / "+actor.name+" / "+renderer.name;
                Check(material!=null,where+" / 재질 누락");
                var shader=material.shader;
                Check(shader!=null,where+" / "+material.name+" 셰이더 누락");
                Check(shader.isSupported && shader.name!="Hidden/InternalErrorShader",
                    where+" / "+material.name+" / "+shader.name+" / "+SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType);
                count++;
            }
            Check(count>0,data.name+" / "+actor.name+" 렌더러 재질 없음");
        }
        return true;
    }

    IEnumerator RenderCases()
    {
        if(selected.Contains(346))
        {
            double end=Now+5;
            while(Now<end && Evening()<.99f) yield return null;
            Verify(346,Evening()>=.99f,"영업 시작 전 저녁 조명");
        }
        if(!selected.Contains(350)) yield break;
        Begin(350,"그래픽 옵션 반복 전환");
        var screen=Game("CScreenFinish");
        var room=Game("CRoomLighting");
        bool bloom=Yes(screen,"BloomEnabled"),shadow=Yes(room,"LightweightShadowsEnabled");
        long start=Profiler.GetTotalAllocatedMemoryLong(),peak=start;
        try
        {
            for(int i=0;i<20;i++)
            {
                Call(screen,"SetBloomEnabled",i%2==0?!bloom:bloom);
                Call(room,"SetLightweightShadowsEnabled",i%2==0?!shadow:shadow);
                yield return null;
                peak=Math.Max(peak,Profiler.GetTotalAllocatedMemoryLong());
            }
        }
        finally { Call(screen,"SetBloomEnabled",bloom); Call(room,"SetLightweightShadowsEnabled",shadow); }
        long finish=Profiler.GetTotalAllocatedMemoryLong();
        Verify(350,finish>0 && Yes(screen,"BloomEnabled")==bloom && Yes(room,"LightweightShadowsEnabled")==shadow,
            $"설정 복구·Unity 할당 시작 {start/1048576f:F1} 최고 {peak/1048576f:F1} 종료 {finish/1048576f:F1} MB (증감 {(finish-start)/1048576f:F1} MB)");
    }
    float Evening()=>(float)Get(Get(Find("CCafeEvening"),"_room"),"Evening");

    IEnumerator MenuCacheCases()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        var screen=((Camera)Get(hero,"_hallCamera")).GetComponent(Game("CScreenFinish"));
        bool Cached()=>(RenderTexture)Get(screen,"_menuBackground")!=null;
        bool observed=false,released=true;
        int count=selected.Contains(347)?10:1;
        for(int i=0;i<count;i++)
        {
            try
            {
                Call(hero,"TryOpenRecipeBook");
                Check(Yes(Get(ui,"RecipeBook"),"IsOpen"),"레시피 북 열기 실패");
                for(int frame=0;frame<5 && !Cached();frame++) yield return null;
                observed|=Cached();
                if(i==0 && selected.Contains(348))
                {
                    bool had=Cached();
                    Call(screen,"OnApplicationPause",true);
                    bool clear=!Cached();
                    Call(screen,"OnApplicationPause",false);
                    yield return null;
                    yield return null;
                    if(!had) Skip(348,"메뉴 배경 캐시가 활성화되지 않음");
                    else Verify(348,clear && Cached() && Yes(screen,"HasMatchingBackground"),"일시정지 콜백 후 캐시 해제 및 화면 크기에 맞게 재생성");
                }
            }
            finally { Call(hero,"CloseRecipeBook"); }
            yield return null;
            yield return null;
            released &= !Cached();
        }
        if(selected.Contains(347) && !observed) Skip(347,"캐시 생성 조건 미충족");
        else Verify(347,released,"레시피 북 10회 개폐 후 메뉴 배경 렌더 텍스처 해제");
#else
        Block("모바일 플레이어 전용 배경 캐시",347,348);
        yield break;
#endif
    }

    // 패널 전환은 직접 수행한다. 화면 회전만으로는 통과하지 않는다.
    IEnumerator FoldCases()
    {
        Begin(351,"접은 상태에서 펼치기 → 다시 접기");
        var root=new GameObject("QA Fold Guide",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
        float scale=Time.timeScale;
        try
        {
            Time.timeScale=0f;
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32767;
            var mask=new GameObject("입력 보호",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            mask.transform.SetParent(root.transform,false);
            mask.rectTransform.anchorMin=Vector2.zero;
            mask.rectTransform.anchorMax=Vector2.one;
            mask.rectTransform.sizeDelta=Vector2.zero;
            mask.color=new Color(0,0,0,.25f);
            var target=new GameObject("터치 확인",typeof(RectTransform),typeof(Image),typeof(Button)).GetComponent<Button>();
            target.transform.SetParent(root.transform,false);
            var box=(RectTransform)target.transform;
            target.GetComponent<Image>().color=new Color(.02f,.29f,.25f,1);
            var label=new GameObject("안내",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(box,false);
            label.font=((TMP_Text)Get(ui,"_balanceText")).font;
            label.alignment=TextAlignmentOptions.Center;
            label.enableAutoSizing=true;
            label.fontSizeMin=12; label.fontSizeMax=56;
            label.raycastTarget=false;
            label.rectTransform.anchorMin=Vector2.zero; label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.sizeDelta=new Vector2(-24,-12);
            bool tap=false;
            target.onClick.AddListener(()=>tap=true);
            Vector2Int Size()=>new Vector2Int(Screen.width,Screen.height);
            float Shape(Vector2Int size)=>Mathf.Max(size.x,size.y)/(float)Mathf.Max(1,Mathf.Min(size.x,size.y));
            var initial=Size();
            var from=initial;
            int day=Int(gm,"CurrentDay"),cash=Int(gm,"Balance"),served=Int(gm,"ServedOrders");
            var ordersAtStart=Items(orders,"_orders").ToArray();
            var camera=(Camera)Get(shoot,"_viewCamera");
            var hud=((TMP_Text)Get(ui,"_balanceText")).canvas.rootCanvas;
            var slots=((Image[])Get(tray,"_slots")).Where(x=>x && x.isActiveAndEnabled).ToArray();
            var controls=Obj.FindObjectsOfType<Button>().Where(b=>b!=target && b.isActiveAndEnabled && b.IsInteractable()
                && b.GetComponentInParent<Canvas>() && Inside(BoundsOf((RectTransform)b.transform),Screen.safeArea)).ToArray();
            string history="시작 "+initial;
            for(int pass=0;pass<2;pass++)
            {
                label.text=pass==0?"기기를 펼쳐 주세요\n화면 변경을 기다리는 중":"기기를 다시 접어 주세요\n화면 변경을 기다리는 중";
                box.anchorMin=new Vector2(.15f,.39f); box.anchorMax=new Vector2(.85f,.61f);
                box.sizeDelta=Vector2.zero;
                double until=Now+60,stable=Now;
                var seen=from;
                bool changed=false;
                while(Now<until)
                {
                    yield return null;
                    var size=Size();
                    if(size!=seen) { seen=size; stable=Now; }
                    bool shape=pass==0?Shape(size)<Shape(initial)-.08f:
                        Shape(size)>Shape(from)+.08f && Mathf.Abs(Shape(size)-Shape(initial))<.12f;
                    if(shape && size!=from && Now-stable>=.8 && Application.isFocused) { changed=true; break; }
                }
                if(!changed)
                {
                    string reason=(pass==0?"펼치기":"다시 접기")+" 화면 비율 변화 미감지 (60초) / "+from+" → "+Size();
                    foreach(int id in Enumerable.Range(351,6))
                        if(selected.Contains(id)) Skip(id,reason);
                    yield break;
                }
                yield return null;
                Canvas.ForceUpdateCanvases();
                string detail=from+" → "+Size()+" / 안전영역 "+Screen.safeArea;
                logs.Add("폴더블 "+detail);
                history+=" → "+Size();
                Verify(351,true,history);
                var screen=new Rect(0,0,Screen.width,Screen.height);
                var visible=slots.Where(x=>x && x.isActiveAndEnabled).ToArray();
                Verify(352,hud && hud.isActiveAndEnabled && visible.Length>0 && visible.Length==slots.Length
                    && visible.All(x=>Inside(BoundsOf(x.rectTransform),screen)),"보관대 UI 재배치 "+detail);
                if(controls.Length==0 && selected.Contains(353)) Skip(353,"전환 전 활성 버튼 없음");
                else Probe(353,()=>controls.All(b=>b && b.isActiveAndEnabled && Inside(BoundsOf((RectTransform)b.transform),Screen.safeArea)),
                    "전환 전 안전영역 내 버튼 "+controls.Length+"개 유지 / "+detail);
                Verify(355,day==Int(gm,"CurrentDay") && cash==Int(gm,"Balance") && served==Int(gm,"ServedOrders")
                    && ordersAtStart.SequenceEqual(Items(orders,"_orders")) && Yes(gm,"CanServeOrders"),"일차·잔액·서빙·주문 유지 "+detail);
                Verify(356,camera && camera.isActiveAndEnabled && Inside(camera.pixelRect,screen) && Inside(Screen.safeArea,screen)
                    && Mathf.Abs(camera.aspect-camera.pixelWidth/(float)camera.pixelHeight)<.03f,"카메라 비율 및 안전영역 "+detail);
                if(selected.Contains(354))
                {
                    box.anchorMin=new Vector2(pass==0?.12f:.52f,.4f);
                    box.anchorMax=new Vector2(pass==0?.48f:.88f,.6f);
                    label.text="여기를 눌러 주세요\n터치 위치 확인";
                    tap=false;
                    until=Now+25;
                    while(!tap && Now<until) yield return null;
                    Verify(354,tap && Size()==seen,"실제 버튼 터치 "+detail);
                }
                from=seen;
            }
        }
        finally { root.SetActive(false); Obj.Destroy(root); Time.timeScale=scale; }
    }
}
