Shader "SudalCafe/Heyseong/Seal Toon"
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
                float width = _Ink * v.tint.a * scale * clamp(height / 1350, .34, 1.35);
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
                    half threshold = lerp(_Step, _FaceStep, face);
                    half lit = smoothstep(threshold - softness, threshold + softness, light);
                    half3 shade = _Shade;
                    half shine = 0;
                    half3 detail = tex2D(_DetailTex, i.uv).rgb;

                    half occlusion = smoothstep(.165, .46, i.mask.b);
                    half gloss = 1 - smoothstep(.53, .68, detail.g);
                    half eye = gloss * face;
                    lit = min(lit, 1 - max(.47 * occlusion, .84 * i.mask.a));
                    lit = lerp(lit, 1, .91 * eye);
                    baseColor *= 1 - smoothstep(.035, .51, i.mask.b) * half3(.17, .205, .23);
                    shine = gloss * lerp(.11 * (1 - i.mask.g), .043, face);
                    half knit = (1 - i.mask.g) * smoothstep(.15, .36, baseColor.r - baseColor.g) * smoothstep(.086, .22, baseColor.b);
                    shade *= lerp(half3(1.12, 1.12, 1.12), half3(.935, .804, .978), knit);
                    baseColor *= lerp(half3(1.004, .968, .948), half3(1.023, .955, .931), knit);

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
