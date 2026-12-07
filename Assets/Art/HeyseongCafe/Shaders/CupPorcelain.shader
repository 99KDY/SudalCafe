Shader "SudalCafe/Heyseong/Porcelain"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 n : TEXCOORD0;
                float3 local : TEXCOORD1;
            };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.local = v.vertex.xyz;

                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float3 n = normalize(i.n);
                float side = smoothstep(-.36, .82, dot(n, normalize(float3(.42, .82, -.39))));
                float radius = length(i.local.xz) / (.106 * .24 / .38);
                float3 outside = lerp(float3(.55, .45, .36), float3(.97, .91, .78), side);
                float3 inner =
                    lerp(float3(.994, .921, .755), float3(.87, .79, .67), smoothstep(.46, .99, radius) * .76);
                float basin = (1. - smoothstep(.86, .98, radius)) * smoothstep(.042, .047, i.local.y);

                return float4(lerp(outside, inner, basin), 1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
