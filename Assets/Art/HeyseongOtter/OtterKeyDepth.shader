Shader "Hidden/SudalCafe/Otter Key Depth"
{
    SubShader
    {
        Cull Off
        ZWrite On
        ZTest LEqual
        ColorMask 0

        CGINCLUDE
        #include "UnityCG.cginc"

        float4 frag() : SV_Target
        {
            return 0;
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            float4x4 _OtterKeyCapture;

        #if defined(UNITY_REVERSED_Z)
            #define KEY_FAR_CLIP 0.0
        #else
            #define KEY_FAR_CLIP 1.0
        #endif

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                float3 c = mul(_OtterKeyCapture, mul(unity_ObjectToWorld, vertex)).xyz;
                float4 position = float4(c.xy * 2 - 1, lerp(UNITY_NEAR_CLIP_VALUE, KEY_FAR_CLIP, saturate(c.z)), 1);

            #if UNITY_UV_STARTS_AT_TOP
                position.y = -position.y;
            #endif

                return position;
            }
            ENDCG
        }

        Pass
        {
            Name "ViewDepth"

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }
            ENDCG
        }
    }
}
