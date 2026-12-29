// ScottieFox/caustic-volume (MIT) - Assets/Art/HeyseongCafe/caustic-volume-LICENSE.txt
Shader "Hidden/SudalCafe/RoastHouse/Bench Caustics"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend One One

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ SUDAL_CREMA_WAVE SUDAL_CUP_WAKE
            #include "UnityCG.cginc"

            #define WAVE_COUNT 24

            #if defined(SUDAL_CREMA_WAVE) || defined(SUDAL_CUP_WAKE)
            sampler2D _CremaField;
            #endif

            float4 _Waves[WAVE_COUNT];
            float _WaveAmp;
            float4 _SunLocal;
            float _TankDepth;
            float _TankHalf;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 surface : TEXCOORD0;
                float3 bent : TEXCOORD1;
            };

            float2 WaveSlope(float2 p)
            {
            #if defined(SUDAL_CREMA_WAVE)
                p.y = -p.y;
            #endif

                float2 g = 0;

                for (int k = 0; k < WAVE_COUNT; k++)
                {
                    float4 w = _Waves[k];
                    g += w.xy * (w.w * cos(dot(w.xy, p) + w.z));
                }

            #if defined(SUDAL_CREMA_WAVE)
                g.y = -g.y;
            #endif

                return g * _WaveAmp;
            }

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 position = vertex.xyz;
                float2 g = WaveSlope(position.xz);
            #if defined(SUDAL_CREMA_WAVE) || defined(SUDAL_CUP_WAKE)
                float2 uv = position.xz / (2.0 * _TankHalf) * float2(1, -1) + 0.5;
                float2 wake = tex2Dlod(_CremaField, float4(uv, 0, 0)).xy * float2(1, -1);
            #if defined(SUDAL_CUP_WAKE)
                wake = clamp(0.25 * wake, -0.063, 0.063);
            #endif
                g += wake;
            #endif

                float3 n = normalize(float3(-g.x, 1, -g.y));
                float3 incoming = -_SunLocal.xyz;

                if (incoming.y > -.05) incoming = normalize(float3(incoming.x, -.05, incoming.z));

                float3 r = refract(incoming, n, 1 / 1.33);
                o.surface = position.xz;
                o.bent = position + r * (_TankDepth / max(-r.y, .05));
                o.pos = float4(o.bent.x / _TankHalf, o.bent.z / _TankHalf, .5, 1);

            #if UNITY_UV_STARTS_AT_TOP
                o.pos.y = -o.pos.y;
            #endif

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 dx = ddx(i.surface);
                float2 dy = ddy(i.surface);
                float a0 = abs(dx.x * dy.y - dx.y * dy.x);
                float a1 = length(cross(ddx(i.bent), ddy(i.bent)));

                return min(a0 / max(a1, 1e-12), 40);
            }
            ENDCG
        }
    }
}
