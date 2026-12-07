Shader "SudalCafe/Heyseong/Water"
{
    Properties
    {
        _MainTex ("Wave slopes and focused light", 2D) = "gray" {}
        _RoomLight ("Room reflection in basin space", 2D) = "gray" {}
        _Receiver ("Submerged glazed floor", 2D) = "gray" {}
        _SurfaceWaves ("Periodic wave height and slopes", 2D) = "gray" {}
        _TileRelief ("Pool tile relief", 2D) = "gray" {}
        [HideInInspector] _PhotonField ("Projected light", 2D) = "black" {}
        [HideInInspector] _LivePhotons ("Live light", Float) = 0
        _LightCycle ("Refracted light through water", 2DArray) = "" {}
        [HideInInspector] _WaveClock ("Wave phase", Float) = 0
        [HideInInspector] _CupCenter ("Cup UV offset", Vector) = (0,0,0,0)
        _Water ("Water", Color) = (.34,.49,.46,1)
        _Bed ("Tile", Color) = (.65,.65,.54,1)
        _Seconds ("Loop duration", Float) = 8
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest+5" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "BasinSurface.cginc"
            sampler2D _MainTex, _Receiver;
            float4 _CupCenter;
            float4 _Water, _Bed;
            float _Seconds;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
            };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.local = v.vertex.xyz;

                if (v.vertex.y > .499)
                    v.vertex.y += basinWave(v.vertex.xz * float2(2.95, -2.95), _WaveClock * 30.).x / BasinDepth;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);

                return o;
            }
            float3 frame(float2 q, float f)
            {
                float2 cell = float2(fmod(f, 8.), floor(f / 8.));
                float2 uv = (cell + clamp(q, .003, .997)) / 8.;

                return tex2D(_MainTex, float2(uv.x, 1. - uv.y)).rgb;
            }
            float3 film(float2 q, float f)
            {
                return lerp(frame(q, floor(f)), frame(q, fmod(floor(f) + 1., 64.)), frac(f));
            }
            float3 receiverFrame(float2 uv, float index)
            {
                float2 cell = float2(fmod(index, 16.), floor(index / 16.));
                float2 at = (cell + clamp(uv, .004, .996)) / float2(16., 8.);

                return tex2D(_Receiver, float2(at.x, 1. - at.y)).rgb;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                float f = _WaveClock * 8.;
                float2 q = float2(i.local.x, -i.local.z) + .5;
                float3 w = film(q, f);
                float3 eye =
                    normalize(lerp(_WorldSpaceCameraPos - i.world, UNITY_MATRIX_V[2].xyz, unity_OrthoParams.w));
                float3 n = normalize(i.normal);
                float top = saturate(n.y);
                float idx = f * 2., cur = floor(idx), next = fmod(cur + 1., 128.), blend = frac(idx);
                float overhead = top * smoothstep(.48, .94, eye.y);
                float3 overheadColor = 0.;

                if (overhead > 0.)
                {
                    float2 basis = float2(2.95, -2.95);
                    overheadColor = overheadBasin(i.local.xz * basis, float3(-eye.x, -eye.y, eye.z),
                                                  _CupCenter.xy * basis, _CupCenter.z);

                    if (overhead > .999)
                        return float4(overheadColor, 1.);
                }
                n = normalize(n + float3(-w.r + .5, 0, w.g - .5) * top * 1.5);
                float3 ray = mul((float3x3)unity_WorldToObject, refract(-eye, n, .7502));
                float3 a = i.local;
                float3 safeRay = sign(ray + 1e-7) * max(abs(ray), 1e-5);
                float3 far = (sign(safeRay) * .5 - a) / safeRay;
                float dist = max(0, min(far.x, min(far.y, far.z)));
                float3 hit = a + ray * dist;
                float2 bedUV = float2(hit.x, -hit.z) + .5;
                float floorHit = 1. - smoothstep(-.497, -.47, hit.y);
                float3 bed = lerp(receiverFrame(bedUV, cur), receiverFrame(bedUV, next), blend);
                float immersion = saturate(.5 - (hit.y + i.local.y) * .5);
                float3 body = lerp(_Water.rgb * lerp(1.06, .67, immersion), bed, floorHit);
                body = lerp(body, _Water.rgb * .83, 1. - exp(-dist * .25));
                float fresnel = .022 + .52 * pow(1. - saturate(dot(n, eye)), 4.);
                float3 reflected = reflect(-eye, n);
                float window = smoothstep(.22, .82, reflected.y) * (.48 + .52 * smoothstep(-.35, .12, reflected.x));
                float3 angled = lerp(body, float3(.5, .56, .51) * window + .10, fresnel) +
                                top * pow(saturate(dot(reflected, normalize(float3(-.45, .8, .32)))), 34.) * .14;

                return float4(lerp(angled, overheadColor, overhead), 1.);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
