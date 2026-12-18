Shader "SudalCafe/Heyseong/Polo Cat Toon"
{
    Properties
    {
        _MainTex("Albedo", 2D) = "white" {}
        _NormalTex("Detail Normal", 2D) = "gray" {}
        _AO("Occlusion", 2D) = "white" {}
        _Mask("Shading and Outline Mask", 2D) = "white" {}
        _Tint("Surface Tint", Vector) = (1, 1, 1, 1)
        [HideInInspector] _InkClass("Ink Class", Float) = 8
        [ToggleUI] _Head("Head Shading", Float) = 0
        [ToggleUI] _Body("Body Shading", Float) = 0
        [ToggleUI] _Flat("Flat Shading", Float) = 0
        [HideInInspector] _SeatedFold("Seated fold", Range(0, 1)) = 0
        [HideInInspector] _PoloSipEyes("Polo cat sipping eyelids", Range(0, 1)) = 0
        [HideInInspector] _PoloSipMouth("Polo cat sipping jaw", Range(0, 1)) = 0
        _Ink("Outline Width (px)", Range(0, 6)) = 3.5
        _InkDepth("Outline Depth", Range(0, .06)) = .03
        _Glow("Soft Light", Range(0, 1)) = .2
        _Blink("Blink", Range(0, 1)) = 1
        _Key("Key Light Direction (Local)", Vector) = (.76, .588, .277, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex, _NormalTex, _AO, _Mask;
        float3 _Tint, _Key;
        float _InkDepth, _Glow;
        float _Head, _Body, _Flat, _Ink, _Blink, _SeatedFold, _PoloSipEyes, _PoloSipMouth;

        struct Input
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            float2 eyeUV : TEXCOORD1;
            float3 wideNormal : TEXCOORD2;
            float3 inkNormal : TEXCOORD3;
            float3 bindPos : TEXCOORD4;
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
                if (_Head > .5 && v.bindPos.z > .112)
                {
                    float2 p = float2(abs(v.bindPos.x), v.bindPos.y);
                    float lid = 1 - smoothstep(1.13, 1.55, length((p - float2(.137, 1.089))/float2(.062, .057)));
                    float jaw = 1 - smoothstep(1, 1.36, length((p - float2(0, .961))/float2(.085, .046)));
                    float soft = max(lid * smoothstep(0, .24, _PoloSipEyes), jaw * smoothstep(0, .15, _PoloSipMouth));
                    width *= 1 - soft;
                }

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
                float3 ink = float3(.03, .008, .016);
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
                float3 world : TEXCOORD5;
                float3 local : TEXCOORD6;
            };

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.bindPos = v.bindPos;
                if (_Head > .5) o.bindPos.xy += v.eyeUV * _PoloSipMouth;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.wideNormal = _Flat > .5 ? o.normal : FrameNormal(v, v.wideNormal);
                o.sphereNormal = _Head > .5 ? FrameNormal(v, v.sphereNormal) : o.normal;

                return o;
            }

            float BlinkAmount()
            {
                float phase = frac((_Time.y + 1.44) / 14.8) * 14.8;
                float start = phase >= 11.7 ? 11.7 : phase >= 7.3 ? 7.3 : phase >= 3 ? 3 : 0;
                float elapsed = phase - start;

                if (phase > 7.74 && phase < 8.2) elapsed -= .44;

                return _Blink * smoothstep(0, .108, elapsed) * (1 - smoothstep(.151, .375, elapsed));
            }

            float PoloMouth(float3 pos, float jaw, inout float3 base)
            {
                float ax = abs(pos.x);
                float aa = clamp(.53 * max(fwidth(pos.x), fwidth(pos.y)), .00042, .0026);
                float distanceToMuzzle = length(float2(ax/.088, (pos.y-.961)/.039));
                float region = smoothstep(.225, .265, pos.z) * (1.0-smoothstep(.85, 1.19, distanceToMuzzle));
                float activeSip = region * smoothstep(.0, .13, jaw);
                float height = .034*jaw;
                float w = .001 + .035 * pow(jaw, .76);
                float ry = max(.0004, .5 * height);
                float corners = .068 - .021*jaw;
                float t = saturate(ax/corners);
                float curve = (.0155+.003*jaw)*4.0*t*(1.0-t);
                float smile = .972 - curve;
                float top = .972 + .003*jaw - curve * (1.0-smoothstep(.11, .54, jaw));
                float centerY = top-ry;
                float u = ax / w;
                float v = (pos.y - centerY) / ry;
                float radius = length(float2(u, v));
                float edge = (radius-1.0)*max(radius, .05) / max(.05/ry, length(float2(u/w, v/ry)));
                edge = max(edge, ax-w);
                float side = max(abs(pos.y-smile), max(ax-corners, .42*w-ax));
                float lip = min(edge, side*1.06);
                float stroke = .00165+.00085*jaw;
                float inkWeight = 1.0-smoothstep(stroke-aa, stroke+aa, lip);
                float cavity = (1.0-smoothstep(-.0016-aa, -.0016+aa, edge))*smoothstep(.1, .58, jaw);
                float depth = saturate(.5-.5*v);
                float3 inside = lerp(float3(.089, .018, .015), float3(.32, .056, .055), smoothstep(.18, .93, depth));
                float tongue = (1.0-smoothstep(-.1, .09, v+.39+.63*u*u))*smoothstep(.44, .95, jaw);
                inside = lerp(inside, float3(.68, .167, .14), tongue);
                float3 lipColor = lerp(float3(.081, .026, .013), inside, cavity);
                float3 furColor = float3(.952, .860, .716);
                base = lerp(base, lerp(furColor, lipColor, inkWeight), activeSip);
                return activeSip;
            }

            float2 CatBlink(float3 pos, float blink, inout float3 color)
            {
                float2 offset = float2(abs(pos.x), pos.y) - (float2(.137, 1.089));
                float x = offset.x / .062;
                float y = offset.y + .008 * x * x + .002 * x;
                float radius = length(float2(x, y / .053));
                float socket = (1 - smoothstep(1.045, 1.18, radius)) * smoothstep(.14, .17, pos.z);

                float arch = sqrt(max(0, 1 - x * x));
                float seam = -.020 + .019 * x * x;
                seam = lerp(seam, -.003 - .003 * x * x, _PoloSipEyes);
                float height = .054;
                float upper = lerp(height * arch, seam, blink);
                float lower = lerp(-height * arch, seam, smoothstep(.07, 1, blink));
                float distanceToLid = y - upper;
                float minWidth = .00045;
                float aa = max(minWidth, .55 * fwidth(distanceToLid));
                float lowerAA = max(minWidth, .55 * fwidth(lower - y));
                float cover = max(smoothstep(-aa, aa, distanceToLid), smoothstep(-lowerAA, lowerAA, lower - y));
                float lid = socket * smoothstep(0, .14, blink) * lerp(cover, 1, smoothstep(.94, 1, blink));

                float2 cheek = offset + float2(-.056, .086);
                cheek.y -= .305 * cheek.x;
                cheek /= float2(.0495, .0536);
                float blush = exp(-.5 * dot(cheek, cheek));
                float3 cream = float3(.952, .860, .716) - blush * float3(.043, .257, .246);
                float3 fur = pos.x < 0 ? cream : float3(.628, .330, .174);

                float width = (.0021 + .0014 * blink) * arch;
                float lash = socket * (1 - smoothstep(.90, 1, abs(x))) * smoothstep(.04, .48, blink)
                             * (1 - smoothstep(width - aa, width + aa, abs(distanceToLid)));
                float3 ink = float3(.056, .016, .008);
                color = lerp(lerp(color, fur, lid), ink, lash);

                return float2(lid, lash);
            }

            float3 FurColor(float3 color)
            {
                color = AdjustSaturation(color, .98) * 1.04 * float3(.96, 1, .94);

                if (_Flat < .5 && _Head < .5)
                {
                    float3 tint = float3(.14, .15, .17);
                    float lift = .62 * (1 - smoothstep(.02, .08, LuminanceValue(color)));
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
                float3 form = normalize(lerp(normal, normalize(i.wideNormal), .8));

                if (_Head > .5)
                {
                    float blend = .55;
                    form = normalize(lerp(form, normalize(i.sphereNormal), blend));
                }

                return form;
            }

            float3 ShadeColor(float3 color)
            {
                float3 shade = float3(.54, .4, .54);
                float high = max(color.r, max(color.g, color.b));
                float3 tint = pow(max(0, color / max(.001, high)), .6);
                tint *= LuminanceValue(shade) / max(.001, LuminanceValue(tint));

                return AdjustSaturation(color * lerp(shade, tint, .22), 1.22);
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
                float mouth = 0;

                if (_Head > .5)
                {
                    if (_PoloSipMouth > 0)
                        mouth = PoloMouth(i.bindPos, _PoloSipMouth, base);
                    float blink = max(_PoloSipEyes, BlinkAmount());

                    if (blink > 0) eyelids = CatBlink(i.bindPos, blink, base);
                }

                base = FurColor(base);
                float3 normal = _Flat > .5 ? normalize(i.normal) : DetailNormal(i);
                float3 form = _Flat > .5 ? normal : ShadingNormal(i, normal);
                if (_Head > .5)
                {
                    float2 p = float2(abs(i.bindPos.x) - .137, i.bindPos.y - 1.089);
                    float cover = (1 - smoothstep(1.04, 1.45, length(p/float2(.064, .061)))) * smoothstep(.14, .17, i.bindPos.z);
                    float soften = cover * smoothstep(.08, .75, _PoloSipEyes);
                    form = normalize(lerp(form, normalize(i.sphereNormal), soften));
                    mask.g *= 1 - soften;
                }
                float3 key = UnityObjectToWorldDir(_Key);

                if (_Flat > .5)
                {
                    float3 right = UnityObjectToWorldDir(float3(1, 0, 0));
                    key = right * _Key.x + float3(0, _Key.y, 0) + cross(right, float3(0, 1, 0)) * _Key.z;
                }

                float light = dot(form, key);
                float threshold = _Head > .5 ? -.2 : .14;
                float softness = _Head > .5 ? .03 : .012;
                float shadow = 1;

                if (_Body > .5 && _Flat < .5)
                {
                    float3 radius = float3(.35, .268, .26);
                    float3 delta = (float3(-.065, 1.11, .015) - i.local) / radius;
                    float3 ray = normalize(_Key / radius);
                    float clearance = length(delta - ray * max(0, dot(delta, ray)));
                    shadow = min(shadow, smoothstep(.986, 1.015, clearance));
                }

                float band = max(softness, min(.08, .55 * fwidth(light)));
                float lit = min(shadow, smoothstep(threshold - band, threshold + band, light));

                float ao = tex2D(_AO, i.uv).r;
                ao = lerp(ao, 1, max(mouth, eyelids.x * smoothstep(0, .24, _PoloSipEyes)));
                mask.g *= 1 - mouth;
                if (_Body > .5 && _SeatedFold > 0)
                {
                    float band = smoothstep(.107, .141, i.bindPos.y) * (1 - smoothstep(.191, .232, i.bindPos.y));
                    float cloth = band * smoothstep(-.241, -.188, i.bindPos.z);
                    float instep = smoothstep(.054, .076, i.bindPos.y) * (1 - smoothstep(.099, .126, i.bindPos.y));
                    instep *= smoothstep(.054, .094, i.bindPos.z);
                    ao = lerp(ao, 1, max(.58 * cloth, .84 * instep) * _SeatedFold);
                }
                lit = min(lit, smoothstep(.63, .67, ao));
                float receive = lerp(mask.r, 1, eyelids.x * (1 - eyelids.y));
                lit = lerp(1, lit, receive);

                float3 ambient = lerp(float3(.8, .7, .6), float3(.86, .89, .96), form.y * .5 + .5);
                float3 lighting = lerp(lerp(1, ambient, .12), float3(1, .98, .95), lit);
                float3 color = lerp(ShadeColor(base), base, lit) * lighting;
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
                float3 rimColor = float3(1, .97, .94);
                color += .75 * rim * mask.g * (1 - _Flat) * lerp(1, base * 2, .35) * rimColor;

                float bright = smoothstep(.83, 1, LuminanceValue(color));
                float glow = _Head > .5 ? .012 : .028;
                color += _Glow * (bright * .36 * color + glow * smoothstep(.1, .75, light));

                return float4(Grade(color), 1);
            }
            ENDCG
        }
    }
}
