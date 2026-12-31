using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Obj=UnityEngine.Object;

public partial class MobileAutoTest
{
    readonly List<string> graphicsLog=new List<string>();
    int ignoreGraphicsThrough=-1;

    void GraphicsResult(int id,bool ok,string detail)
    {
        graphicsLog.Add($"M-{id} {(ok?"OK":"CHECK")} {detail}");
        if(selected.Contains(id)) Result(id,ok?Outcome.Pass:Outcome.Fail,detail);
    }

    void BackgroundSetup()
    {
        string gpu=SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType;
        graphicsLog.Add(DeviceInfo()+" / Unity "+Application.unityVersion+" / development="+Debug.isDebugBuild);
        graphicsLog.Add("GPU "+gpu+" / "+SystemInfo.graphicsDeviceVendor+" / "+SystemInfo.graphicsDeviceVersion);
        graphicsLog.Add($"Shader level {SystemInfo.graphicsShaderLevel}, maxTexture {SystemInfo.maxTextureSize}, color {QualitySettings.activeColorSpace}, quality {QualitySettings.GetQualityLevel()}");
        graphicsLog.Add("background regions: top-left origin, 56x42 samples per region. Flag if >=2 regions have brightness SD <14 and edge ratio <3.5%, or any region >8% magenta.");
        GraphicsResult(357,SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null
            && !string.IsNullOrEmpty(SystemInfo.graphicsDeviceName),gpu);
        try
        {
            var room=Find("CRoomLighting");
            var renderers=room.GetComponentsInChildren<MeshRenderer>(true)
                .Where(x=>x.GetComponent<MeshFilter>() && x.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var shaders=new HashSet<Shader>();
            int missing=0,slots=0;
            foreach(var renderer in renderers)
            {
                var mats=renderer.sharedMaterials;
                if(mats.Length==0) { missing++; graphicsLog.Add(renderer.name+" / 재질 슬롯 없음"); }
                foreach(var mat in mats)
                {
                    slots++;
                    if(!mat) { missing++; graphicsLog.Add(renderer.name+" / 재질 누락"); continue; }
                    shaders.Add(mat.shader);
                    if(!mat.shader || !mat.shader.isSupported || mat.shader.name=="Hidden/InternalErrorShader")
                        graphicsLog.Add(renderer.name+" / "+mat.name+" / "+(mat.shader?mat.shader.name:"셰이더 누락"));
                }
            }
            GraphicsResult(359,slots>0 && missing==0,$"{room.name} 메시 {renderers.Length}개, 재질 슬롯 {slots}개, 누락 {missing}개");
            void CheckShader(Component owner,string field,string fallback)
            {
                var shader=(Shader)Get(owner,field);
                if(!shader) shader=Shader.Find("Hidden/SudalCafe/RoastHouse/"+fallback);
                graphicsLog.Add(owner.name+" "+field+"="+(shader?shader.name:"누락"));
                shaders.Add(shader);
            }
            CheckShader(room,"_sunDepthShader","Sun Depth");
            foreach(var effect in Obj.FindObjectsOfType(Game("CScreenFinish"),true).Cast<Component>())
            {
                CheckShader(effect,"_finishShader","Screen Finish");
                CheckShader(effect,"_normalsShader","Screen Normals");
            }
            foreach(var shader in shaders)
                graphicsLog.Add(shader?shader.name+" supported="+shader.isSupported:"셰이더 참조 없음");
            bool paint=shaders.Any(x=>x && x.name=="SudalCafe/RoastHouse/Room Paint");
            int unsupported=shaders.Count(x=>!x || !x.isSupported || x.name=="Hidden/InternalErrorShader");
            GraphicsResult(358,paint && unsupported==0,$"Room Paint 연결 {paint}, 셰이더 {shaders.Count}종, 누락·미지원 {unsupported}종");
            graphicsLog.Add("Room shadow gather="+Get(room,"_gatherShadows")+" / blendDepth="+Get(room,"_blendDepth"));
        }
        catch(Exception ex)
        {
            graphicsLog.Add(ex.GetBaseException().Message);
            foreach(int id in new[]{358,359})
                if(!results.ContainsKey(id)) GraphicsResult(id,false,"배경 확인 실패 / "+ex.GetBaseException().Message);
        }
        try
        {
            bool Support(RenderTextureFormat fmt)=>SystemInfo.SupportsRenderTextureFormat(fmt);
            foreach(var fmt in new[]{RenderTextureFormat.ARGB32,RenderTextureFormat.Depth,RenderTextureFormat.ARGBHalf,
                RenderTextureFormat.RGB111110Float,RenderTextureFormat.RHalf,RenderTextureFormat.RFloat})
                graphicsLog.Add("RenderTexture "+fmt+" supported="+Support(fmt));
            bool light=Support(RenderTextureFormat.RGB111110Float) || Support(RenderTextureFormat.ARGBHalf);
            bool depth=Support(RenderTextureFormat.RFloat) || Support(RenderTextureFormat.RHalf);
            GraphicsResult(360,light && depth,$"조명 포맷 지원 {light} / 그림자 포맷 지원 {depth} (대체 포맷 포함)");
        }
        catch(Exception ex){ GraphicsResult(360,false,ex.GetBaseException().Message); }
    }

    IEnumerator BackgroundFrame(int shot,string name,string label)
    {
        int analysis=shot+1;
        Begin(selected.Contains(shot)?shot:analysis,label+" 배경 진단");
        if(Application.isBatchMode || SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            Block("화면 캡처 불가능한 실행 환경",shot,analysis);
            yield break;
        }
        // 전환 효과가 끝난 프레임을 사용한다. 동기 GPU 읽기 및 PNG 압축은 FPS 집계에서 제외한다.
        yield return new WaitForSecondsRealtime(shot==363?1.6f:.65f);
        yield return new WaitForEndOfFrame();
        Texture2D image=null;
        string file=name+".png";
        try
        {
            image=ScreenCapture.CaptureScreenshotAsTexture();
            Check(image && image.width>0 && image.height>0,"빈 화면 캡처");
            byte[] png=image.EncodeToPNG();
            Check(png!=null && png.Length>8,"PNG 인코딩 실패");
            File.WriteAllBytes(FileAt(file),png);
            GraphicsResult(shot,true,$"{label} {file} {image.width}×{image.height}");
            bool ok=BackgroundPixels(image.GetPixels32(),image.width,image.height,shot,out string metrics);
            GraphicsResult(analysis,ok,label+" / "+(ok?"뚜렷한 이상 징후 없음":"배경 이상 의심, 원본 확인 필요")+" / "+metrics+" / "+file);
        }
        catch(Exception ex)
        {
            string message=label+" / "+ex.GetBaseException().Message;
            if(!File.Exists(FileAt(file))) GraphicsResult(shot,false,message);
            GraphicsResult(analysis,false,"화면 분석 불가 / "+message);
        }
        finally
        {
            if(image) Obj.Destroy(image);
            ignoreGraphicsThrough=Time.frameCount+2;
        }
        try
        {
            graphicsLog.Add($"{label} {Screen.width}x{Screen.height} / safe={Screen.safeArea} / scale={ScalableBufferManager.widthScaleFactor:F2}x{ScalableBufferManager.heightScaleFactor:F2}");
            graphicsLog.Add($"Bloom={Yes(Game("CScreenFinish"),"BloomEnabled")} / shadowLite={Yes(Game("CRoomLighting"),"LightweightShadowsEnabled")} / 3D lite={Yes(Game("CMobileDisplay"),"Lightweight3DEnabled")}");
            foreach(var cam in Camera.allCameras)
            {
                var fx=cam.GetComponent(Game("CScreenFinish"));
                graphicsLog.Add($"{cam.name} rect={cam.pixelRect} HDR={cam.allowHDR} orthographic={cam.orthographic} mask={cam.cullingMask}");
                if(fx) graphicsLog.Add($"ScreenFinish light={Get(fx,"_lightFormat")} separateShade={Get(fx,"_separateShade")} material={Get(fx,"_finish")}");
            }
        }
        catch(Exception ex){ graphicsLog.Add("설정 기록 오류 "+ex.GetBaseException().Message); }
        yield return null;
    }

    // 사각형은 화면 좌상단 기준 비율이다. 중앙 수영장과 로고, 상하단 UI를 피해 세 구역을 비교한다.
    static bool BackgroundPixels(Color32[] pixels,int width,int height,int shot,out string detail)
    {
        Rect[] regions=shot==361
            ? new[]{new Rect(.09f,.24f,.13f,.32f),new Rect(.16f,.045f,.19f,.16f),new Rect(.08f,.61f,.15f,.23f)}
            : shot==363
            ? new[]{new Rect(.13f,.23f,.21f,.27f),new Rect(.4f,.16f,.2f,.2f),new Rect(.66f,.29f,.19f,.29f)}
            : new[]{new Rect(.07f,.28f,.13f,.29f),new Rect(.79f,.29f,.13f,.28f),new Rect(.24f,.19f,.19f,.16f)};
        int flat=0,pink=0;
        var notes=new List<string>();
        foreach(var r in regions)
        {
            int edges=0,magenta=0;
            double sum=0,square=0;
            const int cols=56,rows=42,n=cols*rows;
            for(int y=0;y<rows;y++)
            {
                int py=height-1-(int)((r.y+r.height*(y+.5f)/rows)*height);
                int previous=0;
                for(int x=0;x<cols;x++)
                {
                    int px=(int)((r.x+r.width*(x+.5f)/cols)*width);
                    var c=pixels[py*width+px];
                    int lum=(54*c.r+183*c.g+19*c.b)>>8;
                    if(x>0 && Math.Abs(lum-previous)>=10) edges++;
                    if(c.r>205 && c.b>205 && c.g<65) magenta++;
                    previous=lum;
                    sum+=lum;
                    square+=lum*lum;
                }
            }
            double deviation=Math.Sqrt(Math.Max(0,square/n-sum*sum/(n*n)));
            double edge=100.0*edges/n,mag=100.0*magenta/n;
            if(deviation<14 && edge<3.5) flat++;
            if(mag>8) pink++;
            notes.Add($"{deviation:F1}/{edge:F1}%/{mag:F1}%");
        }
        detail=$"단조로운 구역 {flat}/3, 분홍 오류 의심 {pink}/3 · 밝기편차/경계/분홍 "+string.Join(" · ",notes);
        return flat<2 && pink==0;
    }
}
