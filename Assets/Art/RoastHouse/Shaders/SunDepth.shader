Shader "Hidden/SudalCafe/RoastHouse/Sun Depth"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [HideInInspector] _DepthOp ("Depth Operation", Float) = 0
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
    }
    SubShader
    {
        Pass
        {
            Cull [_Cull]
            Blend One [_DstBlend]
            BlendOp [_DepthOp]
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4x4 _SunCaptureMatrix;
            float _SunCaptureScale;

        #if defined(UNITY_REVERSED_Z)
            #define SUN_FAR_CLIP 0.0
        #else
            #define SUN_FAR_CLIP 1.0
        #endif

            struct v2f
            {
                float4 pos : SV_POSITION;
                float depth : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 c = mul(_SunCaptureMatrix, mul(unity_ObjectToWorld, vertex)).xyz;
                o.depth = c.z;
                float2 xy = (c.xy * 2 - 1) * _SunCaptureScale;
                o.pos = float4(xy, lerp(UNITY_NEAR_CLIP_VALUE, SUN_FAR_CLIP, saturate(c.z)), 1);

            #if UNITY_UV_STARTS_AT_TOP
                o.pos.y = -o.pos.y;
            #endif

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                return i.depth;
            }
            ENDCG
        }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            #define ROOM_FLOOR_BAKE
            #include "RoomLight.cginc"

        #if defined(SHADER_API_MOBILE)
            float PendantMask(float2 p)
            {
                if (_RoomEvening <= 0) return 0;

                float glow = 0;

                for (int i = 0; i < ROOM_MAX_LAMPS; i++)
                {
                    if (i >= (int)_RoomLampCount) break;

                    float2 offset = _RoomLamps[i].xz - p;
                    float d = dot(offset, offset);
                    glow += (1.19 * exp2(-30.3 * d) + .17 * exp2(-3.32 * d)) * _RoomLampColors[i].w;
                }

                return glow;
            }
        #endif

            float4 frag(v2f_img i) : SV_Target
            {
                float2 world = _RoomFloorBounds.xy + i.uv * _RoomFloorBounds.zw;
                float3 p = ToPaintSpace(float3(world.x, 0, world.y));

                float4 lamp;
                float3 light = RoomIndirect(p, float3(0, 1, 0), lamp);
                float2 gap = max(abs(p.xz - _RoomCenter - float2(2.35, .16)) - float2(.39, 2.75), 0);
                light += _RoomEvening * (float3(.514, .295, .128) * exp2(-.315 * lamp.w)
                    + float3(.64, .414, .203) * exp2(-.952 * dot(gap, gap) - .665));

            #if defined(SHADER_API_MOBILE)
                return float4(light, PendantMask(p.xz));
            #else
                return float4(light, 1);
            #endif
            }
            ENDCG
        }
    }
}
