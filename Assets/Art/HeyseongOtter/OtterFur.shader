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
        _ScreenAO("Screen Space Occlusion", Range(0, 1)) = 1
        _RoomReceive("Room Sun Shadow", Range(0, 1)) = 0
        _DRim("Light Side Rim", Range(0, 1)) = 0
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
                float ref = 3.5 * abs(UNITY_MATRIX_P._m11) / 2.3559;
                float pixels = 3.5 * clamp(_ScreenParams.y / 1080, .75, 1.6) * mask.b * v.color.a *
                               clamp(ref / max(clipPos.w, .001), .6, 1.);
                clipPos.xy += dir * float2(1, _ProjectionParams.x) * pixels * 2 / _ScreenParams.xy * clipPos.w;
                view.z -= .0252 + (1 - mask.a) * .03;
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
                float3 deep = max(0, lerp(dot(base, float3(.2126, .7152, .0722)), base, 1.35)) * .3;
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
            #pragma use_dxc vulkan
            sampler2D _MainTex, _Mask, _Occlusion, _MaterialMap, _DetailNormal;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #include "../RoastHouse/Shaders/RoomLight.cginc"

            float EyeDistance(float raw)
            {
                float z = LinearEyeDepth(raw);
            #if !defined(UNITY_REVERSED_Z)
                raw = 1 - raw;
            #endif

                return lerp(z, lerp(_ProjectionParams.z, _ProjectionParams.y, raw), unity_OrthoParams.w);
            }

            float3 ViewPoint(float2 uv)
            {
                float z = EyeDistance(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                float2 ndc = uv * 2 - 1;
                ndc.y *= _ProjectionParams.x;
                float2 xy =
                    ndc * lerp(z, 1, unity_OrthoParams.w) / float2(UNITY_MATRIX_P._m00, abs(UNITY_MATRIX_P._m11));

                return float3(xy, -z);
            }

            float4 _Color;
            float4 _ShadeColor;
            float4 _KeyLight;
            float4x4 _OtterKeyMatrix;
            float4 _OtterKeyParams;
            float _ScreenAO, _RoomReceive, _DRim, _OtterViewReady;
            sampler2D _OtterInkMask;
            float _OtterInkClass;
            UNITY_DECLARE_DEPTH_TEXTURE(_OtterViewDepth);
            UNITY_DECLARE_DEPTH_TEXTURE(_OtterKeyDepth);
            float _Head, _Painted, _SkyFill, _KeyShadow;

            float KeyVisibility(float3 key)
            {
                float texel = _OtterKeyParams.z;
                float2 grid = key.xy / texel - .5;
                float2 start = (floor(grid) - .5) * texel;
                float2 f = frac(grid);
                float4 weightX = float4(1 - f.x, 1, 1, f.x);
                float4 weightY = float4(1 - f.y, 1, 1, f.y);
                float z = key.z - _OtterKeyParams.y;
                float light = 0;

                UNITY_UNROLL
                for (int y = 0; y < 4; y++)
                {
                    float row = 0;

                    UNITY_UNROLL
                    for (int x = 0; x < 4; x++)
                    {
                        float2 uv = start + float2(x, y) * texel;
                        float depth = SAMPLE_DEPTH_TEXTURE_LOD(_OtterKeyDepth, float4(uv, 0, 0));
                    #if defined(UNITY_REVERSED_Z)
                        depth = 1 - depth;
                    #endif
                        row += weightX[x] * step(z, depth);
                    }

                    light += row * weightY[y];
                }

                return light / 9;
            }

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
                float3 keyNormal = dot(o.wide, o.wide) > .01 ? normalize(o.wide) : o.n;
                float3 keyAt = o.world + keyNormal * (.0374 + .064 * _Head);
                o.key = mul(_OtterKeyMatrix, float4(keyAt, 1)).xyz;

                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float3 weights = float3(.2126, .7152, .0722);
                float3 base = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                base = max(0, lerp(dot(base, weights), base, .98)) * 1.04 * float3(.96, 1, .94);
                base = lerp(base, float3(.14, .15, .17),
                            _Painted * (1 - _Head) * .62 * (1 - smoothstep(.02, .08, dot(base, weights))));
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

                float3 ns = _Painted ? normalize(lerp(normalize(lerp(fine, wide, .8)), sphere, .55 * _Head)) : n;
                float ndl = dot(ns, light);
                float edge = lerp(.14, -.2, _Head), soft = lerp(.012, .03, _Head);
                float receive = tex2D(_Mask, i.uv).r;
                float ao = lerp(1, tex2D(_Occlusion, i.uv).r, i.ao);
                float keyShadow = 1;

                if (_OtterKeyParams.x > .5)
                {
                    keyShadow = lerp(1, KeyVisibility(i.key), _KeyShadow);
                }

                if (_RoomReceive > 0 && _RoomSunDepthReady > .5)
                {
                    float3 c = mul(_RoomSunMatrix, float4(i.world, 1)).xyz;

                    if (c.x > 0 && c.y > 0 && c.x < 1 && c.y < 1 && c.z <= 1)
                    {
                        float range = 1.6 * length(_RoomSunMatrix[2].xyz);
                        float room = 0;

                        for (int ry = -2; ry <= 2; ry++)
                        {
                            for (int rx = -2; rx <= 2; rx++)
                            {
                                float d = RoomSunDepthAt(c.xy + float2(rx, ry) * 1.5 / _RoomSunDepthSize);
                                room += step(c.z - d, range);
                            }
                        }

                        keyShadow *= lerp(1, room / 25, _RoomReceive);
                    }
                }

                float toon = min(smoothstep(edge - soft, edge + soft, ndl), smoothstep(.63, .67, ao));
                float lit = lerp(1, min(toon, keyShadow), receive);
                float3 dark = base * _ShadeColor.rgb;
                float3 col = lerp(max(0, lerp(dot(dark, weights), dark, 1.22)), base, lit);
                float3 sky = lerp(float3(.8, .7, .6), float3(.86, .89, .96), ns.y * .5 + .5);
                float3 key = float3(1, .985, .96);
                col *= lerp(lerp(1, sky, _SkyFill), key, lit);

                if (_DRim > 0)
                {
                    float2 at = i.screen.xy / i.screen.w;
                    float vz = -mul(UNITY_MATRIX_V, float4(i.world, 1)).z;
                    float rimReferenceDepth = .9085 * abs(UNITY_MATRIX_P._m11);
                    float px = 3.4 * clamp(_ScreenParams.y / 1080, .75, 1.6) *
                        clamp(rimReferenceDepth / max(vz, .001), .35, 1.6);
                    float2 dir = normalize(mul((float3x3)UNITY_MATRIX_V, ns).xy + 1e-5);
                    float2 off = at + dir * float2(1, _ProjectionParams.x) * px / _ScreenParams.xy;
                    float behind;

                    UNITY_BRANCH
                    if (_OtterViewReady > .5)
                    {
                        behind = EyeDistance(SAMPLE_DEPTH_TEXTURE_LOD(_OtterViewDepth, float4(off, 0, 0)));

                        UNITY_BRANCH
                        if (_OtterInkClass > 0)
                        {
                            float inkClass = round(tex2Dlod(_OtterInkMask, float4(off, 0, 0)).a * 255);

                            if (inkClass != _OtterInkClass) behind = _ProjectionParams.z;
                        }
                    }

                    else
                    {
                        behind = -ViewPoint(off).z;
                    }

                    float3 lv = mul((float3x3)UNITY_MATRIX_V, light);
                    float rim = smoothstep(.084, .168, behind - vz) *
                                smoothstep(-.1, .45, dot(dir, normalize(lv.xy + 1e-5)));
                    rim *= lerp(.15, 1, lit) * tex2D(_Mask, i.uv).g;
                    col += float3(1, .97, .94) * _DRim * rim * lerp(1, base * 2, .35) * key;
                }

                col = max(col, base * .3);

                float2 uv = i.screen.xy / i.screen.w;
                float3 p = ViewPoint(uv);
                float2 pixel = 1 / _ScreenParams.xy;
                float3 dx1 = ViewPoint(uv + float2(pixel.x, 0)) - p, dx0 = p - ViewPoint(uv - float2(pixel.x, 0));
                float3 dy1 = ViewPoint(uv + float2(0, pixel.y)) - p, dy0 = p - ViewPoint(uv - float2(0, pixel.y));
                float z = max(.4, -p.z);

                UNITY_BRANCH
                if (_ScreenAO > 0)
                {
                    float3 sn =
                        normalize(cross(abs(dx1.z) < abs(dx0.z) ? dx1 : dx0,
                                abs(dy1.z) < abs(dy0.z) ? dy1 : dy0) + 1e-10);
                    sn *= _ProjectionParams.x;
                    float occ = 0;

                    for (int j = 0; j < 4; j++)
                    {
                        float k = j + .5, angle = k * 2.39996;
                        float2 offset = float2(cos(angle) * pixel.x / pixel.y, sin(angle) * _ProjectionParams.x) *
                                        clamp(.17 / z, .001, .035) * sqrt(k / 4);
                        float3 v = ViewPoint(uv + offset) - p;
                        float dist = length(v);
                        occ += max(0, dot(sn, v) - .008) / (dist + .004) * (1 - smoothstep(.008, .32, dist));
                    }
                    col *= 1 - min(.31, occ * .30) * _ScreenAO * float3(.80, 1, .83);
                }

                float discontinuity = max(abs(dx1.z - dx0.z), abs(dy1.z - dy0.z));
                float ink =
                    smoothstep(.003 * z + .004, .010 * z + .019, discontinuity) * lerp(.65, .34, smoothstep(3, 15, z));

                return float4(lerp(col, min(col, float3(.030, .012, .016)), ink), 1);
            }
            ENDCG
        }
    }
}
