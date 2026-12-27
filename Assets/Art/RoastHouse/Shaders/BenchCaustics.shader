// Caustic light map for the bench tank: each surface grid point refracts the sun down to the tank floor and the
// shrinking of the grid cell there gathers light. Method after ScottieFox/caustic-volume (MIT) — see
// Assets/Art/HeyseongCafe/caustic-volume-LICENSE.txt.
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
            #pragma multi_compile __ SUDAL_CREMA_WAVE
            #include "UnityCG.cginc"

            #define WAVE_COUNT 24

            #if defined(SUDAL_CREMA_WAVE)
            sampler2D _CremaField;
            #endif

            float4 _Waves[WAVE_COUNT];
            float _WaveAmp;
            float _WaveSpeed;
            float _WaterTime;
            float4 _SunLocal;
            float _TankDepth;
            float _TankHalf;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 flat : TEXCOORD0;
                float3 bent : TEXCOORD1;
            };

            float2 WaveSlope(float2 p, float t)
            {
            #if defined(SUDAL_CREMA_WAVE)
                p.y = -p.y;
            #endif

                float2 g = 0;

                for (int k = 0; k < WAVE_COUNT; k++)
                {
                    float4 w = _Waves[k];
                    g += w.xy * (w.w * w.z * cos(dot(w.xy, p) * w.z - t * sqrt(9.8 * w.z) * _WaveSpeed + k * 1.7));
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
                float2 g = WaveSlope(position.xz, _WaterTime);
            #if defined(SUDAL_CREMA_WAVE)
                float2 uv = position.xz / (2.0 * _TankHalf) * float2(1, -1) + 0.5;
                g += tex2Dlod(_CremaField, float4(uv, 0, 0)).xy * float2(1, -1);
            #endif

                float3 n = normalize(float3(-g.x, 1, -g.y));
                float3 incoming = -_SunLocal.xyz;

                if (incoming.y > -.05) incoming = normalize(float3(incoming.x, -.05, incoming.z));

                float3 r0 = refract(incoming, float3(0, 1, 0), 1 / 1.33);
                float3 r = refract(incoming, n, 1 / 1.33);
                o.flat = position + r0 * (_TankDepth / -r0.y);
                o.bent = position + r * (_TankDepth / max(-r.y, .05));
                o.pos = float4(o.bent.x / _TankHalf, o.bent.z / _TankHalf, .5, 1);

            #if UNITY_UV_STARTS_AT_TOP
                o.pos.y = -o.pos.y;
            #endif

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float a0 = length(cross(ddx(i.flat), ddy(i.flat)));
                float a1 = length(cross(ddx(i.bent), ddy(i.bent)));

                return min(a0 / max(a1, 1e-12), 40);
            }
            ENDCG
        }
    }
}
