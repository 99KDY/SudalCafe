Shader "SudalCafe/Heyseong/Samoyed Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
        _DetailTex("Surface Detail", 2D) = "black" {}
        _Shade("Shadow Tint", Vector) = (.736, .567, .57, 1)
        _Key("Light Direction", Vector) = (.6455, .5736, .5043, 0)
        _InkColor("Outline Tint", Vector) = (.086, .032, .0175, 1)
        _Ink("Outline Width", Range(0, 6)) = 4.38
        _Rim("Rim Light", Range(0, 1)) = .16
        _Step("Shadow Threshold", Range(-1, 1)) = .084
        _FaceStep("Face Threshold", Range(-1, 1)) = -.188
        [HideInInspector] _InkClass("Ink Class", Float) = 8
        [HideInInspector] [Toggle(_GUEST_CUP)] _Cup("Cup", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex, _DetailTex;
        half3 _Shade, _Key, _InkColor;
        half _Ink, _Rim, _Step, _FaceStep, _Cup;

        struct Input
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            float4 mask : TEXCOORD1;
            half4 tint : COLOR;
        };

        half4 OutputColor(half3 value)
        {
            #ifdef UNITY_COLORSPACE_GAMMA
                value = LinearToGammaSpace(value);
            #endif

            return half4(value, 1);
        }
        ENDCG

        Pass
        {
            Name "Ink"
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct Output
            {
                float4 position : SV_POSITION;
                half opacity : TEXCOORD0;
            };

            Output vert(Input v)
            {
                Output o;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 clipPos = mul(UNITY_MATRIX_P, float4(view, 1));
                float3 normal = UnityObjectToWorldNormal(v.normal);
                float2 axis = mul((float3x3)UNITY_MATRIX_V, normal).xy;
                float2 direction = normalize(axis + .00001);
                direction.y *= _ProjectionParams.x;
                float height = min(_ScreenParams.x, _ScreenParams.y);
                float scale = clamp(4.2 / max(clipPos.w, .01), .33, 1);
                float width = _Ink * v.tint.a * scale * clamp(height / 1100, .34, 1.35);
                clipPos.xy += direction * width * 2 * clipPos.w / _ScreenParams.xy;
                float4 offset = mul(UNITY_MATRIX_P, float4(view.xy, view.z - lerp(.021, .004, _Cup), 1));
                clipPos.z = offset.z * clipPos.w / offset.w;
                o.position = clipPos;
                o.opacity = v.tint.a;

                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                clip(i.opacity - .01);

                return OutputColor(_InkColor);
            }
            ENDCG
        }

        Pass
        {
            Name "Surface"
            CGPROGRAM
            #pragma shader_feature_local _GUEST_CUP
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 view : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 form : TEXCOORD3;
                half4 mask : TEXCOORD4;
                half3 tint : TEXCOORD5;
            };

            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.view = ObjSpaceViewDir(v.vertex);
                o.normal = v.normal;
                o.form = v.tangent.xyz;
                o.uv = v.uv;
                o.mask = v.mask;
                #if defined(_GUEST_CUP)
                    o.tint = GammaToLinearSpace(v.tint.rgb);
                #else
                    o.tint = v.tint.rgb;
                #endif

                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                half3 form = normalize(i.form);
                half3 key = normalize(_Key);

                #if defined(_GUEST_CUP)
                    half light = dot(form, key);
                    half softness = clamp(.55 * fwidth(light), .021, .07);
                    half lit = smoothstep(_Step - softness, _Step + softness, light);
                    half3 glaze = lerp(half3(.52, .56, .62), half3(1.025, 1.26, 1.36), lit);

                    return OutputColor(i.tint * glaze);
                #else
                    half3 baseColor = tex2D(_MainTex, i.uv).rgb;

                    #ifdef UNITY_COLORSPACE_GAMMA
                        baseColor = GammaToLinearSpace(baseColor);
                    #endif

                    half2 surface = tex2D(_DetailTex, i.uv).gb;
                    half metal = smoothstep(.055, .39, surface.y);
                    half face = i.mask.r;
                    half fur = i.mask.g;
                    half occlusion = i.mask.b;
                    half linen = i.mask.a;
                    half eye = face * (1 - smoothstep(.49, .68, surface.x));
                    half vest = (1 - fur) * (1 - linen) * (1 - metal) * smoothstep(.067, .162, baseColor.r - baseColor.g);

                    half3 normal = normalize(i.normal);
                    half3 view = normalize(i.view);
                    half light = dot(normalize(lerp(form, normal, metal * .82)), key);
                    half softness = clamp(.55 * fwidth(light), .021, .07);
                    half threshold = lerp(_Step, _FaceStep, face);
                    half lit = smoothstep(threshold - softness, threshold + softness, light);
                    lit = min(lit, min(i.tint.r, 1 - .4 * occlusion));
                    lit = lerp(lit, 1, .85 * eye);
                    lit = lerp(lit, 1, .55 * metal);

                    baseColor *= 1 - occlusion * half3(.09, .125, .134);
                    baseColor *= 1 + linen * half3(-.01, .012, .04);
                    baseColor *= 1 + vest * half3(.033, -.245, -.186);
                    half snow = fur * smoothstep(.37, .81, dot(baseColor, half3(.213, .715, .072)));
                    half3 shade = _Shade * (1 + snow * half3(.158, .218, .155));
                    shade *= 1 + linen * half3(.124, .192, .089);
                    shade *= 1 + vest * half3(-.082, -.098, .105);
                    shade *= 1 + (1 - fur) * (1 - linen) * (1 - vest) * half3(.065, .097, .141);

                    half3 color = baseColor * lerp(shade, half3(1.023, .997, .963), lit);
                    half facing = abs(dot(view, normal));
                    half edge = 1 - smoothstep(.02, clamp(fwidth(facing) * 2.6, .07, .22), facing);
                    half rim = edge * smoothstep(-.035, .39, light) * _Rim * lerp(.15, 1, lit);
                    half highlight = dot(normal, normalize(key + view));
                    color += rim * half3(1, .9, .69) * (.25 + .75 * baseColor);
                    color += smoothstep(.91, .981, highlight) * metal * half3(.42, .32, .124);
                    color += smoothstep(.945, .995, highlight) * eye * .046;

                    return OutputColor(color);
                #endif
            }
            ENDCG
        }
    }
}
