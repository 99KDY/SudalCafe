Shader "SudalCafe/Heyseong/Workstation Ink"
{
    SubShader
    {
        Tags { "Queue"="AlphaTest+20" "RenderType"="Transparent" "DisableBatching"="True" "RoomCut"="Contour" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1,-1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _HeyseongDepthInkActive;
            struct Vertex
            {
                float4 pos : POSITION;
                float3 end : TEXCOORD0;
                float3 first : NORMAL;
                float4 second : TANGENT;
                float2 side : TEXCOORD1;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 ink : TEXCOORD0;
            };
            Varyings vert(Vertex v)
            {
                Varyings o;

                if (_HeyseongDepthInkActive > .5 && unity_OrthoParams.w > .5 && abs(UNITY_MATRIX_V[2].y) > .94)
                {
                    o.pos = float4(2, 2, 2, 1);
                    o.ink = 0;

                    return o;
                }
                float4 a = UnityObjectToClipPos(v.pos), b = UnityObjectToClipPos(float4(v.end, 1));
                float2 delta = (b.xy / b.w - a.xy / a.w) * _ScreenParams.xy;
                float2 perp = float2(-delta.y, delta.x) / max(.001, length(delta));
                float3 view = normalize(lerp(WorldSpaceViewDir(v.pos), UNITY_MATRIX_V[2].xyz, unity_OrthoParams.w));
                float3 n1 = UnityObjectToWorldNormal(v.first), n2 = UnityObjectToWorldNormal(v.second.xyz);
                float f1 = dot(n1, view), f2 = dot(n2, view);
                float border = max(step(f1 * f2, 0.), v.second.w);
                float crease = smoothstep(.14, .52, 1. - dot(n1, n2)) * step(-.04, max(f1, f2));
                o.ink = float2(v.side.y, max(.54 * border, .25 * crease));
                o.pos = lerp(a, b, v.side.x);
                o.pos.xy += perp * (2. * 1.10 * v.side.y) * o.pos.w / _ScreenParams.xy;

                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                return float4(.048, .023, .028, i.ink.y * (1. - smoothstep(.48, 1., abs(i.ink.x))));
            }
            ENDCG
        }
    }
}
