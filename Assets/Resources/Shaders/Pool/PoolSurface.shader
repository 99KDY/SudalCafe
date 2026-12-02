Shader "SudalCafe/PoolSurface"
{
    Properties
    {
        _Color ("색 보정", Color) = (1, 1, 1, 1)
        _DetailTex ("표면 무늬", 2D) = "gray" {}
        _DetailScale ("무늬 밀도 (회/m)", Float) = 0.5
        _DetailStrength ("무늬 세기", Range(0, 1)) = 1
        _ShadeColor ("그늘 색", Color) = (0.6, 0.64, 0.8, 1)
        _RampThreshold ("그늘 경계 위치", Range(0, 1)) = 0.5
        _RampSmooth ("그늘 경계 부드러움", Range(0.01, 0.5)) = 0.08
        _Gloss ("윤기 세기", Range(0, 1)) = 0
        _Shininess ("광택 집중도", Range(8, 256)) = 48
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _DetailTex;
            fixed4 _Color;
            fixed4 _ShadeColor;
            float _DetailScale;
            float _DetailStrength;
            float _RampThreshold;
            float _RampSmooth;
            float _Gloss;
            float _Shininess;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 objectPos : TEXCOORD2;
                float3 objectNormal : TEXCOORD3;
                SHADOW_COORDS(4)
                UNITY_FOG_COORDS(5)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.objectPos = v.vertex.xyz;
                o.objectNormal = v.normal;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 weight = pow(abs(normalize(i.objectNormal)), 4.0);
                weight /= (weight.x + weight.y + weight.z);
                float3 p = i.objectPos * _DetailScale;
                fixed3 detail = tex2D(_DetailTex, p.zy).rgb * weight.x
                              + tex2D(_DetailTex, p.xz).rgb * weight.y
                              + tex2D(_DetailTex, p.xy).rgb * weight.z;
                fixed3 albedo = i.color.rgb * _Color.rgb * lerp(fixed3(1, 1, 1), detail * 2.0, _DetailStrength);

                float3 normal = normalize(i.worldNormal);
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                float halfLambert = dot(normal, lightDir) * 0.5 + 0.5;
                float lit = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, halfLambert);
                lit *= SHADOW_ATTENUATION(i);

                fixed3 ambient = ShadeSH9(float4(normal, 1.0));
                fixed3 light = _LightColor0.rgb * lerp(_ShadeColor.rgb, fixed3(1, 1, 1), lit) + ambient * 0.35;

                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float highlight = pow(saturate(dot(normal, normalize(lightDir + viewDir))), _Shininess) * _Gloss * lit;

                fixed4 col = fixed4(albedo * light + _LightColor0.rgb * highlight, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }

        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }

    FallBack "Diffuse"
}
