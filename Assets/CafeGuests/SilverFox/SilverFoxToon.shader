Shader "SudalCafe/Heyseong/SilverFox Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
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

        sampler2D _MainTex;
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
                float width = _Ink * v.tint.a * scale * clamp(height / 948, .34, 1.35);
                clipPos.xy += direction * width * 2 * clipPos.w / _ScreenParams.xy;
                float4 offset = mul(UNITY_MATRIX_P, float4(view.xy, view.z - lerp(.014, .004, _Cup), 1));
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
                half2 right = -normalize(UNITY_MATRIX_MV[0].xz + half2(.0001, 0));
                o.form.xz = half2(dot(v.tangent.xz, right), dot(v.tangent.xz, half2(-right.y, right.x)));
                o.form.y = v.tangent.y;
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
                light = lerp(light, max(light, .08), i.mask.b);
                half softness = clamp(.55 * fwidth(light), .021, .07);

                #if defined(_GUEST_CUP)
                    half lit = smoothstep(_Step - softness, _Step + softness, light);
                    half3 glaze = lerp(half3(.88, .71, .66), half3(1.19, 1.15, 1.12), lit);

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

                    half pearl = smoothstep(.4, .82, baseColor.r);
                    lit = max(lit, i.mask.g);
                    shade *= half3(.93, .84, .94);
                    shade = lerp(shade, half3(.696, .509, .48), pearl);
                    half softLight = smoothstep(.654, .752, .72 * light + .4 * form.y);
                    baseColor *= lerp(1, .957 + .26 * softLight, face);
                    baseColor *= lerp(half3(.962, .905, .963), half3(1.0, .948, .947), pearl);

                    half3 color = baseColor * lerp(shade, half3(1, .986, .973), lit);
                    half facing = abs(dot(view, normal));
                    half edge = 1 - smoothstep(.02, clamp(fwidth(facing) * 2.6, .07, .22), facing);
                    half rim = edge * smoothstep(-.035, .39, light) * _Rim * lerp(.15, 1, lit);
                    color += rim * half3(1, .94, .83) * (.25 + .75 * baseColor);
                    color *= 1.043 - .079 * (1 - saturate(color)) * (1 - saturate(color));

                    return OutputColor(color);
                #endif
            }
            ENDCG
        }
    }
}
