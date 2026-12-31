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
            #pragma use_dxc vulkan
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ ROOM_HEIGHT_CUT
            #include "UnityCG.cginc"
            #include "RoomLight.cginc"

            float _InkClassDraw;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 viewNormal : TEXCOORD0;
            #if defined(ROOM_CLIP_DISTANCE)
                float ceiling : SV_ClipDistance0;
            #elif defined(ROOM_HEIGHT_CUT)
                float ceiling : TEXCOORD1;
            #endif
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.viewNormal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
            #if defined(ROOM_HEIGHT_CUT)
                float worldY = mul(unity_ObjectToWorld, v.vertex).y;
                o.ceiling = abs(_InkClassDraw - 2) > .5 ? _RoomCut.y - worldY : 1;
            #endif

                return o;
            }

            float4 frag(v2f i, bool facing : SV_IsFrontFace) : SV_Target
            {
            #if defined(ROOM_HEIGHT_CUT) && !defined(ROOM_CLIP_DISTANCE)
                clip(i.ceiling);
            #endif

                return EncodeRoomInk(normalize(i.viewNormal) * (facing ? 1 : -1), _InkClassDraw);
            }
            ENDCG
        }
    }
}
