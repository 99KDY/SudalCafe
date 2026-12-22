Shader "SudalCafe/UI/LocalePaperMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
        _InkRegion ("Ink region", Vector) = (0,0,1,1)
        _PaperSampleY ("Clean paper row", Float) = 0.75
        _TransparentInk ("Erase to transparent", Float) = 0
        _IconRegion ("Original icon region", Vector) = (0,0,0,0)
        _IconShiftX ("Icon horizontal offset", Float) = 0
        _IconPaperSampleY ("Clean icon paper row", Float) = .75
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
              "PreviewType"="Plane" "CanUseSpriteAtlas"="True"}
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off Lighting Off ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            struct appdata_t { float4 vertex : POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _InkRegion;
            float _PaperSampleY;
            half _TransparentInk;
            float4 _IconRegion;
            float _IconShiftX;
            float _IconPaperSampleY;
            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 art = tex2D(_MainTex, i.texcoord) + _TextureSampleAdd;
                // Restrict paper repair to the Korean caption, retaining every surrounding
                // icon, border, notebook ring, and all already-clean paper pixels.
                if (i.texcoord.x > _InkRegion.x && i.texcoord.y > _InkRegion.y &&
                    i.texcoord.x < _InkRegion.z && i.texcoord.y < _InkRegion.w)
                {
                    if (_TransparentInk > .5) art.a = 0;
                    else
                    {
                        fixed4 paper = tex2D(_MainTex, float2(i.texcoord.x, _PaperSampleY));
                        half dark = dot(paper.rgb - art.rgb, half3(.299, .587, .114));
                        half ink = smoothstep(.003, .028, dark);
                        art.rgb = lerp(art.rgb, paper.rgb, ink * paper.a);
                    }
                }
                // Erase the old icon footprint first, then sample its original artwork
                // at the new location. This preserves the exact original drawing.
                if (abs(_IconShiftX) > .0001)
                {
                    float2 uv = i.texcoord;
                    if (uv.x > _IconRegion.x && uv.y > _IconRegion.y &&
                        uv.x < _IconRegion.z && uv.y < _IconRegion.w)
                    {
                        fixed4 paper = tex2D(_MainTex, float2(uv.x, _IconPaperSampleY));
                        art.rgb = paper.rgb;
                    }
                    float2 originalUV = uv - float2(_IconShiftX, 0);
                    if (originalUV.x > _IconRegion.x && originalUV.y > _IconRegion.y &&
                        originalUV.x < _IconRegion.z && originalUV.y < _IconRegion.w)
                    {
                        fixed4 icon = tex2D(_MainTex, originalUV) + _TextureSampleAdd;
                        float2 d = min(originalUV - _IconRegion.xy, _IconRegion.zw - originalUV);
                        half edge = saturate(min(d.x, d.y) * 600);
                        art.rgb = lerp(art.rgb, icon.rgb, edge);
                    }
                }
                art *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                art.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(art.a - 0.001);
                #endif
                return art;
            }
            ENDCG
        }
    }
}
