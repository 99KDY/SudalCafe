Shader "Hidden/SudalCafe/RoastHouse/Screen Normals"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Pass
        {
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomLight.cginc"

            float _InkClassDraw;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 viewNormal : TEXCOORD0;
                float worldY : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.viewNormal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                o.worldY = mul(unity_ObjectToWorld, v.vertex).y;

                return o;
            }

            float4 frag(v2f i, float facing : VFACE) : SV_Target
            {
                if (abs(_InkClassDraw - 2) > .5) ClipAboveRoomCut(i.worldY);

                return EncodeRoomInk(normalize(i.viewNormal) * (facing > 0 ? 1 : -1), _InkClassDraw);
            }
            ENDCG
        }
    }
}
