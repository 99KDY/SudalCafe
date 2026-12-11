Shader "SudalCafe/Heyseong/Otter Fur"
{
    Properties
    {
        _MainTex("Fur", 2D) = "white" {}
        _Color("Color", Color) = (1,1,1,1)
        _DetailNormal("Detail Normal", 2D) = "bump" {}
        _MaterialMap("Material Response", 2D) = "black" {}
        _Mask("Face shading and outline mask", 2D) = "white" {}
        _Occlusion("Painted occlusion", 2D) = "white" {}
        [Toggle] _Painted("Fur Shading and Outline", Float) = 0
        [Toggle] _Head("Head Shading", Float) = 0
        _ShadeColor("Shade Multiply", Vector) = (.54, .4, .54, 0)
        _SkyFill("Room Light In Shade", Range(0, 1)) = .12
        _KeyLight("Key Light Direction (World)", Vector) = (-.5718, .689, .4453, 0)
        _KeyShadow("Key Light Self Shadow", Range(0, 1)) = 1
        _TailStart("Tail Tube Start Along Bones (m, from-to)", Vector) = (.04, .14, 0, 0)
        _TailRadius("Tail Tube Radius Fade (m, from-to)", Vector) = (.09, .13, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
        CGINCLUDE
        #include "UnityCG.cginc"
        float3 FrameNormal(appdata_full v, float3 d)
        {
            float3 n = normalize(v.normal);
            float3 t = normalize(v.tangent.xyz - n * dot(n, v.tangent.xyz));

            return UnityObjectToWorldNormal(t * d.x + cross(n, t) * d.y + n * d.z);
        }
        ENDCG
        Pass
        {
            Name "Ink"
            Cull Front
            Stencil { Ref 32 WriteMask 32 Comp Always Pass Replace }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _MainTex, _Mask;
            float _Painted;
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fade : TEXCOORD1;
            };
            Output vert(appdata_full v)
            {
                Output o;
                float4 view = mul(UNITY_MATRIX_MV, v.vertex);
                float4 clipPos = mul(UNITY_MATRIX_P, view);
                float3 normal = mul((float3x3)UNITY_MATRIX_V, FrameNormal(v, v.color.rgb * 2 - 1));
                float2 dir = normalize(normal.xy + 1e-5);
                float4 mask = tex2Dlod(_Mask, float4(v.texcoord.xy, 0, 0));
                float pixels = 2.15 * mask.b * v.color.a * clamp(3.5 / max(clipPos.w, .001), .3, 1.);
                clipPos.xy += dir * float2(1, _ProjectionParams.x) * (pixels + .25 * smoothstep(.35, 1.1, pixels)) * 2 /
                              _ScreenParams.xy * clipPos.w;
                view.z -= .03 + (1 - mask.a) * .03;
                float4 pushed = mul(UNITY_MATRIX_P, view);
                clipPos.z = pushed.z / pushed.w * clipPos.w;
                o.pos = clipPos;
                o.uv = v.texcoord.xy;
                o.fade = smoothstep(.35, 1.1, pixels);

                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                clip(_Painted - .5);
                float3 base = tex2D(_MainTex, i.uv).rgb;
                float3 deep = max(0, lerp(dot(base, float3(.2126, .7152, .0722)), base, 1.35)) * .35;
                float3 ink = lerp(float3(.03, .008, .016), deep, .08);

                return float4(lerp(base * .8, ink, i.fade), 1);
            }
            ENDCG
        }
        Pass
        {
            Stencil { Ref 32 WriteMask 32 Comp Always Pass Replace }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _MainTex, _Mask, _Occlusion, _MaterialMap, _DetailNormal;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float3 ViewPoint(float2 uv)
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                float2 ndc = uv * 2 - 1;
                ndc.y *= _ProjectionParams.x;
                float z = LinearEyeDepth(raw);
            #if !defined(UNITY_REVERSED_Z)
                raw = 1 - raw;
            #endif
                z = lerp(z, lerp(_ProjectionParams.z, _ProjectionParams.y, raw), unity_OrthoParams.w);
                float2 xy =
                    ndc * lerp(z, 1, unity_OrthoParams.w) / float2(UNITY_MATRIX_P._m00, abs(UNITY_MATRIX_P._m11));

                return float3(xy, -z);
            }
            float4 _Color;
            float4 _ShadeColor;
            float4 _KeyLight;
            float4x4 _OtterKeyMatrix;
            float4 _OtterKeyParams;
            sampler2D _OtterKeyDepth;
            float4 _OtterTail[6];
            float _OtterTailReady;
            float _Head, _Painted, _SkyFill, _KeyShadow;
            float4 _TailStart, _TailRadius;
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 n : TEXCOORD1;
                float ao : TEXCOORD2;
                float3 wide : TEXCOORD3;
                float3 sphere : TEXCOORD4;
                float3 world : TEXCOORD5;
                float4 screen : TEXCOORD6;
                float3 key : TEXCOORD7;
            };
            Output vert(appdata_full v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wide = FrameNormal(v, v.texcoord2.xyz);
                o.sphere = FrameNormal(v, v.texcoord3.xyz);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.pos);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord.xy;
                o.ao = v.color.a;
                float3 keyAt = o.world + o.n * .0374 + normalize(o.wide + 1e-8) * (.064 * _Head);
                o.key = mul(_OtterKeyMatrix, float4(keyAt, 1)).xyz;

                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float3 weights = float3(.2126, .7152, .0722);
                float3 base = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                base = lerp(dot(base, weights), base, .89) * .93 * float3(.96, 1, .94);
                base = lerp(base, float3(.14, .15, .17),
                            _Painted * (1 - _Head) * .62 * (1 - smoothstep(.02, .08, dot(base, weights))));
                float maxBase = max(base.r, max(base.g, base.b));
                float sat = (maxBase - min(base.r, min(base.g, base.b))) / max(.001, maxBase);
                float vibrance = .12 * smoothstep(.12, .35, sat) * (1 - smoothstep(.75, .95, sat));
                base = max(0, lerp(dot(base, weights), base, 1 + vibrance));
                float lum = dot(base, weights);
                base *= lerp(lum, lum * lum * (3 - 2 * lum), .35 * vibrance) / max(.0001, lum);

                float3 light = normalize(_KeyLight.xyz);
                float3 n = normalize(i.n);
                float3 dp1 = ddx(i.world), dp2 = ddy(i.world);
                float2 du1 = ddx(i.uv), du2 = ddy(i.uv);
                float3 t = cross(dp2, n) * du1.x + cross(n, dp1) * du2.x;
                float3 b = cross(dp2, n) * du1.y + cross(n, dp1) * du2.y;
                float3 detail = tex2D(_DetailNormal, i.uv).xyz * 2 - 1;
                float inv = rsqrt(max(dot(t, t), dot(b, b)) + 1e-12);
                float3 fine = normalize(n * detail.z + (t * detail.x - b * detail.y) * (.12 * inv));
                float3 wide = normalize(i.wide + 1e-8), sphere = normalize(i.sphere + 1e-8);

                // 꼬리: 단면이 성겨 명암 경계가 각지게 꺾임 → 꼬리 뼈 줄에서 가장 가까운 점 기준 둥근 관 노멀로 바꿈
                if (_OtterTailReady > .5 && _Painted > .5 && _Head < .5)
                {
                    float nearest = 1e9, along = 0, run = 0;
                    float3 axis = i.world;

                    for (int k = 0; k < 5; k++)
                    {
                        float3 from = _OtterTail[k].xyz, span = _OtterTail[k + 1].xyz - from;
                        float length2 = max(1e-8, dot(span, span));
                        float h = saturate(dot(i.world - from, span) / length2);
                        float3 onAxis = from + span * h;
                        float gap = distance(i.world, onAxis);

                        if (gap < nearest)
                        {
                            nearest = gap;
                            axis = onAxis;
                            along = run + h * sqrt(length2);
                        }

                        run += sqrt(length2);
                    }

                    float tail = smoothstep(_TailStart.x, _TailStart.y, along)
                               * (1 - smoothstep(_TailRadius.x, _TailRadius.y, nearest));
                    float3 tube = normalize(i.world - axis + 1e-8);
                    wide = normalize(lerp(wide, tube, tail));
                    fine = normalize(lerp(fine, tube, tail));
                }

                float3 ns = _Painted ? normalize(lerp(normalize(lerp(fine, wide, .8)), sphere, .55 * _Head)) : n;
                float ndl = dot(ns, light);
                float edge = lerp(.14, -.2, _Head), soft = lerp(.012, .03, _Head);
                float receive = tex2D(_Mask, i.uv).r;
                float ao = lerp(1, tex2D(_Occlusion, i.uv).r, i.ao);
                float keyShadow = 1;

                if (_OtterKeyParams.x > .5)
                {
                    float lighter = 0;

                    for (int sx = -1; sx <= 1; sx++)
                    {
                        for (int sy = -1; sy <= 1; sy++)
                        {
                            float2 at = i.key.xy + float2(sx, sy) * _OtterKeyParams.z * 1.5;
                            lighter += step(i.key.z - _OtterKeyParams.y, tex2Dlod(_OtterKeyDepth, float4(at, 0, 0)).r);
                        }
                    }

                    keyShadow = lerp(1, lighter / 9, _KeyShadow);
                }

                float toon = min(smoothstep(edge - soft, edge + soft, ndl), smoothstep(.63, .67, ao));
                float lit = lerp(1, min(toon, keyShadow), receive);
                float3 shade = _ShadeColor.rgb;
                float3 tint = pow(max(base, 0) / max(.001, max(base.r, max(base.g, base.b))), .6);
                tint /= max(.001, dot(tint, weights));
                float3 selfShade = lerp(dot(shade, weights) * tint, shade, .45);
                float3 dark = base * lerp(shade, selfShade, .51);
                float3 col = lerp(max(0, lerp(dot(dark, weights), dark, 1.22)), base, lit);
                float3 broad = normalize(lerp(wide, sphere, .6 * _Head));
                float grad = smoothstep(edge, edge + .9, dot(broad, light));
                col *= lerp(1, lerp(1, float3(.93, .86, .86), .14 * (1 - grad)), lit * receive);
                float3 sky = lerp(float3(.8, .7, .6), float3(.86, .89, .96), ns.y * .5 + .5);
                float3 key = float3(1, .98, .95);
                col *= lerp(lerp(1, sky, _SkyFill), key, lit);
                float3 nf = normalize(lerp(ns, _Head ? sphere : wide, _Head ? .6 : .7));
                float fuzz = pow(1 - saturate(dot(nf, normalize(_WorldSpaceCameraPos - i.world))), 2.25);
                float side = smoothstep(-.3, .5, dot(nf, light));
                col += base * float3(1, .92, .82) * key *
                       (.41 * _Painted * tex2D(_MaterialMap, i.uv).b * fuzz * lerp(.2, 1, side * lerp(.4, 1, lit)) *
                        receive);
                col = max(col, base * .3);

                float2 uv = i.screen.xy / i.screen.w;
                float3 p = ViewPoint(uv);
                float2 pixel = 1 / _ScreenParams.xy;
                float3 dx1 = ViewPoint(uv + float2(pixel.x, 0)) - p, dx0 = p - ViewPoint(uv - float2(pixel.x, 0));
                float3 dy1 = ViewPoint(uv + float2(0, pixel.y)) - p, dy0 = p - ViewPoint(uv - float2(0, pixel.y));
                float3 sn =
                    normalize(cross(abs(dx1.z) < abs(dx0.z) ? dx1 : dx0, abs(dy1.z) < abs(dy0.z) ? dy1 : dy0) + 1e-10);
                sn *= _ProjectionParams.x;
                float z = max(.4, -p.z), occ = 0;

                for (int j = 0; j < 4; j++)
                {
                    float k = j + .5, angle = k * 2.39996;
                    float2 offset = float2(cos(angle) * pixel.x / pixel.y, sin(angle) * _ProjectionParams.x) *
                                    clamp(.17 / z, .001, .035) * sqrt(k / 4);
                    float3 v = ViewPoint(uv + offset) - p;
                    float dist = length(v);
                    occ += max(0, dot(sn, v) - .008) / (dist + .004) * (1 - smoothstep(.008, .32, dist));
                }
                col *= 1 - min(.31, occ * .30) * float3(.80, 1, .83);
                float discontinuity = max(abs(dx1.z - dx0.z), abs(dy1.z - dy0.z));
                float ink =
                    smoothstep(.003 * z + .004, .010 * z + .019, discontinuity) * lerp(.65, .34, smoothstep(3, 15, z));

                return float4(lerp(col, min(col, float3(.030, .012, .016)), ink), 1);
            }
            ENDCG
        }
    }
}
