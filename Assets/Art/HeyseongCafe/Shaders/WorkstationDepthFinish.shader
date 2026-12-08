Shader "SudalCafe/Heyseong/Workstation Depth Finish"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Stencil { Ref 32 ReadMask 32 Comp NotEqual }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            struct Output
            {
                float4 pos : SV_POSITION;
            };
            Output vert(uint id : SV_VertexID)
            {
                float2 uv = float2((id << 1) & 2, id & 2);
                Output o;
                o.pos = float4(uv * 2. - 1., 0., 1.);

                return o;
            }
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _ViewHalfSize, _Surface, _HalfWater;
            float4x4 _EyeToWorld;
            float3 eyePosition(float2 uv)
            {
                float d = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
            #if defined(UNITY_REVERSED_Z)
                d = 1. - d;
            #endif
                float z = lerp(_ProjectionParams.y, _ProjectionParams.z, d);
                float2 ndc = 2. * uv - 1.;
            #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
            #endif
                ndc.y *= _ProjectionParams.x;

                return float3(ndc * _ViewHalfSize.xy, -z);
            }
            float3 normalBetween(float3 a, float3 b)
            {
                float3 n = cross(a, b);

                return n * rsqrt(max(dot(n, n), 1e-26));
            }
            float4 frag(Output i) : SV_Target
            {
                float2 uv = i.pos.xy / _ScreenParams.xy;
                float3 p = eyePosition(uv);
                float3 world = mul(_EyeToWorld, float4(p, 1.)).xyz;
                float3 rel = world - _Surface.xyz;

                if (all(abs(rel.xz) < _HalfWater.xz + .001) && abs(rel.y) < .006)
                    return 0;

                float2 texel = 1. / _ScreenParams.xy;
                float2 x = float2(texel.x, 0.), y = float2(0., texel.y);
                float3 west = eyePosition(uv - x), east = eyePosition(uv + x);
                float3 south = eyePosition(uv - y), north = eyePosition(uv + y);
                float z = max(.4, -p.z);
                float jump = max(abs(east.z + west.z - 2. * p.z), abs(north.z + south.z - 2. * p.z));
                float ink = smoothstep(.003 * z + .004, .010 * z + .019, jump) * lerp(.65, .34, smoothstep(3., 15., z));
                west = eyePosition(uv - 1.65 * x);
                east = eyePosition(uv + 1.65 * x);
                south = eyePosition(uv - 1.65 * y);
                north = eyePosition(uv + 1.65 * y);
                float wide = max(abs(east.z + west.z - 2. * p.z), abs(north.z + south.z - 2. * p.z));
                float crease = smoothstep(
                    .14, .52,
                    1. - clamp(dot(normalBetween(p - west, p - south), normalBetween(east - p, north - p)), -1., 1.));
                ink = max(ink, max(smoothstep(.005 * z + .005, .014 * z + .012, wide), .80 * crease) *
                                   lerp(.79, .47, smoothstep(3., 14., z)));

                return float4(.060, .026, .039, ink);
            }
            ENDCG
        }
    }
}
