Shader "SudalCafe/Heyseong/Panda Guest Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
        _NormalTex("Detail Normal", 2D) = "gray" {}
        _AO("Occlusion", 2D) = "white" {}
        _Mask("Shading and Outline Mask", 2D) = "white" {}
        _Shade("Form Normal", 2D) = "gray" {}
        _Tint("Surface Tint", Vector) = (1, 1, 1, 1)
        [HideInInspector] _InkClass("Ink Class", Float) = 8
        [ToggleUI] _Head("Head Shading", Float) = 0
        [ToggleUI] _Body("Body Shading", Float) = 0
        [ToggleUI] _Flat("Flat Shading", Float) = 0
        [ToggleUI] _Baked("Use Form Normal Map", Float) = 0
        _Ink("Outline Width (px)", Range(0, 6)) = 3.2
        _InkDepth("Outline Depth", Range(0, .06)) = .03
        _Glow("Soft Light", Range(0, 1)) = .2
        _Blink("Blink", Range(0, 1)) = 1
        _Key("Key Light Direction (Local)", Vector) = (.8003, .3584, .4808, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex, _NormalTex, _AO, _Mask, _Shade;
        float3 _Tint, _Key;
        float _InkDepth, _Glow;
        float _Head, _Body, _Flat, _Baked, _Ink, _Blink;

        struct Input
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            float3 wideNormal : TEXCOORD2;
            float3 inkNormal : TEXCOORD3;
            float3 bindPos : TEXCOORD4;
            float3 bindNormal : TEXCOORD5;
            float3 bindTangent : TEXCOORD6;
            float3 sphereNormal : TEXCOORD7;
        };

        float3 FrameNormal(Input v, float3 direction)
        {
            float3 tangent = v.tangent.xyz;
            float3 bitangent = cross(v.normal, tangent);

            return UnityObjectToWorldNormal(tangent * direction.x + bitangent * direction.y + v.normal * direction.z);
        }

        float LuminanceValue(float3 color)
        {
            return dot(color, float3(.2126, .7152, .0722));
        }

        float3 AdjustSaturation(float3 color, float amount)
        {
            return max(0, lerp(LuminanceValue(color).xxx, color, amount));
        }

        float3 Grade(float3 color)
        {
            float3 value = pow(max(0, color), 1.0 / 2.2);
            value = lerp(value, value * value * (3 - 2 * value), .12);
            float luma = LuminanceValue(value);
            value += lerp(float3(-.003, 0, .009), float3(.007, .003, -.005), smoothstep(.2, .8, luma));

            value = max(0, lerp(luma.xxx, value, 1.02));

            #ifdef UNITY_COLORSPACE_GAMMA
                return value;
            #else
                return pow(value, 2.2);
            #endif
        }
        ENDCG

        Pass
        {
            Name "Ink"
            Cull Front

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float light : TEXCOORD1;
            };

            Output vert(Input v)
            {
                Output o;
                float3 view = UnityObjectToViewPos(v.vertex);
                float4 pos = mul(UNITY_MATRIX_P, float4(view, 1));
                float3 normal = _Flat > .5 ? UnityObjectToWorldNormal(v.normal) : FrameNormal(v, v.inkNormal);
                float2 axis = mul((float3x3)UNITY_MATRIX_V, normal).xy;
                float2 direction = normalize(axis + .00001);
                direction.y *= _ProjectionParams.x;
                float scale = clamp(4.8 / max(pos.w, .001), .45, 1);
                float width = _Ink * tex2Dlod(_Mask, float4(v.uv, 0, 0)).b * scale;
                pos.xy += direction * width * 2 * pos.w / _ScreenParams.xy;
                float4 offset = mul(UNITY_MATRIX_P, float4(view.xy, view.z - _InkDepth, 1));
                pos.z = offset.z / offset.w * pos.w;
                o.pos = pos;

                float light = _Head > .5 ? .23 : .13;
                float facing = dot(normal, UnityObjectToWorldDir(_Key));
                o.light = light * smoothstep(-.75, .18, facing);
                o.uv = v.uv;

                return o;
            }

            float4 frag(Output i) : SV_Target
            {
                clip(_Ink - .001);

                float3 color = tex2D(_MainTex, i.uv).rgb;

                #ifdef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif

                color *= _Tint;
                float3 ink = float3(.034, .011, .014);
                float3 stroke = lerp(ink, AdjustSaturation(color, 1.35) * .3, .08);
                float edge = _Head > .5 ? .75 : .36;
                float glow = _Flat > .5 ? .02 : i.light * edge;

                return float4(Grade(stroke + _Glow * glow * float3(1, .91, .83)), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 bindPos : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 wideNormal : TEXCOORD3;
                float3 sphereNormal : TEXCOORD4;
                float3 axisX : TEXCOORD5;
                float3 axisY : TEXCOORD6;
                float3 axisZ : TEXCOORD7;
                float3 world : TEXCOORD8;
                float3 local : TEXCOORD9;
            };

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.bindPos = v.bindPos;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.wideNormal = _Flat > .5 ? o.normal : FrameNormal(v, v.wideNormal);
                o.sphereNormal = _Head > .5 ? FrameNormal(v, v.sphereNormal) : o.normal;

                float3 bitangent = cross(v.bindNormal, v.bindTangent);
                o.axisX = FrameNormal(v, float3(v.bindTangent.x, bitangent.x, v.bindNormal.x));
                o.axisY = FrameNormal(v, float3(v.bindTangent.y, bitangent.y, v.bindNormal.y));
                o.axisZ = FrameNormal(v, float3(v.bindTangent.z, bitangent.z, v.bindNormal.z));

                return o;
            }

            float BlinkAmount()
            {
                float phase = frac((_Time.y + 2.16) / 14.8) * 14.8;
                float start = phase >= 11.7 ? 11.7 : phase >= 7.3 ? 7.3 : phase >= 3 ? 3 : 0;
                float elapsed = phase - start;

                if (phase > 7.74 && phase < 8.2) elapsed -= .44;

                return _Blink * smoothstep(0, .108, elapsed) * (1 - smoothstep(.151, .375, elapsed));
            }

            float2 PandaBlink(float3 pos, float blink, inout float3 color)
            {
                float px = abs(pos.x);
                float x = (px - .1385) / .0675;
                float y = pos.y - 1.284 + .010 * x;
                float arch = sqrt(max(0, 1 - x * x));
                float seam = -.022 + .018 * x * x;
                float upper = lerp(.079 * arch, seam, blink);
                float lower = lerp(-.076 * arch, seam, smoothstep(.1, 1, blink));
                float aa = max(.0005, .56 * fwidth(y - upper));
                float lowerAA = max(.0005, .56 * fwidth(lower - y));
                float cover = max(smoothstep(-aa, aa, y - upper), smoothstep(-lowerAA, lowerAA, lower - y));

                float radius = length(float2(x, y / .078));
                float corner = (1 - smoothstep(.11, .16, px)) * (1 - smoothstep(1.23, 1.27, pos.y));
                float socket = smoothstep(.19, .22, pos.z)
                               * (1 - smoothstep(1.05 + .15 * corner, 1.165 + .25 * corner, radius));
                float lid = socket * smoothstep(0, .13, blink) * lerp(cover, 1, smoothstep(.93, 1, blink));

                float inner = .072 + 3.8 * (pos.y - 1.292) * (pos.y - 1.292);
                float bottom = 1.174 + 3.65 * (px - .212) * (px - .212);
                float sideDist = px - inner;
                float lowerDist = pos.y - bottom - corner * (.006 + .35 * (pos.z - .276));
                float roundness = max(0, .018 - abs(sideDist - lowerDist));
                float patchDist = min(sideDist, lowerDist) - roundness * roundness / (4 * .018);
                float feather = max(.001 + .002 * corner, .62 * fwidth(patchDist));
                float brown = smoothstep(-feather, feather, patchDist);
                float3 fur = lerp(float3(.985, .87, .734), float3(.095, .0365, .033), brown);

                float width = (.0029 + .0028 * blink) * arch;
                float lash = socket * (1 - smoothstep(.87, 1, abs(x))) * smoothstep(.05, .35, blink)
                             * (1 - smoothstep(width - aa, width + aa, abs(y - upper)));
                color = lerp(lerp(color, fur, lid), float3(.006, .002, .003), lash);

                return float2(lid, lash);
            }

            float3 FurColor(float3 color, float3 pos)
            {
                color = AdjustSaturation(color, .97) * .95 * float3(.98, .995, 1.02);

                if (_Flat < .5 && _Head < .5 && abs(pos.x) <= .42 && pos.y >= .17)
                {
                    float3 tint = float3(.08, .105, .18);
                    float lift = .2 * (1 - smoothstep(.02, .08, LuminanceValue(color)));
                    color = lerp(color, tint, lift);
                }

                float high = max(color.r, max(color.g, color.b));
                float low = min(color.r, min(color.g, color.b));
                float saturation = (high - low) / max(high, .001);
                float weight = smoothstep(.12, .35, saturation) * (1 - smoothstep(.75, .95, saturation));
                float luma = LuminanceValue(color);
                float contrast = lerp(1, luma * (3 - 2 * luma), .042 * weight);

                return AdjustSaturation(color, 1 + .12 * weight) * contrast;
            }

            float3 DetailNormal(Output i)
            {
                float3 normal = normalize(i.normal);
                float3 dx = ddx(i.world);
                float3 dy = ddy(i.world);
                float2 du = ddx(i.uv);
                float2 dv = ddy(i.uv);
                float3 a = cross(dy, normal);
                float3 b = cross(normal, dx);
                float3 tangent = a * du.x + b * dv.x;
                float3 bitangent = a * du.y + b * dv.y;
                float2 detail = tex2D(_NormalTex, i.uv).xy * 2 - 1;
                float scale = rsqrt(max(1e-14, max(dot(tangent, tangent), dot(bitangent, bitangent))));

                return normalize(normal + .12 * (tangent * detail.x + bitangent * detail.y) * scale);
            }

            float3 ShadingNormal(Output i, float3 normal)
            {
                float3 map = tex2D(_Shade, i.uv).rgb * 2 - 1;

                float3 form = _Baked > .5 ? normalize(-map.x * i.axisX + map.y * i.axisY + map.z * i.axisZ)
                                          : normalize(lerp(normal, normalize(i.wideNormal), .8));

                if (_Head > .5)
                {
                    float blend = .86;
                    form = normalize(lerp(form, normalize(i.sphereNormal), blend));
                }

                return form;
            }

            float GuestShadow(float3 pos)
            {
                if (_Head > .5)
                {
                    float jaw = pos.y + .105 * length(pos.xz);

                    return 1 - .8742 * (1 - smoothstep(.917, .963, jaw));
                }

                if (_Flat > .5) return 1;

                float distanceToHead = length((pos - float3(0, 1.235, .005)) / float3(.4, .419, .39));

                return .07 + .93 * smoothstep(.95, 1.06, distanceToHead);
            }

            float3 ShadeColor(float3 color, float3 pos)
            {
                float3 shade = float3(.625, .49, .56);
                float high = max(color.r, max(color.g, color.b));
                float3 tint = pow(max(0, color / max(.001, high)), .6);
                tint *= LuminanceValue(shade) / max(.001, LuminanceValue(tint));

                float3 shaded = AdjustSaturation(color * lerp(shade, tint, .22), 1.1);
                float neck = _Head > .5 ? 1 - smoothstep(.917, 1.028, pos.y)
                                       : smoothstep(.649, .869, pos.y) * (1 - smoothstep(.175, .4, length(pos.xz)));
                float weight = .84 * neck * smoothstep(.35, .73, LuminanceValue(color));

                return lerp(shaded, shade * float3(1, .86, .745), weight);
            }

            float4 frag(Output i) : SV_Target
            {
                float3 base = tex2D(_MainTex, i.uv).rgb;

                #ifdef UNITY_COLORSPACE_GAMMA
                    base = GammaToLinearSpace(base);
                #endif

                base *= _Tint;
                float3 mask = tex2D(_Mask, i.uv).rgb;
                float2 eyelids = 0;

                if (_Head > .5)
                {
                    float blink = BlinkAmount();

                    if (blink > 0) eyelids = PandaBlink(i.bindPos, blink, base);
                }

                base = FurColor(base, i.bindPos);
                float3 normal = _Flat > .5 ? normalize(i.normal) : DetailNormal(i);
                float3 form = _Flat > .5 ? normal : ShadingNormal(i, normal);
                float3 key = UnityObjectToWorldDir(_Key);

                if (_Flat > .5)
                {
                    float3 right = UnityObjectToWorldDir(float3(1, 0, 0));
                    key = right * _Key.x + float3(0, _Key.y, 0) + cross(right, float3(0, 1, 0)) * _Key.z;
                }

                float light = dot(form, key);
                float threshold = _Head > .5 ? -.32 : .125;
                float softness = _Head > .5 ? .05 : .043;
                float shadow = GuestShadow(i.bindPos);

                if (_Body > .5 && _Flat < .5)
                {
                    float3 radius = float3(.36, .327, .313);
                    float3 delta = (float3(-.011, 1.25, .005) - i.local) / radius;
                    float3 ray = normalize(_Key / radius);
                    float clearance = length(delta - ray * max(0, dot(delta, ray)));
                    shadow = min(shadow, smoothstep(.986, 1.015, clearance));
                }

                float band = max(softness, min(.08, .55 * fwidth(light)));
                float lit = min(shadow, smoothstep(threshold - band, threshold + band, light));

                float ao = lerp(1, tex2D(_AO, i.uv).r, 1 - eyelids.x);
                lit = min(lit, smoothstep(.648, .732, ao));
                float receive = lerp(mask.r, 1, eyelids.x * (1 - eyelids.y));
                lit = lerp(1, lit, receive);

                float3 ambient = lerp(float3(.8, .7, .6), float3(.86, .89, .96), form.y * .5 + .5);
                float3 lighting = lerp(lerp(1, ambient, .12), float3(1, .98, .95), lit);
                float3 color = lerp(ShadeColor(base, i.bindPos), base, lit) * lighting;
                float grad = smoothstep(threshold, threshold + .9, light);
                color *= 1 - float3(.07, .15, .15) * (.14 * (1 - grad) * lit * receive);
                color = max(color, base * .3);

                float3 view = normalize(UnityWorldSpaceViewDir(i.world));
                float facing = dot(normal, view);
                float edgeWidth = clamp(fwidth(facing) * 3, .07, .235);
                float edge = 1 - smoothstep(.014, edgeWidth, abs(facing));
                float rim = edge * smoothstep(-.03, .38, light) * lerp(.15, 1, lit);
                float glint = smoothstep(.92, .995, 1 - abs(dot(form, view)));
                rim = max(rim, glint * smoothstep(.12, .4, light) * edge);
                float3 rimColor = float3(1, .91, .81);
                color += .36 * rim * mask.g * (1 - _Flat) * lerp(1, base * 2, .35) * rimColor;

                float bright = smoothstep(.83, 1, LuminanceValue(color));
                float glow = _Head > .5 ? .012 : .028;
                color += _Glow * (bright * .36 * color + glow * smoothstep(.1, .75, light));

                return float4(Grade(color), 1);
            }
            ENDCG
        }
    }
}
