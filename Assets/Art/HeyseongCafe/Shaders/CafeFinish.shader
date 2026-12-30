Shader "SudalCafe/Heyseong/Interior"
{
    Properties
    {
        [LinearPigment] _Pigment ("Pigment", Vector) = (1,1,1,1)
        _MainTex ("Pigment texture", 2D) = "white" {}
        _Contact ("Floor contact", 2D) = "black" {}
        _Plaster ("Limewash pigment and enable", Vector) = (1,1,1,0)
        _Finish ("Grain, metal, roughness, board tone", Vector) = (0,0,1,0)
        _Joint ("Board joint", Float) = 0
        _FloorLift ("Room datum offset", Float) = 0
        _ContourPixels ("Silhouette width", Float) = 1.35
        _FloorJoint ("Floorboard seams", Float) = 0
        [HideInInspector] _HallWallOpacity ("Hall wall opacity", Float) = 1
        [HideInInspector] _HallWallSrcBlend ("Hall wall source blend", Float) = 1
        [HideInInspector] _HallWallDstBlend ("Hall wall destination blend", Float) = 0
        [HideInInspector] _HallWallZWrite ("Hall wall depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Blend [_HallWallSrcBlend] [_HallWallDstBlend]
        ZWrite [_HallWallZWrite]
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodynlightmap novertexlight
            #pragma multi_compile_fragment _ ROOM_SHADOW_LITE
            #pragma multi_compile_fragment _ ROOM_SHADOW_GATHER
            #pragma target 4.5 ROOM_SHADOW_GATHER
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #define ROOM_FULL_SHADOW_FILTER
            #include "../../RoastHouse/Shaders/RoomLight.cginc"
            float _HeyseongDepthInkActive, _RoomLightActive;
            sampler2D _MainTex, _Contact;
            float4 _Pigment, _Plaster, _Finish;
            float _Joint, _FloorLift, _FloorJoint, _HallWallOpacity;
            struct Vertex
            {
                float4 vertex : POSITION;
                float3 n : NORMAL;
                float2 uv : TEXCOORD0;
                float4 edges : TEXCOORD1;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 n : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 edges : TEXCOORD3;
                SHADOW_COORDS(4)
            };
            Varyings vert(Vertex v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.n = UnityObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.edges = v.edges;
                TRANSFER_SHADOW(o);

                return o;
            }
            float plasterHash(float3 v)
            {
                v = frac(v * .1031);
                v += dot(v, v.yzx + 33.33);

                return frac((v.x + v.y) * v.z);
            }
            float noise3(float3 v)
            {
                float3 c = floor(v), t = frac(v);
                t = t * t * (3 - 2 * t);

                return lerp(lerp(lerp(plasterHash(c), plasterHash(c + float3(1, 0, 0)), t.x),
                                 lerp(plasterHash(c + float3(0, 1, 0)), plasterHash(c + float3(1, 1, 0)), t.x), t.y),
                            lerp(lerp(plasterHash(c + float3(0, 0, 1)), plasterHash(c + float3(1, 0, 1)), t.x),
                                 lerp(plasterHash(c + float3(0, 1, 1)), plasterHash(c + 1), t.x), t.y),
                            t.z);
            }
            float windowLight(float3 p, float3 n, float4 pane)
            {
                float3 d = pane.xyz - p;
                float d2 = max(.04, dot(d, d));

                return pane.w / (pane.w + .23 * d2) * (.1 + .9 * max(0, dot(n, d * rsqrt(d2))));
            }
            float3 roomLit(Varyings i, float3 albedo, float3 n)
            {
                float3 p = ToPaintSpace(i.world);
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float rough = saturate((_Finish.z - .3) / .5);
                float spec = lerp(1, .1, rough), gloss = lerp(.985, .965, rough);
                float metal = saturate((_Finish.y - .3) * 4);
                float edgeSheen = .22 * (1 - saturate((_Finish.z - .35) / .15));
                float3 sunDir = _RoomSunDir.xyz, sunColor = _RoomSunColor.rgb;
                float nl = dot(n, sunDir);
                float lit = smoothstep(.015, .11, nl);

                UNITY_BRANCH
                if (lit > 0)
                {
                    float shadow = RoomSunShadow(i.world, n, SHADOW_ATTENUATION(i));
                    lit *= smoothstep(.28, .72, shadow);
                }

                float form = lerp(.72, 1, smoothstep(.06, .62, nl));
                float3 indirectLight = RoomIndirect(p, n);
                float luminance = max(RoomLuma(indirectLight), 1e-4);
                float logLuminance = log2(luminance) * 2;
                float bandedLogLuminance = floor(logLuminance) + smoothstep(.3, .7, frac(logLuminance));
                indirectLight *= lerp(1, exp2((bandedLogLuminance - logLuminance) * .5), _RoomBand * .72);
                indirectLight *= lerp(lerp(float3(1, 1, 1), float3(.86, .85, 1.05), _RoomShadowCool),
                    float3(1.03, 1, .95), smoothstep(.06, .55, luminance));
                float3 s = sunColor * lit * form;
                float3 col = albedo * (indirectLight + s);
                float edge = lit * (1 - lit) * 4;
                col += albedo * albedo * sunColor * edge * .32;
                float3 h = normalize(sunDir + v);
                float g = smoothstep(gloss - .012, gloss + .012, max(dot(n, h), 0));
                col += lerp(float3(1, .95, .86), albedo * 1.7 + .08, metal) * sunColor * g * lit * spec;

                UNITY_BRANCH
                if (metal > 0 || edgeSheen > 0)
                {
                    float3 env = RoomEnv(reflect(-v, n), p);

                    if (metal > 0)
                    {
                        float lv = max(RoomLuma(env), 1e-4);
                        float lvq = floor(lv * 4) / 4 + smoothstep(.35, .65, frac(lv * 4)) / 4;
                        float3 shine = env * lerp(1, lvq / lv, .6);
                        col = lerp(col, albedo * (shine * 1.15 + indirectLight * .35 + s * .55), metal);
                    }

                    col += env * pow(1 - max(dot(n, v), 0), 4) * edgeSheen;
                }

                col += albedo * (_RoomSkyColor.rgb * .55 + sunColor * .25) * RoomPoolShimmer(p, n);

                return col;
            }

            float4 frag(Varyings i, float facing : VFACE) : SV_Target
            {
                float3 p = (i.world - float3(.0095, .7935 + _FloorLift, .00325)) *
                               float3(2.95 / 3.149, 2.95 / 3.149, -2.95 / 3.1615) +
                           float3(-.23, 1.068, 0);
                float3 roomPosition = float3(-p.x - 4.58, p.y, -p.z + .15);
                float3 diffuse = _Pigment.rgb;
                float3 color = diffuse * tex2D(_MainTex, i.uv).rgb;
                float3 painted;

                UNITY_BRANCH
                if (_Finish.w > .5)
                {
                    painted = _Finish.w > 1.5 ? lerp(diffuse, color, .18) : color;
                }

                else if (_RoomLightActive > .5 && _Plaster.w <= .5)
                {
                    painted = roomLit(i, color, normalize(i.n) * (facing > 0 ? 1 : -1));
                }

                else
                {
                    float3 n = normalize(i.n * float3(1, 1, -1));
                    float3 view = lerp(_WorldSpaceCameraPos - i.world, UNITY_MATRIX_V[2].xyz, unity_OrthoParams.w);
                    float3 V = normalize(view) * float3(1, 1, -1);
                    float3 L = float3(.686156, .590094, .425417);
                    float ndl = max(0, dot(n, L)), above = max(0, n.y);
                    float sky = windowLight(p, n, float4(-8.58, 2.185, 6.32, 6.3335)) +
                                windowLight(p, n, float4(1.12, 2.21, 6.32, 1.8144)) +
                                windowLight(p, n, float4(2.79, 2.35, 0, 6.045)) +
                                windowLight(p, n, float4(-11.95, 2.175, 2.15, 5.6643)) +
                                windowLight(p, n, float4(-11.95, 2.175, -1.85, 5.6643));
                    sky = 1 - exp(-1.27 * sky);
                    float incident = .224 + .202 * sky + .091 * above + .030 * n.y + .125 * ndl;
                    float3 base = lerp(dot(color, float3(.2126, .7152, .0722)), color, .89) * float3(.96, 1, .94) * .93;
                    float3 ramp = lerp(float3(.42, .27, .42), float3(.70, .54, .60), smoothstep(.16, .20, incident));
                    float lit = smoothstep(.34, .38, incident);
                    ramp = lerp(ramp, 1, lit);
                    ramp = lerp(ramp, float3(1, .966, .915), .24 + .10 * sky);
                    painted = base * ramp * (.94 + .11 * ndl + .14 * sky + .04 * above);
                    float sheen = max(0, dot(n, normalize(V + L)));
                    float3 pigment =
                        lerp(base, tex2Dbias(_MainTex, float4(i.uv, 0, 2)).rgb * diffuse * .94, _Finish.x * .58);
                    float3 shade = lerp(float3(.49, .355, .43), float3(.76, .618, .65),
                        smoothstep(.198, .230, incident));
                    shade = lerp(shade, float3(1.09, 1.036, .957), smoothstep(.355, .391, incident));
                    float3 inked = pigment * shade * (.97 + .10 * sky + .05 * above) +
                        float3(1, .85, .63) * smoothstep(.79, .91, sheen) * (.018 + .21 * _Finish.y);
                    painted = lerp(painted, inked, .88);

                    if (_Plaster.w > .5)
                    {
                        float grain =
                            1 + .09 * (noise3(roomPosition * 3.2) - .5) + .035 * (noise3(roomPosition * 13.7) - .5);
                        painted = diffuse * _Plaster.rgb * grain * clamp(.93 + .055 * sky + .025 * ndl, .90, 1.01);
                    }
                }

                if (_Joint > .5)
                {
                    float x = i.edges.w, pixel = max(fwidth(x), .0001), width = max(.016, .63 * pixel);
                    painted *= 1 - .46 * (1 - smoothstep(width - .48 * pixel, width + .48 * pixel, .5 - abs(x - .5))) *
                                       (1 - smoothstep(.24, .55, pixel));
                }

                UNITY_BRANCH
                if (_Finish.w < 1.5 && _HeyseongDepthInkActive <= .5)
                {
                    float3 distancePx = i.edges.xyz / max(fwidth(i.edges.xyz), .0001);
                    float dist = min(distancePx.x, min(distancePx.y, distancePx.z));
                    float z = distance(i.world, _WorldSpaceCameraPos);
                    float contour = (1 - smoothstep(.22, 2.15, dist)) * lerp(.82, .50, smoothstep(3, 14, z));

                    if (abs(p.x) < 2.02 && abs(p.z) < 2.02 && p.y > .93 && p.y < 1.85)
                        contour *= .16;

                    if (_FloorJoint > .5)
                        contour = (1 - smoothstep(.12, 1.35, dist)) * .48;

                    painted = lerp(painted, min(painted, float3(.060, .026, .039)), contour);
                }

                if (_Finish.w < 1.5 && roomPosition.y < .14)
                {
                    float2 uv = roomPosition.xz / float2(14.8, 12.4) + .5;
                    float foot =
                        tex2D(_Contact, float2(uv.x, 1 - uv.y)).r * (1 - smoothstep(.03, .14, roomPosition.y));
                    painted *= lerp(1, float3(.48, .38, .43), foot);
                }

                return float4(painted, _HallWallOpacity);
            }
            ENDCG
        }
        Pass
        {
            Cull Front
            ZWrite Off
            CGPROGRAM
            #pragma vertex contourVert
            #pragma fragment contourFrag
            #pragma shader_feature_local __ FIXTURE_CONTOUR
            #include "UnityCG.cginc"
            float _ContourPixels, _HeyseongDepthInkActive, _HallWallOpacity;
            float4 contourVert(appdata_base v) : SV_POSITION
            {
            #ifdef FIXTURE_CONTOUR
                if (_HeyseongDepthInkActive > .5)
                    return float4(2, 2, 2, 1);
                float4 clipPos = UnityObjectToClipPos(v.vertex);
                float2 n = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal)).xy;
                clipPos.xy += n / max(.1, length(n)) * 2. * _ContourPixels * clipPos.w / _ScreenParams.xy;

                return clipPos;
            #else
                return float4(2, 2, 2, 1);
            #endif
            }
            float4 contourFrag() : SV_Target
            {
                return float4(.115, .068, .057, _HallWallOpacity);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
