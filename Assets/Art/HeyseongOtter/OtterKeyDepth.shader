Shader "Hidden/SudalCafe/Otter Key Depth"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4x4 _OtterKeyCapture;

        #if defined(UNITY_REVERSED_Z)
            #define KEY_FAR_CLIP 0.0
        #else
            #define KEY_FAR_CLIP 1.0
        #endif

            struct v2f
            {
                float4 pos : SV_POSITION;
                float depth : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 c = mul(_OtterKeyCapture, mul(unity_ObjectToWorld, vertex)).xyz;
                o.depth = c.z;
                o.pos = float4(c.xy * 2 - 1, lerp(UNITY_NEAR_CLIP_VALUE, KEY_FAR_CLIP, saturate(c.z)), 1);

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
            Name "ViewDepth"
            Cull Off
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float depth : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.depth = -UnityObjectToViewPos(vertex).z;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                return i.depth;
            }
            ENDCG
        }
    }
}
