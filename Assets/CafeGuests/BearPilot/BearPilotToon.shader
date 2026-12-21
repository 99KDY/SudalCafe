Shader "SudalCafe/Heyseong/BearPilot Toon"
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

                    half glass = detail.r;
                    shine = .18 * smoothstep(.03, .21, detail.b) + .24 * smoothstep(.22, .27, detail.b);
                    float2 pixel = float2(i.uv.x, 1 - i.uv.y) * float2(4096, 2048);
                    float side = sign(pixel.x - 3592);
                    float2 q = float2((pixel.x - 3592 - side * 252) / 223, (200 - pixel.y) / 160);
                    float2 eye = view.xy;
                    float x = q.x - .17;
                    float arc = q.y - .537 - .43 * x * x - .055 * q.x;
                    float width = max(.019, fwidth(arc));
                    float oldBand = smoothstep(-width, width, arc);
                    x -= .35 * side * eye.x;
                    float moved = q.y - .55 - .43 * x * x - .055 * q.x + .2 * eye.y;
                    float band = smoothstep(-width, width, moved);
                    float fade = smoothstep(-.56, -.15, q.x) * (1 - smoothstep(.68, .91, q.x));
                    baseColor = max(0, baseColor + glass * half3(.058, .067, .083) * (band * 1.18 - oldBand) * fade);
                    baseColor *= half3(.969, .942, .962) + half3(.005, .128, .047) * smoothstep(.08, .28, detail.b);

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
