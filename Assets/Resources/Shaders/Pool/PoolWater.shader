Shader "SudalCafe/PoolWater"
{
    Properties
    {
        _ShallowColor ("얕은 물 색", Color) = (0.55, 0.93, 0.86, 1)
        _DeepColor ("깊은 물 색", Color) = (0.05, 0.55, 0.62, 1)
        _Depth ("물 깊이 (m)", Float) = 0.6
        _Clarity ("맑기", Range(0.1, 5)) = 1
        _Opacity ("불투명도", Range(0, 1)) = 0.9

        _CausticColor ("빛 무늬 색", Color) = (0.85, 1, 0.9, 1)
        _CausticScale ("빛 무늬 밀도 (칸/m)", Float) = 1.6
        _CausticSpeed ("빛 무늬 속도", Float) = 0.6
        _CausticStrength ("빛 무늬 세기", Range(0, 2)) = 0.4

        _WaveScale ("물결 밀도", Float) = 2
        _WaveSpeed ("물결 속도", Float) = 1
        _WaveStrength ("물결 세기", Range(0, 0.3)) = 0.05

        _ReflectColor ("반사 색", Color) = (0.8, 0.93, 1, 1)
        _Reflectivity ("반사 강도", Range(0, 1)) = 0.6
        _SunGloss ("햇빛 반짝임", Range(0, 4)) = 1.2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _ShallowColor;
            fixed4 _DeepColor;
            fixed4 _CausticColor;
            fixed4 _ReflectColor;
            float _Depth;
            float _Clarity;
            float _Opacity;
            float _CausticScale;
            float _CausticSpeed;
            float _CausticStrength;
            float _WaveScale;
            float _WaveSpeed;
            float _WaveStrength;
            float _Reflectivity;
            float _SunGloss;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float Caustic(float2 p, float time)
            {
                p += 0.3 * sin(p.yx * 1.9 + time * 0.7) + 0.12 * sin(p.yx * 4.3 - time * 1.1);
                float2 cell = floor(p);
                float2 local = frac(p);
                float nearest = 8.0;
                float second = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 offset = float2(x, y);
                        float2 point2 = offset + 0.5 + 0.4 * sin(time + 6.2831 * Hash2(cell + offset)) - local;
                        float dist = dot(point2, point2);
                        if (dist < nearest)
                        {
                            second = nearest;
                            nearest = dist;
                        }
                        else if (dist < second)
                        {
                            second = dist;
                        }
                    }
                }
                
                float edge = sqrt(second) - sqrt(nearest);
                return pow(saturate(1.0 - edge * 1.8), 5.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 faceNormal = normalize(i.worldNormal);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                if (dot(faceNormal, viewDir) < 0.0) faceNormal = -faceNormal;

                float isTop = step(0.5, abs(faceNormal.y));
                float2 plane = lerp(float2(i.worldPos.x + i.worldPos.z, i.worldPos.y), i.worldPos.xz, isTop);

                float time = _Time.y * _WaveSpeed;
                float2 w = plane * _WaveScale;
                float2 slope = float2(
                    cos(w.x * 1.3 + time * 1.4) * sin(w.y * 1.7 - time * 1.1) + 0.6 * cos(w.x * 3.1 - time * 2.0
                        + w.y * 1.3),
                    sin(w.x * 1.1 - time * 1.2) * cos(w.y * 1.5 + time * 1.3) + 0.6 * sin(w.y * 2.9
                        + time * 1.8 - w.x * 1.7));
                slope *= _WaveStrength;
                float3 normal = normalize(lerp(faceNormal, float3(-slope.x, 1.0, -slope.y), isTop));

                float pathLength = _Depth / max(dot(viewDir, faceNormal), 0.2);
                float absorb = 1.0 - exp(-pathLength / _Clarity);
                fixed3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, absorb);

                float2 bed = plane - viewDir.xz / max(viewDir.y, 0.25) * _Depth * 0.75 * isTop + slope * _Depth;
                float causticTime = _Time.y * _CausticSpeed;
                float caustic = Caustic(bed * _CausticScale, causticTime) * 0.7
                              + Caustic(bed * _CausticScale * 1.7 + 3.1, causticTime * 1.3) * 0.3;
                caustic *= _CausticStrength;
                col += _CausticColor.rgb * caustic * (1.0 - 0.6 * absorb);

                float fresnel = pow(1.0 - saturate(dot(viewDir, normal)), 4.0) * _Reflectivity;
                col = lerp(col, _ReflectColor.rgb, fresnel);

                float3 halfDir = normalize(normalize(_WorldSpaceLightPos0.xyz) + viewDir);
                col += _LightColor0.rgb * pow(saturate(dot(normal, halfDir)), 400.0) * _SunGloss * isTop;

                float alpha = saturate(lerp(0.25 + 0.75 * absorb, 1.0, fresnel) * _Opacity + caustic * 0.3);
                fixed4 result = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }

    FallBack Off
}
