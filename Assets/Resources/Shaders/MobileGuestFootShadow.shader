Shader "Hidden/SudalCafe/MobileGuestFootShadow"
{
    SubShader
    {
        Tags { "Queue"="Transparent-25" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                half2 uv : TEXCOORD0;
            };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half2 fromCenter = i.uv * 2.0h - 1.0h;
                half alpha = (1.0h - smoothstep(0.04h, 1.0h, dot(fromCenter, fromCenter))) * 0.30h;
                return half4(0.08h, 0.06h, 0.055h, alpha);
            }
            ENDCG
        }
    }
}
