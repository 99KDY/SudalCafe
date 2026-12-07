Shader "SudalCafe/Heyseong/Photon Projection"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "BasinWaves.cginc"
            // Projected photon-grid method adapted from ScottieFox/caustic-volume (MIT).
            float4 _Band;
            float _IOR, _Depth;
            struct Photon
            {
                float4 pos : SV_POSITION;
                float2 entry : TEXCOORD0;
                float flux : TEXCOORD1;
            };
            Photon vert(float4 vertex : POSITION)
            {
                const float3 sun = float3(-.526847, .615821, -.585830);
                Photon o;
                o.entry = vertex.xy;
                float3 wave = basinWave(o.entry, _WaveClock * 30.);
                float3 n = normalize(float3(-wave.y, 1., -wave.z));
                float3 ray = refract(-sun, n, 1. / _IOR);
                float2 hit = o.entry + ray.xz * ((_Depth + wave.x) / max(-ray.y, .02));
                float incidence = max(0., dot(sun, n));
                float f0 = pow((_IOR - 1.) / (_IOR + 1.), 2.);
                o.flux = incidence / (n.y * sun.y) * (1. - lerp(f0, 1., pow(1. - incidence, 5.)));
                o.pos = float4(hit / 1.475, 0., 1.);
            #if UNITY_UV_STARTS_AT_TOP
                o.pos.y = -o.pos.y;
            #endif
                return o;
            }
            float4 frag(Photon i) : SV_Target
            {
                float2 dx = ddx(i.entry), dy = ddy(i.entry);
                float energy = abs(dx.x * dy.y - dx.y * dy.x) * i.flux * (384. * 384. / (2.95 * 2.95 * 12.));

                return _Band * saturate(energy);
            }
            ENDCG
        }
    }
}
