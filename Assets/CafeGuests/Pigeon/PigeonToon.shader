Shader "SudalCafe/Heyseong/Pigeon Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
        _DetailTex("Surface Detail", 2D) = "black" {}
        _Shade("Shadow Tint", Vector) = (.67, .55, .51, 1)
        _Key("Light Direction", Vector) = (.66, .53, .52, 0)
        _InkColor("Outline Tint", Vector) = (.06, .021, .016, 1)
        _Ink("Outline Width", Range(0, 6)) = 3.6
        _Rim("Rim Light", Range(0, 1)) = .32
        _Step("Shadow Threshold", Range(-1, 1)) = .13
        _FaceStep("Face Threshold", Range(-1, 1)) = -.22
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
                float width = _Ink * v.tint.a * scale * clamp(height / 870, .34, 1.35);
                clipPos.xy += direction * width * 2 * clipPos.w / _ScreenParams.xy;
                float4 offset = mul(UNITY_MATRIX_P, float4(view.xy, view.z - lerp(.041, .004, _Cup), 1));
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
                o.tint = GammaToLinearSpace(v.tint.rgb);

                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                half3 form = normalize(i.form);
                half3 key = normalize(_Key);
                half light = dot(form, key);
                half softness = clamp(.55 * fwidth(light), .021, .07);

                #if defined(_GUEST_CUP)
                    half lit = smoothstep(_Step - softness, _Step + softness, light);
                    half3 glaze = lerp(half3(.52, .56, .62), half3(1.025, 1.26, 1.36), lit);

                    return OutputColor(i.tint * glaze);
                #else
                    half3 baseColor = tex2D(_MainTex, i.uv).rgb;

                    #ifdef UNITY_COLORSPACE_GAMMA
                        baseColor = GammaToLinearSpace(baseColor);
                    #endif

                    baseColor *= i.tint;
                    half3 normal = normalize(i.normal);
                    half3 view = normalize(i.view);
                    half face = i.mask.r;
                    half threshold = lerp(_Step, _FaceStep, face) + .175 * i.mask.a;
                    half lit = smoothstep(threshold - softness, threshold + softness, light);
                    half3 shade = _Shade;
                    half knit = (1 - face) * i.mask.b;
                    half warm = max(face * i.mask.b, smoothstep(.15, .35, baseColor.r - baseColor.b));
                    shade *= 1 + knit * half3(.41, .255, .04) + warm * half3(.32, -.04, -.10);
                    half shine = 0;
                    half3 detail = tex2D(_DetailTex, i.uv).rgb;

                    half shield = i.mask.g;
                    half cavity = 1 - smoothstep(.57, .83, lerp(detail.r, detail.g, .24));
                    half crease = (1 - smoothstep(.36, .83, detail.g)) * (1 - shield);
                    lit = max(shield, min(lit, 1 - .68 * cavity));
                    baseColor *= 1 - crease * half3(.35, .375, .29);
                    half neck = i.mask.a;
                    half mint = smoothstep(.035, .11, baseColor.g - baseColor.r);
                    half3 sheen = lerp(half3(.072, .019, .093), half3(.024, .105, .082), mint);
                    half edgeTint = smoothstep(.05, .85, 1 - abs(dot(form, view)));
                    baseColor += neck * sheen * (.4 + .68 * edgeTint) * detail.g;
                    baseColor *= half3(1.018, 1.007, 1.054) * (1 - (1 - face) * half3(.042, .061, .081));
                    baseColor *= 1 - knit * half3(.047, .06, .056);
                    shine = shield * .06;

                    half3 color = baseColor * lerp(shade, half3(1, .986, .973), lit);
                    half facing = abs(dot(view, normal));
                    half edge = 1 - smoothstep(.02, clamp(fwidth(facing) * 2.6, .07, .22), facing);
                    half rim = edge * smoothstep(-.035, .39, light) * _Rim * lerp(.15, 1, lit);
                    half highlight = smoothstep(.945, .995, dot(normal, normalize(key + view)));
                    color += rim * half3(1, .94, .83) * (.25 + .75 * baseColor);
                    color += highlight * shine * half3(1, .95, .85);
                    color *= 1.043 - .079 * (1 - saturate(color)) * (1 - saturate(color));

                    return OutputColor(color);
                #endif
            }
            ENDCG
        }
    }
}
